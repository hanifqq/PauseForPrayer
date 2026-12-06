using System;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class AudioPathResolverTests
{
    [Theory]
    [InlineData(true, false, AlertType.ExactTime, true, AudioPlaybackTarget.None)]
    [InlineData(false, true, AlertType.ExactTime, true, AudioPlaybackTarget.None)]
    [InlineData(true, true, AlertType.PrePrayer, true, AudioPlaybackTarget.None)]
    [InlineData(false, false, AlertType.PrePrayer, true, AudioPlaybackTarget.BuiltInChime)]
    [InlineData(true, false, AlertType.EndingSoon, true, AudioPlaybackTarget.None)]
    [InlineData(false, true, AlertType.EndingSoon, true, AudioPlaybackTarget.None)]
    [InlineData(false, false, AlertType.EndingSoon, true, AudioPlaybackTarget.BuiltInChime)]
    [InlineData(false, false, AlertType.ExactTime, false, AudioPlaybackTarget.BuiltInChime)] // Review Focus #3
    [InlineData(false, false, AlertType.ExactTime, true, AudioPlaybackTarget.CustomFile)]
    public void Resolve_EnforcesSilenceAndSafeFallback(
        bool silent,
        bool forceSilent,
        AlertType type,
        bool exists,
        AudioPlaybackTarget expected)
    {
        AudioPlaybackTarget actual = AudioPathResolver.Resolve(
            silent,
            forceSilent,
            type,
            @"C:\missing\adzan.mp3",
            _ => exists);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_WhenCustomPathIsBlankOnExactTime_FallsBackToBuiltInChime(string? customPath)
    {
        bool probeCalled = false;

        AudioPlaybackTarget actual = AudioPathResolver.Resolve(
            silentMode: false,
            forceSilent: false,
            AlertType.ExactTime,
            customPath,
            _ =>
            {
                probeCalled = true;
                return true;
            });

        Assert.Equal(AudioPlaybackTarget.BuiltInChime, actual);
        Assert.False(probeCalled);
    }

    [Fact]
    public void Resolve_ThrowsWhenFileExistsPredicateIsNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            AudioPathResolver.Resolve(
                silentMode: false,
                forceSilent: false,
                AlertType.ExactTime,
                @"C:\audio\adzan.mp3",
                null!));
    }

    [Fact]
    public void ResolvePlan_RoutesDistinctAudioSlotsAndVolumesPerPhase()
    {
        var settings = AppSettings.CreateDefault();
        settings.SilentMode = false;
        settings.PrePrayerAudio = new AudioSlotSettings { FilePath = @"C:\audio\pre.mp3", VolumePercent = 45 };
        settings.ExactTimeAudio = new AudioSlotSettings { FilePath = @"C:\audio\azan.mp3", VolumePercent = 95 };
        settings.EndingSoonAudio = new AudioSlotSettings { FilePath = @"C:\audio\end.wav", VolumePercent = 65 };
        settings.FridayAudioPath = @"C:\audio\jumat.mp3";

        bool Exists(string p) => true;
        var thursday = new DateTime(2026, 12, 3);
        var friday = new DateTime(2026, 12, 4);

        var prePlan = AudioPathResolver.ResolvePlan(settings, false, AlertType.PrePrayer, PrayerName.Ashar, thursday, Exists);
        Assert.Equal(AudioPlaybackTarget.CustomFile, prePlan.Target);
        Assert.Equal(@"C:\audio\pre.mp3", prePlan.FilePath);
        Assert.Equal(45, prePlan.VolumePercent);

        var exactPlan = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Ashar, thursday, Exists);
        Assert.Equal(AudioPlaybackTarget.CustomFile, exactPlan.Target);
        Assert.Equal(@"C:\audio\azan.mp3", exactPlan.FilePath);
        Assert.Equal(95, exactPlan.VolumePercent);

        var endPlan = AudioPathResolver.ResolvePlan(settings, false, AlertType.EndingSoon, PrayerName.Ashar, thursday, Exists);
        Assert.Equal(AudioPlaybackTarget.CustomFile, endPlan.Target);
        Assert.Equal(@"C:\audio\end.wav", endPlan.FilePath);
        Assert.Equal(65, endPlan.VolumePercent);

        var fridayDzuhur = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dzuhur, friday, Exists);
        Assert.Equal(@"C:\audio\jumat.mp3", fridayDzuhur.FilePath);
        Assert.Equal(95, fridayDzuhur.VolumePercent);

        var thursdayDzuhur = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dzuhur, thursday, Exists);
        Assert.Equal(@"C:\audio\azan.mp3", thursdayDzuhur.FilePath);

        settings.PrePrayerAudio.VolumePercent = 0;
        var mutedPre = AudioPathResolver.ResolvePlan(settings, false, AlertType.PrePrayer, PrayerName.Ashar, thursday, Exists);
        Assert.Equal(AudioPlaybackTarget.None, mutedPre.Target);

        var missingFiles = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dzuhur, friday, _ => false);
        Assert.Equal(AudioPlaybackTarget.BuiltInChime, missingFiles.Target);
        Assert.Null(missingFiles.FilePath);
        Assert.Equal(95, missingFiles.VolumePercent);
    }
}
