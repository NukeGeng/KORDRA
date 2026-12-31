using Kordra.Modules.Messaging.Contracts;
using Kordra.Modules.Messaging.Infrastructure.Persistence;
using Xunit;

namespace Kordra.ControlWorker.Tests;

/// <summary>
/// CAP01 / 12.3e offline tests for the MSG logical publication-admission reservation ledger and fail-closed storage health gate
/// (Worker Authority v1 §Transaction isolation và admission capacity).
/// </summary>
public sealed class PublicationReservationLedgerTests
{
    private static readonly Guid Installation = Guid.NewGuid();
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    private static StorageHealthObservation HealthyStorage(DateTimeOffset? observed = null) =>
        new(Installation, Healthy: true, FreeBytes: 10L * 1024 * 1024 * 1024, MinimumFreeBytes: 1L * 1024 * 1024 * 1024,
            ObservedAtUtc: observed ?? Now.AddSeconds(-2));

    private static PublicationReservationKey Key(Guid? op = null) =>
        new(Installation, MessageScope.Tenant(Tenant), op ?? Guid.NewGuid(), Guid.NewGuid(), 1, "kordra.wfl.transition.requested.v1");

    [Fact]
    public void ReservationSchemaIsAdditiveNonDestructiveAndGrantsBoundedPrivileges()
    {
        var sql = OwnedMessagingReservationSchema.TablesSql;
        Assert.Equal("msg-reservation-v1", OwnedMessagingReservationSchema.Revision);
        Assert.Equal(64, OwnedMessagingReservationSchema.Sha256.Length);
        foreach (var forbidden in new[] { "DROP ", "TRUNCATE", "DELETE FROM", "CREATE ROLE", "SUPERUSER" })
            Assert.DoesNotContain(forbidden, sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CHECK (unsettled_count BETWEEN 0 AND 1000)", sql);
        Assert.Contains("CHECK (unsettled_bytes BETWEEN 0 AND 33554432)", sql);
        Assert.Contains("GRANT SELECT, INSERT, UPDATE (status, settled_at_utc) ON TABLE msg.publication_reservations TO kordra_msg_runtime;",
            OwnedMessagingReservationSchema.AclSql);
        Assert.DoesNotContain("DELETE", OwnedMessagingReservationSchema.AclSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DuplicateSameKeyDoesNotDoubleChargeAndChangedHashConflicts()
    {
        var ledger = new InMemoryPublicationReservationLedger(Installation);
        var key = Key();
        var hash = new string('a', 64);

        var first = ledger.Reserve(key, hash, 4096, HealthyStorage(), Now);
        Assert.Equal((ReservationDisposition.Reserved, 1, 4096L), (first.Disposition, first.UnsettledCount, first.UnsettledBytes));

        var duplicate = ledger.Reserve(key, hash, 4096, HealthyStorage(), Now.AddSeconds(1));
        Assert.Equal((ReservationDisposition.DuplicateSameKey, 1, 4096L), (duplicate.Disposition, duplicate.UnsettledCount, duplicate.UnsettledBytes));

        var conflict = ledger.Reserve(key, new string('b', 64), 4096, HealthyStorage(), Now.AddSeconds(1));
        Assert.Equal((ReservationDisposition.HashConflict, 1, 4096L), (conflict.Disposition, conflict.UnsettledCount, conflict.UnsettledBytes));
    }

    [Fact]
    public void HardCountCapOf1000AndUnknownRetainsBudgetUntilExplicitSettlement()
    {
        var ledger = new InMemoryPublicationReservationLedger(Installation);
        var keys = new List<(PublicationReservationKey Key, string Hash)>();
        for (var i = 0; i < OwnedMessagingReservationSchema.MaximumUnsettledPublications; i++)
        {
            var k = Key();
            var h = i.ToString("x64");
            var res = ledger.Reserve(k, h, 1024, HealthyStorage(), Now);
            Assert.Equal(ReservationDisposition.Reserved, res.Disposition);
            keys.Add((k, h));
        }

        // 1,001st unsettled publication is refused even hours later (no time-based expiry for Unknown).
        var overCap = ledger.Reserve(Key(), new string('f', 64), 1024, HealthyStorage(Now.AddHours(6).AddSeconds(-1)), Now.AddHours(6));
        Assert.Equal(ReservationDisposition.CountQuotaExceeded, overCap.Disposition);
        Assert.Equal(1000, ledger.UnsettledCount);

        // Wrong hash cannot settle; exact terminal evidence settles and frees exactly one slot.
        Assert.Equal(SettlementDisposition.HashConflict, ledger.Settle(keys[0].Key, new string('e', 64)).Disposition);
        var settled = ledger.Settle(keys[0].Key, keys[0].Hash);
        Assert.Equal((SettlementDisposition.Settled, 999, 999L * 1024), (settled.Disposition, settled.UnsettledCount, settled.UnsettledBytes));
        Assert.Equal(SettlementDisposition.AlreadySettled, ledger.Settle(keys[0].Key, keys[0].Hash).Disposition);

        var admitted = ledger.Reserve(Key(), new string('c', 64), 2048, HealthyStorage(), Now);
        Assert.Equal((ReservationDisposition.Reserved, 1000, 999L * 1024 + 2048), (admitted.Disposition, admitted.UnsettledCount, admitted.UnsettledBytes));
    }

    [Fact]
    public void HardByteCapOf32MiBBlocksOverflowAndStorageHealthFailsClosed()
    {
        var ledger = new InMemoryPublicationReservationLedger(Installation);
        var half = OwnedMessagingReservationSchema.MaximumUnsettledBytes / 2;
        Assert.Equal(ReservationDisposition.Reserved, ledger.Reserve(Key(), new string('1', 64), half, HealthyStorage(), Now).Disposition);
        Assert.Equal(ReservationDisposition.Reserved, ledger.Reserve(Key(), new string('2', 64), half, HealthyStorage(), Now).Disposition);
        Assert.Equal(ReservationDisposition.ByteQuotaExceeded, ledger.Reserve(Key(), new string('3', 64), 1, HealthyStorage(), Now).Disposition);

        // Fresh storage <= 5s passes; > 5s stale, missing, unhealthy, wrong installation or low free space deny fail-closed.
        Assert.Equal(StorageAdmissionStatus.Healthy, StorageHealthAdmissionGate.Evaluate(HealthyStorage(Now.AddSeconds(-5)), Installation, Now));
        Assert.Equal(StorageAdmissionStatus.Stale, StorageHealthAdmissionGate.Evaluate(HealthyStorage(Now.AddSeconds(-6)), Installation, Now));
        Assert.Equal(StorageAdmissionStatus.Missing, StorageHealthAdmissionGate.Evaluate(null, Installation, Now));
        Assert.Equal(StorageAdmissionStatus.ScopeMismatch, StorageHealthAdmissionGate.Evaluate(HealthyStorage() with { InstallationId = Guid.NewGuid() }, Installation, Now));
        Assert.Equal(StorageAdmissionStatus.Unhealthy, StorageHealthAdmissionGate.Evaluate(HealthyStorage() with { Healthy = false }, Installation, Now));
        Assert.Equal(StorageAdmissionStatus.BelowFreeSpaceThreshold, StorageHealthAdmissionGate.Evaluate(HealthyStorage() with { FreeBytes = 512 }, Installation, Now));

        var freshLedger = new InMemoryPublicationReservationLedger(Installation);
        Assert.Equal(ReservationDisposition.StorageUnhealthy,
            freshLedger.Reserve(Key(), new string('4', 64), 100, HealthyStorage(Now.AddSeconds(-6)), Now).Disposition);
    }
}
