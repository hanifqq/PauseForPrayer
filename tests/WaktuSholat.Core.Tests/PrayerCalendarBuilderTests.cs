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
    public void BuildHijriMonthGrid_Returns42SundayAlignedCellsMatchingMonthLengthAndMarkers()
    {
        var settings = AppSettings.CreateDefault();
        int expectedLength = HijriDateFormatter.GetDaysInHijriMonth(1448, 9);
        DateTime ramadan1 = HijriDateFormatter.ToGregorian(1448, 9, 1, 0);

        IReadOnlyList<CalendarDayCellInfo> cells = PrayerCalendarBuilder.BuildHijriMonthGrid(
            1448,
            9,
            ramadan1,
            settings);

        Assert.Equal(42, cells.Count);
        Assert.Equal(DayOfWeek.Sunday, cells[0].Date.DayOfWeek);

        int currentMonthCount = 0;
        CalendarDayCellInfo? firstRamadan = null;
        CalendarDayCellInfo? syawalCell = null;
        foreach (CalendarDayCellInfo cell in cells)
        {
            if (cell.IsCurrentMonth)
            {
                currentMonthCount++;
                Assert.Equal(1448, cell.HijriDate.Year);
                Assert.Equal(9, cell.HijriDate.Month);
            }

            if (cell.HijriDate.Year == 1448 && cell.HijriDate.Month == 9 && cell.HijriDate.Day == 1)
            {
                firstRamadan = cell;
            }

            if (cell.HijriDate.Year == 1448 && cell.HijriDate.Month == 10 && cell.HijriDate.Day == 1)
            {
                syawalCell = cell;
            }
        }

        Assert.Equal(expectedLength, currentMonthCount);
        Assert.NotNull(firstRamadan);
        Assert.True(firstRamadan!.IsToday);
        Assert.True(firstRamadan.IsCurrentMonth);
        Assert.Equal(CalendarSpecialMarker.RamadanStart, firstRamadan.SpecialMarker);

        if (syawalCell is not null)
        {
            Assert.False(syawalCell.IsCurrentMonth);
            Assert.Equal(CalendarSpecialMarker.EidFitr, syawalCell.SpecialMarker);
        }

        settings.HijriOffsetDays = 2;
        DateTime shiftedRamadan1 = HijriDateFormatter.ToGregorian(1448, 9, 1, 2);
        Assert.Equal(ramadan1.AddDays(-2), shiftedRamadan1);

        IReadOnlyList<CalendarDayCellInfo> shiftedCells = PrayerCalendarBuilder.BuildHijriMonthGrid(
            1448,
            9,
            shiftedRamadan1,
            settings);
        CalendarDayCellInfo? shiftedFirst = null;
        foreach (CalendarDayCellInfo cell in shiftedCells)
        {
            if (cell.Date == shiftedRamadan1)
            {
                shiftedFirst = cell;
                break;
            }
        }

        Assert.NotNull(shiftedFirst);
        Assert.Equal(1, shiftedFirst!.HijriDate.Day);
        Assert.Equal(CalendarSpecialMarker.RamadanStart, shiftedFirst.SpecialMarker);
    }

    [Fact]
    public void BuildHijriMonthGrid_HandlesMinAndMaxBoundaryYearsAcrossOffsetsWithoutThrowing()
    {
        var settings = AppSettings.CreateDefault();
        foreach (int offset in new[] { -2, 0, 2 })
        {
            settings.HijriOffsetDays = offset;
            IReadOnlyList<CalendarDayCellInfo> minCells = PrayerCalendarBuilder.BuildHijriMonthGrid(
                PrayerCalendarBuilder.MinHijriYear,
                1,
                DateTime.Today,
                settings);
            IReadOnlyList<CalendarDayCellInfo> maxCells = PrayerCalendarBuilder.BuildHijriMonthGrid(
                PrayerCalendarBuilder.MaxHijriYear,
                12,
                DateTime.Today,
                settings);

            Assert.Equal(42, minCells.Count);
            Assert.Equal(42, maxCells.Count);
        }
    }

    [Fact]
    public void FormatGregorianMonthRangeForHijriMonth_HandlesCrossMonthAndCrossYearTransitions()
    {
        string ramadan1448En = PrayerCalendarBuilder.FormatGregorianMonthRangeForHijriMonth(1448, 9, 0, "en");
        Assert.Contains("February", ramadan1448En);
        Assert.Contains("March", ramadan1448En);
        Assert.Contains("2027", ramadan1448En);

        string ramadan1448Id = PrayerCalendarBuilder.FormatGregorianMonthRangeForHijriMonth(1448, 9, 0, "id");
        Assert.Contains("Februari", ramadan1448Id);
        Assert.Contains("Maret", ramadan1448Id);
        Assert.Contains("2027", ramadan1448Id);

        HijriDateInfo dec31Hijri = HijriDateFormatter.FromGregorian(new DateTime(2026, 12, 31));
        string crossYearEn = PrayerCalendarBuilder.FormatGregorianMonthRangeForHijriMonth(
            dec31Hijri.Year,
            dec31Hijri.Month,
            0,
            "en");
        Assert.Contains("2026", crossYearEn);
        Assert.Contains("2027", crossYearEn);
    }

    [Fact]
    public void FormatSecondaryGregorianLabel_TagsFirstOfHijriAndGregorianMonths()
    {
        var feb8 = new DateTime(2027, 2, 8);
        var ramadan1 = new HijriDateInfo { Day = 1, Month = 9, Year = 1448 };
        Assert.Equal("8 Feb", PrayerCalendarBuilder.FormatSecondaryGregorianLabel(feb8, ramadan1, "en"));

        var mar1 = new DateTime(2027, 3, 1);
        var ramadan22 = new HijriDateInfo { Day = 22, Month = 9, Year = 1448 };
        Assert.Equal("1 Mar", PrayerCalendarBuilder.FormatSecondaryGregorianLabel(mar1, ramadan22, "en"));

        var dec1 = new DateTime(2026, 12, 1);
        var jumada21 = new HijriDateInfo { Day = 21, Month = 6, Year = 1448 };
        Assert.Equal("1 Des", PrayerCalendarBuilder.FormatSecondaryGregorianLabel(dec1, jumada21, "id"));

        var feb15 = new DateTime(2027, 2, 15);
        var ramadan8 = new HijriDateInfo { Day = 8, Month = 9, Year = 1448 };
        Assert.Equal("15", PrayerCalendarBuilder.FormatSecondaryGregorianLabel(feb15, ramadan8, "en"));
    }

    [Fact]
    public void ResolveUpcomingHijriDate_HandlesBeforeOnAfterAndOffsets()
    {
        DateTime ramadan1448 = HijriDateFormatter.ToGregorian(1448, 9, 1, 0);
        DateTime ramadan1449 = HijriDateFormatter.ToGregorian(1449, 9, 1, 0);

        Assert.Equal(ramadan1448, PrayerCalendarBuilder.ResolveUpcomingHijriDate(ramadan1448.AddDays(-10), 9, 1, 0));
        Assert.Equal(ramadan1448, PrayerCalendarBuilder.ResolveUpcomingHijriDate(ramadan1448, 9, 1, 0));
        Assert.Equal(ramadan1449, PrayerCalendarBuilder.ResolveUpcomingHijriDate(ramadan1448.AddDays(1), 9, 1, 0));

        foreach (int offset in new[] { -1, 1 })
        {
            DateTime from = new DateTime(2026, 12, 21);
            DateTime upcomingEidAdha = PrayerCalendarBuilder.ResolveUpcomingHijriDate(from, 12, 10, offset);
            Assert.True(upcomingEidAdha >= from);
            HijriDateInfo check = SpecialDayResolver.ResolveEffectiveHijriDate(upcomingEidAdha, null, offset);
            Assert.Equal(12, check.Month);
            Assert.Equal(10, check.Day);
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
            "CalendarClipboardHeader",
            "CalendarModeGregorian",
            "CalendarModeHijri",
            "CalendarModeGroupLabel",
            "CalendarQuickRamadan",
            "CalendarQuickEidFitr",
            "CalendarQuickEidAdha",
            "CalendarQuickJumpTooltip",
            "CalendarHijriOffsetTag",
            "CalendarHijriOffsetTooltip"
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
