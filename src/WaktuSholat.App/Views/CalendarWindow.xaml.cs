using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Localization;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using AutomationProperties = System.Windows.Automation.AutomationProperties;

namespace WaktuSholat.App.Views;

public partial class CalendarWindow : Window
{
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

    private readonly PrayerScheduleService _scheduleService;
    private readonly ObservableCollection<CalendarDayItem> _dayCells = new();
    private readonly ObservableCollection<PrayerRowItem> _prayerRows = new();
    private readonly Dictionary<(int Year, int Month), IReadOnlyList<DailyPrayerSchedule>> _sessionMonthCache = new();
    private readonly DispatcherTimer _copyFeedbackTimer;

    private AppSettings _settings;
    private CalendarDisplayMode _calendarMode = CalendarDisplayMode.Gregorian;
    private DateTime _selectedDate;
    private int _displayedYear;
    private int _displayedMonth;
    private int _displayedHijriYear;
    private int _displayedHijriMonth;
    private DateTime _upcomingRamadanDate;
    private DateTime _upcomingEidFitrDate;
    private DateTime _upcomingEidAdhaDate;
    private DailyPrayerSchedule? _displayedSchedule;
    private HijriDateInfo? _displayedHijri;
    private CancellationTokenSource? _monthFetchCts;
    private bool _isUpdatingSelectors;
    private bool _isUpdatingModeToggle;
    private bool _disposed;

    public CalendarWindow(AppSettings currentSettings, PrayerScheduleService scheduleService)
    {
        InitializeComponent();

        _settings = currentSettings ?? throw new ArgumentNullException(nameof(currentSettings));
        _scheduleService = scheduleService ?? throw new ArgumentNullException(nameof(scheduleService));

        foreach (PrayerName prayer in OrderedPrayers)
        {
            _prayerRows.Add(new PrayerRowItem(prayer, ResolvePrayerGeometry(prayer)));
        }

        CalendarDaysItemsControl.ItemsSource = _dayCells;
        PrayerRowsItemsControl.ItemsSource = _prayerRows;

        _copyFeedbackTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromSeconds(1.8)
        };
        _copyFeedbackTimer.Tick += OnCopyFeedbackTick;

        Closed += OnWindowClosed;

        DateTime today = PrayerCalendarBuilder.ClampDate(DateTime.Today);
        HijriDateInfo todayHijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            today,
            null,
            _settings.HijriOffsetDays);
        _selectedDate = today;
        _displayedYear = today.Year;
        _displayedMonth = today.Month;
        _displayedHijriYear = PrayerCalendarBuilder.ClampHijriYear(todayHijri.Year);
        _displayedHijriMonth = todayHijri.Month;

        SyncModeToggleButtons();
        ApplyLocalization();
        RebuildSelectors();
        RebuildMonthGrid();
        SelectDate(today);
    }

    public DateTime SelectedDate => _selectedDate;

    public void UpdateSettings(AppSettings updatedSettings)
    {
        if (_disposed || updatedSettings is null)
        {
            return;
        }

        _settings = updatedSettings;
        _sessionMonthCache.Clear();
        CancelInFlightMonthFetch();

        _selectedDate = ClampDateForActiveMode(_selectedDate);
        SyncDisplayedMonthFromDate(_selectedDate);

        ApplyLocalization();
        RebuildSelectors();
        RebuildMonthGrid();
        SelectDate(_selectedDate);
    }

    public void SelectDate(DateTime date)
    {
        if (_disposed)
        {
            return;
        }

        DateTime target = ClampDateForActiveMode(date);
        HijriDateInfo targetHijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            target,
            null,
            _settings.HijriOffsetDays);

        bool monthChanged = _calendarMode == CalendarDisplayMode.Hijri
            ? targetHijri.Year != _displayedHijriYear || targetHijri.Month != _displayedHijriMonth
            : target.Year != _displayedYear || target.Month != _displayedMonth;

        _selectedDate = target;
        _displayedYear = target.Year;
        _displayedMonth = target.Month;
        _displayedHijriYear = PrayerCalendarBuilder.ClampHijriYear(targetHijri.Year);
        _displayedHijriMonth = targetHijri.Month;

        if (monthChanged)
        {
            SyncSelectorValues();
            RebuildMonthGrid();
        }
        else
        {
            UpdateDaySelectionStates();
        }

        UpdateQuickJumpActiveStates();
        RenderSelectedDaySchedule(target);
    }

    private DateTime ClampDateForActiveMode(DateTime date) =>
        _calendarMode == CalendarDisplayMode.Hijri
            ? PrayerCalendarBuilder.ClampDateForHijriMode(date, _settings.HijriOffsetDays)
            : PrayerCalendarBuilder.ClampDate(date);

    private void SyncDisplayedMonthFromDate(DateTime date)
    {
        DateTime clamped = ClampDateForActiveMode(date);
        HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            clamped,
            null,
            _settings.HijriOffsetDays);
        _displayedYear = clamped.Year;
        _displayedMonth = clamped.Month;
        _displayedHijriYear = PrayerCalendarBuilder.ClampHijriYear(hijri.Year);
        _displayedHijriMonth = hijri.Month;
    }

    private void SyncModeToggleButtons()
    {
        _isUpdatingModeToggle = true;
        try
        {
            GregorianModeRadioButton.IsChecked = _calendarMode == CalendarDisplayMode.Gregorian;
            HijriModeRadioButton.IsChecked = _calendarMode == CalendarDisplayMode.Hijri;
        }
        finally
        {
            _isUpdatingModeToggle = false;
        }
    }

    private void SetCalendarMode(CalendarDisplayMode mode)
    {
        if (_disposed || _calendarMode == mode)
        {
            return;
        }

        _calendarMode = mode;
        SyncModeToggleButtons();

        DateTime previousSelected = _selectedDate;
        _selectedDate = ClampDateForActiveMode(_selectedDate);
        SyncDisplayedMonthFromDate(_selectedDate);

        RebuildSelectors();
        RebuildMonthGrid();
        UpdateQuickJumpActiveStates();

        if (_selectedDate != previousSelected)
        {
            RenderSelectedDaySchedule(_selectedDate);
        }
    }

    private void ApplyLocalization()
    {
        string lang = _settings.Language;

        Title = Strings.Get("CalendarWindowTitle", lang);
        TodayButtonText.Text = Strings.Get("CalendarTodayButton", lang);
        CopyScheduleButtonText.Text = Strings.Get("CalendarCopyScheduleButton", lang);
        LoadingStatusTextBlock.Text = Strings.Get("CalendarLoadingOnline", lang);
        LegendTodayTextBlock.Text = Strings.Get("CalendarLegendToday", lang);
        LegendFridayTextBlock.Text = Strings.Get("CalendarLegendFriday", lang);
        LegendSpecialTextBlock.Text = Strings.Get("CalendarLegendSpecial", lang);

        string gregorianModeLabel = Strings.Get("CalendarModeGregorian", lang);
        string hijriModeLabel = Strings.Get("CalendarModeHijri", lang);
        GregorianModeRadioButton.Content = gregorianModeLabel;
        HijriModeRadioButton.Content = hijriModeLabel;
        AutomationProperties.SetName(CalendarModeToggleBorder, Strings.Get("CalendarModeGroupLabel", lang));
        AutomationProperties.SetName(GregorianModeRadioButton, gregorianModeLabel);
        AutomationProperties.SetName(HijriModeRadioButton, hijriModeLabel);

        QuickRamadanButton.Content = Strings.Get("CalendarQuickRamadan", lang);
        QuickEidFitrButton.Content = Strings.Get("CalendarQuickEidFitr", lang);
        QuickEidAdhaButton.Content = Strings.Get("CalendarQuickEidAdha", lang);
        RefreshQuickJumpTargets();
        UpdateHijriOffsetBadge();

        string prevLabel = Strings.Get("CalendarPrevMonthTooltip", lang);
        PrevMonthButton.ToolTip = prevLabel;
        AutomationProperties.SetName(PrevMonthButton, prevLabel);

        string nextLabel = Strings.Get("CalendarNextMonthTooltip", lang);
        NextMonthButton.ToolTip = nextLabel;
        AutomationProperties.SetName(NextMonthButton, nextLabel);

        AutomationProperties.SetName(MonthComboBox, Strings.Get("CalendarMonthLabel", lang));
        AutomationProperties.SetName(YearComboBox, Strings.Get("CalendarYearLabel", lang));

        IReadOnlyList<string> headers = PrayerCalendarBuilder.GetWeekdayHeaders(lang);
        WeekdayHeader0.Text = headers[0];
        WeekdayHeader1.Text = headers[1];
        WeekdayHeader2.Text = headers[2];
        WeekdayHeader3.Text = headers[3];
        WeekdayHeader4.Text = headers[4];
        WeekdayHeader5.Text = headers[5];
        WeekdayHeader6.Text = headers[6];
    }

    private void RefreshQuickJumpTargets()
    {
        string lang = _settings.Language;
        DateTime today = DateTime.Today;
        int offset = _settings.HijriOffsetDays;

        _upcomingRamadanDate = PrayerCalendarBuilder.ResolveUpcomingHijriDate(today, 9, 1, offset);
        _upcomingEidFitrDate = PrayerCalendarBuilder.ResolveUpcomingHijriDate(today, 10, 1, offset);
        _upcomingEidAdhaDate = PrayerCalendarBuilder.ResolveUpcomingHijriDate(today, 12, 10, offset);

        ApplyQuickJumpMetadata(QuickRamadanButton, Strings.Get("CalendarQuickRamadan", lang), _upcomingRamadanDate, lang);
        ApplyQuickJumpMetadata(QuickEidFitrButton, Strings.Get("CalendarQuickEidFitr", lang), _upcomingEidFitrDate, lang);
        ApplyQuickJumpMetadata(QuickEidAdhaButton, Strings.Get("CalendarQuickEidAdha", lang), _upcomingEidAdhaDate, lang);
        UpdateQuickJumpActiveStates();
    }

    private static void ApplyQuickJumpMetadata(Button button, string label, DateTime targetDate, string lang)
    {
        string dateText = HijriDateFormatter.FormatMasehi(targetDate, lang);
        string description = string.Format(
            CultureInfo.InvariantCulture,
            Strings.Get("CalendarQuickJumpTooltip", lang),
            label,
            dateText);
        button.ToolTip = description;
        AutomationProperties.SetName(button, description);
    }

    private void UpdateQuickJumpActiveStates()
    {
        QuickRamadanButton.Tag = _selectedDate == _upcomingRamadanDate ? "Active" : null;
        QuickEidFitrButton.Tag = _selectedDate == _upcomingEidFitrDate ? "Active" : null;
        QuickEidAdhaButton.Tag = _selectedDate == _upcomingEidAdhaDate ? "Active" : null;
    }

    private void UpdateHijriOffsetBadge()
    {
        int offset = AppSettings.ClampHijriOffset(_settings.HijriOffsetDays);
        if (offset == 0)
        {
            HijriOffsetBadgeBorder.Visibility = Visibility.Collapsed;
            return;
        }

        string lang = _settings.Language;
        string signed = offset > 0
            ? string.Format(CultureInfo.InvariantCulture, "+{0}", offset)
            : offset.ToString(CultureInfo.InvariantCulture);

        HijriOffsetBadgeTextBlock.Text = string.Format(
            CultureInfo.InvariantCulture,
            Strings.Get("CalendarHijriOffsetTag", lang),
            signed);
        HijriOffsetBadgeBorder.ToolTip = string.Format(
            CultureInfo.InvariantCulture,
            Strings.Get("CalendarHijriOffsetTooltip", lang),
            signed);
        HijriOffsetBadgeBorder.Visibility = Visibility.Visible;
    }

    private void RebuildSelectors()
    {
        _isUpdatingSelectors = true;
        try
        {
            string lang = _settings.Language;
            var months = new List<OptionItem<int>>(12);
            var years = new List<OptionItem<int>>();

            if (_calendarMode == CalendarDisplayMode.Hijri)
            {
                for (int m = 1; m <= 12; m++)
                {
                    months.Add(new OptionItem<int>(m, PrayerCalendarBuilder.FormatHijriMonthName(m, lang)));
                }

                for (int y = PrayerCalendarBuilder.MinHijriYear; y <= PrayerCalendarBuilder.MaxHijriYear; y++)
                {
                    years.Add(new OptionItem<int>(y, PrayerCalendarBuilder.FormatHijriYearLabel(y, lang)));
                }
            }
            else
            {
                for (int m = 1; m <= 12; m++)
                {
                    months.Add(new OptionItem<int>(m, PrayerCalendarBuilder.FormatGregorianMonthName(m, lang)));
                }

                for (int y = PrayerCalendarBuilder.MinYear; y <= PrayerCalendarBuilder.MaxYear; y++)
                {
                    years.Add(new OptionItem<int>(y, y.ToString(CultureInfo.InvariantCulture)));
                }
            }

            MonthComboBox.ItemsSource = months;
            YearComboBox.ItemsSource = years;
            SyncSelectorValues();
        }
        finally
        {
            _isUpdatingSelectors = false;
        }
    }

    private void SyncSelectorValues()
    {
        _isUpdatingSelectors = true;
        try
        {
            int targetMonth = _calendarMode == CalendarDisplayMode.Hijri ? _displayedHijriMonth : _displayedMonth;
            int targetYear = _calendarMode == CalendarDisplayMode.Hijri ? _displayedHijriYear : _displayedYear;

            if (MonthComboBox.ItemsSource is IEnumerable<OptionItem<int>> months)
            {
                foreach (OptionItem<int> item in months)
                {
                    if (item.Value == targetMonth)
                    {
                        MonthComboBox.SelectedItem = item;
                        break;
                    }
                }
            }

            if (YearComboBox.ItemsSource is IEnumerable<OptionItem<int>> years)
            {
                foreach (OptionItem<int> item in years)
                {
                    if (item.Value == targetYear)
                    {
                        YearComboBox.SelectedItem = item;
                        break;
                    }
                }
            }

            UpdateMonthNavButtonsState();
        }
        finally
        {
            _isUpdatingSelectors = false;
        }
    }

    private void UpdateMonthNavButtonsState()
    {
        bool atMin;
        bool atMax;

        if (_calendarMode == CalendarDisplayMode.Hijri)
        {
            atMin = _displayedHijriYear <= PrayerCalendarBuilder.MinHijriYear && _displayedHijriMonth <= 1;
            atMax = _displayedHijriYear >= PrayerCalendarBuilder.MaxHijriYear && _displayedHijriMonth >= 12;
        }
        else
        {
            atMin = _displayedYear <= PrayerCalendarBuilder.MinYear && _displayedMonth <= 1;
            atMax = _displayedYear >= PrayerCalendarBuilder.MaxYear && _displayedMonth >= 12;
        }

        PrevMonthButton.IsEnabled = !atMin;
        NextMonthButton.IsEnabled = !atMax;
    }

    private void RebuildMonthGrid()
    {
        string lang = _settings.Language;
        IReadOnlyList<CalendarDayCellInfo> cells;

        if (_calendarMode == CalendarDisplayMode.Hijri)
        {
            CalendarSubtitleTextBlock.Text = PrayerCalendarBuilder.FormatGregorianMonthRangeForHijriMonth(
                _displayedHijriYear,
                _displayedHijriMonth,
                _settings.HijriOffsetDays,
                lang);
            cells = PrayerCalendarBuilder.BuildHijriMonthGrid(
                _displayedHijriYear,
                _displayedHijriMonth,
                DateTime.Today,
                _settings);
        }
        else
        {
            CalendarSubtitleTextBlock.Text = PrayerCalendarBuilder.FormatHijriMonthRange(
                _displayedYear,
                _displayedMonth,
                _settings.HijriOffsetDays,
                lang);
            cells = PrayerCalendarBuilder.BuildMonthGrid(
                _displayedYear,
                _displayedMonth,
                DateTime.Today,
                _settings);
        }

        _dayCells.Clear();
        foreach (CalendarDayCellInfo cell in cells)
        {
            string accessibleName = BuildCellAccessibleName(cell, lang);
            _dayCells.Add(new CalendarDayItem(cell, _calendarMode, lang, cell.Date == _selectedDate, accessibleName));
        }
    }

    private void UpdateDaySelectionStates()
    {
        foreach (CalendarDayItem item in _dayCells)
        {
            item.IsSelected = item.Date == _selectedDate;
        }
    }

    private void RenderSelectedDaySchedule(DateTime targetDate)
    {
        CancelInFlightMonthFetch();
        LoadingStatusTextBlock.Visibility = Visibility.Collapsed;

        DailyPrayerSchedule? schedule = ResolveImmediateSchedule(targetDate, out bool isAuthoritative);
        if (schedule is null)
        {
            int manualOffset = AppSettings.ClampManualOffset(_settings.ManualOffsetMinutes);
            schedule = AstronomicalPrayerCalculator.CalculateDay(
                targetDate,
                _settings.Location,
                _settings.Method,
                manualOffset);
        }

        ApplyDisplayedSchedule(schedule);

        if (!isAuthoritative)
        {
            _ = FetchAndApplyMonthAsync(targetDate.Year, targetDate.Month, targetDate);
        }
    }

    private DailyPrayerSchedule? ResolveImmediateSchedule(DateTime targetDate, out bool isAuthoritative)
    {
        var key = (targetDate.Year, targetDate.Month);
        if (_sessionMonthCache.TryGetValue(key, out IReadOnlyList<DailyPrayerSchedule>? sessionMonth))
        {
            DailyPrayerSchedule? match = FindDay(sessionMonth, targetDate);
            if (match is not null)
            {
                isAuthoritative = true;
                return CloneWithManualOffset(match, AppSettings.ClampManualOffset(_settings.ManualOffsetMinutes));
            }
        }

        if (_scheduleService.TryGetCachedDaySchedule(
                targetDate,
                _settings.Location,
                _settings.Method,
                _settings.ManualOffsetMinutes,
                out DailyPrayerSchedule? diskCached)
            && diskCached is not null)
        {
            isAuthoritative = true;
            return diskCached;
        }

        isAuthoritative = false;
        return null;
    }

    private async Task FetchAndApplyMonthAsync(int year, int month, DateTime expectedSelectedDate)
    {
        var cts = new CancellationTokenSource();
        _monthFetchCts = cts;
        LoadingStatusTextBlock.Visibility = Visibility.Visible;

        try
        {
            LocationInfo locationSnapshot = _settings.Location;
            CalculationMethod methodSnapshot = _settings.Method;
            int offsetSnapshot = AppSettings.ClampManualOffset(_settings.ManualOffsetMinutes);

            IReadOnlyList<DailyPrayerSchedule> monthSchedules = await _scheduleService
                .GetMonthScheduleAsync(year, month, locationSnapshot, methodSnapshot, cts.Token)
                .ConfigureAwait(true);

            if (_disposed || cts.IsCancellationRequested)
            {
                return;
            }

            if (locationSnapshot.CacheKey() == _settings.Location.CacheKey() && methodSnapshot == _settings.Method)
            {
                _sessionMonthCache[(year, month)] = monthSchedules;
            }

            if (_selectedDate == expectedSelectedDate)
            {
                DailyPrayerSchedule? match = FindDay(monthSchedules, expectedSelectedDate);
                if (match is not null)
                {
                    ApplyDisplayedSchedule(CloneWithManualOffset(match, offsetSnapshot));
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer date selection or window close.
        }
        catch
        {
            // Offline astronomical preview already shown; keep UI responsive without failing.
        }
        finally
        {
            if (ReferenceEquals(_monthFetchCts, cts))
            {
                _monthFetchCts = null;
                if (!_disposed)
                {
                    LoadingStatusTextBlock.Visibility = Visibility.Collapsed;
                }
            }

            cts.Dispose();
        }
    }

    private void ApplyDisplayedSchedule(DailyPrayerSchedule schedule)
    {
        string lang = _settings.Language;
        // Always derive Hijri from UmAlQura + Settings offset so the detail panel stays synced with the grid.
        HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            schedule.Date,
            null,
            _settings.HijriOffsetDays);

        _displayedSchedule = schedule;
        _displayedHijri = hijri;

        LocationTextBlock.Text = string.IsNullOrWhiteSpace(_settings.Location.Name)
            ? LocationInfo.JakartaDefault().Name
            : _settings.Location.Name;

        SelectedGregorianTextBlock.Text = HijriDateFormatter.FormatMasehi(schedule.Date, lang);
        SelectedHijriTextBlock.Text = HijriDateFormatter.Format(hijri, lang);

        UpdateSpecialDayBadge(schedule.Date, hijri, lang);

        DailyPrayerSchedule nextDay = ResolveNextDaySchedule(schedule.Date);
        PrayerName? activeTodayPrayer = ResolveActivePrayerForToday(schedule, nextDay, hijri);
        string activeBadge = Strings.Get("PopupCurrentPrayerBadge", lang);

        foreach (PrayerRowItem row in _prayerRows)
        {
            TimeSpan time = NightTimeCalculator.ResolveDisplayTime(row.Prayer, schedule, nextDay);
            row.Label = SpecialDayResolver.ResolvePrayerLabel(row.Prayer, schedule.Date, hijri, _settings, lang);
            row.TimeText = string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", time.Hours, time.Minutes);
            bool isCurrent = activeTodayPrayer.HasValue && row.Prayer == activeTodayPrayer.Value;
            row.IsHighlighted = isCurrent;
            row.ActiveBadgeText = isCurrent ? activeBadge : string.Empty;
        }

        SourceFooterTextBlock.Text = Strings.SourceFooter(
            schedule.Source,
            schedule.FromCache,
            _settings.Method,
            lang);
    }

    private DailyPrayerSchedule ResolveNextDaySchedule(DateTime date)
    {
        DateTime nextDate = date.Date.AddDays(1);
        DailyPrayerSchedule? cached = ResolveImmediateSchedule(nextDate, out _);
        if (cached is not null)
        {
            return cached;
        }

        int manualOffset = AppSettings.ClampManualOffset(_settings.ManualOffsetMinutes);
        return AstronomicalPrayerCalculator.CalculateDay(
            nextDate,
            _settings.Location,
            _settings.Method,
            manualOffset);
    }

    private PrayerName? ResolveActivePrayerForToday(DailyPrayerSchedule schedule, DailyPrayerSchedule tomorrow, HijriDateInfo hijri)
    {
        DateTime now = DateTime.Now;
        if (schedule.Date.Date != now.Date)
        {
            return null;
        }

        bool hasEid = SpecialDayResolver.ResolveEidPrayer(hijri) != EidPrayerType.None;
        CountdownSnapshot snapshot = CountdownStateMachine.Evaluate(now, schedule, tomorrow, hasEid);
        return snapshot.CurrentPrayer;
    }

    private void UpdateSpecialDayBadge(DateTime date, HijriDateInfo hijri, string lang)
    {
        CalendarSpecialMarker marker = PrayerCalendarBuilder.ResolveSpecialMarker(date, hijri, _settings);
        if (marker == CalendarSpecialMarker.None)
        {
            SpecialDayBadgeBorder.Visibility = Visibility.Collapsed;
            return;
        }

        string textKey;
        bool isHolidayStyle;
        switch (marker)
        {
            case CalendarSpecialMarker.EidFitr:
                textKey = "CalendarSpecialEidFitr";
                isHolidayStyle = true;
                break;
            case CalendarSpecialMarker.EidAdha:
                textKey = "CalendarSpecialEidAdha";
                isHolidayStyle = true;
                break;
            case CalendarSpecialMarker.RamadanStart:
                textKey = "CalendarSpecialRamadan";
                isHolidayStyle = true;
                break;
            default:
                textKey = "CalendarSpecialFriday";
                isHolidayStyle = false;
                break;
        }

        SpecialDayBadgeTextBlock.Text = Strings.Get(textKey, lang);
        SpecialDayBadgeBorder.Background = FindThemeBrush(isHolidayStyle ? "WarningBgBrush" : "HighlightRowBrush");
        SpecialDayBadgeBorder.BorderBrush = FindThemeBrush(isHolidayStyle ? "WarningBorderBrush" : "AccentBrush");
        SpecialDayBadgeTextBlock.Foreground = FindThemeBrush(isHolidayStyle ? "WarningTextBrush" : "HighlightTextBrush");
        SpecialDayBadgeBorder.Visibility = Visibility.Visible;
    }

    private static Brush FindThemeBrush(string key) =>
        Application.Current?.TryFindResource(key) as Brush ?? Brushes.Transparent;

    private void NavigateMonth(int deltaMonths)
    {
        if (_calendarMode == CalendarDisplayMode.Hijri)
        {
            int totalMonths = (_displayedHijriYear * 12) + (_displayedHijriMonth - 1) + deltaMonths;
            int minTotal = PrayerCalendarBuilder.MinHijriYear * 12;
            int maxTotal = (PrayerCalendarBuilder.MaxHijriYear * 12) + 11;
            if (totalMonths < minTotal)
            {
                totalMonths = minTotal;
            }
            else if (totalMonths > maxTotal)
            {
                totalMonths = maxTotal;
            }

            int nextHijriYear = totalMonths / 12;
            int nextHijriMonth = (totalMonths % 12) + 1;
            HijriDateInfo currentHijri = SpecialDayResolver.ResolveEffectiveHijriDate(
                _selectedDate,
                null,
                _settings.HijriOffsetDays);
            int maxDay = HijriDateFormatter.GetDaysInHijriMonth(nextHijriYear, nextHijriMonth);
            int clampedDay = Math.Min(currentHijri.Day, maxDay);
            SelectDate(HijriDateFormatter.ToGregorian(nextHijriYear, nextHijriMonth, clampedDay, _settings.HijriOffsetDays));
            return;
        }

        var currentMonth = new DateTime(_displayedYear, _displayedMonth, 1);
        DateTime nextMonth = currentMonth.AddMonths(deltaMonths);
        if (nextMonth.Year < PrayerCalendarBuilder.MinYear)
        {
            nextMonth = new DateTime(PrayerCalendarBuilder.MinYear, 1, 1);
        }
        else if (nextMonth.Year > PrayerCalendarBuilder.MaxYear)
        {
            nextMonth = new DateTime(PrayerCalendarBuilder.MaxYear, 12, 1);
        }

        int clampedGregorianDay = Math.Min(_selectedDate.Day, DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month));
        SelectDate(new DateTime(nextMonth.Year, nextMonth.Month, clampedGregorianDay));
    }

    private void OnCalendarModeChanged(object sender, RoutedEventArgs e)
    {
        if (_isUpdatingModeToggle || GregorianModeRadioButton is null || HijriModeRadioButton is null)
        {
            return;
        }

        CalendarDisplayMode targetMode = HijriModeRadioButton.IsChecked == true
            ? CalendarDisplayMode.Hijri
            : CalendarDisplayMode.Gregorian;
        SetCalendarMode(targetMode);
    }

    private void JumpToUpcomingHijriMilestone(int hijriMonth, int hijriDay)
    {
        DateTime target = PrayerCalendarBuilder.ResolveUpcomingHijriDate(
            DateTime.Today,
            hijriMonth,
            hijriDay,
            _settings.HijriOffsetDays);

        if (_calendarMode != CalendarDisplayMode.Hijri)
        {
            SetCalendarMode(CalendarDisplayMode.Hijri);
        }

        SelectDate(target);
    }

    private void OnQuickJumpRamadanClick(object sender, RoutedEventArgs e) =>
        JumpToUpcomingHijriMilestone(9, 1);

    private void OnQuickJumpEidFitrClick(object sender, RoutedEventArgs e) =>
        JumpToUpcomingHijriMilestone(10, 1);

    private void OnQuickJumpEidAdhaClick(object sender, RoutedEventArgs e) =>
        JumpToUpcomingHijriMilestone(12, 10);

    private void OnPrevMonthClick(object sender, RoutedEventArgs e) => NavigateMonth(-1);

    private void OnNextMonthClick(object sender, RoutedEventArgs e) => NavigateMonth(1);

    private void OnTodayClick(object sender, RoutedEventArgs e) => SelectDate(DateTime.Today);

    private void OnMonthOrYearChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingSelectors)
        {
            return;
        }

        if (_calendarMode == CalendarDisplayMode.Hijri)
        {
            int targetHijriMonth = MonthComboBox.SelectedItem is OptionItem<int> hmItem ? hmItem.Value : _displayedHijriMonth;
            int targetHijriYear = YearComboBox.SelectedItem is OptionItem<int> hyItem ? hyItem.Value : _displayedHijriYear;
            HijriDateInfo currentHijri = SpecialDayResolver.ResolveEffectiveHijriDate(
                _selectedDate,
                null,
                _settings.HijriOffsetDays);
            int maxDay = HijriDateFormatter.GetDaysInHijriMonth(targetHijriYear, targetHijriMonth);
            int clampedHijriDay = Math.Min(currentHijri.Day, maxDay);
            SelectDate(HijriDateFormatter.ToGregorian(targetHijriYear, targetHijriMonth, clampedHijriDay, _settings.HijriOffsetDays));
            return;
        }

        int targetMonth = MonthComboBox.SelectedItem is OptionItem<int> mItem ? mItem.Value : _displayedMonth;
        int targetYear = YearComboBox.SelectedItem is OptionItem<int> yItem ? yItem.Value : _displayedYear;
        int clampedDay = Math.Min(_selectedDate.Day, DateTime.DaysInMonth(targetYear, targetMonth));
        SelectDate(new DateTime(targetYear, targetMonth, clampedDay));
    }

    private void OnDayCellClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is CalendarDayItem cell)
        {
            SelectDate(cell.Date);
        }
    }

    private void OnCopyScheduleClick(object sender, RoutedEventArgs e)
    {
        if (_displayedSchedule is null || _displayedHijri is null)
        {
            return;
        }

        DailyPrayerSchedule nextDay = ResolveNextDaySchedule(_displayedSchedule.Date);
        string text = PrayerCalendarBuilder.FormatScheduleForClipboard(
            _displayedSchedule,
            _displayedHijri,
            _settings,
            nextDay);

        try
        {
            Clipboard.SetText(text);
            _copyFeedbackTimer.Stop();
            CopyScheduleButtonText.Text = Strings.Get("CalendarCopiedFeedback", _settings.Language);
            _copyFeedbackTimer.Start();
        }
        catch
        {
            // Ignore transient clipboard lock from external Windows clipboard managers.
        }
    }

    private void OnCopyFeedbackTick(object? sender, EventArgs e)
    {
        _copyFeedbackTimer.Stop();
        if (!_disposed)
        {
            CopyScheduleButtonText.Text = Strings.Get("CalendarCopyScheduleButton", _settings.Language);
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Let ComboBox dropdowns handle arrow and Escape keys normally while open.
        if (MonthComboBox.IsDropDownOpen || YearComboBox.IsDropDownOpen)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                Close();
                break;
            case Key.Left:
                e.Handled = true;
                SelectDate(_selectedDate.AddDays(-1));
                break;
            case Key.Right:
                e.Handled = true;
                SelectDate(_selectedDate.AddDays(1));
                break;
            case Key.Up:
                e.Handled = true;
                SelectDate(_selectedDate.AddDays(-7));
                break;
            case Key.Down:
                e.Handled = true;
                SelectDate(_selectedDate.AddDays(7));
                break;
            case Key.PageUp:
                e.Handled = true;
                NavigateMonth(-1);
                break;
            case Key.PageDown:
                e.Handled = true;
                NavigateMonth(1);
                break;
            case Key.Home:
                e.Handled = true;
                SelectDate(DateTime.Today);
                break;
        }
    }

    private void CancelInFlightMonthFetch()
    {
        if (_monthFetchCts is null)
        {
            return;
        }

        try
        {
            _monthFetchCts.Cancel();
        }
        catch
        {
            // Ignore cancellation race on already-disposed token sources.
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _disposed = true;
        _copyFeedbackTimer.Stop();
        _copyFeedbackTimer.Tick -= OnCopyFeedbackTick;
        CancelInFlightMonthFetch();
    }

    private static string BuildCellAccessibleName(CalendarDayCellInfo cell, string lang)
    {
        string masehi = HijriDateFormatter.FormatMasehi(cell.Date, lang);
        string hijri = HijriDateFormatter.Format(cell.HijriDate, lang);
        string special = cell.SpecialMarker switch
        {
            CalendarSpecialMarker.EidFitr => $", {Strings.Get("CalendarSpecialEidFitr", lang)}",
            CalendarSpecialMarker.EidAdha => $", {Strings.Get("CalendarSpecialEidAdha", lang)}",
            CalendarSpecialMarker.RamadanStart => $", {Strings.Get("CalendarSpecialRamadan", lang)}",
            CalendarSpecialMarker.Friday => $", {Strings.Get("CalendarSpecialFriday", lang)}",
            _ => string.Empty
        };

        return $"{masehi}, {hijri}{special}";
    }

    private static DailyPrayerSchedule? FindDay(IReadOnlyList<DailyPrayerSchedule> schedules, DateTime targetDate)
    {
        foreach (DailyPrayerSchedule candidate in schedules)
        {
            if (candidate.Date.Date == targetDate.Date)
            {
                return candidate;
            }
        }

        return null;
    }

    private static DailyPrayerSchedule CloneWithManualOffset(DailyPrayerSchedule source, int offsetMinutes)
    {
        if (offsetMinutes == 0)
        {
            return source;
        }

        return new DailyPrayerSchedule
        {
            Date = source.Date,
            Imsak = ShiftAndNormalizeMinutes(source.Imsak, offsetMinutes),
            Subuh = ShiftAndNormalizeMinutes(source.Subuh, offsetMinutes),
            Syuruq = source.Syuruq,
            Dhuha = source.Dhuha,
            Dzuhur = ShiftAndNormalizeMinutes(source.Dzuhur, offsetMinutes),
            Ashar = ShiftAndNormalizeMinutes(source.Ashar, offsetMinutes),
            Maghrib = ShiftAndNormalizeMinutes(source.Maghrib, offsetMinutes),
            Isya = ShiftAndNormalizeMinutes(source.Isya, offsetMinutes),
            HijriDate = source.HijriDate is null
                ? null
                : new HijriDateInfo
                {
                    Day = source.HijriDate.Day,
                    Month = source.HijriDate.Month,
                    Year = source.HijriDate.Year,
                    MonthNameEn = source.HijriDate.MonthNameEn,
                    MonthNameId = source.HijriDate.MonthNameId
                },
            Source = source.Source,
            FromCache = source.FromCache
        };
    }

    private static TimeSpan ShiftAndNormalizeMinutes(TimeSpan time, int offsetMinutes)
    {
        int totalMinutes = (int)Math.Round(time.TotalMinutes, MidpointRounding.AwayFromZero) + offsetMinutes;
        int normalized = ((totalMinutes % 1440) + 1440) % 1440;
        return TimeSpan.FromMinutes(normalized);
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

    private sealed class OptionItem<T>
    {
        public OptionItem(T value, string label)
        {
            Value = value;
            Label = label;
        }

        public T Value { get; }
        public string Label { get; }
    }

    private sealed class CalendarDayItem : INotifyPropertyChanged
    {
        private bool _isSelected;

        public CalendarDayItem(
            CalendarDayCellInfo info,
            CalendarDisplayMode displayMode,
            string language,
            bool isSelected,
            string accessibleName)
        {
            Date = info.Date;
            IsCurrentMonth = info.IsCurrentMonth;
            IsToday = info.IsToday;
            HasFridayMarker = info.SpecialMarker == CalendarSpecialMarker.Friday;
            HasSpecialHolidayMarker = info.SpecialMarker == CalendarSpecialMarker.RamadanStart
                || info.SpecialMarker == CalendarSpecialMarker.EidFitr
                || info.SpecialMarker == CalendarSpecialMarker.EidAdha;
            if (displayMode == CalendarDisplayMode.Hijri)
            {
                PrimaryDayText = info.HijriDate.Day.ToString(CultureInfo.InvariantCulture);
                SecondaryDayText = PrayerCalendarBuilder.FormatSecondaryGregorianLabel(info.Date, info.HijriDate, language);
            }
            else
            {
                PrimaryDayText = info.Date.Day.ToString(CultureInfo.InvariantCulture);
                SecondaryDayText = info.HijriDate.Day.ToString(CultureInfo.InvariantCulture);
            }

            AccessibleName = accessibleName;
            _isSelected = isSelected;
        }

        public DateTime Date { get; }
        public bool IsCurrentMonth { get; }
        public bool IsToday { get; }
        public bool HasFridayMarker { get; }
        public bool HasSpecialHolidayMarker { get; }
        public string PrimaryDayText { get; }
        public string SecondaryDayText { get; }
        public string AccessibleName { get; }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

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
