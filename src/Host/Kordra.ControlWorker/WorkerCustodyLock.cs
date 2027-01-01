using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Kordra.ControlWorker;

/// <summary>
/// Exclusive OS single-active-holder lock for Kordra.ControlWorker (Worker Authority v1 §Host lifecycle và compatibility).
/// Prevents two worker processes from holding custody of the same installation concurrently and requires a private (0700)
/// parent directory so no other local account can unlink or replace the lock inode.
/// </summary>
public sealed class WorkerCustodyLock : IDisposable
{
    private readonly FileStream _stream;
    private int _disposed;

    private WorkerCustodyLock(FileStream stream, string path)
    {
        _stream = stream;
        Path = path;
    }

    public string Path { get; }
    public string UnknownMarkerPath => Path + ".unknown";
    public bool IsHeld => Volatile.Read(ref _disposed) == 0 && !_stream.SafeFileHandle.IsClosed;

    public static WorkerCustodyLock Acquire(string lockFilePath)
    {
        if (string.IsNullOrWhiteSpace(lockFilePath) || !System.IO.Path.IsPathFullyQualified(lockFilePath))
            throw new ArgumentException("Absolute worker lock path required.", nameof(lockFilePath));
        var full = System.IO.Path.GetFullPath(lockFilePath);
        var info = new FileInfo(full);
        var dir = info.Directory ?? throw new InvalidOperationException("Lock directory missing.");
        if (!dir.Exists || dir.LinkTarget is not null || info.LinkTarget is not null)
            throw new InvalidOperationException("ControlWorker lock directory missing or path is a symlink.");
        for (var parent = dir; parent is not null; parent = parent.Parent)
        {
            if ((parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("ControlWorker lock path traverses a symlink.");
        }
        EnsurePrivateDirectory(dir.FullName);

        FileStream stream;
        try
        {
            stream = new FileStream(full, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.WriteThrough);
        }
        catch (IOException)
        {
            throw new InvalidOperationException("Another Kordra.ControlWorker instance already holds installation custody.");
        }

        try
        {
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(full, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            return new WorkerCustodyLock(stream, full);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private static readonly HashSet<string> AllowedStickySystemRoots = new(StringComparer.Ordinal)
    {
        "/tmp", "/private/tmp", "/var/tmp", "/private/var/tmp"
    };

    internal static void EnsurePrivateDirectory(string directoryPath)
    {
        if (OperatingSystem.IsWindows()) return;
        var dir = new DirectoryInfo(System.IO.Path.GetFullPath(directoryPath));
        if (!dir.Exists || dir.LinkTarget is not null || (dir.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("ControlWorker lock directory missing or is a symlink.");
        const UnixFileMode shared = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
        if ((File.GetUnixFileMode(dir.FullName) & shared) != 0)
            throw new InvalidOperationException("ControlWorker lock directory must be private to the current user (0700).");

        // Reject any symlink or group/other-writable ancestor directory (except root-owned OS sticky temp roots)
        // so another local account cannot rename the private lock directory and plant a replacement inode.
        const UnixFileMode writableByOthers = UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;
        for (var parent = dir.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent.LinkTarget is not null || (parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("ControlWorker lock path traverses a symlink.");
            var mode = File.GetUnixFileMode(parent.FullName);
            if ((mode & writableByOthers) != 0)
            {
                var normalized = parent.FullName.TrimEnd('/');
                var isTrustedStickyRoot = (mode & UnixFileMode.StickyBit) != 0 &&
                    AllowedStickySystemRoots.Contains(normalized);
                if (!isTrustedStickyRoot)
                    throw new InvalidOperationException("ControlWorker lock directory has a group- or world-writable ancestor.");
            }
        }
    }

    public void RequireHeld()
    {
        if (!IsHeld) throw new InvalidOperationException("ControlWorker installation custody lock was released.");
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) _stream.Dispose();
    }
}

/// <summary>
/// Persists unresolved <c>Unknown</c>-commit custody state in a private atomic <c>0600</c> marker file inside the
/// private lock directory so a restart after crash or exit stays fail-closed until explicit stopped reconciliation.
/// </summary>
public static class WorkerUnknownCustodyStore
{
    public static Guid? Load(string markerPath, Guid expectedInstallationId)
    {
        if (string.IsNullOrWhiteSpace(markerPath) || !Path.IsPathFullyQualified(markerPath))
            throw new ArgumentException("Absolute unknown-custody marker path required.", nameof(markerPath));
        var full = Path.GetFullPath(markerPath);
        if (!File.Exists(full)) return null;

        var bytes = ControlWorkerManifest.ReadPrivateRegularFile(full, 4 * 1024);
        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 2 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("schemaVersion", out var v) || v.GetRawText() != "1" ||
                !root.TryGetProperty("installationId", out var inst) ||
                !Guid.TryParseExact(inst.GetString(), "D", out var installationId) || installationId != expectedInstallationId ||
                !root.TryGetProperty("operationId", out var op) ||
                !Guid.TryParseExact(op.GetString(), "D", out var operationId) || operationId == Guid.Empty)
                throw new InvalidOperationException("Corrupt or mismatched ControlWorker unknown-custody marker.");
            return operationId;
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("Corrupt ControlWorker unknown-custody marker.");
        }
    }

    public static void Persist(string markerPath, Guid installationId, Guid operationId, Guid bootId, long custodyEpoch,
        DateTimeOffset recordedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(markerPath) || !Path.IsPathFullyQualified(markerPath))
            throw new ArgumentException("Absolute unknown-custody marker path required.", nameof(markerPath));
        var full = Path.GetFullPath(markerPath);
        var dir = Path.GetDirectoryName(full) ?? throw new InvalidOperationException("Unknown-custody directory missing.");
        WorkerCustodyLock.EnsurePrivateDirectory(dir);

        var payload = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            installationId = installationId.ToString("D"),
            operationId = operationId.ToString("D"),
            bootId = bootId.ToString("D"),
            custodyEpoch,
            recordedAtUtc = recordedAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)
        });
        var tempPath = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                var data = Encoding.UTF8.GetBytes(payload);
                fs.Write(data, 0, data.Length);
                fs.Flush(flushToDisk: true);
            }
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(tempPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.Move(tempPath, full, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            throw;
        }
    }

    public static void ClearAfterStoppedReconciliation(string markerPath)
    {
        if (string.IsNullOrWhiteSpace(markerPath) || !Path.IsPathFullyQualified(markerPath))
            throw new ArgumentException("Absolute unknown-custody marker path required.", nameof(markerPath));
        var full = Path.GetFullPath(markerPath);
        if (File.Exists(full)) File.Delete(full);
    }
}

/// <summary>
/// Tracks one worker boot's custody epoch, active concurrency slot (1), queued receive cap (&lt;= 16),
/// graceful drain (&lt;= 10 s), and fail-closed Unknown-commit latch (persisted across restarts when configured).
/// Unknown custody never self-clears.
/// </summary>
public sealed class WorkerCustodyCoordinator
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _executionSlot;
    private readonly int _maxQueuedReceives;
    private readonly string? _unknownMarkerPath;
    private readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _queuedReceives;
    private int _inFlight;
    private bool _draining;
    private Guid? _unresolvedUnknownOperationId;

    public WorkerCustodyCoordinator(Guid installationId, Guid bootId, long custodyEpoch,
        int consumerConcurrency = ControlWorkerManifest.PilotConsumerConcurrency,
        int maxQueuedReceives = ControlWorkerManifest.PilotMaxQueuedReceives,
        string? unknownMarkerPath = null)
    {
        if (installationId == Guid.Empty) throw new ArgumentException("Installation ID required.", nameof(installationId));
        if (bootId == Guid.Empty) throw new ArgumentException("Boot ID required.", nameof(bootId));
        if (custodyEpoch < 1) throw new ArgumentOutOfRangeException(nameof(custodyEpoch));
        if (consumerConcurrency != ControlWorkerManifest.PilotConsumerConcurrency)
            throw new ArgumentOutOfRangeException(nameof(consumerConcurrency), "Pilot concurrency must be 1.");
        if (maxQueuedReceives is < 1 or > ControlWorkerManifest.PilotMaxQueuedReceives)
            throw new ArgumentOutOfRangeException(nameof(maxQueuedReceives));
        InstallationId = installationId;
        BootId = bootId;
        CustodyEpoch = custodyEpoch;
        _maxQueuedReceives = maxQueuedReceives;
        _unknownMarkerPath = unknownMarkerPath;
        _executionSlot = new SemaphoreSlim(consumerConcurrency, consumerConcurrency);
        if (unknownMarkerPath is not null)
        {
            _unresolvedUnknownOperationId = WorkerUnknownCustodyStore.Load(unknownMarkerPath, installationId);
        }
    }

    public Guid InstallationId { get; }
    public Guid BootId { get; }
    public long CustodyEpoch { get; }

    public bool IsDraining { get { lock (_gate) return _draining; } }
    public Guid? UnresolvedUnknownOperationId { get { lock (_gate) return _unresolvedUnknownOperationId; } }
    public bool HasUnresolvedUnknown { get { lock (_gate) return _unresolvedUnknownOperationId is not null; } }
    public int QueuedReceives { get { lock (_gate) return _queuedReceives; } }
    public int InFlightOperations { get { lock (_gate) return _inFlight; } }

    /// <summary>
    /// Write-ahead custody marker persisted immediately before <c>root.CommitAsync</c> enters the ambiguous commit
    /// window so a crash or <c>SIGKILL</c> mid-commit leaves the installation fail-closed on restart until reconciled.
    /// </summary>
    public void BeginAmbiguousCommit(Guid operationId)
    {
        if (operationId == Guid.Empty) throw new ArgumentException("Operation ID required.", nameof(operationId));
        lock (_gate)
        {
            if (_unresolvedUnknownOperationId is not null)
                throw new InvalidOperationException("ControlWorker custody already has an unresolved Unknown operation.");
            if (_unknownMarkerPath is not null)
                WorkerUnknownCustodyStore.Persist(_unknownMarkerPath, InstallationId, operationId, BootId, CustodyEpoch, DateTimeOffset.UtcNow);
            _unresolvedUnknownOperationId = operationId;
        }
    }

    /// <summary>
    /// Clears the write-ahead in-flight commit marker ONLY after <c>root.CommitAsync</c> returns a definitive committed
    /// outcome. Disk deletion runs before clearing the in-memory latch so memory and disk never diverge.
    /// </summary>
    public void CompleteConfirmedCommit(Guid operationId)
    {
        if (operationId == Guid.Empty) throw new ArgumentException("Operation ID required.", nameof(operationId));
        lock (_gate)
        {
            if (_unresolvedUnknownOperationId != operationId) return;
            if (_unknownMarkerPath is not null)
                WorkerUnknownCustodyStore.ClearAfterStoppedReconciliation(_unknownMarkerPath);
            _unresolvedUnknownOperationId = null;
        }
    }

    public void MarkUnknownCommit(Guid operationId)
    {
        if (operationId == Guid.Empty) throw new ArgumentException("Operation ID required.", nameof(operationId));
        lock (_gate)
        {
            var persistedId = _unresolvedUnknownOperationId ?? operationId;
            if (_unknownMarkerPath is not null && _unresolvedUnknownOperationId is null)
                WorkerUnknownCustodyStore.Persist(_unknownMarkerPath, InstallationId, persistedId, BootId, CustodyEpoch, DateTimeOffset.UtcNow);
            _unresolvedUnknownOperationId = persistedId;
        }
    }

    public async ValueTask<OperationLease?> TryEnterOperationAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (_draining || _unresolvedUnknownOperationId is not null || _queuedReceives >= _maxQueuedReceives)
                return null;
            _queuedReceives++;
        }

        var acquiredSlot = false;
        try
        {
            await _executionSlot.WaitAsync(ct).ConfigureAwait(false);
            acquiredSlot = true;
            lock (_gate)
            {
                _queuedReceives--;
                if (_draining || _unresolvedUnknownOperationId is not null)
                {
                    _executionSlot.Release();
                    return null;
                }
                _inFlight++;
                return new OperationLease(this);
            }
        }
        catch
        {
            if (!acquiredSlot)
            {
                lock (_gate) _queuedReceives = Math.Max(0, _queuedReceives - 1);
            }
            throw;
        }
    }

    /// <summary>Stops admitting new receives and drains in-flight work within the bounded timeout (&lt;= 10 s).</summary>
    public async Task<bool> DrainAsync(TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromSeconds(ControlWorkerManifest.PilotMaxDrainTimeoutSeconds))
            throw new ArgumentOutOfRangeException(nameof(timeout));
        lock (_gate)
        {
            _draining = true;
            if (_inFlight == 0) _drained.TrySetResult();
        }
        using var delayCts = new CancellationTokenSource();
        var completed = await Task.WhenAny(_drained.Task, Task.Delay(timeout, delayCts.Token)).ConfigureAwait(false);
        delayCts.Cancel();
        return ReferenceEquals(completed, _drained.Task);
    }

    private void ReleaseOperation()
    {
        lock (_gate)
        {
            _inFlight = Math.Max(0, _inFlight - 1);
            if (_draining && _inFlight == 0) _drained.TrySetResult();
        }
        _executionSlot.Release();
    }

    public sealed class OperationLease : IDisposable
    {
        private WorkerCustodyCoordinator? _owner;
        internal OperationLease(WorkerCustodyCoordinator owner) => _owner = owner;
        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.ReleaseOperation();
    }
}
