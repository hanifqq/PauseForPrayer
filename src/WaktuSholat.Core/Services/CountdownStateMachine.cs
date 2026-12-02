using System;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Services;

public sealed class CountdownSnapshot
{
    public CountdownSnapshot(
        PrayerName targetPrayer,
        DateTime targetDateTime,
        TimeSpan remaining,
        bool isTomorrowTarget,
        DailyPrayerSchedule displaySchedule)
    {
        TargetPrayer = targetPrayer;
        TargetDateTime = targetDateTime;
        Remaining = remaining;
        IsTomorrowTarget = isTomorrowTarget;
        DisplaySchedule = displaySchedule ?? throw new ArgumentNullException(nameof(displaySchedule));
    }

    public PrayerName TargetPrayer { get; }
    public DateTime TargetDateTime { get; }
    public TimeSpan Remaining { get; }
    public bool IsTomorrowTarget { get; }
    public DailyPrayerSchedule DisplaySchedule { get; }
}

public static class CountdownStateMachine
{
    // Subuh -> Syuruq marks the end of Subuh time, then skips Dhuha straight to Dzuhur.
    private static readonly PrayerName[] CountdownOrder =
    {
        PrayerName.Subuh,
        PrayerName.Syuruq,
        PrayerName.Dzuhur,
        PrayerName.Ashar,
        PrayerName.Maghrib,
        PrayerName.Isya
    };

    public static CountdownSnapshot Evaluate(DateTime now, DailyPrayerSchedule today, DailyPrayerSchedule tomorrow)
    {
        if (today is null)
        {
            throw new ArgumentNullException(nameof(today));
        }

        if (tomorrow is null)
        {
            throw new ArgumentNullException(nameof(tomorrow));
        }

        DateTime todayDate = today.Date.Date;

        foreach (PrayerName prayer in CountdownOrder)
        {
            DateTime targetDt = todayDate.Add(today.GetTime(prayer));
            if (targetDt > now)
            {
                return new CountdownSnapshot(
                    prayer,
                    targetDt,
                    targetDt - now,
                    isTomorrowTarget: false,
                    today);
            }
        }

        // Fall back to todayDate + 1 if a caller supplies an uninitialized tomorrow.Date.
        DateTime tomorrowDate = tomorrow.Date.Date > todayDate
            ? tomorrow.Date.Date
            : todayDate.AddDays(1);
        DateTime tomorrowSubuh = tomorrowDate.Add(tomorrow.Subuh);
        TimeSpan remaining = tomorrowSubuh > now ? tomorrowSubuh - now : TimeSpan.Zero;

        return new CountdownSnapshot(
            PrayerName.Subuh,
            tomorrowSubuh,
            remaining,
            isTomorrowTarget: true,
            today);
    }
}
