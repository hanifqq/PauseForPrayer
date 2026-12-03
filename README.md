# Waktu Salat Desktop

Aplikasi jadwal salat ringan untuk baki sistem Windows 10 dan Windows 11. Aplikasi ini berjalan di atas .NET Framework 4.8 bawaan Windows tanpa unduhan runtime tambahan dan dipasang per pengguna tanpa hak administrator.

## Ringkasan Fitur

- Menampilkan waktu salat aktif dengan lencana penanda serta hitung mundur ke waktu berikutnya di baki sistem Windows dan jendela utama.
- Menampilkan jadwal 8 waktu harian (Imsak, Subuh, Syuruk, Duha, Zuhur, Asar, Magrib, Isya) bersama tanggal Masehi dan Hijriah baku KBBI.
- Menjalankan Mode Senyap secara bawaan sehingga notifikasi tampil tanpa suara di lingkungan kerja. Saat Mode Senyap dimatikan, pengingat prawaktu dan akhir waktu memutar melodi bawaan, sedangkan tepat waktu salat memutar berkas audio pilihan (.wav atau .mp3) atau melodi bawaan.
- Menyediakan pengingat prawaktu (mati, 5, 10, 15, atau 30 menit), pengingat akhir waktu sebelum salat berakhir agar pekerjaan dapat dijeda (mati, 5, 10, 15, 20, atau 30 menit), serta durasi tampil notifikasi yang dapat diatur (5, 10, 15, 30, 60 detik, atau sampai ditutup manual).
- Mendukung 5 metode perhitungan (Kemenag RI, Muhammadiyah, MWL, Umm al-Qura, dan ISNA) serta koreksi manual dari -10 hingga +10 menit.
- Menyertakan daftar kota dan kabupaten di Indonesia serta kota dunia yang diurutkan negara, provinsi, dan kota secara alfabetis, pencarian cepat, deteksi lokasi awal melalui IP, serta input koordinat manual.
- Mendukung antarmuka bahasa Indonesia baku dan bahasa Inggris, mulai otomatis saat Windows menyala, tombol muat ulang jadwal langsung di Pengaturan, serta pembaruan aplikasi otomatis opsional melalui GitHub Releases atau manifes JSON HTTPS.

## Muat Ulang Jadwal dan Pembaruan Otomatis

- **Muat ulang jadwal salat:** Di jendela Pengaturan pada bagian Jadwal dan Metode Hisab, klik `Muat Ulang Jadwal Sekarang` untuk mengambil jadwal terbaru langsung dari server daring tanpa menunggu data lokal kedaluwarsa.
- **Pembaruan aplikasi otomatis:** Di bagian Pembaruan Aplikasi, aktifkan pemeriksaan otomatis lalu isi sumber pembaruan berupa `pemilik/repo` GitHub atau URL manifes `latest.json` berbasis HTTPS. Jika versi baru tersedia, aplikasi mengunduh dan memverifikasi SHA-256 pemasang terlebih dahulu, lalu meminta konfirmasi sebelum memasang dan berjalan kembali secara otomatis.
- **Menerbitkan rilis baru:** Jalankan skrip build dengan nomor versi dan URL dasar unduhan:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1 -Version 1.1.0 -DownloadBaseUrl https://github.com/pengguna/waktu-salat/releases/download/v1.1.0
```

Skrip menghasilkan `dist/WaktuSholat-Setup.exe`, `dist/WaktuSholat-Setup.exe.sha256`, dan `dist/latest.json` yang siap diunggah ke GitHub Releases atau server statis HTTPS.

## Cara Pasang (Per Pengguna, Tanpa Hak Admin)

1. Unduh atau hasilkan `dist\WaktuSholat-Setup.exe`.
2. Jalankan `WaktuSholat-Setup.exe` lalu pilih lokasi salat Anda selama pemasangan.
3. Aplikasi dipasang ke `%LOCALAPPDATA%\WaktuSholat` dan dapat dicopot melalui Settings > Apps Windows.

Prasyarat sistem: Windows 10 atau Windows 11 dengan .NET Framework 4.8.

## Cara Build dan Uji Lokal

Prasyarat build:
- .NET SDK (terpasang di `PATH` atau `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe`)
- Inno Setup 6 (`ISCC.exe`, terpasang di `PATH`, `%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe`, atau `Program Files`)

Jalankan skrip build rilis dari akar repositori:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1
```

Skrip ini menjalankan pengujian unit di `tests/WaktuSholat.Core.Tests`, membangun `src/WaktuSholat.App` dalam konfigurasi `Release` (`net48`), mengompilasi `installer/WaktuSholat.iss` menjadi `dist/WaktuSholat-Setup.exe`, lalu memastikan ukuran pemasang tetap di bawah 3 MB.

Tambahkan `-ForceRestore` bila ingin memaksa pemulihan paket NuGet:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1 -ForceRestore
```

## Sumber Jadwal

Aplikasi mengambil jadwal bulanan secara berurutan dengan cadangan otomatis:

1. Wilayah Indonesia dengan metode Kemenag RI mengambil jadwal dari API MyQuran v2 (`api.myquran.com`). Jika gagal atau habis waktu, aplikasi beralih ke API Aladhan (`api.aladhan.com`, `method=20`).
2. Luar Indonesia atau metode lain (Muhammadiyah, MWL, Umm al-Qura, ISNA) mengambil jadwal bulanan dari API Aladhan (`api.aladhan.com`).
3. Cadangan luring penuh: jika perangkat luring atau API gagal dan data lokal bulanan belum tersedia, `AstronomicalPrayerCalculator` menghitung jadwal langsung di perangkat.

## Catatan Privasi dan Mode Luring

- Aplikasi tidak mengumpulkan telemetri, analitik, atau akun pengguna.
- Permintaan jaringan hanya dilakukan untuk mengambil jadwal bulanan, deteksi kota awal melalui `ipwho.is` saat lokasi belum dikonfirmasi, dan pemeriksaan pembaruan bila diaktifkan.
- Pengaturan disimpan secara lokal di `%LOCALAPPDATA%\WaktuSholat\settings.json`.
- Data lokal jadwal bulanan disimpan di `%LOCALAPPDATA%\WaktuSholat\cache\`, disertai praunduh bulan berikutnya menjelang akhir bulan agar jadwal tetap tersedia secara luring.
