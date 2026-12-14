using System;
using System.Collections.Generic;
using System.Globalization;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Services;

public sealed class PrayerAlertEvent
{
    public PrayerAlertEvent(
        PrayerName prayer,
        AlertType alertType,
        bool forceSilent,
        string dedupKey,
        DateTime scheduledAt)
    {
        Prayer = prayer;
        AlertType = alertType;
        ForceSilent = forceSilent;
        DedupKey = dedupKey ?? throw new ArgumentNullException(nameof(dedupKey));
        ScheduledAt = scheduledAt;
    }

    public PrayerName Prayer { get; }
    public AlertType AlertType { get; }
    public bool ForceSilent { get; }
    public string DedupKey { get; }
    public DateTime ScheduledAt { get; }
}

public sealed class NotificationScheduler
{
    private static readonly PrayerName[] ObligatoryPrayers =
    {
        PrayerName.Subuh,
        PrayerName.Dzuhur,
        PrayerName.Ashar,
        PrayerName.Maghrib,
        PrayerName.Isya
    };

    private static readonly (PrayerName Prayer, PrayerName EndBoundary)[] ObligatoryPrayerEnds =
    {
        (PrayerName.Subuh, PrayerName.Syuruq),
        (PrayerName.Dzuhur, PrayerName.Ashar),
        (PrayerName.Ashar, PrayerName.Maghrib),
        (PrayerName.Maghrib, PrayerName.Isya)
    };

    private static readonly TimeSpan NormalGraceWindow = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan WakeGraceWindow = TimeSpan.FromSeconds(120);

    private readonly object _sync = new();
    private readonly Dictionary<string, DateTime> _handledKeys = new(StringComparer.Ordinal);

    public IReadOnlyList<PrayerAlertEvent> EvaluateTick(
        DateTime now,
        DailyPrayerSchedule today,
        AppSettings settings,
        bool isWakeFromSleep = false,
        DailyPrayerSchedule? tomorrow = null)
    {
        if (today is null)
        {
            throw new ArgumentNullException(nameof(today));
        }

        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        DateTime scheduleDate = today.Date.Date;
        TimeSpan graceWindow = isWakeFromSleep ? WakeGraceWindow : NormalGraceWindow;
        bool isFriday = SpecialDayResolver.IsFridayPrayer(scheduleDate, settings);
        HijriDateInfo effectiveHijri = SpecialDayResolver.ResolveEffectiveHijriDate(
            scheduleDate,
            today.HijriDate,
            settings.HijriOffsetDays);
        EidPrayerType eidPrayer = SpecialDayResolver.ResolveEidPrayer(effectiveHijri);
        var events = new List<PrayerAlertEvent>();

        lock (_sync)
        {
            PruneOutOfWindowDates(scheduleDate);

            foreach (PrayerName prayer in ObligatoryPrayers)
            {
                DateTime exactAt = scheduleDate.Add(today.GetTime(prayer));
                int preMinutes = prayer == PrayerName.Dzuhur && isFriday
                    ? AppSettings.NormalizeFridayPrePrayerMinutes(settings.FridayPrePrayerMinutes)
                    : settings.PrePrayerMinutes;

                if (preMinutes > 0)
                {
                    DateTime preAt = exactAt - TimeSpan.FromMinutes(preMinutes);
                    TryProcessCandidate(
                        now,
                        scheduleDate,
                        prayer,
                        AlertType.PrePrayer,
                        preAt,
                        graceWindow,
                        isWakeFromSleep,
                        events);
                }

                TryProcessCandidate(
                    now,
                    scheduleDate,
                    prayer,
                    AlertType.ExactTime,
                    exactAt,
                    graceWindow,
                    isWakeFromSleep,
                    events);
            }

            if (eidPrayer != EidPrayerType.None)
            {
                DateTime eidExactAt = scheduleDate.Add(today.Dhuha);
                if (settings.PrePrayerMinutes > 0)
                {
                    DateTime eidPreAt = eidExactAt - TimeSpan.FromMinutes(settings.PrePrayerMinutes);
                    TryProcessCandidate(
                        now,
                        scheduleDate,
                        PrayerName.Dhuha,
                        AlertType.PrePrayer,
                        eidPreAt,
                        graceWindow,
                        isWakeFromSleep,
                        events);
                }

                TryProcessCandidate(
                    now,
                    scheduleDate,
                    PrayerName.Dhuha,
                    AlertType.ExactTime,
                    eidExactAt,
                    graceWindow,
                    isWakeFromSleep,
                    events);
            }

            if (settings.EndingSoonMinutes > 0)
            {
                TimeSpan leadTime = TimeSpan.FromMinutes(settings.EndingSoonMinutes);
                foreach ((PrayerName prayer, PrayerName endBoundary) in ObligatoryPrayerEnds)
                {
                    DateTime endAt = scheduleDate.Add(today.GetTime(endBoundary));
                    DateTime remindAt = endAt - leadTime;
                    TryProcessCandidate(
                        now,
                        scheduleDate,
                        prayer,
                        AlertType.EndingSoon,
                        remindAt,
                        graceWindow,
                        isWakeFromSleep,
                        events);
                }

                // Isya preferred window ends at Islamic midnight (midpoint of Magrib to next Subuh).
                NightTimes tonight = NightTimeCalculator.Calculate(today, tomorrow);
                TryProcessCandidate(
                    now,
                    scheduleDate,
                    PrayerName.Isya,
                    AlertType.EndingSoon,
                    tonight.IslamicMidnight - leadTime,
                    graceWindow,
                    isWakeFromSleep,
                    events);

                // In high-latitude seasons where previous Islamic midnight falls after 00:00, dedup against yesterday's schedule date.
                NightTimes previousNight = NightTimeCalculator.CalculatePreviousNight(today);
                if (previousNight.IslamicMidnight > scheduleDate)
                {
                    TryProcessCandidate(
                        now,
                        scheduleDate.AddDays(-1),
                        PrayerName.Isya,
                        AlertType.EndingSoon,
                        previousNight.IslamicMidnight - leadTime,
                        graceWindow,
                        isWakeFromSleep,
                        events);
                }
            }
        }

        return events;
    }

    public void ResetDailyHistory(DateTime currentDate)
    {
        DateTime keepDate = currentDate.Date;

        lock (_sync)
        {
            var staleKeys = new List<string>();
            foreach (KeyValuePair<string, DateTime> entry in _handledKeys)
            {
                if (entry.Value != keepDate)
                {
                    staleKeys.Add(entry.Key);
                }
            }

            foreach (string key in staleKeys)
            {
                _handledKeys.Remove(key);
            }
        }
    }

    private void TryProcessCandidate(
        DateTime now,
        DateTime scheduleDate,
        PrayerName prayer,
        AlertType alertType,
        DateTime scheduledAt,
        TimeSpan graceWindow,
        bool isWakeFromSleep,
        List<PrayerAlertEvent> events)
    {
        string dedupKey = FormatDedupKey(scheduleDate, prayer, alertType);
        if (_handledKeys.ContainsKey(dedupKey))
        {
            return;
        }

        TimeSpan overdue = now - scheduledAt;
        if (overdue < TimeSpan.Zero)
        {
            return;
        }

        // Mark overdue alerts even when skipped so stale notifications do not fire on later ticks.
        _handledKeys[dedupKey] = scheduleDate;

        if (overdue <= graceWindow)
        {
            events.Add(new PrayerAlertEvent(
                prayer,
                alertType,
                forceSilent: isWakeFromSleep,
                dedupKey,
                scheduledAt));
        }
    }

    private void PruneOutOfWindowDates(DateTime referenceDate)
    {
        var staleKeys = new List<string>();
        foreach (KeyValuePair<string, DateTime> entry in _handledKeys)
        {
            if (Math.Abs((entry.Value - referenceDate).TotalDays) > 2)
            {
                staleKeys.Add(entry.Key);
            }
        }

        foreach (string key in staleKeys)
        {
            _handledKeys.Remove(key);
        }
    }

    private static string FormatDedupKey(DateTime scheduleDate, PrayerName prayer, AlertType alertType)
    {
        string suffix = alertType switch
        {
            AlertType.PrePrayer => "Pre",
            AlertType.EndingSoon => "End",
            _ => "Exact"
        };
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0:yyyy-MM-dd}:{1}:{2}",
            scheduleDate,
            prayer,
            suffix);
    }
}
