using System;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Localization;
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
        Assert.Equal(BuiltInChimeKind.SpecialDay, missingFiles.BuiltInChime);
    }

    [Fact]
    public void ResolvePlan_SelectsDistinctBuiltInChimePerPhaseAndSpecialDays()
    {
        var settings = AppSettings.CreateDefault();
        settings.SilentMode = false;

        var thursday = new DateTime(2026, 12, 3);
        var friday = new DateTime(2026, 12, 4);
        var eidFitrHijri = new HijriDateInfo { Day = 1, Month = 10, Year = 1448 };
        var eidAdhaHijri = new HijriDateInfo { Day = 10, Month = 12, Year = 1448 };

        var pre = AudioPathResolver.ResolvePlan(settings, false, AlertType.PrePrayer, PrayerName.Ashar, thursday, _ => false);
        var exact = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Ashar, thursday, _ => false);
        var ending = AudioPathResolver.ResolvePlan(settings, false, AlertType.EndingSoon, PrayerName.Ashar, thursday, _ => false);
        var fridayExact = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dzuhur, friday, _ => false);
        var fridayPre = AudioPathResolver.ResolvePlan(settings, false, AlertType.PrePrayer, PrayerName.Dzuhur, friday, _ => false);
        var eidFitrExact = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dhuha, thursday, _ => false, eidFitrHijri);
        var eidAdhaExact = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dhuha, thursday, _ => false, eidAdhaHijri);
        var eidPre = AudioPathResolver.ResolvePlan(settings, false, AlertType.PrePrayer, PrayerName.Dhuha, thursday, _ => false, eidFitrHijri);
        var regularDhuha = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dhuha, thursday, _ => false, new HijriDateInfo { Day = 2, Month = 10, Year = 1448 });

        Assert.Equal(BuiltInChimeKind.PrePrayer, pre.BuiltInChime);
        Assert.Equal(BuiltInChimeKind.ExactTime, exact.BuiltInChime);
        Assert.Equal(BuiltInChimeKind.EndingSoon, ending.BuiltInChime);
        Assert.Equal(BuiltInChimeKind.SpecialDay, fridayExact.BuiltInChime);
        Assert.Equal(BuiltInChimeKind.PrePrayer, fridayPre.BuiltInChime);
        Assert.Equal(BuiltInChimeKind.SpecialDay, eidFitrExact.BuiltInChime);
        Assert.Equal(BuiltInChimeKind.SpecialDay, eidAdhaExact.BuiltInChime);
        Assert.Equal(BuiltInChimeKind.PrePrayer, eidPre.BuiltInChime);
        Assert.Equal(BuiltInChimeKind.ExactTime, regularDhuha.BuiltInChime);
    }

    [Fact]
    public void ResolvePlan_SpecialDayPrecedenceUsesFridayAudioThenExactTimeThenBuiltIn()
    {
        var friday = new DateTime(2026, 12, 4);
        var thursday = new DateTime(2026, 12, 3);
        DateTime syawal1 = FindGregorianDateForHijri(2026, 10, 1);

        var settings = AppSettings.CreateDefault();
        settings.SilentMode = false;
        settings.ExactTimeAudio = new AudioSlotSettings { FilePath = @"C:\audio\azan.mp3", VolumePercent = 90 };
        settings.FridayAudioPath = @"C:\audio\special.mp3";

        var eidWithSpecial = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dhuha, syawal1, _ => true);
        Assert.Equal(AudioPlaybackTarget.CustomFile, eidWithSpecial.Target);
        Assert.Equal(@"C:\audio\special.mp3", eidWithSpecial.FilePath);
        Assert.Equal(BuiltInChimeKind.SpecialDay, eidWithSpecial.BuiltInChime);

        settings.FridayAudioPath = null;
        var fridayFallbackToExact = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dzuhur, friday, _ => true);
        Assert.Equal(AudioPlaybackTarget.CustomFile, fridayFallbackToExact.Target);
        Assert.Equal(@"C:\audio\azan.mp3", fridayFallbackToExact.FilePath);
        Assert.Equal(BuiltInChimeKind.SpecialDay, fridayFallbackToExact.BuiltInChime);

        var eidFallbackToExact = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dhuha, syawal1, _ => true);
        Assert.Equal(AudioPlaybackTarget.CustomFile, eidFallbackToExact.Target);
        Assert.Equal(@"C:\audio\azan.mp3", eidFallbackToExact.FilePath);
        Assert.Equal(BuiltInChimeKind.SpecialDay, eidFallbackToExact.BuiltInChime);

        // Shifting Hijri date by +1 moves 1 Syawal to the preceding Gregorian day.
        settings.HijriOffsetDays = 1;
        settings.ExactTimeAudio.FilePath = null;
        var shiftedEid = AudioPathResolver.ResolvePlan(settings, false, AlertType.ExactTime, PrayerName.Dhuha, syawal1.AddDays(-1), _ => false);
        Assert.Equal(AudioPlaybackTarget.BuiltInChime, shiftedEid.Target);
        Assert.Equal(BuiltInChimeKind.SpecialDay, shiftedEid.BuiltInChime);

        var nonSpecialFridayDisabled = AppSettings.CreateDefault();
        nonSpecialFridayDisabled.SilentMode = false;
        nonSpecialFridayDisabled.FridayModeEnabled = false;
        var regularDzuhurOnFriday = AudioPathResolver.ResolvePlan(nonSpecialFridayDisabled, false, AlertType.ExactTime, PrayerName.Dzuhur, friday, _ => false);
        Assert.Equal(BuiltInChimeKind.ExactTime, regularDzuhurOnFriday.BuiltInChime);

        var thursdayRegular = AudioPathResolver.ResolvePlan(nonSpecialFridayDisabled, false, AlertType.ExactTime, PrayerName.Ashar, thursday, _ => false);
        Assert.Equal(BuiltInChimeKind.ExactTime, thursdayRegular.BuiltInChime);
    }

    [Fact]
    public void Strings_ContainLocalizedChimeAndPreviewKeysWithoutEmDashes()
    {
        string[] keys =
        {
            "SettingsPrePrayerAudioDefault",
            "SettingsExactTimeAudioDefault",
            "SettingsEndingSoonAudioDefault",
            "SettingsFridayAudioLabel",
            "SettingsFridayAudioDefault",
            "SettingsFridayAudioFollowsExact",
            "SettingsPhaseSpecialDay"
        };

        foreach (string key in keys)
        {
            string id = Strings.Get(key, "id");
            string en = Strings.Get(key, "en");
            Assert.NotEqual(key, id);
            Assert.NotEqual(key, en);
            Assert.DoesNotContain("\u2014", id);
            Assert.DoesNotContain("\u2014", en);
        }
    }

    private static DateTime FindGregorianDateForHijri(int startYear, int hijriMonth, int hijriDay)
    {
        var cursor = new DateTime(startYear, 1, 1);
        for (int i = 0; i < 420; i++)
        {
            var date = cursor.AddDays(i);
            var h = HijriDateFormatter.FromGregorian(date);
            if (h.Month == hijriMonth && h.Day == hijriDay)
            {
                return date;
            }
        }

        throw new InvalidOperationException($"Could not locate Hijri date {hijriDay}/{hijriMonth} in {startYear}.");
    }
}
