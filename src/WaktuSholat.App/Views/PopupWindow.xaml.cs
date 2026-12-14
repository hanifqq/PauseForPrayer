using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Localization;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using AutomationProperties = System.Windows.Automation.AutomationProperties;

namespace WaktuSholat.App.Views;

public partial class PopupWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;

    private static readonly PrayerName[] OrderedPrayers =
    {
        PrayerName.Imsak,
        PrayerName.Subuh,
        PrayerName.Syuruq,
        PrayerName.Dhuha,
        PrayerName.Dzuhur,
        PrayerName.Ashar,
        PrayerName.Maghrib,
        PrayerName.Isya,
        PrayerName.Midnight,
        PrayerName.Tahajud
    };

    private readonly Action _onToggleSilent;
    private readonly Action _onStopAudio;
    private readonly Action _onOpenSettings;
    private readonly Action _onDateRolledOver;
    private readonly Action _onInstallUpdate;
    private readonly Action? _onOpenCalendar;
    private readonly DispatcherTimer _countdownTimer;
    private readonly ObservableCollection<PrayerRowItem> _prayerRows = new();

    private AppSettings _settings = AppSettings.CreateDefault();
    private DailyPrayerSchedule? _todaySchedule;
    private DailyPrayerSchedule? _tomorrowSchedule;
    private bool _isAudioPlaying;
    private string? _readyUpdateVersion;
    private bool _allowClose;
    private DateTime _lastDeactivatedUtc = DateTime.MinValue;
    private DateTime _lastRolloverTriggeredDate = DateTime.MinValue;

    public PopupWindow(
        Action onToggleSilent,
        Action onStopAudio,
        Action onOpenSettings,
        Action onDateRolledOver,
        Action onInstallUpdate,
        Action? onOpenCalendar = null)
    {
        InitializeComponent();

        _onToggleSilent = onToggleSilent ?? throw new ArgumentNullException(nameof(onToggleSilent));
        _onStopAudio = onStopAudio ?? throw new ArgumentNullException(nameof(onStopAudio));
        _onOpenSettings = onOpenSettings ?? throw new ArgumentNullException(nameof(onOpenSettings));
        _onDateRolledOver = onDateRolledOver ?? throw new ArgumentNullException(nameof(onDateRolledOver));
        _onInstallUpdate = onInstallUpdate ?? throw new ArgumentNullException(nameof(onInstallUpdate));
        _onOpenCalendar = onOpenCalendar;

        foreach (PrayerName prayer in OrderedPrayers)
        {
            _prayerRows.Add(new PrayerRowItem(prayer, ResolvePrayerGeometry(prayer)));
        }

        PrayerRowsItemsControl.ItemsSource = _prayerRows;

        _countdownTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _countdownTimer.Tick += OnCountdownTick;

        Loaded += (_, _) => PositionNearTaskbar();
        SizeChanged += (_, _) =>
        {
            if (IsVisible)
            {
                PositionNearTaskbar();
            }
        };
        Deactivated += OnWindowDeactivated;
        IsVisibleChanged += OnWindowIsVisibleChanged;
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
    }

    public bool WasRecentlyDeactivated => (DateTime.UtcNow - _lastDeactivatedUtc).TotalMilliseconds < 250;

    public void ShowPopup(
        AppSettings settings,
        DailyPrayerSchedule today,
        DailyPrayerSchedule tomorrow,
        bool isAudioPlaying,
        string? readyUpdateVersion = null)
    {
        UpdateState(settings, today, tomorrow, isAudioPlaying, readyUpdateVersion);

        if (!IsVisible)
        {
            PositionNearTaskbar();
            Show();
        }

        Activate();
        PositionNearTaskbar();
    }

    public void UpdateState(
        AppSettings settings,
        DailyPrayerSchedule today,
        DailyPrayerSchedule tomorrow,
        bool isAudioPlaying,
        string? readyUpdateVersion = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _todaySchedule = today ?? throw new ArgumentNullException(nameof(today));
        _tomorrowSchedule = tomorrow ?? throw new ArgumentNullException(nameof(tomorrow));
        _isAudioPlaying = isAudioPlaying;
        _readyUpdateVersion = readyUpdateVersion;
        if (_lastRolloverTriggeredDate == _todaySchedule.Date.Date)
        {
            _lastRolloverTriggeredDate = DateTime.MinValue;
        }

        RenderAll();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        // Apply WS_EX_TOOLWINDOW so the popup stays out of Alt+Tab while remaining activatable for click-away and Escape.
        long currentStyle = GetWindowLongPtrCompat(hwnd, GwlExStyle).ToInt64();
        SetWindowLongPtrCompat(hwnd, GwlExStyle, new IntPtr(currentStyle | WsExToolWindow));
    }

    public void UpdateAudioPlaying(bool isAudioPlaying)
    {
        _isAudioPlaying = isAudioPlaying;
        UpdateAudioControls();
    }

    public void HidePopup()
    {
        _countdownTimer.Stop();
        if (IsVisible)
        {
            Hide();
        }
    }

    public void CloseForShutdown()
    {
        _allowClose = true;
        _countdownTimer.Stop();
        Close();
    }

    private void RenderAll()
    {
        if (_todaySchedule is null || _tomorrowSchedule is null)
        {
            return;
        }

        string lang = _settings.Language;

        AppTitleTextBlock.Text = Strings.Get("AppTitle", lang);
        LocationTextBlock.Text = string.IsNullOrWhiteSpace(_settings.Location.Name)
            ? LocationInfo.JakartaDefault().Name
            : _settings.Location.Name;

        TodayScheduleTitleTextBlock.Text = Strings.Get("PopupTodayScheduleTitle", lang);
        LocationFallbackTextBlock.Text = Strings.Get("PopupLocationFallbackBanner", lang);
        LocationFallbackButton.Visibility = _settings.Location.IsLocationConfirmed
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (!string.IsNullOrWhiteSpace(_readyUpdateVersion))
        {
            UpdateReadyTextBlock.Text = string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("PopupUpdateReadyBanner", lang),
                _readyUpdateVersion);
            UpdateReadyButton.Visibility = Visibility.Visible;
        }
        else
        {
            UpdateReadyButton.Visibility = Visibility.Collapsed;
        }

        string calendarLabel = Strings.Get("PopupCalendarButton", lang);
        CalendarButton.ToolTip = calendarLabel;
        AutomationProperties.SetName(CalendarButton, calendarLabel);

        string settingsLabel = Strings.Get("PopupSettingsButton", lang);
        SettingsButton.ToolTip = settingsLabel;
        AutomationProperties.SetName(SettingsButton, settingsLabel);

        UpdateAudioControls();

        HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            _todaySchedule.Date,
            _todaySchedule.HijriDate,
            _settings.HijriOffsetDays);
        string masehiText = HijriDateFormatter.FormatMasehi(_todaySchedule.Date, lang);
        string hijriText = HijriDateFormatter.Format(hijri, lang);
        DatesTextBlock.Text = $"{masehiText} | {hijriText}";

        SourceFooterTextBlock.Text = Strings.SourceFooter(
            _todaySchedule.Source,
            _todaySchedule.FromCache,
            _settings.Method,
            lang);

        UpdateCountdownAndRows(DateTime.Now, hijri);
    }

    private void UpdateAudioControls()
    {
        string lang = _settings.Language;

        string toggleText = Strings.Get(
            _settings.SilentMode ? "PopupSilentToggleSilent" : "PopupSilentToggleSound",
            lang);
        SilentToggleTextBlock.Text = toggleText;
        SilentToggleButton.ToolTip = Strings.Get("TraySilentMode", lang);
        AutomationProperties.SetName(SilentToggleButton, $"{Strings.Get("TraySilentMode", lang)}: {toggleText}");

        string iconKey = _settings.SilentMode ? "IconVolumeMuted" : "IconVolumeOn";
        if (Application.Current?.TryFindResource(iconKey) is Geometry iconGeometry)
        {
            SilentToggleIconPath.Data = iconGeometry;
        }

        string stopLabel = Strings.Get("PopupStopAudio", lang);
        StopAudioButton.ToolTip = stopLabel;
        AutomationProperties.SetName(StopAudioButton, stopLabel);
        StopAudioButton.Visibility = _isAudioPlaying ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateCountdownAndRows(DateTime now, HijriDateInfo? effectiveHijri = null)
    {
        if (_todaySchedule is null || _tomorrowSchedule is null)
        {
            return;
        }

        string lang = _settings.Language;
        HijriDateInfo hijri = effectiveHijri ?? SpecialDayResolver.ResolveEffectiveHijriDate(
            _todaySchedule.Date,
            _todaySchedule.HijriDate,
            _settings.HijriOffsetDays);
        bool hasEidPrayer = SpecialDayResolver.ResolveEidPrayer(hijri) != EidPrayerType.None;
        CountdownSnapshot snapshot = CountdownStateMachine.Evaluate(now, _todaySchedule, _tomorrowSchedule, hasEidPrayer);
        TimeSpan remaining = snapshot.Remaining < TimeSpan.Zero ? TimeSpan.Zero : snapshot.Remaining;

        string countdownClock = string.Format(
            CultureInfo.InvariantCulture,
            "{0:D2}:{1:D2}:{2:D2}",
            (int)remaining.TotalHours,
            remaining.Minutes,
            remaining.Seconds);

        const string timeToken = "{TIME_TOKEN}";
        string targetLabel = snapshot.IsTomorrowTarget
            ? SpecialDayResolver.ResolvePrayerLabel(PrayerName.Subuh, snapshot.TargetDateTime.Date, null, _settings, lang)
            : SpecialDayResolver.ResolvePrayerLabel(snapshot.TargetPrayer, _todaySchedule.Date, hijri, _settings, lang);
        string pattern = snapshot.IsTomorrowTarget
            ? string.Format(CultureInfo.InvariantCulture, Strings.Get("PopupTomorrowSubuhCountdown", lang), timeToken)
            : string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("PopupCountdownFormat", lang),
                targetLabel,
                timeToken);

        int tokenIndex = pattern.IndexOf(timeToken, StringComparison.Ordinal);
        string prefix = tokenIndex >= 0 ? pattern.Substring(0, tokenIndex).TrimEnd() : pattern;

        CountdownPrefixTextBlock.Text = prefix;
        CountdownValueTextBlock.Text = countdownClock;
        TargetTimeTextBlock.Text = string.Format(
            CultureInfo.InvariantCulture,
            "({0:HH:mm})",
            snapshot.TargetDateTime);

        string activeBadge = Strings.Get("PopupCurrentPrayerBadge", lang);
        foreach (PrayerRowItem row in _prayerRows)
        {
            TimeSpan time = NightTimeCalculator.ResolveDisplayTime(row.Prayer, _todaySchedule, _tomorrowSchedule);
            row.Label = SpecialDayResolver.ResolvePrayerLabel(row.Prayer, _todaySchedule.Date, hijri, _settings, lang);
            row.TimeText = string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", time.Hours, time.Minutes);
            bool isCurrent = snapshot.CurrentPrayer.HasValue && row.Prayer == snapshot.CurrentPrayer.Value;
            row.IsHighlighted = isCurrent;
            row.ActiveBadgeText = isCurrent ? activeBadge : string.Empty;
        }
    }

    private void PositionNearTaskbar()
    {
        double width = ActualWidth > 0 ? ActualWidth : Width;
        double height = ActualHeight > 0 ? ActualHeight : 440;

        PresentationSource? source = PresentationSource.FromVisual(this);
        Rect workArea;
        Rect bounds;

        if (source?.CompositionTarget is not null)
        {
            Matrix transformFromDevice = source.CompositionTarget.TransformFromDevice;
            System.Windows.Forms.Screen screen = System.Windows.Forms.Screen.FromPoint(
                System.Windows.Forms.Control.MousePosition);
            workArea = TransformRect(screen.WorkingArea, transformFromDevice);
            bounds = TransformRect(screen.Bounds, transformFromDevice);
        }
        else
        {
            workArea = SystemParameters.WorkArea;
            bounds = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
        }

        const double margin = 12.0;
        double left;
        double top;

        bool taskbarTop = workArea.Top > bounds.Top + 1;
        bool taskbarLeft = workArea.Left > bounds.Left + 1;

        if (taskbarTop)
        {
            left = workArea.Right - width - margin;
            top = workArea.Top + margin;
        }
        else if (taskbarLeft)
        {
            left = workArea.Left + margin;
            top = workArea.Bottom - height - margin;
        }
        else
        {
            left = workArea.Right - width - margin;
            top = workArea.Bottom - height - margin;
        }

        left = Math.Max(workArea.Left + 6, Math.Min(left, workArea.Right - width - 6));
        top = Math.Max(workArea.Top + 6, Math.Min(top, workArea.Bottom - height - 6));

        if (source?.CompositionTarget is not null)
        {
            Matrix toDevice = source.CompositionTarget.TransformToDevice;
            if (toDevice.M11 > 0)
            {
                left = Math.Round(left * toDevice.M11) / toDevice.M11;
            }
            if (toDevice.M22 > 0)
            {
                top = Math.Round(top * toDevice.M22) / toDevice.M22;
            }
        }
        else
        {
            left = Math.Round(left);
            top = Math.Round(top);
        }

        Left = left;
        Top = top;
    }

    private static Rect TransformRect(System.Drawing.Rectangle rect, Matrix transformFromDevice)
    {
        Point topLeft = transformFromDevice.Transform(new Point(rect.Left, rect.Top));
        Point bottomRight = transformFromDevice.Transform(new Point(rect.Right, rect.Bottom));
        return new Rect(topLeft, bottomRight);
    }

    private static Geometry? ResolvePrayerGeometry(PrayerName prayer)
    {
        string key = prayer switch
        {
            PrayerName.Imsak => "IconPrayerImsak",
            PrayerName.Subuh => "IconPrayerSubuh",
            PrayerName.Syuruq => "IconPrayerSyuruq",
            PrayerName.Dhuha => "IconPrayerDhuha",
            PrayerName.Dzuhur => "IconPrayerDzuhur",
            PrayerName.Ashar => "IconPrayerAshar",
            PrayerName.Maghrib => "IconPrayerMaghrib",
            PrayerName.Isya => "IconPrayerIsya",
            PrayerName.Midnight => "IconPrayerMidnight",
            PrayerName.Tahajud => "IconPrayerTahajud",
            _ => "IconClock"
        };

        return Application.Current?.TryFindResource(key) as Geometry;
    }

    private void OnCountdownTick(object? sender, EventArgs e)
    {
        if (!IsVisible || _todaySchedule is null)
        {
            return;
        }

        DateTime now = DateTime.Now;
        if (now.Date != _todaySchedule.Date.Date)
        {
            if (_lastRolloverTriggeredDate != now.Date)
            {
                _lastRolloverTriggeredDate = now.Date;
                _onDateRolledOver();
            }

            return;
        }

        UpdateCountdownAndRows(now);
    }

    private void OnWindowIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            if (!_countdownTimer.IsEnabled)
            {
                _countdownTimer.Start();
            }
        }
        else
        {
            _countdownTimer.Stop();
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        _lastDeactivatedUtc = DateTime.UtcNow;
        HidePopup();
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HidePopup();
        }
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        HidePopup();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _countdownTimer.Stop();
        _countdownTimer.Tick -= OnCountdownTick;
    }

    private void OnSilentToggleClick(object sender, RoutedEventArgs e)
    {
        _onToggleSilent();
    }

    private void OnStopAudioClick(object sender, RoutedEventArgs e)
    {
        _onStopAudio();
    }

    private void OnCalendarClick(object sender, RoutedEventArgs e)
    {
        HidePopup();
        _onOpenCalendar?.Invoke();
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        HidePopup();
        _onOpenSettings();
    }

    private void OnLocationFallbackClick(object sender, RoutedEventArgs e)
    {
        HidePopup();
        _onOpenSettings();
    }

    private void OnUpdateReadyClick(object sender, RoutedEventArgs e)
    {
        HidePopup();
        _onInstallUpdate();
    }

    private static IntPtr GetWindowLongPtrCompat(IntPtr hwnd, int index)
    {
        return IntPtr.Size == 8 ? GetWindowLongPtr64(hwnd, index) : new IntPtr(GetWindowLong32(hwnd, index));
    }

    private static IntPtr SetWindowLongPtrCompat(IntPtr hwnd, int index, IntPtr newValue)
    {
        return IntPtr.Size == 8
            ? SetWindowLongPtr64(hwnd, index, newValue)
            : new IntPtr(SetWindowLong32(hwnd, index, newValue.ToInt32()));
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    private sealed class PrayerRowItem : INotifyPropertyChanged
    {
        private string _label = string.Empty;
        private string _timeText = string.Empty;
        private bool _isHighlighted;
        private string _activeBadgeText = string.Empty;

        public PrayerRowItem(PrayerName prayer, Geometry? iconGeometry)
        {
            Prayer = prayer;
            IconGeometry = iconGeometry;
            IsSecondary = prayer == PrayerName.Imsak
                || prayer == PrayerName.Syuruq
                || prayer == PrayerName.Dhuha
                || prayer == PrayerName.Midnight
                || prayer == PrayerName.Tahajud;
        }

        public PrayerName Prayer { get; }
        public Geometry? IconGeometry { get; }
        public bool IsSecondary { get; }

        public string Label
        {
            get => _label;
            set
            {
                if (!string.Equals(_label, value, StringComparison.Ordinal))
                {
                    _label = value;
                    OnPropertyChanged(nameof(Label));
                }
            }
        }

        public string TimeText
        {
            get => _timeText;
            set
            {
                if (!string.Equals(_timeText, value, StringComparison.Ordinal))
                {
                    _timeText = value;
                    OnPropertyChanged(nameof(TimeText));
                }
            }
        }

        public bool IsHighlighted
        {
            get => _isHighlighted;
            set
            {
                if (_isHighlighted != value)
                {
                    _isHighlighted = value;
                    OnPropertyChanged(nameof(IsHighlighted));
                }
            }
        }

        public string ActiveBadgeText
        {
            get => _activeBadgeText;
            set
            {
                if (!string.Equals(_activeBadgeText, value, StringComparison.Ordinal))
                {
                    _activeBadgeText = value;
                    OnPropertyChanged(nameof(ActiveBadgeText));
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
