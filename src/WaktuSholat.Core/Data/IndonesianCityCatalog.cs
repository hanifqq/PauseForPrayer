using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Json;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Data;

public static class IndonesianCityCatalog
{
    private const string ResourceName = "WaktuSholat.Core.Data.indonesian-cities.json";
    private const double EarthRadiusKm = 6371.0;

    private static readonly Lazy<IReadOnlyList<LocationInfo>> Catalog = new(LoadEmbeddedCatalog);

    public static IReadOnlyList<LocationInfo> All => Catalog.Value;

    public static IReadOnlyList<LocationInfo> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return All;
        }

        string[] tokens = query.Trim().Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return All;
        }

        var matches = new List<LocationInfo>();
        foreach (LocationInfo city in All)
        {
            bool allTokensMatch = true;
            foreach (string token in tokens)
            {
                if (!ContainsIgnoreCase(city.Name, token) && !ContainsIgnoreCase(city.Province, token))
                {
                    allTokensMatch = false;
                    break;
                }
            }

            if (allTokensMatch)
            {
                matches.Add(city);
            }
        }

        matches.Sort((a, b) =>
        {
            int cmp = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            return cmp != 0 ? cmp : string.Compare(a.Province, b.Province, StringComparison.OrdinalIgnoreCase);
        });
        return matches.AsReadOnly();
    }

    public static LocationInfo? FindByCityId(string cityId)
    {
        if (string.IsNullOrWhiteSpace(cityId))
        {
            return null;
        }

        string normalized = cityId.Trim();
        foreach (LocationInfo city in All)
        {
            if (string.Equals(city.CityId, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return city;
            }
        }

        return null;
    }

    public static LocationInfo? FindNearest(double latitude, double longitude, double maxKm = 80)
    {
        if (maxKm < 0)
        {
            return null;
        }

        LocationInfo? nearest = null;
        double bestDistance = double.MaxValue;

        foreach (LocationInfo city in All)
        {
            double distance = HaversineKm(latitude, longitude, city.Latitude, city.Longitude);
            if (distance <= maxKm && distance < bestDistance)
            {
                bestDistance = distance;
                nearest = city;
            }
        }

        return nearest;
    }

    private static IReadOnlyList<LocationInfo> LoadEmbeddedCatalog()
    {
        Assembly assembly = typeof(IndonesianCityCatalog).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"Embedded city catalog resource '{ResourceName}' was not found.");
        }

        var serializer = new DataContractJsonSerializer(typeof(LocationInfo[]));
        var loaded = serializer.ReadObject(stream) as LocationInfo[] ?? Array.Empty<LocationInfo>();

        foreach (LocationInfo city in loaded)
        {
            city.Name ??= "";
            city.Province ??= "";
            if (string.IsNullOrWhiteSpace(city.CountryCode))
            {
                city.CountryCode = "ID";
            }
        }

        return Array.AsReadOnly(loaded);
    }

    private static bool ContainsIgnoreCase(string source, string value)
    {
        // Use IndexOf because string.Contains(string, StringComparison) is unavailable on net48.
        return !string.IsNullOrEmpty(source)
            && source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = DegreesToRadians(lat2 - lat1);
        double dLon = DegreesToRadians(lon2 - lon1);
        double rLat1 = DegreesToRadians(lat1);
        double rLat2 = DegreesToRadians(lat2);

        double sinHalfLat = Math.Sin(dLat / 2.0);
        double sinHalfLon = Math.Sin(dLon / 2.0);
        double a = (sinHalfLat * sinHalfLat)
            + (Math.Cos(rLat1) * Math.Cos(rLat2) * sinHalfLon * sinHalfLon);
        a = Math.Min(1.0, Math.Max(0.0, a));
        double c = 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1.0 - a));
        return EarthRadiusKm * c;
    }

    private static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);
}
