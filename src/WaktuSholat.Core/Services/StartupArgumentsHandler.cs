using System;
using WaktuSholat.Core.Data;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Storage;

namespace WaktuSholat.Core.Services;

public static class StartupArgumentsHandler
{
    public static bool TryHandle(string[]? args, SettingsStore settingsStore)
    {
        if (args is null || args.Length == 0)
        {
            return false;
        }

        if (settingsStore is null)
        {
            throw new ArgumentNullException(nameof(settingsStore));
        }

        bool handled = false;
        string? pendingLang = null;
        string? pendingCityKey = null;
        bool setAutoIp = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i] ?? string.Empty;
            if (string.Equals(arg, "--set-lang", StringComparison.OrdinalIgnoreCase))
            {
                handled = true;
                if (i + 1 < args.Length)
                {
                    string rawLang = (args[++i] ?? string.Empty).Trim();
                    pendingLang = rawLang.StartsWith("en", StringComparison.OrdinalIgnoreCase)
                        ? "en"
                        : "id";
                }
            }
            else if (string.Equals(arg, "--set-auto-ip", StringComparison.OrdinalIgnoreCase))
            {
                handled = true;
                setAutoIp = true;
            }
            else if (string.Equals(arg, "--set-city", StringComparison.OrdinalIgnoreCase))
            {
                handled = true;
                if (i + 1 < args.Length)
                {
                    pendingCityKey = (args[++i] ?? string.Empty).Trim();
                }
            }
        }

        if (!handled)
        {
            return false;
        }

        AppSettings settings = settingsStore.Load();
        bool modified = false;

        if (pendingLang is not null)
        {
            settings.Language = pendingLang;
            modified = true;
        }

        if (!string.IsNullOrWhiteSpace(pendingCityKey))
        {
            LocationInfo? city = LocationCatalog.FindByKey(pendingCityKey);
            if (city is not null)
            {
                settings.Location = CloneConfirmed(city);
                modified = true;
            }
        }
        else if (setAutoIp)
        {
            settings.Location.IsLocationConfirmed = false;
            modified = true;
        }

        if (modified)
        {
            settingsStore.Save(settings);
        }

        return true;
    }

    private static LocationInfo CloneConfirmed(LocationInfo city) => new()
    {
        Name = city.Name,
        Province = city.Province,
        CountryCode = string.IsNullOrWhiteSpace(city.CountryCode) ? "ID" : city.CountryCode,
        CityId = city.CityId,
        Latitude = city.Latitude,
        Longitude = city.Longitude,
        UtcOffsetMinutes = city.UtcOffsetMinutes,
        IsIndonesia = city.IsIndonesia,
        IsLocationConfirmed = true
    };
}
