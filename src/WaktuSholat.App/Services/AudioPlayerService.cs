using System;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;

namespace WaktuSholat.App.Services;

public sealed class AudioPlayerService : IDisposable
{
    private const string EmbeddedChimeResourceName = "WaktuSholat.App.Assets.soft-chime.wav";
    private const string MciAlias = "waktusholat_audio";

    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _pollTimer;
    private readonly object _sync = new();
    private readonly object _chimeExtractSync = new();
    private SoundPlayer? _soundPlayer;
    private DateTime _soundPlayerEndUtc;
    private string? _cachedChimePath;
    private bool _usingMci;
    private bool _isPlaying;
    private bool _disposed;

    public AudioPlayerService()
        : this(Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher)
    {
    }

    public AudioPlayerService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _pollTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _pollTimer.Tick += OnPollTick;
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
            _pollTimer.Tick -= OnPollTick;
            StopInternal(notify: true);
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

        StopPlaybackResources();

        try
        {
            string safePath = filePath.Replace("\"", string.Empty);
            bool isWav = safePath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);

            uint openErr = SendMci($"open \"{safePath}\" type mpegvideo alias {MciAlias}");
            if (openErr != 0 && isWav)
            {
                CloseMci();
                openErr = SendMci($"open \"{safePath}\" type waveaudio alias {MciAlias}");
            }

            if (openErr == 0)
            {
                uint playErr = SendMci($"play {MciAlias} from 0");
                if (playErr != 0)
                {
                    playErr = SendMci($"play {MciAlias}");
                }

                if (playErr == 0)
                {
                    _usingMci = true;
                    _pollTimer.Start();
                    SetPlayingState(true);
                    return;
                }

                CloseMci();
            }

            if (isWav)
            {
                var soundPlayer = new SoundPlayer(safePath);
                soundPlayer.Load();
                soundPlayer.Play();
                _soundPlayer = soundPlayer;
                _soundPlayerEndUtc = DateTime.UtcNow.AddSeconds(4);
                _pollTimer.Start();
                SetPlayingState(true);
                return;
            }
        }
        catch
        {
            StopPlaybackResources();
        }

        if (isCustom && !_disposed)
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

    private void StopInternal(bool notify)
    {
        StopPlaybackResources();
        if (notify)
        {
            SetPlayingState(false);
        }
    }

    private void StopPlaybackResources()
    {
        _pollTimer.Stop();

        if (_usingMci)
        {
            _usingMci = false;
            CloseMci();
        }
        else
        {
            CloseMci();
        }

        if (_soundPlayer is not null)
        {
            try
            {
                _soundPlayer.Stop();
                _soundPlayer.Dispose();
            }
            catch
            {
                // Ignore teardown errors when the Windows audio endpoint disconnects.
            }

            _soundPlayer = null;
        }
    }

    private void OnPollTick(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            StopPlaybackResources();
            return;
        }

        if (_usingMci)
        {
            uint err = SendMci($"status {MciAlias} mode", out string modeText);
            if (err != 0 || !string.Equals(modeText.Trim(), "playing", StringComparison.OrdinalIgnoreCase))
            {
                StopInternal(notify: true);
            }

            return;
        }

        if (_soundPlayer is not null && DateTime.UtcNow >= _soundPlayerEndUtc)
        {
            StopInternal(notify: true);
        }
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

    private static uint SendMci(string command) => SendMci(command, out _);

    private static uint SendMci(string command, out string response)
    {
        var sb = new StringBuilder(128);
        uint err = mciSendString(command, sb, sb.Capacity, IntPtr.Zero);
        response = sb.ToString();
        return err;
    }

    private static void CloseMci()
    {
        try
        {
            _ = mciSendString($"stop {MciAlias}", null, 0, IntPtr.Zero);
            _ = mciSendString($"close {MciAlias}", null, 0, IntPtr.Zero);
        }
        catch
        {
            // Ignore MCI cleanup errors when no active alias exists.
        }
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern uint mciSendString(
        string command,
        StringBuilder? returnString,
        int returnLength,
        IntPtr hwndCallback);
}
