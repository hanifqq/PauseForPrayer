using System;
using Microsoft.Win32;

namespace WaktuSholat.App.Services;

public sealed class WindowsThemeService : IDisposable
{
    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";
    private const string SystemUsesLightThemeValue = "SystemUsesLightTheme";

    private bool _disposed;

    public WindowsThemeService()
    {
        RefreshValues(raiseEvent: false);
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public bool IsLightTheme { get; private set; }

    public bool IsLightTaskbar { get; private set; }

    public event EventHandler? ThemeChanged;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            RefreshValues(raiseEvent: true);
        }
    }

    private void RefreshValues(bool raiseEvent)
    {
        (bool lightApp, bool lightTaskbar) = ReadThemeSettings();
        bool changed = lightApp != IsLightTheme || lightTaskbar != IsLightTaskbar;

        IsLightTheme = lightApp;
        IsLightTaskbar = lightTaskbar;

        if (raiseEvent && changed)
        {
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static (bool IsLightApp, bool IsLightTaskbar) ReadThemeSettings()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath, writable: false);
            if (key is null)
            {
                return (true, false);
            }

            bool lightApp = ReadDwordFlag(key, AppsUseLightThemeValue, defaultValue: true);
            // Windows defaults taskbar to dark when SystemUsesLightTheme is absent.
            bool lightTaskbar = ReadDwordFlag(key, SystemUsesLightThemeValue, defaultValue: false);
            return (lightApp, lightTaskbar);
        }
        catch
        {
            return (true, false);
        }
    }

    private static bool ReadDwordFlag(RegistryKey key, string valueName, bool defaultValue)
    {
        object? raw = key.GetValue(valueName);
        if (raw is int intValue)
        {
            return intValue != 0;
        }

        return defaultValue;
    }
}
