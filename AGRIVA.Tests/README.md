# AGRIVA.Tests

Proyek pengujian otomatis AGRIVA untuk target .NET Framework 4.8 menggunakan MSTest.

## Menjalankan dari VS Code (Windows)

Prasyarat: .NET SDK, .NET Framework 4.8 Developer Pack / Targeting Pack, dependency NuGet aplikasi, dan Windows.

1. Buka folder repository (folder yang berisi `AGRIVA.sln`) di VS Code.
2. Pilih **Terminal → Run Task...**.
3. Jalankan **AGRIVA: Build + Run MSTest (.NET Framework 4.8)**.
4. Lihat hasil terminal dan file `TestResults/AGRIVA-Phase2.4.trx`.

Atau jalankan dari PowerShell pada root repository:

```powershell
.\scripts\test-windows.ps1
```

Untuk konfigurasi Release:

```powershell
.\scripts\test-windows.ps1 -Configuration Release
```

## Perintah manual

```powershell
dotnet restore AGRIVA.sln
dotnet build AGRIVA.sln --configuration Debug --no-restore
dotnet test AGRIVA.Tests/AGRIVA.Tests.csproj --configuration Debug --no-build --no-restore
```

## Cakupan test

- Permission matrix Admin, Gudang, Supir.
- Login, pemetaan role, session credential, dan PBKDF2.
- CRUD master dan pembatasan role pada service.
- Harga A/B/C, pembulatan, snapshot harga, dan harga basi.
- Setor panen, nomor transaksi, pembatalan, audit, dan rollback.
- Manifest, surat jalan, role pembuat, nomor surat jalan, dan rollback.
- Laporan, filter tanggal/status, ekspor CSV, dan pembatasan akses.
- Cetak nota berbasis snapshot transaksi.
- Backup SQLite Online Backup API dan integritas salinan.
- Migrasi legacy, pelestarian akun/kredensial, foreign key, dan schema final 10 tabel.
- Reset password, ganti password sendiri, serta regresi kontrak grid Manifest/Laporan.

Tahap 2.4 mendeklarasikan 92 metode MSTest. Jumlah tersebut tidak berarti semua tes sudah lulus; hasil lulus/gagal hanya boleh dinyatakan berdasarkan eksekusi pada Windows dengan toolchain yang sesuai.
