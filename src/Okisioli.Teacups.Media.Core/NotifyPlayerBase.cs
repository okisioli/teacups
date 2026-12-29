using System.ComponentModel;
using System.Drawing;
using Microsoft.Extensions.Logging;
using Timer = System.Timers.Timer;

namespace Okisioli.Teacups.Media.Core;

/// <summary>Provides shared playback state and property notifications.</summary>
public abstract class NotifyPlayerBase : INotifyPlayer
{
    private readonly ILogger<NotifyPlayerBase>? logger;
    private readonly Timer timer;
    private long currentTime;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;
    /// <inheritdoc />
    public event EventHandler? MediaEndReached;

    private bool isMediaLoaded;
    /// <inheritdoc />
    public bool IsMediaLoaded
    {
        get => isMediaLoaded;
        private set
        {
            isMediaLoaded = value;
            OnPropertyChanged(nameof(IVideoPlayer.IsMediaLoaded));
            OnPropertyChanged(nameof(IVideoPlayer.CurrentMediaDuration));
        }
    }

    /// <inheritdoc />
    public long CurrentMediaDuration { get; private set; }

    protected abstract long GetCurrentMediaDuration();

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
        logger?.LogDebug($"Loading file '{file}'.");

        if (!File.Exists(file))
            throw new FileNotFoundException(file);

        bool success = OnLoad(file); // TODO try/catch loading error

        if (success)
        {
            IsPlaying = false;
            IsMediaLoaded = true;
            CurrentMediaDuration = GetCurrentMediaDuration();
            logger?.LogDebug($"Media duration detected as {CurrentMediaDuration} ms.");
        }
        else
        {
            IsMediaLoaded = false;
            CurrentMediaDuration = 0;
            logger?.LogError($"Unable to parse or play the provided file..");
            throw new InvalidDataException("Unable to parse or play the provided file.");
        }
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

    protected abstract bool OnLoad(string file);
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
    public abstract void Dispose();
}
