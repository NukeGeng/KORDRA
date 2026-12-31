using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Kordra.Modules.AuditCompliance.Contracts;
using Kordra.Modules.Messaging.Infrastructure.Persistence;
using Kordra.Modules.WorkflowOrchestration.Contracts;
using Kordra.Modules.WorkflowOrchestration.Domain;
using Kordra.Modules.WorkflowOrchestration.Infrastructure;
using Xunit;

namespace Kordra.ControlWorker.Tests;

/// <summary>
/// 12.3e offline tests for Kordra.ControlWorker: private manifest &amp; TLS policy, single-active-holder lock, fail-closed
/// readiness gate, issuer-outage isolation (business transitions blocked while metadata stays readable), Unknown-commit
/// custody latch, and bounded SIGTERM drain (&lt;= 10 s).
/// </summary>
public sealed class ControlWorkerLifecycleTests
{
    private static readonly Guid Installation = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DatabasePolicyRequiresVerifyFullOnRemoteTargetsAndEnforcesLoopbackFlag()
    {
        ControlWorkerManifest.ValidateDatabaseConnectionString("Host=127.0.0.1;Port=5432;Database=kordra;Username=kordra_worker_runtime", allowLoopbackDatabase: true);
        Assert.Throws<InvalidOperationException>(() =>
            ControlWorkerManifest.ValidateDatabaseConnectionString("Host=127.0.0.1;Port=5432;Database=kordra;Username=kordra_worker_runtime", allowLoopbackDatabase: false));
        Assert.Throws<InvalidOperationException>(() =>
            ControlWorkerManifest.ValidateDatabaseConnectionString("Host=10.20.30.40;Port=5432;Database=kordra;Username=kordra_worker_runtime;SSL Mode=Require", allowLoopbackDatabase: false));
        ControlWorkerManifest.ValidateDatabaseConnectionString(
            "Host=10.20.30.40;Port=5432;Database=kordra;Username=kordra_worker_runtime;SSL Mode=VerifyFull;Root Certificate=/etc/kordra/pg-ca.pem",
            allowLoopbackDatabase: false);
    }

    [Fact]
    public void ManifestLoaderValidatesPrivateFilesCapsAndSchemaHashes()
    {
        var dir = CreatePrivateTempDir();
        try
        {
            var credPath = Path.Combine(dir, "worker-credential.json");
            var dbPath = Path.Combine(dir, "worker-db.locator");
            var lockPath = Path.Combine(dir, "worker.lock");
            var storagePath = Path.Combine(dir, "storage-health.json");
            var manifestPath = Path.Combine(dir, "worker-manifest.json");

            WritePrivateFile(credPath, BuildTestWorkerCredentialJson(Installation));
            WritePrivateFile(dbPath, "Host=127.0.0.1;Port=5432;Database=kordra;Username=kordra_worker_runtime");
            WritePrivateFile(storagePath, JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                installationId = Installation.ToString("D"),
                healthy = true,
                freeBytes = 10L * 1024 * 1024 * 1024,
                minimumFreeBytes = 1L * 1024 * 1024 * 1024,
                observedAtUtc = Now.ToString("O")
            }));
            WritePrivateFile(manifestPath, JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                installationId = Installation.ToString("D"),
                workerCredentialFile = credPath,
                databaseConnectionStringFile = dbPath,
                lockFilePath = lockPath,
                storageHealthFile = storagePath,
                expectedIamSqlSha256 = new string('a', 64),
                expectedWflSqlSha256 = new string('b', 64),
                expectedAudSqlSha256 = new string('c', 64),
                expectedMsgReservationSha256 = OwnedMessagingReservationSchema.Sha256,
                maxActiveInstances = 100,
                consumerConcurrency = 1,
                maxQueuedReceives = 16,
                drainTimeoutSeconds = 10,
                allowLoopbackDatabase = true
            }));

            var manifest = ControlWorkerManifest.Load(manifestPath);
            Assert.Equal("ControlWorkerManifest [redacted]", manifest.ToString());
            Assert.Equal(Installation, manifest.InstallationId);
            Assert.Equal(100, manifest.MaxActiveInstances);
            var cred = manifest.LoadVerifiedCredential();
            Assert.Equal(Installation, cred.InstallationId);
            cred.InstallationCa.Dispose();
            cred.ClientCertificate.Dispose();
            Assert.NotNull(manifest.TryLoadStorageHealth());

            // Rejects group-readable private manifest.
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(manifestPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
                Assert.Throws<InvalidOperationException>(() => ControlWorkerManifest.Load(manifestPath));
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void CustodyLockAllowsExactlyOneActiveHolderPerInstallation()
    {
        var dir = CreatePrivateTempDir();
        try
        {
            var lockPath = Path.Combine(dir, "worker.lock");
            using (var first = WorkerCustodyLock.Acquire(lockPath))
            {
                Assert.True(first.IsHeld);
                Assert.Throws<InvalidOperationException>(() => WorkerCustodyLock.Acquire(lockPath));
            }
            using var second = WorkerCustodyLock.Acquire(lockPath);
            Assert.True(second.IsHeld);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ReadinessGateFailsClosedOnAnyMissingCondition()
    {
        var healthy = new WorkerReadinessSnapshot(true, false, false, true, true, StorageAdmissionStatus.Healthy, 10, 100);
        Assert.True(WorkerReadinessGate.Evaluate(healthy).Ready);
        Assert.Contains("lock_not_held", WorkerReadinessGate.Evaluate(healthy with { LockHeld = false }).Reasons);
        Assert.Contains("worker_draining", WorkerReadinessGate.Evaluate(healthy with { IsDraining = true }).Reasons);
        Assert.Contains("unresolved_unknown_custody", WorkerReadinessGate.Evaluate(healthy with { HasUnresolvedUnknown = true }).Reasons);
        Assert.Contains("clock_regression", WorkerReadinessGate.Evaluate(healthy with { ClockWithinTolerance = false }).Reasons);
        Assert.Contains("storage_stale", WorkerReadinessGate.Evaluate(healthy with { StorageStatus = StorageAdmissionStatus.Stale }).Reasons);
        Assert.Contains("active_instance_cap_reached", WorkerReadinessGate.Evaluate(healthy with { ActiveInstances = 100 }).Reasons);
        Assert.Contains("issuer_unavailable", WorkerReadinessGate.Evaluate(healthy with { IssuerReady = false }).Reasons);

        Assert.True(WorkerReadinessGate.IsClockWithinTolerance(Now.AddMilliseconds(900), Now));
        Assert.False(WorkerReadinessGate.IsClockWithinTolerance(Now.AddMilliseconds(1500), Now));
    }

    [Fact]
    public async Task IssuerOutageBlocksBusinessTransitionWhileMetadataInspectionRemainsAvailable()
    {
        var custody = new WorkerCustodyCoordinator(Installation, Guid.NewGuid(), custodyEpoch: 1);
        var admission = new StubAdmission { Next = WorkflowAdmissionResponse.Unavailable, Ready = false };
        var root = new StubRoot();
        var executor = new WorkerTransitionExecutor(custody, admission, root,
            _ => Task.FromResult(new WorkerReadinessReport(true, [])), () => Now);

        var result = await executor.ExecuteAsync(WorkItem());
        Assert.Equal(WorkerTransitionStatus.IssuerUnavailable, result.Status);
        Assert.Equal(0, root.Calls); // Never opened a DB root when issuer was unavailable.

        // Metadata inspection works cleanly during issuer outage and never mints authority.
        var inspector = new WorkerMetadataInspector(custody, () => Now);
        var heartbeat = inspector.CaptureHeartbeat();
        Assert.Equal(custody.BootId, heartbeat.BootId);
        Assert.False(heartbeat.HasUnresolvedUnknown);

        var due = new WorkflowDueTimerSnapshot(new(Installation, Guid.NewGuid(), Guid.NewGuid()), Guid.NewGuid(), Guid.NewGuid(), 1, 1, Now.AddSeconds(-5), 0);
        var future = new WorkflowDueTimerSnapshot(new(Installation, Guid.NewGuid(), Guid.NewGuid()), Guid.NewGuid(), Guid.NewGuid(), 1, 1, Now.AddSeconds(30), 0);
        var otherInstall = new WorkflowDueTimerSnapshot(new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()), Guid.NewGuid(), Guid.NewGuid(), 1, 1, Now.AddSeconds(-5), 0);
        var selected = inspector.SelectDueTimers([future, otherInstall, due]);
        Assert.Single(selected);
        Assert.Equal(due.TimerId, selected[0].TimerId);
    }

    [Fact]
    public async Task UnknownCommitPermanentlyLatchesCustodyClosedAndDrainWaitsForInFlightWork()
    {
        var custody = new WorkerCustodyCoordinator(Installation, Guid.NewGuid(), custodyEpoch: 1);
        var permitId = Guid.NewGuid();
        var admission = new StubAdmission { Ready = true, Next = new("issued", permitId, 1, 5, Now.AddSeconds(2), null) };
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<WorkerTransitionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var root = new StubRoot { OnExecute = () => { started.TrySetResult(); return release.Task; } };
        var executor = new WorkerTransitionExecutor(custody, admission, root,
            _ => Task.FromResult(new WorkerReadinessReport(true, [])), () => Now);

        var item = WorkItem();
        var running = executor.ExecuteAsync(item);
        await started.Task;

        // SIGTERM drain waits for the active operation and stops accepting new work.
        var draining = custody.DrainAsync(TimeSpan.FromSeconds(5));
        Assert.True(custody.IsDraining);
        Assert.Equal(WorkerTransitionStatus.NotReady, (await executor.ExecuteAsync(WorkItem())).Status);

        release.SetResult(new(WorkerTransitionStatus.Unknown, ReasonCode: "commit_unknown"));
        var outcome = await running;
        Assert.Equal(WorkerTransitionStatus.Unknown, outcome.Status);
        Assert.True(await draining);
        Assert.True(custody.HasUnresolvedUnknown);
        Assert.Equal(item.OperationId, custody.UnresolvedUnknownOperationId);
    }

    private static WorkerTransitionWorkItem WorkItem()
    {
        var tenant = Guid.NewGuid();
        var instance = Guid.NewGuid();
        var op = Guid.NewGuid();
        var audit = new AuditIntent(1, op, op, AuditIntentStage.Mutation, Guid.NewGuid(), tenant, Guid.NewGuid(),
            "workflow.start", "environment", Guid.NewGuid(), 1, 2, "worker.admit", Now, op);
        return new(Guid.NewGuid(), new(Installation, tenant, instance), Guid.NewGuid(), op, 1,
            new string('a', 64), "admit", WorkflowState.Running, audit);
    }

    private static string CreatePrivateTempDir()
    {
        var root = OperatingSystem.IsMacOS() ? "/private/tmp" : Path.GetTempPath();
        var dir = Path.Combine(root, "kordra-cw-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return dir;
    }

    private static void WritePrivateFile(string path, string content)
    {
        File.WriteAllBytes(path, Encoding.UTF8.GetBytes(content));
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    private static string BuildTestWorkerCredentialJson(Guid installationId)
    {
        using var caKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var caReq = new CertificateRequest("CN=kordra-test-ca", caKey, HashAlgorithmName.SHA256);
        caReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var ca = caReq.CreateSelfSigned(Now.AddDays(-1), Now.AddDays(30));

        using var workerKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var workerReq = new CertificateRequest("CN=kordra-test-worker", workerKey, HashAlgorithmName.SHA256);
        using var worker = workerReq.Create(ca, Now.AddDays(-1), Now.AddDays(10), [1, 2, 3, 4]);

        return JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            installationId = installationId.ToString("D"),
            serviceId = Guid.NewGuid().ToString("D"),
            endpoint = "https://127.0.0.1:5129",
            serverSpkiSha256 = new string('d', 64),
            installationCaPem = ca.ExportCertificatePem(),
            clientCertificatePem = worker.ExportCertificatePem(),
            clientPrivateKeyPem = workerKey.ExportPkcs8PrivateKeyPem()
        });
    }

    private sealed class StubAdmission : IWorkerAdmissionRequester
    {
        public bool Ready { get; set; }
        public WorkflowAdmissionResponse Next { get; set; } = WorkflowAdmissionResponse.Unavailable;
        public Task<bool> CheckReadyAsync(CancellationToken ct = default) => Task.FromResult(Ready);
        public Task<WorkflowAdmissionResponse> AdmitAsync(WorkflowAdmissionCall call, CancellationToken ct = default) => Task.FromResult(Next);
    }

    private sealed class StubRoot : IWorkerTransitionRootExecutor
    {
        public int Calls { get; private set; }
        public Func<Task<WorkerTransitionResult>>? OnExecute { get; set; }
        public Task<WorkerTransitionResult> ExecuteOnRootAsync(WorkerTransitionWorkItem item, Guid permitId, Guid bootId,
            long custodyEpoch, DateTimeOffset admittedUtc, CancellationToken ct)
        {
            Calls++;
            return OnExecute is not null ? OnExecute() : Task.FromResult(new WorkerTransitionResult(WorkerTransitionStatus.Committed, item.ExpectedVersion + 1));
        }
    }
}
