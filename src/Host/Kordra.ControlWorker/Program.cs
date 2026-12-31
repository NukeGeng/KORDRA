using Kordra.Modules.Messaging.Infrastructure.Persistence;
using Kordra.Modules.WorkflowOrchestration.Infrastructure;

namespace Kordra.ControlWorker;

/// <summary>
/// Kordra.ControlWorker executable (12.3e, ADR-0022). Never activates silently: requires explicit
/// <c>--check-manifest &lt;private-manifest&gt;</c> or <c>--run &lt;private-manifest&gt; --enable-pilot-worker</c>.
/// Contains zero provider credential resolvers or Keychain access.
/// </summary>
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args is ["--check-manifest", var checkPath])
            {
                var manifest = ControlWorkerManifest.Load(checkPath);
                _ = manifest.LoadValidatedDatabaseConnectionString();
                var credential = manifest.LoadVerifiedCredential();
                credential.InstallationCa.Dispose();
                credential.ClientCertificate.Dispose();
                Console.WriteLine("manifest_valid");
                return 0;
            }

            if (args is ["--run", var runPath, "--enable-pilot-worker"])
            {
                var manifest = ControlWorkerManifest.Load(runPath);
                _ = manifest.LoadValidatedDatabaseConnectionString();
                var credential = manifest.LoadVerifiedCredential();
                try
                {
                    using var custodyLock = WorkerCustodyLock.Acquire(manifest.LockFilePath);
                    var custody = new WorkerCustodyCoordinator(manifest.InstallationId, Guid.NewGuid(), custodyEpoch: 1,
                        manifest.ConsumerConcurrency, manifest.MaxQueuedReceives, custodyLock.UnknownMarkerPath);
                    using var admissionClient = new WorkflowAdmissionClient(credential, () => DateTimeOffset.UtcNow);
                    using var shutdown = new CancellationTokenSource();
                    ConsoleCancelEventHandler onCancel = (_, e) =>
                    {
                        e.Cancel = true;
                        try { shutdown.Cancel(); } catch (ObjectDisposedException) { }
                    };
                    EventHandler onProcessExit = (_, _) =>
                    {
                        try { shutdown.Cancel(); } catch (ObjectDisposedException) { }
                    };
                    Console.CancelKeyPress += onCancel;
                    AppDomain.CurrentDomain.ProcessExit += onProcessExit;
                    try
                    {
                        while (!shutdown.IsCancellationRequested && !custody.HasUnresolvedUnknown)
                        {
                            var storage = StorageHealthAdmissionGate.Evaluate(manifest.TryLoadStorageHealth(),
                                manifest.InstallationId, DateTimeOffset.UtcNow);
                            var issuerReady = await admissionClient.CheckReadyAsync(shutdown.Token).ConfigureAwait(false);
                            var report = WorkerReadinessGate.Evaluate(new WorkerReadinessSnapshot(
                                custodyLock.IsHeld, custody.IsDraining, custody.HasUnresolvedUnknown, issuerReady,
                                ClockWithinTolerance: true, storage, ActiveInstances: 0, manifest.MaxActiveInstances));
                            _ = report;
                            try { await Task.Delay(TimeSpan.FromSeconds(1), shutdown.Token).ConfigureAwait(false); }
                            catch (OperationCanceledException) { break; }
                        }

                        await custody.DrainAsync(TimeSpan.FromSeconds(manifest.DrainTimeoutSeconds)).ConfigureAwait(false);
                        return custody.HasUnresolvedUnknown ? 3 : 0;
                    }
                    finally
                    {
                        Console.CancelKeyPress -= onCancel;
                        AppDomain.CurrentDomain.ProcessExit -= onProcessExit;
                    }
                }
                finally
                {
                    credential.InstallationCa.Dispose();
                    credential.ClientCertificate.Dispose();
                }
            }

            Console.Error.WriteLine("Usage: Kordra.ControlWorker [--check-manifest <private-manifest> | --run <private-manifest> --enable-pilot-worker]");
            return 2;
        }
        catch
        {
            // Manifest paths, DB locators and certificate details are private.
            Console.Error.WriteLine("Kordra.ControlWorker operation failed; no private configuration was displayed.");
            return 1;
        }
    }
}
