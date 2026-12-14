using System;
using System.Collections.Generic;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Localization;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class PrayerCalendarBuilderTests
{
    [Fact]
    public void BuildMonthGrid_Returns42SundayAlignedCellsWithMarkersAndTodayFlag()
    {
        var settings = AppSettings.CreateDefault();
        var today = new DateTime(2026, 12, 6);

        IReadOnlyList<CalendarDayCellInfo> cells = PrayerCalendarBuilder.BuildMonthGrid(2026, 12, today, settings);

        Assert.Equal(42, cells.Count);
        Assert.Equal(DayOfWeek.Sunday, cells[0].Date.DayOfWeek);
        Assert.Equal(new DateTime(2026, 11, 29), cells[0].Date);
        Assert.False(cells[0].IsCurrentMonth);

        CalendarDayCellInfo? dec6 = null;
        CalendarDayCellInfo? dec4 = null;
        foreach (CalendarDayCellInfo cell in cells)
        {
            if (cell.Date == new DateTime(2026, 12, 6))
            {
                dec6 = cell;
            }

            if (cell.Date == new DateTime(2026, 12, 4))
            {
                dec4 = cell;
            }
        }

        Assert.NotNull(dec6);
        Assert.True(dec6!.IsToday);
        Assert.True(dec6.IsCurrentMonth);
        Assert.Equal(CalendarSpecialMarker.None, dec6.SpecialMarker);

        Assert.NotNull(dec4);
        Assert.Equal(CalendarSpecialMarker.Friday, dec4!.SpecialMarker);

        settings.FridayModeEnabled = false;
        IReadOnlyList<CalendarDayCellInfo> noFridayCells = PrayerCalendarBuilder.BuildMonthGrid(2026, 12, today, settings);
        CalendarDayCellInfo? dec4NoFriday = null;
        foreach (CalendarDayCellInfo cell in noFridayCells)
        {
            if (cell.Date == new DateTime(2026, 12, 4))
            {
                dec4NoFriday = cell;
                break;
            }
        }

        Assert.NotNull(dec4NoFriday);
        Assert.Equal(CalendarSpecialMarker.None, dec4NoFriday!.SpecialMarker);
    }

    [Fact]
    public void BuildMonthGrid_DetectsRamadanAndEidDatesRespectingHijriOffset()
    {
        DateTime ramadan1 = FindGregorianDateForHijri(2026, 9, 1);
        DateTime syawal1 = FindGregorianDateForHijri(2026, 10, 1);
        DateTime zulhijah10 = FindGregorianDateForHijri(2026, 12, 10);

        var settings = AppSettings.CreateDefault();
        Assert.Equal(
            CalendarSpecialMarker.RamadanStart,
            PrayerCalendarBuilder.ResolveSpecialMarker(ramadan1, HijriDateFormatter.FromGregorian(ramadan1), settings));
        Assert.Equal(
            CalendarSpecialMarker.EidFitr,
            PrayerCalendarBuilder.ResolveSpecialMarker(syawal1, HijriDateFormatter.FromGregorian(syawal1), settings));
        Assert.Equal(
            CalendarSpecialMarker.EidAdha,
            PrayerCalendarBuilder.ResolveSpecialMarker(zulhijah10, HijriDateFormatter.FromGregorian(zulhijah10), settings));

        // Shifting Hijri +1 moves 1 Syawal onto the preceding Gregorian date inside the month grid.
        DateTime shiftedSyawal = syawal1.AddDays(-1);
        settings.HijriOffsetDays = 1;
        IReadOnlyList<CalendarDayCellInfo> grid = PrayerCalendarBuilder.BuildMonthGrid(
            shiftedSyawal.Year,
            shiftedSyawal.Month,
            shiftedSyawal,
            settings);

        CalendarDayCellInfo? match = null;
        foreach (CalendarDayCellInfo cell in grid)
        {
            if (cell.Date == shiftedSyawal)
            {
                match = cell;
                break;
            }
        }

        Assert.NotNull(match);
        Assert.Equal(CalendarSpecialMarker.EidFitr, match!.SpecialMarker);
    }

    [Fact]
    public void FormatHijriMonthRange_HandlesCrossMonthAndCrossYearTransitions()
    {
        string dec2026Id = PrayerCalendarBuilder.FormatHijriMonthRange(2026, 12, 0, "id");
        Assert.Contains("Jumadilakhir", dec2026Id);
        Assert.Contains("Rajab", dec2026Id);
        Assert.EndsWith("H", dec2026Id);

        // June 2026 spans Zulhijah 1447 into Muharam 1448.
        DateTime muharam1 = FindGregorianDateForHijri(2026, 1, 1);
        string crossYearEn = PrayerCalendarBuilder.FormatHijriMonthRange(muharam1.Year, muharam1.Month, 0, "en");
        Assert.Contains("1447", crossYearEn);
        Assert.Contains("1448", crossYearEn);
        Assert.Contains("AH", crossYearEn);
    }

    [Fact]
    public void FormatScheduleForClipboard_IncludesAllTenRowsAndSpecialDayLabels()
    {
        var settings = AppSettings.CreateDefault();
        settings.Language = "id";
        var friday = new DateTime(2026, 12, 4);
        DailyPrayerSchedule schedule = AstronomicalPrayerCalculator.CalculateDay(friday, settings.Location, settings.Method, 0);
        DailyPrayerSchedule nextDay = AstronomicalPrayerCalculator.CalculateDay(friday.AddDays(1), settings.Location, settings.Method, 0);
        HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(friday, schedule.HijriDate, settings.HijriOffsetDays);

        string text = PrayerCalendarBuilder.FormatScheduleForClipboard(schedule, hijri, settings, nextDay);

        Assert.Contains("Pause For Prayer", text);
        Assert.Contains("Kota Jakarta", text);
        Assert.Contains("Imsak", text);
        Assert.Contains("Subuh", text);
        Assert.Contains("Syuruk", text);
        Assert.Contains("Duha", text);
        Assert.Contains("Salat Jumat", text);
        Assert.Contains("Asar", text);
        Assert.Contains("Magrib", text);
        Assert.Contains("Isya", text);
        Assert.Contains("Tengah Malam", text);
        Assert.Contains("Tahajud (1/3 Malam)", text);
        Assert.DoesNotContain("\u2014", text);

        settings.Language = "en";
        string textEn = PrayerCalendarBuilder.FormatScheduleForClipboard(schedule, hijri, settings, nextDay);
        Assert.Contains("Midnight", textEn);
        Assert.Contains("Tahajud (Last Third)", textEn);
    }

    [Fact]
    public void Strings_ContainPauseForPrayerBrandingAndAboutKeys()
    {
        Assert.Equal("Pause For Prayer", Strings.Get("AppTitle", "id"));
        Assert.Equal("Pause For Prayer", Strings.Get("AppTitle", "en"));
        Assert.Equal("Rifqi Hanif Sulthani", Strings.Get("AboutDeveloperName", "id"));
        Assert.Equal("Rifqi Hanif Sulthani", Strings.Get("AboutDeveloperName", "en"));

        string[] aboutKeys =
        {
            "TrayAbout",
            "SettingsAboutButton",
            "AboutWindowTitle",
            "AboutVersionFormat",
            "AboutStory",
            "AboutDeveloperLabel",
            "AboutDeveloperName"
        };

        foreach (string key in aboutKeys)
        {
            string id = Strings.Get(key, "id");
            string en = Strings.Get(key, "en");
            Assert.NotEqual(key, id);
            Assert.NotEqual(key, en);
            Assert.DoesNotContain("\u2014", id);
            Assert.DoesNotContain("\u2014", en);
        }
    }

    [Fact]
    public void BuildMonthGrid_HandlesMinAndMaxBoundaryYearsWithHijriOffsetsWithoutThrowing()
    {
        var settings = AppSettings.CreateDefault();
        foreach (int offset in new[] { -2, 0, 2 })
        {
            settings.HijriOffsetDays = offset;
            IReadOnlyList<CalendarDayCellInfo> minCells = PrayerCalendarBuilder.BuildMonthGrid(
                PrayerCalendarBuilder.MinYear,
                1,
                new DateTime(PrayerCalendarBuilder.MinYear, 1, 15),
                settings);
            IReadOnlyList<CalendarDayCellInfo> maxCells = PrayerCalendarBuilder.BuildMonthGrid(
                PrayerCalendarBuilder.MaxYear,
                12,
                new DateTime(PrayerCalendarBuilder.MaxYear, 12, 15),
                settings);

            Assert.Equal(42, minCells.Count);
            Assert.Equal(42, maxCells.Count);
        }
    }

    [Fact]
    public void Strings_ContainCalendarKeysInBothLanguagesWithoutEmDashes()
    {
        string[] keys =
        {
            "TrayOpenCalendar",
            "PopupCalendarButton",
            "CalendarWindowTitle",
            "CalendarTodayButton",
            "CalendarPrevMonthTooltip",
            "CalendarNextMonthTooltip",
            "CalendarMonthLabel",
            "CalendarYearLabel",
            "CalendarCopyScheduleButton",
            "CalendarCopiedFeedback",
            "CalendarLoadingOnline",
            "CalendarSpecialFriday",
            "CalendarSpecialRamadan",
            "CalendarSpecialEidFitr",
            "CalendarSpecialEidAdha",
            "CalendarLegendToday",
            "CalendarLegendFriday",
            "CalendarLegendSpecial",
            "CalendarClipboardHeader"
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
            DateTime date = cursor.AddDays(i);
            HijriDateInfo hijri = HijriDateFormatter.FromGregorian(date);
            if (hijri.Month == hijriMonth && hijri.Day == hijriDay)
            {
                return date;
            }
        }

        throw new InvalidOperationException($"Could not locate Hijri date {hijriDay}/{hijriMonth} in {startYear}.");
    }
}
