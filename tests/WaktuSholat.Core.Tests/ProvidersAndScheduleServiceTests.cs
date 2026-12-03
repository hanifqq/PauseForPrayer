using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Data;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Providers;
using WaktuSholat.Core.Services;
using WaktuSholat.Core.Storage;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class ProvidersAndScheduleServiceTests
{
    [Fact]
    public async Task MyQuranClient_ParsesMonthlyResponseCorrectly()
    {
        string? capturedUri = null;
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            capturedUri = req.RequestUri?.ToString();
            const string json = """
                {
                  "status": true,
                  "data": {
                    "id": "1301",
                    "lokasi": "KOTA JAKARTA",
                    "daerah": "DKI JAKARTA",
                    "jadwal": [
                      {
                        "tanggal": "Selasa, 01/12/2026",
                        "imsak": "03:55",
                        "subuh": "04:05",
                        "terbit": "05:24",
                        "dhuha": "05:52",
                        "dzuhur": "11:42",
                        "ashar": "15:08",
                        "maghrib": "17:55",
                        "isya": "19:10",
                        "date": "2026-12-01"
                      }
                    ]
                  }
                }
                """;
            return Task.FromResult(JsonResponse(json));
        });

        using var http = new HttpClient(handler);
        var client = new MyQuranClient(http);

        IReadOnlyList<DailyPrayerSchedule> days = await client.GetMonthlyScheduleAsync("1301", 2026, 12);

        Assert.Equal("https://api.myquran.com/v2/sholat/jadwal/1301/2026/12", capturedUri);
        DailyPrayerSchedule day = Assert.Single(days);
        Assert.Equal(new DateTime(2026, 12, 1), day.Date);
        Assert.Equal(new TimeSpan(3, 55, 0), day.Imsak);
        Assert.Equal(new TimeSpan(4, 5, 0), day.Subuh);
        Assert.Equal(new TimeSpan(5, 24, 0), day.Syuruq);
        Assert.Equal(new TimeSpan(5, 52, 0), day.Dhuha);
        Assert.Equal(new TimeSpan(11, 42, 0), day.Dzuhur);
        Assert.Equal(new TimeSpan(15, 8, 0), day.Ashar);
        Assert.Equal(new TimeSpan(17, 55, 0), day.Maghrib);
        Assert.Equal(new TimeSpan(19, 10, 0), day.Isya);
        Assert.Equal(ScheduleSource.KemenagApi, day.Source);
        Assert.False(day.FromCache);

        HijriDateInfo expectedHijri = HijriDateFormatter.FromGregorian(new DateTime(2026, 12, 1));
        Assert.NotNull(day.HijriDate);
        Assert.Equal(expectedHijri.Day, day.HijriDate!.Day);
        Assert.Equal(expectedHijri.Month, day.HijriDate.Month);
        Assert.Equal(expectedHijri.Year, day.HijriDate.Year);
    }

    [Fact]
    public async Task AladhanClient_StripsTimezoneSuffixAndSynthesizesDhuhaWhenMissing()
    {
        string? capturedUri = null;
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            capturedUri = req.RequestUri?.ToString();
            const string json = """
                {
                  "code": 200,
                  "status": "OK",
                  "data": [
                    {
                      "timings": {
                        "Fajr": "04:04 (WIB)",
                        "Sunrise": "05:28 (+07)",
                        "Dhuhr": "11:42 (WIB)",
                        "Asr": "15:08 (WIB)",
                        "Maghrib": "17:55 (WIB)",
                        "Isha": "19:11 (WIB)"
                      },
                      "date": {
                        "gregorian": { "date": "02-12-2026" },
                        "hijri": {
                          "day": "22",
                          "month": { "number": 6, "en": "Jumada al-Akhirah" },
                          "year": "1448"
                        }
                      }
                    }
                  ]
                }
                """;
            return Task.FromResult(JsonResponse(json));
        });

        using var http = new HttpClient(handler);
        var client = new AladhanClient(http);
        LocationInfo jakarta = LocationInfo.JakartaDefault();

        IReadOnlyList<DailyPrayerSchedule> days = await client.GetMonthlyScheduleAsync(jakarta, CalculationMethod.MWL, 2026, 12);

        Assert.NotNull(capturedUri);
        Assert.Contains("api.aladhan.com/v1/calendar/2026/12", capturedUri);
        Assert.Contains("method=3", capturedUri);

        DailyPrayerSchedule day = Assert.Single(days);
        Assert.Equal(new DateTime(2026, 12, 2), day.Date);
        Assert.Equal(new TimeSpan(3, 54, 0), day.Imsak);
        Assert.Equal(new TimeSpan(4, 4, 0), day.Subuh);
        Assert.Equal(new TimeSpan(5, 28, 0), day.Syuruq);
        Assert.Equal(new TimeSpan(5, 56, 0), day.Dhuha);
        Assert.Equal(new TimeSpan(11, 42, 0), day.Dzuhur);
        Assert.Equal(new TimeSpan(15, 8, 0), day.Ashar);
        Assert.Equal(new TimeSpan(17, 55, 0), day.Maghrib);
        Assert.Equal(new TimeSpan(19, 11, 0), day.Isya);
        Assert.Equal(ScheduleSource.AladhanApi, day.Source);
        Assert.False(day.FromCache);

        Assert.NotNull(day.HijriDate);
        Assert.Equal(22, day.HijriDate!.Day);
        Assert.Equal(6, day.HijriDate.Month);
        Assert.Equal(1448, day.HijriDate.Year);
        Assert.Equal("Jumada al-Akhirah", day.HijriDate.MonthNameEn);
        Assert.Equal("Jumadil Akhir", day.HijriDate.MonthNameId);
    }

    [Fact]
    public async Task PrayerScheduleService_RoutesKemenagToMyQuranAndMuhammadiyahToAladhanMethod99()
    {
        string tempDir = CreateTempDir();
        try
        {
            var requestedUris = new List<string>();
            var handler = new StubHttpMessageHandler((req, _) =>
            {
                string uri = req.RequestUri!.ToString();
                requestedUris.Add(uri);

                if (uri.Contains("api.myquran.com", StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(JsonResponse(BuildMyQuranMonthJson(2026, 12)));
                }

                return Task.FromResult(JsonResponse(BuildAladhanMonthJson(2026, 12)));
            });

            using var http = new HttpClient(handler);
            var cache = new MonthlyScheduleCache(tempDir);
            var service = new PrayerScheduleService(cache, new MyQuranClient(http), new AladhanClient(http));
            LocationInfo jakarta = LocationInfo.JakartaDefault();

            DailyPrayerSchedule kemenagPlusTwo = await service.GetDayScheduleAsync(
                new DateTime(2026, 12, 10),
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 2);

            Assert.Single(requestedUris);
            Assert.Contains("api.myquran.com/v2/sholat/jadwal/1301/2026/12", requestedUris[0]);
            Assert.Equal(ScheduleSource.KemenagApi, kemenagPlusTwo.Source);
            Assert.False(kemenagPlusTwo.FromCache);
            Assert.Equal(new TimeSpan(3, 57, 0), kemenagPlusTwo.Imsak);
            Assert.Equal(new TimeSpan(4, 7, 0), kemenagPlusTwo.Subuh);
            Assert.Equal(new TimeSpan(5, 24, 0), kemenagPlusTwo.Syuruq);
            Assert.Equal(new TimeSpan(5, 52, 0), kemenagPlusTwo.Dhuha);
            Assert.Equal(new TimeSpan(11, 44, 0), kemenagPlusTwo.Dzuhur);
            Assert.Equal(new TimeSpan(15, 10, 0), kemenagPlusTwo.Ashar);
            Assert.Equal(new TimeSpan(17, 57, 0), kemenagPlusTwo.Maghrib);
            Assert.Equal(new TimeSpan(19, 12, 0), kemenagPlusTwo.Isya);

            DailyPrayerSchedule kemenagFromCacheMinusThree = await service.GetDayScheduleAsync(
                new DateTime(2026, 12, 10),
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: -3);

            Assert.Single(requestedUris);
            Assert.True(kemenagFromCacheMinusThree.FromCache);
            Assert.Equal(new TimeSpan(3, 52, 0), kemenagFromCacheMinusThree.Imsak);
            Assert.Equal(new TimeSpan(4, 2, 0), kemenagFromCacheMinusThree.Subuh);
            Assert.Equal(new TimeSpan(5, 24, 0), kemenagFromCacheMinusThree.Syuruq);
            Assert.Equal(new TimeSpan(5, 52, 0), kemenagFromCacheMinusThree.Dhuha);
            Assert.Equal(new TimeSpan(11, 39, 0), kemenagFromCacheMinusThree.Dzuhur);

            DailyPrayerSchedule kemenagClampedOffset = await service.GetDayScheduleAsync(
                new DateTime(2026, 12, 10),
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 25);

            Assert.Equal(new TimeSpan(4, 15, 0), kemenagClampedOffset.Subuh);

            DailyPrayerSchedule muhammadiyah = await service.GetDayScheduleAsync(
                new DateTime(2026, 12, 10),
                jakarta,
                CalculationMethod.Muhammadiyah,
                manualOffsetMinutes: 0);

            Assert.Equal(2, requestedUris.Count);
            Assert.Contains("api.aladhan.com/v1/calendar/2026/12", requestedUris[1]);
            Assert.Contains("method=99", requestedUris[1]);
            Assert.Contains("methodSettings=18,null,18", requestedUris[1]);
            Assert.Equal(ScheduleSource.AladhanApi, muhammadiyah.Source);

            var singapore = new LocationInfo
            {
                Name = "Singapore",
                CountryCode = "SG",
                Latitude = 1.3521,
                Longitude = 103.8198,
                UtcOffsetMinutes = 480,
                IsIndonesia = false,
                IsLocationConfirmed = true
            };

            DailyPrayerSchedule abroadKemenag = await service.GetDayScheduleAsync(
                new DateTime(2026, 12, 10),
                singapore,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 0);

            Assert.Equal(3, requestedUris.Count);
            Assert.Contains("api.aladhan.com/v1/calendar/2026/12", requestedUris[2]);
            Assert.Contains("method=20", requestedUris[2]);
            Assert.Equal(ScheduleSource.AladhanApi, abroadKemenag.Source);
        }
        finally
        {
            CleanupDir(tempDir);
        }
    }

    [Fact]
    public async Task PrayerScheduleService_FallsBackToAladhanThenOfflineHisabWhenApisFail()
    {
        string tempDir = CreateTempDir();
        try
        {
            var myQuranFailingHandler = new StubHttpMessageHandler((req, _) =>
            {
                string uri = req.RequestUri!.ToString();
                if (uri.Contains("api.myquran.com", StringComparison.OrdinalIgnoreCase))
                {
                    throw new HttpRequestException("MyQuran down");
                }

                return Task.FromResult(JsonResponse(BuildAladhanMonthJson(2026, 12)));
            });

            using var httpFallback = new HttpClient(myQuranFailingHandler);
            var cache1 = new MonthlyScheduleCache(Path.Combine(tempDir, "c1"));
            var serviceWithAladhanFallback = new PrayerScheduleService(
                cache1,
                new MyQuranClient(httpFallback),
                new AladhanClient(httpFallback));

            LocationInfo jakarta = LocationInfo.JakartaDefault();
            DailyPrayerSchedule fallbackAladhan = await serviceWithAladhanFallback.GetDayScheduleAsync(
                new DateTime(2026, 12, 15),
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 0);

            Assert.Equal(ScheduleSource.AladhanApi, fallbackAladhan.Source);

            var allFailHandler = new StubHttpMessageHandler((_, _) => throw new HttpRequestException("Network blocked"));
            using var httpOffline = new HttpClient(allFailHandler);
            var cache2 = new MonthlyScheduleCache(Path.Combine(tempDir, "c2"));
            var offlineService = new PrayerScheduleService(
                cache2,
                new MyQuranClient(httpOffline),
                new AladhanClient(httpOffline));

            var targetDate = new DateTime(2026, 12, 15);
            DailyPrayerSchedule offline = await offlineService.GetDayScheduleAsync(
                targetDate,
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 1);

            DailyPrayerSchedule expectedHisab = AstronomicalPrayerCalculator.CalculateDay(
                targetDate,
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 1);

            Assert.Equal(ScheduleSource.OfflineHisab, offline.Source);
            Assert.False(offline.FromCache);
            Assert.Equal(expectedHisab.Subuh, offline.Subuh);
            Assert.Equal(expectedHisab.Dzuhur, offline.Dzuhur);
            Assert.Equal(expectedHisab.Isya, offline.Isya);
            Assert.False(cache2.TryLoad(jakarta.CacheKey(), CalculationMethod.KemenagRI, 2026, 12, out _));
        }
        finally
        {
            CleanupDir(tempDir);
        }
    }

    [Fact]
    public async Task PrayerScheduleService_PrefetchesNextMonthNearMonthEnd()
    {
        string tempDir = CreateTempDir();
        try
        {
            var nextMonthRequested = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var handler = new StubHttpMessageHandler((req, _) =>
            {
                string uri = req.RequestUri!.ToString();
                if (uri.Contains("/2026/12", StringComparison.Ordinal))
                {
                    return Task.FromResult(JsonResponse(BuildMyQuranMonthJson(2026, 12)));
                }

                if (uri.Contains("/2027/01", StringComparison.Ordinal))
                {
                    nextMonthRequested.TrySetResult(true);
                    return Task.FromResult(JsonResponse(BuildMyQuranMonthJson(2027, 1)));
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            });

            using var http = new HttpClient(handler);
            var cache = new MonthlyScheduleCache(tempDir);
            var service = new PrayerScheduleService(cache, new MyQuranClient(http), new AladhanClient(http));
            LocationInfo jakarta = LocationInfo.JakartaDefault();

            DailyPrayerSchedule dec30 = await service.GetDayScheduleAsync(
                new DateTime(2026, 12, 30),
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 0);

            Assert.Equal(new DateTime(2026, 12, 30), dec30.Date);

            Task completed = await Task.WhenAny(nextMonthRequested.Task, Task.Delay(3000));
            Assert.Same(nextMonthRequested.Task, completed);

            // Allow cache save to complete right after the HTTP response returns.
            bool cachedNextMonth = false;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                if (cache.TryLoad(jakarta.CacheKey(), CalculationMethod.KemenagRI, 2027, 1, out var janDays)
                    && janDays.Count > 0)
                {
                    cachedNextMonth = true;
                    break;
                }

                await Task.Delay(50);
            }

            Assert.True(cachedNextMonth);
        }
        finally
        {
            CleanupDir(tempDir);
        }
    }

    [Fact]
    public async Task PrayerScheduleService_ForceRefreshBypassesCacheAndPreservesCacheOnFailure()
    {
        string tempDir = CreateTempDir();
        try
        {
            int fetchCount = 0;
            bool shouldFail = false;
            var handler = new StubHttpMessageHandler((_, _) =>
            {
                fetchCount++;
                if (shouldFail)
                {
                    throw new HttpRequestException("Offline");
                }

                return Task.FromResult(JsonResponse(BuildMyQuranMonthJson(2026, 12)));
            });

            using var http = new HttpClient(handler);
            var cache = new MonthlyScheduleCache(tempDir);
            var service = new PrayerScheduleService(cache, new MyQuranClient(http), new AladhanClient(http));
            LocationInfo jakarta = LocationInfo.JakartaDefault();
            var targetDate = new DateTime(2026, 12, 10);

            DailyPrayerSchedule initial = await service.GetDayScheduleAsync(
                targetDate,
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 0);
            Assert.False(initial.FromCache);
            Assert.Equal(1, fetchCount);

            DailyPrayerSchedule cached = await service.GetDayScheduleAsync(
                targetDate,
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 0);
            Assert.True(cached.FromCache);
            Assert.Equal(1, fetchCount);

            ScheduleRefreshResult refreshed = await service.ForceRefreshDayScheduleAsync(
                targetDate,
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 1);
            Assert.True(refreshed.RefreshedOnline);
            Assert.False(refreshed.Schedule.FromCache);
            Assert.Equal(ScheduleSource.KemenagApi, refreshed.Schedule.Source);
            Assert.Equal(2, fetchCount);

            shouldFail = true;
            ScheduleRefreshResult offlineFallback = await service.ForceRefreshDayScheduleAsync(
                targetDate,
                jakarta,
                CalculationMethod.KemenagRI,
                manualOffsetMinutes: 0);
            Assert.False(offlineFallback.RefreshedOnline);
            Assert.True(offlineFallback.Schedule.FromCache);
            Assert.Equal(ScheduleSource.KemenagApi, offlineFallback.Schedule.Source);
        }
        finally
        {
            CleanupDir(tempDir);
        }
    }

    [Fact]
    public async Task IpLocationClient_ReturnsNullOnTimeoutOrProxyBlock_AndSnapsIndonesiaToCatalog()
    {
        var timeoutHandler = new StubHttpMessageHandler((_, _) => throw new TaskCanceledException("Timed out"));
        using var timeoutHttp = new HttpClient(timeoutHandler);
        var timeoutClient = new IpLocationClient(timeoutHttp);

        Assert.Null(await timeoutClient.DetectLocationAsync());

        var proxyBlockHandler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)));
        using var proxyHttp = new HttpClient(proxyBlockHandler);
        var proxyClient = new IpLocationClient(proxyHttp);

        Assert.Null(await proxyClient.DetectLocationAsync());

        LocationInfo jakartaFallback = LocationInfo.JakartaDefault();
        Assert.False(jakartaFallback.IsLocationConfirmed);

        var idHandler = new StubHttpMessageHandler((_, _) =>
        {
            const string json = """
                {
                  "success": true,
                  "city": "Jakarta",
                  "region": "Jakarta",
                  "country_code": "ID",
                  "latitude": -6.21,
                  "longitude": 106.85,
                  "timezone": { "offset": 25200 }
                }
                """;
            return Task.FromResult(JsonResponse(json));
        });
        using var idHttp = new HttpClient(idHandler);
        var idClient = new IpLocationClient(idHttp);

        LocationInfo? idLocation = await idClient.DetectLocationAsync();
        Assert.NotNull(idLocation);
        Assert.Equal("1301", idLocation!.CityId);
        Assert.True(idLocation.IsIndonesia);
        Assert.True(idLocation.IsLocationConfirmed);
        Assert.NotSame(IndonesianCityCatalog.FindByCityId("1301"), idLocation);

        var abroadHandler = new StubHttpMessageHandler((_, _) =>
        {
            const string json = """
                {
                  "success": true,
                  "city": "Singapore",
                  "region": "Central Singapore",
                  "country_code": "SG",
                  "latitude": 1.3521,
                  "longitude": 103.8198,
                  "timezone": { "offset": 28800 }
                }
                """;
            return Task.FromResult(JsonResponse(json));
        });
        using var abroadHttp = new HttpClient(abroadHandler);
        var abroadClient = new IpLocationClient(abroadHttp);

        LocationInfo? abroadLocation = await abroadClient.DetectLocationAsync();
        Assert.NotNull(abroadLocation);
        Assert.Null(abroadLocation!.CityId);
        Assert.Equal("SG", abroadLocation.CountryCode);
        Assert.Equal("Singapore", abroadLocation.Name);
        Assert.Equal(480, abroadLocation.UtcOffsetMinutes);
        Assert.Equal(1.3521, abroadLocation.Latitude, 4);
        Assert.Equal(103.8198, abroadLocation.Longitude, 4);
        Assert.False(abroadLocation.IsIndonesia);
        Assert.True(abroadLocation.IsLocationConfirmed);
    }

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private static string BuildMyQuranMonthJson(int year, int month)
    {
        int days = DateTime.DaysInMonth(year, month);
        var sb = new StringBuilder();
        sb.Append("{\"status\":true,\"data\":{\"id\":\"1301\",\"lokasi\":\"KOTA JAKARTA\",\"daerah\":\"DKI JAKARTA\",\"jadwal\":[");
        for (int d = 1; d <= days; d++)
        {
            if (d > 1)
            {
                sb.Append(',');
            }

            sb.AppendFormat(
                System.Globalization.CultureInfo.InvariantCulture,
                "{{\"tanggal\":\"{0:D2}/{1:D2}/{2:D4}\",\"imsak\":\"03:55\",\"subuh\":\"04:05\",\"terbit\":\"05:24\",\"dhuha\":\"05:52\",\"dzuhur\":\"11:42\",\"ashar\":\"15:08\",\"maghrib\":\"17:55\",\"isya\":\"19:10\",\"date\":\"{2:D4}-{1:D2}-{0:D2}\"}}",
                d,
                month,
                year);
        }

        sb.Append("]}}");
        return sb.ToString();
    }

    private static string BuildAladhanMonthJson(int year, int month)
    {
        int days = DateTime.DaysInMonth(year, month);
        var sb = new StringBuilder();
        sb.Append("{\"code\":200,\"status\":\"OK\",\"data\":[");
        for (int d = 1; d <= days; d++)
        {
            if (d > 1)
            {
                sb.Append(',');
            }

            sb.AppendFormat(
                System.Globalization.CultureInfo.InvariantCulture,
                "{{\"timings\":{{\"Fajr\":\"04:04 (WIB)\",\"Sunrise\":\"05:28 (+07)\",\"Dhuhr\":\"11:42 (WIB)\",\"Asr\":\"15:08 (WIB)\",\"Maghrib\":\"17:55 (WIB)\",\"Isha\":\"19:11 (WIB)\",\"Imsak\":\"03:54 (WIB)\"}},\"date\":{{\"gregorian\":{{\"date\":\"{0:D2}-{1:D2}-{2:D4}\"}},\"hijri\":{{\"day\":\"22\",\"month\":{{\"number\":6,\"en\":\"Jumada al-Akhirah\"}},\"year\":\"1448\"}}}}}}",
                d,
                month,
                year);
        }

        sb.Append("]}");
        return sb.ToString();
    }

    private static string CreateTempDir() =>
        Path.Combine(Path.GetTempPath(), "ws_task4_" + Guid.NewGuid().ToString("N"));

    private static void CleanupDir(string dir)
    {
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            _handler(request, cancellationToken);
    }
}
