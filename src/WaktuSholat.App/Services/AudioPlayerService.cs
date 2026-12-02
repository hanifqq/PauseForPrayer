using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;

namespace WaktuSholat.App.Services;

public sealed class AudioPlayerService : IDisposable
{
    private const string EmbeddedChimeResourceName = "WaktuSholat.App.Assets.soft-chime.wav";

    private readonly Dispatcher _dispatcher;
    private readonly object _sync = new();
    private readonly object _chimeExtractSync = new();
    private MediaPlayer? _player;
    private string? _cachedChimePath;
    private int _playbackGeneration;
    private bool _isCurrentCustom;
    private bool _isPlaying;
    private bool _disposed;

    public AudioPlayerService()
        : this(Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher)
    {
    }

    public AudioPlayerService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    public bool IsPlaying
    {
        get
        {
            lock (_sync)
            {
                return _isPlaying;
            }
        }
    }

    public event EventHandler? PlaybackStateChanged;

    public void PlayForAlert(bool silentMode, bool forceSilent, AlertType alertType, string? customAudioPath)
    {
        if (_disposed)
        {
            return;
        }

        AudioPlaybackTarget target = AudioPathResolver.Resolve(
            silentMode,
            forceSilent,
            alertType,
            customAudioPath,
            File.Exists);

        switch (target)
        {
            case AudioPlaybackTarget.None:
                return;
            case AudioPlaybackTarget.CustomFile:
                DispatchPlay(customAudioPath!, isCustom: true);
                break;
            case AudioPlaybackTarget.BuiltInChime:
                DispatchPlayBuiltInChime();
                break;
        }
    }

    public void PlayPreview(string? customAudioPath)
    {
        if (_disposed)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(customAudioPath) && File.Exists(customAudioPath))
        {
            DispatchPlay(customAudioPath!, isCustom: true);
            return;
        }

        DispatchPlayBuiltInChime();
    }

    public void Stop()
    {
        if (_disposed)
        {
            return;
        }

        RunOnDispatcher(() => StopInternal(notify: true));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        RunOnDispatcher(() =>
        {
            StopInternal(notify: true);
            if (_player is not null)
            {
                _player.MediaEnded -= OnMediaEnded;
                _player.MediaFailed -= OnMediaFailed;
                _player.Close();
                _player = null;
            }
        });
    }

    private void DispatchPlayBuiltInChime()
    {
        string? chimePath = EnsureEmbeddedChimeExtracted();
        if (string.IsNullOrEmpty(chimePath))
        {
            SetPlayingState(false);
            return;
        }

        DispatchPlay(chimePath!, isCustom: false);
    }

    private void DispatchPlay(string filePath, bool isCustom)
    {
        RunOnDispatcher(() => PlayInternal(filePath, isCustom));
    }

    private void PlayInternal(string filePath, bool isCustom)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            MediaPlayer player = EnsurePlayer();
            player.Stop();
            player.Close();

            int generation;
            lock (_sync)
            {
                _playbackGeneration++;
                generation = _playbackGeneration;
                _isCurrentCustom = isCustom;
            }

            player.Open(new Uri(filePath, UriKind.Absolute));
            player.Play();

            // Guard against synchronous MediaFailed inside Open/Play before setting IsPlaying.
            bool notifyStarted = false;
            lock (_sync)
            {
                if (_playbackGeneration == generation)
                {
                    notifyStarted = !_isPlaying;
                    _isPlaying = true;
                }
            }

            if (notifyStarted)
            {
                PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        catch
        {
            if (isCustom)
            {
                string? fallbackPath = EnsureEmbeddedChimeExtracted();
                if (!string.IsNullOrEmpty(fallbackPath))
                {
                    PlayInternal(fallbackPath!, isCustom: false);
                    return;
                }
            }

            SetPlayingState(false);
        }
    }

    private void StopInternal(bool notify)
    {
        lock (_sync)
        {
            _playbackGeneration++;
            _isCurrentCustom = false;
        }

        if (_player is not null)
        {
            try
            {
                _player.Stop();
                _player.Close();
            }
            catch
            {
                // Ignore media teardown errors when audio device is unavailable.
            }
        }

        if (notify)
        {
            SetPlayingState(false);
        }
    }

    private MediaPlayer EnsurePlayer()
    {
        if (_player is null)
        {
            _player = new MediaPlayer();
            _player.MediaEnded += OnMediaEnded;
            _player.MediaFailed += OnMediaFailed;
        }

        return _player;
    }

    private void OnMediaEnded(object? sender, EventArgs e)
    {
        lock (_sync)
        {
            _playbackGeneration++;
            _isCurrentCustom = false;
        }

        SetPlayingState(false);
    }

    private void OnMediaFailed(object? sender, ExceptionEventArgs e)
    {
        bool wasCustom;
        lock (_sync)
        {
            _playbackGeneration++;
            wasCustom = _isCurrentCustom;
            _isCurrentCustom = false;
        }

        if (wasCustom && !_disposed)
        {
            string? fallbackPath = EnsureEmbeddedChimeExtracted();
            if (!string.IsNullOrEmpty(fallbackPath))
            {
                PlayInternal(fallbackPath!, isCustom: false);
                return;
            }
        }

        SetPlayingState(false);
    }

    private void SetPlayingState(bool value)
    {
        bool changed;
        lock (_sync)
        {
            changed = _isPlaying != value;
            _isPlaying = value;
        }

        if (changed)
        {
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private string? EnsureEmbeddedChimeExtracted()
    {
        lock (_chimeExtractSync)
        {
            if (!string.IsNullOrEmpty(_cachedChimePath) && File.Exists(_cachedChimePath))
            {
                return _cachedChimePath;
            }

            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                using Stream? stream = assembly.GetManifestResourceStream(EmbeddedChimeResourceName);
                if (stream is null)
                {
                    return null;
                }

                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WaktuSholat",
                    "Cache");
                Directory.CreateDirectory(folder);

                string targetPath = Path.Combine(folder, "soft-chime.wav");
                if (!File.Exists(targetPath) || new FileInfo(targetPath).Length != stream.Length)
                {
                    string tempPath = targetPath + ".tmp";
                    using (FileStream fs = File.Create(tempPath))
                    {
                        stream.CopyTo(fs);
                    }

                    if (File.Exists(targetPath))
                    {
                        File.Delete(targetPath);
                    }

                    File.Move(tempPath, targetPath);
                }

                _cachedChimePath = targetPath;
                return targetPath;
            }
            catch
            {
                return null;
            }
        }
    }

    private void RunOnDispatcher(Action action)
    {
        if (_dispatcher.CheckAccess())
        {
            action();
            return;
        }

        if (_dispatcher.HasShutdownStarted || _dispatcher.HasShutdownFinished)
        {
            return;
        }

        _dispatcher.BeginInvoke(action);
    }
}
