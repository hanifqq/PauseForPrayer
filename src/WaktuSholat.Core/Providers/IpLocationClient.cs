using System;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using WaktuSholat.Core.Data;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Providers;

public sealed class IpLocationClient
{
    private const string EndpointUrl =
        "https://ipwho.is/?fields=success,city,region,country_code,latitude,longitude,timezone";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    private readonly HttpClient _httpClient;

    static IpLocationClient()
    {
        ProviderHttpHelper.EnsureTls12();
    }

    public IpLocationClient(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public async Task<LocationInfo?> DetectLocationAsync(CancellationToken ct = default)
    {
        try
        {
            IpWhoResponseDto? payload = await ProviderHttpHelper
                .GetJsonAsync<IpWhoResponseDto>(_httpClient, EndpointUrl, RequestTimeout, ct)
                .ConfigureAwait(false);

            if (payload is null
                || !payload.Success
                || !payload.Latitude.HasValue
                || !payload.Longitude.HasValue
                || double.IsNaN(payload.Latitude.Value)
                || double.IsInfinity(payload.Latitude.Value)
                || double.IsNaN(payload.Longitude.Value)
                || double.IsInfinity(payload.Longitude.Value))
            {
                return null;
            }

            double latitude = payload.Latitude.Value;
            double longitude = payload.Longitude.Value;

            string countryCode = (payload.CountryCode ?? string.Empty).Trim().ToUpperInvariant();
            bool isIndonesia = string.Equals(countryCode, "ID", StringComparison.Ordinal);

            if (isIndonesia)
            {
                LocationInfo? nearest = IndonesianCityCatalog.FindNearest(latitude, longitude, maxKm: 80);
                if (nearest is not null)
                {
                    // Return a fresh instance so shared catalog entries remain immutable.
                    return new LocationInfo
                    {
                        Name = nearest.Name,
                        Province = nearest.Province,
                        CountryCode = nearest.CountryCode,
                        CityId = nearest.CityId,
                        Latitude = nearest.Latitude,
                        Longitude = nearest.Longitude,
                        UtcOffsetMinutes = nearest.UtcOffsetMinutes,
                        IsIndonesia = true,
                        IsLocationConfirmed = true
                    };
                }
            }

            int utcOffsetMinutes = payload.Timezone is not null
                ? payload.Timezone.Offset / 60
                : (isIndonesia ? 420 : 0);

            string fallbackName = isIndonesia ? "Indonesia" : (string.IsNullOrEmpty(countryCode) ? "Unknown" : countryCode);
            string name = !string.IsNullOrWhiteSpace(payload.City) ? payload.City!.Trim() : fallbackName;

            return new LocationInfo
            {
                Name = name,
                Province = (payload.Region ?? string.Empty).Trim(),
                CountryCode = string.IsNullOrEmpty(countryCode) ? "XX" : countryCode,
                CityId = null,
                Latitude = latitude,
                Longitude = longitude,
                UtcOffsetMinutes = utcOffsetMinutes,
                IsIndonesia = isIndonesia,
                IsLocationConfirmed = true
            };
        }
        catch
        {
            // Startup geolocation must never throw when blocked by proxies or timeouts.
            return null;
        }
    }

    [DataContract]
    private sealed class IpWhoResponseDto
    {
        [DataMember(Name = "success")]
        public bool Success { get; set; }

        [DataMember(Name = "city")]
        public string? City { get; set; }

        [DataMember(Name = "region")]
        public string? Region { get; set; }

        [DataMember(Name = "country_code")]
        public string? CountryCode { get; set; }

        [DataMember(Name = "latitude")]
        public double? Latitude { get; set; }

        [DataMember(Name = "longitude")]
        public double? Longitude { get; set; }

        [DataMember(Name = "timezone")]
        public IpWhoTimezoneDto? Timezone { get; set; }
    }

    [DataContract]
    private sealed class IpWhoTimezoneDto
    {
        [DataMember(Name = "offset")]
        public int Offset { get; set; }
    }
}
