using System;
using System.Collections.Generic;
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

        var yearEndSnapshot = CountdownStateMachine.Evaluate(
            new DateTime(2026, 12, 31, 22, 0, 0),
            dec31Schedule,
            jan1Schedule);

        Assert.Equal(PrayerName.Subuh, yearEndSnapshot.TargetPrayer);
        Assert.Equal(new DateTime(2027, 1, 1, 4, 19, 0), yearEndSnapshot.TargetDateTime);
        Assert.Equal(new TimeSpan(6, 19, 0), yearEndSnapshot.Remaining);
        Assert.True(yearEndSnapshot.IsTomorrowTarget);
        Assert.Equal(dec31, yearEndSnapshot.DisplaySchedule.Date);

        var feb28 = new DateTime(2028, 2, 28);
        var feb29 = new DateTime(2028, 2, 29);
        var feb28Schedule = CreateSchedule(feb28);
        var feb29Schedule = CreateSchedule(feb29, new TimeSpan(4, 41, 0));

        var leapSnapshot = CountdownStateMachine.Evaluate(
            new DateTime(2028, 2, 28, 22, 0, 0),
            feb28Schedule,
            feb29Schedule);

        Assert.Equal(PrayerName.Subuh, leapSnapshot.TargetPrayer);
        Assert.Equal(new DateTime(2028, 2, 29, 4, 41, 0), leapSnapshot.TargetDateTime);
        Assert.True(leapSnapshot.Remaining > TimeSpan.Zero);
        Assert.True(leapSnapshot.IsTomorrowTarget);
        Assert.Equal(feb28, leapSnapshot.DisplaySchedule.Date);
    }

    [Fact]
    public void Countdown_DeterminesCurrentActivePrayerAcrossAllWindows()
    {
        var date = new DateTime(2026, 12, 3);
        var today = CreateSchedule(date);
        var tomorrow = CreateSchedule(date.AddDays(1));

        var beforeSubuh = CountdownStateMachine.Evaluate(date.Add(new TimeSpan(2, 0, 0)), today, tomorrow);
        Assert.Equal(PrayerName.Isya, beforeSubuh.CurrentPrayer);
        Assert.Equal(PrayerName.Subuh, beforeSubuh.TargetPrayer);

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
        Assert.Equal(PrayerName.Subuh, duringIsyaNight.TargetPrayer);
        Assert.True(duringIsyaNight.IsTomorrowTarget);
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
