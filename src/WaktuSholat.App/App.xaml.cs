using System;
using System.IO;
using System.Net.Http;
using System.Windows;
using WaktuSholat.App.Services;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Providers;
using WaktuSholat.Core.Services;
using WaktuSholat.Core.Storage;

namespace WaktuSholat.App;

public partial class App : Application
{
    private const string LightThemeSource = "Themes/LightTheme.xaml";
    private const string DarkThemeSource = "Themes/DarkTheme.xaml";

    private SingleInstanceGuard? _singleInstanceGuard;
    private WindowsThemeService? _themeService;
    private AudioPlayerService? _audioPlayer;
    private HttpClient? _httpClient;
    private TrayController? _trayController;
    private ResourceDictionary? _activeThemeDictionary;

    public App()
    {
        if (StartupArgumentsHandler.TryHandle(Environment.GetCommandLineArgs(), new SettingsStore()))
        {
            Environment.Exit(0);
        }

        // Check single-instance before WPF parses application resources so duplicate launches exit immediately.
        _singleInstanceGuard = new SingleInstanceGuard();
        if (!_singleInstanceGuard.IsPrimaryInstance)
        {
            _singleInstanceGuard.SignalPrimaryInstance();
            _singleInstanceGuard.Dispose();
            _singleInstanceGuard = null;
            Environment.Exit(0);
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (_singleInstanceGuard is null)
        {
            Shutdown(0);
            return;
        }

        _themeService = new WindowsThemeService();

        string settingsFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WaktuSholat",
            "settings.json");
        bool settingsFileExisted = File.Exists(settingsFilePath);

        var settingsStore = new SettingsStore();
        AppSettings initialSettings = settingsStore.Load();
        ApplyTheme(initialSettings.ThemePack, initialSettings.ThemeMode);

        _httpClient = new HttpClient();
        var cache = new MonthlyScheduleCache();
        var myQuran = new MyQuranClient(_httpClient);
        var aladhan = new AladhanClient(_httpClient);
        var scheduleService = new PrayerScheduleService(cache, myQuran, aladhan);
        var ipLocationClient = new IpLocationClient(_httpClient);
        var updateService = new AppUpdateService(_httpClient);

        _audioPlayer = new AudioPlayerService(Dispatcher);
        _trayController = new TrayController(
            Dispatcher,
            initialSettings,
            settingsFileExisted,
            settingsStore,
            scheduleService,
            ipLocationClient,
            updateService,
            _audioPlayer,
            _themeService,
            ApplyTheme,
            () => Shutdown(0));

        _singleInstanceGuard.SecondaryLaunchRequested += OnSecondaryLaunchRequested;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_singleInstanceGuard is not null)
        {
            _singleInstanceGuard.SecondaryLaunchRequested -= OnSecondaryLaunchRequested;
        }

        _trayController?.Dispose();
        _trayController = null;

        _audioPlayer?.Dispose();
        _audioPlayer = null;

        _themeService?.Dispose();
        _themeService = null;

        _httpClient?.Dispose();
        _httpClient = null;

        _singleInstanceGuard?.Dispose();
        _singleInstanceGuard = null;

        base.OnExit(e);
    }

    private void OnSecondaryLaunchRequested(object? sender, EventArgs e)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() => _trayController?.ShowPopup()));
    }

    private void ApplyTheme(ThemePack pack, ThemeAppearanceMode mode)
    {
        bool isLight = ThemeCatalog.ResolveIsLight(mode, _themeService?.IsLightTheme ?? true);
        ThemePalette palette = ThemeCatalog.GetPalette(pack, isLight);
        ResourceDictionary nextDictionary = ThemeResourceBuilder.BuildDictionary(palette);

        var merged = Resources.MergedDictionaries;
        if (_activeThemeDictionary is not null)
        {
            merged.Remove(_activeThemeDictionary);
        }
        else if (merged.Count > 1)
        {
            // Remove the initial App.xaml theme dictionary on the first runtime theme swap.
            merged.RemoveAt(1);
        }

        merged.Add(nextDictionary);
        _activeThemeDictionary = nextDictionary;
    }
}
