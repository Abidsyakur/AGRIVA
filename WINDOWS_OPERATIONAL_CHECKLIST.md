# AGRIVA – Checklist Final Operasional Windows

Dokumen ini membedakan hasil otomatis yang sudah tersedia dari pemeriksaan manual yang masih harus dilakukan pada komputer Windows pengguna.

## A. Bukti pengujian otomatis

File `TestResults/AGRIVA-Phase2.4.trx` adalah hasil MSTest yang diberikan untuk baseline Tahap 2.4.

- Total dieksekusi: 92
- Passed: 92
- Failed: 0
- Error: 0
- Timeout: 0
- Skipped/not executed: 0

Hasil ini membuktikan eksekusi 92 metode pada run tersebut. Hasil ini bukan bukti bahwa semua perangkat printer, seluruh skenario operasional pada database produksi, atau restore backup pada komputer lain sudah diuji.

## B. Persiapan Windows

- [ ] Windows 10/11 dengan .NET Framework 4.8 Runtime.
- [ ] .NET Framework 4.8 Developer Pack / Targeting Pack.
- [ ] .NET SDK terpasang dan bisa dipanggil sebagai `dotnet` dari terminal.
- [ ] Folder `packages` dan `nuget.exe` tersedia dari arsip proyek.
- [ ] Jalankan VS Code dari folder root yang berisi `AGRIVA.sln`.
- [ ] Jalankan `scripts/test-windows.ps1` atau task VS Code `AGRIVA: Build + Run MSTest (.NET Framework 4.8)`.
- [ ] Simpan `TestResults/AGRIVA-build-test.log` dan `TestResults/AGRIVA-Phase2.4.trx` yang baru.

## C. Uji alur multi-role

Gunakan database salinan/fixture. Jangan menggunakan satu-satunya database operasional untuk pengujian.

- [ ] Login `joko_supir`; nama dan role yang tampil harus cocok dengan akun Supir.
- [ ] Supir melihat hanya muatan berstatus `Di Gudang`.
- [ ] Supir membuat surat jalan dan transaksi terpilih berubah menjadi `Dikirim`.
- [ ] Logout dari Supir, lalu login sebagai Admin (`riyad` atau akun Admin aktual).
- [ ] Dashboard Admin terbuka tanpa error `colMuatanCheck`.
- [ ] Admin membuka menu Muatan Barang dan manifest tampil.
- [ ] Admin membuka Laporan; filter tanggal/status tetap bekerja.
- [ ] Logout dan login sebagai Gudang; dashboard serta menu sesuai permission.
- [ ] Gudang bisa menambah/mengubah petani, tetapi tidak menonaktifkan petani.
- [ ] Gudang bisa setor panen dan hanya membatalkan transaksinya sendiri pada hari yang sama.

## D. Uji transaksi dan data

- [ ] Grade A/B/C menghasilkan penalti 0%/5%/10%.
- [ ] Harga basi memunculkan peringatan dengan timestamp yang benar.
- [ ] Perubahan harga setelah preview memicu konfirmasi harga terbaru.
- [ ] Snapshot harga/penalti/total transaksi lama tidak berubah setelah harga master diperbarui.
- [ ] Pembatalan memerlukan alasan dan mencatat pelaku/waktu.
- [ ] Transaksi Dikirim/Batal tidak dapat dibatalkan.
- [ ] Surat jalan mewajibkan tujuan dan alamat tujuan.
- [ ] Jika salah satu item manifest tidak valid, seluruh pembuatan surat jalan rollback.
- [ ] Nomor transaksi/surat jalan tidak digunakan ulang setelah pembatalan.

## E. Cetak, ekspor, backup dan restore

- [ ] Cetak nota pada printer fisik atau PDF printer; cek tata letak dan seluruh nilai snapshot.
- [ ] Ekspor CSV setelah menerapkan filter; buka di Excel/LibreOffice dan cek karakter Unicode, koma, kutip, serta baris baru.
- [ ] Backup database ke file baru.
- [ ] Pastikan backup lama tidak tertimpa tanpa persetujuan eksplisit.
- [ ] Buat salinan backup dan uji restore ke lokasi database uji yang berbeda.
- [ ] Buka database hasil restore dan jalankan `PRAGMA integrity_check` serta `PRAGMA foreign_key_check`.
- [ ] Pastikan restore tidak menimpa database produksi selama pengujian.

## F. Catatan penerimaan

Lengkapi setelah pemeriksaan manual:

- Tanggal pengujian: ____________________
- Versi Windows: ____________________
- Versi .NET SDK: ____________________
- Hasil build: PASS / FAIL
- Hasil MSTest: ____________________
- Printer/perangkat uji: ____________________
- Backup dan restore: PASS / FAIL
- Catatan temuan: ____________________
