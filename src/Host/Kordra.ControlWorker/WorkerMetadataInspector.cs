using Kordra.Modules.WorkflowOrchestration.Contracts;

namespace Kordra.ControlWorker;

public sealed record WorkerCustodyHeartbeat(
    Guid InstallationId,
    Guid BootId,
    long CustodyEpoch,
    bool IsDraining,
    bool HasUnresolvedUnknown,
    int InFlightOperations,
    int QueuedReceives,
    DateTimeOffset ObservedAtUtc);

/// <summary>
/// Read-only metadata operations permitted during API issuer outage (Worker Authority v1 §Service identity / §Linearization):
/// produces custody heartbeats and inspects due timers without ever minting permits or mutating business workflow state.
/// </summary>
public sealed class WorkerMetadataInspector(WorkerCustodyCoordinator custody, Func<DateTimeOffset> clock)
{
    public WorkerCustodyHeartbeat CaptureHeartbeat() =>
        new(custody.InstallationId, custody.BootId, custody.CustodyEpoch, custody.IsDraining,
            custody.HasUnresolvedUnknown, custody.InFlightOperations, custody.QueuedReceives, clock().ToUniversalTime());

    public IReadOnlyList<WorkflowDueTimerSnapshot> SelectDueTimers(IReadOnlyList<WorkflowDueTimerSnapshot> candidateTimers, int maxBatch = 16)
    {
        ArgumentNullException.ThrowIfNull(candidateTimers);
        if (maxBatch is < 1 or > ControlWorkerManifest.PilotMaxQueuedReceives)
            throw new ArgumentOutOfRangeException(nameof(maxBatch));
        var now = clock().ToUniversalTime();
        return candidateTimers
            .Where(t => t.Identity.InstallationId == custody.InstallationId && t.DueAtUtc <= now)
            .OrderBy(t => t.DueAtUtc)
            .Take(maxBatch)
            .ToArray();
    }
}
