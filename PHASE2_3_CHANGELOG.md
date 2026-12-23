# AGRIVA – Fase 2, Tahap 2.3

## Cakupan

Penyelesaian fitur pendukung yang sudah ditetapkan dalam PRD v1.4, tanpa menambah halaman atau tabel database:

- Cetak nota penerimaan hasil panen.
- Ekspor laporan ke CSV.
- Backup database SQLite.
- Manajemen pengguna dan reset password.

## Implementasi

### Cetak nota

- Menambahkan model `NotaPanen` sebagai proyeksi data transaksi untuk dokumen cetak.
- `PanenRepository.GetNotaById` mengambil data petani, komoditas, kualitas, petugas, dan snapshot transaksi yang tersimpan pada `tb_panen`.
- `PanenService.GetReceipt` memeriksa permission `InputPanen`; hanya Admin dan Gudang yang dapat mengambil nota.
- `PanenController.AmbilNota` menjadi adapter UI.
- Riwayat Setor Panen mendapat kolom aksi **Cetak** pada grid yang sudah ada.
- Nota dicetak melalui `PrintDocument` dengan dialog printer; tidak menambah form/halaman baru.
- Harga, penalti, berat, dan total memakai snapshot yang disimpan ketika transaksi dibuat, bukan harga master terbaru.

### Ekspor CSV

- Menambahkan `CsvExportService` dengan keluaran UTF-8 BOM dan seluruh field di-quote.
- Escaping tanda kutip mengikuti pola RFC 4180; koma, baris baru, dan Unicode dipertahankan.
- Nilai teks yang berpotensi menjadi formula spreadsheet diberi awalan apostrof.
- `LaporanService.ExportCsv` menggunakan `Get` yang sudah menerapkan permission Admin dan filter tanggal/status.
- UI memakai SaveFileDialog di halaman laporan yang sudah tersedia.
- Ekspor mensyaratkan ekstensi `.csv`.

### Backup database

- `BackupService` membatasi operasi dengan permission `BackupDb` (Admin).
- Menggunakan SQLite Online Backup API, bukan menyalin file database aktif menggunakan `File.Copy`.
- Menolak file tujuan yang sama dengan sumber, file tujuan yang sudah ada, dan ekstensi selain `.db`.
- Memvalidasi hasil melalui `PRAGMA integrity_check` dan `PRAGMA foreign_key_check`.
- Jika backup gagal, file hasil parsial dan file WAL/SHM terkait dibersihkan tanpa menutupi exception awal.
- Tombol backup yang sudah ada di Dashboard tetap digunakan.

### Manajemen pengguna dan reset password

- Menambahkan aksi **Reset** pada kolom Aksi grid Manajemen Pengguna yang sudah ada.
- Reset hanya dapat dilakukan Admin melalui `PenggunaService` dan `AuthorizationService`.
- Password sementara dibuat dengan `RNGCryptoServiceProvider`, panjang default 16 karakter, dan menjamin huruf besar, huruf kecil, serta angka.
- Password sementara disimpan melalui repository sehingga tetap di-hash menggunakan mekanisme kredensial AGRIVA; plaintext hanya ditampilkan sekali pada dialog hasil reset.
- Operasi edit dan reset tetap berada pada halaman Manajemen Pengguna yang sama.
- Password awal akun baru tetap `12345` mengikuti perilaku yang sudah ada; tidak diubah pada tahap ini.

## File berubah dibanding ZIP Tahap 2.2C

### Dimodifikasi

- `AGRIVA.csproj`
- `Controllers/PanenController.cs`
- `Controllers/PenggunaController.cs`
- `Repositories/RepositoryContracts.cs`
- `Repositories/PanenRepository.cs`
- `Services/BackupService.cs`
- `Services/LaporanService.cs`
- `Services/PanenService.cs`
- `Services/PenggunaService.cs`
- `Views/DashboardForm.cs`
- `AGRIVA.Tests/Data/DatabaseWorkflowIntegrationTests.cs`
- `AGRIVA.Tests/Services/BusinessServiceTests.cs`

### Ditambahkan

- `Models/NotaPanen.cs`
- `Services/CsvExportService.cs`
- `Services/TemporaryPasswordGenerator.cs`
- `AGRIVA.Tests/Services/CsvExportServiceTests.cs`
- `PHASE2_3_CHANGELOG.md`

Tidak ada file dihapus dan tidak ada perubahan skema database.

## Pengujian yang ditambahkan

- Nota memakai snapshot harga, penalti, dan total tersimpan.
- Supir ditolak saat mengambil nota.
- Backup SQLite menghasilkan database yang lolos pemeriksaan integritas dan foreign key.
- Role non-Admin ditolak saat backup.
- Ekstensi backup non-`.db` ditolak.
- CSV meng-escape tanda kutip, koma, baris baru, dan Unicode.
- CSV melindungi field teks dari formula spreadsheet.
- CSV menolak skema kolom yang tidak lengkap dan ekstensi non-`.csv`.
- Reset password sementara menghasilkan password acak dan hanya Admin yang diizinkan.

## Hasil validasi lingkungan

- XML `AGRIVA.csproj` dan `AGRIVA.Tests.csproj`: valid.
- Seluruh `Compile Include` pada project WinForms menunjuk ke file yang tersedia.
- Pemeriksaan keseimbangan delimiter C# secara statis: tidak menemukan delimiter yang tidak berpasangan.
- Skema DDL yang diekstrak dari initializer menghasilkan 10 tabel; simulasi query nota dan laporan terhadap skema final berhasil.
- SQLite lokal: `integrity_check = ok`; `foreign_key_check` tidak menemukan pelanggaran.
- Simulasi backup menggunakan SQLite Python menghasilkan salinan dengan integritas baik. Ini bukan pengganti eksekusi `System.Data.SQLite` Backup API di .NET.
- Jumlah deklarasi `[TestMethod]` pada project: 81.
- Build .NET Framework 4.8 dan eksekusi MSTest **belum dijalankan** karena lingkungan pengerjaan tidak menyediakan .NET SDK, MSBuild, Mono, atau compiler C#.

## Catatan

Database contoh yang ada di dalam paket masih mengikuti proses migrasi aplikasi saat pertama dijalankan. Tidak ada database runtime pengguna yang dimodifikasi dalam tahap ini. Verifikasi cetak fisik, perilaku driver printer, eksekusi SQLite Online Backup API dari provider .NET, build, dan MSTest tetap harus dilakukan pada Windows.
