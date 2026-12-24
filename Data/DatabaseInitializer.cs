using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using AGRIVA.Models;

namespace AGRIVA.Data
{
    /// <summary>
    /// Membuat skema AGRIVA final (10 tabel) dan memigrasikan skema lama tanpa menghapus data pengguna.
    /// Migrasi dijalankan sekali menggunakan PRAGMA user_version.
    /// </summary>
    public static class DatabaseInitializer
    {
        private const int CurrentSchemaVersion = 1;
        private const string MissingLegacyDestination = "Tidak tercatat (data sebelum migrasi AGRIVA 1.4)";
        private const string MissingLegacyCancellationReason = "Alasan tidak tercatat pada database versi sebelumnya.";

        public static string CreateBackupIfRequired(string databasePath)
        {
            if (!File.Exists(databasePath)) return null;
            int version = ReadSchemaVersion(databasePath);
            if (version >= CurrentSchemaVersion) return null;

            string directory = Path.GetDirectoryName(databasePath);
            string fileName = Path.GetFileNameWithoutExtension(databasePath);
            string extension = Path.GetExtension(databasePath);
            string backupPath = Path.Combine(directory,
                fileName + ".pre-phase1-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + extension + ".bak");
            File.Copy(databasePath, backupPath, false);
            return backupPath;
        }

        private static int ReadSchemaVersion(string path)
        {
            var builder = new SQLiteConnectionStringBuilder { DataSource = path, Version = 3, ForeignKeys = true };
            using (var connection = new SQLiteConnection(builder.ConnectionString))
            {
                connection.Open();
                using (var command = new SQLiteCommand("PRAGMA user_version;", connection))
                    return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        public static void Initialize(string databasePath)
        {
            string directory = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
            CreateBackupIfRequired(databasePath);

            using (var connection = Koneksi.CreateConnectionForPath(databasePath))
            {
                connection.Open();
                int version;
                using (var versionCommand = new SQLiteCommand("PRAGMA user_version;", connection))
                    version = Convert.ToInt32(versionCommand.ExecuteScalar(), CultureInfo.InvariantCulture);

                if (version > CurrentSchemaVersion)
                    throw new InvalidDataException("Database AGRIVA menggunakan schema version " + version + ", lebih baru daripada versi aplikasi " + CurrentSchemaVersion + ". Aplikasi dihentikan agar database tidak diturunkan atau diubah.");

                if (version == CurrentSchemaVersion)
                {
                    // A version marker alone is not proof that a database has the final schema.
                    // Fail closed rather than letting repositories run against a partial/old DB.
                    VerifyForeignKeyEnforcement(connection);
                    VerifyFinalSchema(connection, null);
                    VerifyReferenceData(connection, null);
                    VerifyForeignKeys(connection, null);
                    return;
                }

                // Snapshot tabel lama sebelum ada perubahan apa pun.
                DataTable users = ReadTable(connection, "tb_pengguna");
                DataTable credentials = ReadTable(connection, "tb_kredensial");
                DataTable farmers = ReadTable(connection, "tb_petani");
                DataTable commodities = ReadTable(connection, "tb_komoditas");
                DataTable qualities = ReadTable(connection, "tb_kualitas");
                DataTable statuses = ReadTable(connection, "tb_status_barang");
                DataTable shipments = ReadTable(connection, "tb_pengiriman");
                DataTable harvests = ReadTable(connection, "tb_panen");
                DataTable cancellations = ReadTable(connection, "tb_pembatalan");
                DataTable destinations = ReadTable(connection, "tb_tujuan");

                using (var foreignKeysOff = new SQLiteCommand("PRAGMA foreign_keys=OFF;", connection)) foreignKeysOff.ExecuteNonQuery();
                try
                {
                    using (var transaction = connection.BeginTransaction())
                    {
                        DropLegacyTables(connection, transaction);
                        CreateFinalTables(connection, transaction);
                        SeedRoles(connection, transaction);

                        ImportUsers(connection, transaction, users, credentials);
                        SeedInitialAccountsIfEmpty(connection, transaction);
                        ImportFarmers(connection, transaction, farmers);
                        ImportCommodities(connection, transaction, commodities);
                        ImportQualities(connection, transaction, qualities);
                        ImportStatuses(connection, transaction, statuses);
                        SeedReferenceValues(connection, transaction);

                        Dictionary<int, int> legacyShipmentMap = ImportShipments(connection, transaction, shipments, destinations);
                        ImportHarvests(connection, transaction, harvests, legacyShipmentMap);
                        ImportCancellations(connection, transaction, cancellations, harvests);

                        // Validate inside the migration transaction. A bad legacy relationship
                        // must roll back the table rebuild and must not advance user_version.
                        VerifyFinalSchema(connection, transaction);
                        VerifyReferenceData(connection, transaction);
                        VerifyForeignKeys(connection, transaction);
                        using (var versionCommand = new SQLiteCommand("PRAGMA user_version=1;", connection, transaction)) versionCommand.ExecuteNonQuery();
                        transaction.Commit();
                    }
                }
                finally
                {
                    // PRAGMA foreign_keys cannot be changed while a transaction is active.
                    // The transaction scope above has been disposed/rolled back before this runs.
                    using (var foreignKeysOn = new SQLiteCommand("PRAGMA foreign_keys=ON;", connection)) foreignKeysOn.ExecuteNonQuery();
                }

                VerifyForeignKeyEnforcement(connection);
                VerifyFinalSchema(connection, null);
                VerifyReferenceData(connection, null);
                VerifyForeignKeys(connection, null);
            }
        }

        private static DataTable ReadTable(SQLiteConnection connection, string tableName)
        {
            if (!TableExists(connection, null, tableName)) return new DataTable(tableName);
            using (var command = new SQLiteCommand("SELECT * FROM [" + tableName + "];", connection))
            using (var reader = command.ExecuteReader())
            {
                var table = new DataTable(tableName);
                table.Load(reader);
                return table;
            }
        }

        private static bool TableExists(SQLiteConnection connection, SQLiteTransaction transaction, string tableName)
        {
            using (var command = new SQLiteCommand("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=@name;", connection, transaction))
            {
                command.Parameters.AddWithValue("@name", tableName);
                return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
            }
        }

        private static void DropLegacyTables(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            string[] tables = { "tb_pembatalan", "tb_panen", "tb_pengiriman", "tb_tujuan", "tb_kredensial", "tb_pengguna", "tb_komoditas", "tb_petani", "tb_kualitas", "tb_status_barang", "tb_role", "tb_status_bayar" };
            foreach (string table in tables)
            {
                using (var command = new SQLiteCommand("DROP TABLE IF EXISTS [" + table + "];", connection, transaction)) command.ExecuteNonQuery();
            }
        }

        private static void CreateFinalTables(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            string[] statements =
            {
                @"CREATE TABLE tb_role (
                    id_role INTEGER PRIMARY KEY,
                    nama_role TEXT NOT NULL UNIQUE CHECK(length(trim(nama_role)) > 0)
                );",
                @"CREATE TABLE tb_pengguna (
                    id_pengguna INTEGER PRIMARY KEY AUTOINCREMENT,
                    nama_lengkap TEXT NOT NULL CHECK(length(trim(nama_lengkap)) > 0),
                    username TEXT NOT NULL COLLATE NOCASE UNIQUE CHECK(length(trim(username)) > 0),
                    id_role INTEGER NOT NULL,
                    is_aktif INTEGER NOT NULL DEFAULT 1 CHECK(is_aktif IN (0,1)),
                    FOREIGN KEY(id_role) REFERENCES tb_role(id_role) ON UPDATE RESTRICT ON DELETE RESTRICT
                );",
                @"CREATE TABLE tb_kredensial (
                    id_pengguna INTEGER PRIMARY KEY,
                    password_hash TEXT NOT NULL,
                    salt TEXT NOT NULL,
                    iterasi INTEGER NOT NULL CHECK(iterasi >= 1000),
                    tgl_ubah DATETIME NOT NULL,
                    FOREIGN KEY(id_pengguna) REFERENCES tb_pengguna(id_pengguna) ON UPDATE RESTRICT ON DELETE CASCADE
                );",
                @"CREATE TABLE tb_petani (
                    id_petani INTEGER PRIMARY KEY AUTOINCREMENT,
                    nama_petani TEXT NOT NULL CHECK(length(trim(nama_petani)) > 0),
                    desa TEXT NOT NULL,
                    no_telepon TEXT NOT NULL,
                    luas_lahan_hektar REAL NOT NULL CHECK(luas_lahan_hektar >= 0),
                    is_aktif INTEGER NOT NULL DEFAULT 1 CHECK(is_aktif IN (0,1))
                );",
                @"CREATE TABLE tb_komoditas (
                    id_komoditas INTEGER PRIMARY KEY AUTOINCREMENT,
                    nama_komoditas TEXT NOT NULL UNIQUE CHECK(length(trim(nama_komoditas)) > 0),
                    harga_per_kg INTEGER NOT NULL CHECK(harga_per_kg >= 0),
                    tgl_update_harga DATETIME,
                    is_aktif INTEGER NOT NULL DEFAULT 1 CHECK(is_aktif IN (0,1)),
                    id_pengubah_harga INTEGER NULL,
                    FOREIGN KEY(id_pengubah_harga) REFERENCES tb_pengguna(id_pengguna) ON UPDATE RESTRICT ON DELETE RESTRICT
                );",
                @"CREATE TABLE tb_kualitas (
                    id_kualitas INTEGER PRIMARY KEY,
                    nama_kualitas TEXT NOT NULL UNIQUE CHECK(length(trim(nama_kualitas)) > 0),
                    persen_penalti REAL NOT NULL CHECK(persen_penalti >= 0 AND persen_penalti <= 100)
                );",
                @"CREATE TABLE tb_status_barang (
                    id_status_barang INTEGER PRIMARY KEY,
                    nama_status TEXT NOT NULL UNIQUE CHECK(length(trim(nama_status)) > 0)
                );",
                @"CREATE TABLE tb_pengiriman (
                    id_pengiriman INTEGER PRIMARY KEY AUTOINCREMENT,
                    no_surat_jalan TEXT NOT NULL UNIQUE,
                    tgl_kirim DATETIME NOT NULL,
                    tujuan TEXT NOT NULL CHECK(length(trim(tujuan)) > 0),
                    alamat_tujuan TEXT NOT NULL CHECK(length(trim(alamat_tujuan)) > 0),
                    catatan TEXT NULL,
                    id_pembuat INTEGER NOT NULL,
                    FOREIGN KEY(id_pembuat) REFERENCES tb_pengguna(id_pengguna) ON UPDATE RESTRICT ON DELETE RESTRICT
                );",
                @"CREATE TABLE tb_panen (
                    id_panen INTEGER PRIMARY KEY AUTOINCREMENT,
                    no_transaksi TEXT NOT NULL UNIQUE,
                    tgl_masuk DATETIME NOT NULL,
                    id_petani INTEGER NOT NULL,
                    id_komoditas INTEGER NOT NULL,
                    id_kualitas INTEGER NOT NULL,
                    id_petugas INTEGER NOT NULL,
                    id_pengiriman INTEGER NULL,
                    id_status_barang INTEGER NOT NULL,
                    berat_kg REAL NOT NULL CHECK(berat_kg > 0),
                    harga_saat_transaksi INTEGER NOT NULL CHECK(harga_saat_transaksi >= 0),
                    persen_penalti REAL NOT NULL CHECK(persen_penalti >= 0 AND persen_penalti <= 100),
                    total_uang INTEGER NOT NULL CHECK(total_uang >= 0),
                    CHECK(id_status_barang <> 2 OR id_pengiriman IS NOT NULL),
                    FOREIGN KEY(id_petani) REFERENCES tb_petani(id_petani) ON UPDATE RESTRICT ON DELETE RESTRICT,
                    FOREIGN KEY(id_komoditas) REFERENCES tb_komoditas(id_komoditas) ON UPDATE RESTRICT ON DELETE RESTRICT,
                    FOREIGN KEY(id_kualitas) REFERENCES tb_kualitas(id_kualitas) ON UPDATE RESTRICT ON DELETE RESTRICT,
                    FOREIGN KEY(id_petugas) REFERENCES tb_pengguna(id_pengguna) ON UPDATE RESTRICT ON DELETE RESTRICT,
                    FOREIGN KEY(id_pengiriman) REFERENCES tb_pengiriman(id_pengiriman) ON UPDATE RESTRICT ON DELETE RESTRICT,
                    FOREIGN KEY(id_status_barang) REFERENCES tb_status_barang(id_status_barang) ON UPDATE RESTRICT ON DELETE RESTRICT
                );",
                @"CREATE TABLE tb_pembatalan (
                    id_pembatalan INTEGER PRIMARY KEY AUTOINCREMENT,
                    id_panen INTEGER NOT NULL UNIQUE,
                    id_pembatal INTEGER NOT NULL,
                    alasan TEXT NOT NULL CHECK(length(trim(alasan)) > 0),
                    tgl_batal DATETIME NOT NULL,
                    FOREIGN KEY(id_panen) REFERENCES tb_panen(id_panen) ON UPDATE RESTRICT ON DELETE RESTRICT,
                    FOREIGN KEY(id_pembatal) REFERENCES tb_pengguna(id_pengguna) ON UPDATE RESTRICT ON DELETE RESTRICT
                );"
            };
            foreach (string sql in statements)
                using (var command = new SQLiteCommand(sql, connection, transaction)) command.ExecuteNonQuery();
        }

        private static void SeedRoles(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            string sql = "INSERT INTO tb_role(id_role,nama_role) VALUES (1,'Admin'),(2,'Gudang'),(3,'Supir');";
            using (var command = new SQLiteCommand(sql, connection, transaction)) command.ExecuteNonQuery();
        }

        private static void ImportUsers(SQLiteConnection connection, SQLiteTransaction transaction, DataTable users, DataTable credentials)
        {
            var usedUsernames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow row in users.Rows)
            {
                int id = IntValue(row, "id_pengguna", 0);
                if (id <= 0) throw new InvalidDataException("Data pengguna lama tidak memiliki id_pengguna yang valid.");
                string username = StringValue(row, "username", "user" + id).Trim();
                if (username.Length == 0) username = "user" + id;
                if (!usedUsernames.Add(username))
                {
                    string baseName = username + "_legacy_" + id;
                    username = baseName;
                    int suffix = 1;
                    while (!usedUsernames.Add(username)) username = baseName + "_" + suffix++;
                }
                int roleId = ResolveRole(row);
                string fullName = StringValue(row, "nama_lengkap", username).Trim();
                if (fullName.Length == 0) fullName = username;
                int active = IntValue(row, "is_aktif", 1) == 0 ? 0 : 1;
                using (var command = new SQLiteCommand(@"INSERT INTO tb_pengguna(id_pengguna,nama_lengkap,username,id_role,is_aktif)
VALUES(@id,@name,@username,@role,@active);", connection, transaction))
                {
                    command.Parameters.AddWithValue("@id", id);
                    command.Parameters.AddWithValue("@name", fullName);
                    command.Parameters.AddWithValue("@username", username);
                    command.Parameters.AddWithValue("@role", roleId);
                    command.Parameters.AddWithValue("@active", active);
                    command.ExecuteNonQuery();
                }

                DataRow credential = FindById(credentials, "id_pengguna", id);
                string hash = credential == null ? StringValue(row, "password_hash", "") : StringValue(credential, "password_hash", StringValue(credential, "hash", ""));
                string salt = credential == null ? "" : StringValue(credential, "salt", "");
                int iterations = credential == null ? 0 : IntValue(credential, "iterasi", 0);
                string changed = credential == null ? "" : StringValue(credential, "tgl_ubah", "");
                if (!string.IsNullOrWhiteSpace(hash))
                {
                    NormalizeLegacyCredential(ref hash, ref salt, ref iterations);
                    using (var command = new SQLiteCommand(@"INSERT INTO tb_kredensial(id_pengguna,password_hash,salt,iterasi,tgl_ubah)
VALUES(@id,@hash,@salt,@iterations,@changed);", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", id);
                        command.Parameters.AddWithValue("@hash", hash);
                        command.Parameters.AddWithValue("@salt", salt);
                        command.Parameters.AddWithValue("@iterations", iterations);
                        command.Parameters.AddWithValue("@changed", ParseDate(changed, DateTime.Now));
                        command.ExecuteNonQuery();
                    }
                }
            }

            // Kredensial tanpa akun tidak dapat dipertahankan sebagai entitas orphan; FK menjaga konsistensi.
            foreach (DataRow credential in credentials.Rows)
            {
                int id = IntValue(credential, "id_pengguna", 0);
                if (id > 0 && !UserExists(connection, transaction, id))
                    throw new InvalidDataException("Ditemukan kredensial tanpa pengguna (id_pengguna=" + id + "). Backup telah dibuat; migrasi dihentikan agar data tidak hilang.");
            }
        }

        private static void NormalizeLegacyCredential(ref string hash, ref string salt, ref int iterations)
        {
            if (hash.StartsWith("PBKDF2-SHA256$", StringComparison.Ordinal))
            {
                string[] parts = hash.Split('$');
                if (parts.Length == 4)
                {
                    iterations = int.Parse(parts[1], CultureInfo.InvariantCulture);
                    salt = parts[2];
                    hash = parts[3];
                }
            }
            else if (string.IsNullOrEmpty(salt) || iterations < 1000)
            {
                // Jika versi lama menyimpan password mentah, hash ulang tanpa mengubah nilai password.
                string newHash, newSalt;
                PasswordHasher.CreateCredentials(hash, out newHash, out newSalt, out iterations);
                hash = newHash;
                salt = newSalt;
            }
            if (string.IsNullOrEmpty(salt) || iterations < 1000)
                throw new InvalidDataException("Format kredensial lama tidak dapat dimigrasikan secara aman.");
        }

        private static void ImportFarmers(SQLiteConnection connection, SQLiteTransaction transaction, DataTable farmers)
        {
            foreach (DataRow row in farmers.Rows)
            {
                int id = IntValue(row, "id_petani", 0);
                if (id <= 0) continue;
                using (var command = new SQLiteCommand(@"INSERT INTO tb_petani(id_petani,nama_petani,desa,no_telepon,luas_lahan_hektar,is_aktif)
VALUES(@id,@name,@village,@phone,@area,@active);", connection, transaction))
                {
                    command.Parameters.AddWithValue("@id", id);
                    command.Parameters.AddWithValue("@name", NonEmpty(StringValue(row, "nama_petani", "Nama belum tercatat"), "Nama belum tercatat"));
                    command.Parameters.AddWithValue("@village", StringValue(row, "desa", ""));
                    command.Parameters.AddWithValue("@phone", StringValue(row, "no_telepon", ""));
                    command.Parameters.AddWithValue("@area", Math.Max(0, DoubleValue(row, "luas_lahan_hektar", 0)));
                    command.Parameters.AddWithValue("@active", IntValue(row, "is_aktif", 1) == 0 ? 0 : 1);
                    command.ExecuteNonQuery();
                }
            }
        }

        private static void ImportCommodities(SQLiteConnection connection, SQLiteTransaction transaction, DataTable commodities)
        {
            foreach (DataRow row in commodities.Rows)
            {
                int id = IntValue(row, "id_komoditas", 0);
                if (id <= 0) continue;
                int updater = IntValue(row, "id_pengubah_harga", 0);
                using (var command = new SQLiteCommand(@"INSERT INTO tb_komoditas(id_komoditas,nama_komoditas,harga_per_kg,tgl_update_harga,is_aktif,id_pengubah_harga)
VALUES(@id,@name,@price,@updated,@active,@updater);", connection, transaction))
                {
                    command.Parameters.AddWithValue("@id", id);
                    command.Parameters.AddWithValue("@name", NonEmpty(StringValue(row, "nama_komoditas", "Komoditas " + id), "Komoditas " + id));
                    command.Parameters.AddWithValue("@price", Math.Max(0, (int)Math.Round(DecimalValue(row, "harga_per_kg", 0), 0, MidpointRounding.AwayFromZero)));
                    command.Parameters.AddWithValue("@updated", DbValue(row, "tgl_update_harga"));
                    command.Parameters.AddWithValue("@active", IntValue(row, "is_aktif", 1) == 0 ? 0 : 1);
                    command.Parameters.AddWithValue("@updater", updater > 0 && UserExists(connection, transaction, updater) ? (object)updater : DBNull.Value);
                    command.ExecuteNonQuery();
                }
            }
        }

        private static void ImportQualities(SQLiteConnection connection, SQLiteTransaction transaction, DataTable qualities)
        {
            foreach (DataRow row in qualities.Rows)
            {
                int id = IntValue(row, "id_kualitas", 0);
                if (id <= 0) continue;
                string name = StringValue(row, "nama_kualitas", "Grade " + (char)('A' + Math.Min(id - 1, 25)));
                double penalty = DoubleValue(row, "persen_penalti", id == 2 ? 5 : id == 3 ? 10 : 0);
                if (id == 1) { name = "Grade A"; penalty = 0; }
                else if (id == 2) { name = "Grade B"; penalty = 5; }
                else if (id == 3) { name = "Grade C"; penalty = 10; }
                using (var command = new SQLiteCommand("INSERT INTO tb_kualitas(id_kualitas,nama_kualitas,persen_penalti) VALUES(@id,@name,@penalty);", connection, transaction))
                {
                    command.Parameters.AddWithValue("@id", id);
                    command.Parameters.AddWithValue("@name", name);
                    command.Parameters.AddWithValue("@penalty", Math.Max(0, Math.Min(100, penalty)));
                    command.ExecuteNonQuery();
                }
            }
        }

        private static void ImportStatuses(SQLiteConnection connection, SQLiteTransaction transaction, DataTable statuses)
        {
            foreach (DataRow row in statuses.Rows)
            {
                int id = IntValue(row, "id_status_barang", 0);
                if (id <= 0) continue;
                string name = StringValue(row, "nama_status", "Status " + id);
                if (id == 1) name = "Di Gudang";
                else if (id == 2) name = "Dikirim";
                else if (id == 3) name = "Batal";
                using (var command = new SQLiteCommand("INSERT INTO tb_status_barang(id_status_barang,nama_status) VALUES(@id,@name);", connection, transaction))
                {
                    command.Parameters.AddWithValue("@id", id);
                    command.Parameters.AddWithValue("@name", name);
                    command.ExecuteNonQuery();
                }
            }
        }

        private static void SeedReferenceValues(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            string sql = @"
INSERT OR IGNORE INTO tb_kualitas(id_kualitas,nama_kualitas,persen_penalti) VALUES
(1,'Grade A',0),(2,'Grade B',5),(3,'Grade C',10);
INSERT OR IGNORE INTO tb_status_barang(id_status_barang,nama_status) VALUES
(1,'Di Gudang'),(2,'Dikirim'),(3,'Batal');
UPDATE tb_kualitas SET nama_kualitas='Grade A', persen_penalti=0 WHERE id_kualitas=1;
UPDATE tb_kualitas SET nama_kualitas='Grade B', persen_penalti=5 WHERE id_kualitas=2;
UPDATE tb_kualitas SET nama_kualitas='Grade C', persen_penalti=10 WHERE id_kualitas=3;
UPDATE tb_status_barang SET nama_status='Di Gudang' WHERE id_status_barang=1;
UPDATE tb_status_barang SET nama_status='Dikirim' WHERE id_status_barang=2;
UPDATE tb_status_barang SET nama_status='Batal' WHERE id_status_barang=3;";
            using (var command = new SQLiteCommand(sql, connection, transaction)) command.ExecuteNonQuery();
        }

        private static Dictionary<int, int> ImportShipments(SQLiteConnection connection, SQLiteTransaction transaction, DataTable shipments, DataTable destinations)
        {
            var map = new Dictionary<int, int>();
            int adminId = FirstUserId(connection, transaction, 1);
            foreach (DataRow row in shipments.Rows)
            {
                int id = IntValue(row, "id_pengiriman", 0);
                if (id <= 0) continue;
                int creator = IntValue(row, "id_pembuat", IntValue(row, "id_sopir", adminId));
                if (!UserExists(connection, transaction, creator)) creator = adminId;
                string destination = StringValue(row, "tujuan", "");
                string address = StringValue(row, "alamat_tujuan", "");
                if (string.IsNullOrWhiteSpace(destination) || string.IsNullOrWhiteSpace(address))
                {
                    DataRow oldDestination = FindById(destinations, "id_tujuan", IntValue(row, "id_tujuan", 0));
                    destination = oldDestination == null ? MissingLegacyDestination : StringValue(oldDestination, "nama_tujuan", MissingLegacyDestination);
                    address = oldDestination == null ? MissingLegacyDestination : StringValue(oldDestination, "alamat_tujuan", MissingLegacyDestination);
                }
                string number = StringValue(row, "no_surat_jalan", "");
                if (string.IsNullOrWhiteSpace(number)) number = "SJ-LEGACY-" + id.ToString(CultureInfo.InvariantCulture);
                using (var command = new SQLiteCommand(@"INSERT INTO tb_pengiriman(id_pengiriman,no_surat_jalan,tgl_kirim,tujuan,alamat_tujuan,catatan,id_pembuat)
VALUES(@id,@number,@date,@destination,@address,@note,@creator);", connection, transaction))
                {
                    command.Parameters.AddWithValue("@id", id);
                    command.Parameters.AddWithValue("@number", number);
                    command.Parameters.AddWithValue("@date", ParseDate(StringValue(row, "tgl_kirim", ""), DateTime.Now));
                    command.Parameters.AddWithValue("@destination", NonEmpty(destination, MissingLegacyDestination));
                    command.Parameters.AddWithValue("@address", NonEmpty(address, MissingLegacyDestination));
                    command.Parameters.AddWithValue("@note", DbValue(row, "catatan"));
                    command.Parameters.AddWithValue("@creator", creator);
                    command.ExecuteNonQuery();
                }
                map[id] = id;
            }
            return map;
        }

        private static void ImportHarvests(SQLiteConnection connection, SQLiteTransaction transaction, DataTable harvests,
            Dictionary<int, int> legacyShipmentMap)
        {
            int adminId = FirstUserId(connection, transaction, 1);
            foreach (DataRow row in harvests.Rows)
            {
                int id = IntValue(row, "id_panen", 0);
                if (id <= 0) continue;
                int farmerId = IntValue(row, "id_petani", 0);
                int commodityId = IntValue(row, "id_komoditas", 0);
                int qualityId = IntValue(row, "id_kualitas", 1);
                int officerId = IntValue(row, "id_petugas", adminId);
                int statusId = IntValue(row, "id_status_barang", 1);
                int shipmentId = IntValue(row, "id_pengiriman", 0);
                if (shipmentId > 0 && legacyShipmentMap.ContainsKey(shipmentId)) shipmentId = legacyShipmentMap[shipmentId];
                else shipmentId = 0;

                if (statusId == 2 && shipmentId == 0)
                {
                    shipmentId = CreateLegacyShipment(connection, transaction, id, officerId, StringValue(row, "tgl_masuk", ""));
                }
                if (statusId < 1 || statusId > 3) statusId = 1;

                string number = StringValue(row, "no_transaksi", "");
                if (string.IsNullOrWhiteSpace(number)) number = "TRX-LEGACY-" + id.ToString(CultureInfo.InvariantCulture);
                using (var command = new SQLiteCommand(@"INSERT INTO tb_panen(id_panen,no_transaksi,tgl_masuk,id_petani,id_komoditas,id_kualitas,id_petugas,id_pengiriman,id_status_barang,berat_kg,harga_saat_transaksi,persen_penalti,total_uang)
VALUES(@id,@number,@date,@farmer,@commodity,@quality,@officer,@shipment,@status,@weight,@price,@penalty,@total);", connection, transaction))
                {
                    command.Parameters.AddWithValue("@id", id);
                    command.Parameters.AddWithValue("@number", number);
                    command.Parameters.AddWithValue("@date", ParseDate(StringValue(row, "tgl_masuk", ""), DateTime.Now));
                    command.Parameters.AddWithValue("@farmer", farmerId);
                    command.Parameters.AddWithValue("@commodity", commodityId);
                    command.Parameters.AddWithValue("@quality", qualityId);
                    command.Parameters.AddWithValue("@officer", UserExists(connection, transaction, officerId) ? officerId : adminId);
                    command.Parameters.AddWithValue("@shipment", shipmentId > 0 ? (object)shipmentId : DBNull.Value);
                    command.Parameters.AddWithValue("@status", statusId);
                    command.Parameters.AddWithValue("@weight", Math.Max(0.0001, DoubleValue(row, "berat_kg", 1)));
                    command.Parameters.AddWithValue("@price", Math.Max(0, (int)Math.Round(DecimalValue(row, "harga_saat_transaksi", 0), 0, MidpointRounding.AwayFromZero)));
                    command.Parameters.AddWithValue("@penalty", Math.Max(0, Math.Min(100, DoubleValue(row, "persen_penalti", 0))));
                    command.Parameters.AddWithValue("@total", Math.Max(0, (long)Math.Round(DecimalValue(row, "total_uang", 0), 0, MidpointRounding.AwayFromZero)));
                    command.ExecuteNonQuery();
                }
            }
        }

        private static int CreateLegacyShipment(SQLiteConnection connection, SQLiteTransaction transaction, int panenId, int creatorId, string dateText)
        {
            if (!UserExists(connection, transaction, creatorId)) creatorId = FirstUserId(connection, transaction, 1);
            string number = "SJ-LEGACY-PANEN-" + panenId.ToString(CultureInfo.InvariantCulture);
            using (var command = new SQLiteCommand(@"INSERT INTO tb_pengiriman(no_surat_jalan,tgl_kirim,tujuan,alamat_tujuan,catatan,id_pembuat)
VALUES(@number,@date,@destination,@address,@note,@creator); SELECT last_insert_rowid();", connection, transaction))
            {
                command.Parameters.AddWithValue("@number", number);
                command.Parameters.AddWithValue("@date", ParseDate(dateText, DateTime.Now));
                command.Parameters.AddWithValue("@destination", MissingLegacyDestination);
                command.Parameters.AddWithValue("@address", MissingLegacyDestination);
                command.Parameters.AddWithValue("@note", "Relasi surat jalan dibuat saat migrasi untuk mempertahankan status Dikirim. Detail tujuan lama tidak tersedia.");
                command.Parameters.AddWithValue("@creator", creatorId);
                return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static void ImportCancellations(SQLiteConnection connection, SQLiteTransaction transaction, DataTable cancellations, DataTable harvests)
        {
            var imported = new HashSet<int>();
            foreach (DataRow row in cancellations.Rows)
            {
                int id = IntValue(row, "id_pembatalan", 0);
                int panenId = IntValue(row, "id_panen", 0);
                int actorId = IntValue(row, "id_pembatal", 0);
                if (panenId <= 0 || actorId <= 0 || !HarvestExists(connection, transaction, panenId) || !UserExists(connection, transaction, actorId)) continue;
                using (var command = new SQLiteCommand(@"INSERT INTO tb_pembatalan(id_pembatalan,id_panen,id_pembatal,alasan,tgl_batal)
VALUES(@id,@harvest,@actor,@reason,@date);", connection, transaction))
                {
                    command.Parameters.AddWithValue("@id", id > 0 ? (object)id : DBNull.Value);
                    command.Parameters.AddWithValue("@harvest", panenId);
                    command.Parameters.AddWithValue("@actor", actorId);
                    command.Parameters.AddWithValue("@reason", NonEmpty(StringValue(row, "alasan", ""), MissingLegacyCancellationReason));
                    command.Parameters.AddWithValue("@date", ParseDate(StringValue(row, "tgl_batal", ""), DateTime.Now));
                    command.ExecuteNonQuery();
                }
                imported.Add(panenId);
            }

            // Versi lama tidak menyimpan audit pembatalan. Backfill eksplisit diberi keterangan bahwa detail historis tidak tersedia.
            foreach (DataRow row in harvests.Rows)
            {
                int panenId = IntValue(row, "id_panen", 0);
                if (panenId <= 0 || IntValue(row, "id_status_barang", 0) != 3 || imported.Contains(panenId)) continue;
                int actorId = IntValue(row, "id_petugas", FirstUserId(connection, transaction, 1));
                if (!UserExists(connection, transaction, actorId)) actorId = FirstUserId(connection, transaction, 1);
                using (var command = new SQLiteCommand(@"INSERT INTO tb_pembatalan(id_panen,id_pembatal,alasan,tgl_batal)
VALUES(@harvest,@actor,@reason,@date);", connection, transaction))
                {
                    command.Parameters.AddWithValue("@harvest", panenId);
                    command.Parameters.AddWithValue("@actor", actorId);
                    command.Parameters.AddWithValue("@reason", MissingLegacyCancellationReason);
                    command.Parameters.AddWithValue("@date", ParseDate(StringValue(row, "tgl_masuk", ""), DateTime.Now));
                    command.ExecuteNonQuery();
                }
            }
        }

        private static void SeedInitialAccountsIfEmpty(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            using (var command = new SQLiteCommand("SELECT COUNT(*) FROM tb_pengguna;", connection, transaction))
            {
                if (Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 0) return;
            }
            CreateInitialUser(connection, transaction, 1, "Administrator AGRIVA", "admin", 1);
            CreateInitialUser(connection, transaction, 2, "Petugas Gudang", "gudang", 2);
            CreateInitialUser(connection, transaction, 3, "Supir", "joko_supir", 3);
        }

        private static void CreateInitialUser(SQLiteConnection connection, SQLiteTransaction transaction, int id, string name, string username, int role)
        {
            using (var command = new SQLiteCommand("INSERT INTO tb_pengguna(id_pengguna,nama_lengkap,username,id_role,is_aktif) VALUES(@id,@name,@username,@role,1);", connection, transaction))
            {
                command.Parameters.AddWithValue("@id", id);
                command.Parameters.AddWithValue("@name", name);
                command.Parameters.AddWithValue("@username", username);
                command.Parameters.AddWithValue("@role", role);
                command.ExecuteNonQuery();
            }
            string hash, salt;
            int iterations;
            PasswordHasher.CreateCredentials("12345", out hash, out salt, out iterations);
            using (var command = new SQLiteCommand("INSERT INTO tb_kredensial(id_pengguna,password_hash,salt,iterasi,tgl_ubah) VALUES(@id,@hash,@salt,@iterations,@date);", connection, transaction))
            {
                command.Parameters.AddWithValue("@id", id);
                command.Parameters.AddWithValue("@hash", hash);
                command.Parameters.AddWithValue("@salt", salt);
                command.Parameters.AddWithValue("@iterations", iterations);
                command.Parameters.AddWithValue("@date", DateTime.Now);
                command.ExecuteNonQuery();
            }
        }

        private static int ResolveRole(DataRow row)
        {
            int idRole = IntValue(row, "id_role", 0);
            if (idRole >= 1 && idRole <= 3) return idRole;
            string role = StringValue(row, "peran", "").Trim();
            if (role.Equals("Admin", StringComparison.OrdinalIgnoreCase) || role.Equals("Ketua Koperasi", StringComparison.OrdinalIgnoreCase)) return 1;
            if (role.Equals("Gudang", StringComparison.OrdinalIgnoreCase) || role.Equals("Petugas Gudang", StringComparison.OrdinalIgnoreCase) || role.Equals("Inbound", StringComparison.OrdinalIgnoreCase)) return 2;
            if (role.Equals("Supir", StringComparison.OrdinalIgnoreCase) || role.Equals("Distributor", StringComparison.OrdinalIgnoreCase) || role.Equals("Outbound", StringComparison.OrdinalIgnoreCase)) return 3;
            throw new InvalidDataException("Role pengguna lama tidak dikenali: '" + role + "'. Migrasi dihentikan agar pemetaan role tidak salah.");
        }

        private static void VerifyFinalSchema(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            var requiredColumns = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "tb_role", new[] { "id_role", "nama_role" } },
                { "tb_kredensial", new[] { "id_pengguna", "password_hash", "salt", "iterasi", "tgl_ubah" } },
                { "tb_pengguna", new[] { "id_pengguna", "nama_lengkap", "username", "id_role", "is_aktif" } },
                { "tb_pembatalan", new[] { "id_pembatalan", "id_panen", "id_pembatal", "alasan", "tgl_batal" } },
                { "tb_pengiriman", new[] { "id_pengiriman", "no_surat_jalan", "tgl_kirim", "tujuan", "alamat_tujuan", "catatan", "id_pembuat" } },
                { "tb_panen", new[] { "id_panen", "no_transaksi", "tgl_masuk", "id_petani", "id_komoditas", "id_kualitas", "id_petugas", "id_pengiriman", "id_status_barang", "berat_kg", "harga_saat_transaksi", "persen_penalti", "total_uang" } },
                { "tb_petani", new[] { "id_petani", "nama_petani", "desa", "no_telepon", "luas_lahan_hektar", "is_aktif" } },
                { "tb_kualitas", new[] { "id_kualitas", "nama_kualitas", "persen_penalti" } },
                { "tb_status_barang", new[] { "id_status_barang", "nama_status" } },
                { "tb_komoditas", new[] { "id_komoditas", "nama_komoditas", "harga_per_kg", "tgl_update_harga", "is_aktif", "id_pengubah_harga" } }
            };

            using (var countCommand = transaction == null
                ? new SQLiteCommand("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name LIKE 'tb_%';", connection)
                : new SQLiteCommand("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name LIKE 'tb_%';", connection, transaction))
            {
                int tableCount = Convert.ToInt32(countCommand.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (tableCount != 10)
                    throw new InvalidDataException("Skema AGRIVA harus memiliki tepat 10 tabel tb_*. Ditemukan " + tableCount + ".");
            }

            foreach (KeyValuePair<string, string[]> table in requiredColumns)
            {
                if (!TableExists(connection, transaction, table.Key))
                    throw new InvalidDataException("Tabel wajib tidak ditemukan: " + table.Key + ". Database tidak sesuai skema AGRIVA v1.4.");

                var actualColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string pragma = "PRAGMA table_info([" + table.Key + "]);";
                using (var command = transaction == null
                    ? new SQLiteCommand(pragma, connection)
                    : new SQLiteCommand(pragma, connection, transaction))
                using (var reader = command.ExecuteReader())
                    while (reader.Read()) actualColumns.Add(Convert.ToString(reader["name"], CultureInfo.InvariantCulture));

                foreach (string requiredColumn in table.Value)
                    if (!actualColumns.Contains(requiredColumn))
                        throw new InvalidDataException("Kolom wajib " + table.Key + "." + requiredColumn + " tidak ditemukan. Migrasi/akses database dihentikan.");
            }

            if (TableExists(connection, transaction, "tb_status_bayar") || TableExists(connection, transaction, "tb_tujuan"))
                throw new InvalidDataException("Database masih memiliki tabel yang dihapus pada revisi PRD 1.4.");

            VerifyForeignKeyDefinition(connection, transaction, "tb_pengguna", "id_role", "tb_role", "id_role");
            VerifyForeignKeyDefinition(connection, transaction, "tb_kredensial", "id_pengguna", "tb_pengguna", "id_pengguna");
            VerifyForeignKeyDefinition(connection, transaction, "tb_komoditas", "id_pengubah_harga", "tb_pengguna", "id_pengguna");
            VerifyForeignKeyDefinition(connection, transaction, "tb_pengiriman", "id_pembuat", "tb_pengguna", "id_pengguna");
            VerifyForeignKeyDefinition(connection, transaction, "tb_panen", "id_petani", "tb_petani", "id_petani");
            VerifyForeignKeyDefinition(connection, transaction, "tb_panen", "id_komoditas", "tb_komoditas", "id_komoditas");
            VerifyForeignKeyDefinition(connection, transaction, "tb_panen", "id_kualitas", "tb_kualitas", "id_kualitas");
            VerifyForeignKeyDefinition(connection, transaction, "tb_panen", "id_petugas", "tb_pengguna", "id_pengguna");
            VerifyForeignKeyDefinition(connection, transaction, "tb_panen", "id_pengiriman", "tb_pengiriman", "id_pengiriman");
            VerifyForeignKeyDefinition(connection, transaction, "tb_panen", "id_status_barang", "tb_status_barang", "id_status_barang");
            VerifyForeignKeyDefinition(connection, transaction, "tb_pembatalan", "id_panen", "tb_panen", "id_panen");
            VerifyForeignKeyDefinition(connection, transaction, "tb_pembatalan", "id_pembatal", "tb_pengguna", "id_pengguna");
        }

        private static void VerifyReferenceData(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            // These IDs and labels are part of the application contract. In particular,
            // the user-approved A/B/C penalties must remain 0%, 5%, and 10%.
            VerifyReferenceRow(connection, transaction, "tb_role", "id_role", "nama_role", 1, "Admin");
            VerifyReferenceRow(connection, transaction, "tb_role", "id_role", "nama_role", 2, "Gudang");
            VerifyReferenceRow(connection, transaction, "tb_role", "id_role", "nama_role", 3, "Supir");
            VerifyReferenceRow(connection, transaction, "tb_status_barang", "id_status_barang", "nama_status", 1, "Di Gudang");
            VerifyReferenceRow(connection, transaction, "tb_status_barang", "id_status_barang", "nama_status", 2, "Dikirim");
            VerifyReferenceRow(connection, transaction, "tb_status_barang", "id_status_barang", "nama_status", 3, "Batal");

            VerifyQuality(connection, transaction, 1, "Grade A", 0d);
            VerifyQuality(connection, transaction, 2, "Grade B", 5d);
            VerifyQuality(connection, transaction, 3, "Grade C", 10d);

            if (CountRows(connection, transaction, "tb_role") != 3 ||
                CountRows(connection, transaction, "tb_status_barang") != 3 ||
                CountRows(connection, transaction, "tb_kualitas") != 3)
                throw new InvalidDataException("Data referensi AGRIVA harus berisi tepat tiga role, tiga status, dan tiga grade kualitas.");
        }

        private static void VerifyReferenceRow(SQLiteConnection connection, SQLiteTransaction transaction,
            string table, string idColumn, string nameColumn, int id, string expectedName)
        {
            string sql = "SELECT " + nameColumn + " FROM " + table + " WHERE " + idColumn + "=@id;";
            using (var command = transaction == null
                ? new SQLiteCommand(sql, connection)
                : new SQLiteCommand(sql, connection, transaction))
            {
                command.Parameters.AddWithValue("@id", id);
                object value = command.ExecuteScalar();
                if (value == null || value == DBNull.Value ||
                    !string.Equals(Convert.ToString(value, CultureInfo.InvariantCulture), expectedName, StringComparison.Ordinal))
                    throw new InvalidDataException("Nilai referensi " + table + " dengan ID " + id + " harus bernama '" + expectedName + "'.");
            }
        }

        private static void VerifyQuality(SQLiteConnection connection, SQLiteTransaction transaction,
            int id, string expectedName, double expectedPenalty)
        {
            using (var command = transaction == null
                ? new SQLiteCommand("SELECT nama_kualitas,persen_penalti FROM tb_kualitas WHERE id_kualitas=@id;", connection)
                : new SQLiteCommand("SELECT nama_kualitas,persen_penalti FROM tb_kualitas WHERE id_kualitas=@id;", connection, transaction))
            {
                command.Parameters.AddWithValue("@id", id);
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read() || !string.Equals(Convert.ToString(reader["nama_kualitas"], CultureInfo.InvariantCulture), expectedName, StringComparison.Ordinal) ||
                        Math.Abs(Convert.ToDouble(reader["persen_penalti"], CultureInfo.InvariantCulture) - expectedPenalty) > 0.000001d)
                        throw new InvalidDataException("Konfigurasi penalti kualitas " + expectedName + " harus tetap " + expectedPenalty.ToString(CultureInfo.InvariantCulture) + "%.");
                }
            }
        }

        private static int CountRows(SQLiteConnection connection, SQLiteTransaction transaction, string table)
        {
            using (var command = transaction == null
                ? new SQLiteCommand("SELECT COUNT(*) FROM " + table + ";", connection)
                : new SQLiteCommand("SELECT COUNT(*) FROM " + table + ";", connection, transaction))
                return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        private static void VerifyForeignKeyEnforcement(SQLiteConnection connection)
        {
            using (var command = new SQLiteCommand("PRAGMA foreign_keys;", connection))
            {
                if (Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
                    throw new InvalidDataException("PRAGMA foreign_keys tidak aktif pada koneksi database.");
            }
        }

        private static void VerifyForeignKeyDefinition(SQLiteConnection connection, SQLiteTransaction transaction,
            string childTable, string childColumn, string parentTable, string parentColumn)
        {
            string pragma = "PRAGMA foreign_key_list([" + childTable + "]);";
            using (var command = transaction == null
                ? new SQLiteCommand(pragma, connection)
                : new SQLiteCommand(pragma, connection, transaction))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (string.Equals(Convert.ToString(reader["from"], CultureInfo.InvariantCulture), childColumn, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(Convert.ToString(reader["table"], CultureInfo.InvariantCulture), parentTable, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(Convert.ToString(reader["to"], CultureInfo.InvariantCulture), parentColumn, StringComparison.OrdinalIgnoreCase))
                        return;
                }
            }
            throw new InvalidDataException("Foreign key " + childTable + "." + childColumn + " -> " + parentTable + "." + parentColumn + " tidak ditemukan.");
        }

        private static void VerifyForeignKeys(SQLiteConnection connection, SQLiteTransaction transaction)
        {
            using (var command = transaction == null
                ? new SQLiteCommand("PRAGMA foreign_key_check;", connection)
                : new SQLiteCommand("PRAGMA foreign_key_check;", connection, transaction))
            using (var reader = command.ExecuteReader())
            {
                if (reader.Read())
                {
                    string table = Convert.ToString(reader[0], CultureInfo.InvariantCulture);
                    string rowId = reader[1] == DBNull.Value ? "tanpa rowid" : Convert.ToString(reader[1], CultureInfo.InvariantCulture);
                    string parent = Convert.ToString(reader[2], CultureInfo.InvariantCulture);
                    throw new InvalidDataException("Database memiliki relasi foreign key tidak valid pada tabel " + table + " (row " + rowId + ", parent " + parent + ").");
                }
            }
        }

        private static bool UserExists(SQLiteConnection connection, SQLiteTransaction transaction, int id)
        {
            using (var command = new SQLiteCommand("SELECT COUNT(*) FROM tb_pengguna WHERE id_pengguna=@id;", connection, transaction))
            {
                command.Parameters.AddWithValue("@id", id);
                return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
            }
        }

        private static bool HarvestExists(SQLiteConnection connection, SQLiteTransaction transaction, int id)
        {
            using (var command = new SQLiteCommand("SELECT COUNT(*) FROM tb_panen WHERE id_panen=@id;", connection, transaction))
            {
                command.Parameters.AddWithValue("@id", id);
                return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
            }
        }

        private static int FirstUserId(SQLiteConnection connection, SQLiteTransaction transaction, int preferredRole)
        {
            using (var command = new SQLiteCommand("SELECT id_pengguna FROM tb_pengguna WHERE id_role=@role ORDER BY id_pengguna LIMIT 1;", connection, transaction))
            {
                command.Parameters.AddWithValue("@role", preferredRole);
                object result = command.ExecuteScalar();
                if (result != null && result != DBNull.Value) return Convert.ToInt32(result, CultureInfo.InvariantCulture);
            }
            using (var command = new SQLiteCommand("SELECT id_pengguna FROM tb_pengguna ORDER BY id_pengguna LIMIT 1;", connection, transaction))
            {
                object result = command.ExecuteScalar();
                if (result == null || result == DBNull.Value) throw new InvalidDataException("Database tidak memiliki akun pengguna untuk pemilik relasi.");
                return Convert.ToInt32(result, CultureInfo.InvariantCulture);
            }
        }

        private static DataRow FindById(DataTable table, string column, int id)
        {
            if (id <= 0 || !HasColumn(table, column)) return null;
            foreach (DataRow row in table.Rows)
                if (IntValue(row, column, 0) == id) return row;
            return null;
        }

        private static bool HasColumn(DataTable table, string column)
        {
            return table != null && table.Columns.Contains(column);
        }

        private static object DbValue(DataRow row, string column)
        {
            if (row == null || !HasColumn(row.Table, column) || row[column] == DBNull.Value) return DBNull.Value;
            return row[column];
        }

        private static string StringValue(DataRow row, string column, string fallback)
        {
            object value = DbValue(row, column);
            return value == DBNull.Value ? fallback : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static int IntValue(DataRow row, string column, int fallback)
        {
            object value = DbValue(row, column);
            int result;
            return value != DBNull.Value && int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out result) ? result : fallback;
        }

        private static double DoubleValue(DataRow row, string column, double fallback)
        {
            object value = DbValue(row, column);
            double result;
            return value != DBNull.Value && double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : fallback;
        }

        private static decimal DecimalValue(DataRow row, string column, decimal fallback)
        {
            object value = DbValue(row, column);
            decimal result;
            return value != DBNull.Value && decimal.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : fallback;
        }

        private static DateTime ParseDate(string value, DateTime fallback)
        {
            DateTime result;
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out result) ? result : fallback;
        }

        private static string NonEmpty(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }
    }
}
