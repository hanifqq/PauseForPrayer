using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Data;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Storage;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class StorageAndCatalogTests
{
    [Fact]
    public void Catalog_LoadsOver100CitiesAndFindsJakarta()
    {
        Assert.True(IndonesianCityCatalog.All.Count >= 100);
        Assert.Equal(38, IndonesianCityCatalog.All.Select(c => c.Province).Distinct().Count());
        Assert.Contains(IndonesianCityCatalog.All, c => c.UtcOffsetMinutes == 420);
        Assert.Contains(IndonesianCityCatalog.All, c => c.UtcOffsetMinutes == 480);
        Assert.Contains(IndonesianCityCatalog.All, c => c.UtcOffsetMinutes == 540);

        Assert.Equal(IndonesianCityCatalog.All.Count, IndonesianCityCatalog.Search(string.Empty).Count);

        var hits = IndonesianCityCatalog.Search("jakarta");
        Assert.Contains(hits, c => c.CityId == "1301");

        var provinceHits = IndonesianCityCatalog.Search("Jawa Barat");
        Assert.Contains(provinceHits, c => c.CityId == "1219");

        var multiWordHits = IndonesianCityCatalog.Search("cilacap jawa");
        Assert.Contains(multiWordHits, c => c.Name.Contains("Cilacap", StringComparison.OrdinalIgnoreCase));

        var bandung = IndonesianCityCatalog.FindByCityId("1219");
        Assert.NotNull(bandung);
        Assert.Equal("Kota Bandung", bandung!.Name);
        Assert.Null(IndonesianCityCatalog.FindByCityId("9999"));

        var nearest = IndonesianCityCatalog.FindNearest(-6.21, 106.85);
        Assert.NotNull(nearest);
        Assert.Equal("1301", nearest!.CityId);

        Assert.Null(IndonesianCityCatalog.FindNearest(0.0, 0.0, maxKm: 80));
    }

    [Fact]
    public void SettingsStore_RoundTripsAndRecoversFromCorruptedJson()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            var custom = AppSettings.CreateDefault();
            custom.SilentMode = false;
            custom.AutoStart = false;
            custom.PrePrayerMinutes = 15;
            custom.Method = CalculationMethod.Muhammadiyah;
            custom.ManualOffsetMinutes = 4;
            custom.Language = "en";
            custom.Location = IndonesianCityCatalog.FindByCityId("1219")!;

            store.Save(custom);

            var loaded = store.Load();
            Assert.False(loaded.SilentMode);
            Assert.False(loaded.AutoStart);
            Assert.Equal(15, loaded.PrePrayerMinutes);
            Assert.Equal(CalculationMethod.Muhammadiyah, loaded.Method);
            Assert.Equal(4, loaded.ManualOffsetMinutes);
            Assert.Equal("en", loaded.Language);
            Assert.Equal("1219", loaded.Location.CityId);

            File.WriteAllText(Path.Combine(dir, "settings.json"), "{ \"SilentMode\": tru");
            var recovered = store.Load();
            Assert.True(recovered.SilentMode);
            Assert.True(recovered.AutoStart);
            Assert.Equal(10, recovered.PrePrayerMinutes);
            Assert.Equal("id", recovered.Language);
            Assert.Equal("1301", recovered.Location.CityId);

            File.WriteAllText(Path.Combine(dir, "settings.json"), "{}");
            var fromEmptyObject = store.Load();
            Assert.True(fromEmptyObject.SilentMode);
            Assert.True(fromEmptyObject.AutoStart);
            Assert.Equal(10, fromEmptyObject.PrePrayerMinutes);
            Assert.Equal("id", fromEmptyObject.Language);
            Assert.NotNull(fromEmptyObject.Location);

            File.WriteAllText(
                Path.Combine(dir, "settings.json"),
                "{\"PrePrayerMinutes\":99,\"ManualOffsetMinutes\":45,\"Language\":\"\",\"Location\":null}");
            var normalized = store.Load();
            Assert.Equal(10, normalized.PrePrayerMinutes);
            Assert.Equal(10, normalized.ManualOffsetMinutes);
            Assert.Equal("id", normalized.Language);
            Assert.NotNull(normalized.Location);
            Assert.Equal("1301", normalized.Location.CityId);

            File.WriteAllBytes(Path.Combine(dir, "settings.json"), new byte[] { 0xFF, 0xFE, 0x00, 0x80 });
            var fromInvalidBytes = store.Load();
            Assert.True(fromInvalidBytes.SilentMode);
            Assert.Equal(10, fromInvalidBytes.PrePrayerMinutes);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }

    [Fact]
    public void SettingsStore_InvalidCalculationMethod_RecoversToKemenagRI()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_test_method_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"Method\":999}");

            var store = new SettingsStore(dir);
            var loaded = store.Load();

            Assert.Equal(CalculationMethod.KemenagRI, loaded.Method);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }

    [Fact]
    public void MonthlyScheduleCache_IsolatesMethodsAndRecoversFromCorruptCache()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_cache_" + Guid.NewGuid().ToString("N"));
        try
        {
            var cache = new MonthlyScheduleCache(dir);
            var jakarta = LocationInfo.JakartaDefault();
            var locationKey = jakarta.CacheKey();

            var days = new List<DailyPrayerSchedule>();
            for (int day = 1; day <= 31; day++)
            {
                var schedule = AstronomicalPrayerCalculator.CalculateDay(
                    new DateTime(2026, 12, day),
                    jakarta,
                    CalculationMethod.KemenagRI);
                schedule.FromCache = false;
                days.Add(schedule);
            }

            cache.Save(locationKey, CalculationMethod.KemenagRI, 2026, 12, days);

            Assert.True(cache.TryLoad(locationKey, CalculationMethod.KemenagRI, 2026, 12, out var loaded));
            Assert.Equal(31, loaded.Count);
            Assert.All(loaded, d => Assert.True(d.FromCache));
            Assert.Equal(days[0].Subuh, loaded[0].Subuh);
            Assert.Equal(days[30].Isya, loaded[30].Isya);

            Assert.False(cache.TryLoad(locationKey, CalculationMethod.Muhammadiyah, 2026, 12, out var missedMethod));
            Assert.Empty(missedMethod);

            Assert.False(cache.TryLoad(locationKey, CalculationMethod.KemenagRI, 2026, 11, out var missedMonth));
            Assert.Empty(missedMonth);

            foreach (var file in Directory.GetFiles(dir, "*.json"))
            {
                File.WriteAllText(file, "[{\"Date\":");
            }

            Assert.False(cache.TryLoad(locationKey, CalculationMethod.KemenagRI, 2026, 12, out var corrupted));
            Assert.Empty(corrupted);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
