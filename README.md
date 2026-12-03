# Waktu Sholat Desktop

Aplikasi jadwal sholat ringan untuk system tray Windows 10 dan Windows 11. Aplikasi ini berjalan di atas .NET Framework 4.8 bawaan Windows tanpa unduhan runtime tambahan dan dipasang per pengguna tanpa hak administrator.

## Ringkasan Fitur

- Menampilkan waktu sholat berikutnya beserta hitung mundur di system tray Windows (tooltip dan ikon yang mengikuti tema Light atau Dark sistem).
- Menampilkan jadwal 8 waktu harian (Imsak, Subuh, Syuruq, Dhuha, Dzuhur, Ashar, Maghrib, Isya) bersama tanggal Masehi dan Hijriah.
- Menjalankan Mode Senyap secara bawaan (office-safe) sehingga notifikasi tampil sebagai popup singkat tanpa suara. Saat Mode Senyap dimatikan, pengingat sebelum sholat memutar chime bawaan, dan waktu sholat memutar file audio pilihan (.wav atau .mp3) atau chime bawaan jika file tidak ditemukan.
- Menyediakan pengingat sebelum waktu sholat (mati, 5, 10, 15, atau 30 menit) dan pengingat tepat waktu sholat.
- Mendukung 5 metode perhitungan (Kemenag RI, Muhammadiyah, MWL, Umm al-Qura, dan ISNA) serta koreksi manual dari -10 hingga +10 menit.
- Menyertakan daftar 137 kota dan kabupaten di Indonesia, pencarian kota, deteksi lokasi awal berbasis IP (opsional), serta input koordinat lintang, bujur, dan offset UTC secara manual.
- Mendukung antarmuka bahasa Indonesia dan English, opsi jalan otomatis saat Windows menyala lewat registry pengguna (HKCU), tombol muat ulang jadwal sholat langsung di Pengaturan, serta pembaruan aplikasi otomatis opsional (GitHub Releases atau manifest JSON HTTPS).

## Muat Ulang Jadwal dan Pembaruan Otomatis

- **Muat ulang jadwal sholat:** Di jendela Pengaturan pada bagian Jadwal & Metode Hisab, klik `Muat Ulang Jadwal Sekarang` untuk mengambil jadwal terbaru langsung dari server tanpa menunggu pergantian bulan atau cache lokal.
- **Pembaruan aplikasi otomatis:** Di bagian Pembaruan Aplikasi, aktifkan cek pembaruan otomatis lalu isi sumber pembaruan berupa `owner/repo` GitHub atau URL manifest `latest.json` berbasis HTTPS. Jika versi baru tersedia, aplikasi mengunduh dan memverifikasi SHA-256 installer terlebih dahulu, lalu meminta konfirmasi Anda sebelum memperbarui dan berjalan kembali otomatis.
- **Menerbitkan rilis baru:** Jalankan skrip build dengan nomor versi dan URL dasar unduhan:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1 -Version 1.1.0 -DownloadBaseUrl https://github.com/username/waktu-sholat/releases/download/v1.1.0
```

Skrip menghasilkan `dist/WaktuSholat-Setup.exe`, `dist/WaktuSholat-Setup.exe.sha256`, dan `dist/latest.json` yang siap diunggah ke GitHub Releases atau server statis HTTPS.

## Cara Pasang (Per-User, Tanpa Hak Admin)

1. Unduh atau hasilkan `dist\WaktuSholat-Setup.exe`.
2. Jalankan `WaktuSholat-Setup.exe`. Installer memakai `PrivilegesRequired=lowest` sehingga tidak memunculkan prompt UAC administrator.
3. Aplikasi dipasang ke `%LOCALAPPDATA%\WaktuSholat` dan dapat dicopot lewat Settings > Apps Windows (uninstaller per pengguna di `HKCU`).

Prasyarat sistem: Windows 10 atau Windows 11 dengan .NET Framework 4.8 (tersedia secara bawaan di Windows 10 1903 ke atas dan Windows 11).

## Cara Build dan Test Lokal

Prasyarat build:
- .NET SDK (terpasang di `PATH` atau `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe`)
- Inno Setup 6 (`ISCC.exe`, terpasang di `PATH`, `%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe`, atau `Program Files`)

Jalankan skrip build rilis dari root repositori:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1
```

Skrip ini menjalankan unit test di `tests/WaktuSholat.Core.Tests`, mem-build `src/WaktuSholat.App` dalam konfigurasi `Release` (`net48`), mengompilasi `installer/WaktuSholat.iss` menjadi `dist/WaktuSholat-Setup.exe`, lalu mencetak ukuran artefak dan memastikan ukuran installer di bawah 3 MB.

Tambahkan `-ForceRestore` bila ingin memaksa restore paket NuGet (misalnya setelah menghapus folder `obj/`):

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1 -ForceRestore
```

## Sumber Jadwal

Aplikasi mengambil jadwal bulanan secara berurutan dengan fallback otomatis:

1. Wilayah Indonesia dengan metode Kemenag RI (memiliki `CityId`): mengambil jadwal dari API MyQuran v2 (`api.myquran.com`). Jika gagal atau timeout, aplikasi beralih ke API Aladhan (`api.aladhan.com`, `method=20`).
2. Luar Indonesia atau metode lain (Muhammadiyah, MWL, Umm al-Qura, ISNA): mengambil jadwal bulanan dari API Aladhan (`api.aladhan.com`).
3. Cadangan offline penuh: jika perangkat offline atau API gagal dan cache bulanan belum ada, `AstronomicalPrayerCalculator` menghitung jadwal langsung di perangkat.

## Catatan Privasi dan Mode Offline

- Aplikasi tidak mengumpulkan telemetri, analitik, atau akun pengguna.
- Permintaan jaringan hanya dilakukan untuk mengambil jadwal bulanan (MyQuran v2 atau Aladhan) dan deteksi kota awal lewat `ipwho.is` saat lokasi belum dikonfirmasi oleh pengguna.
- Pengaturan disimpan lokal di `%LOCALAPPDATA%\WaktuSholat\settings.json`.
- Cache jadwal bulanan disimpan lokal di `%LOCALAPPDATA%\WaktuSholat\cache\`, disertai prefetch bulan berikutnya menjelang akhir bulan agar jadwal tetap tersedia saat offline.
