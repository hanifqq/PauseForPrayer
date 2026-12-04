# Rancangan Pembaruan: Notifikasi Adaptif Idle, Audio Tiga Fase, dan Jadwal Hari Khusus

Tanggal: 4 Desember 2026
Branch: feat/waktu-sholat-desktop
Basis Dokumen: [feature_update_prd.md](file:///c:/Users/Hanif/Downloads/feature_update_prd.md)

## 1. Latar Belakang dan Tujuan

Pembaruan ini membuat aplikasi Waktu Salat Desktop lebih adaptif terhadap pola kerja pengguna kantor dan konteks ibadah harian:
1. Notifikasi tidak terlewat saat pengguna meninggalkan meja kerja karena kartu notifikasi tetap bertahan selama komputer idle dan baru mulai menghitung mundur setelah ada input kembali.
2. Pengguna dapat menguji tampilan notifikasi, audio tiap fase, dan perilaku idle secara langsung dari Pengaturan tanpa menunggu waktu salat tiba.
3. Jadwal hari Jumat otomatis menampilkan Salat Jumat beserta pengingat awal terpisah, sedangkan tanggal 1 Syawal dan 10 Zulhijah otomatis menampilkan Salat Id sesuai awal Duha dengan opsi koreksi kalender Hijriah.
4. Suara pengingat dipisah ke tiga slot terkonfigurasi masing-masing berkas audio dan volumenya: Prawaktu, Waktu Azan, dan Waktu Hampir Habis.

## 2. Sasaran, Non-Sasaran, dan Batasan

Sasaran:
- Deteksi status idle Windows berbasis waktu input terakhir mouse atau papan ketik dengan ambang batas 60 detik.
- Panel Uji Notifikasi pada Pengaturan yang memakai nilai formulir aktif saat itu agar bisa diuji sebelum disimpan.
- Penyesuaian jadwal otomatis hari Jumat (bawaan aktif, dapat dimatikan pengguna) dan Hari Raya Idulfitri serta Iduladha berbasis koreksi kalender Hijriah dari -2 sampai +2 hari.
- Tiga slot audio terpisah beserta kontrol volume 0 sampai 100 persen melalui WinMM MCI, ditambah pilihan audio khusus Jumat yang bila kosong mengikuti Audio Waktu Azan.
- Tata letak jendela Pengaturan empat tab agar seluruh kontrol tetap ringkas dan mudah dipindai.

Non-Sasaran:
- Tidak menambah pustaka NuGet pihak ketiga pada runtime aplikasi maupun mengaktifkan kembali MediaPlayer WPF yang bergantung pada Windows Media Player.
- Tidak mengubah identifikasi pemasang (`AppId`), nama berkas terpasang (`WaktuSholat.exe`), maupun lokasi penyimpanan pengguna di `%LOCALAPPDATA%\WaktuSholat`.
- Tidak mengubah aturan jam masuk selain Duha sebagai awal waktu Salat Id.

Batasan:
- Target runtime tetap `.NET Framework 4.8` untuk Windows 10 dan Windows 11 tanpa hak administrator.
- Ukuran pemasang hasil build tetap di bawah 3 MB.
- Seluruh teks bahasa Indonesia mengikuti KBBI VI dan EYD V tanpa emoji maupun tanda pisah panjang.
- Berkas `settings.json` versi lama wajib dimuat tanpa galat, dengan migrasi otomatis nilai `CustomAudioPath` lama ke slot `ExactTimeAudio`.

## 3. Pendekatan yang Dipertimbangkan dan Keputusan

Tiga pendekatan telah dikaji:
- **Pendekatan A (Dipilih):** Mengorganisasi ulang [SettingsWindow.xaml](file:///d:/Antigravity/Islamic%20Tools/src/WaktuSholat.App/Views/SettingsWindow.xaml) ke dalam 4 tab ringkas, menambah `SpecialDayResolver` dan `AudioSlotSettings` di `WaktuSholat.Core`, serta menambah `UserIdleDetector` berbasis `GetLastInputInfo` di `WaktuSholat.App`. Pendekatan ini dipilih karena menjaga tinggi jendela Pengaturan tetap ringkas, memisahkan logika bisnis murni agar mudah diuji unit, dan menjaga alur Simpan maupun Batal dalam satu jendela.
- **Pendekatan B (Ditolak):** Menumpuk semua kartu kontrol baru di dalam satu `ScrollViewer` panjang seperti versi sebelumnya. Ditolak karena menjadikan halaman terlalu panjang dan menyulitkan akses cepat ke tombol Uji Notifikasi, koreksi Hijriah, serta pembaruan aplikasi.
- **Pendekatan C (Ditolak):** Memecah pengaturan Audio dan Hari Khusus ke jendela dialog anak terpisah. Ditolak karena memecah state Simpan dan Batal di beberapa jendela.

## 4. Rancangan Komponen

### A. Notifikasi Adaptif Idle (`UserIdleDetector` dan `ToastNotificationWindow`)
- Komponen `UserIdleDetector` di `WaktuSholat.App.Services` memanggil API Win32 `GetLastInputInfo` di `user32.dll` untuk membaca `dwTime` (tick saat input mouse atau papan ketik terakhir terjadi) dan menghitung selisih terhadap `Environment.TickCount` secara aman terhadap rollover 32-bit.
- Ambang batas idle ditetapkan 60 detik (`IdleThresholdMs = 60000`).
- Pada `ToastNotificationWindow`:
  - Parameter tambahan `bool forceIdle = false` ditambahkan pada `ShowToast` dan konstruktor untuk mendukung simulasi dari panel Uji Notifikasi.
  - Saat notifikasi tampil, apabila `forceIdle` bernilai benar atau `UserIdleDetector.IsUserIdle(60000)` bernilai benar, timer tutup otomatis tidak langsung dijalankan.
  - Sebagai gantinya, timer pengamat input (`DispatcherTimer`, interval 250 ms) menunggu jeda stabilisasi 350 ms setelah jendela muncul (agar klik tombol Uji Notifikasi tidak langsung membatalkan status simulasi), lalu memantau perubahan `GetLastInputInfo().dwTime`.
  - Ketika terdeteksi input pengguna baru (`dwTime` berubah lebih baru dibanding saat jendela mulai mengamati), timer pengamat berhenti, petunjuk status di kartu berubah menjadi hitungan tutup normal, dan timer hitung mundur tutup otomatis (`NotificationDurationSeconds`, bawaan 15 detik) mulai berjalan.
  - Bila komputer tidak sedang idle dan tidak disimulasikan idle, hitung mundur 15 detik langsung berjalan sejak notifikasi muncul, tetap menjeda saat kursor diarahkan ke atas kartu.
  - Mode manual (`NotificationDurationSeconds == 0`) tetap bertahan hingga pengguna menutup kartu.

### B. Panel Uji Notifikasi di Pengaturan (`SettingsWindow`)
- Ditempatkan di dalam tab Suara dan Notifikasi:
  - Dropdown fase notifikasi (`TestNotificationPhaseComboBox`): `Prawaktu` (`PrePrayer`), `Waktu Azan` (`ExactTime`), dan `Waktu Hampir Habis` (`EndingSoon`).
  - Kotak centang `Simulasi kondisi idle` (`SimulateIdleCheckBox`).
  - Tombol `Uji Notifikasi` (`TestNotificationButton`).
- `TrayController` menyediakan delegasi pratinjau notifikasi ke `SettingsWindow` dengan menerima kandidat pengaturan yang sedang tampil pada form (`AudioSlots`, `FridayModeEnabled`, `FridayPrePrayerMinutes`, `FridayAudioPath`, `SilentMode`, `NotificationDurationSeconds`, `Language`, `Location`) beserta fase dan `simulateIdle`.
- Saat ditekan, `TrayController` menyusun teks judul, isi notifikasi, dan pemutaran suara sesuai fase yang dipilih untuk salat contoh atau jadwal aktif hari berjalan, serta memicu `ToastNotificationWindow.ShowToast(..., forceIdle: simulateIdle)`.

### C. Jadwal Salat Jumat dan Hari Raya (`SpecialDayResolver` dan `NotificationScheduler`)
- Tambahan field pada `AppSettings` di `PrayerModels.cs` (dengan inisialisasi aman di `OnDeserializing` dan normalisasi di `SettingsStore`):
  - `bool FridayModeEnabled = true`
  - `int FridayPrePrayerMinutes = 30` (opsi valid: `0, 10, 15, 20, 30, 45, 60`; selain itu kembali ke `30`)
  - `string? FridayAudioPath = null` (kosong berarti memakai berkas pada `ExactTimeAudio`)
  - `int HijriOffsetDays = 0` (dijepit pada rentang `-2` sampai `+2`)
- Kelas statis `SpecialDayResolver` di `WaktuSholat.Core.Services`:
  - `ApplyHijriOffset(DateTime gregorianDate, int hijriOffsetDays)` menghitung kalender Hijriah terkoreksi berdasarkan `HijriDateFormatter.FromGregorian(gregorianDate.AddDays(clamp(hijriOffsetDays, -2, 2)))` sekaligus menyediakan metode bantuan pada `HijriDateFormatter` bila kalender daring/luring digunakan.
  - `ResolveEidPrayer(HijriDateInfo hijri)` mengembalikan `EidPrayerType.Idulfitri` bila `Month == 10 && Day == 1` (1 Syawal), `EidPrayerType.Iduladha` bila `Month == 12 && Day == 10` (10 Zulhijah), atau `None`.
  - `IsFridayPrayer(DateTime date, AppSettings settings)` bernilai benar bila `settings.FridayModeEnabled && date.DayOfWeek == DayOfWeek.Friday`.
- Tampilan jadwal dan hitung mundur:
  - Pada hari Jumat saat `FridayModeEnabled` aktif: label baris `Zuhur` di `PopupWindow`, teks hitung mundur, tooltip baki, dan judul notifikasi memakai label `Salat Jumat` (`Jumuah Prayer`).
  - Pada tanggal 1 Syawal atau 10 Zulhijah setelah koreksi `HijriOffsetDays`: baris `Duha` di `PopupWindow` menampilkan label `Salat Idulfitri` (`Eid al-Fitr Prayer`) atau `Salat Iduladha` (`Eid al-Adha Prayer`) dengan jam mulai mengikuti awal waktu Duha (`today.Dhuha`), termasuk tetap disorot saat waktu Duha berlangsung dan dihitung dalam target hitung mundur sebelum masuk waktu Duha.
- Pemicu di `NotificationScheduler`:
  - Pada hari Jumat saat `FridayModeEnabled` aktif, prawaktu untuk `PrayerName.Dzuhur` memakai `settings.FridayPrePrayerMinutes` (bila `> 0`) alih-alih `PrePrayerMinutes` reguler.
  - Pada hari Idulfitri atau Iduladha, waktu `today.Dhuha` memicu pengingat prawaktu (mengikuti `PrePrayerMinutes` bila `> 0`) dan tepat waktu `AlertType.ExactTime` dengan kunci dedup `yyyy-MM-dd:Dhuha:Pre` dan `yyyy-MM-dd:Dhuha:Exact`. Hari non-Id tetap tidak memicu notifikasi untuk Dhuha.

### D. Diferensiasi 3 Slot Audio dan Volume (`AudioSlotSettings`, `AudioPathResolver`, `AudioPlayerService`)
- Kelas `AudioSlotSettings` pada `PrayerModels.cs`:
  - `string? FilePath { get; set; }` (`null` atau kosong berarti bunyi lembut bawaan)
  - `int VolumePercent { get; set; }` (dijepit antara `0` sampai `100`)
- Properti baru pada `AppSettings`:
  - `AudioSlotSettings PrePrayerAudio` (bawaan `FilePath = null`, `VolumePercent = 80`)
  - `AudioSlotSettings ExactTimeAudio` (bawaan `FilePath = null`, `VolumePercent = 100`)
  - `AudioSlotSettings EndingSoonAudio` (bawaan `FilePath = null`, `VolumePercent = 80`)
  - `CustomAudioPath` dipertahankan sebagai `[DataMember]` untuk kompatibilitas baca file konfigurasi lama; saat normalisasi di `SettingsStore`, bila `ExactTimeAudio.FilePath` kosong dan `CustomAudioPath` terisi, nilainya otomatis disalin ke `ExactTimeAudio.FilePath`.
- Penentuan audio di `AudioPathResolver.Resolve(...)`:
  - Menerima `AppSettings settings`, `AlertType alertType`, `PrayerName prayer`, `DateTime date`, `bool forceSilent`, dan `Func<string, bool> fileExists` menjadi objek hasil `AudioPlaybackInstruction` berisi target (`None`, `BuiltInChime`, `CustomFile`), `FilePath`, dan `VolumePercent`.
  - Apabila `alertType == AlertType.ExactTime && prayer == PrayerName.Dzuhur && SpecialDayResolver.IsFridayPrayer(date, settings)` dan `!string.IsNullOrWhiteSpace(settings.FridayAudioPath)` dan `fileExists(settings.FridayAudioPath)`, memakai berkas `FridayAudioPath` dengan volume dari `ExactTimeAudio.VolumePercent`.
  - Selain kasus Jumat khusus di atas, masing-masing fase membaca slotnya (`PrePrayerAudio`, `ExactTimeAudio`, atau `EndingSoonAudio`); bila berkas kustom tidak diisi atau tidak ditemukan, otomatis jatuh ke `BuiltInChime` dengan volume slot tersebut.
- Pengaturan volume di `AudioPlayerService`:
  - Menambah overload `PlayPreview(string? audioPath, int volumePercent)` dan `PlayForAlert(..., AppSettings settings, PrayerName prayer, DateTime date)`.
  - Pada pemutaran MCI, setelah `open ... alias ...` berhasil, memanggil `setaudio waktusholat_audio volume to {volumeLevel}` dengan nilai `0` hingga `1000` (`clamp(volumePercent, 0, 100) * 10`) sebelum perintah `play`.

### E. Tata Letak Pengaturan 4 Tab (`SettingsWindow.xaml`)
- Menggunakan kontrol `TabControl` bergaya bersih yang selaras dengan `LightTheme.xaml` dan `DarkTheme.xaml` untuk menjaga tinggi jendela nyaman tanpa guliran panjang:
  1. **Tab Lokasi:** Deteksi IP otomatis, kolom pencarian negara/provinsi/kota, dropdown Negara, Provinsi, Kabupaten/Kota, serta koordinat manual.
  2. **Tab Jadwal dan Hari Khusus:** Metode hisab, koreksi menit manual, tombol muat ulang jadwal sekarang, sakelar Mode Salat Jumat, pengingat prawaktu Jumat, dan koreksi tanggal Hijriah (-2 s.d. +2 hari).
  3. **Tab Suara dan Notifikasi:** Mode Senyap, pengingat prawaktu reguler, pengingat akhir waktu, durasi tampil notifikasi, 3 baris konfigurasi audio + slider volume 0..100% + tombol Pilih/Uji/Hapus masing-masing, baris Audio Khusus Salat Jumat opsional, tombol Hentikan Audio saat memutar, dan panel Uji Notifikasi (fase, simulasi idle, tombol kirim).
  4. **Tab Umum dan Pembaruan:** Bahasa antarmuka, mulai otomatis saat Windows menyala, info versi terpasang, cek pembaruan otomatis, sumber pembaruan, tombol periksa & pasang pembaruan.

## 5. Rencana Pengujian dan Kriteria Selesai

1. Pengujian unit (`WaktuSholat.Core.Tests`):
   - Migrasi `CustomAudioPath` ke `ExactTimeAudio`, normalisasi `FridayPrePrayerMinutes`, `HijriOffsetDays`, serta batas volume `0..100`.
   - `SpecialDayResolver`: hari Jumat aktif vs nonaktif, tanggal 1 Syawal dan 10 Zulhijah beserta koreksi `-2` hingga `+2` hari (termasuk pergeseran antarbulan/hari sebelumnya).
   - `NotificationScheduler`: pemicu prawaktu khusus Jumat, pemicu prawaktu & tepat waktu Salat Id pada tanggal Id terkoreksi, dan tidak memicu Id pada hari biasa.
   - `AudioPathResolver`: resolusi 3 slot fase terpisah, volume masing-masing, serta fallback berkas Jumat ke `ExactTimeAudio` lalu ke chime bawaan.
   - Kepatuhan string KBBI dan nol emoji untuk seluruh kunci lokalisasi baru.
2. Pengujian STA WPF dan Windows Audio:
   - Memverifikasi 4 tab pada `SettingsWindow`, semua dropdown bebas nama kelas CLR, dan uji notifikasi simulasi idle tidak langsung menutup `ToastNotificationWindow` hingga batas timer manual/aktivitas terpicu.
   - Memverifikasi `PopupWindow` menampilkan label `Salat Jumat` saat hari Jumat dan `Salat Idulfitri` / `Salat Iduladha` saat tanggal Id terkoreksi.
   - Memverifikasi `AudioPlayerService.PlayPreview(..., volumePercent)` berhasil memutar dengan volume berbeda via WinMM MCI.
3. Build rilis melalui `scripts/build-release.ps1` dengan ukuran pemasang tetap di bawah 3 MB dan 0 emoji pada seluruh berkas sumber.
