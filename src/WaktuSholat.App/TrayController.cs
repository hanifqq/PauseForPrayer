using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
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

public enum NotificationPreviewKind
{
    PrePrayer,
    ExactTime,
    EndingSoon,
    SpecialDay
}

public sealed class TrayController : IDisposable
{
    private const int MaxNotifyIconTextLength = 63;

    private readonly Dispatcher _dispatcher;
    private readonly SettingsStore _settingsStore;
    private readonly PrayerScheduleService _scheduleService;
    private readonly IpLocationClient _ipLocationClient;
    private readonly AppUpdateService _updateService;
    private readonly AudioPlayerService _audioPlayer;
    private readonly WindowsThemeService _themeService;
    private readonly Action<ThemePack, ThemeAppearanceMode> _applyTheme;
    private readonly Action _shutdownApp;
    private readonly NotificationScheduler _scheduler = new();
    private readonly DispatcherTimer _tickTimer;
    private readonly DispatcherTimer _updateCheckTimer;
    private readonly CancellationTokenSource _lifetimeCts = new();

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _openScheduleItem;
    private readonly ToolStripMenuItem _openCalendarItem;
    private readonly ToolStripMenuItem _silentModeItem;
    private readonly ToolStripMenuItem _stopAudioItem;
    private readonly ToolStripMenuItem _autoStartItem;
    private readonly ToolStripMenuItem _installUpdateItem;
    private readonly ToolStripMenuItem _settingsItem;
    private readonly ToolStripMenuItem _aboutItem;
    private readonly ToolStripMenuItem _exitItem;

    private AppSettings _settings;
    private readonly bool _shouldAttemptStartupIpDetection;
    private DailyPrayerSchedule _todaySchedule;
    private DailyPrayerSchedule _tomorrowSchedule;
    private DateTime _loadedDate;
    private Icon? _currentTrayIcon;
    private PopupWindow? _popupWindow;
    private CalendarWindow? _calendarWindow;
    private SettingsWindow? _settingsWindow;
    private AboutWindow? _aboutWindow;
    private CancellationTokenSource? _refreshCts;
    private UpdateInfo? _readyUpdateInfo;
    private string? _readyInstallerPath;
    private bool _isCheckingUpdate;
    private bool _isResumingFromSleep;
    private bool _disposed;

    public TrayController(
        Dispatcher dispatcher,
        AppSettings initialSettings,
        bool settingsFileExistedAtStartup,
        SettingsStore settingsStore,
        PrayerScheduleService scheduleService,
        IpLocationClient ipLocationClient,
        AppUpdateService updateService,
        AudioPlayerService audioPlayer,
        WindowsThemeService themeService,
        Action<ThemePack, ThemeAppearanceMode> applyTheme,
        Action shutdownApp)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _settings = initialSettings ?? throw new ArgumentNullException(nameof(initialSettings));
        _shouldAttemptStartupIpDetection = !settingsFileExistedAtStartup || !_settings.Location.IsLocationConfirmed;
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _scheduleService = scheduleService ?? throw new ArgumentNullException(nameof(scheduleService));
        _ipLocationClient = ipLocationClient ?? throw new ArgumentNullException(nameof(ipLocationClient));
        _updateService = updateService ?? throw new ArgumentNullException(nameof(updateService));
        _audioPlayer = audioPlayer ?? throw new ArgumentNullException(nameof(audioPlayer));
        _themeService = themeService ?? throw new ArgumentNullException(nameof(themeService));
        _applyTheme = applyTheme ?? throw new ArgumentNullException(nameof(applyTheme));
        _shutdownApp = shutdownApp ?? throw new ArgumentNullException(nameof(shutdownApp));

        _loadedDate = DateTime.Today;
        _todaySchedule = CalculateOfflineFallback(_loadedDate, _settings);
        _tomorrowSchedule = CalculateOfflineFallback(_loadedDate.AddDays(1), _settings);

        _openScheduleItem = new ToolStripMenuItem();
        _openScheduleItem.Click += (_, _) => ShowPopup();

        _openCalendarItem = new ToolStripMenuItem();
        _openCalendarItem.Click += (_, _) => OpenCalendar();

        _silentModeItem = new ToolStripMenuItem();
        _silentModeItem.Click += (_, _) => ToggleSilentMode();

        _stopAudioItem = new ToolStripMenuItem();
        _stopAudioItem.Click += (_, _) => _audioPlayer.Stop();

        _autoStartItem = new ToolStripMenuItem();
        _autoStartItem.Click += (_, _) => ToggleAutoStart();

        _installUpdateItem = new ToolStripMenuItem { Visible = false };
        _installUpdateItem.Click += (_, _) => PromptAndInstallReadyUpdate();

        _settingsItem = new ToolStripMenuItem();
        _settingsItem.Click += (_, _) => OpenSettings();

        _aboutItem = new ToolStripMenuItem();
        _aboutItem.Click += (_, _) => OpenAbout();

        _exitItem = new ToolStripMenuItem();
        _exitItem.Click += (_, _) => _shutdownApp();

        _contextMenu = new ContextMenuStrip();
        _contextMenu.Items.AddRange(new ToolStripItem[]
        {
            _openScheduleItem,
            _openCalendarItem,
            new ToolStripSeparator(),
            _silentModeItem,
            _stopAudioItem,
            _autoStartItem,
            _installUpdateItem,
            new ToolStripSeparator(),
            _settingsItem,
            _aboutItem,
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

        _updateCheckTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
        {
            Interval = TimeSpan.FromHours(24)
        };
        _updateCheckTimer.Tick += (_, _) => _ = RunBackgroundUpdateCheckAsync();
        _updateCheckTimer.Start();

        _ = InitializeStartupAsync();
    }

    public static Version CurrentAppVersion
    {
        get
        {
            Version? asmVersion = Assembly.GetExecutingAssembly().GetName().Version;
            if (asmVersion is null)
            {
                return new Version(1, 0, 0);
            }

            return asmVersion.Revision > 0
                ? new Version(asmVersion.Major, asmVersion.Minor, Math.Max(0, asmVersion.Build), asmVersion.Revision)
                : new Version(asmVersion.Major, asmVersion.Minor, Math.Max(0, asmVersion.Build));
        }
    }

    public string? ReadyUpdateVersion => _readyUpdateInfo?.VersionText;

    public void ShowPopup()
    {
        if (_disposed)
        {
            return;
        }

        PopupWindow popup = EnsurePopupWindow();
        popup.ShowPopup(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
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

        popup.ShowPopup(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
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
            ForceRefreshScheduleAsync,
            CheckAndDownloadUpdateAsync,
            PromptAndInstallReadyUpdate,
            () => ReadyUpdateVersion,
            PreviewNotification,
            OnSettingsSaved,
            OpenAbout,
            ApplyThemeAndChrome,
            () => _themeService.IsLightTheme);

        window.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow = window;
        window.Show();
        window.Activate();
    }

    public void OpenCalendar()
    {
        if (_disposed)
        {
            return;
        }

        if (_calendarWindow is not null)
        {
            if (_calendarWindow.WindowState == WindowState.Minimized)
            {
                _calendarWindow.WindowState = WindowState.Normal;
            }

            _calendarWindow.Activate();
            return;
        }

        var window = new CalendarWindow(_settings, _scheduleService);
        window.Closed += (_, _) => _calendarWindow = null;
        _calendarWindow = window;
        window.Show();
        window.Activate();
    }

    public void OpenAbout()
    {
        if (_disposed)
        {
            return;
        }

        if (_aboutWindow is not null)
        {
            if (_aboutWindow.WindowState == WindowState.Minimized)
            {
                _aboutWindow.WindowState = WindowState.Normal;
            }

            _aboutWindow.Activate();
            return;
        }

        var window = new AboutWindow(_settings.Language, CurrentAppVersion.ToString(3));
        window.Closed += (_, _) => _aboutWindow = null;
        _aboutWindow = window;
        window.Show();
        window.Activate();
    }

    public async Task<ScheduleRefreshResult> ForceRefreshScheduleAsync(
        LocationInfo location,
        CalculationMethod method,
        int manualOffsetMinutes,
        CancellationToken ct)
    {
        DateTime todayDate = DateTime.Today;
        ScheduleRefreshResult todayResult = await _scheduleService
            .ForceRefreshDayScheduleAsync(todayDate, location, method, manualOffsetMinutes, ct)
            .ConfigureAwait(true);

        ScheduleRefreshResult tomorrowResult = await _scheduleService
            .ForceRefreshDayScheduleAsync(todayDate.AddDays(1), location, method, manualOffsetMinutes, ct)
            .ConfigureAwait(true);

        if (!_disposed)
        {
            _loadedDate = todayDate;
            _todaySchedule = todayResult.Schedule;
            _tomorrowSchedule = tomorrowResult.Schedule;
            UpdateTrayTooltip(DateTime.Now);

            if (_popupWindow is not null && _popupWindow.IsVisible)
            {
                _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
            }
        }

        return todayResult;
    }

    public async Task<UpdateCheckResult> CheckAndDownloadUpdateAsync(string? feedUrlOverride, CancellationToken ct)
    {
        if (_isCheckingUpdate)
        {
            return _readyUpdateInfo is not null
                ? UpdateCheckResult.Available(_readyUpdateInfo)
                : UpdateCheckResult.UpToDate();
        }

        _isCheckingUpdate = true;
        try
        {
            string? effectiveFeed = string.IsNullOrWhiteSpace(feedUrlOverride)
                ? _settings.UpdateFeedUrl
                : feedUrlOverride!.Trim();

            UpdateCheckResult check = await _updateService
                .CheckForUpdateAsync(effectiveFeed, CurrentAppVersion, ct)
                .ConfigureAwait(true);

            if (!check.Succeeded || !check.UpdateAvailable || check.Update is null)
            {
                return check;
            }

            string updatesDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WaktuSholat",
                "updates");

            string downloadedPath = await _updateService
                .DownloadUpdateAsync(check.Update, updatesDir, ct)
                .ConfigureAwait(true);

            _readyUpdateInfo = check.Update;
            _readyInstallerPath = downloadedPath;
            UpdateMenuLocalizationAndChecks();

            if (_popupWindow is not null && _popupWindow.IsVisible)
            {
                _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
            }

            return check;
        }
        finally
        {
            _isCheckingUpdate = false;
        }
    }

    public void PromptAndInstallReadyUpdate()
    {
        if (_disposed || _readyUpdateInfo is null || string.IsNullOrWhiteSpace(_readyInstallerPath) || !File.Exists(_readyInstallerPath))
        {
            return;
        }

        string lang = _settings.Language;
        string title = Strings.Get("UpdateConfirmTitle", lang);
        string body = string.Format(
            CultureInfo.InvariantCulture,
            Strings.Get("UpdateConfirmBody", lang),
            _readyUpdateInfo.VersionText);

        MessageBoxResult answer = System.Windows.MessageBox.Show(
            body,
            title,
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        var startInfo = new ProcessStartInfo(_readyInstallerPath!, "/SILENT /AUTOUPDATE=1")
        {
            UseShellExecute = true
        };
        Process.Start(startInfo);
        _shutdownApp();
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
        _updateCheckTimer.Stop();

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

        if (_calendarWindow is not null)
        {
            _calendarWindow.Close();
            _calendarWindow = null;
        }

        if (_aboutWindow is not null)
        {
            _aboutWindow.Close();
            _aboutWindow = null;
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
                () => _ = HandleMidnightRolloverAsync(),
                PromptAndInstallReadyUpdate,
                OpenCalendar);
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
                    _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
                }
            }
        }

        await RefreshSchedulesAsync().ConfigureAwait(true);
        TrimStartupWorkingSet();

        if (_settings.AutoUpdateEnabled && !string.IsNullOrWhiteSpace(_settings.UpdateFeedUrl) && !_disposed)
        {
            _ = RunDelayedStartupUpdateCheckAsync();
        }
    }

    private async Task RunDelayedStartupUpdateCheckAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), _lifetimeCts.Token).ConfigureAwait(true);
            await RunBackgroundUpdateCheckAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RunBackgroundUpdateCheckAsync()
    {
        if (_disposed || !_settings.AutoUpdateEnabled || string.IsNullOrWhiteSpace(_settings.UpdateFeedUrl))
        {
            return;
        }

        try
        {
            bool wasAlreadyReady = _readyUpdateInfo is not null;
            UpdateCheckResult result = await CheckAndDownloadUpdateAsync(_settings.UpdateFeedUrl, _lifetimeCts.Token)
                .ConfigureAwait(true);

            if (!wasAlreadyReady && result.UpdateAvailable && _readyUpdateInfo is not null && !_disposed)
            {
                string lang = _settings.Language;
                string title = string.Format(
                    CultureInfo.InvariantCulture,
                    Strings.Get("ToastUpdateReadyTitle", lang),
                    _readyUpdateInfo.VersionText);
                string body = Strings.Get("ToastUpdateReadyBody", lang);

                ToastNotificationWindow.ShowToast(
                    title,
                    body,
                    Strings.Get("CommonClose", lang),
                    ResolveEffectiveIsLight(_settings.ThemeMode),
                    PromptAndInstallReadyUpdate,
                    _settings.NotificationDurationSeconds,
                    themePack: _settings.ThemePack);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            // Background update checks fail silently; user can retry manually from Settings.
        }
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
                _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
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
            _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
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

        HandlePrayerAlerts(alerts);

        UpdateTrayTooltip(now);
    }

    private void HandlePrayerAlerts(IReadOnlyList<PrayerAlertEvent> alerts)
    {
        if (alerts.Count == 0)
        {
            return;
        }

        string lang = _settings.Language;
        HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            _todaySchedule.Date,
            _todaySchedule.HijriDate,
            _settings.HijriOffsetDays);
        bool startAsIdle = UserIdleDetector.IsUserIdle();
        string idleHint = Strings.Get("ToastIdleWaitingHint", lang);

        PrayerAlertEvent? endingAlert = null;
        PrayerAlertEvent? preAlert = null;
        foreach (PrayerAlertEvent candidate in alerts)
        {
            if (candidate.AlertType == AlertType.EndingSoon && endingAlert is null)
            {
                endingAlert = candidate;
            }
            else if (candidate.AlertType == AlertType.PrePrayer && preAlert is null)
            {
                preAlert = candidate;
            }
        }

        if (endingAlert is not null && preAlert is not null)
        {
            bool forceSilent = endingAlert.ForceSilent && preAlert.ForceSilent;
            _audioPlayer.PlayForAlert(
                _settings,
                forceSilent,
                AlertType.EndingSoon,
                endingAlert.Prayer,
                _todaySchedule.Date,
                _todaySchedule.HijriDate);

            string endingLabel = SpecialDayResolver.ResolvePrayerLabel(endingAlert.Prayer, _todaySchedule.Date, hijri, _settings, lang);
            string nextLabel = SpecialDayResolver.ResolvePrayerLabel(preAlert.Prayer, _todaySchedule.Date, hijri, _settings, lang);
            DateTime endTime = endingAlert.ScheduledAt.AddMinutes(_settings.EndingSoonMinutes);
            string endTimeText = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm}", endTime);

            string title = string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("ToastEndingSoonTitle", lang),
                endingLabel);
            string body = string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("ToastEndingSoonCombinedBody", lang),
                _settings.EndingSoonMinutes,
                endingLabel,
                nextLabel,
                endTimeText);

            ToastNotificationWindow.ShowToast(
                title,
                body,
                Strings.Get("CommonClose", lang),
                ResolveEffectiveIsLight(_settings.ThemeMode),
                ShowPopup,
                _settings.NotificationDurationSeconds,
                startAsIdle,
                isSimulatedIdle: false,
                idleHint,
                stopAudioLabel: Strings.Get("ToastStopAudio", lang),
                showStopAudio: _audioPlayer.IsPlaying,
                onStopAudio: () => _audioPlayer.Stop(),
                themePack: _settings.ThemePack);

            foreach (PrayerAlertEvent remaining in alerts)
            {
                if (!ReferenceEquals(remaining, endingAlert) && !ReferenceEquals(remaining, preAlert))
                {
                    HandlePrayerAlert(remaining);
                }
            }

            return;
        }

        foreach (PrayerAlertEvent alert in alerts)
        {
            HandlePrayerAlert(alert);
        }
    }

    private void HandlePrayerAlert(PrayerAlertEvent alert)
    {
        _audioPlayer.PlayForAlert(
            _settings,
            alert.ForceSilent,
            alert.AlertType,
            alert.Prayer,
            _todaySchedule.Date,
            _todaySchedule.HijriDate);

        string lang = _settings.Language;
        HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            _todaySchedule.Date,
            _todaySchedule.HijriDate,
            _settings.HijriOffsetDays);
        string prayerLabel = SpecialDayResolver.ResolvePrayerLabel(
            alert.Prayer,
            _todaySchedule.Date,
            hijri,
            _settings,
            lang);

        int preMinutes = alert.Prayer == PrayerName.Dzuhur && SpecialDayResolver.IsFridayPrayer(_todaySchedule.Date, _settings)
            ? AppSettings.NormalizeFridayPrePrayerMinutes(_settings.FridayPrePrayerMinutes)
            : _settings.PrePrayerMinutes;

        (string title, string body) = BuildAlertCopy(
            alert.AlertType,
            prayerLabel,
            alert.ScheduledAt,
            preMinutes,
            _settings.EndingSoonMinutes,
            _settings.Location.Name,
            lang);

        ToastNotificationWindow.ShowToast(
            title,
            body,
            Strings.Get("CommonClose", lang),
            ResolveEffectiveIsLight(_settings.ThemeMode),
            ShowPopup,
            _settings.NotificationDurationSeconds,
            UserIdleDetector.IsUserIdle(),
            isSimulatedIdle: false,
            Strings.Get("ToastIdleWaitingHint", lang),
            stopAudioLabel: Strings.Get("ToastStopAudio", lang),
            showStopAudio: _audioPlayer.IsPlaying,
            onStopAudio: () => _audioPlayer.Stop(),
            themePack: _settings.ThemePack);
    }

    public void PreviewNotification(AppSettings draftSettings, NotificationPreviewKind scenario, bool simulateIdle)
    {
        if (_disposed || draftSettings is null)
        {
            return;
        }

        DateTime todayDate = DateTime.Today;
        DateTime previewDate = todayDate;
        HijriDateInfo? previewHijri = _todaySchedule.HijriDate;
        PrayerName samplePrayer;
        AlertType phase;

        switch (scenario)
        {
            case NotificationPreviewKind.PrePrayer:
                phase = AlertType.PrePrayer;
                samplePrayer = SpecialDayResolver.IsFridayPrayer(todayDate, draftSettings)
                    ? PrayerName.Dzuhur
                    : PrayerName.Ashar;
                break;
            case NotificationPreviewKind.EndingSoon:
                phase = AlertType.EndingSoon;
                samplePrayer = PrayerName.Ashar;
                break;
            case NotificationPreviewKind.SpecialDay:
                phase = AlertType.ExactTime;
                previewHijri = null;
                if (draftSettings.FridayModeEnabled)
                {
                    int daysToFriday = ((int)DayOfWeek.Friday - (int)todayDate.DayOfWeek + 7) % 7;
                    previewDate = todayDate.AddDays(daysToFriday);
                    samplePrayer = PrayerName.Dzuhur;
                }
                else
                {
                    previewDate = FindNextEidFitrDate(todayDate, draftSettings.HijriOffsetDays);
                    samplePrayer = PrayerName.Dhuha;
                }
                break;
            default:
                phase = AlertType.ExactTime;
                samplePrayer = PrayerName.Ashar;
                break;
        }

        HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            previewDate,
            previewHijri,
            draftSettings.HijriOffsetDays);
        string prayerLabel = SpecialDayResolver.ResolvePrayerLabel(
            samplePrayer,
            previewDate,
            hijri,
            draftSettings,
            draftSettings.Language);

        int preMinutes = samplePrayer == PrayerName.Dzuhur && SpecialDayResolver.IsFridayPrayer(previewDate, draftSettings)
            ? Math.Max(1, AppSettings.NormalizeFridayPrePrayerMinutes(draftSettings.FridayPrePrayerMinutes))
            : Math.Max(1, draftSettings.PrePrayerMinutes);
        int endingMinutes = Math.Max(1, draftSettings.EndingSoonMinutes);

        DateTime baseTime = previewDate.Add(_todaySchedule.GetTime(samplePrayer));
        DateTime scheduledAt = phase switch
        {
            AlertType.PrePrayer => baseTime.AddMinutes(-preMinutes),
            AlertType.EndingSoon => previewDate.Add(_todaySchedule.Maghrib).AddMinutes(-endingMinutes),
            _ => baseTime
        };

        _audioPlayer.PlayForAlert(draftSettings, forceSilent: false, phase, samplePrayer, previewDate, previewHijri);

        (string title, string body) = BuildAlertCopy(
            phase,
            prayerLabel,
            scheduledAt,
            preMinutes,
            endingMinutes,
            draftSettings.Location.Name,
            draftSettings.Language);

        bool startAsIdle = simulateIdle || UserIdleDetector.IsUserIdle();

        ToastNotificationWindow.ShowToast(
            title,
            body,
            Strings.Get("CommonClose", draftSettings.Language),
            ResolveEffectiveIsLight(draftSettings.ThemeMode),
            ShowPopup,
            draftSettings.NotificationDurationSeconds,
            startAsIdle,
            isSimulatedIdle: simulateIdle,
            Strings.Get("ToastIdleWaitingHint", draftSettings.Language),
            stopAudioLabel: Strings.Get("ToastStopAudio", draftSettings.Language),
            showStopAudio: _audioPlayer.IsPlaying,
            onStopAudio: () => _audioPlayer.Stop(),
            themePack: draftSettings.ThemePack);
    }

    private static DateTime FindNextEidFitrDate(DateTime startDate, int hijriOffsetDays)
    {
        for (int i = 0; i < 365; i++)
        {
            DateTime candidate = startDate.AddDays(i);
            HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(candidate, null, hijriOffsetDays);
            if (SpecialDayResolver.ResolveEidPrayer(hijri) == EidPrayerType.Idulfitri)
            {
                return candidate;
            }
        }

        return startDate;
    }

    private static (string Title, string Body) BuildAlertCopy(
        AlertType alertType,
        string prayerLabel,
        DateTime scheduledAt,
        int preMinutes,
        int endingMinutes,
        string locationName,
        string lang)
    {
        if (alertType == AlertType.PrePrayer)
        {
            DateTime targetTime = scheduledAt.AddMinutes(preMinutes);
            string targetTimeText = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm}", targetTime);
            return (
                string.Format(CultureInfo.InvariantCulture, Strings.Get("ToastPrePrayerTitle", lang), prayerLabel),
                string.Format(CultureInfo.InvariantCulture, Strings.Get("ToastPrePrayerBody", lang), preMinutes, prayerLabel, targetTimeText));
        }

        if (alertType == AlertType.EndingSoon)
        {
            DateTime endTime = scheduledAt.AddMinutes(endingMinutes);
            string endTimeText = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm}", endTime);
            return (
                string.Format(CultureInfo.InvariantCulture, Strings.Get("ToastEndingSoonTitle", lang), prayerLabel),
                string.Format(CultureInfo.InvariantCulture, Strings.Get("ToastEndingSoonBody", lang), endingMinutes, prayerLabel, endTimeText));
        }

        string prayerTime = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm}", scheduledAt);
        return (
            string.Format(CultureInfo.InvariantCulture, Strings.Get("ToastExactTimeTitle", lang), prayerLabel),
            string.Format(CultureInfo.InvariantCulture, Strings.Get("ToastExactTimeBody", lang), prayerLabel, prayerTime, locationName));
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
            _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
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

        ApplyThemeAndChrome(_settings.ThemePack, _settings.ThemeMode);
        UpdateMenuLocalizationAndChecks();
        UpdateTrayTooltip(DateTime.Now);

        if (_popupWindow is not null && _popupWindow.IsVisible)
        {
            _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
        }

        _calendarWindow?.UpdateSettings(_settings);
        _aboutWindow?.UpdateLanguage(_settings.Language);

        _ = RefreshSchedulesAsync();
    }

    private bool ResolveEffectiveIsLight(ThemeAppearanceMode mode) =>
        ThemeCatalog.ResolveIsLight(mode, _themeService.IsLightTheme);

    private void ApplyThemeAndChrome(ThemePack pack, ThemeAppearanceMode mode)
    {
        _applyTheme(pack, mode);
        UpdateTrayIcon(pack);
        ToastNotificationWindow.UpdateActiveTheme(
            ThemeCatalog.GetPalette(pack, ResolveEffectiveIsLight(mode)));
    }

    private void UpdateTrayIcon(ThemePack? packOverride = null)
    {
        Icon nextIcon = TrayIconGenerator.CreateIcon(
            _themeService.IsLightTaskbar,
            _settings.SilentMode,
            packOverride ?? _settings.ThemePack);
        Icon? previous = _currentTrayIcon;
        _currentTrayIcon = nextIcon;
        _notifyIcon.Icon = nextIcon;
        previous?.Dispose();
    }

    private void UpdateMenuLocalizationAndChecks()
    {
        string lang = _settings.Language;
        _openScheduleItem.Text = Strings.Get("TrayOpenSchedule", lang);
        _openCalendarItem.Text = Strings.Get("TrayOpenCalendar", lang);
        _silentModeItem.Text = Strings.Get("TraySilentMode", lang);
        _silentModeItem.Checked = _settings.SilentMode;
        _stopAudioItem.Text = Strings.Get("TrayStopAudio", lang);
        _autoStartItem.Text = Strings.Get("TrayAutoStart", lang);
        _autoStartItem.Checked = _settings.AutoStart;
        if (_readyUpdateInfo is not null)
        {
            _installUpdateItem.Text = string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("TrayInstallUpdate", lang),
                _readyUpdateInfo.VersionText);
            _installUpdateItem.Visible = true;
        }
        else
        {
            _installUpdateItem.Visible = false;
        }
        _settingsItem.Text = Strings.Get("TraySettings", lang);
        _aboutItem.Text = Strings.Get("TrayAbout", lang);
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

        ToastNotificationWindow.UpdateActiveAudioPlaying(playing);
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
        HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            today.Date,
            today.HijriDate,
            settings.HijriOffsetDays);
        bool hasEid = SpecialDayResolver.ResolveEidPrayer(hijri) != EidPrayerType.None;
        CountdownSnapshot snapshot = CountdownStateMachine.Evaluate(now, today, tomorrow, hasEid);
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

        string targetLabel = SpecialDayResolver.ResolvePrayerLabel(
            snapshot.TargetPrayer,
            today.Date,
            hijri,
            settings,
            lang);

        string core = snapshot.IsTomorrowTarget
            ? string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("TooltipTomorrowSubuh", lang),
                remText,
                targetTimeText)
            : string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("TooltipCountdown", lang),
                targetLabel,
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
            ApplyThemeAndChrome(_settings.ThemePack, _settings.ThemeMode);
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
                    _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
                }
            }

            IReadOnlyList<PrayerAlertEvent> wakeAlerts = _scheduler.EvaluateTick(
                wakeTime,
                _todaySchedule,
                _settings,
                isWakeFromSleep: true);

            HandlePrayerAlerts(wakeAlerts);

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
            _popupWindow.UpdateState(_settings, _todaySchedule, _tomorrowSchedule, _audioPlayer.IsPlaying, ReadyUpdateVersion);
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
