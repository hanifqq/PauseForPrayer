using System;
using System.Collections.Generic;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Localization;

public static class Strings
{
    private readonly struct LocalizedPair
    {
        public LocalizedPair(string id, string en)
        {
            Id = id;
            En = en;
        }

        public string Id { get; }
        public string En { get; }
    }

    private static readonly Dictionary<string, LocalizedPair> Table = new(StringComparer.Ordinal)
    {
        ["AppTitle"] = new("Waktu Sholat", "Prayer Times"),

        ["CommonSave"] = new("Simpan", "Save"),
        ["CommonCancel"] = new("Batal", "Cancel"),
        ["CommonClose"] = new("Tutup", "Close"),
        ["CommonEnabled"] = new("Aktif", "Enabled"),
        ["CommonDisabled"] = new("Nonaktif", "Disabled"),
        ["CommonOff"] = new("Mati", "Off"),
        ["CommonMinuteSuffix"] = new("menit", "minutes"),

        ["TrayOpenSchedule"] = new("Buka Jadwal", "Open Schedule"),
        ["TraySilentMode"] = new("Mode Senyap", "Silent Mode"),
        ["TrayStopAudio"] = new("Hentikan Audio", "Stop Audio"),
        ["TrayAutoStart"] = new("Mulai Otomatis saat Windows Nyala", "Start Automatically with Windows"),
        ["TraySettings"] = new("Pengaturan", "Settings"),
        ["TrayExit"] = new("Keluar", "Exit"),

        ["TooltipCountdown"] = new("{0} dalam {1} ({2})", "{0} in {1} ({2})"),
        ["TooltipTomorrowSubuh"] = new("Subuh besok dalam {0} ({1})", "Tomorrow's Fajr in {0} ({1})"),
        ["TooltipSilentSuffix"] = new("Mode Senyap", "Silent Mode"),

        ["PopupSilentToggleSilent"] = new("Senyap", "Silent"),
        ["PopupSilentToggleSound"] = new("Bersuara", "Sound"),
        ["PopupStopAudio"] = new("Hentikan Audio", "Stop Audio"),
        ["PopupSettingsButton"] = new("Pengaturan", "Settings"),
        ["PopupCountdownFormat"] = new("Menuju {0} dalam {1}", "{0} in {1}"),
        ["PopupTomorrowSubuhCountdown"] = new("Menuju Subuh besok dalam {0}", "Tomorrow's Fajr in {0}"),
        ["PopupTodayScheduleTitle"] = new("Jadwal Hari Ini", "Today's Schedule"),
        ["PopupLocationFallbackBanner"] = new(
            "Lokasi sementara: Jakarta. Klik untuk memilih kota Anda.",
            "Temporary location: Jakarta. Click to choose your city."),

        ["SourceKemenag"] = new("Kemenag RI", "Kemenag RI"),
        ["SourceAladhan"] = new("Aladhan API", "Aladhan API"),
        ["SourceOfflineHisab"] = new("Hisab Offline", "Offline Hisab"),
        ["SourceCacheTag"] = new("cache bulanan", "monthly cache"),
        ["SourceOnlineTag"] = new("online", "online"),
        ["SourceFooterPrefix"] = new("Sumber", "Source"),

        ["ToastPrePrayerTitle"] = new("Pengingat Waktu {0}", "{0} Reminder"),
        ["ToastPrePrayerBody"] = new("{0} menit lagi menuju waktu {1} ({2})", "{0} minutes until {1} ({2})"),
        ["ToastExactTimeTitle"] = new("Waktu {0} Telah Tiba", "Time for {0}"),
        ["ToastExactTimeBody"] = new("Waktu {0} ({1}) untuk {2}", "It is time for {0} ({1}) in {2}"),
        ["ToastStopAudio"] = new("Hentikan Audio", "Stop Audio"),

        ["SettingsTitle"] = new("Pengaturan Waktu Sholat", "Prayer Times Settings"),
        ["SettingsLocationSection"] = new("Lokasi", "Location"),
        ["SettingsDetectIpButton"] = new("Deteksi Otomatis via IP", "Auto-Detect via IP"),
        ["SettingsDetectingIp"] = new("Mendeteksi lokasi...", "Detecting location..."),
        ["SettingsDetectIpFailed"] = new(
            "Deteksi lokasi gagal. Pilih kota atau masukkan koordinat secara manual.",
            "Location detection failed. Choose a city or enter coordinates manually."),
        ["SettingsDetectIpSuccess"] = new("Lokasi terdeteksi: {0}", "Location detected: {0}"),
        ["SettingsIndonesianCityLabel"] = new("Kota / Kabupaten di Indonesia", "Indonesian City / Regency"),
        ["SettingsCountryLabel"] = new("Negara", "Country"),
        ["SettingsProvinceLabel"] = new("Provinsi / Wilayah", "Province / Region"),
        ["SettingsCityLabel"] = new("Kabupaten / Kota", "City / Regency"),
        ["SettingsCountryManualOption"] = new("Lainnya (Koordinat Manual)", "Other (Manual Coordinates)"),
        ["SettingsQuickSearchPlaceholder"] = new("Cari cepat nama kota atau provinsi...", "Quick search city or province..."),
        ["SettingsSearchCityPlaceholder"] = new("Cari nama kota atau provinsi...", "Search city or province..."),
        ["SettingsCitySearchCount"] = new("{0} kota tersedia", "{0} cities available"),
        ["SettingsCitySearchFilteredCount"] = new("Menampilkan {0} kota yang cocok", "Showing {0} matching cities"),
        ["SettingsCitySearchNoResults"] = new(
            "Tidak ada kota yang cocok. Gunakan koordinat manual di bawah.",
            "No matching cities. Use manual coordinates below."),
        ["SettingsClearSearchButton"] = new("Hapus pencarian", "Clear search"),
        ["SettingsManualCoordinatesLabel"] = new("Koordinat Manual", "Manual Coordinates"),
        ["SettingsLocationNameLabel"] = new("Nama Lokasi", "Location Name"),
        ["SettingsLatitudeLabel"] = new("Lintang", "Latitude"),
        ["SettingsLongitudeLabel"] = new("Bujur", "Longitude"),
        ["SettingsUtcOffsetLabel"] = new("Zona Waktu (UTC menit)", "Time Zone (UTC minutes)"),

        ["SettingsAudioSection"] = new("Suara & Notifikasi", "Sound & Notifications"),
        ["SettingsSilentModeLabel"] = new("Mode Senyap (tanpa suara)", "Silent Mode (no sound)"),
        ["SettingsCustomAudioLabel"] = new("Audio Adzan Kustom (MP3 / WAV)", "Custom Adzan Audio (MP3 / WAV)"),
        ["SettingsCustomAudioDefault"] = new("Bunyi lembut bawaan", "Built-in soft chime"),
        ["SettingsBrowseAudioButton"] = new("Pilih File...", "Browse..."),
        ["SettingsTestAudioButton"] = new("Uji Suara", "Test Sound"),
        ["SettingsClearAudioButton"] = new("Hapus Pilihan", "Clear"),
        ["SettingsPrePrayerLabel"] = new("Pengingat Pra-waktu", "Pre-Prayer Reminder"),
        ["SettingsAudioFilter"] = new("File Audio (*.mp3;*.wav)|*.mp3;*.wav", "Audio Files (*.mp3;*.wav)|*.mp3;*.wav"),

        ["SettingsScheduleSection"] = new("Jadwal & Metode Hisab", "Schedule & Calculation Method"),
        ["SettingsMethodLabel"] = new("Metode Hisab", "Calculation Method"),
        ["SettingsManualOffsetLabel"] = new("Koreksi Menit Manual (-10 s.d. +10)", "Manual Minute Offset (-10 to +10)"),

        ["SettingsGeneralSection"] = new("Umum", "General"),
        ["SettingsLanguageLabel"] = new("Bahasa Antarmuka", "Interface Language"),
        ["SettingsLanguageId"] = new("Indonesia", "Indonesian"),
        ["SettingsLanguageEn"] = new("Inggris", "English"),
        ["SettingsAutoStartLabel"] = new("Mulai otomatis saat Windows menyala", "Start automatically with Windows"),
        ["SettingsValidationError"] = new(
            "Periksa kembali nilai koordinat atau koreksi menit yang dimasukkan.",
            "Please check the entered coordinates or minute offset values.")
    };

    public static IReadOnlyCollection<string> AllKeys => Table.Keys;

    public static string Get(string key, string language)
    {
        if (string.IsNullOrEmpty(key) || !Table.TryGetValue(key, out LocalizedPair pair))
        {
            return key ?? string.Empty;
        }

        return IsEnglish(language) ? pair.En : pair.Id;
    }

    public static string PrayerLabel(PrayerName prayer, string language)
    {
        bool en = IsEnglish(language);
        return prayer switch
        {
            PrayerName.Imsak => "Imsak",
            PrayerName.Subuh => en ? "Fajr" : "Subuh",
            PrayerName.Syuruq => en ? "Sunrise" : "Syuruq",
            PrayerName.Dhuha => en ? "Duha" : "Dhuha",
            PrayerName.Dzuhur => en ? "Dhuhr" : "Dzuhur",
            PrayerName.Ashar => en ? "Asr" : "Ashar",
            PrayerName.Maghrib => "Maghrib",
            PrayerName.Isya => en ? "Isha" : "Isya",
            _ => throw new ArgumentOutOfRangeException(nameof(prayer), prayer, "Unknown prayer name.")
        };
    }

    public static string MethodLabel(CalculationMethod method, string language)
    {
        return method switch
        {
            CalculationMethod.KemenagRI => "Kemenag RI",
            CalculationMethod.Muhammadiyah => "Muhammadiyah",
            CalculationMethod.MWL => "MWL",
            CalculationMethod.UmmAlQura => "Umm al-Qura",
            CalculationMethod.ISNA => "ISNA",
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown calculation method.")
        };
    }

    public static string SourceFooter(ScheduleSource source, bool fromCache, CalculationMethod method, string language)
    {
        string prefix = Get("SourceFooterPrefix", language);
        string methodName = MethodLabel(method, language);
        string cacheOrOnline = Get(fromCache ? "SourceCacheTag" : "SourceOnlineTag", language);

        return source switch
        {
            ScheduleSource.KemenagApi => $"{prefix}: {Get("SourceKemenag", language)}, {cacheOrOnline}",
            ScheduleSource.AladhanApi => $"{prefix}: Aladhan ({methodName}), {cacheOrOnline}",
            ScheduleSource.OfflineHisab => $"{prefix}: {Get("SourceOfflineHisab", language)}, {methodName}",
            _ => $"{prefix}: {Get("SourceOfflineHisab", language)}, {methodName}"
        };
    }

    private static bool IsEnglish(string? language) =>
        !string.IsNullOrWhiteSpace(language) &&
        language!.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);
}
