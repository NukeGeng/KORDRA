using Kordra.Modules.Messaging.Infrastructure.Persistence;

namespace Kordra.ControlWorker;

public sealed record WorkerReadinessSnapshot(
    bool LockHeld,
    bool IsDraining,
    bool HasUnresolvedUnknown,
    bool IssuerReady,
    bool ClockWithinTolerance,
    StorageAdmissionStatus StorageStatus,
    int ActiveInstances,
    int MaxActiveInstances);

public sealed record WorkerReadinessReport(bool Ready, IReadOnlyList<string> Reasons);

/// <summary>
/// Fail-closed ControlWorker readiness evaluation (Worker Authority v1 §Host lifecycle và compatibility).
/// Liveness is never sufficient: issuer availability, clock floor tolerance (&lt;= 1 s), fresh storage health (&lt;= 5 s),
/// exclusive lock custody, unresolved Unknown custody, and drain state must all pass for every transition.
/// The active-instance cap applies only to new-instance admissions (<c>newInstanceAdmission: true</c>) so existing
/// instances can always finish timers, cancellations, and terminal transitions to free capacity.
/// </summary>
public static class WorkerReadinessGate
{
    public static readonly TimeSpan MaximumClockLag = TimeSpan.FromSeconds(1);

    public static bool IsClockWithinTolerance(DateTimeOffset persistedFloorUtc, DateTimeOffset hostUtc) =>
        hostUtc != default &&
        (persistedFloorUtc == default || persistedFloorUtc.ToUniversalTime() <= hostUtc.ToUniversalTime() + MaximumClockLag);

    public static WorkerReadinessReport Evaluate(WorkerReadinessSnapshot snapshot, bool newInstanceAdmission = false)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var reasons = new List<string>();
        if (!snapshot.LockHeld) reasons.Add("lock_not_held");
        if (snapshot.IsDraining) reasons.Add("worker_draining");
        if (snapshot.HasUnresolvedUnknown) reasons.Add("unresolved_unknown_custody");
        if (!snapshot.ClockWithinTolerance) reasons.Add("clock_regression");
        if (snapshot.StorageStatus != StorageAdmissionStatus.Healthy) reasons.Add("storage_" + snapshot.StorageStatus.ToString().ToLowerInvariant());
        if (newInstanceAdmission && snapshot.ActiveInstances >= snapshot.MaxActiveInstances) reasons.Add("active_instance_cap_reached");
        if (!snapshot.IssuerReady) reasons.Add("issuer_unavailable");
        return new(reasons.Count == 0, reasons);
    }
}
