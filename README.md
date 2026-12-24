# AGRIVA — Desktop Supply-Chain Application

AGRIVA adalah aplikasi desktop Windows Forms berbasis C# (.NET Framework 4.8) dengan SQLite lokal. PRD v1.4 menjadi acuan kebutuhan; perubahan skema versi 1.4 (10 tabel) dipakai sebagai ketentuan final, bukan bagian skema lama yang masih tersisa pada isi PRD.

## Fitur dan batas role

Aplikasi memakai satu Form utama dan modul yang sudah ada. Tidak ada halaman baru pada perbaikan Fase 1.

| Peran | Akses utama |
|---|---|
| Admin | Dashboard, master petani/komoditas, input panen, pembatalan semua transaksi Di Gudang, surat jalan, laporan, backup, dan manajemen pengguna |
| Gudang | Dashboard, tambah/ubah petani, input panen, dan pembatalan transaksi sendiri pada hari yang sama |
| Supir | Manifest barang Di Gudang dan pembuatan surat jalan |

Permission diperiksa pada controller/service, tidak hanya melalui visibilitas menu.

## Aturan transaksi

- Harga, penalti, dan total uang disalin sebagai snapshot saat transaksi disimpan.
- Penalti kualitas yang dipertahankan pada proyek ini: Grade A **0%**, Grade B **5%**, dan Grade C **10%**.
- Total dihitung menggunakan `decimal` dan dibulatkan dengan `MidpointRounding.AwayFromZero`.
- Jika harga belum diperbarui hari ini atau berbeda dari nilai yang tampil, aplikasi meminta konfirmasi sebelum menyimpan snapshot terbaru.
- Pembatalan wajib memiliki alasan dan mencatat pelaku/waktu pada `tb_pembatalan`; perubahan status dan audit berada dalam satu transaksi.
- Surat jalan mewajibkan tujuan dan alamat tujuan, menyimpan `id_pembuat`, dan menghubungkan seluruh panen terpilih secara atomik.
- Nomor `TRX-YYMMDD-NNN` dan `SJ-YYMMDD-NNN` dibuat di dalam transaksi database dan tidak memakai ulang nomor yang sudah ada.
- Data master menggunakan penonaktifan; tidak ada penghapusan permanen melalui repository aplikasi.

## Database final (10 tabel)

1. `tb_kredensial`
2. `tb_role`
3. `tb_pengguna`
4. `tb_pembatalan`
5. `tb_pengiriman`
6. `tb_panen`
7. `tb_petani`
8. `tb_kualitas`
9. `tb_status_barang`
10. `tb_komoditas`

`tb_status_bayar`, `tb_tujuan`, `tb_panen.id_status_bayar`, dan `tb_pengiriman.id_sopir` tidak termasuk skema final. Tujuan serta alamat tujuan disimpan langsung di `tb_pengiriman`. `tb_komoditas.id_pengubah_harga` mencatat pengguna terakhir yang mengubah harga.

## Arsitektur kode

- **Presentation:** `Views/` — Windows Forms yang sudah ada; tidak ada halaman baru pada tahap perbaikan.
- **Controller/adapters:** `Controllers/` — menjembatani event UI dengan service dan mempertahankan kontrak frontend.
- **Business Logic:** `Services/` — validasi, permission, aturan transaksi, snapshot harga, strategi penalti, laporan, backup, CSV, serta autentikasi.
- **Data Access:** `Repositories/` dan `Data/` — kontrak repository, query SQLite, koneksi, migrasi, dan Unit of Work.
- **Models:** entitas, DTO nota, snapshot, dan session pengguna (`SesiPengguna`).

## Migrasi database lama

`Program.Main` menjalankan `Koneksi.InitializeDatabase()` saat aplikasi dimulai. Migrasi memeriksa `PRAGMA user_version`, membuat salinan `*.pre-phase1-*.db.bak` sebelum mengubah database lama, mempertahankan ID pengguna dan data master/transaksi, serta memisahkan kredensial ke `tb_kredensial`. Relasi foreign key diaktifkan pada setiap koneksi aplikasi.

Untuk transaksi lama yang berstatus Dikirim/Batal tetapi belum mempunyai record pengiriman/pembatalan pada skema sebelumnya, migrasi membuat relasi audit penanda dengan keterangan eksplisit bahwa rincian historisnya memang tidak tersimpan di database lama. Data lama tidak dihapus; harga transaksi legacy yang sebelumnya pecahan dibulatkan ke rupiah terdekat karena kolom uang final bertipe INTEGER.

## Build dan pengujian melalui VS Code (Windows)

Prasyarat: Windows, .NET SDK, .NET Framework 4.8 Runtime, dan .NET Framework 4.8 Developer/Targeting Pack. Dependency aplikasi `packages.config` disertakan dalam folder `packages`; proyek `AGRIVA.Tests` menggunakan `PackageReference`.

1. Ekstrak ZIP dan buka folder root yang berisi `AGRIVA.sln` di VS Code.
2. Jalankan task **AGRIVA: Build + Run MSTest (.NET Framework 4.8)** dari `Terminal → Run Task...`, atau jalankan `scripts/test-windows.ps1` melalui PowerShell.
3. Skrip memulihkan paket aplikasi dan test project, membangun solution, lalu menjalankan MSTest.
4. Log dan hasil TRX terbaru disimpan di `TestResults/`.

Berkas `TestResults/AGRIVA-Phase2.4.trx` dalam paket ini adalah hasil run yang diserahkan: 92/92 Passed, 0 Failed. Bukti tersebut tidak menggantikan uji manual Windows untuk printer dan backup/restore. Lihat `WINDOWS_OPERATIONAL_CHECKLIST.md` dan `FINALIZATION_REPORT.md`.

## Git

Workflow kolaborasi yang ditetapkan: `master`, `devAbid`, dan `devRita`; tidak menggunakan `develop`. Metadata arsip yang diaudit memuat `master` dan `devAbid`; branch `devRita` tidak terdapat pada snapshot tersebut. Finalisasi ini tidak melakukan commit atau push ke remote.
