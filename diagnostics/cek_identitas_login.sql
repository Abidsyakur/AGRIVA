-- Jalankan pada agriva.db yang benar-benar dipakai aplikasi (folder tempat AGRIVA.exe berada).
-- Query ini hanya membaca data; tidak mengubah akun atau password.
SELECT
    u.id_pengguna,
    u.username,
    u.nama_lengkap,
    u.id_role,
    r.nama_role,
    u.is_aktif,
    CASE WHEN c.id_pengguna IS NULL THEN 'KREDENSIAL TIDAK ADA' ELSE 'KREDENSIAL ADA' END AS status_kredensial
FROM tb_pengguna AS u
LEFT JOIN tb_role AS r ON r.id_role = u.id_role
LEFT JOIN tb_kredensial AS c ON c.id_pengguna = u.id_pengguna
WHERE trim(u.username) = 'joko_supir' COLLATE NOCASE;

-- Cek kemungkinan username ganda setelah spasi di awal/akhir diabaikan.
SELECT lower(trim(username)) AS username_normal,
       COUNT(*) AS jumlah,
       group_concat(id_pengguna, ', ') AS id_pengguna
FROM tb_pengguna
GROUP BY lower(trim(username))
HAVING COUNT(*) > 1;
