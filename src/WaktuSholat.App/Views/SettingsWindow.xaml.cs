using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using WaktuSholat.App.Services;
using WaktuSholat.Core.Data;
using WaktuSholat.Core.Localization;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Providers;
using WaktuSholat.Core.Services;
using WaktuSholat.Core.Storage;
using AutomationProperties = System.Windows.Automation.AutomationProperties;

namespace WaktuSholat.App.Views;

public partial class SettingsWindow : Window
{
    private const string ManualCountrySentinel = "__MANUAL__";

    private static readonly int[] PrePrayerOptions = { 0, 5, 10, 15, 30 };
    private static readonly int[] EndingSoonOptions = { 0, 5, 10, 15, 20, 30 };
    private static readonly int[] FridayPrePrayerOptions = { 0, 10, 15, 20, 30, 45, 60 };
    private static readonly int[] NotificationDurationOptions = { 5, 10, 15, 30, 60, 0 };
    private static readonly CalculationMethod[] MethodOptions =
    {
        CalculationMethod.KemenagRI,
        CalculationMethod.Muhammadiyah,
        CalculationMethod.MWL,
        CalculationMethod.UmmAlQura,
        CalculationMethod.ISNA
    };

    private readonly AppSettings _initialSettings;
    private readonly SettingsStore _settingsStore;
    private readonly AudioPlayerService _audioPlayer;
    private readonly IpLocationClient _ipLocationClient;
    private readonly Func<LocationInfo, CalculationMethod, int, CancellationToken, Task<ScheduleRefreshResult>> _refreshScheduleAsync;
    private readonly Func<string?, CancellationToken, Task<UpdateCheckResult>> _checkUpdateAsync;
    private readonly Action _installReadyUpdate;
    private readonly Func<string?> _getReadyUpdateVersion;
    private readonly Action<AppSettings, NotificationPreviewKind, bool> _previewNotification;
    private readonly Action<AppSettings> _onSaved;
    private readonly Action? _onOpenAbout;
    private readonly Action<ThemePack, ThemeAppearanceMode>? _onPreviewTheme;
    private readonly Func<bool>? _getSystemIsLight;
    private readonly ObservableCollection<ThemePackOption> _themePackOptions = new();
    private readonly CancellationTokenSource _windowCts = new();

    private string _currentLanguage;
    private ThemePack _selectedThemePack;
    private ThemeAppearanceMode _selectedThemeMode;
    private bool _didSave;
    private string? _selectedCityId;
    private string _selectedProvince = string.Empty;
    private string _selectedCountryCode = "ID";
    private bool _selectedIsIndonesia = true;
    private bool _isLocationConfirmed;
    private string? _prePrayerAudioPath;
    private string? _exactTimeAudioPath;
    private string? _endingSoonAudioPath;
    private string? _fridayAudioPath;
    private bool _isDetectingIp;
    private bool _isRefreshingSchedule;
    private bool _isCheckingUpdate;
    private bool _isPopulatingFields;

    public SettingsWindow(
        AppSettings currentSettings,
        SettingsStore settingsStore,
        AudioPlayerService audioPlayer,
        IpLocationClient ipLocationClient,
        Func<LocationInfo, CalculationMethod, int, CancellationToken, Task<ScheduleRefreshResult>> refreshScheduleAsync,
        Func<string?, CancellationToken, Task<UpdateCheckResult>> checkUpdateAsync,
        Action installReadyUpdate,
        Func<string?> getReadyUpdateVersion,
        Action<AppSettings, NotificationPreviewKind, bool> previewNotification,
        Action<AppSettings> onSaved,
        Action? onOpenAbout = null,
        Action<ThemePack, ThemeAppearanceMode>? onPreviewTheme = null,
        Func<bool>? getSystemIsLight = null)
    {
        InitializeComponent();

        _initialSettings = currentSettings ?? throw new ArgumentNullException(nameof(currentSettings));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _audioPlayer = audioPlayer ?? throw new ArgumentNullException(nameof(audioPlayer));
        _ipLocationClient = ipLocationClient ?? throw new ArgumentNullException(nameof(ipLocationClient));
        _refreshScheduleAsync = refreshScheduleAsync ?? throw new ArgumentNullException(nameof(refreshScheduleAsync));
        _checkUpdateAsync = checkUpdateAsync ?? throw new ArgumentNullException(nameof(checkUpdateAsync));
        _installReadyUpdate = installReadyUpdate ?? throw new ArgumentNullException(nameof(installReadyUpdate));
        _getReadyUpdateVersion = getReadyUpdateVersion ?? throw new ArgumentNullException(nameof(getReadyUpdateVersion));
        _previewNotification = previewNotification ?? throw new ArgumentNullException(nameof(previewNotification));
        _onSaved = onSaved ?? throw new ArgumentNullException(nameof(onSaved));
        _onOpenAbout = onOpenAbout;
        _onPreviewTheme = onPreviewTheme;
        _getSystemIsLight = getSystemIsLight;

        _currentLanguage = NormalizeLanguage(currentSettings.Language);
        _selectedThemePack = Enum.IsDefined(typeof(ThemePack), currentSettings.ThemePack)
            ? currentSettings.ThemePack
            : ThemePack.MadinahEmerald;
        _selectedThemeMode = Enum.IsDefined(typeof(ThemeAppearanceMode), currentSettings.ThemeMode)
            ? currentSettings.ThemeMode
            : ThemeAppearanceMode.System;

        ThemePackItemsControl.ItemsSource = _themePackOptions;
        _prePrayerAudioPath = currentSettings.PrePrayerAudio?.FilePath;
        _exactTimeAudioPath = !string.IsNullOrWhiteSpace(currentSettings.ExactTimeAudio?.FilePath)
            ? currentSettings.ExactTimeAudio!.FilePath
            : currentSettings.CustomAudioPath;
        _endingSoonAudioPath = currentSettings.EndingSoonAudio?.FilePath;
        _fridayAudioPath = currentSettings.FridayAudioPath;

        PopulateInitialValues(currentSettings);
        ApplyLocalization(_currentLanguage);
        UpdateStopAudioButton();
        UpdateInstallReadyButton();

        _audioPlayer.PlaybackStateChanged += OnAudioPlaybackStateChanged;
        Closed += OnWindowClosed;
    }

    private void PopulateInitialValues(AppSettings settings)
    {
        _isPopulatingFields = true;
        try
        {
            LocationInfo loc = settings.Location ?? LocationInfo.JakartaDefault();
            _selectedCityId = loc.CityId;
            _selectedProvince = loc.Province;
            _selectedCountryCode = string.IsNullOrWhiteSpace(loc.CountryCode) ? "ID" : loc.CountryCode;
            _selectedIsIndonesia = loc.IsIndonesia;
            _isLocationConfirmed = loc.IsLocationConfirmed;

            LocationNameTextBox.Text = loc.Name;
            LatitudeTextBox.Text = loc.Latitude.ToString("F4", CultureInfo.InvariantCulture);
            LongitudeTextBox.Text = loc.Longitude.ToString("F4", CultureInfo.InvariantCulture);
            UtcOffsetTextBox.Text = loc.UtcOffsetMinutes.ToString(CultureInfo.InvariantCulture);

            RebuildLocationCascades(_currentLanguage, _selectedCountryCode, _selectedProvince, _selectedCityId);

            SilentModeCheckBox.IsChecked = settings.SilentMode;
            FridayModeCheckBox.IsChecked = settings.FridayModeEnabled;
            FridayPrePrayerComboBox.IsEnabled = settings.FridayModeEnabled;
            AutoStartCheckBox.IsChecked = settings.AutoStart;
            AutoUpdateCheckBox.IsChecked = settings.AutoUpdateEnabled;
            UpdateFeedTextBox.Text = settings.UpdateFeedUrl ?? string.Empty;

            PrePrayerVolumeSlider.Value = AudioSlotSettings.ClampVolume(settings.PrePrayerAudio?.VolumePercent ?? 80);
            ExactTimeVolumeSlider.Value = AudioSlotSettings.ClampVolume(settings.ExactTimeAudio?.VolumePercent ?? 100);
            EndingSoonVolumeSlider.Value = AudioSlotSettings.ClampVolume(settings.EndingSoonAudio?.VolumePercent ?? 80);
            UpdateVolumeValueTexts();

            RebuildLanguageOptions(_currentLanguage);
            RebuildThemeModeOptions(_currentLanguage, _selectedThemeMode);
            RebuildThemePackOptions(_currentLanguage, _selectedThemePack, _selectedThemeMode);
            RebuildPrePrayerOptions(_currentLanguage, AppSettings.NormalizePrePrayerMinutes(settings.PrePrayerMinutes));
            RebuildEndingSoonOptions(_currentLanguage, AppSettings.NormalizeEndingSoonMinutes(settings.EndingSoonMinutes));
            RebuildNotificationDurationOptions(_currentLanguage, AppSettings.NormalizeNotificationDurationSeconds(settings.NotificationDurationSeconds));
            RebuildFridayPrePrayerOptions(_currentLanguage, AppSettings.NormalizeFridayPrePrayerMinutes(settings.FridayPrePrayerMinutes));
            RebuildMethodOptions(_currentLanguage, settings.Method);
            RebuildManualOffsetOptions(AppSettings.ClampManualOffset(settings.ManualOffsetMinutes));
            RebuildHijriOffsetOptions(AppSettings.ClampHijriOffset(settings.HijriOffsetDays));
            RebuildTestPhaseOptions(_currentLanguage, NotificationPreviewKind.ExactTime);
            UpdateAllAudioDisplays();
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private void ApplyLocalization(string lang)
    {
        Title = Strings.Get("SettingsTitle", lang);
        LocationTab.Header = Strings.Get("SettingsTabLocation", lang);
        ScheduleTab.Header = Strings.Get("SettingsTabSchedule", lang);
        AudioTab.Header = Strings.Get("SettingsTabAudio", lang);
        GeneralTab.Header = Strings.Get("SettingsTabGeneral", lang);

        LocationSectionHeader.Text = Strings.Get("SettingsLocationSection", lang);
        DetectIpButtonText.Text = Strings.Get(_isDetectingIp ? "SettingsDetectingIp" : "SettingsDetectIpButton", lang);
        CountryLabel.Text = Strings.Get("SettingsCountryLabel", lang);
        ProvinceLabel.Text = Strings.Get("SettingsProvinceLabel", lang);
        CityLabel.Text = Strings.Get("SettingsCityLabel", lang);
        CitySearchPlaceholder.Text = Strings.Get("SettingsQuickSearchPlaceholder", lang);
        CitySearchPlaceholder.Visibility = string.IsNullOrEmpty(CitySearchTextBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        ManualCoordinatesLabel.Text = Strings.Get("SettingsManualCoordinatesLabel", lang);
        LocationNameLabel.Text = Strings.Get("SettingsLocationNameLabel", lang);
        LatitudeLabel.Text = Strings.Get("SettingsLatitudeLabel", lang);
        LongitudeLabel.Text = Strings.Get("SettingsLongitudeLabel", lang);
        UtcOffsetLabel.Text = Strings.Get("SettingsUtcOffsetLabel", lang);

        AudioSectionHeader.Text = Strings.Get("SettingsTabAudio", lang);
        SilentModeCheckBox.Content = Strings.Get("SettingsSilentModeLabel", lang);
        StopAudioButtonText.Text = Strings.Get("PopupStopAudio", lang);
        PrePrayerLabel.Text = Strings.Get("SettingsPrePrayerLabel", lang);
        EndingSoonLabel.Text = Strings.Get("SettingsEndingSoonLabel", lang);
        NotificationDurationLabel.Text = Strings.Get("SettingsNotificationDurationLabel", lang);

        AudioSlotsSectionHeader.Text = Strings.Get("SettingsAudioSlotsSection", lang);
        PrePrayerAudioLabel.Text = Strings.Get("SettingsPrePrayerAudioLabel", lang);
        ExactTimeAudioLabel.Text = Strings.Get("SettingsExactTimeAudioLabel", lang);
        EndingSoonAudioLabel.Text = Strings.Get("SettingsEndingSoonAudioLabel", lang);
        FridayAudioLabel.Text = Strings.Get("SettingsFridayAudioLabel", lang);

        string volLabel = Strings.Get("SettingsVolumeLabel", lang);
        PrePrayerVolumeLabel.Text = volLabel;
        ExactTimeVolumeLabel.Text = volLabel;
        EndingSoonVolumeLabel.Text = volLabel;

        string browseLabel = Strings.Get("SettingsBrowseAudioButton", lang);
        string testLabel = Strings.Get("SettingsTestAudioButton", lang);
        string clearLabel = Strings.Get("SettingsClearAudioButton", lang);
        BrowsePrePrayerAudioButtonText.Text = browseLabel;
        BrowseExactTimeAudioButtonText.Text = browseLabel;
        BrowseEndingSoonAudioButtonText.Text = browseLabel;
        BrowseFridayAudioButtonText.Text = browseLabel;
        TestPrePrayerAudioButtonText.Text = testLabel;
        TestExactTimeAudioButtonText.Text = testLabel;
        TestEndingSoonAudioButtonText.Text = testLabel;
        TestFridayAudioButtonText.Text = testLabel;
        ClearPrePrayerAudioButtonText.Text = clearLabel;
        ClearExactTimeAudioButtonText.Text = clearLabel;
        ClearEndingSoonAudioButtonText.Text = clearLabel;
        ClearFridayAudioButtonText.Text = clearLabel;

        TestNotificationSectionHeader.Text = Strings.Get("SettingsTestNotificationSection", lang);
        TestNotificationPhaseLabel.Text = Strings.Get("SettingsTestNotificationPhaseLabel", lang);
        SimulateIdleCheckBox.Content = Strings.Get("SettingsSimulateIdleLabel", lang);
        TestNotificationButtonText.Text = Strings.Get("SettingsTestNotificationButton", lang);

        ScheduleSectionHeader.Text = Strings.Get("SettingsScheduleSection", lang);
        MethodLabel.Text = Strings.Get("SettingsMethodLabel", lang);
        ManualOffsetLabel.Text = Strings.Get("SettingsManualOffsetLabel", lang);
        HijriOffsetLabel.Text = Strings.Get("SettingsHijriOffsetLabel", lang);
        RefreshScheduleButtonText.Text = Strings.Get(
            _isRefreshingSchedule ? "SettingsRefreshingSchedule" : "SettingsRefreshScheduleButton",
            lang);

        SpecialDaysSectionHeader.Text = Strings.Get("SettingsSpecialDaysSection", lang);
        FridayModeCheckBox.Content = Strings.Get("SettingsFridayModeLabel", lang);
        FridayPrePrayerLabel.Text = Strings.Get("SettingsFridayPrePrayerLabel", lang);
        EidNoteTextBlock.Text = Strings.Get("SettingsEidNote", lang);

        GeneralSectionHeader.Text = Strings.Get("SettingsGeneralSection", lang);
        AboutButtonText.Text = Strings.Get("SettingsAboutButton", lang);
        LanguageLabel.Text = Strings.Get("SettingsLanguageLabel", lang);
        AutoStartCheckBox.Content = Strings.Get("SettingsAutoStartLabel", lang);

        ThemeSectionHeader.Text = Strings.Get("SettingsThemeSection", lang);
        ThemeModeLabel.Text = Strings.Get("SettingsThemeModeLabel", lang);
        ThemePackLabel.Text = Strings.Get("SettingsThemePackLabel", lang);

        UpdateSectionHeader.Text = Strings.Get("SettingsUpdateSection", lang);
        CurrentVersionTextBlock.Text = string.Format(
            CultureInfo.InvariantCulture,
            Strings.Get("SettingsCurrentVersionLabel", lang),
            TrayController.CurrentAppVersion.ToString(3));
        AutoUpdateCheckBox.Content = Strings.Get("SettingsAutoUpdateLabel", lang);
        UpdateFeedLabel.Text = Strings.Get("SettingsUpdateFeedLabel", lang);
        UpdateFeedPlaceholder.Text = Strings.Get("SettingsUpdateFeedPlaceholder", lang);
        UpdateFeedPlaceholder.Visibility = string.IsNullOrEmpty(UpdateFeedTextBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        CheckUpdateButtonText.Text = Strings.Get(
            _isCheckingUpdate ? "SettingsCheckingUpdate" : "SettingsCheckUpdateButton",
            lang);
        InstallUpdateButtonText.Text = Strings.Get("SettingsInstallUpdateButton", lang);

        CancelButton.Content = Strings.Get("CommonCancel", lang);
        SaveButton.Content = Strings.Get("CommonSave", lang);
        ValidationErrorTextBlock.Text = Strings.Get("SettingsValidationError", lang);

        AutomationProperties.SetName(CountryComboBox, CountryLabel.Text);
        AutomationProperties.SetName(ProvinceComboBox, ProvinceLabel.Text);
        AutomationProperties.SetName(CityComboBox, CityLabel.Text);
        AutomationProperties.SetName(CitySearchTextBox, Strings.Get("SettingsQuickSearchPlaceholder", lang));
        AutomationProperties.SetName(ClearCitySearchButton, Strings.Get("SettingsClearSearchButton", lang));
        ClearCitySearchButton.ToolTip = Strings.Get("SettingsClearSearchButton", lang);
        AutomationProperties.SetName(CityListBox, CityLabel.Text);
        CityNoResultsText.Text = Strings.Get("SettingsCitySearchNoResults", lang);
        UpdateCitySearchStatus(CityListBox.Items.Count);
        AutomationProperties.SetName(LocationNameTextBox, LocationNameLabel.Text);
        AutomationProperties.SetName(LatitudeTextBox, LatitudeLabel.Text);
        AutomationProperties.SetName(LongitudeTextBox, LongitudeLabel.Text);
        AutomationProperties.SetName(UtcOffsetTextBox, UtcOffsetLabel.Text);

        AutomationProperties.SetName(PrePrayerComboBox, PrePrayerLabel.Text);
        AutomationProperties.SetName(EndingSoonComboBox, EndingSoonLabel.Text);
        AutomationProperties.SetName(NotificationDurationComboBox, NotificationDurationLabel.Text);
        AutomationProperties.SetName(PrePrayerAudioTextBox, PrePrayerAudioLabel.Text);
        AutomationProperties.SetName(ExactTimeAudioTextBox, ExactTimeAudioLabel.Text);
        AutomationProperties.SetName(EndingSoonAudioTextBox, EndingSoonAudioLabel.Text);
        AutomationProperties.SetName(FridayAudioTextBox, FridayAudioLabel.Text);
        AutomationProperties.SetName(PrePrayerVolumeSlider, $"{PrePrayerAudioLabel.Text} {volLabel}");
        AutomationProperties.SetName(ExactTimeVolumeSlider, $"{ExactTimeAudioLabel.Text} {volLabel}");
        AutomationProperties.SetName(EndingSoonVolumeSlider, $"{EndingSoonAudioLabel.Text} {volLabel}");
        AutomationProperties.SetName(TestNotificationPhaseComboBox, TestNotificationPhaseLabel.Text);

        AutomationProperties.SetName(MethodComboBox, MethodLabel.Text);
        AutomationProperties.SetName(ManualOffsetComboBox, ManualOffsetLabel.Text);
        AutomationProperties.SetName(HijriOffsetComboBox, HijriOffsetLabel.Text);
        AutomationProperties.SetName(FridayPrePrayerComboBox, FridayPrePrayerLabel.Text);
        AutomationProperties.SetName(LanguageComboBox, LanguageLabel.Text);
        AutomationProperties.SetName(ThemeModeComboBox, ThemeModeLabel.Text);
        AutomationProperties.SetName(UpdateFeedTextBox, UpdateFeedLabel.Text);

        UpdateAllAudioDisplays();
    }

    private void RebuildLocationCascades(string lang, string? preferredCountryCode, string? preferredProvince, string? preferredCityId)
    {
        IReadOnlyList<CountryEntry> countries = LocationCatalog.GetCountries(lang);
        var countryItems = new List<OptionItem<string>>(countries.Count + 1);
        OptionItem<string>? selectedCountry = null;

        bool matchedCatalog = !string.IsNullOrWhiteSpace(preferredCityId) && LocationCatalog.FindByKey(preferredCityId) is not null;
        string targetCountry = string.IsNullOrWhiteSpace(preferredCountryCode) ? "ID" : preferredCountryCode!.Trim().ToUpperInvariant();

        foreach (CountryEntry entry in countries)
        {
            var item = new OptionItem<string>(entry.Code, entry.GetName(lang));
            countryItems.Add(item);
            if ((matchedCatalog || string.Equals(targetCountry, "ID", StringComparison.OrdinalIgnoreCase)) &&
                string.Equals(entry.Code, targetCountry, StringComparison.OrdinalIgnoreCase))
            {
                selectedCountry = item;
            }
        }

        var manualItem = new OptionItem<string>(ManualCountrySentinel, Strings.Get("SettingsCountryManualOption", lang));
        countryItems.Add(manualItem);

        if (selectedCountry is null)
        {
            selectedCountry = manualItem;
        }

        CountryComboBox.ItemsSource = countryItems;
        CountryComboBox.SelectedItem = selectedCountry;

        if (string.Equals(selectedCountry.Value, ManualCountrySentinel, StringComparison.Ordinal))
        {
            ProvinceComboBox.ItemsSource = Array.Empty<string>();
            ProvinceComboBox.SelectedItem = null;
            ProvinceComboBox.IsEnabled = false;
            CityComboBox.ItemsSource = Array.Empty<CityChoice>();
            CityComboBox.SelectedItem = null;
            CityComboBox.IsEnabled = false;
            return;
        }

        PopulateProvinceAndCityCascades(selectedCountry.Value, preferredProvince, preferredCityId);
    }

    private void PopulateProvinceAndCityCascades(string countryCode, string? preferredProvince, string? preferredCityId)
    {
        IReadOnlyList<string> provinces = LocationCatalog.GetProvinces(countryCode);
        ProvinceComboBox.ItemsSource = provinces;
        ProvinceComboBox.IsEnabled = provinces.Count > 0;

        string? selectedProvince = null;
        if (!string.IsNullOrWhiteSpace(preferredProvince))
        {
            foreach (string prov in provinces)
            {
                if (string.Equals(prov, preferredProvince!.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    selectedProvince = prov;
                    break;
                }
            }
        }

        if (selectedProvince is null && provinces.Count > 0)
        {
            selectedProvince = provinces[0];
        }

        ProvinceComboBox.SelectedItem = selectedProvince;
        PopulateCityCombo(countryCode, selectedProvince ?? string.Empty, preferredCityId);
    }

    private void PopulateCityCombo(string countryCode, string province, string? preferredCityId)
    {
        IReadOnlyList<LocationInfo> cities = LocationCatalog.GetCities(countryCode, province);
        var items = new List<CityChoice>(cities.Count);
        CityChoice? selected = null;

        foreach (LocationInfo city in cities)
        {
            var choice = new CityChoice(city);
            items.Add(choice);
            if (!string.IsNullOrWhiteSpace(preferredCityId) &&
                string.Equals(city.CityId, preferredCityId, StringComparison.OrdinalIgnoreCase))
            {
                selected = choice;
            }
        }

        CityComboBox.ItemsSource = items;
        CityComboBox.IsEnabled = items.Count > 0;
        CityComboBox.SelectedItem = selected ?? (items.Count > 0 ? items[0] : null);
    }

    private void RefreshQuickSearchList(string query)
    {
        string trimmed = (query ?? string.Empty).Trim();
        ClearCitySearchButton.Visibility = string.IsNullOrEmpty(CitySearchTextBox.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (trimmed.Length == 0)
        {
            CityQuickSearchResultsBorder.Visibility = Visibility.Collapsed;
            CityListBox.ItemsSource = Array.Empty<CityChoice>();
            CityNoResultsText.Visibility = Visibility.Collapsed;
            return;
        }

        IReadOnlyList<LocationInfo> matches = LocationCatalog.SearchAll(trimmed);
        var items = new List<CityChoice>(matches.Count);
        foreach (LocationInfo city in matches)
        {
            items.Add(new CityChoice(city));
        }

        CityListBox.ItemsSource = items;
        CityListBox.SelectedItem = null;
        CityQuickSearchResultsBorder.Visibility = Visibility.Visible;
        CityNoResultsText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateCitySearchStatus(items.Count);
    }

    private void UpdateCitySearchStatus(int count)
    {
        string template = Strings.Get("SettingsCitySearchFilteredCount", _currentLanguage);
        CitySearchStatusText.Text = string.Format(CultureInfo.CurrentCulture, template, count);
    }

    private void RebuildPrePrayerOptions(string lang, int selectedMinutes)
    {
        var items = new List<OptionItem<int>>(PrePrayerOptions.Length);
        OptionItem<int>? selected = null;
        string offLabel = Strings.Get("CommonOff", lang);
        string minuteSuffix = Strings.Get("CommonMinuteSuffix", lang);

        foreach (int mins in PrePrayerOptions)
        {
            string label = mins == 0 ? offLabel : $"{mins} {minuteSuffix}";
            var item = new OptionItem<int>(mins, label);
            items.Add(item);
            if (mins == selectedMinutes)
            {
                selected = item;
            }
        }

        PrePrayerComboBox.ItemsSource = items;
        PrePrayerComboBox.SelectedItem = selected ?? items[0];
    }

    private void RebuildEndingSoonOptions(string lang, int selectedMinutes)
    {
        var items = new List<OptionItem<int>>(EndingSoonOptions.Length);
        OptionItem<int>? selected = null;
        string offLabel = Strings.Get("CommonOff", lang);
        string format = Strings.Get("SettingsEndingSoonOptionFormat", lang);

        foreach (int mins in EndingSoonOptions)
        {
            string label = mins == 0
                ? offLabel
                : string.Format(CultureInfo.InvariantCulture, format, mins);
            var item = new OptionItem<int>(mins, label);
            items.Add(item);
            if (mins == selectedMinutes)
            {
                selected = item;
            }
        }

        EndingSoonComboBox.ItemsSource = items;
        EndingSoonComboBox.SelectedItem = selected ?? items[3];
    }

    private void RebuildNotificationDurationOptions(string lang, int selectedSeconds)
    {
        var items = new List<OptionItem<int>>(NotificationDurationOptions.Length);
        OptionItem<int>? selected = null;
        string secondSuffix = Strings.Get("CommonSecondSuffix", lang);
        string manualLabel = Strings.Get("SettingsNotificationDurationManual", lang);

        foreach (int seconds in NotificationDurationOptions)
        {
            string label = seconds == 0 ? manualLabel : $"{seconds} {secondSuffix}";
            var item = new OptionItem<int>(seconds, label);
            items.Add(item);
            if (seconds == selectedSeconds)
            {
                selected = item;
            }
        }

        NotificationDurationComboBox.ItemsSource = items;
        NotificationDurationComboBox.SelectedItem = selected ?? items[2];
    }

    private void RebuildMethodOptions(string lang, CalculationMethod selectedMethod)
    {
        var items = new List<OptionItem<CalculationMethod>>(MethodOptions.Length);
        OptionItem<CalculationMethod>? selected = null;

        foreach (CalculationMethod method in MethodOptions)
        {
            var item = new OptionItem<CalculationMethod>(method, Strings.MethodLabel(method, lang));
            items.Add(item);
            if (method == selectedMethod)
            {
                selected = item;
            }
        }

        MethodComboBox.ItemsSource = items;
        MethodComboBox.SelectedItem = selected ?? items[0];
    }

    private void RebuildManualOffsetOptions(int selectedOffset)
    {
        var items = new List<OptionItem<int>>(21);
        OptionItem<int>? selected = null;
        string minuteSuffix = Strings.Get("CommonMinuteSuffix", _currentLanguage);

        for (int offset = -10; offset <= 10; offset++)
        {
            string prefix = offset > 0 ? "+" : string.Empty;
            string label = $"{prefix}{offset} {minuteSuffix}";
            var item = new OptionItem<int>(offset, label);
            items.Add(item);
            if (offset == selectedOffset)
            {
                selected = item;
            }
        }

        ManualOffsetComboBox.ItemsSource = items;
        ManualOffsetComboBox.SelectedItem = selected ?? items[10];
    }

    private void RebuildLanguageOptions(string selectedLanguage)
    {
        var items = new List<OptionItem<string>>(2)
        {
            new("id", Strings.Get("SettingsLanguageId", selectedLanguage)),
            new("en", Strings.Get("SettingsLanguageEn", selectedLanguage))
        };

        LanguageComboBox.ItemsSource = items;
        LanguageComboBox.SelectedItem = string.Equals(selectedLanguage, "en", StringComparison.OrdinalIgnoreCase)
            ? items[1]
            : items[0];
    }

    private void RebuildFridayPrePrayerOptions(string lang, int selectedMinutes)
    {
        var items = new List<OptionItem<int>>(FridayPrePrayerOptions.Length);
        OptionItem<int>? selected = null;
        string offLabel = Strings.Get("CommonOff", lang);
        string minuteSuffix = Strings.Get("CommonMinuteSuffix", lang);

        foreach (int mins in FridayPrePrayerOptions)
        {
            string label = mins == 0 ? offLabel : $"{mins} {minuteSuffix}";
            var item = new OptionItem<int>(mins, label);
            items.Add(item);
            if (mins == selectedMinutes)
            {
                selected = item;
            }
        }

        FridayPrePrayerComboBox.ItemsSource = items;
        FridayPrePrayerComboBox.SelectedItem = selected ?? items[4];
    }

    private void RebuildHijriOffsetOptions(int selectedOffset)
    {
        var items = new List<OptionItem<int>>(5);
        OptionItem<int>? selected = null;
        string daySuffix = Strings.Get("CommonDaySuffix", _currentLanguage);

        for (int offset = -2; offset <= 2; offset++)
        {
            string prefix = offset > 0 ? "+" : string.Empty;
            string label = $"{prefix}{offset} {daySuffix}";
            var item = new OptionItem<int>(offset, label);
            items.Add(item);
            if (offset == selectedOffset)
            {
                selected = item;
            }
        }

        HijriOffsetComboBox.ItemsSource = items;
        HijriOffsetComboBox.SelectedItem = selected ?? items[2];
    }

    private void RebuildTestPhaseOptions(string lang, NotificationPreviewKind selectedPhase)
    {
        var items = new List<OptionItem<NotificationPreviewKind>>(4)
        {
            new(NotificationPreviewKind.PrePrayer, Strings.Get("SettingsPhasePrePrayer", lang)),
            new(NotificationPreviewKind.ExactTime, Strings.Get("SettingsPhaseExactTime", lang)),
            new(NotificationPreviewKind.EndingSoon, Strings.Get("SettingsPhaseEndingSoon", lang)),
            new(NotificationPreviewKind.SpecialDay, Strings.Get("SettingsPhaseSpecialDay", lang))
        };

        OptionItem<NotificationPreviewKind>? selected = null;
        foreach (OptionItem<NotificationPreviewKind> item in items)
        {
            if (item.Value == selectedPhase)
            {
                selected = item;
                break;
            }
        }

        TestNotificationPhaseComboBox.ItemsSource = items;
        TestNotificationPhaseComboBox.SelectedItem = selected ?? items[1];
    }

    private void RebuildThemeModeOptions(string lang, ThemeAppearanceMode selectedMode)
    {
        var items = new List<OptionItem<ThemeAppearanceMode>>(3)
        {
            new(ThemeAppearanceMode.System, Strings.Get("SettingsThemeModeSystem", lang)),
            new(ThemeAppearanceMode.Light, Strings.Get("SettingsThemeModeLight", lang)),
            new(ThemeAppearanceMode.Dark, Strings.Get("SettingsThemeModeDark", lang))
        };

        OptionItem<ThemeAppearanceMode>? selected = null;
        foreach (OptionItem<ThemeAppearanceMode> item in items)
        {
            if (item.Value == selectedMode)
            {
                selected = item;
                break;
            }
        }

        ThemeModeComboBox.ItemsSource = items;
        ThemeModeComboBox.SelectedItem = selected ?? items[0];
    }

    private void RebuildThemePackOptions(string lang, ThemePack selectedPack, ThemeAppearanceMode mode)
    {
        bool isLight = ThemeCatalog.ResolveIsLight(mode, _getSystemIsLight?.Invoke() ?? true);
        if (_themePackOptions.Count == 0)
        {
            foreach (ThemePack pack in ThemeCatalog.AllPacks)
            {
                _themePackOptions.Add(new ThemePackOption(
                    pack,
                    Strings.ThemePackLabel(pack, lang),
                    ThemeCatalog.GetPalette(pack, isLight),
                    pack == selectedPack));
            }

            return;
        }

        foreach (ThemePackOption option in _themePackOptions)
        {
            option.Label = Strings.ThemePackLabel(option.Pack, lang);
            option.UpdatePalette(ThemeCatalog.GetPalette(option.Pack, isLight));
            option.IsSelected = option.Pack == selectedPack;
        }
    }

    private void OnThemePackClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not ThemePackOption option)
        {
            return;
        }

        _selectedThemePack = option.Pack;
        foreach (ThemePackOption item in _themePackOptions)
        {
            item.IsSelected = item.Pack == _selectedThemePack;
        }

        _onPreviewTheme?.Invoke(_selectedThemePack, _selectedThemeMode);
    }

    private void OnThemeModeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isPopulatingFields || ThemeModeComboBox.SelectedItem is not OptionItem<ThemeAppearanceMode> modeItem)
        {
            return;
        }

        _selectedThemeMode = modeItem.Value;
        RebuildThemePackOptions(_currentLanguage, _selectedThemePack, _selectedThemeMode);
        _onPreviewTheme?.Invoke(_selectedThemePack, _selectedThemeMode);
    }

    private void UpdateAllAudioDisplays()
    {
        UpdateAudioDisplay(
            _prePrayerAudioPath,
            PrePrayerAudioTextBox,
            ClearPrePrayerAudioButton,
            Strings.Get("SettingsPrePrayerAudioDefault", _currentLanguage));
        UpdateAudioDisplay(
            _exactTimeAudioPath,
            ExactTimeAudioTextBox,
            ClearExactTimeAudioButton,
            Strings.Get("SettingsExactTimeAudioDefault", _currentLanguage));
        UpdateAudioDisplay(
            _endingSoonAudioPath,
            EndingSoonAudioTextBox,
            ClearEndingSoonAudioButton,
            Strings.Get("SettingsEndingSoonAudioDefault", _currentLanguage));

        string fridayDefault = !string.IsNullOrWhiteSpace(_exactTimeAudioPath)
            ? Strings.Get("SettingsFridayAudioFollowsExact", _currentLanguage)
            : Strings.Get("SettingsFridayAudioDefault", _currentLanguage);
        UpdateAudioDisplay(
            _fridayAudioPath,
            FridayAudioTextBox,
            ClearFridayAudioButton,
            fridayDefault);
    }

    private static void UpdateAudioDisplay(string? path, TextBox textBox, Button clearButton, string defaultLabel)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            textBox.Text = defaultLabel;
            textBox.ToolTip = null;
            clearButton.IsEnabled = false;
        }
        else
        {
            textBox.Text = Path.GetFileName(path);
            textBox.ToolTip = path;
            clearButton.IsEnabled = true;
        }
    }

    private void UpdateVolumeValueTexts()
    {
        PrePrayerVolumeValueText.Text = $"{(int)Math.Round(PrePrayerVolumeSlider.Value)}%";
        ExactTimeVolumeValueText.Text = $"{(int)Math.Round(ExactTimeVolumeSlider.Value)}%";
        EndingSoonVolumeValueText.Text = $"{(int)Math.Round(EndingSoonVolumeSlider.Value)}%";
    }

    private void UpdateStopAudioButton()
    {
        StopAudioButton.Visibility = _audioPlayer.IsPlaying ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnDetectIpClick(object sender, RoutedEventArgs e)
    {
        if (_isDetectingIp)
        {
            return;
        }

        _isDetectingIp = true;
        DetectIpButton.IsEnabled = false;
        DetectIpButtonText.Text = Strings.Get("SettingsDetectingIp", _currentLanguage);
        IpStatusBanner.Visibility = Visibility.Collapsed;

        LocationInfo? detected = null;
        try
        {
            detected = await _ipLocationClient.DetectLocationAsync(_windowCts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            _isDetectingIp = false;
            if (!_windowCts.IsCancellationRequested)
            {
                DetectIpButton.IsEnabled = true;
                DetectIpButtonText.Text = Strings.Get("SettingsDetectIpButton", _currentLanguage);
            }
        }

        if (_windowCts.IsCancellationRequested)
        {
            return;
        }

        if (detected is null)
        {
            ShowIpStatus(success: false, Strings.Get("SettingsDetectIpFailed", _currentLanguage));
            return;
        }

        ApplyDetectedOrSelectedLocation(detected);
        ShowIpStatus(
            success: true,
            string.Format(
                CultureInfo.InvariantCulture,
                Strings.Get("SettingsDetectIpSuccess", _currentLanguage),
                detected.Name));
    }

    private void ApplyDetectedOrSelectedLocation(LocationInfo location)
    {
        _isPopulatingFields = true;
        try
        {
            ApplyLocationFieldsOnly(location);
            RebuildLocationCascades(_currentLanguage, _selectedCountryCode, _selectedProvince, _selectedCityId);
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private void ApplyLocationFieldsOnly(LocationInfo location)
    {
        _selectedCityId = location.CityId;
        _selectedProvince = location.Province;
        _selectedCountryCode = string.IsNullOrWhiteSpace(location.CountryCode) ? "ID" : location.CountryCode;
        _selectedIsIndonesia = location.IsIndonesia;
        _isLocationConfirmed = true;

        LocationNameTextBox.Text = location.Name;
        LatitudeTextBox.Text = location.Latitude.ToString("F4", CultureInfo.InvariantCulture);
        LongitudeTextBox.Text = location.Longitude.ToString("F4", CultureInfo.InvariantCulture);
        UtcOffsetTextBox.Text = location.UtcOffsetMinutes.ToString(CultureInfo.InvariantCulture);
    }

    private void ShowIpStatus(bool success, string message)
    {
        IpStatusBanner.Visibility = Visibility.Visible;
        IpStatusTextBlock.Text = message;

        if (success)
        {
            IpStatusBanner.SetResourceReference(Border.BackgroundProperty, "HighlightRowBrush");
            IpStatusBanner.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            IpStatusTextBlock.SetResourceReference(TextBlock.ForegroundProperty, "HighlightTextBrush");
            IpStatusIconPath.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "HighlightTextBrush");
            if (Application.Current?.TryFindResource("IconCheck") is Geometry checkGeo)
            {
                IpStatusIconPath.Data = checkGeo;
            }
        }
        else
        {
            IpStatusBanner.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");
            IpStatusBanner.SetResourceReference(Border.BorderBrushProperty, "WarningBorderBrush");
            IpStatusTextBlock.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");
            IpStatusIconPath.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "WarningTextBrush");
            if (Application.Current?.TryFindResource("IconWarning") is Geometry warnGeo)
            {
                IpStatusIconPath.Data = warnGeo;
            }
        }
    }

    private void OnCountrySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isPopulatingFields || CountryComboBox.SelectedItem is not OptionItem<string> countryItem)
        {
            return;
        }

        _isPopulatingFields = true;
        try
        {
            if (string.Equals(countryItem.Value, ManualCountrySentinel, StringComparison.Ordinal))
            {
                ProvinceComboBox.ItemsSource = Array.Empty<string>();
                ProvinceComboBox.SelectedItem = null;
                ProvinceComboBox.IsEnabled = false;
                CityComboBox.ItemsSource = Array.Empty<CityChoice>();
                CityComboBox.SelectedItem = null;
                CityComboBox.IsEnabled = false;
                _selectedCityId = null;
                _selectedProvince = string.Empty;
                _selectedIsIndonesia = false;
                return;
            }

            string defaultProvince = string.Equals(countryItem.Value, "ID", StringComparison.OrdinalIgnoreCase)
                ? "DKI Jakarta"
                : string.Empty;
            string defaultCityId = string.Equals(countryItem.Value, "ID", StringComparison.OrdinalIgnoreCase)
                ? "1301"
                : string.Empty;

            PopulateProvinceAndCityCascades(countryItem.Value, defaultProvince, defaultCityId);
            if (CityComboBox.SelectedItem is CityChoice chosen)
            {
                ApplyLocationFieldsOnly(chosen.City);
            }
            ValidationBanner.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private void OnProvinceSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isPopulatingFields ||
            CountryComboBox.SelectedItem is not OptionItem<string> countryItem ||
            ProvinceComboBox.SelectedItem is not string province)
        {
            return;
        }

        _isPopulatingFields = true;
        try
        {
            PopulateCityCombo(countryItem.Value, province, _selectedCityId);
            if (CityComboBox.SelectedItem is CityChoice chosen)
            {
                ApplyLocationFieldsOnly(chosen.City);
            }
            ValidationBanner.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private void OnCityComboSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isPopulatingFields || CityComboBox.SelectedItem is not CityChoice choice)
        {
            return;
        }

        _isPopulatingFields = true;
        try
        {
            ApplyLocationFieldsOnly(choice.City);
            ValidationBanner.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private void OnCitySearchTextChanged(object sender, TextChangedEventArgs e)
    {
        CitySearchPlaceholder.Visibility = string.IsNullOrEmpty(CitySearchTextBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (_isPopulatingFields)
        {
            return;
        }

        _isPopulatingFields = true;
        try
        {
            RefreshQuickSearchList(CitySearchTextBox.Text);
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private void OnClearCitySearchClick(object sender, RoutedEventArgs e)
    {
        CitySearchTextBox.Text = string.Empty;
        CitySearchTextBox.Focus();
    }

    private void OnQuickSearchSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isPopulatingFields || CityListBox.SelectedItem is not CityChoice choice)
        {
            return;
        }

        _isPopulatingFields = true;
        try
        {
            ApplyLocationFieldsOnly(choice.City);
            RebuildLocationCascades(_currentLanguage, _selectedCountryCode, _selectedProvince, _selectedCityId);
            CitySearchTextBox.Text = string.Empty;
            CitySearchPlaceholder.Visibility = Visibility.Visible;
            ClearCitySearchButton.Visibility = Visibility.Collapsed;
            CityQuickSearchResultsBorder.Visibility = Visibility.Collapsed;
            CityListBox.ItemsSource = Array.Empty<CityChoice>();
            ValidationBanner.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private void OnManualLocationFieldChanged(object sender, TextChangedEventArgs e)
    {
        if (_isPopulatingFields)
        {
            return;
        }

        // Clear catalog CityId when coordinates/name are manually edited so online queries do not fetch the prior city.
        _selectedCityId = null;
        _selectedProvince = string.Empty;
        _selectedIsIndonesia = false;
        _isLocationConfirmed = true;
        ValidationBanner.Visibility = Visibility.Collapsed;

        _isPopulatingFields = true;
        try
        {
            if (CountryComboBox.ItemsSource is IEnumerable<OptionItem<string>> countries)
            {
                foreach (OptionItem<string> item in countries)
                {
                    if (string.Equals(item.Value, ManualCountrySentinel, StringComparison.Ordinal))
                    {
                        CountryComboBox.SelectedItem = item;
                        break;
                    }
                }
            }

            ProvinceComboBox.ItemsSource = Array.Empty<string>();
            ProvinceComboBox.SelectedItem = null;
            ProvinceComboBox.IsEnabled = false;
            CityComboBox.ItemsSource = Array.Empty<CityChoice>();
            CityComboBox.SelectedItem = null;
            CityComboBox.IsEnabled = false;
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private string? BrowseAudioFile(string title, string? currentPath)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = Strings.Get("SettingsAudioFilter", _currentLanguage),
            CheckFileExists = true,
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(currentPath))
        {
            string? initialDir = Path.GetDirectoryName(currentPath);
            if (!string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir))
            {
                dialog.InitialDirectory = initialDir;
            }
        }

        return dialog.ShowDialog(this) == true ? dialog.FileName : currentPath;
    }

    private void OnBrowsePrePrayerAudioClick(object sender, RoutedEventArgs e)
    {
        _prePrayerAudioPath = BrowseAudioFile(Strings.Get("SettingsPrePrayerAudioLabel", _currentLanguage), _prePrayerAudioPath);
        UpdateAllAudioDisplays();
    }

    private void OnTestPrePrayerAudioClick(object sender, RoutedEventArgs e) =>
        _audioPlayer.PlayPreview(
            _prePrayerAudioPath,
            (int)Math.Round(PrePrayerVolumeSlider.Value),
            BuiltInChimeKind.PrePrayer);

    private void OnClearPrePrayerAudioClick(object sender, RoutedEventArgs e)
    {
        _prePrayerAudioPath = null;
        UpdateAllAudioDisplays();
    }

    private void OnBrowseExactTimeAudioClick(object sender, RoutedEventArgs e)
    {
        _exactTimeAudioPath = BrowseAudioFile(Strings.Get("SettingsExactTimeAudioLabel", _currentLanguage), _exactTimeAudioPath);
        UpdateAllAudioDisplays();
    }

    private void OnTestExactTimeAudioClick(object sender, RoutedEventArgs e) =>
        _audioPlayer.PlayPreview(
            _exactTimeAudioPath,
            (int)Math.Round(ExactTimeVolumeSlider.Value),
            BuiltInChimeKind.ExactTime);

    private void OnClearExactTimeAudioClick(object sender, RoutedEventArgs e)
    {
        _exactTimeAudioPath = null;
        UpdateAllAudioDisplays();
    }

    private void OnBrowseEndingSoonAudioClick(object sender, RoutedEventArgs e)
    {
        _endingSoonAudioPath = BrowseAudioFile(Strings.Get("SettingsEndingSoonAudioLabel", _currentLanguage), _endingSoonAudioPath);
        UpdateAllAudioDisplays();
    }

    private void OnTestEndingSoonAudioClick(object sender, RoutedEventArgs e) =>
        _audioPlayer.PlayPreview(
            _endingSoonAudioPath,
            (int)Math.Round(EndingSoonVolumeSlider.Value),
            BuiltInChimeKind.EndingSoon);

    private void OnClearEndingSoonAudioClick(object sender, RoutedEventArgs e)
    {
        _endingSoonAudioPath = null;
        UpdateAllAudioDisplays();
    }

    private void OnBrowseFridayAudioClick(object sender, RoutedEventArgs e)
    {
        _fridayAudioPath = BrowseAudioFile(Strings.Get("SettingsFridayAudioLabel", _currentLanguage), _fridayAudioPath);
        UpdateAllAudioDisplays();
    }

    private void OnTestFridayAudioClick(object sender, RoutedEventArgs e)
    {
        string? effectivePath = !string.IsNullOrWhiteSpace(_fridayAudioPath) ? _fridayAudioPath : _exactTimeAudioPath;
        _audioPlayer.PlayPreview(
            effectivePath,
            (int)Math.Round(ExactTimeVolumeSlider.Value),
            BuiltInChimeKind.SpecialDay);
    }

    private void OnClearFridayAudioClick(object sender, RoutedEventArgs e)
    {
        _fridayAudioPath = null;
        UpdateAllAudioDisplays();
    }

    private void OnVolumeSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (PrePrayerVolumeValueText is not null &&
            ExactTimeVolumeValueText is not null &&
            EndingSoonVolumeValueText is not null)
        {
            UpdateVolumeValueTexts();
        }
    }

    private void OnFridayModeChanged(object sender, RoutedEventArgs e)
    {
        if (!_isPopulatingFields && FridayPrePrayerComboBox is not null)
        {
            FridayPrePrayerComboBox.IsEnabled = FridayModeCheckBox.IsChecked == true;
        }
    }

    private void OnTestNotificationClick(object sender, RoutedEventArgs e)
    {
        NotificationPreviewKind phase = TestNotificationPhaseComboBox.SelectedItem is OptionItem<NotificationPreviewKind> phaseItem
            ? phaseItem.Value
            : NotificationPreviewKind.ExactTime;

        AppSettings draft = TryBuildValidatedSettings(out AppSettings? built) && built is not null
            ? built
            : BuildDraftNotificationSettings();

        _previewNotification(draft, phase, SimulateIdleCheckBox.IsChecked == true);
    }

    private AppSettings BuildDraftNotificationSettings() => new()
    {
        Location = _initialSettings.Location,
        SilentMode = SilentModeCheckBox.IsChecked == true,
        CustomAudioPath = string.IsNullOrWhiteSpace(_exactTimeAudioPath) ? null : _exactTimeAudioPath,
        PrePrayerAudio = new AudioSlotSettings
        {
            FilePath = string.IsNullOrWhiteSpace(_prePrayerAudioPath) ? null : _prePrayerAudioPath,
            VolumePercent = AudioSlotSettings.ClampVolume((int)Math.Round(PrePrayerVolumeSlider.Value))
        },
        ExactTimeAudio = new AudioSlotSettings
        {
            FilePath = string.IsNullOrWhiteSpace(_exactTimeAudioPath) ? null : _exactTimeAudioPath,
            VolumePercent = AudioSlotSettings.ClampVolume((int)Math.Round(ExactTimeVolumeSlider.Value))
        },
        EndingSoonAudio = new AudioSlotSettings
        {
            FilePath = string.IsNullOrWhiteSpace(_endingSoonAudioPath) ? null : _endingSoonAudioPath,
            VolumePercent = AudioSlotSettings.ClampVolume((int)Math.Round(EndingSoonVolumeSlider.Value))
        },
        PrePrayerMinutes = PrePrayerComboBox.SelectedItem is OptionItem<int> preItem ? preItem.Value : 10,
        EndingSoonMinutes = EndingSoonComboBox.SelectedItem is OptionItem<int> endItem ? endItem.Value : 15,
        FridayModeEnabled = FridayModeCheckBox.IsChecked == true,
        FridayPrePrayerMinutes = FridayPrePrayerComboBox.SelectedItem is OptionItem<int> friItem ? friItem.Value : 30,
        FridayAudioPath = string.IsNullOrWhiteSpace(_fridayAudioPath) ? null : _fridayAudioPath,
        HijriOffsetDays = HijriOffsetComboBox.SelectedItem is OptionItem<int> hijriItem ? hijriItem.Value : 0,
        NotificationDurationSeconds = NotificationDurationComboBox.SelectedItem is OptionItem<int> durItem ? durItem.Value : 15,
        Method = MethodComboBox.SelectedItem is OptionItem<CalculationMethod> methodItem ? methodItem.Value : CalculationMethod.KemenagRI,
        ManualOffsetMinutes = ManualOffsetComboBox.SelectedItem is OptionItem<int> offsetItem ? offsetItem.Value : 0,
        Language = _currentLanguage,
        ThemePack = _selectedThemePack,
        ThemeMode = _selectedThemeMode
    };

    private void OnStopAudioClick(object sender, RoutedEventArgs e)
    {
        _audioPlayer.Stop();
    }

    private async void OnRefreshScheduleClick(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingSchedule)
        {
            return;
        }

        if (!TryBuildValidatedSettings(out AppSettings? candidate) || candidate is null)
        {
            ValidationErrorTextBlock.Text = Strings.Get("SettingsValidationError", _currentLanguage);
            ValidationBanner.Visibility = Visibility.Visible;
            return;
        }

        ValidationBanner.Visibility = Visibility.Collapsed;
        _isRefreshingSchedule = true;
        RefreshScheduleButton.IsEnabled = false;
        RefreshScheduleButtonText.Text = Strings.Get("SettingsRefreshingSchedule", _currentLanguage);
        RefreshStatusBanner.Visibility = Visibility.Collapsed;

        try
        {
            ScheduleRefreshResult result = await _refreshScheduleAsync(
                candidate.Location,
                candidate.Method,
                candidate.ManualOffsetMinutes,
                _windowCts.Token);

            if (_windowCts.IsCancellationRequested)
            {
                return;
            }

            if (result.RefreshedOnline)
            {
                string sourceName = result.Schedule.Source == ScheduleSource.KemenagApi
                    ? Strings.Get("SourceKemenag", _currentLanguage)
                    : Strings.Get("SourceAladhan", _currentLanguage);
                string timeText = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                ShowBannerStatus(
                    RefreshStatusBanner,
                    RefreshStatusTextBlock,
                    RefreshStatusIconPath,
                    success: true,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        Strings.Get("SettingsRefreshScheduleSuccess", _currentLanguage),
                        sourceName,
                        timeText));
            }
            else
            {
                ShowBannerStatus(
                    RefreshStatusBanner,
                    RefreshStatusTextBlock,
                    RefreshStatusIconPath,
                    success: false,
                    Strings.Get("SettingsRefreshScheduleFailed", _currentLanguage));
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            if (!_windowCts.IsCancellationRequested)
            {
                ShowBannerStatus(
                    RefreshStatusBanner,
                    RefreshStatusTextBlock,
                    RefreshStatusIconPath,
                    success: false,
                    Strings.Get("SettingsRefreshScheduleFailed", _currentLanguage));
            }
        }
        finally
        {
            _isRefreshingSchedule = false;
            if (!_windowCts.IsCancellationRequested)
            {
                RefreshScheduleButton.IsEnabled = true;
                RefreshScheduleButtonText.Text = Strings.Get("SettingsRefreshScheduleButton", _currentLanguage);
            }
        }
    }

    private void OnUpdateFeedTextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateFeedPlaceholder.Visibility = string.IsNullOrEmpty(UpdateFeedTextBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_isCheckingUpdate)
        {
            return;
        }

        string rawFeed = (UpdateFeedTextBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(rawFeed))
        {
            ShowBannerStatus(
                UpdateStatusBanner,
                UpdateStatusTextBlock,
                UpdateStatusIconPath,
                success: false,
                Strings.Get("SettingsUpdateNotConfigured", _currentLanguage));
            return;
        }

        if (AppUpdateService.NormalizeFeedUrl(rawFeed) is null)
        {
            ShowBannerStatus(
                UpdateStatusBanner,
                UpdateStatusTextBlock,
                UpdateStatusIconPath,
                success: false,
                Strings.Get("SettingsUpdateInvalidFeed", _currentLanguage));
            return;
        }

        _isCheckingUpdate = true;
        CheckUpdateButton.IsEnabled = false;
        CheckUpdateButtonText.Text = Strings.Get("SettingsCheckingUpdate", _currentLanguage);
        UpdateStatusBanner.Visibility = Visibility.Collapsed;

        try
        {
            UpdateCheckResult result = await _checkUpdateAsync(rawFeed, _windowCts.Token);
            if (_windowCts.IsCancellationRequested)
            {
                return;
            }

            if (!result.Succeeded)
            {
                ShowBannerStatus(
                    UpdateStatusBanner,
                    UpdateStatusTextBlock,
                    UpdateStatusIconPath,
                    success: false,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        Strings.Get("SettingsUpdateFailed", _currentLanguage),
                        result.ErrorMessage ?? "Error"));
            }
            else if (result.UpdateAvailable && result.Update is not null)
            {
                ShowBannerStatus(
                    UpdateStatusBanner,
                    UpdateStatusTextBlock,
                    UpdateStatusIconPath,
                    success: true,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        Strings.Get("SettingsUpdateReady", _currentLanguage),
                        result.Update.VersionText));
                UpdateInstallReadyButton();
            }
            else
            {
                ShowBannerStatus(
                    UpdateStatusBanner,
                    UpdateStatusTextBlock,
                    UpdateStatusIconPath,
                    success: true,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        Strings.Get("SettingsUpdateUpToDate", _currentLanguage),
                        TrayController.CurrentAppVersion.ToString(3)));
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!_windowCts.IsCancellationRequested)
            {
                ShowBannerStatus(
                    UpdateStatusBanner,
                    UpdateStatusTextBlock,
                    UpdateStatusIconPath,
                    success: false,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        Strings.Get("SettingsUpdateFailed", _currentLanguage),
                        ex.Message));
            }
        }
        finally
        {
            _isCheckingUpdate = false;
            if (!_windowCts.IsCancellationRequested)
            {
                CheckUpdateButton.IsEnabled = true;
                CheckUpdateButtonText.Text = Strings.Get("SettingsCheckUpdateButton", _currentLanguage);
            }
        }
    }

    private void OnInstallUpdateClick(object sender, RoutedEventArgs e)
    {
        _installReadyUpdate();
    }

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        _onOpenAbout?.Invoke();
    }

    private void UpdateInstallReadyButton()
    {
        string? readyVersion = _getReadyUpdateVersion();
        InstallUpdateButton.Visibility = string.IsNullOrWhiteSpace(readyVersion)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private static void ShowBannerStatus(
        Border banner,
        TextBlock textBlock,
        System.Windows.Shapes.Path iconPath,
        bool success,
        string message)
    {
        banner.Visibility = Visibility.Visible;
        textBlock.Text = message;

        if (success)
        {
            banner.SetResourceReference(Border.BackgroundProperty, "HighlightRowBrush");
            banner.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            textBlock.SetResourceReference(TextBlock.ForegroundProperty, "HighlightTextBrush");
            iconPath.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "HighlightTextBrush");
            if (Application.Current?.TryFindResource("IconCheck") is Geometry checkGeo)
            {
                iconPath.Data = checkGeo;
            }
        }
        else
        {
            banner.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");
            banner.SetResourceReference(Border.BorderBrushProperty, "WarningBorderBrush");
            textBlock.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");
            iconPath.SetResourceReference(System.Windows.Shapes.Path.FillProperty, "WarningTextBrush");
            if (Application.Current?.TryFindResource("IconWarning") is Geometry warnGeo)
            {
                iconPath.Data = warnGeo;
            }
        }
    }

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isPopulatingFields || LanguageComboBox.SelectedItem is not OptionItem<string> selectedLang)
        {
            return;
        }

        string nextLang = NormalizeLanguage(selectedLang.Value);
        if (string.Equals(nextLang, _currentLanguage, StringComparison.Ordinal))
        {
            return;
        }

        _currentLanguage = nextLang;

        int prePrayer = PrePrayerComboBox.SelectedItem is OptionItem<int> preItem ? preItem.Value : 10;
        int endingSoon = EndingSoonComboBox.SelectedItem is OptionItem<int> endItem ? endItem.Value : 15;
        int fridayPre = FridayPrePrayerComboBox.SelectedItem is OptionItem<int> friItem ? friItem.Value : 30;
        int notificationDuration = NotificationDurationComboBox.SelectedItem is OptionItem<int> durItem ? durItem.Value : 15;
        CalculationMethod method = MethodComboBox.SelectedItem is OptionItem<CalculationMethod> methodItem
            ? methodItem.Value
            : CalculationMethod.KemenagRI;
        int manualOffset = ManualOffsetComboBox.SelectedItem is OptionItem<int> offsetItem ? offsetItem.Value : 0;
        int hijriOffset = HijriOffsetComboBox.SelectedItem is OptionItem<int> hijriItem ? hijriItem.Value : 0;
        NotificationPreviewKind testPhase = TestNotificationPhaseComboBox.SelectedItem is OptionItem<NotificationPreviewKind> phaseItem
            ? phaseItem.Value
            : NotificationPreviewKind.ExactTime;

        _isPopulatingFields = true;
        try
        {
            string? activeCountry = CountryComboBox.SelectedItem is OptionItem<string> cItem ? cItem.Value : _selectedCountryCode;
            string? activeProvince = ProvinceComboBox.SelectedItem as string;
            RebuildLocationCascades(
                _currentLanguage,
                string.Equals(activeCountry, ManualCountrySentinel, StringComparison.Ordinal) ? null : activeCountry,
                activeProvince,
                _selectedCityId);
            RebuildLanguageOptions(_currentLanguage);
            RebuildThemeModeOptions(_currentLanguage, _selectedThemeMode);
            RebuildThemePackOptions(_currentLanguage, _selectedThemePack, _selectedThemeMode);
            RebuildPrePrayerOptions(_currentLanguage, prePrayer);
            RebuildEndingSoonOptions(_currentLanguage, endingSoon);
            RebuildFridayPrePrayerOptions(_currentLanguage, fridayPre);
            RebuildNotificationDurationOptions(_currentLanguage, notificationDuration);
            RebuildMethodOptions(_currentLanguage, method);
            RebuildManualOffsetOptions(manualOffset);
            RebuildHijriOffsetOptions(hijriOffset);
            RebuildTestPhaseOptions(_currentLanguage, testPhase);
            ApplyLocalization(_currentLanguage);
            UpdateAllAudioDisplays();
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (!TryBuildValidatedSettings(out AppSettings? updated) || updated is null)
        {
            ValidationErrorTextBlock.Text = Strings.Get("SettingsValidationError", _currentLanguage);
            ValidationBanner.Visibility = Visibility.Visible;
            return;
        }

        ValidationBanner.Visibility = Visibility.Collapsed;
        _settingsStore.Save(updated);

        try
        {
            AutoStartService.SetEnabled(updated.AutoStart);
        }
        catch
        {
            // Keep saved setting even if HKCU Run write is blocked by endpoint policy.
        }

        _didSave = true;
        _onSaved(updated);
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !e.Handled && !HasOpenComboBoxDropDown())
        {
            e.Handled = true;
            Close();
        }
    }

    private bool HasOpenComboBoxDropDown() =>
        CountryComboBox.IsDropDownOpen
        || ProvinceComboBox.IsDropDownOpen
        || CityComboBox.IsDropDownOpen
        || PrePrayerComboBox.IsDropDownOpen
        || EndingSoonComboBox.IsDropDownOpen
        || FridayPrePrayerComboBox.IsDropDownOpen
        || NotificationDurationComboBox.IsDropDownOpen
        || MethodComboBox.IsDropDownOpen
        || ManualOffsetComboBox.IsDropDownOpen
        || HijriOffsetComboBox.IsDropDownOpen
        || TestNotificationPhaseComboBox.IsDropDownOpen
        || LanguageComboBox.IsDropDownOpen
        || ThemeModeComboBox.IsDropDownOpen;

    private bool TryBuildValidatedSettings(out AppSettings? settings)
    {
        settings = null;

        string name = LocationNameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        if (!TryParseCoordinate(LatitudeTextBox.Text, out double latitude) ||
            double.IsNaN(latitude) ||
            double.IsInfinity(latitude) ||
            latitude < -90.0 ||
            latitude > 90.0)
        {
            return false;
        }

        if (!TryParseCoordinate(LongitudeTextBox.Text, out double longitude) ||
            double.IsNaN(longitude) ||
            double.IsInfinity(longitude) ||
            longitude < -180.0 ||
            longitude > 180.0)
        {
            return false;
        }

        if (!int.TryParse(UtcOffsetTextBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int utcOffsetMinutes) ||
            utcOffsetMinutes < -720 ||
            utcOffsetMinutes > 840)
        {
            return false;
        }

        int prePrayer = PrePrayerComboBox.SelectedItem is OptionItem<int> preItem ? preItem.Value : 10;
        int endingSoon = EndingSoonComboBox.SelectedItem is OptionItem<int> endItem ? endItem.Value : 15;
        int fridayPre = FridayPrePrayerComboBox.SelectedItem is OptionItem<int> friItem ? friItem.Value : 30;
        int notificationDuration = NotificationDurationComboBox.SelectedItem is OptionItem<int> durItem ? durItem.Value : 15;
        CalculationMethod method = MethodComboBox.SelectedItem is OptionItem<CalculationMethod> methodItem
            ? methodItem.Value
            : CalculationMethod.KemenagRI;
        int manualOffset = ManualOffsetComboBox.SelectedItem is OptionItem<int> offsetItem ? offsetItem.Value : 0;
        int hijriOffset = HijriOffsetComboBox.SelectedItem is OptionItem<int> hijriItem ? hijriItem.Value : 0;

        string? normalizedExact = string.IsNullOrWhiteSpace(_exactTimeAudioPath) ? null : _exactTimeAudioPath!.Trim();
        settings = new AppSettings
        {
            Location = new LocationInfo
            {
                Name = name,
                Province = _selectedProvince,
                CountryCode = string.IsNullOrWhiteSpace(_selectedCountryCode) ? "ID" : _selectedCountryCode,
                CityId = _selectedCityId,
                Latitude = latitude,
                Longitude = longitude,
                UtcOffsetMinutes = utcOffsetMinutes,
                IsIndonesia = _selectedIsIndonesia,
                IsLocationConfirmed = _isLocationConfirmed
            },
            SilentMode = SilentModeCheckBox.IsChecked == true,
            CustomAudioPath = normalizedExact,
            PrePrayerAudio = new AudioSlotSettings
            {
                FilePath = string.IsNullOrWhiteSpace(_prePrayerAudioPath) ? null : _prePrayerAudioPath!.Trim(),
                VolumePercent = AudioSlotSettings.ClampVolume((int)Math.Round(PrePrayerVolumeSlider.Value))
            },
            ExactTimeAudio = new AudioSlotSettings
            {
                FilePath = normalizedExact,
                VolumePercent = AudioSlotSettings.ClampVolume((int)Math.Round(ExactTimeVolumeSlider.Value))
            },
            EndingSoonAudio = new AudioSlotSettings
            {
                FilePath = string.IsNullOrWhiteSpace(_endingSoonAudioPath) ? null : _endingSoonAudioPath!.Trim(),
                VolumePercent = AudioSlotSettings.ClampVolume((int)Math.Round(EndingSoonVolumeSlider.Value))
            },
            PrePrayerMinutes = AppSettings.NormalizePrePrayerMinutes(prePrayer),
            EndingSoonMinutes = AppSettings.NormalizeEndingSoonMinutes(endingSoon),
            FridayModeEnabled = FridayModeCheckBox.IsChecked == true,
            FridayPrePrayerMinutes = AppSettings.NormalizeFridayPrePrayerMinutes(fridayPre),
            FridayAudioPath = string.IsNullOrWhiteSpace(_fridayAudioPath) ? null : _fridayAudioPath!.Trim(),
            HijriOffsetDays = AppSettings.ClampHijriOffset(hijriOffset),
            NotificationDurationSeconds = AppSettings.NormalizeNotificationDurationSeconds(notificationDuration),
            Method = method,
            ManualOffsetMinutes = AppSettings.ClampManualOffset(manualOffset),
            Language = _currentLanguage,
            AutoStart = AutoStartCheckBox.IsChecked == true,
            AutoUpdateEnabled = AutoUpdateCheckBox.IsChecked == true,
            UpdateFeedUrl = string.IsNullOrWhiteSpace(UpdateFeedTextBox.Text) ? null : UpdateFeedTextBox.Text.Trim(),
            ThemePack = _selectedThemePack,
            ThemeMode = _selectedThemeMode
        };

        return true;
    }

    private static bool TryParseCoordinate(string raw, out double value)
    {
        string trimmed = (raw ?? string.Empty).Trim();
        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        string normalized = trimmed.Replace(',', '.');
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static string NormalizeLanguage(string? language) =>
        !string.IsNullOrWhiteSpace(language) &&
        language!.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase)
            ? "en"
            : "id";

    private void OnAudioPlaybackStateChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(UpdateStopAudioButton));
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (!_didSave)
        {
            _onPreviewTheme?.Invoke(_initialSettings.ThemePack, _initialSettings.ThemeMode);
        }

        _audioPlayer.PlaybackStateChanged -= OnAudioPlaybackStateChanged;
        _windowCts.Cancel();
        _windowCts.Dispose();
    }

    internal sealed class ThemePackOption : INotifyPropertyChanged
    {
        private string _label;
        private bool _isSelected;
        private Brush _previewSurfaceBrush = Brushes.Transparent;
        private Brush _previewCardBrush = Brushes.Transparent;
        private Brush _previewBorderBrush = Brushes.Transparent;
        private Brush _previewAccentBrush = Brushes.Transparent;
        private Brush _previewHighlightBrush = Brushes.Transparent;

        public ThemePackOption(ThemePack pack, string label, ThemePalette palette, bool isSelected)
        {
            Pack = pack;
            _label = label;
            _isSelected = isSelected;
            UpdatePalette(palette);
        }

        public ThemePack Pack { get; }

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

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged(nameof(IsSelected));
                }
            }
        }

        public Brush PreviewSurfaceBrush
        {
            get => _previewSurfaceBrush;
            private set { _previewSurfaceBrush = value; OnPropertyChanged(nameof(PreviewSurfaceBrush)); }
        }

        public Brush PreviewCardBrush
        {
            get => _previewCardBrush;
            private set { _previewCardBrush = value; OnPropertyChanged(nameof(PreviewCardBrush)); }
        }

        public Brush PreviewBorderBrush
        {
            get => _previewBorderBrush;
            private set { _previewBorderBrush = value; OnPropertyChanged(nameof(PreviewBorderBrush)); }
        }

        public Brush PreviewAccentBrush
        {
            get => _previewAccentBrush;
            private set { _previewAccentBrush = value; OnPropertyChanged(nameof(PreviewAccentBrush)); }
        }

        public Brush PreviewHighlightBrush
        {
            get => _previewHighlightBrush;
            private set { _previewHighlightBrush = value; OnPropertyChanged(nameof(PreviewHighlightBrush)); }
        }

        public void UpdatePalette(ThemePalette palette)
        {
            PreviewSurfaceBrush = CreateFrozenBrush(palette.Surface);
            PreviewCardBrush = CreateFrozenBrush(palette.Card);
            PreviewBorderBrush = CreateFrozenBrush(palette.Border);
            PreviewAccentBrush = CreateFrozenBrush(palette.Accent);
            PreviewHighlightBrush = CreateFrozenBrush(palette.HighlightRow);
        }

        private static Brush CreateFrozenBrush(string hex)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex)!;
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    internal sealed class CityChoice
    {
        public CityChoice(LocationInfo city)
        {
            City = city;
            DisplayName = city.Name;
            string countryPart = city.IsIndonesia
                ? string.Empty
                : $" ({LocationCatalog.GetCountryName(city.CountryCode, "id")})";
            FullLabel = string.IsNullOrWhiteSpace(city.Province)
                ? $"{city.Name}{countryPart}"
                : $"{city.Name}, {city.Province}{countryPart}";
        }

        public LocationInfo City { get; }
        public string DisplayName { get; }
        public string FullLabel { get; }

        public override string ToString() => DisplayName;
    }

    internal sealed class OptionItem<T>
    {
        public OptionItem(T value, string label)
        {
            Value = value;
            Label = label;
        }

        public T Value { get; }
        public string Label { get; }

        public override string ToString() => Label;
    }
}
