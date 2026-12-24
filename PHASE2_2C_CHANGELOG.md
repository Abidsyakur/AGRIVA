# AGRIVA – Fase 2, Tahap 2.2C

## Ruang lingkup

Perbaikan alur wajib yang terkait dengan preview perhitungan panen, peringatan harga, manifest pengiriman, dan filter laporan. Tidak ada halaman/modul baru dan tidak ada perubahan skema database.

## Perubahan

1. `Services/PricingStrategy.cs`
   - Menambahkan `PricingFreshness.IsUpdatedToday` sebagai aturan bersama untuk UI dan service.
2. `Services/PanenService.cs`
   - Menganggap harga diperbarui hari ini hanya jika tanggal timestamp sama dengan tanggal lokal saat ini. Timestamp di masa depan tidak dianggap sebagai pembaruan hari ini.
3. `Services/HargaBasiException.cs`
   - Pesan diagnostik menampilkan tanggal dan jam pembaruan terakhir.
4. `Views/DashboardForm.cs`
   - Preview total memakai `PercentagePenaltyPricingStrategy` yang sama dengan backend, menggunakan `decimal` dan pembulatan rupiah `AwayFromZero`.
   - Berat preview diselaraskan dengan representasi `REAL`/`double` yang disimpan model saat ini agar nilai yang dihitung backend memakai input yang sama.
   - Dropdown komoditas membawa timestamp pembaruan harga; label bantuan Setor Panen menampilkan peringatan dan waktu pembaruan ketika harga belum diperbarui hari ini.
   - Dialog konfirmasi harga basi menampilkan tanggal dan jam pembaruan terakhir.
   - Default awal laporan dimulai dari tanggal transaksi paling awal yang tersimpan, bukan rentang contoh statis. Jika query tanggal awal gagal, Dashboard tetap terbuka dengan rentang aman dan menampilkan pesan informasi.
   - Akumulasi ringkasan total laporan menggunakan `decimal`.
   - Berat di manifest ditampilkan hingga dua angka desimal; nilai `REAL` asli disimpan di `Tag` cell untuk ringkasan pilihan agar berat pecahan tidak dibulatkan hanya karena format tampilan.
   - Pemasangan event `DataGridView` untuk mode manifest/laporan sekarang melepaskan handler mode lawan sebelum memasang handler aktif; event hover menggunakan handler bernama agar tidak menumpuk.
   - Setelah manifest kosong akibat surat jalan, grid dan empty-state dipulihkan secara benar saat transaksi inbound baru muncul.
   - Setelah pembuatan surat jalan, refresh statistik dashboard hanya dijalankan untuk Admin/Gudang, bukan Supir.
5. `Repositories/RepositoryContracts.cs`, `Repositories/PanenRepository.cs`, `Services/LaporanService.cs`, `Controllers/PanenController.cs`
   - Menambah query tanggal transaksi paling awal dengan akses melalui service dan permission laporan Admin.
6. Tests
   - Menambah pengujian freshness timestamp (null, kemarin, hari ini, masa depan), pembulatan preview, tanggal awal laporan, dan timestamp harga masa depan yang tetap memerlukan konfirmasi.

## Database dan kompatibilitas

- Tidak ada tabel/kolom/constraint yang diubah.
- Query timestamp komoditas menggunakan representasi invariant saat dibaca oleh repository agar parsing waktu tidak tergantung format tanggal Windows.
- Penalti kualitas tetap A=0%, B=5%, C=10%.
- Signature alur transaksi yang digunakan frontend tetap dipertahankan; hanya ada penambahan metode Controller laporan untuk mendapatkan tanggal transaksi pertama.

## Validasi

- XML project: diperiksa.
- SQLite query tanggal transaksi pertama dan filter tanggal inklusif: diuji dengan SQLite lokal.
- Pemeriksaan statis file C#: dilakukan.
- Build .NET Framework 4.8 dan eksekusi MSTest: belum dapat dijalankan di lingkungan Linux ini karena toolchain .NET Framework/MSBuild tidak tersedia. Jalankan di Windows sebelum menggabungkan ke branch bersama.
