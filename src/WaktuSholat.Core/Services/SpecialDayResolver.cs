using System;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Localization;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Services;

public static class SpecialDayResolver
{
    public static HijriDateInfo ResolveEffectiveHijriDate(
        DateTime gregorianDate,
        HijriDateInfo? scheduleHijri,
        int hijriOffsetDays)
    {
        int clampedOffset = AppSettings.ClampHijriOffset(hijriOffsetDays);
        if (clampedOffset == 0 && scheduleHijri is not null)
        {
            return scheduleHijri;
        }

        return HijriDateFormatter.FromGregorian(gregorianDate.Date.AddDays(clampedOffset));
    }

    public static EidPrayerType ResolveEidPrayer(HijriDateInfo? hijri)
    {
        if (hijri is null)
        {
            return EidPrayerType.None;
        }

        if (hijri.Month == 10 && hijri.Day == 1)
        {
            return EidPrayerType.Idulfitri;
        }

        if (hijri.Month == 12 && hijri.Day == 10)
        {
            return EidPrayerType.Iduladha;
        }

        return EidPrayerType.None;
    }

    public static bool IsFridayPrayer(DateTime date, AppSettings? settings) =>
        settings is not null && settings.FridayModeEnabled && date.DayOfWeek == DayOfWeek.Friday;

    public static string ResolvePrayerLabel(
        PrayerName prayer,
        DateTime date,
        HijriDateInfo? effectiveHijri,
        AppSettings? settings,
        string language)
    {
        if (prayer == PrayerName.Dzuhur && IsFridayPrayer(date, settings))
        {
            return Strings.Get("PrayerFriday", language);
        }

        if (prayer == PrayerName.Dhuha)
        {
            return ResolveEidPrayer(effectiveHijri) switch
            {
                EidPrayerType.Idulfitri => Strings.Get("PrayerEidFitr", language),
                EidPrayerType.Iduladha => Strings.Get("PrayerEidAdha", language),
                _ => Strings.PrayerLabel(prayer, language)
            };
        }

        return Strings.PrayerLabel(prayer, language);
    }
}
