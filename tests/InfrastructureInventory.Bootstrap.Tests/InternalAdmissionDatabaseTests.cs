using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Kordra.Api;
using Kordra.BuildingBlocks.Security;
using Kordra.Modules.AuditCompliance.Infrastructure;
using Kordra.Modules.Messaging.Contracts;
using Kordra.Modules.Messaging.Infrastructure.Persistence;
using Kordra.Modules.Messaging.Infrastructure.Serialization;
using Kordra.Modules.WorkflowOrchestration.Contracts;
using Kordra.Modules.WorkflowOrchestration.Domain;
using Kordra.Modules.WorkflowOrchestration.Infrastructure;
using Kordra.Modules.WorkflowOrchestration.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Wolverine.Runtime;
using Xunit;

namespace Kordra.InfrastructureInventory.Bootstrap.Tests;

/// <summary>
/// 12.3d-2 on actual PostgreSQL through loopback mutual TLS (operation-gated; the same ADR-0025 approval manifest, disposable
/// database and run-scoped roles as the 12.3b start case, whose exported SQL it reuses). After an admitted start, the worker
/// client asks the internal listener for a permit: the API root re-evaluates the current owner facts under the fence and issues
/// the permit pinned to the presented certificate, with its AUD intent and authority floor in the same commit. An exact replay
/// returns the same permit without a second AUD; the same request id for another operation conflicts; an unbound transition is
/// refused; once the pin's registry window has passed the request is refused although the certificate still passes TLS (the
/// registry is re-checked on every request, never cached); and an unavailable database fails closed with nothing written.
/// </summary>
[Collection(LocalHostEnvironmentCollection.Name)]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class InternalAdmissionDatabaseTests
{
    private const string ManifestVariable = "KORDRA_WFL_AUTHORITY_MANIFEST";
    private const string LocatorVariable = "KORDRA_WFL_AUTHORITY_CONNECTION_STRING";
    private static Guid CaseId => WorkflowStartOwnerFixture.CaseId;
    private static string Schema => WorkflowStartOwnerFixture.Schema;

    [WorkflowAuthorityDatabaseFact]
    public async Task AWorkerObtainsAPinnedPermitOverMutualTlsOnlyWhileItsPinIsCurrent()
    {
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(150)); var ct = budget.Token;
        var locator = Environment.GetEnvironmentVariable(LocatorVariable) ?? throw new InvalidOperationException("Exact fixture locator required.");
        var builder = new NpgsqlConnectionStringBuilder(locator);
        Assert.Equal("127.0.0.1", builder.Host); Assert.Equal(5432, builder.Port);
        Assert.Equal(IsolatedWorkflowFixture.ExpectedDatabase, builder.Database); Assert.Equal("kordra_test", builder.Username);
        using var approval = JsonDocument.Parse(File.ReadAllBytes(Environment.GetEnvironmentVariable(ManifestVariable)!));
        Assert.Equal("approved_for_execution", approval.RootElement.GetProperty("status").GetString());
        var suffix = approval.RootElement.GetProperty("suffix").GetString()!;
        var scripts = WorkflowAuthorityStartDatabaseTests.Scripts(suffix);
        foreach (var (name, sql) in scripts)
            Assert.Equal(approval.RootElement.GetProperty("sha256").GetProperty(name).GetString(),
                Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sql))));
        await using var setup = IsolatedWorkflowFixture.Connection(locator, CaseId); await setup.OpenAsync(ct);
        Assert.Equal(0L, await Scalar<long>(setup, $"SELECT count(*) FROM pg_namespace WHERE nspname IN ('{Schema}', 'iam_workflow', 'app')", ct));
        using var host = WorkflowTransactionSchemaTests.BuildNativeProfile(locator, Schema);
        using var pki = new InternalAdmissionTestPki(CaseId);
        var created = false; var started = false;
        WorkflowStartOwnerFixture? owners = null; WebApplication? listener = null;
        var auditConnections = new List<NpgsqlConnection>();
        try
        {
            await using (var ddl = await setup.BeginTransactionAsync(ct))
            {
                await Execute(setup, "CREATE SCHEMA " + Schema, ct, ddl);
                foreach (var (_, script) in scripts.Where(x => x.Key != "cleanup.sql")) await Execute(setup, script, ct, ddl);
                await ddl.CommitAsync(ct); created = true;
            }
            // Offline owner manifest (D6): the API root login is the installation's API service.
            await Manifest(setup, Guid.NewGuid(), "api", "kordra_test", Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)), "1 hour", "[]", ct);
            var gate = new FairAsyncReaderWriterAdmissionGate();
            owners = await WorkflowStartOwnerFixture.SeedAsync(locator, gate, ct);
            await host.StartAsync(ct); started = true;
            var specification = await AdmittedStartAsync(locator, owners, gate, host.Services.GetRequiredService<IWolverineRuntime>(), ct);
            Guid step;
            await using (var workflow = IsolatedWorkflowFixture.CreateOriginalBindingFixture(setup, CaseId))
                step = await workflow.Set<WorkflowStepRecord>().Where(x => x.InstanceId == specification.InstanceId && x.Ordinal == 0)
                    .Select(x => x.StepId).SingleAsync(ct);

            // The worker service: bound to checkpoint transitions of this environment, pinned to the test worker certificate for a
            // short registry window (the certificate itself stays valid for 30 minutes).
            await Manifest(setup, pki.ServiceId, "worker", OwnerFunctionPoc.Role("kordra_worker_runtime", suffix), pki.WorkerPin, "25 seconds",
                JsonSerializer.Serialize(new[] { new Dictionary<string, object> { ["tenant_id"] = CaseId, ["environment_id"] = owners.EnvironmentId,
                    ["template_id"] = WorkflowSpecification.TemplateId, ["template_version"] = WorkflowSpecification.TemplateVersion,
                    ["transition_kind"] = "checkpoint" } }), ct);

            var databaseDown = false;
            var admission = WorkflowPermitAdmissionTransaction.CreateIsolatedTest(CaseId, async token =>
            {
                if (Volatile.Read(ref databaseDown)) throw new NpgsqlException("Fixture database unavailable.");
                var connection = IsolatedWorkflowFixture.Connection(locator, CaseId);
                try { await connection.OpenAsync(token); return connection; }
                catch { await connection.DisposeAsync(); throw; }
            }, owners.PermitIssuer(), gate, new AuditAppendStore(new AuditContexts(locator, auditConnections)), owners.Clock);
            listener = InternalAdmissionListener.Build(pki.Settings(new IPEndPoint(IPAddress.Loopback, 0)), admission, gate, owners.Clock);
            await listener.StartAsync(ct);
            var endpoint = new Uri(listener.Urls.Single());
            using var client = new WorkflowAdmissionClient(WorkerCredentialFile.Load(pki.WriteWorkerCredential(endpoint)), () => DateTimeOffset.UtcNow);

            var call = new WorkflowAdmissionCall(Guid.NewGuid(), CaseId, specification.InstanceId, step, Guid.NewGuid(), 1,
                specification.SpecificationHash, "checkpoint", Guid.NewGuid(), 0);
            var epoch = await Scalar<long>(setup, $"SELECT epoch FROM iam_workflow.authority_fences WHERE installation_id = '{CaseId}'", ct);
            var issued = await client.AdmitAsync(call, ct);
            Assert.Equal(("issued", (Guid?)call.RequestId, 1, epoch), (issued.Status, issued.PermitId, issued.Attempt, issued.AuthorityEpoch));
            Assert.Equal(1L, await Scalar<long>(setup, $"SELECT count(*) FROM iam_workflow.permits WHERE permit_id = '{call.RequestId}' " +
                $"AND service_id = '{pki.ServiceId}' AND spki_sha256 = '{pki.WorkerPin}' AND operation_id = '{call.OperationId}' " +
                $"AND instance_id = '{specification.InstanceId}' AND step_id = '{step}'", ct));
            Assert.Equal(1, await AuditCount(setup, call.RequestId, ct));
            Assert.Equal(1L, await Scalar<long>(setup, $"SELECT count(*) FROM app.iam_authority_clock_floors WHERE installation_id = '{CaseId}'", ct));

            // Exact replay: the same permit, nothing new written.
            var replay = await client.AdmitAsync(call, ct);
            Assert.Equal((issued.Status, issued.PermitId, issued.Attempt, issued.AuthorityEpoch, issued.ExpiresAtUtc),
                (replay.Status, replay.PermitId, replay.Attempt, replay.AuthorityEpoch, replay.ExpiresAtUtc));
            Assert.Equal(1, await AuditCount(setup, call.RequestId, ct));
            // The same request id for another operation conflicts; an unbound transition is refused. Neither writes.
            var conflict = await client.AdmitAsync(call with { OperationId = Guid.NewGuid() }, ct);
            Assert.Equal(("denied", "permit_conflict"), (conflict.Status, conflict.ReasonCode));
            var unbound = await client.AdmitAsync(call with { RequestId = Guid.NewGuid(), OperationId = Guid.NewGuid(), TransitionKind = "admit" }, ct);
            Assert.Equal(("denied", "service_not_admitted"), (unbound.Status, unbound.ReasonCode));
            Assert.Equal(1L, await Scalar<long>(setup, $"SELECT count(*) FROM iam_workflow.permits WHERE instance_id = '{specification.InstanceId}'", ct));

            // Once the registry window has passed, both an exact replay and a fresh request with the still-valid
            // certificate are refused: the pin is re-checked under the fence before replay lookup.
            for (var poll = 0; poll < 80 && !await Scalar<bool>(setup, "SELECT clock_timestamp() >= max(not_after) FROM iam_workflow.service_pins " +
                     $"WHERE service_id = '{pki.ServiceId}'", ct); poll++)
                await Task.Delay(500, ct);
            var expiredReplay = await client.AdmitAsync(call, ct);
            Assert.Equal(("denied", "pin_not_current"), (expiredReplay.Status, expiredReplay.ReasonCode));
            var expired = await client.AdmitAsync(call with { RequestId = Guid.NewGuid(), OperationId = Guid.NewGuid() }, ct);
            Assert.Equal(("denied", "pin_not_current"), (expired.Status, expired.ReasonCode));

            // An unavailable database fails closed and leaves admission open; nothing is written.
            Volatile.Write(ref databaseDown, true);
            var down = await client.AdmitAsync(call with { RequestId = Guid.NewGuid(), OperationId = Guid.NewGuid() }, ct);
            Assert.Equal(("unavailable", "unavailable"), (down.Status, down.ReasonCode));
            Assert.Equal(1L, await Scalar<long>(setup, $"SELECT count(*) FROM iam_workflow.permits WHERE instance_id = '{specification.InstanceId}'", ct));
            // Issuing permits never advances the epoch.
            Assert.Equal(epoch, await Scalar<long>(setup, $"SELECT epoch FROM iam_workflow.authority_fences WHERE installation_id = '{CaseId}'", ct));
            Assert.False(gate.IsClosed);
        }
        finally
        {
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            if (listener is not null) { await listener.StopAsync(cleanup.Token); await listener.DisposeAsync(); }
            foreach (var connection in auditConnections) await connection.DisposeAsync();
            if (owners is not null) await owners.DisposeAsync();
            if (started) await host.StopAsync(cleanup.Token);
            if (created) await Execute(setup, scripts["cleanup.sql"], cleanup.Token);
        }
    }

    /// <summary>The 12.3b admitted start (commit mode): WFL start, IAM delegation generation 1, AUD, floor and publication.</summary>
    private static async Task<WorkflowSpecification> AdmittedStartAsync(string locator, WorkflowStartOwnerFixture owners,
        FairAsyncReaderWriterAdmissionGate gate, IWolverineRuntime runtime, CancellationToken ct)
    {
        var requestId = Guid.NewGuid();
        var deadline = DateTimeOffset.UtcNow.AddMinutes(3);
        await using var held = await gate.AcquireReadAsync(ct);
        var admitted = await owners.Reader.ReadUnderAdmissionAsync(owners.Session, owners.Selection, requestId, Guid.NewGuid(), ct);
        Assert.NotNull(admitted);
        var command = admitted.BindCommand(deadline, "synthetic-internal-admission");
        var now = DateTimeOffset.UtcNow;
        WorkflowSpecification? spec = null;
        WorkflowSpecification Allocate() => spec = new WorkflowSpecification(CaseId, CaseId, Guid.NewGuid(), requestId, owners.ProjectId,
            owners.ApplicationId, owners.EnvironmentId, owners.TargetId, owners.ReleaseId, 1, owners.Selection.ReleaseHash,
            WorkflowEnvironment.Test, now, deadline, now.AddSeconds(30));
        await using var connection = IsolatedWorkflowFixture.Connection(locator, CaseId); await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var root = await IsolatedWorkflowFixture.CreateAuthorityStartTestAsync(connection, transaction, CaseId,
            new MessageContext(runtime), gate, ct);
        var result = await root.StageAdmittedAuthorityStartAsync(admitted, owners.Reader, owners.Session, deadline,
            "synthetic-internal-admission", Allocate, now, owners.Principals, ct);
        Assert.False(result.Start.Duplicate); Assert.NotNull(spec); Assert.NotNull(result.Delegation);
        await root.StageAuditAsync(admitted.CreateMutationAudit(spec, command, Guid.NewGuid()), ct);
        await root.StageClockFloorAsync(now, ct);
        await using var workflow = IsolatedWorkflowFixture.CreateOriginalBindingFixture(connection, CaseId);
        await workflow.Database.UseTransactionAsync(transaction, ct);
        var step = await workflow.Set<WorkflowStepRecord>().Where(x => x.InstanceId == spec.InstanceId && x.Ordinal == 0)
            .Select(x => x.StepId).SingleAsync(ct);
        var registry = WorkflowWakePublication.CreateRegistry(new Refuse()); var codec = new MessageEnvelopeCodec(registry);
        var payload = new WorkflowTransitionRequestedV1(spec.InstanceId, step, 1, 1, requestId,
            spec.SpecificationHash, WorkflowSpecification.TemplateHash, WorkflowTransitionKind.Checkpoint, null, null);
        using var bytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(bytes)) new WorkflowTransitionRequestedCodec().Write(writer, payload);
        var binding = new MessageBinding(new(CaseId, MessageScope.Tenant(CaseId), requestId, step, 1,
            WorkflowWakePublication.TypeId), 1, new("workflow", spec.InstanceId), now, now.AddSeconds(120));
        var wire = codec.Write(binding, new(Guid.NewGuid(), requestId, Guid.NewGuid()), bytes.ToArray());
        await root.StagePublicationAsync(registry, codec.Read(wire, MessageEnvelopeCodec.ContentType, CaseId, MessageScope.Tenant(CaseId), now), now, ct);
        Assert.Equal(WorkflowCommitDisposition.Committed, await root.CommitAsync(ct));
        return spec;
    }

    private static Task Manifest(NpgsqlConnection setup, Guid service, string kind, string login, string pin, string window, string bindings,
        CancellationToken ct) =>
        Execute(setup, "SELECT * FROM iam_workflow.apply_service_manifest(@sha, 'bootstrap', @installation, @service, @kind, @login::name, @pin, " +
            $"clock_timestamp() - interval '1 minute', clock_timestamp() + interval '{window}', @bindings::jsonb, @audit)", ct, null,
            ("sha", Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32))), ("installation", CaseId), ("service", service),
            ("kind", kind), ("login", login), ("pin", pin), ("bindings", bindings), ("audit", Guid.NewGuid()));

    private static async Task<int> AuditCount(NpgsqlConnection setup, Guid intent, CancellationToken ct)
    {
        await using var audit = IsolatedWorkflowFixture.AuditContext(setup, CaseId);
        return await audit.Set<AuditEntry>().CountAsync(x => x.IntentId == intent, ct);
    }

    private static async Task Execute(NpgsqlConnection connection, string sql, CancellationToken ct, NpgsqlTransaction? root = null,
        params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection, root) { CommandTimeout = 5 };
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<T> Scalar<T>(NpgsqlConnection connection, string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(ct))!;
    }

    /// <summary>AUD lookups over the isolated case schema, one fixture connection per context (disposed by the test).</summary>
    private sealed class AuditContexts(string locator, List<NpgsqlConnection> connections) : IDbContextFactory<AuditDbContext>
    {
        public AuditDbContext CreateDbContext()
        {
            var connection = IsolatedWorkflowFixture.Connection(locator, CaseId);
            lock (connections) connections.Add(connection);
            return IsolatedWorkflowFixture.AuditContext(connection, CaseId);
        }
    }

    private sealed class Refuse : IMessageConsumer<WorkflowTransitionRequestedV1>
    { public ValueTask HandleAsync(WorkflowTransitionRequestedV1 message, CancellationToken ct) => throw new InvalidOperationException("No fixture listener."); }
}
