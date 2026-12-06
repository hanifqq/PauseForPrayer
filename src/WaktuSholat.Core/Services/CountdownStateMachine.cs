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
        DailyPrayerSchedule displaySchedule,
        PrayerName? currentPrayer = null)
    {
        TargetPrayer = targetPrayer;
        TargetDateTime = targetDateTime;
        Remaining = remaining;
        IsTomorrowTarget = isTomorrowTarget;
        DisplaySchedule = displaySchedule ?? throw new ArgumentNullException(nameof(displaySchedule));
        CurrentPrayer = currentPrayer;
    }

    public PrayerName TargetPrayer { get; }
    public DateTime TargetDateTime { get; }
    public TimeSpan Remaining { get; }
    public bool IsTomorrowTarget { get; }
    public DailyPrayerSchedule DisplaySchedule { get; }
    public PrayerName? CurrentPrayer { get; }
}

public static class CountdownStateMachine
{
    // Subuh -> Syuruq marks the end of Subuh time, then skips Dhuha straight to Dzuhur unless Eid is active.
    private static readonly PrayerName[] CountdownOrder =
    {
        PrayerName.Subuh,
        PrayerName.Syuruq,
        PrayerName.Dzuhur,
        PrayerName.Ashar,
        PrayerName.Maghrib,
        PrayerName.Isya
    };

    private static readonly PrayerName[] CountdownOrderWithDhuha =
    {
        PrayerName.Subuh,
        PrayerName.Syuruq,
        PrayerName.Dhuha,
        PrayerName.Dzuhur,
        PrayerName.Ashar,
        PrayerName.Maghrib,
        PrayerName.Isya
    };

    public static CountdownSnapshot Evaluate(DateTime now, DailyPrayerSchedule today, DailyPrayerSchedule tomorrow) =>
        Evaluate(now, today, tomorrow, includeDhuhaAsCountdownTarget: false);

    public static CountdownSnapshot Evaluate(
        DateTime now,
        DailyPrayerSchedule today,
        DailyPrayerSchedule tomorrow,
        bool includeDhuhaAsCountdownTarget)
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
        PrayerName? currentPrayer = DetermineCurrentPrayer(now, today);
        PrayerName[] order = includeDhuhaAsCountdownTarget ? CountdownOrderWithDhuha : CountdownOrder;

        foreach (PrayerName prayer in order)
        {
            DateTime targetDt = todayDate.Add(today.GetTime(prayer));
            if (targetDt > now)
            {
                return new CountdownSnapshot(
                    prayer,
                    targetDt,
                    targetDt - now,
                    isTomorrowTarget: false,
                    today,
                    currentPrayer);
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
            today,
            currentPrayer);
    }

    private static PrayerName? DetermineCurrentPrayer(DateTime now, DailyPrayerSchedule today)
    {
        DateTime todayDate = today.Date.Date;
        if (now >= todayDate.Add(today.Isya)) return PrayerName.Isya;
        if (now >= todayDate.Add(today.Maghrib)) return PrayerName.Maghrib;
        if (now >= todayDate.Add(today.Ashar)) return PrayerName.Ashar;
        if (now >= todayDate.Add(today.Dzuhur)) return PrayerName.Dzuhur;
        if (now >= todayDate.Add(today.Dhuha)) return PrayerName.Dhuha;
        if (now >= todayDate.Add(today.Syuruq)) return null;
        if (now >= todayDate.Add(today.Subuh)) return PrayerName.Subuh;
        return PrayerName.Isya;
    }
}
