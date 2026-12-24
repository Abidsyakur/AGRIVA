# AGRIVA – Tahap 2.4: Pengujian Menyeluruh dan Regresi

## Baseline dan cakupan

Baseline hotfix Manifest Tahap 2.3 memiliki 84 metode MSTest yang dideklarasikan. Tahap 2.4 menambahkan 8 metode pengujian sehingga source saat ini mendeklarasikan 92 metode MSTest.

Tambahan tahap ini:

1. Matriks permission eksplisit untuk seluruh permission Admin (1), Gudang (2), dan Supir (3), sesuai PRD v1.4.
2. Pemeriksaan role tidak dikenal dan permission tidak valid.
3. Pemeriksaan seluruh 12 relasi foreign key final dan `PRAGMA foreign_key_check`.
4. Integration test alur Gudang setor panen → Supir membuat surat jalan → Admin melihat laporan, termasuk snapshot nota, tujuan, status, dan otorisasi.
5. Pengujian Admin sebagai pembuat surat jalan.
6. Pengujian nomor transaksi tidak digunakan ulang setelah pembatalan dan nomor surat jalan terus meningkat pada tanggal yang sama.
7. Pengujian ekspor CSV melalui `LaporanService`, termasuk penolakan non-Admin dan penerapan filter status.
8. Pengujian backup tidak menimpa file backup yang sudah ada.

Tes yang sudah tersedia dari tahap sebelumnya tetap dipertahankan, termasuk PBKDF2, pemetaan role/login, snapshot harga, peringatan harga basi, pembatalan dan rollback, pengiriman dan rollback, migrasi legacy, backup, CSV, reset password, dan kontrak kolom Manifest/Laporan.

## Cara menjalankan melalui VS Code pada Windows

Prasyarat:

- Windows.
- .NET SDK yang mendukung target .NET Framework 4.8.
- .NET Framework 4.8 Developer Pack / Targeting Pack.
- NuGet dependency aplikasi tersedia atau dapat dipulihkan.
- Ekstensi C# untuk VS Code disarankan.

Langkah:

1. Ekstrak ZIP dan buka folder yang berisi `AGRIVA.sln` di VS Code.
2. Pastikan folder `packages` tersedia. ZIP proyek menyertakan dependency aplikasi yang diperlukan.
3. Buka **Terminal → Run Task...**.
4. Pilih **AGRIVA: Build + Run MSTest (.NET Framework 4.8)**.
5. Periksa hasil build/test di terminal.
6. Buka `TestResults/AGRIVA-Phase2.4.trx` untuk hasil terstruktur.

Alternatif melalui terminal PowerShell pada folder root proyek:

```powershell
.\scripts\test-windows.ps1
```

Untuk konfigurasi Release:

```powershell
.\scripts\test-windows.ps1 -Configuration Release
```

## Checklist regresi manual UI

Pengujian WinForms perlu dilakukan pada Windows interaktif. Jalankan pada database salinan/fixture, bukan satu-satunya database produksi.

- [ ] Login sebagai `joko_supir`; role yang tampil harus Supir.
- [ ] Supir melihat manifest dan hanya transaksi `Di Gudang`.
- [ ] Supir membuat surat jalan; semua transaksi terpilih berubah menjadi `Dikirim`.
- [ ] Logout; login sebagai Admin; Dashboard tampil tanpa error `colMuatanCheck`.
- [ ] Admin membuka menu Muatan Barang; manifest dapat dimuat dan Admin dapat membuat surat jalan.
- [ ] Admin membuka Laporan; filter tanggal/status bekerja dan tidak mengubah struktur Manifest.
- [ ] Gudang dapat mendaftarkan petani tetapi tidak dapat menonaktifkannya.
- [ ] Gudang dapat menyetor panen, menerima peringatan harga basi, dan meminta konfirmasi harga terbaru.
- [ ] Gudang dapat membatalkan transaksi miliknya pada hari yang sama dengan alasan wajib.
- [ ] Admin dapat membatalkan transaksi `Di Gudang`; transaksi `Dikirim` atau `Batal` ditolak.
- [ ] Nota mencerminkan snapshot harga, penalti, berat, dan total.
- [ ] Ekspor CSV mengikuti filter yang terlihat di laporan.
- [ ] Reset password hanya tersedia untuk Admin; password sementara berhasil dipakai untuk login.
- [ ] Backup menghasilkan database yang dapat dibuka dan lolos `integrity_check`/`foreign_key_check`.

## Status eksekusi pada lingkungan pengerjaan

Pemeriksaan yang berhasil dijalankan:

- XML `AGRIVA.csproj` dan `AGRIVA.Tests.csproj` valid.
- Seluruh 62 `Compile Include` pada project utama menunjuk ke file yang tersedia; tidak ada duplikasi.
- 92 deklarasi MSTest terdeteksi dan seluruh nama metode test unik.
- Pemeriksaan keseimbangan delimiter untuk 71 file C# tidak menemukan masalah struktural.
- `.vscode/tasks.json` berhasil diparse sebagai JSON.
- DDL yang diekstrak dari `DatabaseInitializer` menghasilkan tepat 10 tabel dan 12 foreign key pada SQLite lokal.
- `PRAGMA foreign_key_check` pada fixture hasil simulasi tidak menemukan orphan.
- Simulasi SQL alur panen/pembatalan/pengiriman/laporan memverifikasi nomor transaksi berikutnya tetap `002` setelah `001` dibatalkan, nomor surat jalan berikutnya `002` setelah `001` dibuat, dan query laporan mengembalikan status `Dikirim` dengan snapshot total Rp238.
- Pemeriksaan `git diff --check` tidak menemukan whitespace error.

Build C# .NET Framework 4.8 dan eksekusi MSTest **belum dapat dijalankan**. Percobaan `dotnet test AGRIVA.Tests/AGRIVA.Tests.csproj --no-restore` berhenti dengan `dotnet: command not found`; `msbuild`, `xbuild`, `mono`, `csc`, dan `mcs` juga tidak tersedia.

Oleh sebab itu, 92 adalah jumlah metode test yang dideklarasikan, **bukan** jumlah tes yang telah lulus. Simulasi SQLite Python menguji DDL dan SQL, bukan menjalankan `System.Data.SQLite`, C# service, atau UI WinForms. Tes integrasi .NET dan UI tetap perlu dijalankan pada Windows melalui skrip/VS Code task di atas.
