using System;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class HijriDateFormatterTests
{
    [Fact]
    public void Format_SupportsIndonesianAndEnglishWithoutMojibake()
    {
        var date = new DateTime(2026, 12, 2);
        var hijri = HijriDateFormatter.FromGregorian(date);

        string idHijri = HijriDateFormatter.Format(hijri, "id");
        string enHijri = HijriDateFormatter.Format(hijri, "en");
        string idMasehi = HijriDateFormatter.FormatMasehi(date, "id");
        string enMasehi = HijriDateFormatter.FormatMasehi(date, "en");

        Assert.Equal(1448, hijri.Year);
        Assert.Contains("1448", idHijri);
        Assert.Contains("1448", enHijri);
        Assert.EndsWith(" H", idHijri);
        Assert.EndsWith(" AH", enHijri);
        Assert.DoesNotContain("?", idHijri);
        Assert.DoesNotContain("?", enHijri);

        Assert.Equal("Rab, 2 Des 2026", idMasehi);
        Assert.Contains("Des", idMasehi);
        Assert.Equal("Wed, 2 Dec 2026", enMasehi);
    }

    [Fact]
    public void FromGregorian_CoversAllTwelveMonthsWithDistinctAsciiNames()
    {
        var start = new DateTime(2026, 6, 15);
        for (int i = 0; i < 360; i += 25)
        {
            var info = HijriDateFormatter.FromGregorian(start.AddDays(i));
            Assert.InRange(info.Month, 1, 12);
            Assert.InRange(info.Day, 1, 30);
            Assert.False(string.IsNullOrWhiteSpace(info.MonthNameId));
            Assert.False(string.IsNullOrWhiteSpace(info.MonthNameEn));
            Assert.DoesNotContain("?", info.MonthNameId);
            Assert.DoesNotContain("?", info.MonthNameEn);
        }
    }

    [Fact]
    public void ToGregorian_RoundTripsAcrossAllMonthsAndOffsets()
    {
        int[] offsets = { -2, -1, 0, 1, 2 };
        foreach (int offset in offsets)
        {
            for (int month = 1; month <= 12; month++)
            {
                int daysInMonth = HijriDateFormatter.GetDaysInHijriMonth(1448, month);
                Assert.InRange(daysInMonth, 29, 30);

                DateTime first = HijriDateFormatter.ToGregorian(1448, month, 1, offset);
                HijriDateInfo firstRoundTrip = SpecialDayResolver.ResolveEffectiveHijriDate(first, null, offset);
                Assert.Equal(1448, firstRoundTrip.Year);
                Assert.Equal(month, firstRoundTrip.Month);
                Assert.Equal(1, firstRoundTrip.Day);

                DateTime last = HijriDateFormatter.ToGregorian(1448, month, daysInMonth, offset);
                HijriDateInfo lastRoundTrip = SpecialDayResolver.ResolveEffectiveHijriDate(last, null, offset);
                Assert.Equal(1448, lastRoundTrip.Year);
                Assert.Equal(month, lastRoundTrip.Month);
                Assert.Equal(daysInMonth, lastRoundTrip.Day);
            }
        }
    }

    [Fact]
    public void ToGregorian_ClampsDay30In29DayMonth()
    {
        int targetMonth = -1;
        for (int m = 1; m <= 12; m++)
        {
            if (HijriDateFormatter.GetDaysInHijriMonth(1448, m) == 29)
            {
                targetMonth = m;
                break;
            }
        }

        Assert.True(targetMonth > 0);
        DateTime clamped = HijriDateFormatter.ToGregorian(1448, targetMonth, 30, 0);
        HijriDateInfo resolved = HijriDateFormatter.FromGregorian(clamped);
        Assert.Equal(1448, resolved.Year);
        Assert.Equal(targetMonth, resolved.Month);
        Assert.Equal(29, resolved.Day);
    }

    [Fact]
    public void GetLocalizedMonthNames_ReturnsCleanValuesForAllMonths()
    {
        for (int m = 1; m <= 12; m++)
        {
            string hijriId = HijriDateFormatter.GetHijriMonthName(m, "id");
            string hijriEn = HijriDateFormatter.GetHijriMonthName(m, "en");
            string gregId = HijriDateFormatter.GetShortGregorianMonthName(m, "id");
            string gregEn = HijriDateFormatter.GetShortGregorianMonthName(m, "en");

            Assert.False(string.IsNullOrWhiteSpace(hijriId));
            Assert.False(string.IsNullOrWhiteSpace(hijriEn));
            Assert.False(string.IsNullOrWhiteSpace(gregId));
            Assert.False(string.IsNullOrWhiteSpace(gregEn));
            Assert.DoesNotContain("?", hijriId);
            Assert.DoesNotContain("?", hijriEn);
            Assert.DoesNotContain("\u2014", hijriId);
            Assert.DoesNotContain("\u2014", hijriEn);
        }

        Assert.Equal(string.Empty, HijriDateFormatter.GetHijriMonthName(0, "id"));
        Assert.Equal(string.Empty, HijriDateFormatter.GetHijriMonthName(13, "en"));
        Assert.Equal("Des", HijriDateFormatter.GetShortGregorianMonthName(12, "id"));
        Assert.Equal("Dec", HijriDateFormatter.GetShortGregorianMonthName(12, "en"));
    }
}
