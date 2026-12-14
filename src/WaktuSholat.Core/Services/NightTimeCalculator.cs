using System;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Services;

public sealed class NightTimes
{
    public NightTimes(
        DateTime maghribAt,
        DateTime nextSubuhAt,
        DateTime islamicMidnight,
        DateTime tahajudStart)
    {
        MaghribAt = maghribAt;
        NextSubuhAt = nextSubuhAt;
        IslamicMidnight = islamicMidnight;
        TahajudStart = tahajudStart;
    }

    public DateTime MaghribAt { get; }
    public DateTime NextSubuhAt { get; }
    public DateTime IslamicMidnight { get; }
    public DateTime TahajudStart { get; }
}

public static class NightTimeCalculator
{
    public static NightTimes Calculate(DailyPrayerSchedule today, DailyPrayerSchedule? tomorrow = null)
    {
        if (today is null)
        {
            throw new ArgumentNullException(nameof(today));
        }

        DateTime todayDate = today.Date.Date;
        DateTime maghribAt = todayDate.Add(today.Maghrib);

        DateTime tomorrowDate = tomorrow is not null && tomorrow.Date.Date > todayDate
            ? tomorrow.Date.Date
            : todayDate.AddDays(1);
        TimeSpan nextSubuh = tomorrow is not null ? tomorrow.Subuh : today.Subuh;
        DateTime nextSubuhAt = tomorrowDate.Add(nextSubuh);
        if (nextSubuhAt <= maghribAt)
        {
            nextSubuhAt = nextSubuhAt.AddDays(1);
        }

        return CalculateWindow(maghribAt, nextSubuhAt);
    }

    public static NightTimes CalculatePreviousNight(DailyPrayerSchedule today, DailyPrayerSchedule? yesterday = null)
    {
        if (today is null)
        {
            throw new ArgumentNullException(nameof(today));
        }

        DateTime todayDate = today.Date.Date;
        DateTime todaySubuhAt = todayDate.Add(today.Subuh);

        DateTime yesterdayDate = yesterday is not null && yesterday.Date.Date < todayDate
            ? yesterday.Date.Date
            : todayDate.AddDays(-1);
        TimeSpan previousMaghrib = yesterday is not null ? yesterday.Maghrib : today.Maghrib;
        DateTime previousMaghribAt = yesterdayDate.Add(previousMaghrib);
        if (previousMaghribAt >= todaySubuhAt)
        {
            previousMaghribAt = previousMaghribAt.AddDays(-1);
        }

        return CalculateWindow(previousMaghribAt, todaySubuhAt);
    }

    public static NightTimes CalculateWindow(DateTime maghribAt, DateTime nextSubuhAt)
    {
        if (nextSubuhAt <= maghribAt)
        {
            nextSubuhAt = maghribAt.AddHours(12);
        }

        TimeSpan nightDuration = nextSubuhAt - maghribAt;
        DateTime islamicMidnight = RoundToNearestMinute(maghribAt.AddTicks(nightDuration.Ticks / 2));
        DateTime tahajudStart = RoundToNearestMinute(nextSubuhAt.AddTicks(-(nightDuration.Ticks / 3)));
        return new NightTimes(maghribAt, nextSubuhAt, islamicMidnight, tahajudStart);
    }

    public static TimeSpan ResolveDisplayTime(
        PrayerName prayer,
        DailyPrayerSchedule schedule,
        DailyPrayerSchedule? nextDaySchedule = null)
    {
        if (schedule is null)
        {
            throw new ArgumentNullException(nameof(schedule));
        }

        if (prayer == PrayerName.Midnight)
        {
            return Calculate(schedule, nextDaySchedule).IslamicMidnight.TimeOfDay;
        }

        if (prayer == PrayerName.Tahajud)
        {
            return Calculate(schedule, nextDaySchedule).TahajudStart.TimeOfDay;
        }

        return schedule.GetTime(prayer);
    }

    private static DateTime RoundToNearestMinute(DateTime dt)
    {
        long remainder = dt.Ticks % TimeSpan.TicksPerMinute;
        long halfMinute = TimeSpan.TicksPerMinute / 2;
        long baseTicks = dt.Ticks - remainder;
        return new DateTime(remainder >= halfMinute ? baseTicks + TimeSpan.TicksPerMinute : baseTicks, dt.Kind);
    }
}
