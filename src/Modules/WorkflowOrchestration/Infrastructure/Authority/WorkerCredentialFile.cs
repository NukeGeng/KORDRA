using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace Kordra.Modules.WorkflowOrchestration.Infrastructure;

/// <summary>
/// Shared Unix private-file and ancestor-chain verifier backed by POSIX <c>lstat</c> and <c>geteuid</c>.
/// Rejects symlinks anywhere along the path, non-regular files, group/other permissions on the private file or its immediate
/// directory, untrusted owners on any component, and group/other-writable ancestors except canonical OS sticky temp roots
/// owned by <c>root</c> (UID 0).
/// </summary>
public static class PrivateUnixFileGuard
{
    private const int PosixFileTypeMask = 0xF000;
    private const int PosixDirectoryType = 0x4000;
    private const int PosixRegularFileType = 0x8000;
    private const int PosixPermissionMask = 0x0FFF;

    private const UnixFileMode SharedBits =
        UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
        UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

    private static readonly HashSet<string> AllowedStickySystemRoots = new(StringComparer.Ordinal)
    {
        "/tmp", "/private/tmp", "/var/tmp", "/private/var/tmp"
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeFileStatus
    {
        public int Flags;
        public int Mode;
        public uint Uid;
        public uint Gid;
        public long Size;
        public long ATime;
        public long ATimeNsec;
        public long MTime;
        public long MTimeNsec;
        public long CTime;
        public long CTimeNsec;
        public long BirthTime;
        public long BirthTimeNsec;
        public long Dev;
        public long RDev;
        public long Ino;
        public uint UserFlags;
    }

    [DllImport("libSystem.Native", EntryPoint = "SystemNative_LStat", SetLastError = true)]
    private static extern int NativeLStat([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out NativeFileStatus output);

    [DllImport("libSystem.Native", EntryPoint = "SystemNative_GetEUid")]
    private static extern uint NativeGetEffectiveUid();

    public static uint GetEffectiveUid()
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("POSIX UID inspection requires Unix.");
        return NativeGetEffectiveUid();
    }

    public static bool TryGetOwnerUid(string path, out uint ownerUid)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("POSIX UID inspection requires Unix.");
        if (!string.IsNullOrWhiteSpace(path) && NativeLStat(path, out var status) == 0)
        {
            ownerUid = status.Uid;
            return true;
        }
        ownerUid = uint.MaxValue;
        return false;
    }

    /// <summary>
    /// Evaluates whether an ancestor directory above a private directory is safe from local rename/replacement attacks:
    /// non-group/other-writable ancestors must be owned by root (UID 0) or the current effective UID; group/other-writable
    /// ancestors are rejected unless they are a canonical OS sticky temp root owned by root (UID 0).
    /// </summary>
    public static bool IsTrustedAncestorDirectory(string fullPath, UnixFileMode mode, uint ownerUid, uint effectiveUid)
    {
        const UnixFileMode writableByOthers = UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;
        if ((mode & writableByOthers) != 0)
        {
            var normalized = fullPath.TrimEnd('/');
            return ownerUid == 0 && (mode & UnixFileMode.StickyBit) != 0 &&
                AllowedStickySystemRoots.Contains(normalized);
        }
        return ownerUid == 0 || ownerUid == effectiveUid;
    }

    public static void EnsurePrivateDirectory(string directoryPath, string subject, bool allowWindowsSkip = false)
    {
        if (OperatingSystem.IsWindows())
        {
            if (allowWindowsSkip) return;
            throw new PlatformNotSupportedException($"{subject} requires Unix file modes.");
        }
        if (string.IsNullOrWhiteSpace(directoryPath) || !Path.IsPathFullyQualified(directoryPath))
            throw new InvalidOperationException($"{subject} path must be fully qualified.");

        // Trim any trailing '/' so POSIX lstat never follows a symlink target directory.
        var normalizedDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directoryPath));
        var dir = new DirectoryInfo(normalizedDir);
        var effectiveUid = NativeGetEffectiveUid();

        // Walk ancestors top-down from root so we never traverse an unverified or symlink ancestor.
        var ancestors = new Stack<DirectoryInfo>();
        for (var parent = dir.Parent; parent is not null; parent = parent.Parent)
            ancestors.Push(parent);

        while (ancestors.Count > 0)
        {
            var parent = ancestors.Pop();
            var parentPath = Path.TrimEndingDirectorySeparator(parent.FullName);
            if (NativeLStat(parentPath, out var ancestorStat) != 0 ||
                (ancestorStat.Mode & PosixFileTypeMask) != PosixDirectoryType ||
                parent.LinkTarget is not null || (parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException($"{subject} path must not traverse a missing or symlink ancestor.");

            var ancestorMode = (UnixFileMode)(ancestorStat.Mode & PosixPermissionMask);
            if (!IsTrustedAncestorDirectory(parentPath, ancestorMode, ancestorStat.Uid, effectiveUid))
                throw new InvalidOperationException($"{subject} has an untrusted or group/world-writable ancestor.");
        }

        if (NativeLStat(normalizedDir, out var dirStat) != 0 ||
            (dirStat.Mode & PosixFileTypeMask) != PosixDirectoryType ||
            dir.LinkTarget is not null || (dir.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException($"{subject} directory is missing or is a symlink.");

        var dirMode = (UnixFileMode)(dirStat.Mode & PosixPermissionMask);
        if ((dirMode & SharedBits) != 0 || (dirStat.Uid != 0 && dirStat.Uid != effectiveUid))
            throw new InvalidOperationException($"{subject} directory must be private (0700) and owned by the current user or root.");
    }

    public static byte[] ReadPrivateRegularFile(string path, int maxBytes, string subject)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException($"{subject} requires Unix file modes.");
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || Path.EndsInDirectorySeparator(path))
            throw new InvalidOperationException($"{subject} path must be a fully qualified regular file path.");

        var file = new FileInfo(Path.GetFullPath(path));
        var directory = file.Directory ?? throw new InvalidOperationException($"{subject} directory missing.");
        EnsurePrivateDirectory(directory.FullName, subject, allowWindowsSkip: false);

        var effectiveUid = NativeGetEffectiveUid();
        if (NativeLStat(file.FullName, out var fileStat) != 0 ||
            (fileStat.Mode & PosixFileTypeMask) != PosixRegularFileType ||
            file.LinkTarget is not null || (file.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException($"{subject} must be a private regular non-symlink file.");

        var fileMode = (UnixFileMode)(fileStat.Mode & PosixPermissionMask);
        if ((fileMode & (SharedBits | UnixFileMode.UserExecute | UnixFileMode.SetUser | UnixFileMode.SetGroup)) != 0 ||
            (fileStat.Uid != 0 && fileStat.Uid != effectiveUid) ||
            fileStat.Size <= 0 || fileStat.Size > maxBytes)
            throw new InvalidOperationException($"{subject} must be a private regular non-symlink file.");

        var bytes = File.ReadAllBytes(file.FullName);
        if (bytes.Length == 0 || bytes.Length > maxBytes)
            throw new InvalidOperationException($"{subject} must be a private regular non-symlink file.");
        return bytes;
    }
}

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
/// without group/other bits whose entire ancestor chain is owner-trusted with no symlinks or group/other-writable non-system
/// directories, so only the owning service account can read or replace it. The file holds exactly <c>schemaVersion</c> 1,
/// <c>installationId</c>, <c>serviceId</c>, an <c>endpoint</c> <c>https://&lt;ip literal&gt;:&lt;port&gt;</c> with no path,
/// the <c>serverSpkiSha256</c> pin, and the PEM <c>installationCaPem</c>, <c>clientCertificatePem</c> and
/// <c>clientPrivateKeyPem</c>. Nothing is read from environment variables or arguments, and nothing is logged.
/// </summary>
public static class WorkerCredentialFile
{
    public const int MaximumBytes = 64 * 1024;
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

    private static byte[] ReadPrivate(string path) =>
        PrivateUnixFileGuard.ReadPrivateRegularFile(path, MaximumBytes, "The worker credential");

    private static bool Id(string text, out Guid value) =>
        Guid.TryParseExact(text, "D", out value) && value != Guid.Empty && value.ToString("D") == text;

    private static int Certificates(string pem) => pem.Split("-----BEGIN CERTIFICATE-----").Length - 1;

    private static string Text(JsonElement root, string name) =>
        root.GetProperty(name) is { ValueKind: JsonValueKind.String } element ? element.GetString()! : throw Invalid();

    private static InvalidOperationException Invalid() => new("Invalid worker credential file.");
}
