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

        settings.PrePrayerAudio = NormalizeSlot(settings.PrePrayerAudio, defaultVolume: 80);
        settings.ExactTimeAudio = NormalizeSlot(settings.ExactTimeAudio, defaultVolume: 100);
        settings.EndingSoonAudio = NormalizeSlot(settings.EndingSoonAudio, defaultVolume: 80);

        if (string.IsNullOrWhiteSpace(settings.ExactTimeAudio.FilePath) &&
            !string.IsNullOrWhiteSpace(settings.CustomAudioPath))
        {
            settings.ExactTimeAudio.FilePath = settings.CustomAudioPath!.Trim();
        }

        settings.CustomAudioPath = settings.ExactTimeAudio.FilePath;
        settings.FridayAudioPath = string.IsNullOrWhiteSpace(settings.FridayAudioPath)
            ? null
            : settings.FridayAudioPath!.Trim();

        settings.PrePrayerMinutes = AppSettings.NormalizePrePrayerMinutes(settings.PrePrayerMinutes);
        settings.EndingSoonMinutes = AppSettings.NormalizeEndingSoonMinutes(settings.EndingSoonMinutes);
        settings.FridayPrePrayerMinutes = AppSettings.NormalizeFridayPrePrayerMinutes(settings.FridayPrePrayerMinutes);
        settings.HijriOffsetDays = AppSettings.ClampHijriOffset(settings.HijriOffsetDays);
        settings.NotificationDurationSeconds = AppSettings.NormalizeNotificationDurationSeconds(settings.NotificationDurationSeconds);
        settings.ManualOffsetMinutes = AppSettings.ClampManualOffset(settings.ManualOffsetMinutes);
        settings.UpdateFeedUrl = string.IsNullOrWhiteSpace(settings.UpdateFeedUrl)
            ? AppSettings.DefaultUpdateFeedUrl
            : settings.UpdateFeedUrl!.Trim();
        if (!Enum.IsDefined(typeof(ThemePack), settings.ThemePack))
        {
            settings.ThemePack = ThemePack.MadinahEmerald;
        }

        if (!Enum.IsDefined(typeof(ThemeAppearanceMode), settings.ThemeMode))
        {
            settings.ThemeMode = ThemeAppearanceMode.System;
        }

        return settings;
    }

    private static AudioSlotSettings NormalizeSlot(AudioSlotSettings? slot, int defaultVolume)
    {
        if (slot is null)
        {
            return new AudioSlotSettings { VolumePercent = defaultVolume };
        }

        return new AudioSlotSettings
        {
            FilePath = string.IsNullOrWhiteSpace(slot.FilePath) ? null : slot.FilePath!.Trim(),
            VolumePercent = AudioSlotSettings.ClampVolume(slot.VolumePercent)
        };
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
            PrePrayerAudio = (source.PrePrayerAudio ?? new AudioSlotSettings { VolumePercent = 80 }).Clone(),
            ExactTimeAudio = (source.ExactTimeAudio ?? new AudioSlotSettings { VolumePercent = 100 }).Clone(),
            EndingSoonAudio = (source.EndingSoonAudio ?? new AudioSlotSettings { VolumePercent = 80 }).Clone(),
            PrePrayerMinutes = source.PrePrayerMinutes,
            EndingSoonMinutes = source.EndingSoonMinutes,
            FridayModeEnabled = source.FridayModeEnabled,
            FridayPrePrayerMinutes = source.FridayPrePrayerMinutes,
            FridayAudioPath = source.FridayAudioPath,
            HijriOffsetDays = source.HijriOffsetDays,
            NotificationDurationSeconds = source.NotificationDurationSeconds,
            Method = source.Method,
            ManualOffsetMinutes = source.ManualOffsetMinutes,
            Language = source.Language,
            AutoStart = source.AutoStart,
            AutoUpdateEnabled = source.AutoUpdateEnabled,
            UpdateFeedUrl = source.UpdateFeedUrl,
            ThemePack = source.ThemePack,
            ThemeMode = source.ThemeMode
        };
    }
}
