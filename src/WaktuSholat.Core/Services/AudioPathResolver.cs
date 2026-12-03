using System;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Services;

public enum AudioPlaybackTarget
{
    None,
    BuiltInChime,
    CustomFile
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
}
