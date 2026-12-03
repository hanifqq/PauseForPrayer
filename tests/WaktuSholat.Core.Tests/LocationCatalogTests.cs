using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WaktuSholat.Core.Data;
using WaktuSholat.Core.Services;
using WaktuSholat.Core.Storage;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class LocationCatalogTests
{
    [Fact]
    public void GetCountries_ReturnsAlphabeticalListInIndonesianAndEnglish_IncludingIndonesia()
    {
        var countriesId = LocationCatalog.GetCountries("id");
        var namesId = countriesId.Select(c => c.GetName("id")).ToList();
        var sortedId = namesId.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sortedId, namesId);
        Assert.Contains(countriesId, c => c.Code == "ID");

        var countriesEn = LocationCatalog.GetCountries("en");
        var namesEn = countriesEn.Select(c => c.GetName("en")).ToList();
        var sortedEn = namesEn.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sortedEn, namesEn);
        Assert.Contains(countriesEn, c => c.Code == "ID");
    }

    [Fact]
    public void GetProvinces_ForIndonesia_Returns38AlphabeticalProvinces()
    {
        IReadOnlyList<string> provinces = LocationCatalog.GetProvinces("ID");
        Assert.Equal(38, provinces.Count);
        var sorted = provinces.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sorted, provinces);
        Assert.Equal("Aceh", provinces[0]);
        Assert.Equal("Sumatera Utara", provinces[provinces.Count - 1]);
    }

    [Fact]
    public void GetCities_ForProvince_ReturnsAlphabeticalCities()
    {
        var cities = LocationCatalog.GetCities("ID", "Jawa Tengah");
        Assert.True(cities.Count >= 5);
        var names = cities.Select(c => c.Name).ToList();
        var sorted = names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sorted, names);
        Assert.Contains(cities, c => c.Name == "Kab. Cilacap");
    }

    [Fact]
    public void SearchAll_MatchesCountryNamesInIndonesianAndEnglish()
    {
        var byIndonesianName = LocationCatalog.SearchAll("Jepang");
        Assert.NotEmpty(byIndonesianName);
        Assert.All(byIndonesianName, c => Assert.Equal("JP", c.CountryCode));

        var byEnglishName = LocationCatalog.SearchAll("Saudi Arabia");
        Assert.NotEmpty(byEnglishName);
        Assert.All(byEnglishName, c => Assert.Equal("SA", c.CountryCode));
    }

    [Fact]
    public void StartupArgumentsHandler_SupportsIndonesianAndInternationalCityKeys()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_intl_cli_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            bool handled = StartupArgumentsHandler.TryHandle(
                new[] { "WaktuSholat.exe", "--set-city", "intl-sg-singapore" },
                store);

            Assert.True(handled);
            var saved = store.Load();
            Assert.Equal("Singapore", saved.Location.Name);
            Assert.Equal("SG", saved.Location.CountryCode);
            Assert.False(saved.Location.IsIndonesia);
            Assert.True(saved.Location.IsLocationConfirmed);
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
