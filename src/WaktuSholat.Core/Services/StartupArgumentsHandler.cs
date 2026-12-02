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

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i] ?? string.Empty;
            if (string.Equals(arg, "--set-auto-ip", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(arg, "--set-city", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length)
                {
                    string cityId = (args[i + 1] ?? string.Empty).Trim();
                    LocationInfo? city = IndonesianCityCatalog.FindByCityId(cityId);
                    if (city is not null)
                    {
                        AppSettings settings = settingsStore.Load();
                        settings.Location = CloneConfirmed(city);
                        settingsStore.Save(settings);
                    }
                }

                return true;
            }
        }

        return false;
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
