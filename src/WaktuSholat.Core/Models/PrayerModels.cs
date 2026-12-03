using System;
using System.Globalization;
using System.Runtime.Serialization;

namespace WaktuSholat.Core.Models;

public enum CalculationMethod
{
    KemenagRI,
    Muhammadiyah,
    MWL,
    UmmAlQura,
    ISNA
}

public enum PrayerName
{
    Imsak,
    Subuh,
    Syuruq,
    Dhuha,
    Dzuhur,
    Ashar,
    Maghrib,
    Isya
}

public enum AlertType
{
    PrePrayer,
    ExactTime,
    EndingSoon
}

public enum ScheduleSource
{
    KemenagApi,
    AladhanApi,
    OfflineHisab
}

[DataContract]
public sealed class HijriDateInfo
{
    [DataMember]
    public int Day { get; set; }

    [DataMember]
    public int Month { get; set; }

    [DataMember]
    public int Year { get; set; }

    [DataMember]
    public string MonthNameEn { get; set; } = "";

    [DataMember]
    public string MonthNameId { get; set; } = "";
}

[DataContract]
public sealed class DailyPrayerSchedule
{
    [DataMember]
    public DateTime Date { get; set; }

    [DataMember]
    public TimeSpan Imsak { get; set; }

    [DataMember]
    public TimeSpan Subuh { get; set; }

    [DataMember]
    public TimeSpan Syuruq { get; set; }

    [DataMember]
    public TimeSpan Dhuha { get; set; }

    [DataMember]
    public TimeSpan Dzuhur { get; set; }

    [DataMember]
    public TimeSpan Ashar { get; set; }

    [DataMember]
    public TimeSpan Maghrib { get; set; }

    [DataMember]
    public TimeSpan Isya { get; set; }

    [DataMember]
    public HijriDateInfo? HijriDate { get; set; }

    [DataMember]
    public ScheduleSource Source { get; set; }

    [DataMember]
    public bool FromCache { get; set; }

    public TimeSpan GetTime(PrayerName prayer) => prayer switch
    {
        PrayerName.Imsak => Imsak,
        PrayerName.Subuh => Subuh,
        PrayerName.Syuruq => Syuruq,
        PrayerName.Dhuha => Dhuha,
        PrayerName.Dzuhur => Dzuhur,
        PrayerName.Ashar => Ashar,
        PrayerName.Maghrib => Maghrib,
        PrayerName.Isya => Isya,
        _ => throw new ArgumentOutOfRangeException(nameof(prayer), prayer, "Unknown prayer name.")
    };
}

[DataContract]
public sealed class LocationInfo
{
    [DataMember]
    public string Name { get; set; } = "";

    [DataMember]
    public string Province { get; set; } = "";

    [DataMember]
    public string CountryCode { get; set; } = "ID";

    [DataMember]
    public string? CityId { get; set; }

    [DataMember]
    public double Latitude { get; set; }

    [DataMember]
    public double Longitude { get; set; }

    [DataMember]
    public int UtcOffsetMinutes { get; set; }

    [DataMember]
    public bool IsIndonesia { get; set; }

    [DataMember]
    public bool IsLocationConfirmed { get; set; }

    [OnDeserializing]
    private void OnDeserializing(StreamingContext context)
    {
        // DataContractJsonSerializer skips field initializers; restore safe defaults before populating.
        Name = "";
        Province = "";
        CountryCode = "ID";
    }

    public static LocationInfo JakartaDefault() => new()
    {
        Name = "Kota Jakarta",
        Province = "DKI Jakarta",
        CountryCode = "ID",
        CityId = "1301",
        Latitude = -6.2088,
        Longitude = 106.8456,
        UtcOffsetMinutes = 420,
        IsIndonesia = true,
        IsLocationConfirmed = false
    };

    public string CacheKey()
    {
        if (!string.IsNullOrWhiteSpace(CityId))
        {
            return $"id-{CityId!.Trim()}";
        }

        // InvariantCulture avoids locale-dependent comma decimals in cache filenames.
        return string.Format(
            CultureInfo.InvariantCulture,
            "coord-{0:F3}-{1:F3}",
            Latitude,
            Longitude);
    }
}

[DataContract]
public sealed class AppSettings
{
    [DataMember]
    public LocationInfo Location { get; set; } = LocationInfo.JakartaDefault();

    [DataMember]
    public bool SilentMode { get; set; } = true;

    [DataMember]
    public string? CustomAudioPath { get; set; }

    [DataMember]
    public int PrePrayerMinutes { get; set; } = 10;

    [DataMember]
    public int EndingSoonMinutes { get; set; } = 15;

    [DataMember]
    public int NotificationDurationSeconds { get; set; } = 15;

    [DataMember]
    public CalculationMethod Method { get; set; } = CalculationMethod.KemenagRI;

    [DataMember]
    public int ManualOffsetMinutes { get; set; } = 0;

    [DataMember]
    public string Language { get; set; } = "id";

    [DataMember]
    public bool AutoStart { get; set; } = true;

    [DataMember]
    public bool AutoUpdateEnabled { get; set; } = true;

    [DataMember]
    public string? UpdateFeedUrl { get; set; }

    [OnDeserializing]
    private void OnDeserializing(StreamingContext context)
    {
        // DataContractJsonSerializer skips field initializers; preserve office-safe defaults for omitted keys.
        Location = LocationInfo.JakartaDefault();
        SilentMode = true;
        PrePrayerMinutes = 10;
        EndingSoonMinutes = 15;
        NotificationDurationSeconds = 15;
        Method = CalculationMethod.KemenagRI;
        ManualOffsetMinutes = 0;
        Language = "id";
        AutoStart = true;
        AutoUpdateEnabled = true;
        UpdateFeedUrl = null;
    }

    public static AppSettings CreateDefault() => new();

    public static int ClampManualOffset(int minutes) =>
        minutes < -10 ? -10 : (minutes > 10 ? 10 : minutes);

    public static int NormalizePrePrayerMinutes(int minutes) => minutes switch
    {
        0 or 5 or 10 or 15 or 30 => minutes,
        _ => 10
    };

    public static int NormalizeEndingSoonMinutes(int minutes) => minutes switch
    {
        0 or 5 or 10 or 15 or 20 or 30 => minutes,
        _ => 15
    };

    public static int NormalizeNotificationDurationSeconds(int seconds) => seconds switch
    {
        0 or 5 or 10 or 15 or 30 or 60 => seconds,
        _ => 15
    };
}
