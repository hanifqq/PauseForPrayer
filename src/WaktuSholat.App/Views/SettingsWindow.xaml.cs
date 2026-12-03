using System;
using System.Collections.Generic;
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
    private static readonly int[] NotificationDurationOptions = { 5, 10, 15, 30, 60, 0 };
    private static readonly CalculationMethod[] MethodOptions =
    {
        CalculationMethod.KemenagRI,
        CalculationMethod.Muhammadiyah,
        CalculationMethod.MWL,
        CalculationMethod.UmmAlQura,
        CalculationMethod.ISNA
    };

    private readonly SettingsStore _settingsStore;
    private readonly AudioPlayerService _audioPlayer;
    private readonly IpLocationClient _ipLocationClient;
    private readonly Func<LocationInfo, CalculationMethod, int, CancellationToken, Task<ScheduleRefreshResult>> _refreshScheduleAsync;
    private readonly Func<string?, CancellationToken, Task<UpdateCheckResult>> _checkUpdateAsync;
    private readonly Action _installReadyUpdate;
    private readonly Func<string?> _getReadyUpdateVersion;
    private readonly Action<AppSettings> _onSaved;
    private readonly CancellationTokenSource _windowCts = new();

    private string _currentLanguage;
    private string? _selectedCityId;
    private string _selectedProvince = string.Empty;
    private string _selectedCountryCode = "ID";
    private bool _selectedIsIndonesia = true;
    private bool _isLocationConfirmed;
    private string? _customAudioPath;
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
        Action<AppSettings> onSaved)
    {
        InitializeComponent();

        if (currentSettings is null)
        {
            throw new ArgumentNullException(nameof(currentSettings));
        }

        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _audioPlayer = audioPlayer ?? throw new ArgumentNullException(nameof(audioPlayer));
        _ipLocationClient = ipLocationClient ?? throw new ArgumentNullException(nameof(ipLocationClient));
        _refreshScheduleAsync = refreshScheduleAsync ?? throw new ArgumentNullException(nameof(refreshScheduleAsync));
        _checkUpdateAsync = checkUpdateAsync ?? throw new ArgumentNullException(nameof(checkUpdateAsync));
        _installReadyUpdate = installReadyUpdate ?? throw new ArgumentNullException(nameof(installReadyUpdate));
        _getReadyUpdateVersion = getReadyUpdateVersion ?? throw new ArgumentNullException(nameof(getReadyUpdateVersion));
        _onSaved = onSaved ?? throw new ArgumentNullException(nameof(onSaved));

        _currentLanguage = NormalizeLanguage(currentSettings.Language);
        _customAudioPath = currentSettings.CustomAudioPath;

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
            AutoStartCheckBox.IsChecked = settings.AutoStart;
            AutoUpdateCheckBox.IsChecked = settings.AutoUpdateEnabled;
            UpdateFeedTextBox.Text = settings.UpdateFeedUrl ?? string.Empty;

            RebuildLanguageOptions(_currentLanguage);
            RebuildPrePrayerOptions(_currentLanguage, AppSettings.NormalizePrePrayerMinutes(settings.PrePrayerMinutes));
            RebuildEndingSoonOptions(_currentLanguage, AppSettings.NormalizeEndingSoonMinutes(settings.EndingSoonMinutes));
            RebuildNotificationDurationOptions(_currentLanguage, AppSettings.NormalizeNotificationDurationSeconds(settings.NotificationDurationSeconds));
            RebuildMethodOptions(_currentLanguage, settings.Method);
            RebuildManualOffsetOptions(AppSettings.ClampManualOffset(settings.ManualOffsetMinutes));
            UpdateCustomAudioDisplay();
        }
        finally
        {
            _isPopulatingFields = false;
        }
    }

    private void ApplyLocalization(string lang)
    {
        Title = Strings.Get("SettingsTitle", lang);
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

        AudioSectionHeader.Text = Strings.Get("SettingsAudioSection", lang);
        SilentModeCheckBox.Content = Strings.Get("SettingsSilentModeLabel", lang);
        CustomAudioLabel.Text = Strings.Get("SettingsCustomAudioLabel", lang);
        BrowseAudioButtonText.Text = Strings.Get("SettingsBrowseAudioButton", lang);
        TestAudioButtonText.Text = Strings.Get("SettingsTestAudioButton", lang);
        StopAudioButtonText.Text = Strings.Get("PopupStopAudio", lang);
        ClearAudioButtonText.Text = Strings.Get("SettingsClearAudioButton", lang);
        PrePrayerLabel.Text = Strings.Get("SettingsPrePrayerLabel", lang);
        EndingSoonLabel.Text = Strings.Get("SettingsEndingSoonLabel", lang);
        NotificationDurationLabel.Text = Strings.Get("SettingsNotificationDurationLabel", lang);

        ScheduleSectionHeader.Text = Strings.Get("SettingsScheduleSection", lang);
        MethodLabel.Text = Strings.Get("SettingsMethodLabel", lang);
        ManualOffsetLabel.Text = Strings.Get("SettingsManualOffsetLabel", lang);
        RefreshScheduleButtonText.Text = Strings.Get(
            _isRefreshingSchedule ? "SettingsRefreshingSchedule" : "SettingsRefreshScheduleButton",
            lang);

        GeneralSectionHeader.Text = Strings.Get("SettingsGeneralSection", lang);
        LanguageLabel.Text = Strings.Get("SettingsLanguageLabel", lang);
        AutoStartCheckBox.Content = Strings.Get("SettingsAutoStartLabel", lang);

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
        AutomationProperties.SetName(CustomAudioTextBox, CustomAudioLabel.Text);
        AutomationProperties.SetName(PrePrayerComboBox, PrePrayerLabel.Text);
        AutomationProperties.SetName(EndingSoonComboBox, EndingSoonLabel.Text);
        AutomationProperties.SetName(NotificationDurationComboBox, NotificationDurationLabel.Text);
        AutomationProperties.SetName(MethodComboBox, MethodLabel.Text);
        AutomationProperties.SetName(ManualOffsetComboBox, ManualOffsetLabel.Text);
        AutomationProperties.SetName(LanguageComboBox, LanguageLabel.Text);
        AutomationProperties.SetName(UpdateFeedTextBox, UpdateFeedLabel.Text);

        UpdateCustomAudioDisplay();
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

    private void UpdateCustomAudioDisplay()
    {
        if (string.IsNullOrWhiteSpace(_customAudioPath))
        {
            CustomAudioTextBox.Text = Strings.Get("SettingsCustomAudioDefault", _currentLanguage);
            CustomAudioTextBox.ToolTip = null;
            ClearAudioButton.IsEnabled = false;
        }
        else
        {
            CustomAudioTextBox.Text = Path.GetFileName(_customAudioPath);
            CustomAudioTextBox.ToolTip = _customAudioPath;
            ClearAudioButton.IsEnabled = true;
        }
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

    private void OnBrowseAudioClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.Get("SettingsCustomAudioLabel", _currentLanguage),
            Filter = Strings.Get("SettingsAudioFilter", _currentLanguage),
            CheckFileExists = true,
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(_customAudioPath))
        {
            string? initialDir = Path.GetDirectoryName(_customAudioPath);
            if (!string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir))
            {
                dialog.InitialDirectory = initialDir;
            }
        }

        if (dialog.ShowDialog(this) == true)
        {
            _customAudioPath = dialog.FileName;
            UpdateCustomAudioDisplay();
        }
    }

    private void OnTestAudioClick(object sender, RoutedEventArgs e)
    {
        _audioPlayer.PlayPreview(_customAudioPath);
    }

    private void OnStopAudioClick(object sender, RoutedEventArgs e)
    {
        _audioPlayer.Stop();
    }

    private void OnClearAudioClick(object sender, RoutedEventArgs e)
    {
        _customAudioPath = null;
        UpdateCustomAudioDisplay();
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
        int notificationDuration = NotificationDurationComboBox.SelectedItem is OptionItem<int> durItem ? durItem.Value : 15;
        CalculationMethod method = MethodComboBox.SelectedItem is OptionItem<CalculationMethod> methodItem
            ? methodItem.Value
            : CalculationMethod.KemenagRI;
        int manualOffset = ManualOffsetComboBox.SelectedItem is OptionItem<int> offsetItem ? offsetItem.Value : 0;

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
            RebuildPrePrayerOptions(_currentLanguage, prePrayer);
            RebuildEndingSoonOptions(_currentLanguage, endingSoon);
            RebuildNotificationDurationOptions(_currentLanguage, notificationDuration);
            RebuildMethodOptions(_currentLanguage, method);
            RebuildManualOffsetOptions(manualOffset);
            ApplyLocalization(_currentLanguage);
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
        || NotificationDurationComboBox.IsDropDownOpen
        || MethodComboBox.IsDropDownOpen
        || ManualOffsetComboBox.IsDropDownOpen
        || LanguageComboBox.IsDropDownOpen;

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
        int notificationDuration = NotificationDurationComboBox.SelectedItem is OptionItem<int> durItem ? durItem.Value : 15;
        CalculationMethod method = MethodComboBox.SelectedItem is OptionItem<CalculationMethod> methodItem
            ? methodItem.Value
            : CalculationMethod.KemenagRI;
        int manualOffset = ManualOffsetComboBox.SelectedItem is OptionItem<int> offsetItem ? offsetItem.Value : 0;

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
            CustomAudioPath = string.IsNullOrWhiteSpace(_customAudioPath) ? null : _customAudioPath,
            PrePrayerMinutes = AppSettings.NormalizePrePrayerMinutes(prePrayer),
            EndingSoonMinutes = AppSettings.NormalizeEndingSoonMinutes(endingSoon),
            NotificationDurationSeconds = AppSettings.NormalizeNotificationDurationSeconds(notificationDuration),
            Method = method,
            ManualOffsetMinutes = AppSettings.ClampManualOffset(manualOffset),
            Language = _currentLanguage,
            AutoStart = AutoStartCheckBox.IsChecked == true,
            AutoUpdateEnabled = AutoUpdateCheckBox.IsChecked == true,
            UpdateFeedUrl = string.IsNullOrWhiteSpace(UpdateFeedTextBox.Text) ? null : UpdateFeedTextBox.Text.Trim()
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
        _audioPlayer.PlaybackStateChanged -= OnAudioPlaybackStateChanged;
        _windowCts.Cancel();
        _windowCts.Dispose();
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
