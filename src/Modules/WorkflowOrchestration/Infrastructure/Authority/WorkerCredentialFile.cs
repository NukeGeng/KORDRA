using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace Kordra.Modules.WorkflowOrchestration.Infrastructure;

/// <summary>
/// A loaded worker credential: installation and service identity, the API endpoint, the expected API server SPKI pin, the
/// installation CA and the worker client certificate with its private key. Never logged.
/// </summary>
public sealed record WorkerCredential(Guid InstallationId, Guid ServiceId, Uri Endpoint, string ServerSpkiSha256,
    X509Certificate2 InstallationCa, X509Certificate2 ClientCertificate)
{
    public override string ToString() => "WorkerCredential [redacted]";
}

/// <summary>
/// 12.3d (D8) loader for the worker credential file, inactive (no worker host or DI registration yet; 12.3e). Before reading,
/// the file must be a regular non-symlink file without group/other or execute permission bits, inside a non-symlink directory
/// without group/other bits whose entire ancestor chain has no symlinks or group/other-writable non-system directories, so only
/// the owning service account can read or replace it. The file holds exactly <c>schemaVersion</c> 1,
/// <c>installationId</c>, <c>serviceId</c>, an <c>endpoint</c> <c>https://&lt;ip literal&gt;:&lt;port&gt;</c> with no path,
/// the <c>serverSpkiSha256</c> pin, and the PEM <c>installationCaPem</c>, <c>clientCertificatePem</c> and
/// <c>clientPrivateKeyPem</c>. Nothing is read from environment variables or arguments, and nothing is logged.
/// </summary>
public static class WorkerCredentialFile
{
    public const int MaximumBytes = 64 * 1024;
    private static readonly HashSet<string> AllowedStickySystemRoots = new(StringComparer.Ordinal)
    {
        "/tmp", "/private/tmp", "/var/tmp", "/private/var/tmp"
    };
    private static readonly string[] Fields = ["schemaVersion", "installationId", "serviceId", "endpoint", "serverSpkiSha256",
        "installationCaPem", "clientCertificatePem", "clientPrivateKeyPem"];

    public static WorkerCredential Load(string path)
    {
        var bytes = ReadPrivate(path);
        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 2 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw Invalid();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
                if (!Fields.Contains(property.Name, StringComparer.Ordinal) || !seen.Add(property.Name)) throw Invalid();
            if (seen.Count != Fields.Length || root.GetProperty("schemaVersion").GetRawText() != "1" ||
                !Id(Text(root, "installationId"), out var installation) || !Id(Text(root, "serviceId"), out var service) ||
                Endpoint(Text(root, "endpoint")) is not { } endpoint ||
                Text(root, "serverSpkiSha256") is not { Length: 64 } pin || !pin.All(char.IsAsciiHexDigitLower))
                throw Invalid();
            var caPem = Text(root, "installationCaPem");
            var certificatePem = Text(root, "clientCertificatePem");
            var keyPem = Text(root, "clientPrivateKeyPem");
            if (Certificates(caPem) != 1 || caPem.Contains("PRIVATE KEY", StringComparison.Ordinal) ||
                Certificates(certificatePem) != 1 || certificatePem.Contains("PRIVATE KEY", StringComparison.Ordinal) ||
                !keyPem.Contains("PRIVATE KEY", StringComparison.Ordinal) || keyPem.Contains("CERTIFICATE", StringComparison.Ordinal))
                throw Invalid();
            var ca = X509Certificate2.CreateFromPem(caPem);
            if (ca.Extensions.OfType<X509BasicConstraintsExtension>().SingleOrDefault() is not { CertificateAuthority: true })
                throw Invalid();
            using var pair = X509Certificate2.CreateFromPem(certificatePem, keyPem);
            // Re-import with the key so every platform TLS stack (including macOS) can present it in the handshake.
            var client = X509CertificateLoader.LoadPkcs12(pair.Export(X509ContentType.Pkcs12), null);
            return new(installation, service, endpoint, pin, ca, client);
        }
        catch (Exception error) when (error is JsonException or CryptographicException or ArgumentException or KeyNotFoundException)
        {
            throw Invalid();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>An absolute <c>https</c> origin with an IP literal host and an explicit port; no user info, path, query or fragment.</summary>
    public static Uri? Endpoint(string text)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 ||
            uri.PathAndQuery != "/" || uri.Fragment.Length != 0 ||
            !text.EndsWith(":" + uri.Port.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) ||
            !IPAddress.TryParse(uri.Host.Trim('[', ']'), out var address) || address.Equals(IPAddress.Any) ||
            address.Equals(IPAddress.IPv6Any))
            return null;
        return uri;
    }

    private static byte[] ReadPrivate(string path)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The worker credential file needs Unix file modes.");
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) throw Invalid();
        var file = new FileInfo(Path.GetFullPath(path));
        var directory = file.Directory ?? throw Invalid();
        ValidateAncestors(directory);
        const UnixFileMode shared = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
        if (!file.Exists || file.LinkTarget is not null || (file.Attributes & FileAttributes.ReparsePoint) != 0 ||
            !directory.Exists || directory.LinkTarget is not null || (directory.Attributes & FileAttributes.ReparsePoint) != 0 ||
            (File.GetUnixFileMode(directory.FullName) & shared) != 0 ||
            (File.GetUnixFileMode(file.FullName) & (shared | UnixFileMode.UserExecute)) != 0 ||
            file.Length is 0 or > MaximumBytes)
            throw new InvalidOperationException("The worker credential must be a private regular file.");
        return File.ReadAllBytes(file.FullName);
    }

    private static void ValidateAncestors(DirectoryInfo directory)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The worker credential file needs Unix file modes.");
        // Reject any symlink or group/other-writable ancestor directory (except root-owned OS sticky temp roots)
        // so another local account cannot rename the private directory and plant replacement endpoint or key material.
        const UnixFileMode writableByOthers = UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;
        for (var parent = directory.Parent; parent is not null; parent = parent.Parent)
        {
            if (!parent.Exists || parent.LinkTarget is not null || (parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("The worker credential path must not traverse a missing or symlink ancestor.");
            var mode = File.GetUnixFileMode(parent.FullName);
            if ((mode & writableByOthers) != 0)
            {
                var normalized = parent.FullName.TrimEnd('/');
                var isTrustedStickyRoot = (mode & UnixFileMode.StickyBit) != 0 &&
                    AllowedStickySystemRoots.Contains(normalized);
                if (!isTrustedStickyRoot)
                    throw new InvalidOperationException("The worker credential directory has a group- or world-writable ancestor.");
            }
        }
    }

    private static bool Id(string text, out Guid value) =>
        Guid.TryParseExact(text, "D", out value) && value != Guid.Empty && value.ToString("D") == text;

    private static int Certificates(string pem) => pem.Split("-----BEGIN CERTIFICATE-----").Length - 1;

    private static string Text(JsonElement root, string name) =>
        root.GetProperty(name) is { ValueKind: JsonValueKind.String } element ? element.GetString()! : throw Invalid();

    private static InvalidOperationException Invalid() => new("Invalid worker credential file.");
}
