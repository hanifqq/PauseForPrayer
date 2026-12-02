using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Providers;

public sealed class AladhanClient
{
    private const string EndpointTemplate =
        "https://api.aladhan.com/v1/calendar/{0:D4}/{1:D2}?latitude={2}&longitude={3}&{4}";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

    private readonly HttpClient _httpClient;

    static AladhanClient()
    {
        ProviderHttpHelper.EnsureTls12();
    }

    public AladhanClient(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public async Task<IReadOnlyList<DailyPrayerSchedule>> GetMonthlyScheduleAsync(
        LocationInfo location,
        CalculationMethod method,
        int year,
        int month,
        CancellationToken ct = default)
    {
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }

        if (year < 1 || year > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year));
        }

        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month));
        }

        string url = string.Format(
            CultureInfo.InvariantCulture,
            EndpointTemplate,
            year,
            month,
            location.Latitude.ToString(CultureInfo.InvariantCulture),
            location.Longitude.ToString(CultureInfo.InvariantCulture),
            BuildMethodQuery(method));

        AladhanResponseDto? payload = await ProviderHttpHelper
            .GetJsonAsync<AladhanResponseDto>(_httpClient, url, RequestTimeout, ct)
            .ConfigureAwait(false);

        if (payload is null || payload.Code != 200 || payload.Data is null || payload.Data.Length == 0)
        {
            throw new InvalidOperationException("Aladhan API returned an invalid or empty schedule.");
        }

        var schedules = new List<DailyPrayerSchedule>(payload.Data.Length);
        foreach (AladhanDayDto entry in payload.Data)
        {
            if (entry?.Timings is null || entry.Date?.Gregorian is null)
            {
                continue;
            }

            DateTime date = ParseGregorianDate(entry.Date.Gregorian.Date);
            TimeSpan subuh = ProviderHttpHelper.ParsePrayerTime(entry.Timings.Fajr, "Fajr");
            TimeSpan syuruq = ProviderHttpHelper.ParsePrayerTime(entry.Timings.Sunrise, "Sunrise");
            TimeSpan dzuhur = ProviderHttpHelper.ParsePrayerTime(entry.Timings.Dhuhr, "Dhuhr");
            TimeSpan ashar = ProviderHttpHelper.ParsePrayerTime(entry.Timings.Asr, "Asr");
            TimeSpan maghrib = ProviderHttpHelper.ParsePrayerTime(entry.Timings.Maghrib, "Maghrib");
            TimeSpan isya = ProviderHttpHelper.ParsePrayerTime(entry.Timings.Isha, "Isha");

            TimeSpan imsak = ProviderHttpHelper.TryParsePrayerTime(entry.Timings.Imsak, out TimeSpan parsedImsak)
                ? parsedImsak
                : subuh - TimeSpan.FromMinutes(10);

            TimeSpan dhuha = ProviderHttpHelper.TryParsePrayerTime(entry.Timings.Dhuha, out TimeSpan parsedDhuha)
                ? parsedDhuha
                : syuruq + TimeSpan.FromMinutes(28);

            HijriDateInfo hijri = ParseHijriDate(entry.Date.Hijri, date);

            schedules.Add(new DailyPrayerSchedule
            {
                Date = date,
                Imsak = imsak,
                Subuh = subuh,
                Syuruq = syuruq,
                Dhuha = dhuha,
                Dzuhur = dzuhur,
                Ashar = ashar,
                Maghrib = maghrib,
                Isya = isya,
                HijriDate = hijri,
                Source = ScheduleSource.AladhanApi,
                FromCache = false
            });
        }

        if (schedules.Count == 0)
        {
            throw new InvalidOperationException("Aladhan API returned no valid schedule entries.");
        }

        schedules.Sort((a, b) => a.Date.CompareTo(b.Date));
        return schedules.AsReadOnly();
    }

    private static string BuildMethodQuery(CalculationMethod method) => method switch
    {
        CalculationMethod.KemenagRI => "method=20",
        CalculationMethod.Muhammadiyah => "method=99&methodSettings=18,null,18",
        CalculationMethod.MWL => "method=3",
        CalculationMethod.UmmAlQura => "method=4",
        CalculationMethod.ISNA => "method=2",
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown calculation method.")
    };

    private static DateTime ParseGregorianDate(string? raw)
    {
        if (!string.IsNullOrWhiteSpace(raw)
            && DateTime.TryParseExact(
                raw!.Trim(),
                new[] { "dd-MM-yyyy", "yyyy-MM-dd" },
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime parsed))
        {
            return parsed.Date;
        }

        throw new FormatException($"Invalid Aladhan Gregorian date: '{raw}'.");
    }

    private static HijriDateInfo ParseHijriDate(AladhanHijriDto? hijri, DateTime fallbackGregorian)
    {
        if (hijri is not null
            && int.TryParse(hijri.Day, NumberStyles.Integer, CultureInfo.InvariantCulture, out int day)
            && int.TryParse(hijri.Year, NumberStyles.Integer, CultureInfo.InvariantCulture, out int year)
            && hijri.Month is not null
            && hijri.Month.Number >= 1
            && hijri.Month.Number <= 12)
        {
            int month = hijri.Month.Number;
            string monthNameId = ExtractMonthNameFromFormatter(month, "id");
            string monthNameEn = !string.IsNullOrWhiteSpace(hijri.Month.En)
                ? hijri.Month.En!.Trim()
                : ExtractMonthNameFromFormatter(month, "en");

            return new HijriDateInfo
            {
                Day = day,
                Month = month,
                Year = year,
                MonthNameEn = monthNameEn,
                MonthNameId = monthNameId
            };
        }

        return HijriDateFormatter.FromGregorian(fallbackGregorian);
    }

    private static string ExtractMonthNameFromFormatter(int month, string language)
    {
        // Reuse HijriDateFormatter month tables without duplicating localized arrays.
        string formatted = HijriDateFormatter.Format(
            new HijriDateInfo { Day = 1, Month = month, Year = 1448 },
            language);

        const string prefix = "1 ";
        string suffix = string.Equals(language, "en", StringComparison.OrdinalIgnoreCase)
            ? " 1448 AH"
            : " 1448 H";

        if (formatted.StartsWith(prefix, StringComparison.Ordinal)
            && formatted.EndsWith(suffix, StringComparison.Ordinal))
        {
            return formatted.Substring(prefix.Length, formatted.Length - prefix.Length - suffix.Length);
        }

        return string.Empty;
    }

    [DataContract]
    private sealed class AladhanResponseDto
    {
        [DataMember(Name = "code")]
        public int Code { get; set; }

        [DataMember(Name = "data")]
        public AladhanDayDto[]? Data { get; set; }
    }

    [DataContract]
    private sealed class AladhanDayDto
    {
        [DataMember(Name = "timings")]
        public AladhanTimingsDto? Timings { get; set; }

        [DataMember(Name = "date")]
        public AladhanDateDto? Date { get; set; }
    }

    [DataContract]
    private sealed class AladhanTimingsDto
    {
        [DataMember(Name = "Fajr")]
        public string? Fajr { get; set; }

        [DataMember(Name = "Sunrise")]
        public string? Sunrise { get; set; }

        [DataMember(Name = "Dhuha")]
        public string? Dhuha { get; set; }

        [DataMember(Name = "Dhuhr")]
        public string? Dhuhr { get; set; }

        [DataMember(Name = "Asr")]
        public string? Asr { get; set; }

        [DataMember(Name = "Maghrib")]
        public string? Maghrib { get; set; }

        [DataMember(Name = "Isha")]
        public string? Isha { get; set; }

        [DataMember(Name = "Imsak")]
        public string? Imsak { get; set; }
    }

    [DataContract]
    private sealed class AladhanDateDto
    {
        [DataMember(Name = "gregorian")]
        public AladhanGregorianDto? Gregorian { get; set; }

        [DataMember(Name = "hijri")]
        public AladhanHijriDto? Hijri { get; set; }
    }

    [DataContract]
    private sealed class AladhanGregorianDto
    {
        [DataMember(Name = "date")]
        public string? Date { get; set; }
    }

    [DataContract]
    private sealed class AladhanHijriDto
    {
        [DataMember(Name = "day")]
        public string? Day { get; set; }

        [DataMember(Name = "month")]
        public AladhanHijriMonthDto? Month { get; set; }

        [DataMember(Name = "year")]
        public string? Year { get; set; }
    }

    [DataContract]
    private sealed class AladhanHijriMonthDto
    {
        [DataMember(Name = "number")]
        public int Number { get; set; }

        [DataMember(Name = "en")]
        public string? En { get; set; }
    }
}
