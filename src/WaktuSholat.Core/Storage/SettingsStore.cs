using System;
using System.IO;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Storage;

public sealed class SettingsStore
{
    private const string SettingsFileName = "settings.json";
    private readonly string _settingsFilePath;

    public SettingsStore(string? directoryPath = null)
    {
        string baseDirectory = string.IsNullOrWhiteSpace(directoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WaktuSholat")
            : directoryPath!;

        _settingsFilePath = Path.Combine(baseDirectory, SettingsFileName);
    }

    public AppSettings Load()
    {
        if (!AtomicJsonFile.TryRead<AppSettings>(_settingsFilePath, out AppSettings? loaded) || loaded is null)
        {
            return AppSettings.CreateDefault();
        }

        return Normalize(loaded);
    }

    public void Save(AppSettings settings)
    {
        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        AppSettings normalized = Normalize(Clone(settings));
        AtomicJsonFile.Write(_settingsFilePath, normalized);
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        settings.Location ??= LocationInfo.JakartaDefault();
        settings.Location.Name ??= "";
        settings.Location.Province ??= "";
        if (string.IsNullOrWhiteSpace(settings.Location.CountryCode))
        {
            settings.Location.CountryCode = "ID";
        }

        if (string.IsNullOrWhiteSpace(settings.Language))
        {
            settings.Language = "id";
        }

        if (!Enum.IsDefined(typeof(CalculationMethod), settings.Method))
        {
            settings.Method = CalculationMethod.KemenagRI;
        }

        settings.PrePrayerMinutes = AppSettings.NormalizePrePrayerMinutes(settings.PrePrayerMinutes);
        settings.EndingSoonMinutes = AppSettings.NormalizeEndingSoonMinutes(settings.EndingSoonMinutes);
        settings.NotificationDurationSeconds = AppSettings.NormalizeNotificationDurationSeconds(settings.NotificationDurationSeconds);
        settings.ManualOffsetMinutes = AppSettings.ClampManualOffset(settings.ManualOffsetMinutes);
        settings.UpdateFeedUrl = string.IsNullOrWhiteSpace(settings.UpdateFeedUrl)
            ? null
            : settings.UpdateFeedUrl!.Trim();
        return settings;
    }

    private static AppSettings Clone(AppSettings source)
    {
        LocationInfo loc = source.Location ?? LocationInfo.JakartaDefault();
        return new AppSettings
        {
            Location = new LocationInfo
            {
                Name = loc.Name,
                Province = loc.Province,
                CountryCode = loc.CountryCode,
                CityId = loc.CityId,
                Latitude = loc.Latitude,
                Longitude = loc.Longitude,
                UtcOffsetMinutes = loc.UtcOffsetMinutes,
                IsIndonesia = loc.IsIndonesia,
                IsLocationConfirmed = loc.IsLocationConfirmed
            },
            SilentMode = source.SilentMode,
            CustomAudioPath = source.CustomAudioPath,
            PrePrayerMinutes = source.PrePrayerMinutes,
            EndingSoonMinutes = source.EndingSoonMinutes,
            NotificationDurationSeconds = source.NotificationDurationSeconds,
            Method = source.Method,
            ManualOffsetMinutes = source.ManualOffsetMinutes,
            Language = source.Language,
            AutoStart = source.AutoStart,
            AutoUpdateEnabled = source.AutoUpdateEnabled,
            UpdateFeedUrl = source.UpdateFeedUrl
        };
    }
}
