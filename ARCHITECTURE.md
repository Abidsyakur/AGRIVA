# AGRIVA — Arsitektur dan Batas Tanggung Jawab

Aplikasi dipertahankan sebagai Windows Forms C# (.NET Framework 4.8) dengan SQLite lokal. Perbaikan Fase 1 tidak menambahkan halaman dan tidak memaksakan ASP.NET MVC.

## Three-layer architecture

### 1. Presentation Layer

`Views/` berisi Form Windows Forms dan komponen UI yang sudah ada. `DashboardForm` tetap menjadi jendela utama. UI menerapkan visibilitas menu berdasarkan role, menampilkan konfirmasi harga, modal pembatalan, dan modal pembuatan surat jalan.

### 2. Business Logic Layer

`Controllers/` menjadi adapter operasi UI: mempertahankan nama dan signature metode yang dipakai Form, lalu mendelegasikan pekerjaan ke service. Controller tidak menjalankan query CRUD secara langsung. `Services/` memuat aturan bisnis:

- `AuthenticationService`: verifikasi kredensial, pemetaan role berdasarkan ID, dan pembersihan data rahasia sebelum identitas masuk ke session.
- `AuthorizationService`: permission berdasarkan ID role (1 Admin, 2 Gudang, 3 Supir).
- `PetaniService`, `KomoditasService`, `PenggunaService`: validasi dan otorisasi operasi master/pengguna.
- `DashboardService`, `LaporanService`, `KualitasService`: otorisasi akses ringkasan, laporan, dan referensi kualitas.
- `PanenService`: snapshot harga, peringatan harga basi, perhitungan total, pembatalan, dan pembuatan surat jalan.
- `BackupService`: otorisasi dan operasi salinan database.
- `IPricingStrategy` / `PercentagePenaltyPricingStrategy`: perhitungan penalti menggunakan `decimal` dan pembulatan `AwayFromZero`.
- `SesiPengguna`: session pengguna aktif yang diakses sebagai singleton statis.

Setiap service menerima aktor secara eksplisit dan memeriksa permission sebelum membaca/menulis repository. Menu UI yang disembunyikan bukan satu-satunya perlindungan.

### 3. Data Access Layer

`Repositories/` memuat query dan persistensi SQLite. `RepositoryContracts.cs` mendefinisikan kontrak repository (`IPetaniRepository`, `IKomoditasRepository`, `IPenggunaRepository`, `IDashboardRepository`, `IKualitasRepository`, `ILaporanRepository`, `IPanenRepository`) agar service tidak bergantung pada implementasi SQLite. `Data/Koneksi.cs` adalah factory koneksi dan mengaktifkan `PRAGMA foreign_keys=ON` pada setiap koneksi baru. `Data/SqliteUnitOfWork.cs` mengelola transaksi dan rollback saat Unit of Work belum di-commit. `Data/DatabaseInitializer.cs` menginisialisasi skema final serta migrasi skema lama.

Dependency injection dilakukan manual melalui constructor: Controller menerima Service; Service menerima kontrak Repository dan `AuthorizationService`. Tidak diperlukan container DI eksternal dan tidak ada pemaksaan ASP.NET MVC.

Filter tanggal/status laporan diterapkan pada query repository melalui `LaporanService`, bukan dengan menarik seluruh histori transaksi lalu menyaring semuanya di sisi tampilan.

## Transaksi atomik

- **Simpan panen:** nomor transaksi dibuat dalam Unit of Work yang sama dengan INSERT; harga, penalti, dan total disimpan sebagai snapshot.
- **Pembatalan:** verifikasi status/ownership/waktu, UPDATE status dan INSERT audit ke `tb_pembatalan` terjadi dalam satu transaksi.
- **Surat jalan:** INSERT `tb_pengiriman`, lalu UPDATE setiap panen terpilih; bila satu UPDATE tidak mengenai tepat satu baris, transaksi dibatalkan.

## Skema database versi 1.4

Skema final terdiri dari `tb_role`, `tb_pengguna`, `tb_kredensial`, `tb_petani`, `tb_komoditas`, `tb_kualitas`, `tb_status_barang`, `tb_pengiriman`, `tb_panen`, dan `tb_pembatalan`. Versi 1.4 menghapus master `tb_tujuan` dan status pembayaran; tujuan/alamat menjadi teks pada `tb_pengiriman`. `tb_pengiriman.id_pembuat` menggantikan `id_sopir`, dan `tb_komoditas.id_pengubah_harga` merujuk `tb_pengguna`.

Semua PK/FK menggunakan `INTEGER`. Tabel kredensial terpisah dari pengguna. `tb_panen` mengacu ke petani, komoditas, kualitas, petugas, status, dan pengiriman opsional. Record pembatalan mereferensikan panen secara unik.

### Keputusan penalti AGRIVA

Nilai yang dipertahankan pada source code dan seed database adalah Grade A = 0%, Grade B = 5%, Grade C = 10%. Nilai ini adalah keputusan proyek dan mengesampingkan nilai kualitas pada bagian PRD terdahulu.

## Safe migration

Migrasi membuat backup berkas database lebih dahulu, membaca data lama, membangun tabel final, memetakan ID pengguna lama, memindahkan hash/salt/iterasi ke `tb_kredensial`, dan mempertahankan transaksi beserta relasinya. Transaksi lama yang sudah Dikirim/Batal namun tidak memiliki detail audit disambungkan ke record penanda; kolom catatan/alasan menyatakan bahwa detail sebelumnya tidak tercatat. `PRAGMA foreign_key_check` dijalankan setelah migrasi.

## Branching

Branch kolaborasi proyek: `master`, `devAbid`, dan `devRita`. Branch `develop` tidak digunakan.

## Build/test limitation pada lingkungan kerja

Source dan SQL telah diperiksa. Validasi native C# (MSBuild/.NET Framework 4.8) dan eksekusi MSTest harus dijalankan di Windows/Visual Studio karena toolchain tersebut tidak tersedia pada lingkungan Linux penyuntingan ini.
