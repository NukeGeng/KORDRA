using System.Security.Cryptography;
using System.Text.Json;
using Kordra.Modules.Messaging.Infrastructure.Persistence;
using Kordra.Modules.WorkflowOrchestration.Infrastructure;
using Npgsql;

namespace Kordra.ControlWorker;

/// <summary>
/// Compiled SHA-256 pins of the reviewed owner SQL artifacts that this ControlWorker build expects. Verified by
/// <see cref="ControlWorkerManifest.VerifyCompiledOwnerArtifacts"/> and drift-tested against the source SQL files.
/// </summary>
public static class CompiledOwnerSqlPins
{
    public const string IamWorkflowAuthorityV3Sha256 = "8e662a325e1848d13736b5d89a71584a6171ee02cf55eaefcab402805b03924f";
    public const string WflOwnerFunctionsV2Sha256 = "83f49e0deacbd35dc0deb3a60292f6b82c80e79ca75a094af371fa868e3ae053";
    public const string AudBoundAppendV1Sha256 = "fe3bf0f0c54340b9c524a03ed15fd5eb5d11591a66c7a5e57265870aac9ae5af";
    public static string MsgReservationSchemaSha256 => OwnedMessagingReservationSchema.Sha256;
}

/// <summary>
/// 12.3e private worker manifest (Worker Authority v1 §Host lifecycle và compatibility). Never logged or passed via CLI/env
/// secrets. Enforces private 0700/0600 file custody, pinned SQL artifact hashes, pilot capacity caps (max 100 active
/// instances, concurrency 1, max 16 queued receives, drain &lt;= 10 s), and TLS VerifyFull on remote PostgreSQL targets.
/// </summary>
public sealed record ControlWorkerManifest(
    Guid InstallationId,
    string WorkerCredentialFilePath,
    string DatabaseConnectionStringFilePath,
    string LockFilePath,
    string StorageHealthFilePath,
    string ExpectedIamSqlSha256,
    string ExpectedWflSqlSha256,
    string ExpectedAudSqlSha256,
    string ExpectedMsgReservationSha256,
    int MaxActiveInstances,
    int ConsumerConcurrency,
    int MaxQueuedReceives,
    int DrainTimeoutSeconds,
    bool AllowLoopbackDatabase)
{
    public const int MaximumBytes = 64 * 1024;
    public const int PilotMaxActiveInstances = 100;
    public const int PilotConsumerConcurrency = 1;
    public const int PilotMaxQueuedReceives = 16;
    public const int PilotMaxDrainTimeoutSeconds = 10;

    private static readonly string[] Fields =
    [
        "schemaVersion", "installationId", "workerCredentialFile", "databaseConnectionStringFile",
        "lockFilePath", "storageHealthFile", "expectedIamSqlSha256", "expectedWflSqlSha256",
        "expectedAudSqlSha256", "expectedMsgReservationSha256", "maxActiveInstances",
        "consumerConcurrency", "maxQueuedReceives", "drainTimeoutSeconds", "allowLoopbackDatabase"
    ];

    public override string ToString() => "ControlWorkerManifest [redacted]";

    public static ControlWorkerManifest Load(string path)
    {
        var bytes = ReadPrivateRegularFile(path, MaximumBytes);
        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 2 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw Invalid();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
                if (!Fields.Contains(property.Name, StringComparer.Ordinal) || !seen.Add(property.Name)) throw Invalid();
            if (seen.Count != Fields.Length || root.GetProperty("schemaVersion").GetRawText() != "1") throw Invalid();

            var installationId = ParseId(Text(root, "installationId"));
            var credentialFile = RequireAbsolutePath(Text(root, "workerCredentialFile"));
            var dbFile = RequireAbsolutePath(Text(root, "databaseConnectionStringFile"));
            var lockFile = RequireAbsolutePath(Text(root, "lockFilePath"));
            var storageFile = RequireAbsolutePath(Text(root, "storageHealthFile"));
            var iamSha = RequireHex64(Text(root, "expectedIamSqlSha256"));
            var wflSha = RequireHex64(Text(root, "expectedWflSqlSha256"));
            var audSha = RequireHex64(Text(root, "expectedAudSqlSha256"));
            var msgSha = RequireHex64(Text(root, "expectedMsgReservationSha256"));
            var maxActive = RequireInt(root, "maxActiveInstances", 1, PilotMaxActiveInstances);
            var concurrency = RequireInt(root, "consumerConcurrency", PilotConsumerConcurrency, PilotConsumerConcurrency);
            var maxQueued = RequireInt(root, "maxQueuedReceives", 1, PilotMaxQueuedReceives);
            var drainSeconds = RequireInt(root, "drainTimeoutSeconds", 1, PilotMaxDrainTimeoutSeconds);
            if (root.GetProperty("allowLoopbackDatabase").ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw Invalid();
            var allowLoopback = root.GetProperty("allowLoopbackDatabase").GetBoolean();

            return new(installationId, credentialFile, dbFile, lockFile, storageFile,
                iamSha, wflSha, audSha, msgSha, maxActive, concurrency, maxQueued, drainSeconds, allowLoopback);
        }
        catch (Exception error) when (error is JsonException or FormatException or KeyNotFoundException)
        {
            throw Invalid();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>Loads and validates the private PostgreSQL connection locator according to loopback vs remote TLS policy.</summary>
    public string LoadValidatedDatabaseConnectionString()
    {
        var bytes = ReadPrivateRegularFile(DatabaseConnectionStringFilePath, 4 * 1024);
        try
        {
            var text = System.Text.Encoding.UTF8.GetString(bytes).Trim();
            ValidateDatabaseConnectionString(text, AllowLoopbackDatabase);
            return text;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>Validates that non-loopback PostgreSQL targets require VerifyFull TLS + explicit RootCertificate.</summary>
    public static void ValidateDatabaseConnectionString(string connectionString, bool allowLoopbackDatabase)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) throw Invalid();
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.Host) || string.IsNullOrWhiteSpace(builder.Database) ||
            string.IsNullOrWhiteSpace(builder.Username))
            throw Invalid();
        var isLoopback = string.Equals(builder.Host, "127.0.0.1", StringComparison.Ordinal) ||
            string.Equals(builder.Host, "::1", StringComparison.Ordinal);
        if (isLoopback)
        {
            if (!allowLoopbackDatabase) throw new InvalidOperationException("Loopback PostgreSQL target is not allowed by manifest.");
            return;
        }
        if (builder.SslMode != SslMode.VerifyFull || string.IsNullOrWhiteSpace(builder.RootCertificate))
            throw new InvalidOperationException("Remote PostgreSQL target requires SslMode=VerifyFull and an explicit RootCertificate.");
    }

    /// <summary>Verifies all four expected owner SQL artifact hashes against the compiled ControlWorker pins.</summary>
    public void VerifyCompiledOwnerArtifacts()
    {
        if (!string.Equals(ExpectedIamSqlSha256, CompiledOwnerSqlPins.IamWorkflowAuthorityV3Sha256, StringComparison.Ordinal))
            throw new InvalidOperationException("Expected IAM workflow authority SQL hash does not match compiled artifact.");
        if (!string.Equals(ExpectedWflSqlSha256, CompiledOwnerSqlPins.WflOwnerFunctionsV2Sha256, StringComparison.Ordinal))
            throw new InvalidOperationException("Expected WFL owner functions SQL hash does not match compiled artifact.");
        if (!string.Equals(ExpectedAudSqlSha256, CompiledOwnerSqlPins.AudBoundAppendV1Sha256, StringComparison.Ordinal))
            throw new InvalidOperationException("Expected AUD bound-append SQL hash does not match compiled artifact.");
        if (!string.Equals(ExpectedMsgReservationSha256, CompiledOwnerSqlPins.MsgReservationSchemaSha256, StringComparison.Ordinal))
            throw new InvalidOperationException("Expected MSG reservation schema hash does not match compiled artifact.");
    }

    /// <summary>Loads the worker credential and verifies installation identity and all four owner SQL artifact hashes.</summary>
    public WorkerCredential LoadVerifiedCredential()
    {
        VerifyCompiledOwnerArtifacts();
        var credential = WorkerCredentialFile.Load(WorkerCredentialFilePath);
        if (credential.InstallationId != InstallationId)
            throw new InvalidOperationException("Worker credential installationId does not match worker manifest.");
        return credential;
    }

    /// <summary>Reads the fresh operational storage-health snapshot file if present; returns null when missing or invalid.</summary>
    public StorageHealthObservation? TryLoadStorageHealth()
    {
        try
        {
            var bytes = ReadPrivateRegularFile(StorageHealthFilePath, 8 * 1024);
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 2 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("schemaVersion", out var v) || v.GetRawText() != "1" ||
                !root.TryGetProperty("installationId", out var inst) || !Guid.TryParseExact(inst.GetString(), "D", out var instId) ||
                !root.TryGetProperty("healthy", out var healthy) || healthy.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                !root.TryGetProperty("freeBytes", out var free) || !free.TryGetInt64(out var freeBytes) ||
                !root.TryGetProperty("minimumFreeBytes", out var min) || !min.TryGetInt64(out var minBytes) ||
                !root.TryGetProperty("observedAtUtc", out var obs) || obs.ValueKind != JsonValueKind.String ||
                !DateTimeOffset.TryParse(obs.GetString(), System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var observedAt) || observedAt.Offset != TimeSpan.Zero)
                return null;
            return new(instId, healthy.GetBoolean(), freeBytes, minBytes, observedAt);
        }
        catch
        {
            return null;
        }
    }

    internal static byte[] ReadPrivateRegularFile(string path, int maxBytes)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("ControlWorker requires Unix private file modes.");
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) throw Invalid();
        var file = new FileInfo(path);
        var directory = file.Directory ?? throw Invalid();
        const UnixFileMode shared = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
        if (!file.Exists || file.LinkTarget is not null || !directory.Exists || directory.LinkTarget is not null ||
            (File.GetUnixFileMode(directory.FullName) & shared) != 0 ||
            (File.GetUnixFileMode(file.FullName) & (shared | UnixFileMode.UserExecute)) != 0 ||
            file.Length is 0 or > MaximumBytes || file.Length > maxBytes)
            throw new InvalidOperationException("ControlWorker file must be a private regular non-symlink file.");
        for (var parent = directory; parent is not null; parent = parent.Parent)
        {
            if ((parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("ControlWorker file path traverses a symlink.");
        }
        return File.ReadAllBytes(file.FullName);
    }

    private static string Text(JsonElement root, string name) =>
        root.GetProperty(name) is { ValueKind: JsonValueKind.String } el ? el.GetString()! : throw Invalid();

    private static Guid ParseId(string value) =>
        Guid.TryParseExact(value, "D", out var id) && id != Guid.Empty && id.ToString("D") == value ? id : throw Invalid();

    private static string RequireAbsolutePath(string value) =>
        !string.IsNullOrWhiteSpace(value) && Path.IsPathFullyQualified(value) ? value : throw Invalid();

    private static string RequireHex64(string value) =>
        value.Length == 64 && value.All(char.IsAsciiHexDigitLower) ? value : throw Invalid();

    private static int RequireInt(JsonElement root, string name, int min, int max) =>
        root.GetProperty(name).TryGetInt32(out var v) && v >= min && v <= max ? v : throw Invalid();

    private static InvalidOperationException Invalid() => new("Invalid ControlWorker manifest.");
}
