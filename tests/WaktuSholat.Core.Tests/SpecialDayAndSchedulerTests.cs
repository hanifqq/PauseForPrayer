using System;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class SpecialDayAndSchedulerTests
{
    private static DailyPrayerSchedule CreateSchedule(DateTime date, HijriDateInfo? hijri = null) => new()
    {
        Date = date.Date,
        Imsak = new TimeSpan(3, 56, 0),
        Subuh = new TimeSpan(4, 6, 0),
        Syuruq = new TimeSpan(5, 25, 0),
        Dhuha = new TimeSpan(5, 53, 0),
        Dzuhur = new TimeSpan(11, 45, 0),
        Ashar = new TimeSpan(15, 10, 0),
        Maghrib = new TimeSpan(17, 58, 0),
        Isya = new TimeSpan(19, 13, 0),
        HijriDate = hijri ?? HijriDateFormatter.FromGregorian(date),
        Source = ScheduleSource.KemenagApi,
        FromCache = true
    };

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

    [Fact]
    public void SpecialDayResolver_ResolvesFridayLabelOnlyWhenFridayModeEnabled()
    {
        var friday = new DateTime(2026, 12, 4);
        var thursday = new DateTime(2026, 12, 3);
        var settings = AppSettings.CreateDefault();

        Assert.True(SpecialDayResolver.IsFridayPrayer(friday, settings));
        Assert.Equal("Salat Jumat", SpecialDayResolver.ResolvePrayerLabel(PrayerName.Dzuhur, friday, null, settings, "id"));
        Assert.Equal("Jumuah Prayer", SpecialDayResolver.ResolvePrayerLabel(PrayerName.Dzuhur, friday, null, settings, "en"));
        Assert.Equal("Zuhur", SpecialDayResolver.ResolvePrayerLabel(PrayerName.Dzuhur, thursday, null, settings, "id"));

        settings.FridayModeEnabled = false;
        Assert.False(SpecialDayResolver.IsFridayPrayer(friday, settings));
        Assert.Equal("Zuhur", SpecialDayResolver.ResolvePrayerLabel(PrayerName.Dzuhur, friday, null, settings, "id"));
    }

    [Fact]
    public void SpecialDayResolver_DetectsEidDatesAndRespectsHijriCorrection()
    {
        DateTime syawal1Gregorian = FindGregorianDateForHijri(2026, 10, 1);
        DateTime zulhijah10Gregorian = FindGregorianDateForHijri(2026, 12, 10);
        var settings = AppSettings.CreateDefault();

        HijriDateInfo eidFitrHijri = SpecialDayResolver.ResolveEffectiveHijriDate(syawal1Gregorian, null, 0);
        Assert.Equal(EidPrayerType.Idulfitri, SpecialDayResolver.ResolveEidPrayer(eidFitrHijri));
        Assert.Equal("Salat Idulfitri", SpecialDayResolver.ResolvePrayerLabel(PrayerName.Dhuha, syawal1Gregorian, eidFitrHijri, settings, "id"));

        HijriDateInfo eidAdhaHijri = SpecialDayResolver.ResolveEffectiveHijriDate(zulhijah10Gregorian, null, 0);
        Assert.Equal(EidPrayerType.Iduladha, SpecialDayResolver.ResolveEidPrayer(eidAdhaHijri));
        Assert.Equal("Eid al-Adha Prayer", SpecialDayResolver.ResolvePrayerLabel(PrayerName.Dhuha, zulhijah10Gregorian, eidAdhaHijri, settings, "en"));

        // Shifting local Hijri date by +1 day moves 1 Syawal onto the prior Gregorian day.
        DateTime dayBeforeSyawal = syawal1Gregorian.AddDays(-1);
        HijriDateInfo shiftedIn = SpecialDayResolver.ResolveEffectiveHijriDate(dayBeforeSyawal, null, 1);
        Assert.Equal(EidPrayerType.Idulfitri, SpecialDayResolver.ResolveEidPrayer(shiftedIn));

        HijriDateInfo shiftedOut = SpecialDayResolver.ResolveEffectiveHijriDate(syawal1Gregorian, null, 1);
        Assert.Equal(EidPrayerType.None, SpecialDayResolver.ResolveEidPrayer(shiftedOut));
        Assert.Equal("Duha", SpecialDayResolver.ResolvePrayerLabel(PrayerName.Dhuha, syawal1Gregorian, shiftedOut, settings, "id"));
    }

    [Fact]
    public void Countdown_IncludesDhuhaAsTargetOnEidMorningOnlyWhenEnabled()
    {
        DateTime eidDate = FindGregorianDateForHijri(2026, 10, 1);
        var today = CreateSchedule(eidDate);
        var tomorrow = CreateSchedule(eidDate.AddDays(1));
        DateTime betweenSyuruqAndDhuha = eidDate.Add(new TimeSpan(5, 35, 0));

        var normalSnapshot = CountdownStateMachine.Evaluate(betweenSyuruqAndDhuha, today, tomorrow, includeDhuhaAsCountdownTarget: false);
        Assert.Equal(PrayerName.Dzuhur, normalSnapshot.TargetPrayer);

        var eidSnapshot = CountdownStateMachine.Evaluate(betweenSyuruqAndDhuha, today, tomorrow, includeDhuhaAsCountdownTarget: true);
        Assert.Equal(PrayerName.Dhuha, eidSnapshot.TargetPrayer);
    }

    [Fact]
    public void NotificationScheduler_UsesFridayPrePrayerLeadAndSchedulesEidOnDuha()
    {
        var friday = new DateTime(2026, 12, 4);
        var todayFriday = CreateSchedule(friday, new HijriDateInfo { Day = 24, Month = 6, Year = 1448 });
        var settings = AppSettings.CreateDefault();
        settings.PrePrayerMinutes = 10;
        settings.EndingSoonMinutes = 0;
        settings.FridayModeEnabled = true;
        settings.FridayPrePrayerMinutes = 30;

        var scheduler = new NotificationScheduler();

        // Dzuhur on Friday is 11:45 -> 30m pre-prayer fires at 11:15.
        var fridayPre = scheduler.EvaluateTick(friday.Add(new TimeSpan(11, 15, 10)), todayFriday, settings);
        var fridayEv = Assert.Single(fridayPre);
        Assert.Equal(PrayerName.Dzuhur, fridayEv.Prayer);
        Assert.Equal(AlertType.PrePrayer, fridayEv.AlertType);

        // Non-Eid date does not trigger Dhuha notifications.
        Assert.Empty(scheduler.EvaluateTick(friday.Add(todayFriday.Dhuha).AddSeconds(5), todayFriday, settings));

        // Eid day (1 Syawal via +1 Hijri offset on day before) triggers pre-prayer and exact-time for Dhuha.
        DateTime eidShiftedDay = FindGregorianDateForHijri(2026, 10, 1).AddDays(-1);
        var eidSchedule = CreateSchedule(eidShiftedDay);
        settings.HijriOffsetDays = 1;

        var eidPre = scheduler.EvaluateTick(eidShiftedDay.Add(eidSchedule.Dhuha).AddMinutes(-10).AddSeconds(10), eidSchedule, settings);
        var eidPreEv = Assert.Single(eidPre);
        Assert.Equal(PrayerName.Dhuha, eidPreEv.Prayer);
        Assert.Equal(AlertType.PrePrayer, eidPreEv.AlertType);

        var eidExact = scheduler.EvaluateTick(eidShiftedDay.Add(eidSchedule.Dhuha).AddSeconds(10), eidSchedule, settings);
        var eidExactEv = Assert.Single(eidExact);
        Assert.Equal(PrayerName.Dhuha, eidExactEv.Prayer);
        Assert.Equal(AlertType.ExactTime, eidExactEv.AlertType);
    }
}
