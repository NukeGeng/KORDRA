using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace Kordra.Api;

/// <summary>
/// 12.3d (D1) private listener manifest outside the repository: one JSON file (no group/other permission bits, in a directory
/// without group/other bits, neither a symlink, and with no symlink or group/other-writable non-system ancestors) holding
/// exactly <c>schemaVersion</c> 1, <c>installationId</c>, the literal <c>address</c> and <c>port</c> to bind, the PEM
/// <c>installationCaPem</c>, <c>serverCertificatePem</c> and <c>serverPrivateKeyPem</c>. Never read from environment variables or
/// arguments; never logged.
/// </summary>
public static class InternalListenerManifest
{
    public const int MaximumBytes = 64 * 1024;
    private static readonly HashSet<string> AllowedStickySystemRoots = new(StringComparer.Ordinal)
    {
        "/tmp", "/private/tmp", "/var/tmp", "/private/var/tmp"
    };
    private static readonly string[] Fields =
        ["schemaVersion", "installationId", "address", "port", "installationCaPem", "serverCertificatePem", "serverPrivateKeyPem"];

    public static InternalListenerSettings Load(string path)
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
                !ReleaseRequestParser.GuidValue(Text(root, "installationId"), out var installation) ||
                !IPAddress.TryParse(Text(root, "address"), out var address) || address.ToString() != Text(root, "address") ||
                root.GetProperty("port") is not { ValueKind: JsonValueKind.Number } portValue ||
                !portValue.TryGetInt32(out var port) || port is < 1 or > 65535)
                throw Invalid();
            var caPem = Text(root, "installationCaPem");
            var certificatePem = Text(root, "serverCertificatePem");
            var keyPem = Text(root, "serverPrivateKeyPem");
            if (Certificates(caPem) != 1 || caPem.Contains("PRIVATE KEY", StringComparison.Ordinal) || Certificates(certificatePem) != 1 ||
                certificatePem.Contains("PRIVATE KEY", StringComparison.Ordinal) || !keyPem.Contains("PRIVATE KEY", StringComparison.Ordinal) ||
                keyPem.Contains("CERTIFICATE", StringComparison.Ordinal))
                throw Invalid();
            var ca = X509Certificate2.CreateFromPem(caPem);
            using var pair = X509Certificate2.CreateFromPem(certificatePem, keyPem);
            // Re-import with the key so every platform TLS stack (including macOS) can use it for the server handshake.
            var server = X509CertificateLoader.LoadPkcs12(pair.Export(X509ContentType.Pkcs12), null);
            return new(new IPEndPoint(address, port), installation, ca, server);
        }
        catch (Exception error) when (error is JsonException or CryptographicException or ArgumentException or InvalidOperationException
            or KeyNotFoundException)
        {
            throw Invalid();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static byte[] ReadPrivate(string path)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The internal listener manifest needs Unix file modes.");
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
            throw new InvalidOperationException("The internal listener manifest must be a private regular file.");
        return File.ReadAllBytes(file.FullName);
    }

    private static void ValidateAncestors(DirectoryInfo directory)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The internal listener manifest needs Unix file modes.");
        // Reject any symlink or group/other-writable ancestor directory (except root-owned OS sticky temp roots)
        // so another local account cannot rename the private directory and plant replacement listener material.
        const UnixFileMode writableByOthers = UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;
        for (var parent = directory.Parent; parent is not null; parent = parent.Parent)
        {
            if (!parent.Exists || parent.LinkTarget is not null || (parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("The internal listener manifest path must not traverse a missing or symlink ancestor.");
            var mode = File.GetUnixFileMode(parent.FullName);
            if ((mode & writableByOthers) != 0)
            {
                var normalized = parent.FullName.TrimEnd('/');
                var isTrustedStickyRoot = (mode & UnixFileMode.StickyBit) != 0 &&
                    AllowedStickySystemRoots.Contains(normalized);
                if (!isTrustedStickyRoot)
                    throw new InvalidOperationException("The internal listener manifest directory has a group- or world-writable ancestor.");
            }
        }
    }

    private static int Certificates(string pem) => pem.Split("-----BEGIN CERTIFICATE-----").Length - 1;

    private static string Text(JsonElement root, string name) =>
        root.GetProperty(name) is { ValueKind: JsonValueKind.String } element ? element.GetString()! : throw Invalid();

    private static InvalidOperationException Invalid() => new("Invalid internal listener manifest.");
}
