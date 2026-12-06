using System;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Services;

public enum AudioPlaybackTarget
{
    None,
    BuiltInChime,
    CustomFile
}

public sealed class AudioPlaybackPlan
{
    public AudioPlaybackPlan(AudioPlaybackTarget target, string? filePath, int volumePercent)
    {
        Target = target;
        FilePath = filePath;
        VolumePercent = AudioSlotSettings.ClampVolume(volumePercent);
    }

    public AudioPlaybackTarget Target { get; }
    public string? FilePath { get; }
    public int VolumePercent { get; }
}

public static class AudioPathResolver
{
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
        Func<string, bool> fileExists)
    {
        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        if (fileExists is null)
        {
            throw new ArgumentNullException(nameof(fileExists));
        }

        if (settings.SilentMode || forceSilent)
        {
            return new AudioPlaybackPlan(AudioPlaybackTarget.None, null, 0);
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
            return new AudioPlaybackPlan(AudioPlaybackTarget.None, null, 0);
        }

        if (alertType == AlertType.ExactTime
            && prayer == PrayerName.Dzuhur
            && SpecialDayResolver.IsFridayPrayer(date, settings)
            && !string.IsNullOrWhiteSpace(settings.FridayAudioPath)
            && fileExists(settings.FridayAudioPath!.Trim()))
        {
            return new AudioPlaybackPlan(AudioPlaybackTarget.CustomFile, settings.FridayAudioPath!.Trim(), volume);
        }

        string? slotPath = slot.FilePath;
        if (alertType == AlertType.ExactTime && string.IsNullOrWhiteSpace(slotPath))
        {
            slotPath = settings.CustomAudioPath;
        }

        if (!string.IsNullOrWhiteSpace(slotPath) && fileExists(slotPath!.Trim()))
        {
            return new AudioPlaybackPlan(AudioPlaybackTarget.CustomFile, slotPath!.Trim(), volume);
        }

        return new AudioPlaybackPlan(AudioPlaybackTarget.BuiltInChime, null, volume);
    }
}
