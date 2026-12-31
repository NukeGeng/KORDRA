using System.Net;
using Kordra.Modules.IdentityAccess.Contracts;
using Kordra.Modules.Messaging.Infrastructure.Persistence;

namespace Kordra.Api;

public sealed record WorkflowActivationCheck(
    IAuthorityFence AuthorityFence,
    InternalListenerSettings InternalListener,
    StorageHealthObservation? StorageHealth,
    string ExpectedMsgReservationSha256,
    DateTimeOffset NowUtc);

/// <summary>
/// 12.3f explicit pre-activation guard (ADR-0022, Worker Authority v1, 12.3c D3/D6):
/// refuses workflow/worker activation unless every registered invalidating writer and restore operation is covered,
/// the authority fence is Enforced, the internal mTLS listener is non-wildcard, storage health is fresh (&lt;= 5 s),
/// and the compiled MSG reservation schema hash matches the operator manifest.
/// </summary>
public static class WorkflowActivationGate
{
    public static void RequireReadyForActivation(WorkflowActivationCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        AuthorityWriterRegistry.RequireEnforcedCoverage();
        if (check.AuthorityFence is null || check.AuthorityFence.Mode != AuthorityFenceMode.Enforced)
            throw new InvalidOperationException("Workflow activation requires an Enforced authority fence.");
        if (check.InternalListener is null ||
            check.InternalListener.Endpoint.Address.Equals(IPAddress.Any) ||
            check.InternalListener.Endpoint.Address.Equals(IPAddress.IPv6Any) ||
            check.InternalListener.Endpoint.Port is < 1 or > 65535)
            throw new InvalidOperationException("Workflow activation requires an explicit non-wildcard internal mTLS listener.");
        if (!string.Equals(check.ExpectedMsgReservationSha256, OwnedMessagingReservationSchema.Sha256, StringComparison.Ordinal))
            throw new InvalidOperationException("Workflow activation requires exact compiled MSG reservation schema hash.");
        var storage = StorageHealthAdmissionGate.Evaluate(check.StorageHealth, check.InternalListener.InstallationId, check.NowUtc);
        if (storage != StorageAdmissionStatus.Healthy)
            throw new InvalidOperationException($"Workflow activation denied by storage health gate ({storage}).");
    }
}
