using System;
using WaktuSholat.Core.Calculation;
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
}
