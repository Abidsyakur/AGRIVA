using System;
using System.Data;
using System.Data.SQLite;
using AGRIVA.Data;
using AGRIVA.Models;

namespace AGRIVA.Repositories
{
    /// <summary>Akses data pengguna dan kredensial terpisah pada SQLite.</summary>
    public class PenggunaRepository : IPenggunaRepository
    {
        public Pengguna GetByUsername(string username)
        {
            const string sql = @"SELECT u.id_pengguna, u.nama_lengkap, u.username, u.id_role,
       r.nama_role, u.is_aktif, c.password_hash, c.salt, c.iterasi, c.tgl_ubah
FROM tb_pengguna u
JOIN tb_role r ON r.id_role = u.id_role
LEFT JOIN tb_kredensial c ON c.id_pengguna = u.id_pengguna
WHERE trim(u.username) = @username COLLATE NOCASE;";
            using (var connection = Koneksi.GetConnection())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@username", username);
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) return null;
                    string hash = reader["password_hash"] == DBNull.Value ? null : Convert.ToString(reader["password_hash"]);
                    string salt = reader["salt"] == DBNull.Value ? null : Convert.ToString(reader["salt"]);
                    int iterations = reader["iterasi"] == DBNull.Value ? 0 : Convert.ToInt32(reader["iterasi"]);
                    var pengguna = new Pengguna
                    {
                        IdPengguna = Convert.ToInt32(reader["id_pengguna"]),
                        NamaLengkap = Convert.ToString(reader["nama_lengkap"]),
                        Username = Convert.ToString(reader["username"]),
                        Peran = ToDisplayRole(Convert.ToInt32(reader["id_role"]), Convert.ToString(reader["nama_role"])),
                        IdRole = Convert.ToInt32(reader["id_role"]),
                        IsAktif = Convert.ToInt32(reader["is_aktif"]),
                        PasswordHash = hash != null && salt != null && iterations >= 1000
                            ? PasswordHasher.FormatLegacy(hash, salt, iterations) : null,
                        Salt = salt,
                        Iterasi = iterations,
                        TanggalUbahKredensial = reader["tgl_ubah"] == DBNull.Value ? null : Convert.ToString(reader["tgl_ubah"])
                    };
                    if (reader.Read())
                        throw new InvalidOperationException("Database memiliki lebih dari satu akun dengan username yang sama setelah normalisasi. Login dihentikan demi keamanan.");
                    return pengguna;
                }
            }
        }

        public DataTable GetAll()
        {
            const string sql = @"SELECT u.id_pengguna, u.nama_lengkap, u.username,
CASE u.id_role WHEN 1 THEN 'Admin' WHEN 2 THEN 'Petugas Gudang' WHEN 3 THEN 'Supir' ELSE r.nama_role END AS peran,
u.is_aktif
FROM tb_pengguna u JOIN tb_role r ON r.id_role = u.id_role
ORDER BY u.id_pengguna ASC;";
            using (var connection = Koneksi.GetConnection())
            using (var adapter = new SQLiteDataAdapter(sql, connection))
            {
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }

        public void Add(Pengguna pengguna)
        {
            Add(pengguna, "12345");
        }

        public void Add(Pengguna pengguna, string initialPassword)
        {
            if (pengguna == null) throw new ArgumentNullException("pengguna");
            if (string.IsNullOrEmpty(initialPassword)) throw new ArgumentException("Password awal wajib diisi.", "initialPassword");
            string hash, salt;
            int iterations;
            PasswordHasher.CreateCredentials(initialPassword, out hash, out salt, out iterations);
            using (var unit = new SqliteUnitOfWork())
            {
                using (var command = new SQLiteCommand(@"INSERT INTO tb_pengguna(nama_lengkap,username,id_role,is_aktif)
VALUES(@name,@username,@role,@active); SELECT last_insert_rowid();", unit.Connection, unit.Transaction))
                {
                    BindUser(command, pengguna);
                    int newId = Convert.ToInt32(command.ExecuteScalar());
                    using (var credential = new SQLiteCommand(@"INSERT INTO tb_kredensial(id_pengguna,password_hash,salt,iterasi,tgl_ubah)
VALUES(@id,@hash,@salt,@iterations,@changed);", unit.Connection, unit.Transaction))
                    {
                        credential.Parameters.AddWithValue("@id", newId);
                        credential.Parameters.AddWithValue("@hash", hash);
                        credential.Parameters.AddWithValue("@salt", salt);
                        credential.Parameters.AddWithValue("@iterations", iterations);
                        credential.Parameters.AddWithValue("@changed", DateTime.Now);
                        credential.ExecuteNonQuery();
                    }
                }
                unit.Commit();
            }
        }

        public void Update(Pengguna pengguna)
        {
            if (pengguna == null) throw new ArgumentNullException("pengguna");
            using (var connection = Koneksi.GetConnection())
            using (var command = new SQLiteCommand(@"UPDATE tb_pengguna SET nama_lengkap=@name, username=@username,
id_role=@role, is_aktif=@active WHERE id_pengguna=@id;", connection))
            {
                BindUser(command, pengguna);
                command.Parameters.AddWithValue("@id", pengguna.IdPengguna);
                connection.Open();
                if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Pengguna tidak ditemukan.");
            }
        }

        public void ChangePassword(int idPengguna, string newPassword)
        {
            if (idPengguna <= 0) throw new ArgumentOutOfRangeException("idPengguna");
            if (string.IsNullOrEmpty(newPassword)) throw new ArgumentException("Password baru wajib diisi.", "newPassword");
            string hash, salt;
            int iterations;
            PasswordHasher.CreateCredentials(newPassword, out hash, out salt, out iterations);
            using (var unit = new SqliteUnitOfWork())
            using (var command = new SQLiteCommand(@"INSERT INTO tb_kredensial(id_pengguna,password_hash,salt,iterasi,tgl_ubah)
VALUES(@id,@hash,@salt,@iterations,@changed)
ON CONFLICT(id_pengguna) DO UPDATE SET password_hash=excluded.password_hash,
salt=excluded.salt, iterasi=excluded.iterasi, tgl_ubah=excluded.tgl_ubah;", unit.Connection, unit.Transaction))
            {
                command.Parameters.AddWithValue("@id", idPengguna);
                command.Parameters.AddWithValue("@hash", hash);
                command.Parameters.AddWithValue("@salt", salt);
                command.Parameters.AddWithValue("@iterations", iterations);
                command.Parameters.AddWithValue("@changed", DateTime.Now);
                command.ExecuteNonQuery();
                unit.Commit();
            }
        }

        private static void BindUser(SQLiteCommand command, Pengguna pengguna)
        {
            command.Parameters.AddWithValue("@name", pengguna.NamaLengkap.Trim());
            command.Parameters.AddWithValue("@username", pengguna.Username.Trim());
            command.Parameters.AddWithValue("@role", pengguna.IdRole);
            command.Parameters.AddWithValue("@active", pengguna.IsAktif);
        }

        private static string ToDisplayRole(int idRole, string roleName)
        {
            if (idRole == 1) return "Admin";
            if (idRole == 2) return "Petugas Gudang";
            if (idRole == 3) return "Supir";
            return roleName;
        }
    }
}
