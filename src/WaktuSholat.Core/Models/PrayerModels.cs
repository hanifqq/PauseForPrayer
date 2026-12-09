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
    Isya,
    Midnight,
    Tahajud
}

public enum AlertType
{
    PrePrayer,
    ExactTime,
    EndingSoon
}

public enum EidPrayerType
{
    None,
    Idulfitri,
    Iduladha
}

public enum ScheduleSource
{
    KemenagApi,
    AladhanApi,
    OfflineHisab
}

public enum ThemePack
{
    MadinahEmerald,
    QubaSandGold,
    AndalusCobalt,
    FajrMist,
    SaffronClay
}

public enum ThemeAppearanceMode
{
    System,
    Light,
    Dark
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
public sealed class AudioSlotSettings
{
    [DataMember]
    public string? FilePath { get; set; }

    [DataMember]
    public int VolumePercent { get; set; } = 100;

    [OnDeserializing]
    private void OnDeserializing(StreamingContext context)
    {
        VolumePercent = 100;
    }

    public AudioSlotSettings Clone() => new()
    {
        FilePath = FilePath,
        VolumePercent = ClampVolume(VolumePercent)
    };

    public static int ClampVolume(int volume) => volume < 0 ? 0 : (volume > 100 ? 100 : volume);
}

[DataContract]
public sealed class AppSettings
{
    public const string DefaultUpdateFeedUrl = "https://github.com/hanifqq/PauseForPrayer/releases/latest/download/latest.json";

    [DataMember]
    public LocationInfo Location { get; set; } = LocationInfo.JakartaDefault();

    [DataMember]
    public bool SilentMode { get; set; } = true;

    [DataMember]
    public string? CustomAudioPath { get; set; }

    [DataMember]
    public AudioSlotSettings PrePrayerAudio { get; set; } = new() { VolumePercent = 80 };

    [DataMember]
    public AudioSlotSettings ExactTimeAudio { get; set; } = new() { VolumePercent = 100 };

    [DataMember]
    public AudioSlotSettings EndingSoonAudio { get; set; } = new() { VolumePercent = 80 };

    [DataMember]
    public int PrePrayerMinutes { get; set; } = 10;

    [DataMember]
    public int EndingSoonMinutes { get; set; } = 15;

    [DataMember]
    public bool FridayModeEnabled { get; set; } = true;

    [DataMember]
    public int FridayPrePrayerMinutes { get; set; } = 30;

    [DataMember]
    public string? FridayAudioPath { get; set; }

    [DataMember]
    public int HijriOffsetDays { get; set; } = 0;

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
    public string? UpdateFeedUrl { get; set; } = DefaultUpdateFeedUrl;

    [DataMember]
    public ThemePack ThemePack { get; set; } = ThemePack.MadinahEmerald;

    [DataMember]
    public ThemeAppearanceMode ThemeMode { get; set; } = ThemeAppearanceMode.System;

    [OnDeserializing]
    private void OnDeserializing(StreamingContext context)
    {
        // DataContractJsonSerializer skips field initializers; preserve office-safe defaults for omitted keys.
        Location = LocationInfo.JakartaDefault();
        SilentMode = true;
        CustomAudioPath = null;
        PrePrayerAudio = new AudioSlotSettings { VolumePercent = 80 };
        ExactTimeAudio = new AudioSlotSettings { VolumePercent = 100 };
        EndingSoonAudio = new AudioSlotSettings { VolumePercent = 80 };
        PrePrayerMinutes = 10;
        EndingSoonMinutes = 15;
        FridayModeEnabled = true;
        FridayPrePrayerMinutes = 30;
        FridayAudioPath = null;
        HijriOffsetDays = 0;
        NotificationDurationSeconds = 15;
        Method = CalculationMethod.KemenagRI;
        ManualOffsetMinutes = 0;
        Language = "id";
        AutoStart = true;
        AutoUpdateEnabled = true;
        UpdateFeedUrl = DefaultUpdateFeedUrl;
        ThemePack = ThemePack.MadinahEmerald;
        ThemeMode = ThemeAppearanceMode.System;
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

    public static int NormalizeFridayPrePrayerMinutes(int minutes) => minutes switch
    {
        0 or 10 or 15 or 20 or 30 or 45 or 60 => minutes,
        _ => 30
    };

    public static int ClampHijriOffset(int days) =>
        days < -2 ? -2 : (days > 2 ? 2 : days);

    public static int NormalizeNotificationDurationSeconds(int seconds) => seconds switch
    {
        0 or 5 or 10 or 15 or 30 or 60 => seconds,
        _ => 15
    };
}
