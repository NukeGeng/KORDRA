namespace Kordra.ControlWorker;

/// <summary>
/// Exclusive OS single-active-holder lock for Kordra.ControlWorker (Worker Authority v1 §Host lifecycle và compatibility).
/// Prevents two worker processes from holding custody of the same installation concurrently.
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
    public bool IsHeld => Volatile.Read(ref _disposed) == 0 && !_stream.SafeFileHandle.IsClosed;

    public static WorkerCustodyLock Acquire(string lockFilePath)
    {
        if (string.IsNullOrWhiteSpace(lockFilePath) || !System.IO.Path.IsPathFullyQualified(lockFilePath))
            throw new ArgumentException("Absolute worker lock path required.", nameof(lockFilePath));
        var full = System.IO.Path.GetFullPath(lockFilePath);
        var info = new FileInfo(full);
        var dir = info.Directory ?? throw new InvalidOperationException("Lock directory missing.");
        if (!dir.Exists || info.LinkTarget is not null)
            throw new InvalidOperationException("ControlWorker lock directory missing or path is a symlink.");
        for (var parent = dir; parent is not null; parent = parent.Parent)
        {
            if ((parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("ControlWorker lock path traverses a symlink.");
        }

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
/// Tracks one worker boot's custody epoch, active concurrency slot (1), queued receive cap (&lt;= 16),
/// graceful drain (&lt;= 10 s), and fail-closed Unknown-commit latch. Unknown custody never self-clears.
/// </summary>
public sealed class WorkerCustodyCoordinator
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _executionSlot;
    private readonly int _maxQueuedReceives;
    private readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _queuedReceives;
    private int _inFlight;
    private bool _draining;
    private Guid? _unresolvedUnknownOperationId;

    public WorkerCustodyCoordinator(Guid installationId, Guid bootId, long custodyEpoch,
        int consumerConcurrency = ControlWorkerManifest.PilotConsumerConcurrency,
        int maxQueuedReceives = ControlWorkerManifest.PilotMaxQueuedReceives)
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
        _executionSlot = new SemaphoreSlim(consumerConcurrency, consumerConcurrency);
    }

    public Guid InstallationId { get; }
    public Guid BootId { get; }
    public long CustodyEpoch { get; }

    public bool IsDraining { get { lock (_gate) return _draining; } }
    public Guid? UnresolvedUnknownOperationId { get { lock (_gate) return _unresolvedUnknownOperationId; } }
    public bool HasUnresolvedUnknown { get { lock (_gate) return _unresolvedUnknownOperationId is not null; } }
    public int QueuedReceives { get { lock (_gate) return _queuedReceives; } }
    public int InFlightOperations { get { lock (_gate) return _inFlight; } }

    public void MarkUnknownCommit(Guid operationId)
    {
        if (operationId == Guid.Empty) throw new ArgumentException("Operation ID required.", nameof(operationId));
        lock (_gate)
        {
            _unresolvedUnknownOperationId ??= operationId;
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
