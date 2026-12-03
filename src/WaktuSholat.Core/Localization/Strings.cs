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
        ["CommonSecondSuffix"] = new("detik", "seconds"),

        ["TrayOpenSchedule"] = new("Buka Jadwal", "Open Schedule"),
        ["TraySilentMode"] = new("Mode Senyap", "Silent Mode"),
        ["TrayStopAudio"] = new("Hentikan Audio", "Stop Audio"),
        ["TrayAutoStart"] = new("Mulai Otomatis saat Windows Nyala", "Start Automatically with Windows"),
        ["TrayInstallUpdate"] = new("Pasang Pembaruan (v{0})", "Install Update (v{0})"),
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
        ["PopupCurrentPrayerBadge"] = new("Saat ini", "Now"),
        ["PopupLocationFallbackBanner"] = new(
            "Lokasi sementara: Jakarta. Klik untuk memilih kota Anda.",
            "Temporary location: Jakarta. Click to choose your city."),
        ["PopupUpdateReadyBanner"] = new("Pembaruan v{0} siap dipasang. Klik untuk perbarui.", "Update v{0} is ready. Click to install."),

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
        ["SettingsNotificationDurationLabel"] = new("Durasi Tampil Notifikasi", "Notification Display Duration"),
        ["SettingsNotificationDurationManual"] = new("Sampai ditutup manual", "Until closed manually"),
        ["SettingsAudioFilter"] = new("File Audio (*.mp3;*.wav)|*.mp3;*.wav", "Audio Files (*.mp3;*.wav)|*.mp3;*.wav"),

        ["SettingsScheduleSection"] = new("Jadwal & Metode Hisab", "Schedule & Calculation Method"),
        ["SettingsMethodLabel"] = new("Metode Hisab", "Calculation Method"),
        ["SettingsManualOffsetLabel"] = new("Koreksi Menit Manual (-10 s.d. +10)", "Manual Minute Offset (-10 to +10)"),
        ["SettingsRefreshScheduleButton"] = new("Muat Ulang Jadwal Sekarang", "Refresh Schedule Now"),
        ["SettingsRefreshingSchedule"] = new("Memuat jadwal terbaru...", "Refreshing schedule..."),
        ["SettingsRefreshScheduleSuccess"] = new("Jadwal terbaru berhasil dimuat dari {0} pada {1}.", "Latest schedule loaded from {0} at {1}."),
        ["SettingsRefreshScheduleFailed"] = new("Gagal terhubung ke server jadwal. Menggunakan cache lokal atau hisab offline.", "Could not reach schedule server. Using local cache or offline calculation."),

        ["SettingsGeneralSection"] = new("Umum", "General"),
        ["SettingsLanguageLabel"] = new("Bahasa Antarmuka", "Interface Language"),
        ["SettingsLanguageId"] = new("Indonesia", "Indonesian"),
        ["SettingsLanguageEn"] = new("Inggris", "English"),
        ["SettingsAutoStartLabel"] = new("Mulai otomatis saat Windows menyala", "Start automatically with Windows"),
        ["SettingsUpdateSection"] = new("Pembaruan Aplikasi", "App Updates"),
        ["SettingsCurrentVersionLabel"] = new("Versi terpasang: {0}", "Installed version: {0}"),
        ["SettingsAutoUpdateLabel"] = new("Periksa dan unduh pembaruan otomatis", "Check and download updates automatically"),
        ["SettingsUpdateFeedLabel"] = new("Sumber Pembaruan (GitHub owner/repo atau URL manifest HTTPS)", "Update Source (GitHub owner/repo or HTTPS manifest URL)"),
        ["SettingsUpdateFeedPlaceholder"] = new("Contoh: username/waktu-sholat atau https://.../latest.json", "Example: username/waktu-sholat or https://.../latest.json"),
        ["SettingsCheckUpdateButton"] = new("Periksa Pembaruan", "Check for Updates"),
        ["SettingsCheckingUpdate"] = new("Memeriksa pembaruan...", "Checking for updates..."),
        ["SettingsDownloadingUpdate"] = new("Mengunduh pembaruan v{0}...", "Downloading update v{0}..."),
        ["SettingsInstallUpdateButton"] = new("Pasang & Mulai Ulang", "Install & Restart"),
        ["SettingsUpdateNotConfigured"] = new("Masukkan repositori GitHub atau URL manifest pembaruan terlebih dahulu.", "Enter a GitHub repository or update manifest URL first."),
        ["SettingsUpdateInvalidFeed"] = new("Format sumber pembaruan tidak valid atau harus memakai HTTPS.", "Update source is invalid or must use HTTPS."),
        ["SettingsUpdateUpToDate"] = new("Aplikasi sudah menggunakan versi terbaru (v{0}).", "You are already on the latest version (v{0})."),
        ["SettingsUpdateReady"] = new("Pembaruan v{0} siap dipasang tanpa unduh ulang.", "Update v{0} is downloaded and ready to install."),
        ["SettingsUpdateFailed"] = new("Gagal memeriksa atau mengunduh pembaruan: {0}", "Could not check or download update: {0}"),
        ["ToastUpdateReadyTitle"] = new("Pembaruan Waktu Sholat v{0} Siap", "Waktu Sholat v{0} Update Ready"),
        ["ToastUpdateReadyBody"] = new("Klik untuk memasang pembaruan dan memulai ulang aplikasi.", "Click to install the update and restart the app."),
        ["UpdateConfirmTitle"] = new("Pasang Pembaruan Waktu Sholat", "Install Waktu Sholat Update"),
        ["UpdateConfirmBody"] = new("Versi {0} sudah siap dipasang. Aplikasi akan menutup sebentar untuk memperbarui dan berjalan kembali secara otomatis. Lanjutkan?", "Version {0} is ready to install. The app will close briefly to update and restart automatically. Continue?"),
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
