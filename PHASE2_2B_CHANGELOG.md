# AGRIVA — Catatan Implementasi Fase 2.2B

## Ruang lingkup

Melengkapi Business Logic Layer tanpa menambah halaman, modul, fitur produk, atau mengubah skema database. PRD v1.4 tetap menjadi acuan kebutuhan. Penalti kualitas tetap Grade A = 0%, Grade B = 5%, Grade C = 10%.

## Implementasi

- Menambahkan kontrak repository agar Service bergantung pada interface, bukan kelas SQLite konkret.
- Menambahkan `PetaniService`, `KomoditasService`, `PenggunaService`, `DashboardService`, `LaporanService`, dan `KualitasService`.
- Memindahkan autentikasi ke `AuthenticationService` dan operasi backup ke `BackupService`.
- Mengubah Controller menjadi adapter yang mempertahankan API yang dipakai WinForms dan mendelegasikan operasi ke Service.
- Mengubah `PanenService` agar menggunakan `IPanenRepository`.
- Memindahkan filter tanggal/status laporan ke query SQLite dengan parameter, serta mempertahankan API lama untuk pemanggil yang belum memakai filter baru.
- Mempertahankan password awal pengguna baru `12345` sesuai perilaku UI saat ini; service menjadi pemilik aturan tersebut dan repository menerima password awal sebagai argumen.
- Menambahkan unit test service/authorization dan integration test query filter laporan.

## Batasan verifikasi

- Pemeriksaan SQL filter tanggal/status dijalankan pada SQLite lokal dengan dataset uji terisolasi.
- Pemeriksaan statis delimiter, XML project, daftar compile include, dan tidak adanya akses CRUD repository langsung dari Controller dijalankan.
- Build .NET Framework 4.8 dan eksekusi MSTest belum dapat dijalankan karena toolchain .NET/MSBuild tidak tersedia pada lingkungan ini.
