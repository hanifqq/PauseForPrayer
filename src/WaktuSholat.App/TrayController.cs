using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Win32;
using WaktuSholat.App.Services;
using WaktuSholat.App.Views;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Localization;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Providers;
using WaktuSholat.Core.Services;
using WaktuSholat.Core.Storage;
using Icon = System.Drawing.Icon;

namespace WaktuSholat.App;

public sealed class TrayController : IDisposable
{
    private const int MaxNotifyIconTextLength = 63;

    private readonly Dispatcher _dispatcher;
    private readonly SettingsStore _settingsStore;
    private readonly PrayerScheduleService _scheduleService;
    private readonly IpLocationClient _ipLocationClient;
    private readonly AudioPlayerService _audioPlayer;
    private readonly WindowsThemeService _themeService;
    private readonly Action<bool> _applyTheme;
    private readonly Action _shutdownApp;
    private readonly NotificationScheduler _scheduler = new();
    private readonly DispatcherTimer _tickTimer;
    private readonly CancellationTokenSource _lifetimeCts = new();

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _openScheduleItem;
    private readonly ToolStripMenuItem _silentModeItem;
    private readonly ToolStripMenuItem _stopAudioItem;
    private readonly ToolStripMenuItem _autoStartItem;
    private readonly ToolStripMenuItem _settingsItem;
    private readonly ToolStripMenuItem _exitItem;

    private AppSettings _settings;
    private readonly bool _shouldAttemptStartupIpDetection;
    private DailyPrayerSchedule _todaySchedule;
    private DailyPrayerSchedule _tomorrowSchedule;
    private DateTime _loadedDate;
    private Icon? _currentTrayIcon;
    private PopupWindow? _popupWindow;
    private SettingsWindow? _settingsWindow;
    private CancellationTokenSource? _refreshCts;
    private bool _isResumingFromSleep;
    private bool _disposed;

    public TrayController(
        Dispatcher dispatcher,
        AppSettings initialSettings,
        bool settingsFileExistedAtStartup,
        SettingsStore settingsStore,
        PrayerScheduleService scheduleService,
        IpLocationClient ipLocationClient,
        AudioPlayerService audioPlayer,
        WindowsThemeService themeService,
        Action<bool> applyTheme,
        Action shutdownApp)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _settings = initialSettings ?? throw new ArgumentNullException(nameof(initialSettings));
        _shouldAttemptStartupIpDetection = !settingsFileExistedAtStartup || !_settings.Location.IsLocationConfirmed;
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _scheduleService = scheduleService ?? throw new ArgumentNullException(nameof(scheduleService));
        _ipLocationClient = ipLocationClient ?? throw new ArgumentNullException(nameof(ipLocationClient));
        _audioPlayer = audioPlayer ?? throw new ArgumentNullException(nameof(audioPlayer));
        _themeService = themeService ?? throw new ArgumentNullException(nameof(themeService));
        _applyTheme = applyTheme ?? throw new ArgumentNullException(nameof(applyTheme));
        _shutdownApp = shutdownApp ?? throw new ArgumentNullException(nameof(shutdownApp));

        _loadedDate = DateTime.Today;
        _todaySchedule = CalculateOfflineFallback(_loadedDate, _settings);
        _tomorrowSchedule = CalculateOfflineFallback(_loadedDate.AddDays(1), _settings);

        _openScheduleItem = new ToolStripMenuItem();
        _openScheduleItem.Click += (_, _) => ShowPopup();

        _silentModeItem = new ToolStripMenuItem();
        _silentModeItem.Click += (_, _) => ToggleSilentMode();

        _stopAudioItem = new ToolStripMenuItem();
        _stopAudioItem.Click += (_, _) => _audioPlayer.Stop();

        _autoStartItem = new ToolStripMenuItem();
        _autoStartItem.Click += (_, _) => ToggleAutoStart();

        _settingsItem = new ToolStripMenuItem();
        _settingsItem.Click += (_, _) => OpenSettings();

        _exitItem = new ToolStripMenuItem();
        _exitItem.Click += (_, _) => _shutdownApp();

        _contextMenu = new ContextMenuStrip();
        _contextMenu.Items.AddRange(new ToolStripItem[]
        {
            _openScheduleItem,
            new ToolStripSeparator(),
            _silentModeItem,
            _stopAudioItem,
            _autoStartItem,
            new ToolStripSeparator(),
            _settingsItem,
            _exitItem
        });

        _notifyIcon = new NotifyIcon
        {
            ContextMenuStrip = _contextMenu,
            Visible = true
        };
        _notifyIcon.MouseClick += OnNotifyIconMouseClick;

        _themeService.ThemeChanged += OnThemeChanged;
        _audioPlayer.PlaybackStateChanged += OnAudioPlaybackStateChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.TimeChanged += OnSystemTimeChanged;

        bool actualAutoStart = AutoStartService.IsEnabled();
        if (_settings.AutoStart != actualAutoStart)
        {
            _settings.AutoStart = actualAutoStart;
            _settingsStore.Save(_settings);
        }

        UpdateTrayIcon();
        UpdateMenuLocalizationAndChecks();
        UpdateStopAudioState();
        UpdateTrayTooltip(DateTime.Now);

        _tickTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _tickTimer.Tick += OnBackgroundTick;
        _tickTimer.Start();

        _ = InitializeStartupAsync();
    }

    public void ShowPopup()
    {
        if (_disposed)
        {
            return;
        }

        PopupWindow popup = EnsurePopupWindow();
        popup.ShowPopup(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying);
    }

    public void TogglePopup()
    {
        if (_disposed)
        {
            return;
        }

        PopupWindow popup = EnsurePopupWindow();
        if (popup.IsVisible)
        {
            popup.HidePopup();
            return;
        }

        // Ignore the tray click that immediately follows a click-away Deactivated event on the tray icon.
        if (popup.WasRecentlyDeactivated)
        {
            return;
        }

        popup.ShowPopup(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying);
    }

    public void OpenSettings()
    {
        if (_disposed)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }

            _settingsWindow.Activate();
            return;
        }

        var window = new SettingsWindow(
            _settings,
            _settingsStore,
            _audioPlayer,
            _ipLocationClient,
            OnSettingsSaved);

        window.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow = window;
        window.Show();
        window.Activate();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tickTimer.Stop();
        _tickTimer.Tick -= OnBackgroundTick;

        _lifetimeCts.Cancel();
        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
        _lifetimeCts.Dispose();

        _themeService.ThemeChanged -= OnThemeChanged;
        _audioPlayer.PlaybackStateChanged -= OnAudioPlaybackStateChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.TimeChanged -= OnSystemTimeChanged;
        _notifyIcon.MouseClick -= OnNotifyIconMouseClick;

        if (_settingsWindow is not null)
        {
            _settingsWindow.Close();
            _settingsWindow = null;
        }

        if (_popupWindow is not null)
        {
            _popupWindow.CloseForShutdown();
            _popupWindow = null;
        }

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();

        if (_currentTrayIcon is not null)
        {
            _currentTrayIcon.Dispose();
            _currentTrayIcon = null;
        }
    }

    private PopupWindow EnsurePopupWindow()
    {
        if (_popupWindow is null)
        {
            _popupWindow = new PopupWindow(
                ToggleSilentMode,
                () => _audioPlayer.Stop(),
                OpenSettings,
                () => _ = HandleMidnightRolloverAsync());
        }

        return _popupWindow;
    }

    private async Task InitializeStartupAsync()
    {
        if (_shouldAttemptStartupIpDetection && !_disposed)
        {
            LocationInfo? detected = await _ipLocationClient.DetectLocationAsync(_lifetimeCts.Token).ConfigureAwait(true);
            if (!_disposed && detected is not null && !_settings.Location.IsLocationConfirmed)
            {
                _settings.Location = detected;
                _settingsStore.Save(_settings);
                _todaySchedule = CalculateOfflineFallback(DateTime.Today, _settings);
                _tomorrowSchedule = CalculateOfflineFallback(DateTime.Today.AddDays(1), _settings);
                UpdateTrayTooltip(DateTime.Now);
                if (_popupWindow is not null && _popupWindow.IsVisible)
                {
                    _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying);
                }
            }
        }

        await RefreshSchedulesAsync().ConfigureAwait(true);
        TrimStartupWorkingSet();
    }

    private static void TrimStartupWorkingSet()
    {
        try
        {
            GC.Collect(2, GCCollectionMode.Optimized, blocking: false);
            using Process current = Process.GetCurrentProcess();
            SetProcessWorkingSetSize(current.Handle, new IntPtr(-1), new IntPtr(-1));
        }
        catch
        {
            // Working-set trimming is best-effort for idle tray footprint.
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessWorkingSetSize(
        IntPtr hProcess,
        IntPtr dwMinimumWorkingSetSize,
        IntPtr dwMaximumWorkingSetSize);

    private async Task RefreshSchedulesAsync()
    {
        if (_disposed)
        {
            return;
        }

        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
        _refreshCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetimeCts.Token);
        CancellationToken ct = _refreshCts.Token;

        DateTime todayDate = DateTime.Today;
        LocationInfo locationSnapshot = _settings.Location;
        CalculationMethod methodSnapshot = _settings.Method;
        int offsetSnapshot = _settings.ManualOffsetMinutes;

        try
        {
            DailyPrayerSchedule today = await _scheduleService
                .GetDayScheduleAsync(todayDate, locationSnapshot, methodSnapshot, offsetSnapshot, ct)
                .ConfigureAwait(true);

            DailyPrayerSchedule tomorrow = await _scheduleService
                .GetDayScheduleAsync(todayDate.AddDays(1), locationSnapshot, methodSnapshot, offsetSnapshot, ct)
                .ConfigureAwait(true);

            if (ct.IsCancellationRequested || _disposed)
            {
                return;
            }

            _loadedDate = todayDate;
            _todaySchedule = today;
            _tomorrowSchedule = tomorrow;

            UpdateTrayTooltip(DateTime.Now);
            if (_popupWindow is not null && _popupWindow.IsVisible)
            {
                _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying);
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer refresh or shutdown.
        }
        catch
        {
            // Keep existing offline fallback schedule when network or storage fails unexpectedly.
        }
    }

    private async Task HandleMidnightRolloverAsync()
    {
        if (_disposed)
        {
            return;
        }

        DateTime todayDate = DateTime.Today;
        _loadedDate = todayDate;
        _scheduler.ResetDailyHistory(todayDate);
        _todaySchedule = CalculateOfflineFallback(todayDate, _settings);
        _tomorrowSchedule = CalculateOfflineFallback(todayDate.AddDays(1), _settings);

        UpdateTrayTooltip(DateTime.Now);
        if (_popupWindow is not null && _popupWindow.IsVisible)
        {
            _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying);
        }

        await RefreshSchedulesAsync().ConfigureAwait(true);
    }

    private void OnBackgroundTick(object? sender, EventArgs e)
    {
        if (_disposed || _isResumingFromSleep)
        {
            return;
        }

        DateTime now = DateTime.Now;
        if (now.Date != _loadedDate)
        {
            _ = HandleMidnightRolloverAsync();
        }

        IReadOnlyList<PrayerAlertEvent> alerts = _scheduler.EvaluateTick(
            now,
            _todaySchedule,
            _settings,
            isWakeFromSleep: false);

        foreach (PrayerAlertEvent alert in alerts)
        {
            HandlePrayerAlert(alert);
        }

        UpdateTrayTooltip(now);
    }

    private void HandlePrayerAlert(PrayerAlertEvent alert)
    {
        _audioPlayer.PlayForAlert(
            _settings.SilentMode,
            alert.ForceSilent,
            alert.AlertType,
            _settings.CustomAudioPath);

        string lang = _settings.Language;
        string prayerLabel = Strings.PrayerLabel(alert.Prayer, lang);
        string prayerTime = string.Format(
            CultureInfo.InvariantCulture,
            "{0:HH:mm}",
            alert.ScheduledAt);

        string title;
        string body;
        if (alert.AlertType == AlertType.PrePrayer)
        {
            title = string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("ToastPrePrayerTitle", lang),
                prayerLabel);
            body = string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("ToastPrePrayerBody", lang),
                _settings.PrePrayerMinutes,
                prayerLabel,
                prayerTime);
        }
        else
        {
            title = string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("ToastExactTimeTitle", lang),
                prayerLabel);
            body = string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("ToastExactTimeBody", lang),
                prayerLabel,
                prayerTime,
                _settings.Location.Name);
        }

        bool showStopAudio = !_settings.SilentMode
            && !alert.ForceSilent
            && alert.AlertType == AlertType.ExactTime;

        ToastNotificationWindow.ShowToast(
            title,
            body,
            Strings.Get("ToastStopAudio", lang),
            Strings.Get("CommonClose", lang),
            showStopAudio,
            _themeService.IsLightTheme,
            ShowPopup,
            () => _audioPlayer.Stop());
    }

    private void ToggleSilentMode()
    {
        _settings.SilentMode = !_settings.SilentMode;
        if (_settings.SilentMode && _audioPlayer.IsPlaying)
        {
            _audioPlayer.Stop();
        }

        _settingsStore.Save(_settings);
        UpdateTrayIcon();
        UpdateMenuLocalizationAndChecks();
        UpdateTrayTooltip(DateTime.Now);

        if (_popupWindow is not null && _popupWindow.IsVisible)
        {
            _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying);
        }
    }

    private void ToggleAutoStart()
    {
        bool next = !_settings.AutoStart;
        _settings.AutoStart = next;
        _settingsStore.Save(_settings);

        try
        {
            AutoStartService.SetEnabled(next);
        }
        catch
        {
            // Keep preference saved even if registry write is restricted.
        }

        UpdateMenuLocalizationAndChecks();
    }

    private void OnSettingsSaved(AppSettings updatedSettings)
    {
        _settings = updatedSettings;
        _todaySchedule = CalculateOfflineFallback(DateTime.Today, _settings);
        _tomorrowSchedule = CalculateOfflineFallback(DateTime.Today.AddDays(1), _settings);

        UpdateTrayIcon();
        UpdateMenuLocalizationAndChecks();
        UpdateTrayTooltip(DateTime.Now);

        if (_popupWindow is not null && _popupWindow.IsVisible)
        {
            _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying);
        }

        _ = RefreshSchedulesAsync();
    }

    private void UpdateTrayIcon()
    {
        Icon nextIcon = TrayIconGenerator.CreateIcon(_themeService.IsLightTaskbar, _settings.SilentMode);
        Icon? previous = _currentTrayIcon;
        _currentTrayIcon = nextIcon;
        _notifyIcon.Icon = nextIcon;
        previous?.Dispose();
    }

    private void UpdateMenuLocalizationAndChecks()
    {
        string lang = _settings.Language;
        _openScheduleItem.Text = Strings.Get("TrayOpenSchedule", lang);
        _silentModeItem.Text = Strings.Get("TraySilentMode", lang);
        _silentModeItem.Checked = _settings.SilentMode;
        _stopAudioItem.Text = Strings.Get("TrayStopAudio", lang);
        _autoStartItem.Text = Strings.Get("TrayAutoStart", lang);
        _autoStartItem.Checked = _settings.AutoStart;
        _settingsItem.Text = Strings.Get("TraySettings", lang);
        _exitItem.Text = Strings.Get("TrayExit", lang);
    }

    private void UpdateStopAudioState()
    {
        bool playing = _audioPlayer.IsPlaying;
        _stopAudioItem.Enabled = playing;
        _stopAudioItem.Visible = playing;

        if (_popupWindow is not null && _popupWindow.IsVisible)
        {
            _popupWindow.UpdateAudioPlaying(playing);
        }
    }

    private void UpdateTrayTooltip(DateTime now)
    {
        _notifyIcon.Text = BuildTrayTooltip(now, _todaySchedule, _tomorrowSchedule, _settings);
    }

    internal static string BuildTrayTooltip(
        DateTime now,
        DailyPrayerSchedule today,
        DailyPrayerSchedule tomorrow,
        AppSettings settings)
    {
        string lang = settings.Language;
        CountdownSnapshot snapshot = CountdownStateMachine.Evaluate(now, today, tomorrow);
        TimeSpan remaining = snapshot.Remaining < TimeSpan.Zero ? TimeSpan.Zero : snapshot.Remaining;

        string remText = string.Format(
            CultureInfo.InvariantCulture,
            "{0:D2}:{1:D2}",
            (int)remaining.TotalHours,
            remaining.Minutes);

        string targetTimeText = string.Format(
            CultureInfo.InvariantCulture,
            "{0:HH:mm}",
            snapshot.TargetDateTime);

        string core = snapshot.IsTomorrowTarget
            ? string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("TooltipTomorrowSubuh", lang),
                remText,
                targetTimeText)
            : string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("TooltipCountdown", lang),
                Strings.PrayerLabel(snapshot.TargetPrayer, lang),
                remText,
                targetTimeText);

        string appTitle = Strings.Get("AppTitle", lang);
        string silentSuffix = settings.SilentMode
            ? $" [{Strings.Get("TooltipSilentSuffix", lang)}]"
            : string.Empty;

        string candidate = $"{appTitle}: {core}{silentSuffix}";
        if (candidate.Length <= MaxNotifyIconTextLength)
        {
            return candidate;
        }

        // WinForms NotifyIcon.Text throws ArgumentOutOfRangeException on net48 if length >= 64.
        string compact = $"{core}{silentSuffix}";
        if (compact.Length <= MaxNotifyIconTextLength)
        {
            return compact;
        }

        return compact.Substring(0, MaxNotifyIconTextLength);
    }

    private DailyPrayerSchedule ResolveImmediateSchedule(DateTime date, AppSettings settings)
    {
        if (_scheduleService.TryGetCachedDaySchedule(
                date,
                settings.Location,
                settings.Method,
                settings.ManualOffsetMinutes,
                out DailyPrayerSchedule? cached)
            && cached is not null)
        {
            return cached;
        }

        return CalculateOfflineFallback(date, settings);
    }

    private static DailyPrayerSchedule CalculateOfflineFallback(DateTime date, AppSettings settings)
    {
        return AstronomicalPrayerCalculator.CalculateDay(
            date.Date,
            settings.Location,
            settings.Method,
            settings.ManualOffsetMinutes);
    }

    private void OnNotifyIconMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            TogglePopup();
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        DispatchIfAlive(() =>
        {
            _applyTheme(_themeService.IsLightTheme);
            UpdateTrayIcon();
        });
    }

    private void OnAudioPlaybackStateChanged(object? sender, EventArgs e)
    {
        DispatchIfAlive(UpdateStopAudioState);
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume)
        {
            return;
        }

        DateTime wakeTime = DateTime.Now;
        DispatchIfAlive(() => _ = HandleSystemResumeAsync(wakeTime));
    }

    private async Task HandleSystemResumeAsync(DateTime wakeTime)
    {
        if (_disposed || _isResumingFromSleep)
        {
            return;
        }

        _isResumingFromSleep = true;
        _tickTimer.Stop();
        try
        {
            if (wakeTime.Date != _loadedDate)
            {
                _loadedDate = wakeTime.Date;
                _scheduler.ResetDailyHistory(wakeTime.Date);
                _todaySchedule = ResolveImmediateSchedule(wakeTime.Date, _settings);
                _tomorrowSchedule = ResolveImmediateSchedule(wakeTime.Date.AddDays(1), _settings);

                if (_popupWindow is not null && _popupWindow.IsVisible)
                {
                    _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying);
                }
            }

            IReadOnlyList<PrayerAlertEvent> wakeAlerts = _scheduler.EvaluateTick(
                wakeTime,
                _todaySchedule,
                _settings,
                isWakeFromSleep: true);

            foreach (PrayerAlertEvent alert in wakeAlerts)
            {
                HandlePrayerAlert(alert);
            }

            UpdateTrayTooltip(DateTime.Now);

            await RefreshSchedulesAsync().ConfigureAwait(true);
        }
        finally
        {
            _isResumingFromSleep = false;
            if (!_disposed)
            {
                _tickTimer.Start();
            }
        }
    }

    private void OnSystemTimeChanged(object? sender, EventArgs e)
    {
        DispatchIfAlive(() => _ = HandleSystemTimeChangedAsync());
    }

    private async Task HandleSystemTimeChangedAsync()
    {
        if (_disposed)
        {
            return;
        }

        if (DateTime.Today != _loadedDate)
        {
            await HandleMidnightRolloverAsync().ConfigureAwait(true);
            return;
        }

        UpdateTrayTooltip(DateTime.Now);
        if (_popupWindow is not null && _popupWindow.IsVisible)
        {
            _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying);
        }

        await RefreshSchedulesAsync().ConfigureAwait(true);
    }

    private void DispatchIfAlive(Action action)
    {
        if (_disposed || _dispatcher.HasShutdownStarted || _dispatcher.HasShutdownFinished)
        {
            return;
        }

        _dispatcher.BeginInvoke(action);
    }
}
