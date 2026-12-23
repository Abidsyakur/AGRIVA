# AGRIVA – Laporan Finalisasi Fase 2

## 1. Baseline

- Source baseline: `AGRIVA_Fase_2_Tahap_2.4_TestPack.zip`.
- Acuan produk: PRD v1.4 beserta riwayat revisi; revisi 1.4 menetapkan skema final 10 tabel dan menghapus fitur pembayaran serta master tujuan.
- Keputusan kualitas yang harus dipertahankan: Grade A 0%, Grade B 5%, Grade C 10%.
- Platform: Windows Forms, C# .NET Framework 4.8, SQLite lokal.

## 2. Hasil otomatis yang diterima

Berkas `TestResults/AGRIVA-Phase2.4.trx` disalin dari hasil pengujian yang diberikan. Metadata TRX mencatat:

| Counter | Nilai |
|---|---:|
| Total | 92 |
| Executed | 92 |
| Passed | 92 |
| Failed | 0 |
| Error | 0 |
| Timeout | 0 |
| Aborted | 0 |
| Not executed | 0 |

Outcome run: `Completed`. Waktu run yang tercatat: 23 Desember 2026, 23:32:57 sampai 23:34:30 WIB.

## 3. Pekerjaan finalisasi pada paket

- Menyertakan TRX asli sebagai bukti pengujian.
- Memperbarui instruksi build/test agar sesuai dengan workflow VS Code pada Windows.
- Memisahkan restore `packages.config` aplikasi WinForms dan `PackageReference` proyek MSTest.
- Menambahkan log build/test ke `TestResults/AGRIVA-build-test.log` pada eksekusi selanjutnya.
- Menambahkan checklist pengujian operasional multi-role, transaksi, cetak, ekspor, backup, dan restore.
- Tidak mengubah skema database atau logika bisnis pada tahap finalisasi ini.

## 4. Batas bukti dan pekerjaan yang masih perlu dilakukan

- TRX membuktikan 92 hasil MSTest Passed pada run yang dilaporkan. Build log terpisah tidak disertakan dalam unggahan TRX.
- Pengujian printer fisik belum dibuktikan.
- Uji restore backup pada lokasi database terpisah belum dibuktikan oleh TRX.
- Pengujian login/role dengan database runtime yang digunakan pada komputer operasional harus tetap dilakukan.
- Database runtime pengguna tidak disertakan dalam paket finalisasi; database contoh dari proyek tetap dipertahankan.
- Tidak ada executable hasil build baru yang disertakan; paket ini adalah source project beserta dependency dan test project.

## 5. Git

Metadata repository pada arsip menunjukkan branch `master` dan `devAbid`. Branch `devRita` tidak terdapat dalam metadata arsip; tidak ada branch `develop` yang dibuat. Finalisasi ini tidak melakukan push atau commit ke remote GitHub.

## 6. Kesimpulan

Fase implementasi 2.1–2.4 telah diterapkan pada source. Hasil pengujian otomatis yang diserahkan menunjukkan 92/92 Passed. AGRIVA belum dinyatakan tervalidasi operasional penuh sampai checklist Windows, khususnya build log, pergantian role dengan database runtime, cetak nota, dan backup/restore, diselesaikan.
