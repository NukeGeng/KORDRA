using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Kordra.Modules.Messaging.Contracts;
using Npgsql;
using NpgsqlTypes;

namespace Kordra.Modules.Messaging.Infrastructure.Persistence;

/// <summary>
/// 12.3e / CAP01 additive MSG-owned logical publication-admission reservation schema (Worker Authority v1 §Transaction
/// isolation và admission capacity). Hard logical quota: max 1,000 unsettled logical publications and 32 MiB summed full
/// serialized Data per installation. This is an additive admission ledger only; native Wolverine remains the transport engine.
/// </summary>
public static class OwnedMessagingReservationSchema
{
    public const string Revision = "msg-reservation-v1";
    public const int MaximumUnsettledPublications = 1_000;
    public const long MaximumUnsettledBytes = 32L * 1024 * 1024;
    public static readonly TimeSpan MaximumStorageHealthAge = TimeSpan.FromSeconds(5);

    public static string TablesSql => """
        CREATE TABLE msg.admission_budget (
            installation_id uuid PRIMARY KEY CHECK (installation_id <> '00000000-0000-0000-0000-000000000000'),
            unsettled_count integer NOT NULL CHECK (unsettled_count BETWEEN 0 AND 1000),
            unsettled_bytes bigint NOT NULL CHECK (unsettled_bytes BETWEEN 0 AND 33554432),
            updated_at_utc timestamptz NOT NULL
        );

        CREATE TABLE msg.publication_reservations (
            installation_id uuid NOT NULL CHECK (installation_id <> '00000000-0000-0000-0000-000000000000'),
            scope_kind text NOT NULL CHECK (scope_kind IN ('tenant','system')),
            tenant_key uuid NOT NULL,
            operation_id uuid NOT NULL CHECK (operation_id <> '00000000-0000-0000-0000-000000000000'),
            step_id uuid NOT NULL CHECK (step_id <> '00000000-0000-0000-0000-000000000000'),
            step_version bigint NOT NULL CHECK (step_version > 0),
            type_id text NOT NULL CHECK (octet_length(type_id) BETWEEN 1 AND 256),
            binding_hash text NOT NULL CHECK (binding_hash ~ '^[0-9a-f]{64}$'),
            serialized_bytes bigint NOT NULL CHECK (serialized_bytes BETWEEN 1 AND 33554432),
            status text NOT NULL CHECK (status IN ('Reserved','Settled')),
            reserved_at_utc timestamptz NOT NULL,
            settled_at_utc timestamptz NULL,
            CHECK ((scope_kind = 'system' AND tenant_key = '00000000-0000-0000-0000-000000000000') OR
                   (scope_kind = 'tenant' AND tenant_key <> '00000000-0000-0000-0000-000000000000')),
            CHECK ((status = 'Reserved' AND settled_at_utc IS NULL) OR (status = 'Settled' AND settled_at_utc IS NOT NULL)),
            PRIMARY KEY (installation_id, scope_kind, tenant_key, operation_id, step_id, step_version, type_id)
        );
        """;

    public static string AclSql => """
        REVOKE ALL ON TABLE msg.admission_budget FROM PUBLIC, kordra_msg_runtime;
        GRANT SELECT, INSERT, UPDATE ON TABLE msg.admission_budget TO kordra_msg_runtime;
        REVOKE ALL ON TABLE msg.publication_reservations FROM PUBLIC, kordra_msg_runtime;
        GRANT SELECT, INSERT, UPDATE (status, settled_at_utc) ON TABLE msg.publication_reservations TO kordra_msg_runtime;
        """;

    public static string Sha256 => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(TablesSql)));
}

public sealed record PublicationReservationKey(Guid InstallationId, MessageScope Scope, Guid OperationId,
    Guid StepId, long StepVersion, string TypeId)
{
    public bool IsValid => InstallationId != Guid.Empty && OperationId != Guid.Empty && StepId != Guid.Empty &&
        StepVersion > 0 && !string.IsNullOrWhiteSpace(TypeId) && TypeId.Length <= 256 &&
        (Scope.Kind == "system" ? Scope.TenantId is null : Scope.TenantId is { } tenant && tenant != Guid.Empty);
}

public sealed record StorageHealthObservation(Guid InstallationId, bool Healthy, long FreeBytes, long MinimumFreeBytes,
    DateTimeOffset ObservedAtUtc);

public enum StorageAdmissionStatus { Healthy, Missing, ScopeMismatch, Stale, Unhealthy, BelowFreeSpaceThreshold, ClockSkew }

/// <summary>Fail-closed operational storage-health freshness gate (Worker Authority v1: max 5 s freshness).</summary>
public static class StorageHealthAdmissionGate
{
    private static readonly TimeSpan MaxFutureSkew = TimeSpan.FromSeconds(1);

    public static StorageAdmissionStatus Evaluate(StorageHealthObservation? observation, Guid expectedInstallationId, DateTimeOffset nowUtc)
    {
        if (observation is null) return StorageAdmissionStatus.Missing;
        if (expectedInstallationId == Guid.Empty || observation.InstallationId != expectedInstallationId)
            return StorageAdmissionStatus.ScopeMismatch;
        if (nowUtc == default || observation.ObservedAtUtc == default) return StorageAdmissionStatus.Stale;
        var now = nowUtc.ToUniversalTime();
        var observed = observation.ObservedAtUtc.ToUniversalTime();
        if (observed > now + MaxFutureSkew) return StorageAdmissionStatus.ClockSkew;
        if (now - observed > OwnedMessagingReservationSchema.MaximumStorageHealthAge) return StorageAdmissionStatus.Stale;
        if (!observation.Healthy) return StorageAdmissionStatus.Unhealthy;
        if (observation.MinimumFreeBytes <= 0 || observation.FreeBytes < observation.MinimumFreeBytes)
            return StorageAdmissionStatus.BelowFreeSpaceThreshold;
        return StorageAdmissionStatus.Healthy;
    }
}

public enum ReservationDisposition
{
    Reserved,
    DuplicateSameKey,
    HashConflict,
    CountQuotaExceeded,
    ByteQuotaExceeded,
    StorageUnhealthy,
    Invalid
}

public sealed record ReservationResult(ReservationDisposition Disposition, int UnsettledCount, long UnsettledBytes);

public enum SettlementDisposition { Settled, AlreadySettled, NotFound, HashConflict, Invalid }

public sealed record SettlementResult(SettlementDisposition Disposition, int UnsettledCount, long UnsettledBytes);

/// <summary>
/// Deterministic in-memory/unit reference ledger and PostgreSQL root-enlisted reservation port sharing identical CAP01 rules:
/// duplicate same-key + same-hash does not double-reserve; changed hash conflicts; Unknown retains budget with no time-based
/// expiry; settlement frees budget only after exact terminal evidence.
/// </summary>
public sealed class InMemoryPublicationReservationLedger
{
    private sealed record Entry(string BindingHash, long SerializedBytes, bool Settled);
    private readonly Dictionary<PublicationReservationKey, Entry> _entries = new();
    private readonly Guid _installationId;
    public int UnsettledCount { get; private set; }
    public long UnsettledBytes { get; private set; }

    public InMemoryPublicationReservationLedger(Guid installationId)
    {
        if (installationId == Guid.Empty) throw new ArgumentException("Installation ID required.", nameof(installationId));
        _installationId = installationId;
    }

    public ReservationResult Reserve(PublicationReservationKey key, string bindingHash, long serializedBytes,
        StorageHealthObservation? storageHealth, DateTimeOffset nowUtc)
    {
        if (key is null || !key.IsValid || key.InstallationId != _installationId || !IsHex64(bindingHash) ||
            serializedBytes <= 0 || serializedBytes > OwnedMessagingReservationSchema.MaximumUnsettledBytes)
            return new(ReservationDisposition.Invalid, UnsettledCount, UnsettledBytes);
        if (_entries.TryGetValue(key, out var existing))
        {
            return string.Equals(existing.BindingHash, bindingHash, StringComparison.Ordinal)
                ? new(ReservationDisposition.DuplicateSameKey, UnsettledCount, UnsettledBytes)
                : new(ReservationDisposition.HashConflict, UnsettledCount, UnsettledBytes);
        }
        if (StorageHealthAdmissionGate.Evaluate(storageHealth, _installationId, nowUtc) != StorageAdmissionStatus.Healthy)
            return new(ReservationDisposition.StorageUnhealthy, UnsettledCount, UnsettledBytes);
        if (UnsettledCount + 1 > OwnedMessagingReservationSchema.MaximumUnsettledPublications)
            return new(ReservationDisposition.CountQuotaExceeded, UnsettledCount, UnsettledBytes);
        if (UnsettledBytes + serializedBytes > OwnedMessagingReservationSchema.MaximumUnsettledBytes)
            return new(ReservationDisposition.ByteQuotaExceeded, UnsettledCount, UnsettledBytes);
        _entries[key] = new(bindingHash, serializedBytes, false);
        UnsettledCount += 1;
        UnsettledBytes += serializedBytes;
        return new(ReservationDisposition.Reserved, UnsettledCount, UnsettledBytes);
    }

    public SettlementResult Settle(PublicationReservationKey key, string bindingHash)
    {
        if (key is null || !key.IsValid || key.InstallationId != _installationId || !IsHex64(bindingHash))
            return new(SettlementDisposition.Invalid, UnsettledCount, UnsettledBytes);
        if (!_entries.TryGetValue(key, out var existing))
            return new(SettlementDisposition.NotFound, UnsettledCount, UnsettledBytes);
        if (!string.Equals(existing.BindingHash, bindingHash, StringComparison.Ordinal))
            return new(SettlementDisposition.HashConflict, UnsettledCount, UnsettledBytes);
        if (existing.Settled)
            return new(SettlementDisposition.AlreadySettled, UnsettledCount, UnsettledBytes);
        _entries[key] = existing with { Settled = true };
        UnsettledCount = Math.Max(0, UnsettledCount - 1);
        UnsettledBytes = Math.Max(0L, UnsettledBytes - existing.SerializedBytes);
        return new(SettlementDisposition.Settled, UnsettledCount, UnsettledBytes);
    }

    internal static bool IsHex64(string? value) =>
        value is { Length: 64 } && value.All(char.IsAsciiHexDigitLower);
}

/// <summary>Caller-enlisted PostgreSQL CAP01 reservation ledger. Runs strictly inside the caller's open root transaction.</summary>
public sealed class PostgresPublicationReservationLedger
{
    private readonly NpgsqlConnection _connection;
    private readonly NpgsqlTransaction _root;
    private readonly string _schema;

    public PostgresPublicationReservationLedger(NpgsqlConnection connection, NpgsqlTransaction root, string schema = "msg")
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _root = root ?? throw new ArgumentNullException(nameof(root));
        if (!ReferenceEquals(root.Connection, connection) || connection.State != ConnectionState.Open)
            throw new InvalidOperationException("Reservation ledger requires the caller's open root connection and transaction.");
        if (string.IsNullOrWhiteSpace(schema) || !schema.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_'))
            throw new ArgumentException("Valid schema identifier required.", nameof(schema));
        _schema = schema;
    }

    public async Task<ReservationResult> ReserveAsync(PublicationReservationKey key, string bindingHash, long serializedBytes,
        StorageHealthObservation? storageHealth, DateTimeOffset nowUtc, CancellationToken ct = default)
    {
        if (key is null || !key.IsValid || !InMemoryPublicationReservationLedger.IsHex64(bindingHash) ||
            serializedBytes <= 0 || serializedBytes > OwnedMessagingReservationSchema.MaximumUnsettledBytes)
            return new(ReservationDisposition.Invalid, 0, 0);
        var (scopeKind, tenantKey) = ScopeColumns(key.Scope);

        await EnsureBudgetRowAsync(key.InstallationId, nowUtc, ct).ConfigureAwait(false);
        var (count, bytes) = await LockBudgetAsync(key.InstallationId, ct).ConfigureAwait(false);

        await using (var existing = Command($"""
            SELECT binding_hash FROM "{_schema}".publication_reservations
            WHERE installation_id = @inst AND scope_kind = @scope AND tenant_key = @tenant
              AND operation_id = @op AND step_id = @step AND step_version = @ver AND type_id = @type
            """))
        {
            BindKey(existing, key, scopeKind, tenantKey);
            var existingHash = await existing.ExecuteScalarAsync(ct).ConfigureAwait(false) as string;
            if (existingHash is not null)
            {
                return string.Equals(existingHash, bindingHash, StringComparison.Ordinal)
                    ? new(ReservationDisposition.DuplicateSameKey, count, bytes)
                    : new(ReservationDisposition.HashConflict, count, bytes);
            }
        }

        if (StorageHealthAdmissionGate.Evaluate(storageHealth, key.InstallationId, nowUtc) != StorageAdmissionStatus.Healthy)
            return new(ReservationDisposition.StorageUnhealthy, count, bytes);
        if (count + 1 > OwnedMessagingReservationSchema.MaximumUnsettledPublications)
            return new(ReservationDisposition.CountQuotaExceeded, count, bytes);
        if (bytes + serializedBytes > OwnedMessagingReservationSchema.MaximumUnsettledBytes)
            return new(ReservationDisposition.ByteQuotaExceeded, count, bytes);

        await using (var insert = Command($"""
            INSERT INTO "{_schema}".publication_reservations
                (installation_id, scope_kind, tenant_key, operation_id, step_id, step_version, type_id,
                 binding_hash, serialized_bytes, status, reserved_at_utc, settled_at_utc)
            VALUES (@inst, @scope, @tenant, @op, @step, @ver, @type, @hash, @bytes, 'Reserved', @at, NULL)
            """))
        {
            BindKey(insert, key, scopeKind, tenantKey);
            insert.Parameters.Add(new("hash", NpgsqlDbType.Text) { Value = bindingHash });
            insert.Parameters.Add(new("bytes", NpgsqlDbType.Bigint) { Value = serializedBytes });
            insert.Parameters.Add(new("at", NpgsqlDbType.TimestampTz) { Value = nowUtc.ToUniversalTime() });
            await insert.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        var nextCount = count + 1;
        var nextBytes = bytes + serializedBytes;
        await UpdateBudgetAsync(key.InstallationId, nextCount, nextBytes, nowUtc, ct).ConfigureAwait(false);
        return new(ReservationDisposition.Reserved, nextCount, nextBytes);
    }

    public async Task<SettlementResult> SettleAsync(PublicationReservationKey key, string bindingHash, DateTimeOffset nowUtc,
        CancellationToken ct = default)
    {
        if (key is null || !key.IsValid || !InMemoryPublicationReservationLedger.IsHex64(bindingHash))
            return new(SettlementDisposition.Invalid, 0, 0);
        var (scopeKind, tenantKey) = ScopeColumns(key.Scope);

        await EnsureBudgetRowAsync(key.InstallationId, nowUtc, ct).ConfigureAwait(false);
        var (count, bytes) = await LockBudgetAsync(key.InstallationId, ct).ConfigureAwait(false);

        string? storedHash; long storedBytes; string? status;
        await using (var lookup = Command($"""
            SELECT binding_hash, serialized_bytes, status FROM "{_schema}".publication_reservations
            WHERE installation_id = @inst AND scope_kind = @scope AND tenant_key = @tenant
              AND operation_id = @op AND step_id = @step AND step_version = @ver AND type_id = @type
            FOR UPDATE
            """))
        {
            BindKey(lookup, key, scopeKind, tenantKey);
            await using var reader = await lookup.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return new(SettlementDisposition.NotFound, count, bytes);
            storedHash = reader.GetString(0);
            storedBytes = reader.GetInt64(1);
            status = reader.GetString(2);
        }

        if (!string.Equals(storedHash, bindingHash, StringComparison.Ordinal))
            return new(SettlementDisposition.HashConflict, count, bytes);
        if (status == "Settled")
            return new(SettlementDisposition.AlreadySettled, count, bytes);

        await using (var update = Command($"""
            UPDATE "{_schema}".publication_reservations SET status = 'Settled', settled_at_utc = @at
            WHERE installation_id = @inst AND scope_kind = @scope AND tenant_key = @tenant
              AND operation_id = @op AND step_id = @step AND step_version = @ver AND type_id = @type AND status = 'Reserved'
            """))
        {
            BindKey(update, key, scopeKind, tenantKey);
            update.Parameters.Add(new("at", NpgsqlDbType.TimestampTz) { Value = nowUtc.ToUniversalTime() });
            await update.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        var nextCount = Math.Max(0, count - 1);
        var nextBytes = Math.Max(0L, bytes - storedBytes);
        await UpdateBudgetAsync(key.InstallationId, nextCount, nextBytes, nowUtc, ct).ConfigureAwait(false);
        return new(SettlementDisposition.Settled, nextCount, nextBytes);
    }

    private async Task EnsureBudgetRowAsync(Guid installationId, DateTimeOffset nowUtc, CancellationToken ct)
    {
        await using var cmd = Command($"""
            INSERT INTO "{_schema}".admission_budget (installation_id, unsettled_count, unsettled_bytes, updated_at_utc)
            VALUES (@inst, 0, 0, @at) ON CONFLICT (installation_id) DO NOTHING
            """);
        cmd.Parameters.Add(new("inst", NpgsqlDbType.Uuid) { Value = installationId });
        cmd.Parameters.Add(new("at", NpgsqlDbType.TimestampTz) { Value = nowUtc.ToUniversalTime() });
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private async Task<(int Count, long Bytes)> LockBudgetAsync(Guid installationId, CancellationToken ct)
    {
        await using var cmd = Command($"""
            SELECT unsettled_count, unsettled_bytes FROM "{_schema}".admission_budget
            WHERE installation_id = @inst FOR UPDATE
            """);
        cmd.Parameters.Add(new("inst", NpgsqlDbType.Uuid) { Value = installationId });
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
            throw new InvalidOperationException("Admission budget row unavailable.");
        return (reader.GetInt32(0), reader.GetInt64(1));
    }

    private async Task UpdateBudgetAsync(Guid installationId, int count, long bytes, DateTimeOffset nowUtc, CancellationToken ct)
    {
        await using var cmd = Command($"""
            UPDATE "{_schema}".admission_budget SET unsettled_count = @count, unsettled_bytes = @bytes, updated_at_utc = @at
            WHERE installation_id = @inst
            """);
        cmd.Parameters.Add(new("inst", NpgsqlDbType.Uuid) { Value = installationId });
        cmd.Parameters.Add(new("count", NpgsqlDbType.Integer) { Value = count });
        cmd.Parameters.Add(new("bytes", NpgsqlDbType.Bigint) { Value = bytes });
        cmd.Parameters.Add(new("at", NpgsqlDbType.TimestampTz) { Value = nowUtc.ToUniversalTime() });
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static (string ScopeKind, Guid TenantKey) ScopeColumns(MessageScope scope) =>
        scope.Kind == "system" ? ("system", Guid.Empty) : ("tenant", scope.TenantId!.Value);

    private static void BindKey(NpgsqlCommand cmd, PublicationReservationKey key, string scopeKind, Guid tenantKey)
    {
        cmd.Parameters.Add(new("inst", NpgsqlDbType.Uuid) { Value = key.InstallationId });
        cmd.Parameters.Add(new("scope", NpgsqlDbType.Text) { Value = scopeKind });
        cmd.Parameters.Add(new("tenant", NpgsqlDbType.Uuid) { Value = tenantKey });
        cmd.Parameters.Add(new("op", NpgsqlDbType.Uuid) { Value = key.OperationId });
        cmd.Parameters.Add(new("step", NpgsqlDbType.Uuid) { Value = key.StepId });
        cmd.Parameters.Add(new("ver", NpgsqlDbType.Bigint) { Value = key.StepVersion });
        cmd.Parameters.Add(new("type", NpgsqlDbType.Text) { Value = key.TypeId });
    }

    private NpgsqlCommand Command(string sql) => new(sql, _connection, _root) { CommandTimeout = 5 };
}
