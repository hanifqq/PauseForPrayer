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
        ["AppTitle"] = new("Pause For Prayer", "Pause For Prayer"),

        ["CommonSave"] = new("Simpan", "Save"),
        ["CommonCancel"] = new("Batal", "Cancel"),
        ["CommonClose"] = new("Tutup", "Close"),
        ["CommonEnabled"] = new("Aktif", "Enabled"),
        ["CommonDisabled"] = new("Nonaktif", "Disabled"),
        ["CommonOff"] = new("Mati", "Off"),
        ["CommonMinuteSuffix"] = new("menit", "minutes"),
        ["CommonSecondSuffix"] = new("detik", "seconds"),
        ["CommonDaySuffix"] = new("hari", "days"),

        ["PrayerFriday"] = new("Salat Jumat", "Jumuah Prayer"),
        ["PrayerEidFitr"] = new("Salat Idulfitri", "Eid al-Fitr Prayer"),
        ["PrayerEidAdha"] = new("Salat Iduladha", "Eid al-Adha Prayer"),

        ["TrayOpenSchedule"] = new("Buka Jadwal", "Open Schedule"),
        ["TrayOpenCalendar"] = new("Kalender Jadwal", "Prayer Calendar"),
        ["TraySilentMode"] = new("Mode Senyap", "Silent Mode"),
        ["TrayStopAudio"] = new("Hentikan Audio", "Stop Audio"),
        ["TrayAutoStart"] = new("Mulai Otomatis saat Windows Menyala", "Start Automatically with Windows"),
        ["TrayInstallUpdate"] = new("Pasang Pembaruan (v{0})", "Install Update (v{0})"),
        ["TraySettings"] = new("Pengaturan", "Settings"),
        ["TrayAbout"] = new("Tentang Pause For Prayer", "About Pause For Prayer"),
        ["TrayExit"] = new("Keluar", "Exit"),

        ["TooltipCountdown"] = new("{0} dalam {1} ({2})", "{0} in {1} ({2})"),
        ["TooltipTomorrowSubuh"] = new("Subuh besok dalam {0} ({1})", "Tomorrow's Fajr in {0} ({1})"),
        ["TooltipSilentSuffix"] = new("Mode Senyap", "Silent Mode"),

        ["PopupSilentToggleSilent"] = new("Senyap", "Silent"),
        ["PopupSilentToggleSound"] = new("Bersuara", "Sound"),
        ["PopupStopAudio"] = new("Hentikan Audio", "Stop Audio"),
        ["PopupCalendarButton"] = new("Kalender Jadwal", "Prayer Calendar"),
        ["PopupSettingsButton"] = new("Pengaturan", "Settings"),
        ["PopupCountdownFormat"] = new("Menuju {0} dalam {1}", "{0} in {1}"),
        ["PopupTomorrowSubuhCountdown"] = new("Menuju Subuh besok dalam {0}", "Tomorrow's Fajr in {0}"),
        ["PopupTodayScheduleTitle"] = new("Jadwal Hari Ini", "Today's Schedule"),
        ["PopupCurrentPrayerBadge"] = new("Saat ini", "Now"),
        ["PopupLocationFallbackBanner"] = new(
            "Lokasi sementara: Jakarta. Klik untuk memilih kota Anda.",
            "Temporary location: Jakarta. Click to choose your city."),
        ["PopupUpdateReadyBanner"] = new("Pembaruan v{0} siap dipasang. Klik untuk memperbarui.", "Update v{0} is ready. Click to install."),

        ["CalendarWindowTitle"] = new("Kalender - Pause For Prayer", "Calendar - Pause For Prayer"),
        ["CalendarTodayButton"] = new("Hari Ini", "Today"),
        ["CalendarPrevMonthTooltip"] = new("Bulan sebelumnya", "Previous month"),
        ["CalendarNextMonthTooltip"] = new("Bulan berikutnya", "Next month"),
        ["CalendarMonthLabel"] = new("Bulan", "Month"),
        ["CalendarYearLabel"] = new("Tahun", "Year"),
        ["CalendarCopyScheduleButton"] = new("Salin Jadwal", "Copy Schedule"),
        ["CalendarCopiedFeedback"] = new("Jadwal disalin", "Schedule copied"),
        ["CalendarLoadingOnline"] = new("Memuat jadwal resmi bulan ini...", "Loading official monthly schedule..."),
        ["CalendarSpecialFriday"] = new("Hari Jumat", "Friday"),
        ["CalendarSpecialRamadan"] = new("Awal Ramadan", "Start of Ramadan"),
        ["CalendarSpecialEidFitr"] = new("Idulfitri", "Eid al-Fitr"),
        ["CalendarSpecialEidAdha"] = new("Iduladha", "Eid al-Adha"),
        ["CalendarLegendToday"] = new("Hari ini", "Today"),
        ["CalendarLegendFriday"] = new("Jumat", "Friday"),
        ["CalendarLegendSpecial"] = new("Ramadan / Hari Raya", "Ramadan / Eid"),
        ["CalendarClipboardHeader"] = new("Pause For Prayer - {0}", "Pause For Prayer - {0}"),

        ["SourceKemenag"] = new("Kemenag RI", "Kemenag RI"),
        ["SourceAladhan"] = new("Aladhan API", "Aladhan API"),
        ["SourceOfflineHisab"] = new("Hisab Luring", "Offline Hisab"),
        ["SourceCacheTag"] = new("data lokal bulanan", "monthly cache"),
        ["SourceOnlineTag"] = new("daring", "online"),
        ["SourceFooterPrefix"] = new("Sumber", "Source"),

        ["ToastPrePrayerTitle"] = new("Pengingat Waktu {0}", "{0} Reminder"),
        ["ToastPrePrayerBody"] = new("{0} menit lagi menuju waktu {1} ({2})", "{0} minutes until {1} ({2})"),
        ["ToastExactTimeTitle"] = new("Waktu {0} Telah Tiba", "Time for {0}"),
        ["ToastExactTimeBody"] = new("Waktu {0} ({1}) untuk {2}", "It is time for {0} ({1}) in {2}"),
        ["ToastEndingSoonTitle"] = new("Waktu {0} Akan Segera Habis", "{0} Time Ending Soon"),
        ["ToastEndingSoonBody"] = new("{0} menit lagi waktu {1} berakhir ({2}). Tinggalkan pekerjaan sejenak jika belum salat {1}.", "{0} minutes left before {1} ends ({2}). Pause your work if you have not prayed {1} yet."),
        ["ToastEndingSoonCombinedBody"] = new("{0} menit lagi waktu {1} berakhir dan masuk {2} ({3}). Tinggalkan pekerjaan sejenak jika belum salat {1}.", "{0} minutes until {1} ends and {2} begins ({3}). Pause your work if you have not prayed {1} yet."),
        ["ToastIdleWaitingHint"] = new("Menunggu aktivitas pengguna...", "Waiting for user activity..."),
        ["ToastStopAudio"] = new("Hentikan Audio", "Stop Audio"),

        ["SettingsTitle"] = new("Pengaturan Pause For Prayer", "Pause For Prayer Settings"),
        ["SettingsTabLocation"] = new("Lokasi", "Location"),
        ["SettingsTabSchedule"] = new("Jadwal dan Hari Khusus", "Schedule & Special Days"),
        ["SettingsTabAudio"] = new("Suara dan Notifikasi", "Sound & Notifications"),
        ["SettingsTabGeneral"] = new("Umum dan Pembaruan", "General & Updates"),
        ["SettingsLocationSection"] = new("Lokasi", "Location"),
        ["SettingsDetectIpButton"] = new("Deteksi Otomatis melalui IP", "Auto-Detect via IP"),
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
        ["SettingsQuickSearchPlaceholder"] = new("Cari negara, provinsi, atau kota...", "Search country, province, or city..."),
        ["SettingsSearchCityPlaceholder"] = new("Cari negara, provinsi, atau kota...", "Search country, province, or city..."),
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

        ["SettingsAudioSection"] = new("Suara dan Notifikasi", "Sound & Notifications"),
        ["SettingsSilentModeLabel"] = new("Mode Senyap (tanpa suara)", "Silent Mode (no sound)"),
        ["SettingsCustomAudioLabel"] = new("Audio Azan Kustom (MP3 / WAV)", "Custom Adzan Audio (MP3 / WAV)"),
        ["SettingsCustomAudioDefault"] = new("Bunyi lembut bawaan", "Built-in soft chime"),
        ["SettingsBrowseAudioButton"] = new("Pilih Berkas...", "Browse..."),
        ["SettingsTestAudioButton"] = new("Uji Suara", "Test Sound"),
        ["SettingsClearAudioButton"] = new("Hapus Pilihan", "Clear"),
        ["SettingsPrePrayerLabel"] = new("Pengingat Prawaktu", "Pre-Prayer Reminder"),
        ["SettingsEndingSoonLabel"] = new("Pengingat Akhir Waktu", "Ending-Soon Reminder"),
        ["SettingsEndingSoonOptionFormat"] = new("{0} menit sebelum berakhir", "{0} minutes before end"),
        ["SettingsNotificationDurationLabel"] = new("Durasi Tampil Notifikasi", "Notification Display Duration"),
        ["SettingsNotificationDurationManual"] = new("Sampai ditutup manual", "Until closed manually"),
        ["SettingsAudioSlotsSection"] = new("Audio dan Volume tiap Fase", "Audio & Volume by Phase"),
        ["SettingsPrePrayerAudioLabel"] = new("Audio Prawaktu", "Pre-Prayer Audio"),
        ["SettingsPrePrayerAudioDefault"] = new("Nada Prawaktu bawaan (Hijaz)", "Built-in Pre-Prayer chime (Hijaz)"),
        ["SettingsExactTimeAudioLabel"] = new("Audio Waktu Azan", "Adzan Time Audio"),
        ["SettingsExactTimeAudioDefault"] = new("Nada Waktu Azan bawaan (Hijaz)", "Built-in Adzan Time chime (Hijaz)"),
        ["SettingsEndingSoonAudioLabel"] = new("Audio Waktu Hampir Habis", "Ending-Soon Audio"),
        ["SettingsEndingSoonAudioDefault"] = new("Nada Akhir Waktu bawaan (Hijaz)", "Built-in Ending-Soon chime (Hijaz)"),
        ["SettingsFridayAudioLabel"] = new("Audio Salat Jumat dan Hari Raya (opsional)", "Jumuah & Eid Prayer Audio (optional)"),
        ["SettingsFridayAudioDefault"] = new("Nada Salat Jumat dan Hari Raya bawaan (Hijaz)", "Built-in Jumuah & Eid chime (Hijaz)"),
        ["SettingsFridayAudioFollowsExact"] = new("Ikuti Audio Waktu Azan kustom", "Follows custom Adzan Time audio"),
        ["SettingsVolumeLabel"] = new("Volume", "Volume"),
        ["SettingsTestNotificationSection"] = new("Uji Notifikasi", "Test Notification"),
        ["SettingsTestNotificationPhaseLabel"] = new("Fase Notifikasi", "Notification Phase"),
        ["SettingsPhasePrePrayer"] = new("Prawaktu", "Pre-Prayer"),
        ["SettingsPhaseExactTime"] = new("Waktu Azan", "Adzan Time"),
        ["SettingsPhaseEndingSoon"] = new("Waktu Hampir Habis", "Ending Soon"),
        ["SettingsPhaseSpecialDay"] = new("Waktu Salat Jumat / Hari Raya", "Jumuah / Eid Prayer Time"),
        ["SettingsSimulateIdleLabel"] = new("Simulasi kondisi idle (bertahan sampai mouse atau papan ketik bergerak)", "Simulate idle state (persists until mouse or keyboard activity)"),
        ["SettingsTestNotificationButton"] = new("Kirim Notifikasi Uji", "Send Test Notification"),
        ["SettingsAudioFilter"] = new("Berkas Audio (*.mp3;*.wav)|*.mp3;*.wav", "Audio Files (*.mp3;*.wav)|*.mp3;*.wav"),

        ["SettingsScheduleSection"] = new("Jadwal dan Metode Hisab", "Schedule & Calculation Method"),
        ["SettingsMethodLabel"] = new("Metode Hisab", "Calculation Method"),
        ["SettingsManualOffsetLabel"] = new("Koreksi Menit Manual (-10 s.d. +10)", "Manual Minute Offset (-10 to +10)"),
        ["SettingsHijriOffsetLabel"] = new("Koreksi Tanggal Hijriah (-2 s.d. +2 hari)", "Hijri Date Correction (-2 to +2 days)"),
        ["SettingsSpecialDaysSection"] = new("Hari Jumat dan Hari Raya", "Friday & Eid Schedule"),
        ["SettingsFridayModeLabel"] = new("Ubah Zuhur menjadi Salat Jumat setiap hari Jumat", "Switch Dhuhr to Jumuah Prayer every Friday"),
        ["SettingsFridayPrePrayerLabel"] = new("Pengingat Prawaktu Salat Jumat", "Jumuah Pre-Prayer Reminder"),
        ["SettingsEidNote"] = new("Salat Idulfitri (1 Syawal) dan Salat Iduladha (10 Zulhijah) otomatis tampil mengikuti awal waktu Duha sesuai tanggal Hijriah terkoreksi.", "Eid al-Fitr (1 Shawwal) and Eid al-Adha (10 Dhu al-Hijjah) automatically appear at Duha time using the adjusted Hijri date."),
        ["SettingsRefreshScheduleButton"] = new("Muat Ulang Jadwal Sekarang", "Refresh Schedule Now"),
        ["SettingsRefreshingSchedule"] = new("Memuat jadwal terbaru...", "Refreshing schedule..."),
        ["SettingsRefreshScheduleSuccess"] = new("Jadwal terbaru berhasil dimuat dari {0} pada {1}.", "Latest schedule loaded from {0} at {1}."),
        ["SettingsRefreshScheduleFailed"] = new("Gagal terhubung ke server jadwal. Menggunakan data lokal atau hisab luring.", "Could not reach schedule server. Using local cache or offline calculation."),

        ["SettingsGeneralSection"] = new("Umum", "General"),
        ["SettingsLanguageLabel"] = new("Bahasa Antarmuka", "Interface Language"),
        ["SettingsLanguageId"] = new("Bahasa Indonesia", "Indonesian"),
        ["SettingsLanguageEn"] = new("Bahasa Inggris", "English"),
        ["SettingsAutoStartLabel"] = new("Mulai otomatis saat Windows menyala", "Start automatically with Windows"),
        ["SettingsThemeSection"] = new("Tampilan dan Tema", "Appearance & Theme"),
        ["SettingsThemeModeLabel"] = new("Mode Tampilan", "Appearance Mode"),
        ["SettingsThemeModeSystem"] = new("Ikuti Windows", "Follow Windows"),
        ["SettingsThemeModeLight"] = new("Terang", "Light"),
        ["SettingsThemeModeDark"] = new("Gelap", "Dark"),
        ["SettingsThemePackLabel"] = new("Paket Tema", "Theme Pack"),
        ["ThemePackMadinahEmerald"] = new("Zamrud Madinah", "Madinah Emerald"),
        ["ThemePackQubaSandGold"] = new("Pasir Emas Quba", "Quba Sand & Gold"),
        ["ThemePackAndalusCobalt"] = new("Kobalt Andalus", "Andalus Cobalt"),
        ["ThemePackFajrMist"] = new("Kabut Fajar", "Fajr Mist"),
        ["ThemePackSaffronClay"] = new("Terakota Safron", "Saffron Clay"),
        ["SettingsAboutButton"] = new("Tentang", "About"),
        ["AboutWindowTitle"] = new("Tentang Pause For Prayer", "About Pause For Prayer"),
        ["AboutVersionFormat"] = new("Versi {0}", "Version {0}"),
        ["AboutStory"] = new(
            "Aplikasi ini dibangun sebagai pengingat di tengah kesibukan urusan dunia. Di kantor kita sering terburu-buru mengejar tenggat, namun lupa akan kewajiban akhirat hingga salat pun terlambat. Berhenti sejenak untuk menunaikan salat.",
            "Built as a gentle reminder amid worldly busyness. At work we rush to meet deadlines, yet forget our duty for the hereafter and end up praying late. Pause for a moment and answer the call to prayer."),
        ["AboutDeveloperLabel"] = new("Pengembang", "Developer"),
        ["AboutDeveloperName"] = new("Rifqi Hanif Sulthani", "Rifqi Hanif Sulthani"),
        ["SettingsUpdateSection"] = new("Pembaruan Aplikasi", "App Updates"),
        ["SettingsCurrentVersionLabel"] = new("Versi terpasang: {0}", "Installed version: {0}"),
        ["SettingsAutoUpdateLabel"] = new("Periksa dan unduh pembaruan otomatis", "Check and download updates automatically"),
        ["SettingsUpdateFeedLabel"] = new("Sumber Pembaruan (GitHub pemilik/repo atau URL manifes HTTPS)", "Update Source (GitHub owner/repo or HTTPS manifest URL)"),
        ["SettingsUpdateFeedPlaceholder"] = new("Contoh: pengguna/waktu-salat atau https://.../latest.json", "Example: username/waktu-sholat or https://.../latest.json"),
        ["SettingsCheckUpdateButton"] = new("Periksa Pembaruan", "Check for Updates"),
        ["SettingsCheckingUpdate"] = new("Memeriksa pembaruan...", "Checking for updates..."),
        ["SettingsDownloadingUpdate"] = new("Mengunduh pembaruan v{0}...", "Downloading update v{0}..."),
        ["SettingsInstallUpdateButton"] = new("Pasang dan Mulai Ulang", "Install & Restart"),
        ["SettingsUpdateNotConfigured"] = new("Masukkan repositori GitHub atau URL manifes pembaruan terlebih dahulu.", "Enter a GitHub repository or update manifest URL first."),
        ["SettingsUpdateInvalidFeed"] = new("Format sumber pembaruan tidak valid atau harus memakai HTTPS.", "Update source is invalid or must use HTTPS."),
        ["SettingsUpdateUpToDate"] = new("Aplikasi sudah menggunakan versi terbaru (v{0}).", "You are already on the latest version (v{0})."),
        ["SettingsUpdateReady"] = new("Pembaruan v{0} siap dipasang tanpa mengunduh ulang.", "Update v{0} is downloaded and ready to install."),
        ["SettingsUpdateFailed"] = new("Gagal memeriksa atau mengunduh pembaruan: {0}", "Could not check or download update: {0}"),
        ["ToastUpdateReadyTitle"] = new("Pembaruan Pause For Prayer v{0} Siap", "Pause For Prayer v{0} Update Ready"),
        ["ToastUpdateReadyBody"] = new("Klik untuk memasang pembaruan dan memulai ulang aplikasi.", "Click to install the update and restart the app."),
        ["UpdateConfirmTitle"] = new("Pasang Pembaruan Pause For Prayer", "Install Pause For Prayer Update"),
        ["UpdateConfirmBody"] = new("Versi {0} sudah siap dipasang. Aplikasi akan ditutup sejenak untuk pembaruan, lalu berjalan kembali secara otomatis. Lanjutkan?", "Version {0} is ready to install. The app will close briefly to update and restart automatically. Continue?"),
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
            PrayerName.Syuruq => en ? "Sunrise" : "Syuruk",
            PrayerName.Dhuha => en ? "Duha" : "Duha",
            PrayerName.Dzuhur => en ? "Dhuhr" : "Zuhur",
            PrayerName.Ashar => en ? "Asr" : "Asar",
            PrayerName.Maghrib => en ? "Maghrib" : "Magrib",
            PrayerName.Isya => en ? "Isha" : "Isya",
            _ => throw new ArgumentOutOfRangeException(nameof(prayer), prayer, "Unknown prayer name.")
        };
    }

    public static string ThemePackLabel(ThemePack pack, string language) => pack switch
    {
        ThemePack.MadinahEmerald => Get("ThemePackMadinahEmerald", language),
        ThemePack.QubaSandGold => Get("ThemePackQubaSandGold", language),
        ThemePack.AndalusCobalt => Get("ThemePackAndalusCobalt", language),
        ThemePack.FajrMist => Get("ThemePackFajrMist", language),
        ThemePack.SaffronClay => Get("ThemePackSaffronClay", language),
        _ => Get("ThemePackMadinahEmerald", language)
    };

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
