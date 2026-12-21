using System;
using System.Globalization;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Calculation;

public static class HijriDateFormatter
{
    private static readonly UmAlQuraCalendar Calendar = new();

    private static readonly string[] IndonesianMonths =
    {
        "Muharam",
        "Safar",
        "Rabiulawal",
        "Rabiulakhir",
        "Jumadilawal",
        "Jumadilakhir",
        "Rajab",
        "Syakban",
        "Ramadan",
        "Syawal",
        "Zulkaidah",
        "Zulhijah"
    };

    private static readonly string[] EnglishMonths =
    {
        "Muharram",
        "Safar",
        "Rabi al-Awwal",
        "Rabi al-Thani",
        "Jumada al-Ula",
        "Jumada al-Akhirah",
        "Rajab",
        "Shaban",
        "Ramadan",
        "Shawwal",
        "Dhu al-Qadah",
        "Dhu al-Hijjah"
    };

    private static readonly string[] IndonesianDays =
        { "Min", "Sen", "Sel", "Rab", "Kam", "Jum", "Sab" };

    private static readonly string[] EnglishDays =
        { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };

    private static readonly string[] IndonesianMasehiMonths =
        { "Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des" };

    private static readonly string[] EnglishMasehiMonths =
        { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

    public static string GetHijriMonthName(int month, string language) =>
        ResolveMonthName(month, IsEnglish(language) ? EnglishMonths : IndonesianMonths);

    public static string GetShortGregorianMonthName(int month, string language) =>
        ResolveMonthName(month, IsEnglish(language) ? EnglishMasehiMonths : IndonesianMasehiMonths);

    public static int GetDaysInHijriMonth(int hijriYear, int hijriMonth) =>
        Calendar.GetDaysInMonth(hijriYear, hijriMonth);

    public static DateTime ToGregorian(int hijriYear, int hijriMonth, int hijriDay, int hijriOffsetDays = 0)
    {
        int clampedOffset = AppSettings.ClampHijriOffset(hijriOffsetDays);
        int maxDay = Calendar.GetDaysInMonth(hijriYear, hijriMonth);
        int clampedDay = hijriDay < 1 ? 1 : (hijriDay > maxDay ? maxDay : hijriDay);
        DateTime baseDate = Calendar.ToDateTime(hijriYear, hijriMonth, clampedDay, 0, 0, 0, 0);
        return baseDate.AddDays(-clampedOffset).Date;
    }

    public static HijriDateInfo FromGregorian(DateTime date)
    {
        int year = Calendar.GetYear(date);
        int month = Calendar.GetMonth(date);
        int day = Calendar.GetDayOfMonth(date);

        return new HijriDateInfo
        {
            Day = day,
            Month = month,
            Year = year,
            MonthNameId = IndonesianMonths[month - 1],
            MonthNameEn = EnglishMonths[month - 1]
        };
    }

    public static string Format(HijriDateInfo hijri, string language)
    {
        if (hijri is null)
        {
            throw new ArgumentNullException(nameof(hijri));
        }

        bool isEnglish = IsEnglish(language);
        string monthName = isEnglish
            ? (!string.IsNullOrWhiteSpace(hijri.MonthNameEn) ? hijri.MonthNameEn : ResolveMonthName(hijri.Month, EnglishMonths))
            : (!string.IsNullOrWhiteSpace(hijri.MonthNameId) ? hijri.MonthNameId : ResolveMonthName(hijri.Month, IndonesianMonths));

        string suffix = isEnglish ? "AH" : "H";
        return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}", hijri.Day, monthName, hijri.Year, suffix);
    }

    public static string FormatMasehi(DateTime date, string language)
    {
        bool isEnglish = IsEnglish(language);
        string dayName = (isEnglish ? EnglishDays : IndonesianDays)[(int)date.DayOfWeek];
        string monthName = (isEnglish ? EnglishMasehiMonths : IndonesianMasehiMonths)[date.Month - 1];

        return string.Format(CultureInfo.InvariantCulture, "{0}, {1} {2} {3}", dayName, date.Day, monthName, date.Year);
    }

    private static bool IsEnglish(string? language) =>
        string.Equals(language?.Trim(), "en", StringComparison.OrdinalIgnoreCase);

    private static string ResolveMonthName(int month, string[] names) =>
        month >= 1 && month <= 12 ? names[month - 1] : string.Empty;
}
