# Pause For Prayer

Aplikasi jadwal salat ringan untuk baki sistem Windows 10 dan Windows 11. Aplikasi ini berjalan di atas .NET Framework 4.8 bawaan Windows tanpa unduhan runtime tambahan dan dipasang per pengguna tanpa hak administrator.

## Ringkasan Fitur

- Menampilkan waktu salat aktif dengan lencana penanda serta hitung mundur ke waktu berikutnya di baki sistem Windows dan jendela utama, dengan batas akhir waktu Isya pada tengah malam syariat serta penanda awal Tahajud pada sepertiga malam terakhir.
- Kalender jadwal salat Masehi dan Hijriah dua panel melalui baki sistem maupun tombol kalender di jendela utama: klik tanggal mana saja untuk melihat jadwal lengkap, penanda Jumat, awal Ramadan, dan hari raya, serta salin jadwal ke papan klip.
- Otomatisasi hari khusus: setiap hari Jumat waktu Zuhur otomatis menjadi Salat Jumat dengan pengingat awal terpisah, sedangkan pada 1 Syawal dan 10 Zulhijah jadwal menampilkan Salat Idulfitri atau Salat Iduladha pada awal waktu Duha sesuai koreksi kalender Hijriah dari -2 sampai +2 hari.
- Notifikasi adaptif idle: jika notifikasi muncul saat komputer sedang idle selama 60 detik tanpa gerak mouse atau ketikan papan ketik, kartu notifikasi bertahan di layar hingga aktivitas pengguna kembali, baru memulai hitung mundur tutup otomatis.
- Diferensiasi 4 nada bawaan bergaya Hijaz berdurasi 2 detik untuk Prawaktu, Waktu Azan, Waktu Hampir Habis, dan Hari Khusus (Salat Jumat serta Idulfitri atau Iduladha), lengkap dengan pengatur berkas kustom dan volume tiap slot. Pemutaran audio memakai WinMM MCI tanpa ketergantungan Windows Media Player.
- Pengaturan 4 tab ringkas lengkap dengan pemilih 5 paket tema (Zamrud Madinah, Pasir Emas Quba, Kobalt Andalus, Kabut Fajar, Terakota Safron) beserta mode Terang, Gelap, atau Ikuti Windows, serta panel Uji Notifikasi.
- Menyediakan pengingat prawaktu, pengingat akhir waktu sebelum salat berakhir, dan durasi tampil notifikasi yang dapat diatur dari 5 detik hingga ditutup manual.
- Mendukung 5 metode perhitungan (Kemenag RI, Muhammadiyah, MWL, Umm al-Qura, dan ISNA), koreksi manual, pencarian negara/provinsi/kota, deteksi IP awal, pemasang dwibahasa Indonesia dan Inggris, serta pembaruan aplikasi otomatis melalui GitHub Releases (`hanifqq/PauseForPrayer`) dengan verifikasi SHA-256.

## Cara Pasang (Per Pengguna, Tanpa Hak Admin)

1. Unduh `WaktuSholat-Setup.exe` dari halaman rilis GitHub (`https://github.com/hanifqq/PauseForPrayer/releases/latest`) atau bangun secara lokal ke `dist\WaktuSholat-Setup.exe`.
2. Jalankan `WaktuSholat-Setup.exe`, pilih Bahasa Indonesia atau English, lalu cari atau pilih lokasi salat Anda selama pemasangan.
3. Aplikasi dipasang ke `%LOCALAPPDATA%\WaktuSholat` dan dapat dicopot melalui Settings > Apps Windows.

Prasyarat sistem: Windows 10 atau Windows 11 dengan .NET Framework 4.8.

## Cara Build dan Uji Lokal

Prasyarat build:
- .NET SDK (terpasang di `PATH` atau `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe`)
- Inno Setup 6 (`ISCC.exe`, terpasang di `PATH`, `%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe`, atau `Program Files`)

Jalankan skrip build rilis dari akar repositori:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1 -Version 1.5.0
```

Skrip menghasilkan `dist/WaktuSholat-Setup.exe`, `dist/WaktuSholat-Setup.exe.sha256`, dan `dist/latest.json` dengan batas ukuran pemasang di bawah 3 MB. Setiap tag rilis `v*` di GitHub juga memicu alur kerja GitHub Actions untuk membangun dan menerbitkan berkas rilis secara otomatis.

## Sumber Jadwal dan Privasi

1. Wilayah Indonesia dengan metode Kemenag RI mengambil jadwal bulanan dari API MyQuran v2 (`api.myquran.com`) dan beralih ke Aladhan (`api.aladhan.com`) bila gagal.
2. Luar Indonesia atau metode lain memakai API Aladhan (`api.aladhan.com`), dengan cadangan luring penuh melalui `AstronomicalPrayerCalculator`.
3. Aplikasi tidak mengumpulkan telemetri atau akun pengguna; pengaturan dan data lokal disimpan di `%LOCALAPPDATA%\WaktuSholat\`.
