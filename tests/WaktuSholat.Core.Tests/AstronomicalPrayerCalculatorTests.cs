using System;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Models;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class AstronomicalPrayerCalculatorTests
{
    [Fact]
    public void CalculateDay_JakartaKemenagDec2_MatchesOfficialWithinThreeMinutes()
    {
        var date = new DateTime(2026, 12, 2);
        var jakarta = LocationInfo.JakartaDefault();

        var schedule = AstronomicalPrayerCalculator.CalculateDay(date, jakarta, CalculationMethod.KemenagRI);

        Assert.Equal(ScheduleSource.OfflineHisab, schedule.Source);
        Assert.False(schedule.FromCache);
        Assert.Equal(date.Date, schedule.Date.Date);
        Assert.NotNull(schedule.HijriDate);

        AssertWithinMinutes(new TimeSpan(4, 6, 0), schedule.Subuh, 3);
        AssertWithinMinutes(new TimeSpan(5, 25, 0), schedule.Syuruq, 3);
        AssertWithinMinutes(new TimeSpan(11, 45, 0), schedule.Dzuhur, 3);
        AssertWithinMinutes(new TimeSpan(15, 10, 0), schedule.Ashar, 3);
        AssertWithinMinutes(new TimeSpan(17, 58, 0), schedule.Maghrib, 3);
        AssertWithinMinutes(new TimeSpan(19, 13, 0), schedule.Isya, 3);

        Assert.Equal(schedule.Subuh - TimeSpan.FromMinutes(10), schedule.Imsak);
        Assert.True(schedule.Dhuha > schedule.Syuruq && schedule.Dhuha < schedule.Dzuhur);
    }

    [Fact]
    public void CalculateDay_MuhammadiyahTarjih2021_HasLaterSubuhThanKemenag()
    {
        var date = new DateTime(2026, 12, 2);
        var jakarta = LocationInfo.JakartaDefault();

        var kemenag = AstronomicalPrayerCalculator.CalculateDay(date, jakarta, CalculationMethod.KemenagRI);
        var muh = AstronomicalPrayerCalculator.CalculateDay(date, jakarta, CalculationMethod.Muhammadiyah);

        double diffMinutes = (muh.Subuh - kemenag.Subuh).TotalMinutes;
        Assert.InRange(diffMinutes, 5, 11);
    }

    [Fact]
    public void CalculateDay_AppliesManualOffsetToObligatoryPrayersAndImsak()
    {
        var date = new DateTime(2026, 12, 2);
        var jakarta = LocationInfo.JakartaDefault();

        var baseline = AstronomicalPrayerCalculator.CalculateDay(date, jakarta, CalculationMethod.KemenagRI, 0);
        var shifted = AstronomicalPrayerCalculator.CalculateDay(date, jakarta, CalculationMethod.KemenagRI, 3);

        var threeMinutes = TimeSpan.FromMinutes(3);
        Assert.Equal(baseline.Imsak + threeMinutes, shifted.Imsak);
        Assert.Equal(baseline.Subuh + threeMinutes, shifted.Subuh);
        Assert.Equal(baseline.Dzuhur + threeMinutes, shifted.Dzuhur);
        Assert.Equal(baseline.Ashar + threeMinutes, shifted.Ashar);
        Assert.Equal(baseline.Maghrib + threeMinutes, shifted.Maghrib);
        Assert.Equal(baseline.Isya + threeMinutes, shifted.Isya);

        Assert.Equal(baseline.Syuruq, shifted.Syuruq);
        Assert.Equal(baseline.Dhuha, shifted.Dhuha);
    }

    [Theory]
    [InlineData(CalculationMethod.KemenagRI)]
    [InlineData(CalculationMethod.Muhammadiyah)]
    [InlineData(CalculationMethod.MWL)]
    [InlineData(CalculationMethod.UmmAlQura)]
    [InlineData(CalculationMethod.ISNA)]
    public void CalculateDay_AllMethodsProduceValidOrderedTimes(CalculationMethod method)
    {
        var date = new DateTime(2026, 12, 2);
        var jakarta = LocationInfo.JakartaDefault();

        var s = AstronomicalPrayerCalculator.CalculateDay(date, jakarta, method);

        Assert.True(s.Imsak < s.Subuh);
        Assert.True(s.Subuh < s.Syuruq);
        Assert.True(s.Syuruq < s.Dhuha);
        Assert.True(s.Dhuha < s.Dzuhur);
        Assert.True(s.Dzuhur < s.Ashar);
        Assert.True(s.Ashar < s.Maghrib);
        Assert.True(s.Maghrib < s.Isya);
    }

    [Fact]
    public void CalculateMonth_ReturnsAllDaysOfMonthIncludingLeapYearFeb()
    {
        var jakarta = LocationInfo.JakartaDefault();

        var month = AstronomicalPrayerCalculator.CalculateMonth(2028, 2, jakarta, CalculationMethod.KemenagRI);

        Assert.Equal(29, month.Count);
        Assert.Equal(new DateTime(2028, 2, 1), month[0].Date.Date);
        Assert.Equal(new DateTime(2028, 2, 29), month[28].Date.Date);
        Assert.All(month, day => Assert.Equal(ScheduleSource.OfflineHisab, day.Source));
    }

    [Fact]
    public void CalculateDay_HighLatitudeSummerSolstice_UsesNightPortionFallback()
    {
        var london = new LocationInfo
        {
            Name = "London",
            Latitude = 51.5074,
            Longitude = -0.1278,
            UtcOffsetMinutes = 60,
            IsIndonesia = false
        };

        var s = AstronomicalPrayerCalculator.CalculateDay(new DateTime(2026, 6, 21), london, CalculationMethod.MWL);

        Assert.True(s.Imsak < s.Subuh);
        Assert.True(s.Subuh < s.Syuruq);
        Assert.True(s.Syuruq < s.Dhuha);
        Assert.True(s.Dhuha < s.Dzuhur);
        Assert.True(s.Dzuhur < s.Ashar);
        Assert.True(s.Ashar < s.Maghrib);
        Assert.True(s.Maghrib < s.Isya);
    }

    private static void AssertWithinMinutes(TimeSpan expected, TimeSpan actual, int toleranceMinutes)
    {
        double diff = Math.Abs((actual - expected).TotalMinutes);
        Assert.True(
            diff <= toleranceMinutes,
            $"Expected {expected:hh\\:mm} +/- {toleranceMinutes}m, got {actual:hh\\:mm} (diff {diff:F1}m).");
    }
}
