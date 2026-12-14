using System;
using System.Collections.Generic;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Calculation;

public static class AstronomicalPrayerCalculator
{
    private const double DegToRad = Math.PI / 180.0;
    private const double RadToDeg = 180.0 / Math.PI;
    private const double SunriseDepressionDeg = -0.8333;
    private const double DhuhaAltitudeDeg = 4.5;
    private const double DhuhaFallbackMinutes = 28.0;
    private const double ImsakOffsetMinutes = 10.0;

    private readonly struct MethodParams
    {
        public MethodParams(double fajrAngle, double ishaAngle, double ishaFixedMinutesAfterMaghrib, int ikhtiyatMinutes, int syuruqSafetyMinutes)
        {
            FajrAngle = fajrAngle;
            IshaAngle = ishaAngle;
            IshaFixedMinutesAfterMaghrib = ishaFixedMinutesAfterMaghrib;
            IkhtiyatMinutes = ikhtiyatMinutes;
            SyuruqSafetyMinutes = syuruqSafetyMinutes;
        }

        public double FajrAngle { get; }
        public double IshaAngle { get; }
        public double IshaFixedMinutesAfterMaghrib { get; }
        public int IkhtiyatMinutes { get; }
        public int SyuruqSafetyMinutes { get; }
    }

    public static DailyPrayerSchedule CalculateDay(
        DateTime date,
        LocationInfo location,
        CalculationMethod method,
        int manualOffsetMinutes = 0)
    {
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }

        MethodParams parameters = GetMethodParams(method);
        double timezoneHours = location.UtcOffsetMinutes / 60.0;
        double baseJulianDay = ComputeJulianDayZeroUt(date.Year, date.Month, date.Day);

        // Two-pass evaluation at approximate prayer hours reduces solar drift to seconds.
        double syuruqHours = TryComputeSunAngleTime(baseJulianDay, 6.0, timezoneHours, location.Latitude, location.Longitude, SunriseDepressionDeg, isBeforeNoon: true) ?? 6.0;
        double dzuhurHours = ComputeMidDay(baseJulianDay, 12.0, timezoneHours, location.Longitude);
        double asharHours = ComputeAsrTime(baseJulianDay, 15.0, timezoneHours, location.Latitude, location.Longitude, shadowFactor: 1.0);
        double maghribHours = TryComputeSunAngleTime(baseJulianDay, 18.0, timezoneHours, location.Latitude, location.Longitude, SunriseDepressionDeg, isBeforeNoon: false) ?? 18.0;

        double nightDurationHours = (syuruqHours + 24.0) - maghribHours;
        double fajrHours = TryComputeSunAngleTime(baseJulianDay, 5.0, timezoneHours, location.Latitude, location.Longitude, -parameters.FajrAngle, isBeforeNoon: true)
                         ?? (syuruqHours - (parameters.FajrAngle / 60.0) * nightDurationHours);

        double? dhuhaAngleHours = TryComputeSunAngleTime(baseJulianDay, 6.5, timezoneHours, location.Latitude, location.Longitude, DhuhaAltitudeDeg, isBeforeNoon: true);
        double dhuhaHours = dhuhaAngleHours ?? (syuruqHours + DhuhaFallbackMinutes / 60.0);

        int offset = AppSettings.ClampManualOffset(manualOffsetMinutes);

        TimeSpan subuh = RoundToMinute(fajrHours * 60.0 + parameters.IkhtiyatMinutes + offset);
        TimeSpan syuruq = RoundToMinute(syuruqHours * 60.0 + parameters.SyuruqSafetyMinutes);
        TimeSpan dhuha = RoundToMinute(dhuhaHours * 60.0);
        TimeSpan dzuhur = RoundToMinute(dzuhurHours * 60.0 + parameters.IkhtiyatMinutes + offset);
        TimeSpan ashar = RoundToMinute(asharHours * 60.0 + parameters.IkhtiyatMinutes + offset);
        TimeSpan maghrib = RoundToMinute(maghribHours * 60.0 + parameters.IkhtiyatMinutes + offset);

        TimeSpan isya;
        if (parameters.IshaFixedMinutesAfterMaghrib > 0)
        {
            isya = RoundToMinute(maghrib.TotalMinutes + parameters.IshaFixedMinutesAfterMaghrib);
        }
        else
        {
            double isyaHours = TryComputeSunAngleTime(baseJulianDay, 19.0, timezoneHours, location.Latitude, location.Longitude, -parameters.IshaAngle, isBeforeNoon: false)
                             ?? (maghribHours + (parameters.IshaAngle / 60.0) * nightDurationHours);
            isya = RoundToMinute(isyaHours * 60.0 + parameters.IkhtiyatMinutes + offset);
        }

        TimeSpan imsak = RoundToMinute(subuh.TotalMinutes - ImsakOffsetMinutes);

        return new DailyPrayerSchedule
        {
            Date = date.Date,
            Imsak = imsak,
            Subuh = subuh,
            Syuruq = syuruq,
            Dhuha = dhuha,
            Dzuhur = dzuhur,
            Ashar = ashar,
            Maghrib = maghrib,
            Isya = isya,
            HijriDate = HijriDateFormatter.FromGregorian(date),
            Source = ScheduleSource.OfflineHisab,
            FromCache = false
        };
    }

    public static IReadOnlyList<DailyPrayerSchedule> CalculateMonth(
        int year,
        int month,
        LocationInfo location,
        CalculationMethod method)
    {
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }

        int daysInMonth = DateTime.DaysInMonth(year, month);
        var schedules = new List<DailyPrayerSchedule>(daysInMonth);

        for (int day = 1; day <= daysInMonth; day++)
        {
            schedules.Add(CalculateDay(new DateTime(year, month, day), location, method));
        }

        return schedules;
    }

    private static MethodParams GetMethodParams(CalculationMethod method) => method switch
    {
        CalculationMethod.KemenagRI => new MethodParams(20.0, 18.0, 0, ikhtiyatMinutes: 2, syuruqSafetyMinutes: -2),
        CalculationMethod.Muhammadiyah => new MethodParams(18.0, 18.0, 0, ikhtiyatMinutes: 0, syuruqSafetyMinutes: 0),
        CalculationMethod.MWL => new MethodParams(18.0, 17.0, 0, ikhtiyatMinutes: 0, syuruqSafetyMinutes: 0),
        CalculationMethod.UmmAlQura => new MethodParams(18.5, 0, 90.0, ikhtiyatMinutes: 0, syuruqSafetyMinutes: 0),
        CalculationMethod.ISNA => new MethodParams(15.0, 15.0, 0, ikhtiyatMinutes: 0, syuruqSafetyMinutes: 0),
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown calculation method.")
    };

    private static double ComputeJulianDayZeroUt(int year, int month, int day)
    {
        if (month <= 2)
        {
            year -= 1;
            month += 12;
        }

        int a = year / 100;
        int b = 2 - a + (a / 4);
        return Math.Floor(365.25 * (year + 4716))
             + Math.Floor(30.6001 * (month + 1))
             + day + b - 1524.5;
    }

    private static void ComputeSunPosition(double julianDay, out double declinationDeg, out double equationOfTimeHours)
    {
        double d = julianDay - 2451545.0;
        double g = FixAngle(357.529 + 0.98560028 * d);
        double q = FixAngle(280.459 + 0.98564736 * d);
        double l = FixAngle(q + 1.915 * SinDeg(g) + 0.020 * SinDeg(2.0 * g));
        double e = 23.439 - 0.00000036 * d;

        double raHours = FixHour(Atan2Deg(CosDeg(e) * SinDeg(l), CosDeg(l)) / 15.0);
        declinationDeg = AsinDeg(SinDeg(e) * SinDeg(l));

        // Wrap difference into [-12, 12] to prevent a 24-hour jump near the vernal equinox.
        double eqt = q / 15.0 - raHours;
        if (eqt > 12.0)
        {
            eqt -= 24.0;
        }
        else if (eqt < -12.0)
        {
            eqt += 24.0;
        }

        equationOfTimeHours = eqt;
    }

    private static double ComputeMidDay(double baseJulianDay, double initialHours, double timezoneHours, double longitude)
    {
        double noon = EvaluateMidDay(baseJulianDay + (initialHours - timezoneHours) / 24.0, timezoneHours, longitude);
        return EvaluateMidDay(baseJulianDay + (noon - timezoneHours) / 24.0, timezoneHours, longitude);
    }

    private static double EvaluateMidDay(double julianDay, double timezoneHours, double longitude)
    {
        ComputeSunPosition(julianDay, out _, out double eqt);
        return 12.0 + timezoneHours - longitude / 15.0 - eqt;
    }

    private static double? TryComputeSunAngleTime(
        double baseJulianDay,
        double initialHours,
        double timezoneHours,
        double latitude,
        double longitude,
        double altitudeDeg,
        bool isBeforeNoon)
    {
        double? firstPass = TryEvaluateSunAngleTime(
            baseJulianDay + (initialHours - timezoneHours) / 24.0,
            timezoneHours,
            latitude,
            longitude,
            altitudeDeg,
            isBeforeNoon);

        if (firstPass is null)
        {
            return null;
        }

        return TryEvaluateSunAngleTime(
            baseJulianDay + (firstPass.Value - timezoneHours) / 24.0,
            timezoneHours,
            latitude,
            longitude,
            altitudeDeg,
            isBeforeNoon);
    }

    private static double? TryEvaluateSunAngleTime(
        double julianDay,
        double timezoneHours,
        double latitude,
        double longitude,
        double altitudeDeg,
        bool isBeforeNoon)
    {
        ComputeSunPosition(julianDay, out double decl, out double eqt);
        double noon = 12.0 + timezoneHours - longitude / 15.0 - eqt;

        double cosH = (SinDeg(altitudeDeg) - SinDeg(latitude) * SinDeg(decl))
                    / (CosDeg(latitude) * CosDeg(decl));

        if (!(cosH >= -1.0 && cosH <= 1.0))
        {
            return null;
        }

        double hourAngleHours = AcosDeg(cosH) / 15.0;
        return isBeforeNoon ? noon - hourAngleHours : noon + hourAngleHours;
    }

    private static double ComputeAsrTime(
        double baseJulianDay,
        double initialHours,
        double timezoneHours,
        double latitude,
        double longitude,
        double shadowFactor)
    {
        double firstPass = EvaluateAsrTime(baseJulianDay + (initialHours - timezoneHours) / 24.0, timezoneHours, latitude, longitude, shadowFactor);
        return EvaluateAsrTime(baseJulianDay + (firstPass - timezoneHours) / 24.0, timezoneHours, latitude, longitude, shadowFactor);
    }

    private static double EvaluateAsrTime(
        double julianDay,
        double timezoneHours,
        double latitude,
        double longitude,
        double shadowFactor)
    {
        ComputeSunPosition(julianDay, out double decl, out double eqt);
        double noon = 12.0 + timezoneHours - longitude / 15.0 - eqt;
        double asrAltitudeDeg = AtanDeg(1.0 / (shadowFactor + TanDeg(Math.Abs(latitude - decl))));

        double cosH = (SinDeg(asrAltitudeDeg) - SinDeg(latitude) * SinDeg(decl))
                    / (CosDeg(latitude) * CosDeg(decl));

        cosH = Math.Max(-1.0, Math.Min(1.0, cosH));
        double hourAngleHours = AcosDeg(cosH) / 15.0;
        return noon + hourAngleHours;
    }

    private static TimeSpan RoundToMinute(double totalMinutes)
    {
        double rounded = Math.Round(totalMinutes, MidpointRounding.AwayFromZero);
        double normalized = ((rounded % 1440.0) + 1440.0) % 1440.0;
        return TimeSpan.FromMinutes(normalized);
    }

    private static double FixAngle(double angle)
    {
        double a = angle % 360.0;
        return a < 0 ? a + 360.0 : a;
    }

    private static double FixHour(double hour)
    {
        double h = hour % 24.0;
        return h < 0 ? h + 24.0 : h;
    }

    private static double SinDeg(double deg) => Math.Sin(deg * DegToRad);
    private static double CosDeg(double deg) => Math.Cos(deg * DegToRad);
    private static double TanDeg(double deg) => Math.Tan(deg * DegToRad);
    private static double AsinDeg(double x) => Math.Asin(x) * RadToDeg;
    private static double AcosDeg(double x) => Math.Acos(x) * RadToDeg;
    private static double AtanDeg(double x) => Math.Atan(x) * RadToDeg;
    private static double Atan2Deg(double y, double x) => Math.Atan2(y, x) * RadToDeg;
}
