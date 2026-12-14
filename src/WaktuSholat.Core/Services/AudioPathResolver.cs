using System;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Services;

public enum AudioPlaybackTarget
{
    None,
    BuiltInChime,
    CustomFile
}

public enum BuiltInChimeKind
{
    PrePrayer,
    ExactTime,
    EndingSoon,
    SpecialDay
}

public sealed class AudioPlaybackPlan
{
    public AudioPlaybackPlan(
        AudioPlaybackTarget target,
        string? filePath,
        int volumePercent,
        BuiltInChimeKind builtInChime = BuiltInChimeKind.ExactTime)
    {
        Target = target;
        FilePath = filePath;
        VolumePercent = AudioSlotSettings.ClampVolume(volumePercent);
        BuiltInChime = builtInChime;
    }

    public AudioPlaybackTarget Target { get; }
    public string? FilePath { get; }
    public int VolumePercent { get; }
    public BuiltInChimeKind BuiltInChime { get; }
}

public static class AudioPathResolver
{
    public static bool IsSpecialDayExactAlert(
        AlertType alertType,
        PrayerName prayer,
        DateTime date,
        AppSettings? settings,
        HijriDateInfo? scheduleHijri = null)
    {
        if (alertType != AlertType.ExactTime || settings is null)
        {
            return false;
        }

        if (prayer == PrayerName.Dzuhur && SpecialDayResolver.IsFridayPrayer(date, settings))
        {
            return true;
        }

        if (prayer == PrayerName.Dhuha)
        {
            HijriDateInfo effectiveHijri = SpecialDayResolver.ResolveEffectiveHijriDate(
                date,
                scheduleHijri,
                settings.HijriOffsetDays);
            return SpecialDayResolver.ResolveEidPrayer(effectiveHijri) != EidPrayerType.None;
        }

        return false;
    }

    public static AudioPlaybackTarget Resolve(
        bool silentMode,
        bool forceSilent,
        AlertType alertType,
        string? customAudioPath,
        Func<string, bool> fileExists)
    {
        if (fileExists is null)
        {
            throw new ArgumentNullException(nameof(fileExists));
        }

        if (silentMode || forceSilent)
        {
            return AudioPlaybackTarget.None;
        }

        if (alertType == AlertType.PrePrayer || alertType == AlertType.EndingSoon)
        {
            return AudioPlaybackTarget.BuiltInChime;
        }

        if (alertType == AlertType.ExactTime &&
            !string.IsNullOrWhiteSpace(customAudioPath) &&
            fileExists(customAudioPath!))
        {
            return AudioPlaybackTarget.CustomFile;
        }

        return AudioPlaybackTarget.BuiltInChime;
    }

    public static AudioPlaybackPlan ResolvePlan(
        AppSettings settings,
        bool forceSilent,
        AlertType alertType,
        PrayerName prayer,
        DateTime date,
        Func<string, bool> fileExists,
        HijriDateInfo? scheduleHijri = null)
    {
        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        if (fileExists is null)
        {
            throw new ArgumentNullException(nameof(fileExists));
        }

        bool isSpecialDayExact = IsSpecialDayExactAlert(alertType, prayer, date, settings, scheduleHijri);
        BuiltInChimeKind builtInChime = alertType switch
        {
            AlertType.PrePrayer => BuiltInChimeKind.PrePrayer,
            AlertType.EndingSoon => BuiltInChimeKind.EndingSoon,
            _ => isSpecialDayExact ? BuiltInChimeKind.SpecialDay : BuiltInChimeKind.ExactTime
        };

        if (settings.SilentMode || forceSilent)
        {
            return new AudioPlaybackPlan(AudioPlaybackTarget.None, null, 0, builtInChime);
        }

        AudioSlotSettings slot = alertType switch
        {
            AlertType.PrePrayer => settings.PrePrayerAudio ?? new AudioSlotSettings { VolumePercent = 80 },
            AlertType.EndingSoon => settings.EndingSoonAudio ?? new AudioSlotSettings { VolumePercent = 80 },
            _ => settings.ExactTimeAudio ?? new AudioSlotSettings { VolumePercent = 100 }
        };

        int volume = AudioSlotSettings.ClampVolume(slot.VolumePercent);
        if (volume <= 0)
        {
            return new AudioPlaybackPlan(AudioPlaybackTarget.None, null, 0, builtInChime);
        }

        if (isSpecialDayExact
            && !string.IsNullOrWhiteSpace(settings.FridayAudioPath)
            && fileExists(settings.FridayAudioPath!.Trim()))
        {
            return new AudioPlaybackPlan(AudioPlaybackTarget.CustomFile, settings.FridayAudioPath!.Trim(), volume, builtInChime);
        }

        string? slotPath = slot.FilePath;
        if (alertType == AlertType.ExactTime && string.IsNullOrWhiteSpace(slotPath))
        {
            slotPath = settings.CustomAudioPath;
        }

        if (!string.IsNullOrWhiteSpace(slotPath) && fileExists(slotPath!.Trim()))
        {
            return new AudioPlaybackPlan(AudioPlaybackTarget.CustomFile, slotPath!.Trim(), volume, builtInChime);
        }

        return new AudioPlaybackPlan(AudioPlaybackTarget.BuiltInChime, null, volume, builtInChime);
    }
}
