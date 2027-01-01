using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Kordra.Modules.Messaging.Infrastructure.Persistence;
using Xunit;

namespace Kordra.ControlWorker.Tests;

/// <summary>
/// 12.3f two-OS-process conformance for Kordra.ControlWorker: verifies real child executable CLI behavior
/// (--check-manifest passes, no-args refuses activation with exit 2) and real OS process lock contention
/// (a competing ControlWorker process immediately refuses startup while another holder owns the installation lock).
/// </summary>
public sealed class TwoProcessControlWorkerTests
{
    [Fact]
    public async Task ChildExecutableValidatesManifestRefusesSilentStartAndBlocksSplitBrainHolder()
    {
        var workerDll = typeof(Program).Assembly.Location;
        Assert.True(File.Exists(workerDll));

        // 1. No args refuses silent activation with exit code 2.
        var (noArgsExit, _, noArgsErr) = await RunWorkerAsync(workerDll);
        Assert.Equal(2, noArgsExit);
        Assert.Contains("--enable-pilot-worker", noArgsErr);

        var root = OperatingSystem.IsMacOS() ? "/private/tmp" : Path.GetTempPath();
        var dir = Path.Combine(root, "kordra-2proc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        try
        {
            var installation = Guid.NewGuid();
            var credPath = Path.Combine(dir, "worker-credential.json");
            var dbPath = Path.Combine(dir, "worker-db.locator");
            var lockPath = Path.Combine(dir, "worker.lock");
            var storagePath = Path.Combine(dir, "storage-health.json");
            var manifestPath = Path.Combine(dir, "worker-manifest.json");

            WritePrivate(credPath, BuildCredentialJson(installation));
            WritePrivate(dbPath, "Host=127.0.0.1;Port=5432;Database=kordra;Username=kordra_worker_runtime");
            WritePrivate(storagePath, JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                installationId = installation.ToString("D"),
                healthy = true,
                freeBytes = 10L * 1024 * 1024 * 1024,
                minimumFreeBytes = 1L * 1024 * 1024 * 1024,
                observedAtUtc = DateTimeOffset.UtcNow.ToString("O")
            }));
            WritePrivate(manifestPath, JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                installationId = installation.ToString("D"),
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
                drainTimeoutSeconds = 5,
                allowLoopbackDatabase = true
            }));

            // 2. Child process --check-manifest verifies private files + all four compiled SQL hashes and exits 0.
            var (checkExit, checkOut, _) = await RunWorkerAsync(workerDll, "--check-manifest", manifestPath);
            Assert.Equal(0, checkExit);
            Assert.Contains("manifest_valid", checkOut);

            // 3. Two-process split-brain test: while parent holds custody lock, child --run exits non-zero immediately.
            using (var held = WorkerCustodyLock.Acquire(lockPath))
            {
                Assert.True(held.IsHeld);
                var (runExit, _, runErr) = await RunWorkerAsync(workerDll, "--run", manifestPath, "--enable-pilot-worker");
                Assert.Equal(1, runExit);
                Assert.DoesNotContain(dbPath, runErr); // Never leaks private paths in stderr.
            }

            // 4. Persisted Unknown-custody restart test: once parent releases lock, child --run sees persisted marker and exits 3 immediately.
            WorkerUnknownCustodyStore.Persist(lockPath + ".unknown", installation, Guid.NewGuid(), Guid.NewGuid(), 1, DateTimeOffset.UtcNow);
            var (unknownExit, _, _) = await RunWorkerAsync(workerDll, "--run", manifestPath, "--enable-pilot-worker");
            Assert.Equal(3, unknownExit);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static async Task<(int ExitCode, string StdOut, string StdErr)> RunWorkerAsync(string dllPath, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add(dllPath);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start child Kordra.ControlWorker.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var stdoutTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderrTask = process.StandardError.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        return (process.ExitCode, await stdoutTask, await stderrTask);
    }

    private static void WritePrivate(string path, string content)
    {
        File.WriteAllBytes(path, Encoding.UTF8.GetBytes(content));
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    private static string BuildCredentialJson(Guid installationId)
    {
        var now = DateTimeOffset.UtcNow;
        using var caKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var caReq = new CertificateRequest("CN=kordra-2proc-ca", caKey, HashAlgorithmName.SHA256);
        caReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var ca = caReq.CreateSelfSigned(now.AddDays(-1), now.AddDays(30));

        using var workerKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var workerReq = new CertificateRequest("CN=kordra-2proc-worker", workerKey, HashAlgorithmName.SHA256);
        using var worker = workerReq.Create(ca, now.AddDays(-1), now.AddDays(10), [5, 6, 7, 8]);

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
}
