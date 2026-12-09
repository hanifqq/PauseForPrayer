using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Localization;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Services;

public enum CalendarSpecialMarker
{
    None,
    Friday,
    RamadanStart,
    EidFitr,
    EidAdha
}

public sealed class CalendarDayCellInfo
{
    public CalendarDayCellInfo(
        DateTime date,
        bool isCurrentMonth,
        bool isToday,
        HijriDateInfo hijriDate,
        CalendarSpecialMarker specialMarker)
    {
        Date = date.Date;
        IsCurrentMonth = isCurrentMonth;
        IsToday = isToday;
        HijriDate = hijriDate ?? throw new ArgumentNullException(nameof(hijriDate));
        SpecialMarker = specialMarker;
    }

    public DateTime Date { get; }
    public bool IsCurrentMonth { get; }
    public bool IsToday { get; }
    public HijriDateInfo HijriDate { get; }
    public CalendarSpecialMarker SpecialMarker { get; }
}

public static class PrayerCalendarBuilder
{
    // UmAlQuraCalendar supports roughly 1900-04-30 through 2077-11-16; clamp safely inside with offset margin.
    public const int MinYear = 1901;
    public const int MaxYear = 2076;

    private static readonly PrayerName[] OrderedPrayers =
    {
        PrayerName.Imsak,
        PrayerName.Subuh,
        PrayerName.Syuruq,
        PrayerName.Dhuha,
        PrayerName.Dzuhur,
        PrayerName.Ashar,
        PrayerName.Maghrib,
        PrayerName.Isya,
        PrayerName.Midnight,
        PrayerName.Tahajud
    };

    private static readonly string[] IndonesianMonthNames =
    {
        "Januari", "Februari", "Maret", "April", "Mei", "Juni",
        "Juli", "Agustus", "September", "Oktober", "November", "Desember"
    };

    private static readonly string[] EnglishMonthNames =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"
    };

    private static readonly string[] IndonesianWeekdays =
        { "Min", "Sen", "Sel", "Rab", "Kam", "Jum", "Sab" };

    private static readonly string[] EnglishWeekdays =
        { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };

    public static DateTime ClampDate(DateTime date)
    {
        DateTime minDate = new(MinYear, 1, 1);
        DateTime maxDate = new(MaxYear, 12, 31);
        DateTime day = date.Date;
        if (day < minDate)
        {
            return minDate;
        }

        return day > maxDate ? maxDate : day;
    }

    public static int ClampYear(int year) =>
        year < MinYear ? MinYear : (year > MaxYear ? MaxYear : year);

    public static IReadOnlyList<CalendarDayCellInfo> BuildMonthGrid(
        int year,
        int month,
        DateTime today,
        AppSettings settings)
    {
        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        int clampedYear = ClampYear(year);
        int clampedMonth = month < 1 ? 1 : (month > 12 ? 12 : month);
        DateTime todayDate = today.Date;

        var firstOfMonth = new DateTime(clampedYear, clampedMonth, 1);
        DateTime gridStart = firstOfMonth.AddDays(-(int)firstOfMonth.DayOfWeek);
        var cells = new List<CalendarDayCellInfo>(42);

        for (int i = 0; i < 42; i++)
        {
            DateTime cellDate = gridStart.AddDays(i);
            HijriDateInfo hijri = SpecialDayResolver.ResolveEffectiveHijriDate(
                cellDate,
                null,
                settings.HijriOffsetDays);
            CalendarSpecialMarker marker = ResolveSpecialMarker(cellDate, hijri, settings);
            cells.Add(new CalendarDayCellInfo(
                cellDate,
                cellDate.Year == clampedYear && cellDate.Month == clampedMonth,
                cellDate == todayDate,
                hijri,
                marker));
        }

        return cells;
    }

    public static CalendarSpecialMarker ResolveSpecialMarker(
        DateTime date,
        HijriDateInfo hijri,
        AppSettings settings)
    {
        if (hijri is null)
        {
            throw new ArgumentNullException(nameof(hijri));
        }

        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        EidPrayerType eid = SpecialDayResolver.ResolveEidPrayer(hijri);
        if (eid == EidPrayerType.Idulfitri)
        {
            return CalendarSpecialMarker.EidFitr;
        }

        if (eid == EidPrayerType.Iduladha)
        {
            return CalendarSpecialMarker.EidAdha;
        }

        if (hijri.Month == 9 && hijri.Day == 1)
        {
            return CalendarSpecialMarker.RamadanStart;
        }

        if (SpecialDayResolver.IsFridayPrayer(date, settings))
        {
            return CalendarSpecialMarker.Friday;
        }

        return CalendarSpecialMarker.None;
    }

    public static string FormatGregorianMonthName(int month, string language)
    {
        int index = (month < 1 ? 1 : (month > 12 ? 12 : month)) - 1;
        return IsEnglish(language) ? EnglishMonthNames[index] : IndonesianMonthNames[index];
    }

    public static IReadOnlyList<string> GetWeekdayHeaders(string language) =>
        IsEnglish(language) ? EnglishWeekdays : IndonesianWeekdays;

    public static string FormatHijriMonthRange(int year, int month, int hijriOffsetDays, string language)
    {
        int clampedYear = ClampYear(year);
        int clampedMonth = month < 1 ? 1 : (month > 12 ? 12 : month);

        var startDate = new DateTime(clampedYear, clampedMonth, 1);
        var endDate = new DateTime(clampedYear, clampedMonth, DateTime.DaysInMonth(clampedYear, clampedMonth));

        HijriDateInfo startHijri = SpecialDayResolver.ResolveEffectiveHijriDate(startDate, null, hijriOffsetDays);
        HijriDateInfo endHijri = SpecialDayResolver.ResolveEffectiveHijriDate(endDate, null, hijriOffsetDays);

        bool en = IsEnglish(language);
        string startMonth = en ? startHijri.MonthNameEn : startHijri.MonthNameId;
        string endMonth = en ? endHijri.MonthNameEn : endHijri.MonthNameId;
        string suffix = en ? "AH" : "H";

        if (startHijri.Year == endHijri.Year && startHijri.Month == endHijri.Month)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2}", startMonth, startHijri.Year, suffix);
        }

        if (startHijri.Year == endHijri.Year)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} / {1} {2} {3}",
                startMonth,
                endMonth,
                startHijri.Year,
                suffix);
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "{0} {1} / {2} {3} {4}",
            startMonth,
            startHijri.Year,
            endMonth,
            endHijri.Year,
            suffix);
    }

    public static string FormatScheduleForClipboard(
        DailyPrayerSchedule schedule,
        HijriDateInfo effectiveHijri,
        AppSettings settings,
        DailyPrayerSchedule? nextDaySchedule = null)
    {
        if (schedule is null)
        {
            throw new ArgumentNullException(nameof(schedule));
        }

        if (effectiveHijri is null)
        {
            throw new ArgumentNullException(nameof(effectiveHijri));
        }

        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        string lang = settings.Language;
        string locationName = string.IsNullOrWhiteSpace(settings.Location?.Name)
            ? LocationInfo.JakartaDefault().Name
            : settings.Location!.Name;

        string masehiText = HijriDateFormatter.FormatMasehi(schedule.Date, lang);
        string hijriText = HijriDateFormatter.Format(effectiveHijri, lang);

        var sb = new StringBuilder();
        sb.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            Strings.Get("CalendarClipboardHeader", lang),
            locationName));
        sb.AppendLine($"{masehiText} | {hijriText}");

        var labels = new List<string>(OrderedPrayers.Length);
        int maxLabelLength = 0;
        foreach (PrayerName prayer in OrderedPrayers)
        {
            string label = SpecialDayResolver.ResolvePrayerLabel(prayer, schedule.Date, effectiveHijri, settings, lang);
            labels.Add(label);
            if (label.Length > maxLabelLength)
            {
                maxLabelLength = label.Length;
            }
        }

        for (int i = 0; i < OrderedPrayers.Length; i++)
        {
            TimeSpan time = NightTimeCalculator.ResolveDisplayTime(OrderedPrayers[i], schedule, nextDaySchedule);
            string paddedLabel = labels[i].PadRight(maxLabelLength + 2);
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0}{1:D2}:{2:D2}",
                paddedLabel,
                time.Hours,
                time.Minutes));
        }

        return sb.ToString().TrimEnd();
    }

    private static bool IsEnglish(string? language) =>
        !string.IsNullOrWhiteSpace(language) &&
        language!.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);
}
