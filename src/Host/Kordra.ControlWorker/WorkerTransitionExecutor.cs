using System.Data;
using Kordra.Modules.AuditCompliance.Contracts;
using Kordra.Modules.AuditCompliance.Infrastructure;
using Kordra.Modules.IdentityAccess.Infrastructure;
using Kordra.Modules.WorkflowOrchestration.Contracts;
using Kordra.Modules.WorkflowOrchestration.Domain;
using Kordra.Modules.WorkflowOrchestration.Infrastructure;
using Kordra.Modules.WorkflowOrchestration.Infrastructure.Persistence;
using Npgsql;

namespace Kordra.ControlWorker;

/// <summary>Worker-side admission RPC abstraction (backed by <see cref="WorkflowAdmissionClient"/> in runtime).</summary>
public interface IWorkerAdmissionRequester
{
    Task<bool> CheckReadyAsync(CancellationToken ct = default);
    Task<WorkflowAdmissionResponse> AdmitAsync(WorkflowAdmissionCall call, CancellationToken ct = default);
}

public sealed class HttpWorkerAdmissionRequester(WorkflowAdmissionClient client) : IWorkerAdmissionRequester
{
    public Task<bool> CheckReadyAsync(CancellationToken ct = default) => client.CheckReadyAsync(ct);
    public Task<WorkflowAdmissionResponse> AdmitAsync(WorkflowAdmissionCall call, CancellationToken ct = default) => client.AdmitAsync(call, ct);
}

public sealed record WorkerTransitionWorkItem(
    Guid RequestId,
    WorkflowIdentity Identity,
    Guid StepId,
    Guid OperationId,
    long ExpectedVersion,
    string SpecificationHash,
    string TransitionKind,
    WorkflowState NextState,
    AuditIntent AuditIntent)
{
    public bool IsNewInstanceAdmission => string.Equals(TransitionKind, "admit", StringComparison.Ordinal);
}

public enum WorkerTransitionStatus
{
    Committed,
    Duplicate,
    NotReady,
    Denied,
    IssuerUnavailable,
    Conflict,
    Unavailable,
    Unknown
}

public sealed record WorkerTransitionResult(WorkerTransitionStatus Status, long ResultingVersion = 0, string? ReasonCode = null);

public interface IWorkerTransitionRootExecutor
{
    Task<WorkerTransitionResult> ExecuteOnRootAsync(WorkerTransitionWorkItem item, Guid permitId, Guid bootId,
        long custodyEpoch, DateTimeOffset admittedUtc, CancellationToken ct, Action? onBeforeCommit = null);
}

/// <summary>
/// 12.3e worker transition coordinator (Worker Authority v1 §Linearization):
/// 1. Check readiness/custody with NO DB transaction open.
/// 2. Call internal API mTLS admission OUTSIDE any DB transaction to obtain a short-lived permit locator (&lt;= 2 s TTL).
/// 3. On denied/unavailable (API outage), fail closed without opening a DB root.
/// 4. On issued, open ONE PostgreSQL root (READ COMMITTED, monotonic 2 s budget) executing fence → consume_permit →
///    wfl.stage_transition → app.aud_append_bound_intent → iam_workflow.advance_floor → commit.
/// 5. On Unknown commit outcome, latch custody closed permanently until stopped reconciliation.
/// </summary>
public sealed class WorkerTransitionExecutor(
    WorkerCustodyCoordinator custody,
    IWorkerAdmissionRequester admission,
    IWorkerTransitionRootExecutor rootExecutor,
    Func<bool, CancellationToken, Task<WorkerReadinessReport>> readinessCheck,
    Func<DateTimeOffset> clock)
{
    private static readonly TimeSpan RootBudget = TimeSpan.FromSeconds(2);

    public async Task<WorkerTransitionResult> ExecuteAsync(WorkerTransitionWorkItem item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Identity.InstallationId != custody.InstallationId || item.OperationId == Guid.Empty ||
            item.StepId == Guid.Empty || item.RequestId == Guid.Empty)
            return new(WorkerTransitionStatus.Denied, ReasonCode: "invalid_work_item");

        using var slot = await custody.TryEnterOperationAsync(ct).ConfigureAwait(false);
        if (slot is null) return new(WorkerTransitionStatus.NotReady, ReasonCode: "custody_closed_or_saturated");

        var readiness = await readinessCheck(item.IsNewInstanceAdmission, ct).ConfigureAwait(false);
        if (!readiness.Ready)
            return new(WorkerTransitionStatus.NotReady, ReasonCode: string.Join(",", readiness.Reasons));

        // Step 1: mTLS admission OUTSIDE any database transaction.
        var call = new WorkflowAdmissionCall(item.RequestId, item.Identity.TenantId, item.Identity.InstanceId,
            item.StepId, item.OperationId, item.ExpectedVersion, item.SpecificationHash, item.TransitionKind,
            custody.BootId, custody.CustodyEpoch);
        var permit = await admission.AdmitAsync(call, ct).ConfigureAwait(false);
        if (permit.Status == "denied")
            return new(WorkerTransitionStatus.Denied, ReasonCode: permit.ReasonCode ?? "denied");
        if (permit.Status != "issued" || permit.PermitId is not { } permitId || permitId == Guid.Empty)
            return new(WorkerTransitionStatus.IssuerUnavailable, ReasonCode: permit.ReasonCode ?? "unavailable");

        // Step 2: Single atomic root under monotonic 2 s budget with write-ahead pre-commit custody marker.
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(RootBudget);
        var commitWindowEntered = false;
        var result = await rootExecutor.ExecuteOnRootAsync(item, permitId, custody.BootId, custody.CustodyEpoch,
            clock().ToUniversalTime(), budget.Token, () =>
            {
                custody.BeginAmbiguousCommit(item.OperationId);
                commitWindowEntered = true;
            }).ConfigureAwait(false);
        if (commitWindowEntered && result.Status is WorkerTransitionStatus.Committed or WorkerTransitionStatus.Duplicate)
            custody.CompleteConfirmedCommit(item.OperationId);
        else if (result.Status == WorkerTransitionStatus.Unknown)
            custody.MarkUnknownCommit(item.OperationId);
        return result;
    }
}

/// <summary>
/// Least-privilege PostgreSQL root executor for Kordra.ControlWorker using only approved owner-scoped SECURITY DEFINER ports:
/// <see cref="WorkflowAuthorityFunctionPort"/>, <see cref="WorkflowTransitionFunctionPort"/> and
/// <see cref="AuditBoundAppendFunctionPort"/>. Never touches raw owner tables or provider secrets.
/// </summary>
public sealed class PostgresWorkerTransitionRootExecutor(string connectionString, Guid installationId) : IWorkerTransitionRootExecutor
{
    public async Task<WorkerTransitionResult> ExecuteOnRootAsync(WorkerTransitionWorkItem item, Guid permitId, Guid bootId,
        long custodyEpoch, DateTimeOffset admittedUtc, CancellationToken ct, Action? onBeforeCommit = null)
    {
        var commitAttempted = false;
        try
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);
            await using var root = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);

            var iam = new WorkflowAuthorityFunctionPort(connection, root);
            var wfl = new WorkflowTransitionFunctionPort(connection, root);
            var aud = new AuditBoundAppendFunctionPort(connection, root);

            _ = await iam.AcquireFenceAsync(installationId, ct).ConfigureAwait(false);
            var consumed = await iam.ConsumePermitAsync(new WorkflowPermitClaim(permitId, item.OperationId,
                item.Identity.InstanceId, item.ExpectedVersion, item.SpecificationHash, bootId, custodyEpoch), ct).ConfigureAwait(false);
            if (consumed.TenantId != item.Identity.TenantId)
                return new(WorkerTransitionStatus.Denied, ReasonCode: "tenant_mismatch");

            var staged = await wfl.StageTransitionAsync(permitId, item.Identity, item.StepId, item.OperationId,
                item.SpecificationHash, item.ExpectedVersion, item.NextState, ct).ConfigureAwait(false);
            _ = await aud.AppendAsync(permitId, item.OperationId, item.SpecificationHash, item.AuditIntent, ct).ConfigureAwait(false);
            _ = await iam.AdvanceFloorAsync(installationId, admittedUtc, ct).ConfigureAwait(false);

            onBeforeCommit?.Invoke();
            commitAttempted = true;
            await root.CommitAsync(ct).ConfigureAwait(false);
            return new(staged.Duplicate ? WorkerTransitionStatus.Duplicate : WorkerTransitionStatus.Committed, staged.Version);
        }
        catch (PostgresException pg) when (!commitAttempted)
        {
            return MapOwnerError(pg.SqlState);
        }
        catch when (!commitAttempted)
        {
            return new(WorkerTransitionStatus.Unavailable, ReasonCode: "root_unavailable");
        }
        catch
        {
            return new(WorkerTransitionStatus.Unknown, ReasonCode: "commit_unknown");
        }
    }

    internal static WorkerTransitionResult MapOwnerError(string sqlState) => sqlState switch
    {
        "KD005" => new(WorkerTransitionStatus.Denied, ReasonCode: "epoch_mismatch"),
        "KD006" => new(WorkerTransitionStatus.Denied, ReasonCode: "permit_expired"),
        "KD007" => new(WorkerTransitionStatus.Denied, ReasonCode: "permit_not_consumed"),
        "KD008" => new(WorkerTransitionStatus.Unavailable, ReasonCode: "clock_floor_rejected"),
        "KD018" => new(WorkerTransitionStatus.Denied, ReasonCode: "delegation_not_current"),
        "KD001" or "KD002" or PostgresErrorCodes.InsufficientPrivilege => new(WorkerTransitionStatus.Denied, ReasonCode: "scope_denied"),
        "KD104" or "KD109" => new(WorkerTransitionStatus.Conflict, ReasonCode: "version_or_authority_conflict"),
        _ => new(WorkerTransitionStatus.Unavailable, ReasonCode: "owner_unavailable")
    };
}
