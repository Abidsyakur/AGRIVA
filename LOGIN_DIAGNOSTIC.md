# Diagnosis login AGRIVA

Hotfix Fase 1 ini memastikan role tampilan dan pemilihan halaman diambil dari `tb_pengguna.id_role` (ID kanonis), bukan teks role legacy. Event filter laporan Admin juga tidak lagi meminta data laporan saat akun Supir membuka manifest.

Saat dijalankan dari Visual Studio dalam konfigurasi Debug, lihat **Output > Debug** untuk baris `[AGRIVA AUTH]`. Baris tersebut mencantumkan full path database yang dipakai, username yang diminta, username yang ditemukan, ID pengguna, nama, ID role, dan role kanonis. Password maupun hash password tidak pernah ditulis ke log.

Jika nama yang tampil tetap `Bapak Budi` untuk username `joko_supir`, buka file `agriva.db` pada full path yang tercetak di Output, lalu jalankan `diagnostics/cek_identitas_login.sql` menggunakan DB Browser for SQLite. Bila hasil query memang menampilkan `nama_lengkap = Bapak Budi`, itu berarti isi record akun di database tersebut yang perlu dikoreksi; aplikasi tidak akan menebak atau mengganti nama/ID pengguna secara otomatis.

Jalankan ulang aplikasi setelah **Rebuild**. Jangan menjalankan EXE lama dari folder build sebelumnya. Database tidak perlu dihapus dan password tidak direset.
