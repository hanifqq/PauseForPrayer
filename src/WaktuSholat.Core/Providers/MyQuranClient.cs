using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Providers;

public sealed class MyQuranClient
{
    private const string EndpointTemplate = "https://api.myquran.com/v2/sholat/jadwal/{0}/{1:D4}/{2:D2}";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

    private readonly HttpClient _httpClient;

    static MyQuranClient()
    {
        ProviderHttpHelper.EnsureTls12();
    }

    public MyQuranClient(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public async Task<IReadOnlyList<DailyPrayerSchedule>> GetMonthlyScheduleAsync(
        string cityId,
        int year,
        int month,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cityId))
        {
            throw new ArgumentException("City ID cannot be empty.", nameof(cityId));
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
            Uri.EscapeDataString(cityId.Trim()),
            year,
            month);

        MyQuranResponseDto? payload = await ProviderHttpHelper
            .GetJsonAsync<MyQuranResponseDto>(_httpClient, url, RequestTimeout, ct)
            .ConfigureAwait(false);

        if (payload is null || !payload.Status || payload.Data?.Jadwal is null || payload.Data.Jadwal.Length == 0)
        {
            throw new InvalidOperationException("MyQuran API returned an invalid or empty schedule.");
        }

        var schedules = new List<DailyPrayerSchedule>(payload.Data.Jadwal.Length);
        foreach (MyQuranDayDto entry in payload.Data.Jadwal)
        {
            if (entry is null)
            {
                continue;
            }

            DateTime date = ParseDate(entry);
            TimeSpan subuh = ProviderHttpHelper.ParsePrayerTime(entry.Subuh, "subuh");
            TimeSpan syuruq = ProviderHttpHelper.ParsePrayerTime(entry.Terbit, "terbit");
            TimeSpan dzuhur = ProviderHttpHelper.ParsePrayerTime(entry.Dzuhur, "dzuhur");
            TimeSpan ashar = ProviderHttpHelper.ParsePrayerTime(entry.Ashar, "ashar");
            TimeSpan maghrib = ProviderHttpHelper.ParsePrayerTime(entry.Maghrib, "maghrib");
            TimeSpan isya = ProviderHttpHelper.ParsePrayerTime(entry.Isya, "isya");

            TimeSpan imsak = ProviderHttpHelper.TryParsePrayerTime(entry.Imsak, out TimeSpan parsedImsak)
                ? parsedImsak
                : subuh - TimeSpan.FromMinutes(10);

            TimeSpan dhuha = ProviderHttpHelper.TryParsePrayerTime(entry.Dhuha, out TimeSpan parsedDhuha)
                ? parsedDhuha
                : syuruq + TimeSpan.FromMinutes(28);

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
                HijriDate = HijriDateFormatter.FromGregorian(date),
                Source = ScheduleSource.KemenagApi,
                FromCache = false
            });
        }

        if (schedules.Count == 0)
        {
            throw new InvalidOperationException("MyQuran API returned no valid schedule entries.");
        }

        schedules.Sort((a, b) => a.Date.CompareTo(b.Date));
        return schedules.AsReadOnly();
    }

    private static DateTime ParseDate(MyQuranDayDto entry)
    {
        if (!string.IsNullOrWhiteSpace(entry.Date)
            && DateTime.TryParseExact(
                entry.Date!.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime isoDate))
        {
            return isoDate.Date;
        }

        if (!string.IsNullOrWhiteSpace(entry.Tanggal))
        {
            string raw = entry.Tanggal!.Trim();
            int commaIndex = raw.LastIndexOf(',');
            string datePart = commaIndex >= 0 ? raw.Substring(commaIndex + 1).Trim() : raw;
            if (DateTime.TryParseExact(
                datePart,
                "dd/MM/yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime slashDate))
            {
                return slashDate.Date;
            }
        }

        throw new FormatException($"Invalid MyQuran date entry: '{entry.Date ?? entry.Tanggal}'.");
    }

    [DataContract]
    private sealed class MyQuranResponseDto
    {
        [DataMember(Name = "status")]
        public bool Status { get; set; }

        [DataMember(Name = "data")]
        public MyQuranDataDto? Data { get; set; }
    }

    [DataContract]
    private sealed class MyQuranDataDto
    {
        [DataMember(Name = "jadwal")]
        public MyQuranDayDto[]? Jadwal { get; set; }
    }

    [DataContract]
    private sealed class MyQuranDayDto
    {
        [DataMember(Name = "tanggal")]
        public string? Tanggal { get; set; }

        [DataMember(Name = "imsak")]
        public string? Imsak { get; set; }

        [DataMember(Name = "subuh")]
        public string? Subuh { get; set; }

        [DataMember(Name = "terbit")]
        public string? Terbit { get; set; }

        [DataMember(Name = "dhuha")]
        public string? Dhuha { get; set; }

        [DataMember(Name = "dzuhur")]
        public string? Dzuhur { get; set; }

        [DataMember(Name = "ashar")]
        public string? Ashar { get; set; }

        [DataMember(Name = "maghrib")]
        public string? Maghrib { get; set; }

        [DataMember(Name = "isya")]
        public string? Isya { get; set; }

        [DataMember(Name = "date")]
        public string? Date { get; set; }
    }
}

internal static class ProviderHttpHelper
{
    private static readonly char[] TimeSplitChars = { ' ', '\t', '(' };
    private static readonly string[] TimeFormats = { @"hh\:mm", @"h\:mm" };

    public static void EnsureTls12()
    {
        // .NET Framework 4.8 defaults to TLS 1.0 unless TLS 1.2 is explicitly enabled.
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
    }

    public static async Task<T?> GetJsonAsync<T>(
        HttpClient httpClient,
        string url,
        TimeSpan timeout,
        CancellationToken ct) where T : class
    {
        // Use a per-request linked token so shared HttpClient.Timeout is never mutated after first use.
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        using HttpResponseMessage response = await httpClient.GetAsync(url, timeoutCts.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        using Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        var serializer = new DataContractJsonSerializer(typeof(T));
        return serializer.ReadObject(stream) as T;
    }

    public static TimeSpan ParsePrayerTime(string? raw, string fieldName)
    {
        if (!TryParsePrayerTime(raw, out TimeSpan parsed))
        {
            throw new FormatException($"Invalid time value for {fieldName}: '{raw}'.");
        }

        return parsed;
    }

    public static bool TryParsePrayerTime(string? raw, out TimeSpan time)
    {
        time = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string[] tokens = raw!.Trim().Split(TimeSplitChars, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return false;
        }

        return TimeSpan.TryParseExact(tokens[0], TimeFormats, CultureInfo.InvariantCulture, out time);
    }
}
