using DisposableTestBinding = (System.Guid RunId, string SourceSha256, string OperationManifestSha256, System.DateTimeOffset ExpiresAtUtc);
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Kordra.BuildingBlocks.Security;
using Kordra.Modules.AuditCompliance.Contracts;
using Kordra.Modules.AuditCompliance.Infrastructure;
using Kordra.Modules.IdentityAccess.Contracts;
using Kordra.Modules.IdentityAccess.Infrastructure;
using Kordra.Modules.WorkflowOrchestration.Domain;
using Kordra.Modules.WorkflowOrchestration.Infrastructure;
using Kordra.Modules.WorkflowOrchestration.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Kordra.Api;

/// <summary>Admits one internal permit request for an authenticated worker service.</summary>
public interface IWorkflowPermitAdmission
{
    Task<WorkflowPermitAdmissionResult> AdmitAsync(InternalServiceIdentity caller, InternalAdmissionRequest request,
        CancellationToken ct = default);
}

/// <summary>
/// 12.3d (D5, D9) inactive API-side permit root for the internal RPC; explicit isolated or disposable test targets only (no
/// route, DI registration or runtime composition). Order: admission read lease → root READ COMMITTED → authority fence → WFL
/// specification by installation, tenant and instance with the exact hash → <see cref="WorkflowPermitIssuer"/> (current facts,
/// then <c>issue_permit</c>, which checks the presented pin under the fence) → AUD intent "permit issued" on the same root →
/// IAM authority clock floor → commit. A result leaves only after the commit; any failure before it is <c>unavailable</c> with
/// nothing written, and an unknown commit closes admission. Denials write no AUD (D9). An exact replay returns the original
/// permit only when its AUD intent is durable, and commits nothing. The root is never held across network I/O.
/// </summary>
public sealed class WorkflowPermitAdmissionTransaction : IWorkflowPermitAdmission
{
    private readonly Guid installationId;
    private readonly Func<CancellationToken, Task<NpgsqlConnection>> connect;
    private readonly WorkflowPermitIssuer issuer;
    private readonly FairAsyncReaderWriterAdmissionGate admission;
    private readonly IAuditAppendPort audits;
    private readonly IAuthorityClock clock;
    private readonly DisposableTestBinding? profile;

    private WorkflowPermitAdmissionTransaction(Guid installationId, Func<CancellationToken, Task<NpgsqlConnection>> connect,
        WorkflowPermitIssuer issuer, FairAsyncReaderWriterAdmissionGate admission, IAuditAppendPort audits, IAuthorityClock clock,
        DisposableTestBinding? profile)
    {
        if (installationId == Guid.Empty) throw new ArgumentException("A trusted installation is required.", nameof(installationId));
        this.installationId = installationId;
        this.connect = connect ?? throw new ArgumentNullException(nameof(connect));
        this.issuer = issuer ?? throw new ArgumentNullException(nameof(issuer));
        this.admission = admission ?? throw new ArgumentNullException(nameof(admission));
        this.audits = audits ?? throw new ArgumentNullException(nameof(audits));
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.profile = profile;
    }

    /// <summary>Explicit isolated case target; <paramref name="connect"/> opens a connection of the installation's API service.</summary>
    public static WorkflowPermitAdmissionTransaction CreateIsolatedTest(Guid installationId,
        Func<CancellationToken, Task<NpgsqlConnection>> connect, WorkflowPermitIssuer issuer,
        FairAsyncReaderWriterAdmissionGate admission, IAuditAppendPort audits, IAuthorityClock clock) =>
        new(installationId, connect, issuer, admission, audits, clock, null);

    /// <summary>Explicit ADR-0025 disposable target; authority is still resolved from current owner stores.</summary>
    public static WorkflowPermitAdmissionTransaction CreateDisposableTest(Guid installationId,
        Func<CancellationToken, Task<NpgsqlConnection>> connect, WorkflowPermitIssuer issuer,
        FairAsyncReaderWriterAdmissionGate admission, IAuditAppendPort audits, IAuthorityClock clock, DisposableTestBinding profile) =>
        new(installationId, connect, issuer, admission, audits, clock, profile);

    public async Task<WorkflowPermitAdmissionResult> AdmitAsync(InternalServiceIdentity caller, InternalAdmissionRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(request);
        var permitRequest = new WorkflowPermitRequest(request.RequestId, caller.ServiceId, request.TenantId, request.InstanceId,
            request.StepId, request.OperationId, request.ExpectedVersion, request.SpecificationHash, WorkflowSpecification.TemplateHash,
            request.TransitionKind, request.BootId, request.CustodyEpoch, caller.SpkiSha256);
        FairAsyncReaderWriterAdmissionGate.AdmissionLease held;
        try { held = await admission.AcquireReadAsync(ct); }
        catch { return WorkflowPermitAdmissionResult.Unavailable(); }
        await using (held)
        {
            NpgsqlConnection? connection = null;
            NpgsqlTransaction? root = null;
            AuditTransactionContext? audit = null;
            try
            {
                connection = await connect(ct);
                if (profile is { } selected) _ = WorkflowFixtureTarget.ValidateDisposableTest(connection, installationId, selected);
                root = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                var iam = new WorkflowAuthorityFunctionPort(connection, root);
                // Gate → root → fence before the specification and every authority fact (the issuer re-locks the same row).
                await iam.AcquireFenceAsync(installationId, ct);
                var specification = await SpecificationAsync(connection, root, request, ct);
                if (specification is null) return WorkflowPermitAdmissionResult.Denied("request_invalid");
                var issuance = await issuer.IssueUnderFenceAsync(connection, root, specification, permitRequest, ct);
                if (issuance.Permit is not { } permit) return Refusal(issuance.DenyReason);
                if (permit.Duplicate)
                {
                    // Exact replay: issue_permit already verified the active service, current certificate pin, and
                    // generation under the fence (and capped expires_at by the pin window). Nothing new commits;
                    // refuse already-expired permits and answer only when the original issue is durably audited.
                    var replayNow = clock.GetTrustedUtcNow();
                    await root.RollbackAsync(ct);
                    if (permit.ExpiresAtUtc <= replayNow) return WorkflowPermitAdmissionResult.Denied("authority_expired");
                    return (await audits.LookupAsync(permit.PermitId, ct)).Status == AuditLookupStatus.Found
                        ? WorkflowPermitAdmissionResult.Issued(permit) : WorkflowPermitAdmissionResult.Unavailable();
                }
                var now = clock.GetTrustedUtcNow();
                var occurred = new DateTimeOffset(now.UtcTicks - now.UtcTicks % 10, TimeSpan.Zero);
                audit = profile is { } auditProfile
                    ? await AuditTransactionContext.CreateDisposableIsolatedTestAsync(connection, root, installationId, auditProfile, ct)
                    : await AuditTransactionContext.CreateIsolatedTestAsync(connection, root, installationId, ct);
                if ((await audit.StageAsync(Intent(caller, specification, request, permit, occurred), ct)).Status !=
                    AuditTransactionStageStatus.Staged)
                    return WorkflowPermitAdmissionResult.Unavailable();
                await iam.AdvanceFloorAsync(installationId, occurred, ct);
                if (admission.IsClosed) return WorkflowPermitAdmissionResult.Unavailable();
                var outcome = await audit.CommitAsync(ct);
                if (outcome.Status == AuditAppendStatus.Durable) return WorkflowPermitAdmissionResult.Issued(permit);
                if (outcome.Status == AuditAppendStatus.Unknown)
                {
                    admission.Close();
                    return WorkflowPermitAdmissionResult.Unavailable("unknown");
                }
                return WorkflowPermitAdmissionResult.Unavailable();
            }
            catch when (audit is null || !audit.CommitAttempted)
            {
                return WorkflowPermitAdmissionResult.Unavailable();
            }
            catch
            {
                admission.Close();
                return WorkflowPermitAdmissionResult.Unavailable("unknown");
            }
            finally
            {
                if (audit is not null)
                {
                    if (!audit.CommitAttempted)
                    {
                        try { await audit.RollbackAsync(CancellationToken.None); }
                        catch { /* the root is rolled back by its disposal below */ }
                    }
                    await audit.DisposeAsync();
                }
                if (root is not null) await root.DisposeAsync();
                if (connection is not null) await connection.DisposeAsync();
            }
        }
    }

    /// <summary>Fixed denial codes pass through; every other refusal (fence, clock, owner availability) is unavailable.</summary>
    private static WorkflowPermitAdmissionResult Refusal(string? reason) =>
        reason is not null && InternalAdmissionWire.DenyCodes.Contains(reason)
            ? WorkflowPermitAdmissionResult.Denied(reason) : WorkflowPermitAdmissionResult.Unavailable();

    private async Task<WorkflowSpecification?> SpecificationAsync(NpgsqlConnection connection, NpgsqlTransaction root,
        InternalAdmissionRequest request, CancellationToken ct)
    {
        await using var workflow = profile is { } selected
            ? WorkflowDbContext.CreateDisposableTestFixture(connection, installationId, WorkflowDbContext.AuthorizationSchemaRevision, selected)
            : WorkflowDbContext.CreateAuthorizationFixture(connection, installationId);
        await workflow.Database.UseTransactionAsync(root, ct);
        var bytes = await workflow.Set<WorkflowInstanceRecord>().AsNoTracking().Where(x => x.InstallationId == installationId &&
            x.TenantId == request.TenantId && x.InstanceId == request.InstanceId).Select(x => x.Specification).SingleOrDefaultAsync(ct);
        if (bytes is null) return null;
        var specification = WorkflowSpecification.ReadCanonical(bytes);
        return specification.InstallationId == installationId && specification.TenantId == request.TenantId &&
            specification.InstanceId == request.InstanceId && specification.SpecificationHash == request.SpecificationHash
            ? specification : null;
    }

    private static AuditIntent Intent(InternalServiceIdentity caller, WorkflowSpecification specification,
        InternalAdmissionRequest request, WorkflowPermitIssued permit, DateTimeOffset occurred)
    {
        var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n',
            permit.PermitId.ToString("D"), permit.Attempt.ToString(CultureInfo.InvariantCulture),
            permit.AuthorityEpoch.ToString(CultureInfo.InvariantCulture), request.TransitionKind, request.StepId.ToString("D"),
            request.OperationId.ToString("D"), request.ExpectedVersion.ToString(CultureInfo.InvariantCulture), caller.SpkiSha256))));
        return new(1, permit.PermitId, request.RequestId, AuditIntentStage.Mutation, caller.ServiceId, specification.TenantId,
            specification.InstanceId, "workflow.permit", "environment", specification.EnvironmentId, null, permit.AuthorityEpoch,
            "workflow-permit-" + digest, occurred, request.RequestId);
    }
}
