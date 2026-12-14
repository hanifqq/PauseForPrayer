using System;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class NightTimeCalculatorTests
{
    private static DailyPrayerSchedule MakeSchedule(DateTime date, TimeSpan maghrib, TimeSpan subuh, TimeSpan? isya = null) => new()
    {
        Date = date.Date,
        Imsak = subuh - TimeSpan.FromMinutes(10),
        Subuh = subuh,
        Syuruq = subuh + TimeSpan.FromHours(1.2),
        Dhuha = subuh + TimeSpan.FromHours(1.6),
        Dzuhur = new TimeSpan(12, 0, 0),
        Ashar = new TimeSpan(15, 15, 0),
        Maghrib = maghrib,
        Isya = isya ?? (maghrib + TimeSpan.FromMinutes(70)),
        Source = ScheduleSource.OfflineHisab
    };

    [Fact]
    public void Calculate_ComputesIslamicMidnightAndLastThirdFromMaghribToNextSubuh()
    {
        var today = MakeSchedule(new DateTime(2026, 12, 9), new TimeSpan(18, 0, 0), new TimeSpan(4, 30, 0));
        var tomorrow = MakeSchedule(new DateTime(2026, 12, 10), new TimeSpan(18, 0, 0), new TimeSpan(4, 30, 0));

        NightTimes night = NightTimeCalculator.Calculate(today, tomorrow);

        Assert.Equal(new DateTime(2026, 12, 9, 18, 0, 0), night.MaghribAt);
        Assert.Equal(new DateTime(2026, 12, 10, 4, 30, 0), night.NextSubuhAt);
        Assert.Equal(new DateTime(2026, 12, 9, 23, 15, 0), night.IslamicMidnight);
        Assert.Equal(new DateTime(2026, 12, 10, 1, 0, 0), night.TahajudStart);
    }

    [Fact]
    public void Calculate_HandlesHighLatitudePostMidnightIsyaBoundaryCleanly()
    {
        var today = MakeSchedule(
            new DateTime(2026, 6, 20),
            new TimeSpan(21, 30, 0),
            new TimeSpan(3, 30, 0),
            new TimeSpan(22, 45, 0));
        var tomorrow = MakeSchedule(
            new DateTime(2026, 6, 21),
            new TimeSpan(21, 30, 0),
            new TimeSpan(3, 30, 0),
            new TimeSpan(22, 45, 0));

        NightTimes night = NightTimeCalculator.Calculate(today, tomorrow);

        Assert.Equal(new DateTime(2026, 6, 21, 0, 30, 0), night.IslamicMidnight);
        Assert.Equal(new DateTime(2026, 6, 21, 1, 30, 0), night.TahajudStart);
    }

    [Fact]
    public void CalculatePreviousNightAndResolveDisplayTime_UseMatchingWindow()
    {
        var dec9 = MakeSchedule(new DateTime(2026, 12, 9), new TimeSpan(18, 0, 0), new TimeSpan(4, 30, 0));
        var dec10 = MakeSchedule(new DateTime(2026, 12, 10), new TimeSpan(18, 2, 0), new TimeSpan(4, 32, 0));

        NightTimes prev = NightTimeCalculator.CalculatePreviousNight(dec10, dec9);
        Assert.Equal(new DateTime(2026, 12, 9, 23, 16, 0), prev.IslamicMidnight);
        Assert.Equal(new DateTime(2026, 12, 10, 1, 1, 0), prev.TahajudStart);

        Assert.Equal(new TimeSpan(23, 16, 0), NightTimeCalculator.ResolveDisplayTime(PrayerName.Midnight, dec9, dec10));
        Assert.Equal(new TimeSpan(1, 1, 0), NightTimeCalculator.ResolveDisplayTime(PrayerName.Tahajud, dec9, dec10));
        Assert.Equal(dec9.Isya, NightTimeCalculator.ResolveDisplayTime(PrayerName.Isya, dec9, dec10));
    }
}
