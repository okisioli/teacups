using System.ComponentModel;
using System.Drawing;
using Microsoft.Extensions.Logging;
using Timer = System.Timers.Timer;

namespace Okisioli.Teacups.Media.Core;

/// <summary>Provides shared playback state and property notifications.</summary>
public abstract class NotifyPlayerBase : INotifyPlayer
{
    private static readonly TimeSpan OpenTimeout = TimeSpan.FromSeconds(15);
    private readonly ILogger<NotifyPlayerBase>? logger;
    private readonly Timer timer;
    private readonly SemaphoreSlim openGate = new(1, 1);
    private readonly Lock requestLock = new();
    private readonly CancellationTokenSource disposal = new();
    private readonly CancellationToken disposalToken;
    private CancellationTokenSource? activeOpen;
    private long sourceVersion;
    private int disposed;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;
    /// <inheritdoc />
    public event EventHandler? MediaEndReached;

    private bool isMediaLoaded;
    /// <inheritdoc />
    public bool IsMediaLoaded => isMediaLoaded;

    /// <inheritdoc />
    public long CurrentMediaDuration { get; private set; }


    private bool isPlaying;
    /// <inheritdoc />
    public bool IsPlaying
    {
        get => isPlaying;
        private set
        {
            logger?.LogTrace($"Setting IsPlaying: {value}");
            isPlaying = value;
            OnPropertyChanged(nameof(IVideoPlayer.IsPlaying));
        }
    }

    /// <inheritdoc />
    public long CurrentTime
    {
        get => CurrentTimeImpl;
        set
        {
            CurrentTimeImpl = value;
            OnPropertyChanged(nameof(IVideoPlayer.CurrentTime));
        }
    }

    protected abstract long CurrentTimeImpl { get; set; }

    protected NotifyPlayerBase()
    {
        disposalToken = disposal.Token;
        // TODO make the running Timer optional
        // only instantiate if an interval parameter has been passed to ctor
        timer = new Timer();
        timer.Interval = 40;
        timer.Elapsed += (_, _) => OnPropertyChanged(nameof(CurrentTime));
    }

    protected NotifyPlayerBase(ILoggerFactory? loggerFactory) : this()
    {
        logger = loggerFactory?.CreateLogger<NotifyPlayerBase>();
    }

    /// <inheritdoc />
    public void Load(string file)
    {
        LoadAsync(file).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    /// <remarks>The open has a 15-second deadline. Notifications can be raised on a background thread.</remarks>
    public Task LoadAsync(string file, CancellationToken cancellationToken = default) =>
        LoadAsync(file, cancellationToken, expectedVersion: null);

    protected Task ReloadAsync(string file, long expectedVersion) =>
        LoadAsync(file, CancellationToken.None, expectedVersion);

    private async Task LoadAsync(string file, CancellationToken cancellationToken, long? expectedVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        cancellationToken.ThrowIfCancellationRequested();

        using var timeout = new CancellationTokenSource(OpenTimeout);
        using var open = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, timeout.Token, disposalToken);
        var openToken = open.Token;
        long version;
        lock (requestLock)
        {
            if (expectedVersion.HasValue && expectedVersion.Value != sourceVersion)
                return;

            version = Interlocked.Increment(ref sourceVersion);
            var previous = activeOpen;
            activeOpen = open;
            previous?.Cancel();
        }

        Task? operation = null;
        try
        {
            await openGate.WaitAsync(openToken).ConfigureAwait(false);
            // Native cleanup may block after cancellation. Keep the gate until that cleanup finishes.
            operation = Task.Run(() => OpenAndReleaseAsync(file, version, openToken));
            await operation.WaitAsync(openToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (openToken.IsCancellationRequested)
        {
            if (operation is not null)
                _ = ObserveOpenCompletionAsync(operation);

            cancellationToken.ThrowIfCancellationRequested();
            disposalToken.ThrowIfCancellationRequested();
            if (!IsCurrentSource(version))
                throw new OperationCanceledException("A newer media open superseded this request.", ex, openToken);

            throw new TimeoutException($"The media did not open within {OpenTimeout.TotalSeconds:g} seconds.", ex);
        }
        finally
        {
            lock (requestLock)
            {
                if (ReferenceEquals(activeOpen, open))
                    activeOpen = null;
            }
        }
    }

    protected bool IsCurrentSource(long version) =>
        Volatile.Read(ref sourceVersion) == version && !IsDisposed;

    protected bool IsDisposed => Volatile.Read(ref disposed) != 0;

    private async Task OpenAndReleaseAsync(string file, long version, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            timer.Stop();
            isPlaying = false;
            isMediaLoaded = false;
            CurrentMediaDuration = 0;

            var duration = await OnLoadAsync(file, version, cancellationToken).ConfigureAwait(false);
            lock (requestLock)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CurrentMediaDuration = duration;
                isMediaLoaded = true;
            }
        }
        finally
        {
            openGate.Release();
            if (IsCurrentSource(version))
            {
                OnPropertyChanged(nameof(IsPlaying));
                OnPropertyChanged(nameof(IsMediaLoaded));
                OnPropertyChanged(nameof(CurrentMediaDuration));
                OnPropertyChanged(nameof(CurrentTime));
            }
        }
    }

    private static async Task ObserveOpenCompletionAsync(Task operation)
    {
        await operation.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    /// <inheritdoc />
    public void Play()
    {
        if (IsMediaLoaded && !IsPlaying)
        {
            logger?.LogDebug("Starting playback.");
            OnPlay();
            IsPlaying = true;
            timer.Start();
        }
        else
        {
            logger?.LogWarning("Play ignored because already playing.");
        }
    }

    /// <inheritdoc />
    public void Pause()
    {
        logger?.LogDebug("Pause invoked.");

        if (IsMediaLoaded && IsPlaying)
        {
            logger?.LogDebug("Pausing playback.");
            OnPause();
            IsPlaying = false;
            timer.Stop();
        }
        else
        {
            logger?.LogWarning("Pause ignored because not playing.");
        }
    }

    /// <inheritdoc />
    public abstract void SetCrop(Point origin, Size size);

    protected abstract Task<long> OnLoadAsync(string file, long version, CancellationToken cancellationToken);
    protected abstract void OnPlay();
    protected abstract void OnPause();

    protected void OnMediaEndReached()
    {
        IsPlaying = false;
        CurrentTime = CurrentMediaDuration;
        MediaEndReached?.Invoke(this, EventArgs.Empty);
    }

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        disposal.Cancel();
        openGate.Wait();
        try
        {
            timer.Dispose();
            DisposePlayer();
        }
        finally
        {
            disposal.Dispose();
            openGate.Release();
        }
    }

    protected abstract void DisposePlayer();
}
