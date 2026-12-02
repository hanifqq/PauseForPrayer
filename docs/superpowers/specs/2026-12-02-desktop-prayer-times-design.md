# Desain Aplikasi Desktop Waktu Sholat

**Tanggal:** 2 Desember 2026  
**Status:** Draf untuk Peninjauan  
**Target Platform:** Windows 10 dan Windows 11 (per-user, tanpa hak Administrator)

---

## 1. Intent & Why (Ringkasan & Latar Belakang)

Pengguna membutuhkan aplikasi waktu sholat desktop untuk Windows yang sangat ringan, mudah dipasang baik di komputer rumah maupun komputer kantor (yang biasanya tidak memiliki hak Administrator dan mungkin memiliki pembatasan firewall/proxy), serta nyaman dipakai sehari-hari tanpa mengganggu alur kerja.

Aplikasi hidup secara senyap di system tray Windows: pengguna cukup melirik tooltip atau melakukan satu klik pada ikon tray untuk melihat jadwal sholat hari ini, tanggal Masehi/Hijriah, dan hitungan mundur menuju waktu sholat berikutnya. Pengingat muncul secara visual sebelum masuk waktu dan saat masuk waktu, dengan kondisi bawaan senyap agar aman dipakai di lingkungan kantor, sambil tetap menyediakan tombol cepat jika ingin menyalakan bunyi notifikasi lembut atau memutar file adzan milik pengguna sendiri.

* **Judul kerja aplikasi (usulan perancang):** `Waktu Sholat` (`WaktuSholat.exe`) — dapat diubah jika pengguna menginginkan nama lain.

---

## 2. Goals, Non-Goals, & Anti-Goals

### Goals
* **Sangat ringan:** ukuran installer sekitar 1–2 MB, pemakaian RAM stabil rendah (~15–25 MB saat berjalan di latar belakang/popup), dan popup terbuka instan.
* **Ramah komputer kantor:** memakai installer per-user tanpa meminta hak Administrator / prompt UAC, terdaftar rapi di menu Uninstall Windows (Installed Apps), dan berawal dalam mode senyap mutlak.
* **Jadwal akurat dan tahan offline:** mengambil jadwal bulanan dari API resmi (Kemenag RI / Aladhan) dengan penyimpanan cache lokal bulanan, serta otomatis beralih ke rumus hisab astronomi offline apabila internet mati atau diblokir proxy/firewall kantor.
* **Nyaman dan modern:** ikon system tray + tooltip hover + popup ringkas 1 klik, tema otomatis mengikuti mode Terang/Gelap Windows secara real-time, serta mendukung bahasa Indonesia dan bahasa Inggris.

### Non-Goals
* Dukungan macOS atau Linux (fokus khusus Windows 10 dan Windows 11).
* Akun pengguna, login, atau sinkronisasi pengaturan berbasis cloud antar komputer rumah dan kantor (setiap perangkat menyimpan konfigurasi lokal secara mandiri).
* Kompas atau informasi arah kiblat.
* Pelacak ibadah harian, checklist sholat sudah dikerjakan, atau fitur dzikir/Al-Qur'an.
* Menyertakan bundel file audio adzan MP3/WAV berukuran besar di dalam installer.
* Auto-updater otomatis di latar belakang (usulan perancang: tidak disertakan pada versi awal agar aplikasi bebas lalu lintas jaringan latar belakang yang tidak diminta dan tetap sekecil mungkin).

### Anti-Goals
* Mengeluarkan bunyi apa pun (termasuk bunyi bawaan sistem Windows) ketika mode senyap sedang aktif di komputer kantor.
* Memicu prompt Administrator / UAC pada saat instalasi, pendaftaran auto-start, penggunaan harian, maupun penghapusan aplikasi (uninstall).
* Gagal dijalankan di komputer kantor karena memaksa pengguna mengunduh runtime tambahan (seperti .NET 8 Desktop Runtime).
* UI macet, kosong, atau error saat komputer tidak tersambung internet atau saat layanan API jadwal / geolokasi IP gagal atau diblokir proxy.
* Hitungan mundur atau notifikasi terlewat maupun terpicu dua kali setelah komputer bangun dari mode sleep/hibernate atau setelah pergantian hari pukul 00:00.

---

## 3. Constraints (Batasan Teknis & Lingkungan)

* **Target OS & Runtime:** Windows 10 dan Windows 11, memanfaatkan .NET Framework 4.8 yang sudah terpasang secara bawaan di sistem operasi sehingga tidak membutuhkan instalasi runtime tambahan.
* **Ruang Pengguna Murni (Tanpa Hak Admin):**
  * Direktori instalasi aplikasi: `%LOCALAPPDATA%\WaktuSholat`
  * Penyimpanan konfigurasi & cache jadwal bulanan: `%LOCALAPPDATA%\WaktuSholat` atau `%APPDATA%\WaktuSholat` (ditentukan oleh pembangun)
  * Entri auto-start saat login Windows: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
  * Entri uninstall Windows: `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall`
* **Single-Instance Guard:** menggunakan named `Mutex` agar aplikasi hanya berjalan satu instans per sesi pengguna; meluncurkan ulang aplikasi saat sudah aktif cukup menampilkan popup dari instans yang sedang berjalan.
* **Tanpa Mesin Browser & Aset Besar:** dilarang menyertakan WebView2, Chromium/Electron, atau aset audio adzan besar di dalam paket distribusi.

---

## 4. Approaches (Pendekatan yang Dipertimbangkan)

Pendekatan berbasis **Electron** dan **bundel Python** disisihkan sejak awal karena ukuran installer yang besar (umumnya >50–100 MB) serta konsumsi RAM yang tinggi, bertentangan dengan kebutuhan alat desktop yang sangat ringan.

Tiga alternatif realistis yang dibandingkan:

1. **Opsi 1 (Dipilih pengguna): C# WPF pada .NET Framework 4.8 + Inno Setup per-user (`PrivilegesRequired=lowest`)**
   * **Kelebihan:** ukuran installer paling kecil (~1–2 MB), konsumsi RAM paling rendah (~15–25 MB), popup tampil instan, nol unduhan runtime tambahan di Windows 10/11 rumah maupun kantor, serta dukungan native untuk system tray, pemantauan event bangun dari sleep, deteksi tema Windows, dan pemutaran MP3/WAV bawaan Windows.
   * **Trade-off:** khusus Windows saja; pengembangan antarmuka memakai WPF XAML native alih-alih HTML/CSS.
2. **Opsi 2: Tauri v2 (Backend Rust + Web UI WebView2 + Installer NSIS per-user)**
   * **Kelebihan:** ukuran installer kecil (~3–5 MB), installer per-user NSIS tersedia otomatis dari Tauri, dan desain UI fleksibel dengan HTML/CSS.
   * **Trade-off:** konsumsi RAM lebih tinggi (~40–70 MB saat popup aktif karena proses WebView2), serta lingkungan build awal memerlukan pemasangan Rust dan Microsoft C++ Build Tools berukuran beberapa GB.
3. **Opsi 3: C# WPF pada .NET 8 self-contained + Inno Setup per-user**
   * **Kelebihan:** API .NET modern dengan performa tinggi (~20–35 MB RAM) dan popup instan.
   * **Trade-off:** agar pasti berjalan di komputer kantor tanpa hak admin memasang .NET 8 Desktop Runtime, runtime harus dibundel secara self-contained sehingga ukuran installer membengkak ke kisaran 30–40 MB.

---

## 5. Design Details Decided (Keputusan Desain & Usulan Perancang)

### 5.1 System Tray & Popup
* **Kehadiran di Tray (keputusan pengguna):** aplikasi berjalan di system tray Windows, tidak muncul di taskbar utama, dan tidak muncul di daftar `Alt+Tab`.
* **Hover Tooltip (usulan perancang):** mengarahkan kursor ke ikon tray menampilkan informasi ringkas nama sholat berikutnya, sisa waktu, dan jam sholat tersebut.
* **Klik Kiri Ikon Tray (keputusan pengguna):** membuka atau menutup popup ringkas di dekat area tray taskbar (memperhitungkan posisi taskbar serta DPI scaling layar). Klik di luar area popup akan menutup popup secara otomatis.
* **Menu Klik Kanan Ikon Tray (usulan perancang):** menyediakan menu cepat berisi:
  * Buka Jadwal
  * Mode Senyap (dapat dicentang)
  * Hentikan Audio (hanya aktif/tersedia saat audio sedang diputar)
  * Mulai Otomatis saat Windows Nyala (dapat dicentang)
  * Pengaturan
  * Keluar

### 5.2 Isi Popup Utama
Popup memuat informasi berikut (keputusan pengguna):
* **Header:** nama lokasi aktif, tombol cepat toggle Senyap / Bersuara, tombol Hentikan Audio (hanya tampil saat audio sedang berbunyi), dan tombol Pengaturan.
* **Sub-header:** tanggal Masehi dan tanggal Hijriah dalam bahasa aktif (Indonesia atau Inggris).
* **Countdown Real-time & Target Sorotan (keputusan pengguna):** hitungan mundur (`JJ:MM:DD`), tooltip tray, dan sorotan baris di popup mengikuti alur berikut:
  * Menuju `Subuh` → antara `Subuh` dan `Syuruq` mengarah ke `Syuruq` (sebagai penanda batas akhir waktu Subuh) → setelah `Syuruq` langsung mengarah ke `Dzuhur` → `Ashar` → `Maghrib` → `Isya`.
  * Setelah `Isya` lewat hingga pukul 00:00, hitungan mundur dan tooltip mengarah ke `Subuh` keesokan harinya (aplikasi sudah menyiapkan jadwal besok dari cache bulan berjalan atau prefetch bulan berikutnya sebelum akhir bulan), sedangkan daftar 8 baris pada popup tetap menampilkan jadwal hari ini hingga pergantian hari pukul 00:00.
  * Pembaruan countdown per detik hanya aktif ketika popup sedang terbuka; saat popup tertutup, timer latar belakang bekerja hemat CPU.
* **Daftar Jadwal Hari Ini:** menampilkan 8 waktu secara berurutan: `Imsak`, `Subuh`, `Syuruq`, `Dhuha`, `Dzuhur`, `Ashar`, `Maghrib`, dan `Isya`, dengan sorotan visual pada waktu sholat berikutnya.
* **Footer Ringkas:** menampilkan sumber jadwal dan status cache (misal `Kemenag RI, cache bulanan` atau `Hisab Offline, Kemenag RI`).

Sketsa tata letak popup:

```text
+------------------------------------+
| Jakarta Selatan   [Senyap]  [Atur] |
| Rab, 2 Des 2026 / 11 Jumadil Akhir |
+------------------------------------+
| Menuju Maghrib dalam 00:42:15      |
+------------------------------------+
| Imsak                       04:01  |
| Subuh                       04:11  |
| Syuruq                      05:28  |
| Dhuha                       05:56  |
| Dzuhur                      11:46  |
| Ashar                       15:10  |
| > Maghrib                   17:58  |
| Isya                        19:13  |
+------------------------------------+
| Sumber: Kemenag RI, cache bulanan  |
+------------------------------------+
```

### 5.3 Notifikasi & Perilaku Audio
* **Cakupan Pengingat (usulan perancang):** notifikasi hanya dipicu untuk 5 waktu sholat wajib (`Subuh`, `Dzuhur`, `Ashar`, `Maghrib`, `Isya`). `Imsak`, `Syuruq`, dan `Dhuha` tetap ditampilkan di daftar jadwal pada popup tanpa memicu notifikasi.
* **Dua Tahap Pengingat (keputusan pengguna + detail jeda usulan perancang):**
  1. **Pra-waktu:** muncul beberapa menit sebelum waktu sholat tiba (bawaan 10 menit; pilihan yang tersedia: `Mati`, `5`, `10`, `15`, atau `30` menit).
  2. **Masuk waktu:** muncul tepat saat waktu sholat tiba.
* **Mode Bawaan Senyap Mutlak (keputusan pengguna):** setelah instalasi pertama, mode `Senyap` aktif secara bawaan. Selama mode senyap aktif, notifikasi visual tetap muncul, tetapi **100% tanpa suara**, termasuk tidak memicu bunyi notifikasi standar milik Windows.
* **Mode Bersuara (keputusan pengguna):**
  * Saat **pra-waktu**: memutar bunyi notifikasi lembut bawaan aplikasi (aset WAV pendek yang disematkan di dalam binary, ukuran sangat kecil misal < 30 KB).
  * Saat **masuk waktu**: memutar file audio MP3 atau WAV pilihan pengguna jika sudah dikonfigurasi dan file masih tersedia di disk; jika belum diatur atau file tidak ditemukan/rusak, otomatis jatuh ke bunyi lembut bawaan tanpa error atau crash.
  * Pengguna dapat menghentikan audio yang sedang diputar kapan saja lewat tombol `Hentikan Audio` di popup maupun di menu klik kanan tray.

### 5.4 Sumber Data, Cache Bulanan, & Fallback Offline
* **Pengambilan Data Online, Routing Metode, & Cache (keputusan pengguna + routing usulan perancang):**
  * Aplikasi mengambil jadwal 1 bulan penuh dari API resmi dan menyimpannya ke dalam cache JSON bulanan di penyimpanan lokal pengguna (kunci cache menyertakan lokasi, bulan, dan metode hisab sehingga ganti metode tidak memakai cache yang salah).
  * **Routing sumber online (usulan perancang):** jika metode hisab yang dipilih adalah `Kemenag RI` dan lokasi berada di Indonesia, aplikasi memakai API resmi Kemenag RI (dengan Aladhan API sebagai cadangan online). Jika pengguna memilih metode lain (`Muhammadiyah`, `MWL`, `Umm al-Qura`, atau `ISNA`) atau berada di luar Indonesia, aplikasi langsung memakai Aladhan API dengan parameter metode dan sudut yang sesuai agar pilihan metode tetap akurat saat online.
  * Pengambilan dilakukan secara asinkron di latar belakang dengan timeout singkat sehingga tidak pernah menghambat startup atau tampilan UI.
* **Fallback Hisab Offline & Konstanta Metode (keputusan pengguna + parameter usulan perancang):**
  * Apabila internet mati, API tidak merespons, atau diblokir proxy/firewall kantor dan cache bulan berjalan belum tersedia, aplikasi otomatis menghitung jadwal secara lokal menggunakan rumus hisab astronomi.
  * **Parameter metode bawaan (usulan perancang):**
    * `Kemenag RI` (bawaan): sudut Subuh 20°, sudut Isya 18°, ikhtiyat +2 menit, Dhuha 4.5° (sekitar 28 menit setelah Syuruq sebagai cadangan konsisten), dan Imsak 10 menit sebelum Subuh.
    * `Muhammadiyah`: mengikuti ketetapan Tarjih 2021 dengan sudut Subuh 18°, sudut Isya 18°, tanpa tambahan ikhtiyat (0 menit).
    * `MWL`: Subuh 18°, Isya 17°.
    * `Umm al-Qura`: Subuh 18.5°, Isya 90 menit setelah Maghrib.
    * `ISNA`: Subuh 15°, Isya 15°.
* **Kalender Hijriah:** diambil dari respons API saat online dan jatuh ke kalender Hijriah lokal (`UmAlQuraCalendar` bawaan .NET Framework) saat offline.

### 5.5 Penentuan Lokasi
* **Deteksi Awal Otomatis (keputusan pengguna):** saat dijalankan pertama kali, aplikasi mencoba mendeteksi kota dan koordinat pengguna secara otomatis melalui alamat IP (timeout singkat sekitar 3–5 detik, berjalan non-blocking di latar belakang).
* **Fallback Pertama Jalan (usulan perancang):** jika komputer dalam keadaan offline atau deteksi IP gagal pada peluncuran perdana, aplikasi sementara menggunakan lokasi Jakarta dan menampilkan petunjuk ringan di popup/pengaturan agar pengguna tahu bisa segera memilih kota yang sesuai.
* **Pengaturan Lokasi Manual (keputusan pengguna):** pengguna dapat mengganti lokasi kapan saja di menu Pengaturan melalui:
  * Daftar pencarian kota/kabupaten di Indonesia bawaan (beserta koordinat dan zona waktu lokal WIB/WITA/WIT) sehingga tetap berfungsi penuh secara offline.
  * Input koordinat lintang dan bujur manual (beserta zona waktu) untuk pengguna di luar daftar atau di luar Indonesia.

### 5.6 Pengaturan Ringkas
Jendela pengaturan dibuat ringkas dan mencakup butir berikut (keputusan pengguna + nilai bawaan usulan perancang):
* **Lokasi:** tombol deteksi ulang via IP, kotak pencarian/pilih kota Indonesia bawaan, atau masukan koordinat manual.
* **Mode Suara & Audio:** toggle `Senyap` / `Bersuara`, pemilih file audio adzan custom (`MP3` / `WAV`), tombol `Uji Suara`, dan tombol `Hapus Pilihan` untuk kembali ke bunyi lembut bawaan.
* **Jeda Pra-waktu:** pilihan `Mati`, `5`, `10` (bawaan), `15`, atau `30` menit.
* **Metode Hisab:** `Kemenag RI` (bawaan), `Muhammadiyah`, `MWL`, `Umm al-Qura`, dan `ISNA`.
* **Koreksi Menit Manual:** penyesuaian global untuk seluruh waktu wajib (misal rentang `-10` sampai `+10` menit, bawaan `0`).
* **Bahasa Antarmuka:** `Indonesia` (bawaan) dan `English`.
* **Mulai Otomatis:** toggle mulai otomatis saat Windows menyala via registry `HKCU` (bawaan aktif, usulan perancang).

### 5.7 Tema & Lokalisasi
* **Bahasa (keputusan pengguna):** seluruh label UI, tooltip tray, menu klik kanan, pengaturan, nama hari/bulan, dan isi notifikasi tersedia dalam bahasa Indonesia dan bahasa Inggris, dan langsung diperbarui saat bahasa diganti.
* **Tema Otomatis (keputusan pengguna):** tampilan popup dan jendela pengaturan mengikuti pengaturan mode Terang/Gelap sistem Windows (`AppsUseLightTheme` serta event `SystemEvents.UserPreferenceChanged`) secara real-time tanpa perlu restart aplikasi.

### 5.8 Keandalan Timer & Siklus Hidup
* **Sinkronisasi Waktu & Wake (usulan perancang):** aplikasi menangani `SystemEvents.PowerModeChanged` (bangun dari sleep/hibernate), `SystemEvents.TimeChanged` (perubahan jam atau zona waktu), serta pergantian tanggal pukul 00:00 untuk segera menghitung ulang jadwal hari aktif dan countdown.
* **Perilaku Saat Bangun dari Sleep/Hibernate (keputusan pengguna):** ketika komputer bangun dari mode sleep atau hibernate dan ada pengingat (pra-waktu atau masuk waktu) yang terlewat:
  * Jika sudah lewat lebih dari 2 menit, pengingat tersebut **dilewati otomatis** agar tidak mengganggu atau memutar audio adzan yang sudah terlambat.
  * Jika terlewat dalam rentang ≤ 2 menit, tampilkan **notifikasi visual secara senyap** (tanpa memutar audio adzan meskipun mode bersuara sedang aktif).
  * Dalam kedua kasus, kunci deduplikasi tetap dicatat agar tidak memicu pengingat ganda.
* **Deduplikasi Notifikasi (usulan perancang):** setiap pengingat dicatat dengan kunci unik harian (`YYYY-MM-DD:<WaktuSholat>:<Pre|Exact>`) agar notifikasi tidak pernah terpicu berulang kali saat re-check timer atau sesaat setelah komputer bangun dari sleep.

### 5.9 Installer & Uninstall Per-User
* **Installer Inno Setup (keputusan pengguna):**
  * Menggunakan `PrivilegesRequired=lowest` agar pemasangan berjalan di ruang pengguna (`{localappdata}\WaktuSholat`) tanpa meminta hak Administrator atau memunculkan UAC.
  * Membuat shortcut Start Menu khusus pengguna dan mendukung opsi auto-start per-user saat login Windows.
  * Mendaftarkan aplikasi ke entri Uninstall milik pengguna Windows (`Installed Apps` / `Add or Remove Programs`).
* **Uninstaller:** menutup proses aplikasi yang sedang aktif secara aman sebelum menghapus file instalasi, shortcut Start Menu, dan entri auto-start di `HKCU` (perilaku penghapusan atau penyimpanan folder konfigurasi/cache pengguna mengikuti standar bersih Inno Setup yang ditetapkan pembangun).

---

## 6. What's Left to the Builder (Diserahkan ke Pembangun)

Hal teknis implementasi berikut sengaja diserahkan kepada pembangun agar dapat dipilih secara optimal saat perencanaan dan implementasi:
1. Pemilihan endpoint HTTP spesifik yang terverifikasi aktif dan stabil untuk mengambil jadwal bulanan Kemenag RI, Aladhan API, serta layanan geolokasi IP gratis tanpa API key.
2. Mekanisme teknis notifikasi visual yang 100% bebas suara sistem pada .NET Framework 4.8 (misalnya integrasi WinRT Toast XML dengan `<audio silent="true"/>` atau jendela toast WPF non-focus-stealing di sudut kanan bawah layar, lengkap dengan penentuan batas waktu auto-dismiss dan perilaku kliknya).
3. Desain visual terperinci: palet warna mode Terang dan Gelap, tipografi, tata jarak komponen, serta aset ikon system tray agar tetap kontras di taskbar Windows Terang maupun Gelap.
4. Struktur direktori kode sumber C#, skema serialisasi JSON untuk berkas konfigurasi dan cache bulanan, kompilasi dataset kota/kabupaten Indonesia bawaan, serta implementasi rumus hisab astronomi offline.
5. Konfigurasi toolchain build (`dotnet build` dengan target `net48` dan `Microsoft.NETFramework.ReferenceAssemblies` serta skrip kompilasi `iscc.exe` Inno Setup) beserta cakupan unit test untuk logika hisab, countdown, deduplikasi notifikasi, dan pembacaan/penulisan cache.
