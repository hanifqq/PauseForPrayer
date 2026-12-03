using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Data;

public sealed class CountryEntry
{
    public CountryEntry(string code, string nameId, string nameEn)
    {
        Code = code;
        NameId = nameId;
        NameEn = nameEn;
    }

    public string Code { get; }
    public string NameId { get; }
    public string NameEn { get; }

    public string GetName(string language) =>
        !string.IsNullOrWhiteSpace(language) &&
        language.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase)
            ? NameEn
            : NameId;
}

public static class LocationCatalog
{
    private const string WorldResourceName = "WaktuSholat.Core.Data.world-cities.json";

    private static readonly CountryEntry[] KnownCountries =
    {
        new("ID", "Indonesia", "Indonesia"),
        new("AE", "Uni Emirat Arab", "United Arab Emirates"),
        new("AU", "Australia", "Australia"),
        new("BN", "Brunei Darussalam", "Brunei Darussalam"),
        new("DE", "Jerman", "Germany"),
        new("EG", "Mesir", "Egypt"),
        new("GB", "Inggris", "United Kingdom"),
        new("JP", "Jepang", "Japan"),
        new("KR", "Korea Selatan", "South Korea"),
        new("MY", "Malaysia", "Malaysia"),
        new("NL", "Belanda", "Netherlands"),
        new("SA", "Arab Saudi", "Saudi Arabia"),
        new("SG", "Singapura", "Singapore"),
        new("TR", "Turki", "Turkey"),
        new("US", "Amerika Serikat", "United States")
    };

    private static readonly Lazy<IReadOnlyList<LocationInfo>> WorldCities = new(LoadWorldCities);

    public static IReadOnlyList<LocationInfo> AllWorldCities => WorldCities.Value;

    public static IReadOnlyList<CountryEntry> GetCountries(string language)
    {
        var list = new List<CountryEntry>(KnownCountries);
        list.Sort((a, b) => string.Compare(a.GetName(language), b.GetName(language), StringComparison.OrdinalIgnoreCase));
        return list.AsReadOnly();
    }

    public static string GetCountryName(string? countryCode, string language)
    {
        if (string.IsNullOrWhiteSpace(countryCode))
        {
            return string.Empty;
        }

        string code = countryCode!.Trim().ToUpperInvariant();
        foreach (CountryEntry entry in KnownCountries)
        {
            if (string.Equals(entry.Code, code, StringComparison.OrdinalIgnoreCase))
            {
                return entry.GetName(language);
            }
        }

        return code;
    }

    public static IReadOnlyList<string> GetProvinces(string countryCode)
    {
        IReadOnlyList<LocationInfo> source = GetLocationsForCountry(countryCode);
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var provinces = new List<string>();

        foreach (LocationInfo city in source)
        {
            string province = string.IsNullOrWhiteSpace(city.Province) ? city.Name : city.Province.Trim();
            if (set.Add(province))
            {
                provinces.Add(province);
            }
        }

        provinces.Sort(StringComparer.OrdinalIgnoreCase);
        return provinces.AsReadOnly();
    }

    public static IReadOnlyList<LocationInfo> GetCities(string countryCode, string province)
    {
        IReadOnlyList<LocationInfo> source = GetLocationsForCountry(countryCode);
        var cities = new List<LocationInfo>();
        string targetProvince = (province ?? string.Empty).Trim();

        foreach (LocationInfo city in source)
        {
            string cityProvince = string.IsNullOrWhiteSpace(city.Province) ? city.Name : city.Province.Trim();
            if (string.IsNullOrWhiteSpace(targetProvince) ||
                string.Equals(cityProvince, targetProvince, StringComparison.OrdinalIgnoreCase))
            {
                cities.Add(city);
            }
        }

        cities.Sort(CompareLocationAlphabetical);
        return cities.AsReadOnly();
    }

    public static IReadOnlyList<LocationInfo> SearchInCountry(string countryCode, string query)
    {
        IReadOnlyList<LocationInfo> source = GetLocationsForCountry(countryCode);
        return FilterAndSort(source, query);
    }

    public static IReadOnlyList<LocationInfo> SearchAll(string query)
    {
        var combined = new List<LocationInfo>(IndonesianCityCatalog.All.Count + WorldCities.Value.Count);
        combined.AddRange(IndonesianCityCatalog.All);
        combined.AddRange(WorldCities.Value);
        return FilterAndSort(combined, query);
    }

    public static LocationInfo? FindByKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        string trimmed = key!.Trim();
        LocationInfo? idMatch = IndonesianCityCatalog.FindByCityId(trimmed);
        if (idMatch is not null)
        {
            return idMatch;
        }

        foreach (LocationInfo city in WorldCities.Value)
        {
            if (string.Equals(city.CityId, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return city;
            }
        }

        return null;
    }

    private static IReadOnlyList<LocationInfo> GetLocationsForCountry(string countryCode)
    {
        if (string.Equals(countryCode?.Trim(), "ID", StringComparison.OrdinalIgnoreCase))
        {
            return IndonesianCityCatalog.All;
        }

        string normalized = (countryCode ?? string.Empty).Trim();
        var filtered = new List<LocationInfo>();
        foreach (LocationInfo city in WorldCities.Value)
        {
            if (string.Equals(city.CountryCode, normalized, StringComparison.OrdinalIgnoreCase))
            {
                filtered.Add(city);
            }
        }

        return filtered.AsReadOnly();
    }

    private static IReadOnlyList<LocationInfo> FilterAndSort(IReadOnlyList<LocationInfo> source, string query)
    {
        var results = new List<LocationInfo>();
        if (string.IsNullOrWhiteSpace(query))
        {
            results.AddRange(source);
            results.Sort(CompareLocationAlphabetical);
            return results.AsReadOnly();
        }

        string[] tokens = query.Trim().Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (LocationInfo city in source)
        {
            string countryId = GetCountryName(city.CountryCode, "id");
            string countryEn = GetCountryName(city.CountryCode, "en");
            bool allMatch = true;
            foreach (string token in tokens)
            {
                bool matchesName = ContainsIgnoreCase(city.Name, token);
                bool matchesProvince = ContainsIgnoreCase(city.Province, token);
                bool matchesCountry = ContainsIgnoreCase(countryId, token)
                    || ContainsIgnoreCase(countryEn, token)
                    || string.Equals(city.CountryCode, token, StringComparison.OrdinalIgnoreCase);
                if (!matchesName && !matchesProvince && !matchesCountry)
                {
                    allMatch = false;
                    break;
                }
            }

            if (allMatch)
            {
                results.Add(city);
            }
        }

        results.Sort(CompareLocationAlphabetical);
        return results.AsReadOnly();
    }

    private static int CompareLocationAlphabetical(LocationInfo a, LocationInfo b)
    {
        int nameCmp = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        return nameCmp != 0
            ? nameCmp
            : string.Compare(a.Province, b.Province, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsIgnoreCase(string source, string value)
    {
        return !string.IsNullOrEmpty(source)
            && source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static IReadOnlyList<LocationInfo> LoadWorldCities()
    {
        Assembly assembly = typeof(LocationCatalog).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(WorldResourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"Embedded world catalog resource '{WorldResourceName}' was not found.");
        }

        var serializer = new DataContractJsonSerializer(typeof(LocationInfo[]));
        var loaded = serializer.ReadObject(stream) as LocationInfo[] ?? Array.Empty<LocationInfo>();

        foreach (LocationInfo city in loaded)
        {
            city.Name ??= "";
            city.Province ??= "";
            city.CountryCode = (city.CountryCode ?? string.Empty).Trim().ToUpperInvariant();
            city.IsIndonesia = string.Equals(city.CountryCode, "ID", StringComparison.OrdinalIgnoreCase);
            city.IsLocationConfirmed = true;
        }

        return Array.AsReadOnly(loaded);
    }
}
