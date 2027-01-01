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
                expectedIamSqlSha256 = CompiledOwnerSqlPins.IamWorkflowAuthorityV3Sha256,
                expectedWflSqlSha256 = CompiledOwnerSqlPins.WflOwnerFunctionsV2Sha256,
                expectedAudSqlSha256 = CompiledOwnerSqlPins.AudBoundAppendV1Sha256,
                expectedMsgReservationSha256 = CompiledOwnerSqlPins.MsgReservationSchemaSha256,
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

            // Mismatch in ANY of the four owner SQL hashes fails closed before accepting the manifest.
            var wrongHash = new string('0', 64);
            Assert.Throws<InvalidOperationException>(() => (manifest with { ExpectedIamSqlSha256 = wrongHash }).LoadVerifiedCredential());
            Assert.Throws<InvalidOperationException>(() => (manifest with { ExpectedWflSqlSha256 = wrongHash }).LoadVerifiedCredential());
            Assert.Throws<InvalidOperationException>(() => (manifest with { ExpectedAudSqlSha256 = wrongHash }).LoadVerifiedCredential());
            Assert.Throws<InvalidOperationException>(() => (manifest with { ExpectedMsgReservationSha256 = wrongHash }).LoadVerifiedCredential());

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
    public void CompiledOwnerSqlPinsMatchRepositorySqlArtifacts()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        Assert.Equal(
            CompiledOwnerSqlPins.IamWorkflowAuthorityV3Sha256,
            Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(repoRoot, "src/Modules/IdentityAccess/Infrastructure/Migrations/iam-workflow-authority-v3.sql")))));
        Assert.Equal(
            CompiledOwnerSqlPins.WflOwnerFunctionsV2Sha256,
            Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(repoRoot, "src/Modules/WorkflowOrchestration/Infrastructure/Migrations/wfl-owner-functions-v2.sql")))));
        Assert.Equal(
            CompiledOwnerSqlPins.AudBoundAppendV1Sha256,
            Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(repoRoot, "src/Modules/AuditCompliance/Infrastructure/Migrations/aud-bound-append-v1.sql")))));
    }

    [Fact]
    public async Task ProgramRunExitsThreeWhenPersistedUnknownMarkerExists()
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
            WritePrivateFile(manifestPath, JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                installationId = Installation.ToString("D"),
                workerCredentialFile = credPath,
                databaseConnectionStringFile = dbPath,
                lockFilePath = lockPath,
                storageHealthFile = storagePath,
                expectedIamSqlSha256 = CompiledOwnerSqlPins.IamWorkflowAuthorityV3Sha256,
                expectedWflSqlSha256 = CompiledOwnerSqlPins.WflOwnerFunctionsV2Sha256,
                expectedAudSqlSha256 = CompiledOwnerSqlPins.AudBoundAppendV1Sha256,
                expectedMsgReservationSha256 = CompiledOwnerSqlPins.MsgReservationSchemaSha256,
                maxActiveInstances = 100,
                consumerConcurrency = 1,
                maxQueuedReceives = 16,
                drainTimeoutSeconds = 10,
                allowLoopbackDatabase = true
            }));

            Assert.Equal(0, await Program.Main(["--check-manifest", manifestPath]));

            // Persist an unresolved Unknown marker as if a previous boot crashed after an Unknown commit.
            WorkerUnknownCustodyStore.Persist(lockPath + ".unknown", Installation, Guid.NewGuid(), Guid.NewGuid(), 1, Now);
            Assert.Equal(3, await Program.Main(["--run", manifestPath, "--enable-pilot-worker"]));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void CustodyLockAllowsExactlyOneActiveHolderPerInstallationAndRequiresPrivateParentDirectory()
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
            using (var second = WorkerCustodyLock.Acquire(lockPath))
            {
                Assert.True(second.IsHeld);
            }

            if (!OperatingSystem.IsWindows())
            {
                // Shared/group-accessible parent directory must be refused to prevent unlink/rename split-brain.
                File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                    UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute);
                try
                {
                    Assert.Throws<InvalidOperationException>(() => WorkerCustodyLock.Acquire(lockPath));
                }
                finally
                {
                    File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                }

                // Private 0700 lock directory nested inside a non-sticky group-writable ancestor must also be rejected.
                var writableAncestor = Path.Combine(dir, "shared-parent");
                var nestedPrivate = Path.Combine(writableAncestor, "private-lock-dir");
                Directory.CreateDirectory(nestedPrivate);
                File.SetUnixFileMode(writableAncestor, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                    UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute);
                File.SetUnixFileMode(nestedPrivate, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                Assert.Throws<InvalidOperationException>(() => WorkerCustodyLock.Acquire(Path.Combine(nestedPrivate, "worker.lock")));
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task ReadinessGateFailsClosedAndKeepsExistingInstanceTransitionsAvailableAtActiveCap()
    {
        var healthy = new WorkerReadinessSnapshot(true, false, false, true, true, StorageAdmissionStatus.Healthy, 10, 100);
        Assert.True(WorkerReadinessGate.Evaluate(healthy).Ready);
        Assert.True(WorkerReadinessGate.Evaluate(healthy, newInstanceAdmission: true).Ready);
        Assert.Contains("lock_not_held", WorkerReadinessGate.Evaluate(healthy with { LockHeld = false }).Reasons);
        Assert.Contains("worker_draining", WorkerReadinessGate.Evaluate(healthy with { IsDraining = true }).Reasons);
        Assert.Contains("unresolved_unknown_custody", WorkerReadinessGate.Evaluate(healthy with { HasUnresolvedUnknown = true }).Reasons);
        Assert.Contains("clock_regression", WorkerReadinessGate.Evaluate(healthy with { ClockWithinTolerance = false }).Reasons);
        Assert.Contains("storage_stale", WorkerReadinessGate.Evaluate(healthy with { StorageStatus = StorageAdmissionStatus.Stale }).Reasons);
        Assert.Contains("issuer_unavailable", WorkerReadinessGate.Evaluate(healthy with { IssuerReady = false }).Reasons);

        // At MaxActiveInstances: new-instance admission is rejected, while existing-instance work remains ready to free capacity.
        var atCap = healthy with { ActiveInstances = 100 };
        Assert.True(WorkerReadinessGate.Evaluate(atCap, newInstanceAdmission: false).Ready);
        var capReport = WorkerReadinessGate.Evaluate(atCap, newInstanceAdmission: true);
        Assert.False(capReport.Ready);
        Assert.Contains("active_instance_cap_reached", capReport.Reasons);

        var custody = new WorkerCustodyCoordinator(Installation, Guid.NewGuid(), custodyEpoch: 1);
        var admission = new StubAdmission { Ready = true, Next = new("issued", Guid.NewGuid(), 1, 5, Now.AddSeconds(2), null) };
        var root = new StubRoot();
        var executor = new WorkerTransitionExecutor(custody, admission, root,
            (isNew, _) => Task.FromResult(WorkerReadinessGate.Evaluate(atCap, isNew)), () => Now);

        var blockedStart = await executor.ExecuteAsync(WorkItem("admit"));
        Assert.Equal(WorkerTransitionStatus.NotReady, blockedStart.Status);
        Assert.Contains("active_instance_cap_reached", blockedStart.ReasonCode);
        Assert.Equal(0, root.Calls);

        var allowedCheckpoint = await executor.ExecuteAsync(WorkItem("checkpoint"));
        Assert.Equal(WorkerTransitionStatus.Committed, allowedCheckpoint.Status);
        Assert.Equal(1, root.Calls);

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
            (_, _) => Task.FromResult(new WorkerReadinessReport(true, [])), () => Now);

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
    public async Task UnknownCommitPermanentlyLatchesCustodyAcrossRestartsAndDrainWaitsForInFlightWork()
    {
        var dir = CreatePrivateTempDir();
        try
        {
            var lockPath = Path.Combine(dir, "worker.lock");
            Guid unknownOpId;
            using (var custodyLock = WorkerCustodyLock.Acquire(lockPath))
            {
                var custody = new WorkerCustodyCoordinator(Installation, Guid.NewGuid(), custodyEpoch: 1,
                    unknownMarkerPath: custodyLock.UnknownMarkerPath);
                var permitId = Guid.NewGuid();
                var admission = new StubAdmission { Ready = true, Next = new("issued", permitId, 1, 5, Now.AddSeconds(2), null) };
                var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var release = new TaskCompletionSource<WorkerTransitionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                var root = new StubRoot { OnExecute = _ => { started.TrySetResult(); return release.Task; } };
                var executor = new WorkerTransitionExecutor(custody, admission, root,
                    (_, _) => Task.FromResult(new WorkerReadinessReport(true, [])), () => Now);

                var item = WorkItem();
                unknownOpId = item.OperationId;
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
                Assert.Equal(unknownOpId, custody.UnresolvedUnknownOperationId);
                Assert.True(File.Exists(custodyLock.UnknownMarkerPath));
            }

            // Simulate restart: a brand-new WorkerCustodyCoordinator must reload the persisted Unknown latch and stay fail-closed.
            using (var restartedLock = WorkerCustodyLock.Acquire(lockPath))
            {
                var restarted = new WorkerCustodyCoordinator(Installation, Guid.NewGuid(), custodyEpoch: 2,
                    unknownMarkerPath: restartedLock.UnknownMarkerPath);
                Assert.True(restarted.HasUnresolvedUnknown);
                Assert.Equal(unknownOpId, restarted.UnresolvedUnknownOperationId);
                Assert.Null(await restarted.TryEnterOperationAsync());

                // Only explicit stopped reconciliation clears the persisted marker.
                WorkerUnknownCustodyStore.ClearAfterStoppedReconciliation(restartedLock.UnknownMarkerPath);
                var reconciled = new WorkerCustodyCoordinator(Installation, Guid.NewGuid(), custodyEpoch: 3,
                    unknownMarkerPath: restartedLock.UnknownMarkerPath);
                Assert.False(reconciled.HasUnresolvedUnknown);

                // Write-ahead pre-commit marker: if a crash/SIGKILL interrupts commit after onBeforeCommit, marker is ALREADY on disk;
                // if CommitAsync succeeds cleanly, the in-flight marker is cleared automatically.
                var admission = new StubAdmission { Ready = true, Next = new("issued", Guid.NewGuid(), 1, 6, Now.AddSeconds(2), null) };
                var markerSeenBeforeCommit = false;
                var okRoot = new StubRoot
                {
                    OnExecute = beforeCommit =>
                    {
                        beforeCommit?.Invoke();
                        markerSeenBeforeCommit = File.Exists(restartedLock.UnknownMarkerPath);
                        return Task.FromResult(new WorkerTransitionResult(WorkerTransitionStatus.Committed, 2));
                    }
                };
                var okExec = new WorkerTransitionExecutor(reconciled, admission, okRoot,
                    (_, _) => Task.FromResult(new WorkerReadinessReport(true, [])), () => Now);
                Assert.Equal(WorkerTransitionStatus.Committed, (await okExec.ExecuteAsync(WorkItem())).Status);
                Assert.True(markerSeenBeforeCommit);
                Assert.False(File.Exists(restartedLock.UnknownMarkerPath));
                Assert.False(reconciled.HasUnresolvedUnknown);

                var crashItem = WorkItem();
                var crashRoot = new StubRoot
                {
                    OnExecute = beforeCommit =>
                    {
                        beforeCommit?.Invoke();
                        throw new IOException("Simulated abrupt kill during CommitAsync.");
                    }
                };
                var crashExec = new WorkerTransitionExecutor(reconciled, admission, crashRoot,
                    (_, _) => Task.FromResult(new WorkerReadinessReport(true, [])), () => Now);
                await Assert.ThrowsAsync<IOException>(() => crashExec.ExecuteAsync(crashItem));
                Assert.True(File.Exists(restartedLock.UnknownMarkerPath));
                var afterCrash = new WorkerCustodyCoordinator(Installation, Guid.NewGuid(), custodyEpoch: 4,
                    unknownMarkerPath: restartedLock.UnknownMarkerPath);
                Assert.True(afterCrash.HasUnresolvedUnknown);
                Assert.Equal(crashItem.OperationId, afterCrash.UnresolvedUnknownOperationId);
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static WorkerTransitionWorkItem WorkItem(string transitionKind = "admit")
    {
        var tenant = Guid.NewGuid();
        var instance = Guid.NewGuid();
        var op = Guid.NewGuid();
        var audit = new AuditIntent(1, op, op, AuditIntentStage.Mutation, Guid.NewGuid(), tenant, Guid.NewGuid(),
            "workflow.start", "environment", Guid.NewGuid(), 1, 2, "worker." + transitionKind, Now, op);
        return new(Guid.NewGuid(), new(Installation, tenant, instance), Guid.NewGuid(), op, 1,
            new string('a', 64), transitionKind, WorkflowState.Running, audit);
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
        public Func<Action?, Task<WorkerTransitionResult>>? OnExecute { get; set; }
        public Task<WorkerTransitionResult> ExecuteOnRootAsync(WorkerTransitionWorkItem item, Guid permitId, Guid bootId,
            long custodyEpoch, DateTimeOffset admittedUtc, CancellationToken ct, Action? onBeforeCommit = null)
        {
            Calls++;
            return OnExecute is not null ? OnExecute(onBeforeCommit) : Task.FromResult(new WorkerTransitionResult(WorkerTransitionStatus.Committed, item.ExpectedVersion + 1));
        }
    }
}
