using System.ComponentModel;
using System.Drawing;
using Microsoft.Extensions.Logging;

namespace Okisioli.Teacups.Media.Playback;

/// <summary>Provides shared playback state and property notifications.</summary>
public abstract class NotifyPlayerBase : INotifyPlayer
{
    private static readonly TimeSpan OpenTimeout = TimeSpan.FromSeconds(15);
    private readonly ILogger<NotifyPlayerBase>? logger;
    private readonly SemaphoreSlim openGate = new(1, 1);
    private readonly Lock requestLock = new();
    private readonly CancellationTokenSource disposal = new();
    private readonly CancellationToken disposalToken;
    private CancellationTokenSource? activeOpen;
    private long requestVersion;
    private long sourceVersion;
    private int disposed;
    private Task? disposalTask;
    private PlaybackSnapshot playback = new(PlaybackState.Empty);
    private readonly Queue<PlaybackChange> playbackChanges = new();
    private bool notifying;

    private sealed record PlaybackSnapshot(PlaybackState State, long Time = 0, long Duration = 0, bool CanSeek = false)
    {
        public bool IsLoaded => State is PlaybackState.Paused or PlaybackState.Playing or PlaybackState.Stopped or PlaybackState.Ended;
    }

    private sealed record PlaybackChange(long Version, PlaybackSnapshot Before, PlaybackSnapshot After, bool RefreshSource);

    /// <summary>Playback values reported by the engine when a source becomes ready.</summary>
    protected readonly record struct OpenedPlayback(long Time, long Duration, bool CanSeek);

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;
    /// <inheritdoc />
    public event EventHandler? MediaEndReached;

    /// <inheritdoc />
    public bool IsMediaLoaded => Volatile.Read(ref playback).IsLoaded;

    /// <inheritdoc />
    public long CurrentMediaDuration => Volatile.Read(ref playback).Duration;

    /// <inheritdoc />
    public bool IsPlaying => State == PlaybackState.Playing;

    /// <inheritdoc />
    public PlaybackState State => Volatile.Read(ref playback).State;

    /// <inheritdoc />
    public bool CanSeek => Volatile.Read(ref playback).CanSeek;

    /// <inheritdoc />
    public long CurrentTime
    {
        get => Volatile.Read(ref playback).Time;
        set => WithLoadedPlayer(version =>
        {
            if (CanSeek)
                OnSeek(version, Math.Max(value, 0));
        });
    }

    protected NotifyPlayerBase(ILoggerFactory? loggerFactory = null)
    {
        disposalToken = disposal.Token;
        logger = loggerFactory?.CreateLogger<NotifyPlayerBase>();
    }

    /// <inheritdoc />
    public void Load(string source) => LoadAsync(source).GetAwaiter().GetResult();

    /// <inheritdoc />
    /// <remarks>The open has a 15-second deadline. Notifications can be raised on a background thread.</remarks>
    public async Task LoadAsync(string source, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        using var timeout = new CancellationTokenSource(OpenTimeout);
        using var open = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, timeout.Token, disposalToken);
        var openToken = open.Token;
        long version;
        lock (requestLock)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            openToken.ThrowIfCancellationRequested();
            version = Interlocked.Increment(ref requestVersion);
            var previous = activeOpen;
            activeOpen = open;
            previous?.Cancel();
        }

        Task? operation = null;
        try
        {
            await openGate.WaitAsync(openToken).ConfigureAwait(false);
            // Keep the gate until native cleanup finishes, even if the caller has already timed out.
            operation = Task.Run(() => OpenAndReleaseAsync(source, version, openToken));
            await operation.WaitAsync(openToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (openToken.IsCancellationRequested)
        {
            if (operation is not null)
                _ = ObserveOpenCompletionAsync(operation);

            SetOpenFailure(version, timeout.IsCancellationRequested ? PlaybackState.Failed : PlaybackState.Empty);
            cancellationToken.ThrowIfCancellationRequested();
            disposalToken.ThrowIfCancellationRequested();
            if (Volatile.Read(ref requestVersion) != version)
                throw new OperationCanceledException("A newer media open superseded this request.", ex, openToken);

            throw new TimeoutException($"The media did not open within {OpenTimeout.TotalSeconds:g} seconds.", ex);
        }
        catch (IOException)
        {
            SetOpenFailure(version, PlaybackState.Failed);
            throw;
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

    private async Task OpenAndReleaseAsync(string source, long version, CancellationToken cancellationToken)
    {
        var committed = false;
        try
        {
            // Until this worker owns the engine, the previous source remains active.
            lock (requestLock)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsDisposed)
                    throw new OperationCanceledException("The player was disposed before the media opened.", cancellationToken);

                Volatile.Write(ref sourceVersion, version);
                SetPlayback(new(PlaybackState.Opening), version, refreshSource: true);
            }

            var opened = await OnLoadAsync(source, version, cancellationToken).ConfigureAwait(false);
            lock (requestLock)
            {
                if (!cancellationToken.IsCancellationRequested && IsCurrentSource(version))
                {
                    openGate.Release();
                    committed = true;
                    SetPlayback(new(PlaybackState.Paused, opened.Time, opened.Duration, opened.CanSeek), version);
                }
            }

            if (!committed)
            {
                CloseMedia();
                cancellationToken.ThrowIfCancellationRequested();
                throw new OperationCanceledException("The player was disposed before the media opened.", cancellationToken);
            }
        }
        finally
        {
            if (!committed)
                openGate.Release();
        }
    }

    private void SetOpenFailure(long version, PlaybackState state)
    {
        lock (requestLock)
        {
            if (IsCurrentSource(version))
                SetPlayback(new(state), version);
        }
    }

    private static async Task ObserveOpenCompletionAsync(Task operation)
    {
        await operation.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    /// <inheritdoc />
    public void Play() => WithLoadedPlayer(() =>
    {
        if (!IsPlaying)
            OnPlay();
    });

    /// <inheritdoc />
    public void Pause() => WithLoadedPlayer(() =>
    {
        if (IsPlaying)
            OnPause();
    });

    protected void WithLoadedPlayer(Action action) => WithLoadedPlayer(_ => action());

    private void WithLoadedPlayer(Action<long> action)
    {
        if (IsDisposed || !openGate.Wait(0))
            return;

        try
        {
            long version;
            lock (requestLock)
            {
                if (IsDisposed || !playback.IsLoaded)
                    return;

                version = sourceVersion;
            }

            action(version);
        }
        finally
        {
            openGate.Release();
        }
    }

    /// <inheritdoc />
    public abstract void SetCrop(Point origin, Size size);

    protected abstract Task<OpenedPlayback> OnLoadAsync(string source, long version, CancellationToken cancellationToken);
    protected abstract void OnPlay();
    protected abstract void OnPause();
    protected abstract void OnSeek(long version, long time);

    protected void UpdatePlayback(long version, PlaybackState? state = null, long? time = null,
        long? duration = null, bool? canSeek = null)
    {
        lock (requestLock)
        {
            if (!IsCurrentSource(version) || !playback.IsLoaded)
                return;

            if (playback.State == PlaybackState.Ended && state is not (PlaybackState.Playing or PlaybackState.Failed))
                return;

            PlaybackSnapshot next = state switch
            {
                PlaybackState.Failed => new(PlaybackState.Failed),
                PlaybackState.Ended => playback with
                {
                    State = PlaybackState.Ended,
                    Time = Math.Max(playback.Time, playback.Duration),
                    CanSeek = false
                },
                _ => playback with
                {
                    State = state ?? playback.State,
                    Time = time.HasValue ? Math.Max(0, time.Value) : playback.Time,
                    Duration = duration.HasValue ? Math.Max(0, duration.Value) : playback.Duration,
                    CanSeek = canSeek ?? playback.CanSeek
                }
            };
            SetPlayback(next, version);
        }
    }

    private void SetPlayback(PlaybackSnapshot next, long version, bool refreshSource = false)
    {
        var previous = playback;
        // A new source can invalidate queued changes that bindings have not read yet.
        if (!refreshSource && previous == next)
            return;

        Volatile.Write(ref playback, next);
        playbackChanges.Enqueue(new(version, previous, next, refreshSource));
        if (!notifying)
        {
            notifying = true;
            ThreadPool.QueueUserWorkItem(_ => PublishPlaybackChanges());
        }
    }

    private void PublishPlaybackChanges()
    {
        while (true)
        {
            PlaybackChange change;
            lock (requestLock)
            {
                if (!playbackChanges.TryDequeue(out var pending))
                {
                    notifying = false;
                    return;
                }

                change = pending;
            }

            var before = change.Before;
            var after = change.After;
            Notify(nameof(State), before.State != after.State);
            Notify(nameof(IsPlaying), (before.State == PlaybackState.Playing) != (after.State == PlaybackState.Playing));
            Notify(nameof(IsMediaLoaded), before.IsLoaded != after.IsLoaded);
            Notify(nameof(CurrentMediaDuration), before.Duration != after.Duration);
            Notify(nameof(CurrentTime), before.Time != after.Time);
            Notify(nameof(CanSeek), before.CanSeek != after.CanSeek);
            if (before.State != PlaybackState.Ended && after.State == PlaybackState.Ended)
                Publish(() => MediaEndReached?.Invoke(this, EventArgs.Empty));

            void Notify(string property, bool changed)
            {
                if (changed || change.RefreshSource)
                    Publish(() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property)));
            }

            void Publish(Action notify)
            {
                if (!IsCurrentSource(change.Version))
                    return;

                try
                {
                    notify();
                }
                catch (Exception ex)
                {
                    logger?.LogError(ex, "A playback notification failed.");
                }
            }
        }
    }

    /// <inheritdoc />
    /// <remarks>Use <see cref="DisposeAsync"/> to avoid blocking while the engine shuts down.</remarks>
    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        lock (requestLock)
        {
            if (disposalTask is null)
            {
                Volatile.Write(ref disposed, 1);
                Volatile.Write(ref playback, new(PlaybackState.Empty));
                playbackChanges.Clear();
                disposalTask = Task.Run(DisposeAndReleaseAsync);
            }

            return new ValueTask(disposalTask);
        }
    }

    private async Task DisposeAndReleaseAsync()
    {
        disposal.Cancel();
        await openGate.WaitAsync().ConfigureAwait(false);
        try
        {
            DisposePlayer();
        }
        finally
        {
            disposal.Dispose();
            openGate.Release();
        }
    }

    protected abstract void CloseMedia();
    protected abstract void DisposePlayer();
}
