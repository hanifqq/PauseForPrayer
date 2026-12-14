using System;
using System.Collections.Generic;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Localization;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class SchedulerAndCountdownTests
{
    private static DailyPrayerSchedule CreateSchedule(DateTime date, TimeSpan? subuhOverride = null) => new()
    {
        Date = date.Date,
        Imsak = (subuhOverride ?? new TimeSpan(4, 6, 0)) - TimeSpan.FromMinutes(10),
        Subuh = subuhOverride ?? new TimeSpan(4, 6, 0),
        Syuruq = new TimeSpan(5, 25, 0),
        Dhuha = new TimeSpan(5, 53, 0),
        Dzuhur = new TimeSpan(11, 45, 0),
        Ashar = new TimeSpan(15, 10, 0),
        Maghrib = new TimeSpan(17, 58, 0),
        Isya = new TimeSpan(19, 13, 0),
        Source = ScheduleSource.KemenagApi,
        FromCache = true
    };

    [Fact]
    public void Countdown_TargetsSyuruqBetweenSubuhAndSyuruq_ThenDzuhur()
    {
        var date = new DateTime(2026, 12, 2);
        var today = CreateSchedule(date);
        var tomorrow = CreateSchedule(date.AddDays(1));

        var beforeSubuh = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(3, 50, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Subuh, beforeSubuh.TargetPrayer);
        Assert.Equal(new DateTime(2026, 12, 2, 4, 6, 0), beforeSubuh.TargetDateTime);
        Assert.Equal(TimeSpan.FromMinutes(16), beforeSubuh.Remaining);
        Assert.False(beforeSubuh.IsTomorrowTarget);
        Assert.Same(today, beforeSubuh.DisplaySchedule);

        var betweenSubuhAndSyuruq = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(4, 30, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Syuruq, betweenSubuhAndSyuruq.TargetPrayer);
        Assert.Equal(new DateTime(2026, 12, 2, 5, 25, 0), betweenSubuhAndSyuruq.TargetDateTime);
        Assert.Equal(TimeSpan.FromMinutes(55), betweenSubuhAndSyuruq.Remaining);
        Assert.False(betweenSubuhAndSyuruq.IsTomorrowTarget);

        var atExactSyuruq = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(5, 25, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Dzuhur, atExactSyuruq.TargetPrayer);

        var afterSyuruqBeforeDzuhur = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(6, 0, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Dzuhur, afterSyuruqBeforeDzuhur.TargetPrayer);
        Assert.Equal(new DateTime(2026, 12, 2, 11, 45, 0), afterSyuruqBeforeDzuhur.TargetDateTime);
        Assert.False(afterSyuruqBeforeDzuhur.IsTomorrowTarget);
    }

    [Fact]
    public void Countdown_AfterIsya_CrossesYearAndLeapDayCleanlyWhileKeepingTodayRows()
    {
        var dec31 = new DateTime(2026, 12, 31);
        var jan1 = new DateTime(2027, 1, 1);
        var dec31Schedule = CreateSchedule(dec31);
        var jan1Schedule = CreateSchedule(jan1, new TimeSpan(4, 19, 0));

        var yearEndBeforeMidnight = CountdownStateMachine.Evaluate(
            new DateTime(2026, 12, 31, 22, 0, 0),
            dec31Schedule,
            jan1Schedule);

        Assert.Equal(PrayerName.Isya, yearEndBeforeMidnight.CurrentPrayer);
        Assert.Equal(PrayerName.Midnight, yearEndBeforeMidnight.TargetPrayer);
        Assert.Equal(new DateTime(2026, 12, 31, 23, 9, 0), yearEndBeforeMidnight.TargetDateTime);
        Assert.Equal(TimeSpan.FromMinutes(69), yearEndBeforeMidnight.Remaining);
        Assert.False(yearEndBeforeMidnight.IsTomorrowTarget);
        Assert.Equal(dec31, yearEndBeforeMidnight.DisplaySchedule.Date);

        var yearEndAfterMidnight = CountdownStateMachine.Evaluate(
            new DateTime(2026, 12, 31, 23, 30, 0),
            dec31Schedule,
            jan1Schedule);

        Assert.Null(yearEndAfterMidnight.CurrentPrayer);
        Assert.Equal(PrayerName.Subuh, yearEndAfterMidnight.TargetPrayer);
        Assert.Equal(new DateTime(2027, 1, 1, 4, 19, 0), yearEndAfterMidnight.TargetDateTime);
        Assert.True(yearEndAfterMidnight.IsTomorrowTarget);

        var feb28 = new DateTime(2028, 2, 28);
        var feb29 = new DateTime(2028, 2, 29);
        var feb28Schedule = CreateSchedule(feb28);
        var feb29Schedule = CreateSchedule(feb29, new TimeSpan(4, 41, 0));

        var leapBeforeMidnight = CountdownStateMachine.Evaluate(
            new DateTime(2028, 2, 28, 22, 0, 0),
            feb28Schedule,
            feb29Schedule);

        Assert.Equal(PrayerName.Midnight, leapBeforeMidnight.TargetPrayer);
        Assert.Equal(new DateTime(2028, 2, 28, 23, 20, 0), leapBeforeMidnight.TargetDateTime);
        Assert.False(leapBeforeMidnight.IsTomorrowTarget);

        var leapAfterMidnight = CountdownStateMachine.Evaluate(
            new DateTime(2028, 2, 28, 23, 30, 0),
            feb28Schedule,
            feb29Schedule);

        Assert.Equal(PrayerName.Subuh, leapAfterMidnight.TargetPrayer);
        Assert.Equal(new DateTime(2028, 2, 29, 4, 41, 0), leapAfterMidnight.TargetDateTime);
        Assert.True(leapAfterMidnight.Remaining > TimeSpan.Zero);
        Assert.True(leapAfterMidnight.IsTomorrowTarget);
        Assert.Equal(feb28, leapAfterMidnight.DisplaySchedule.Date);
    }

    [Fact]
    public void Countdown_DeterminesCurrentActivePrayerAcrossAllWindows()
    {
        var date = new DateTime(2026, 12, 3);
        var today = CreateSchedule(date);
        var tomorrow = CreateSchedule(date.AddDays(1));

        var afterMidnightBeforeTahajud = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(0, 15, 0)), today, tomorrow);
        Assert.Null(afterMidnightBeforeTahajud.CurrentPrayer);
        Assert.Equal(PrayerName.Subuh, afterMidnightBeforeTahajud.TargetPrayer);

        var duringTahajud = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(2, 0, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Tahajud, duringTahajud.CurrentPrayer);
        Assert.Equal(PrayerName.Subuh, duringTahajud.TargetPrayer);

        var duringSubuh = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(4, 30, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Subuh, duringSubuh.CurrentPrayer);
        Assert.Equal(PrayerName.Syuruq, duringSubuh.TargetPrayer);

        var betweenSyuruqAndDhuha = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(5, 30, 0)), today, tomorrow);
        Assert.Null(betweenSyuruqAndDhuha.CurrentPrayer);
        Assert.Equal(PrayerName.Dzuhur, betweenSyuruqAndDhuha.TargetPrayer);

        var duringDhuha = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(9, 0, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Dhuha, duringDhuha.CurrentPrayer);
        Assert.Equal(PrayerName.Dzuhur, duringDhuha.TargetPrayer);

        var duringDzuhur = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(12, 30, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Dzuhur, duringDzuhur.CurrentPrayer);
        Assert.Equal(PrayerName.Ashar, duringDzuhur.TargetPrayer);

        var duringAshar = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(16, 58, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Ashar, duringAshar.CurrentPrayer);
        Assert.Equal(PrayerName.Maghrib, duringAshar.TargetPrayer);

        var duringMaghrib = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(18, 15, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Maghrib, duringMaghrib.CurrentPrayer);
        Assert.Equal(PrayerName.Isya, duringMaghrib.TargetPrayer);

        var duringIsyaNight = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(21, 0, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Isya, duringIsyaNight.CurrentPrayer);
        Assert.Equal(PrayerName.Midnight, duringIsyaNight.TargetPrayer);
        Assert.Equal(new DateTime(2026, 12, 3, 23, 2, 0), duringIsyaNight.TargetDateTime);
        Assert.False(duringIsyaNight.IsTomorrowTarget);

        var tonightAfterMidnight = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(23, 30, 0)), today, tomorrow);
        Assert.Null(tonightAfterMidnight.CurrentPrayer);
        Assert.Equal(PrayerName.Subuh, tonightAfterMidnight.TargetPrayer);
        Assert.True(tonightAfterMidnight.IsTomorrowTarget);

        // High-latitude post-00:00 Islamic midnight keeps Isya active until 00:30.
        var highLatDate = new DateTime(2026, 6, 21);
        var highLatToday = CreateSchedule(highLatDate, new TimeSpan(3, 30, 0));
        highLatToday.Maghrib = new TimeSpan(21, 30, 0);
        highLatToday.Isya = new TimeSpan(22, 45, 0);
        var highLatTomorrow = CreateSchedule(highLatDate.AddDays(1), new TimeSpan(3, 30, 0));
        highLatTomorrow.Maghrib = new TimeSpan(21, 30, 0);
        var highLatBeforeMidnight = CountdownStateMachine.Evaluate(new DateTime(2026, 6, 21, 0, 10, 0), highLatToday, highLatTomorrow);
        Assert.Equal(PrayerName.Isya, highLatBeforeMidnight.CurrentPrayer);
        Assert.Equal(PrayerName.Midnight, highLatBeforeMidnight.TargetPrayer);
        Assert.Equal(new DateTime(2026, 6, 21, 0, 30, 0), highLatBeforeMidnight.TargetDateTime);
    }

    [Fact]
    public void NotificationScheduler_FiresOnceAndAppliesTwoMinuteWakeGraceWindow()
    {
        var date = new DateTime(2026, 12, 2);
        var today = CreateSchedule(date);
        var settings = AppSettings.CreateDefault();
        settings.PrePrayerMinutes = 10;

        var scheduler = new NotificationScheduler();

        // Pre-prayer 10m for Subuh (scheduled 03:56:00) fires once and deduplicates.
        var preFirst = scheduler.EvaluateTick(new DateTime(2026, 12, 2, 3, 56, 15), today, settings);
        var preEvent = Assert.Single(preFirst);
        Assert.Equal(PrayerName.Subuh, preEvent.Prayer);
        Assert.Equal(AlertType.PrePrayer, preEvent.AlertType);
        Assert.False(preEvent.ForceSilent);
        Assert.Equal("2026-12-02:Subuh:Pre", preEvent.DedupKey);
        Assert.Equal(new DateTime(2026, 12, 2, 3, 56, 0), preEvent.ScheduledAt);

        var preDuplicate = scheduler.EvaluateTick(new DateTime(2026, 12, 2, 3, 56, 25), today, settings);
        Assert.Empty(preDuplicate);

        // Non-obligatory times never emit alerts.
        Assert.Empty(scheduler.EvaluateTick(date.Add(today.Imsak).AddSeconds(5), today, settings));
        Assert.Empty(scheduler.EvaluateTick(date.Add(today.Syuruq).AddSeconds(5), today, settings));
        Assert.Empty(scheduler.EvaluateTick(date.Add(today.Dhuha).AddSeconds(5), today, settings));

        // Wake at +90s past Dzuhur (11:45:00 -> 11:46:30) emits ForceSilent = true and dedups.
        var wakeDzuhur = scheduler.EvaluateTick(new DateTime(2026, 12, 2, 11, 46, 30), today, settings, isWakeFromSleep: true);
        var dzuhurEvent = Assert.Single(wakeDzuhur);
        Assert.Equal(PrayerName.Dzuhur, dzuhurEvent.Prayer);
        Assert.Equal(AlertType.ExactTime, dzuhurEvent.AlertType);
        Assert.True(dzuhurEvent.ForceSilent);
        Assert.Equal("2026-12-02:Dzuhur:Exact", dzuhurEvent.DedupKey);

        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 2, 11, 46, 40), today, settings));

        // Wake at +5m past Ashar (15:10:00 -> 15:15:00) is skipped and dedup-marked.
        var wakeAshar = scheduler.EvaluateTick(new DateTime(2026, 12, 2, 15, 15, 0), today, settings, isWakeFromSleep: true);
        Assert.Empty(wakeAshar);
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 2, 15, 15, 10), today, settings));

        // PrePrayerMinutes = 0 disables pre-prayer alerts while keeping ExactTime.
        settings.PrePrayerMinutes = 0;
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 2, 17, 48, 5), today, settings));
        var maghribExact = scheduler.EvaluateTick(new DateTime(2026, 12, 2, 17, 58, 10), today, settings);
        var maghribEvent = Assert.Single(maghribExact);
        Assert.Equal(PrayerName.Maghrib, maghribEvent.Prayer);
        Assert.Equal(AlertType.ExactTime, maghribEvent.AlertType);
        Assert.False(maghribEvent.ForceSilent);

        // Normal tick overdue > 60s (e.g. late launch) is suppressed and dedup-marked.
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 2, 19, 15, 0), today, settings));
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 2, 19, 15, 10), today, settings));

        // ResetDailyHistory prunes stale days without dropping the current day's entries.
        var tomorrow = CreateSchedule(date.AddDays(1));
        var dec3Pre = scheduler.EvaluateTick(new DateTime(2026, 12, 3, 3, 56, 10), tomorrow, settings);
        Assert.Empty(dec3Pre); // PrePrayerMinutes still 0
        var dec3Exact = scheduler.EvaluateTick(new DateTime(2026, 12, 3, 4, 6, 10), tomorrow, settings);
        Assert.Single(dec3Exact);
        scheduler.ResetDailyHistory(date.AddDays(1));
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 3, 4, 6, 20), tomorrow, settings));
    }

    [Fact]
    public void NotificationScheduler_FiresEndingSoonBeforeEachPrayerWindowEnds()
    {
        var date = new DateTime(2026, 12, 3);
        var today = CreateSchedule(date);
        var settings = AppSettings.CreateDefault();
        settings.PrePrayerMinutes = 0;
        settings.EndingSoonMinutes = 15;

        var scheduler = new NotificationScheduler();

        var tomorrow = CreateSchedule(date.AddDays(1));
        // Isya ends at Islamic midnight (Maghrib 17:58 to tomorrow Subuh 04:06 -> 23:02 -> 22:47 reminder), not at Subuh.
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 3, 3, 51, 10), today, settings, tomorrow: tomorrow));
        var isyaEnd = scheduler.EvaluateTick(new DateTime(2026, 12, 3, 22, 47, 10), today, settings, tomorrow: tomorrow);
        var isyaEv = Assert.Single(isyaEnd);
        Assert.Equal(PrayerName.Isya, isyaEv.Prayer);
        Assert.Equal(AlertType.EndingSoon, isyaEv.AlertType);
        Assert.Equal("2026-12-03:Isya:End", isyaEv.DedupKey);

        // Midnight and Tahajud are display-only markers and never emit notifications.
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 3, 23, 2, 10), today, settings, tomorrow: tomorrow));
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 4, 0, 43, 10), tomorrow, settings));

        // High-latitude post-00:00 Islamic midnight fires Isya EndingSoon once across midnight rollover.
        var highLatDay1 = CreateSchedule(new DateTime(2026, 6, 20), new TimeSpan(3, 30, 0));
        highLatDay1.Maghrib = new TimeSpan(21, 30, 0);
        highLatDay1.Isya = new TimeSpan(22, 45, 0);
        var highLatDay2 = CreateSchedule(new DateTime(2026, 6, 21), new TimeSpan(3, 30, 0));
        highLatDay2.Maghrib = new TimeSpan(21, 30, 0);
        highLatDay2.Isya = new TimeSpan(22, 45, 0);
        var highLatAlert = scheduler.EvaluateTick(new DateTime(2026, 6, 21, 0, 15, 10), highLatDay2, settings);
        var highLatEv = Assert.Single(highLatAlert);
        Assert.Equal(PrayerName.Isya, highLatEv.Prayer);
        Assert.Equal(AlertType.EndingSoon, highLatEv.AlertType);
        Assert.Equal("2026-06-20:Isya:End", highLatEv.DedupKey);
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 6, 21, 0, 15, 25), highLatDay2, settings));

        // Subuh ends at Syuruq (05:25 -> 05:10)
        var subuhEnd = scheduler.EvaluateTick(new DateTime(2026, 12, 3, 5, 10, 10), today, settings);
        Assert.Equal(PrayerName.Subuh, Assert.Single(subuhEnd).Prayer);

        // Dzuhur ends at Ashar (15:10 -> 14:55)
        var dzuhurEnd = scheduler.EvaluateTick(new DateTime(2026, 12, 3, 14, 55, 10), today, settings);
        Assert.Equal(PrayerName.Dzuhur, Assert.Single(dzuhurEnd).Prayer);

        // Ashar ends at Maghrib (17:58 -> 17:43) and dedups
        var asharEnd = scheduler.EvaluateTick(new DateTime(2026, 12, 3, 17, 43, 15), today, settings);
        var asharEv = Assert.Single(asharEnd);
        Assert.Equal(PrayerName.Ashar, asharEv.Prayer);
        Assert.Equal(AlertType.EndingSoon, asharEv.AlertType);
        Assert.Equal("2026-12-03:Ashar:End", asharEv.DedupKey);
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 3, 17, 43, 30), today, settings));

        // Maghrib ends at Isya (19:13 -> 18:58), wake grace emits ForceSilent = true
        var maghribEnd = scheduler.EvaluateTick(new DateTime(2026, 12, 3, 18, 59, 0), today, settings, isWakeFromSleep: true);
        var maghribEv = Assert.Single(maghribEnd);
        Assert.Equal(PrayerName.Maghrib, maghribEv.Prayer);
        Assert.Equal(AlertType.EndingSoon, maghribEv.AlertType);
        Assert.True(maghribEv.ForceSilent);

        // EndingSoonMinutes = 0 disables ending-soon reminders.
        var nextDay = CreateSchedule(date.AddDays(1));
        settings.EndingSoonMinutes = 0;
        Assert.Empty(scheduler.EvaluateTick(new DateTime(2026, 12, 4, 17, 43, 15), nextDay, settings));
    }

    [Fact]
    public void Strings_IndonesianFollowsKbbiSpelling()
    {
        Assert.Equal("Imsak", Strings.PrayerLabel(PrayerName.Imsak, "id"));
        Assert.Equal("Subuh", Strings.PrayerLabel(PrayerName.Subuh, "id"));
        Assert.Equal("Syuruk", Strings.PrayerLabel(PrayerName.Syuruq, "id"));
        Assert.Equal("Duha", Strings.PrayerLabel(PrayerName.Dhuha, "id"));
        Assert.Equal("Zuhur", Strings.PrayerLabel(PrayerName.Dzuhur, "id"));
        Assert.Equal("Asar", Strings.PrayerLabel(PrayerName.Ashar, "id"));
        Assert.Equal("Magrib", Strings.PrayerLabel(PrayerName.Maghrib, "id"));
        Assert.Equal("Isya", Strings.PrayerLabel(PrayerName.Isya, "id"));
        Assert.Equal("Tengah Malam", Strings.PrayerLabel(PrayerName.Midnight, "id"));
        Assert.Equal("Tahajud (1/3 Malam)", Strings.PrayerLabel(PrayerName.Tahajud, "id"));

        string hijriText = HijriDateFormatter.Format(HijriDateFormatter.FromGregorian(new DateTime(2026, 12, 3)), "id");
        Assert.Contains("Jumadilakhir", hijriText);

        string[] nonKbbiTerms =
        {
            "sholat", "adzan", "dzuhur", "ashar", "maghrib",
            "dhuha", "syuruq", "manifest", "offline", "online",
            "pra-waktu", "file"
        };

        foreach (string key in Strings.AllKeys)
        {
            string idText = Strings.Get(key, "id");
            foreach (string forbidden in nonKbbiTerms)
            {
                Assert.False(
                    idText.IndexOf(forbidden, StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Non-KBBI term '{forbidden}' found in Indonesian string '{key}': '{idText}'.");
            }
        }
    }

    [Fact]
    public void Strings_EveryKeyExistsInBothIndonesianAndEnglish_AndContainsNoEmoji()
    {
        Assert.NotEmpty(Strings.AllKeys);

        foreach (string key in Strings.AllKeys)
        {
            string idText = Strings.Get(key, "id");
            string enText = Strings.Get(key, "en");

            Assert.False(string.IsNullOrWhiteSpace(idText), $"Missing Indonesian text for key '{key}'.");
            Assert.False(string.IsNullOrWhiteSpace(enText), $"Missing English text for key '{key}'.");
            AssertContainsNoEmojiOrEmDash(idText, $"id:{key}");
            AssertContainsNoEmojiOrEmDash(enText, $"en:{key}");
        }

        foreach (PrayerName prayer in Enum.GetValues(typeof(PrayerName)))
        {
            string idLabel = Strings.PrayerLabel(prayer, "id");
            string enLabel = Strings.PrayerLabel(prayer, "en");
            Assert.False(string.IsNullOrWhiteSpace(idLabel));
            Assert.False(string.IsNullOrWhiteSpace(enLabel));
            AssertContainsNoEmojiOrEmDash(idLabel, $"PrayerLabel:id:{prayer}");
            AssertContainsNoEmojiOrEmDash(enLabel, $"PrayerLabel:en:{prayer}");
        }

        foreach (CalculationMethod method in Enum.GetValues(typeof(CalculationMethod)))
        {
            string idMethod = Strings.MethodLabel(method, "id");
            string enMethod = Strings.MethodLabel(method, "en");
            Assert.False(string.IsNullOrWhiteSpace(idMethod));
            Assert.False(string.IsNullOrWhiteSpace(enMethod));
            AssertContainsNoEmojiOrEmDash(idMethod, $"MethodLabel:id:{method}");
            AssertContainsNoEmojiOrEmDash(enMethod, $"MethodLabel:en:{method}");
        }

        foreach (ScheduleSource source in Enum.GetValues(typeof(ScheduleSource)))
        {
            foreach (bool fromCache in new[] { false, true })
            {
                string idFooter = Strings.SourceFooter(source, fromCache, CalculationMethod.KemenagRI, "id");
                string enFooter = Strings.SourceFooter(source, fromCache, CalculationMethod.KemenagRI, "en");
                Assert.False(string.IsNullOrWhiteSpace(idFooter));
                Assert.False(string.IsNullOrWhiteSpace(enFooter));
                AssertContainsNoEmojiOrEmDash(idFooter, $"SourceFooter:id:{source}:{fromCache}");
                AssertContainsNoEmojiOrEmDash(enFooter, $"SourceFooter:en:{source}:{fromCache}");
            }
        }
    }

    private static void AssertContainsNoEmojiOrEmDash(string text, string context)
    {
        foreach (char ch in text)
        {
            Assert.False(char.IsSurrogate(ch), $"Surrogate/astral emoji char found in {context}: '{text}'.");
            Assert.False(ch >= 0x2600 && ch <= 0x27BF, $"Misc symbol/dingbat char U+{(int)ch:X4} found in {context}: '{text}'.");
            Assert.False(ch >= 0x2300 && ch <= 0x23FF, $"Technical symbol char U+{(int)ch:X4} found in {context}: '{text}'.");
            Assert.False(ch >= 0xFE00 && ch <= 0xFE0F, $"Variation selector U+{(int)ch:X4} found in {context}: '{text}'.");
            Assert.False(ch == '\u200D', $"Zero-width joiner found in {context}: '{text}'.");
            Assert.False(ch == '\u2014' || ch == '\u2013', $"Em/en dash found in {context}: '{text}'.");
        }
    }
}
