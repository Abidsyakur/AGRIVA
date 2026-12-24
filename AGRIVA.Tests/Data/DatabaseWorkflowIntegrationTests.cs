using System;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using AGRIVA;
using AGRIVA.Controllers;
using AGRIVA.Data;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Tests.Data
{
    [TestClass]
    [DoNotParallelize]
    public class DatabaseWorkflowIntegrationTests
    {
        private string originalPath;
        private string testDirectory;
        private string databasePath;
        private readonly PanenRepository panenRepository = new PanenRepository();
        private PanenService panenService;

        [TestInitialize]
        public void Initialize()
        {
            originalPath = Koneksi.DatabasePath;
            testDirectory = Path.Combine(Path.GetTempPath(), "AGRIVA.Tests." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDirectory);
            databasePath = Path.Combine(testDirectory, "agriva-tests.db");
            Koneksi.SetDatabasePath(databasePath);
            Koneksi.InitializeDatabase();
            SeedMasterData();
            panenService = new PanenService(panenRepository);
        }

        [TestCleanup]
        public void Cleanup()
        {
            SesiPengguna.Akhiri();
            Koneksi.SetDatabasePath(originalPath);
            if (Directory.Exists(testDirectory))
            {
                try { Directory.Delete(testDirectory, true); }
                catch { /* File handle cleanup is left to the test runner on failure. */ }
            }
        }

        [TestMethod]
        public void Database_ContainsExactlyTenFinalTablesAndExpectedColumns()
        {
            using (var connection = Open())
            {
                Assert.AreEqual(1, Convert.ToInt32(Scalar(connection, "PRAGMA foreign_keys;")));
                Assert.AreEqual(10, Convert.ToInt32(Scalar(connection,
                    "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name LIKE 'tb_%';")));
                Assert.AreEqual(0, Convert.ToInt32(Scalar(connection,
                    "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('tb_status_bayar','tb_tujuan');")));
                Assert.AreEqual(1, ColumnExists(connection, "tb_panen", "id_pengiriman"));
                Assert.AreEqual(1, ColumnExists(connection, "tb_pengiriman", "id_pembuat"));
                Assert.AreEqual(1, ColumnExists(connection, "tb_pengiriman", "tujuan"));
                Assert.AreEqual(1, ColumnExists(connection, "tb_pengiriman", "alamat_tujuan"));
                Assert.AreEqual(1, ColumnExists(connection, "tb_komoditas", "id_pengubah_harga"));
                Assert.AreEqual(0, ColumnExists(connection, "tb_panen", "id_status_bayar"));
                Assert.AreEqual(0, ColumnExists(connection, "tb_pengiriman", "id_sopir"));
                Assert.AreEqual(0d, GetPenalty(connection, 1), 0.0001);
                Assert.AreEqual(5d, GetPenalty(connection, 2), 0.0001);
                Assert.AreEqual(10d, GetPenalty(connection, 3), 0.0001);
            }
        }

        [TestMethod]
        public void PanenReceipt_UsesStoredPricePenaltyAndTotalSnapshot()
        {
            int panenId = CreatePanen(User(2));
            using (var connection = Open())
            using (var command = new SQLiteCommand("UPDATE tb_komoditas SET harga_per_kg=9999 WHERE id_komoditas=1;", connection))
                command.ExecuteNonQuery();

            NotaPanen nota = panenService.GetReceipt(panenId, User(2));
            Assert.AreEqual(panenId, nota.IdPanen);
            Assert.AreEqual(100m, nota.HargaSaatTransaksi);
            Assert.AreEqual(0m, nota.PersenPenalti);
            Assert.AreEqual(100m, nota.TotalUang);
            Assert.AreEqual("Petani Uji", nota.NamaPetani);
            Assert.AreEqual("Komoditas Uji", nota.NamaKomoditas);
        }

        [TestMethod]
        public void PanenReceipt_IsRestrictedToAdminAndGudang()
        {
            int panenId = CreatePanen(User(2));
            Assert.ThrowsException<UnauthorizedAccessException>(() => panenService.GetReceipt(panenId, User(3)));
        }

        [TestMethod]
        public void BackupService_CreatesConsistentSQLiteOnlineBackup()
        {
            string backupPath = Path.Combine(testDirectory, "agriva-backup.db");
            new BackupService().BackupDatabase(databasePath, backupPath, User(1));
            Assert.IsTrue(File.Exists(backupPath));

            var builder = new SQLiteConnectionStringBuilder { DataSource = backupPath, Version = 3, ForeignKeys = true };
            using (var connection = new SQLiteConnection(builder.ConnectionString))
            {
                connection.Open();
                using (var command = new SQLiteCommand("PRAGMA integrity_check;", connection))
                    Assert.AreEqual("ok", Convert.ToString(command.ExecuteScalar()));
                using (var command = new SQLiteCommand("PRAGMA foreign_key_check;", connection))
                using (var reader = command.ExecuteReader())
                    Assert.IsFalse(reader.Read(), "Backup must not contain foreign-key violations.");
                Assert.AreEqual(10, Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name LIKE 'tb_%';")));
            }
        }

        [TestMethod]
        public void BackupService_RejectsNonDatabaseExtension()
        {
            string invalidPath = Path.Combine(testDirectory, "backup.csv");
            Assert.ThrowsException<ArgumentException>(() =>
                new BackupService().BackupDatabase(databasePath, invalidPath, User(1)));
            Assert.IsFalse(File.Exists(invalidPath));
        }

        [TestMethod]
        public void BackupService_DeniesNonAdminBeforeCreatingFile()
        {
            string backupPath = Path.Combine(testDirectory, "unauthorized-backup.db");
            Assert.ThrowsException<UnauthorizedAccessException>(() =>
                new BackupService().BackupDatabase(databasePath, backupPath, User(2)));
            Assert.IsFalse(File.Exists(backupPath));
        }

        [TestMethod]
        public void LaporanRepository_AppliesDateAndStatusFiltersInSql()
        {
            Pengguna admin = User(1);
            int early = CreatePanen(admin);
            int inRange = CreatePanen(admin);
            int late = CreatePanen(admin);
            panenService.Cancel(inRange, "Pembatalan uji laporan", admin);
            panenService.Cancel(late, "Pembatalan uji laporan", admin);

            using (var connection = Open())
            {
                using (var command = new SQLiteCommand("UPDATE tb_panen SET tgl_masuk=@date WHERE id_panen=@id;", connection))
                {
                    command.Parameters.AddWithValue("@date", new DateTime(2026, 12, 1, 10, 0, 0));
                    command.Parameters.AddWithValue("@id", early);
                    command.ExecuteNonQuery();
                }
                using (var command = new SQLiteCommand("UPDATE tb_panen SET tgl_masuk=@date WHERE id_panen=@id;", connection))
                {
                    command.Parameters.AddWithValue("@date", new DateTime(2026, 12, 15, 10, 0, 0));
                    command.Parameters.AddWithValue("@id", inRange);
                    command.ExecuteNonQuery();
                }
                using (var command = new SQLiteCommand("UPDATE tb_panen SET tgl_masuk=@date WHERE id_panen=@id;", connection))
                {
                    command.Parameters.AddWithValue("@date", new DateTime(2027, 1, 1, 10, 0, 0));
                    command.Parameters.AddWithValue("@id", late);
                    command.ExecuteNonQuery();
                }
            }

            DataTable filtered = new LaporanService(panenRepository).Get(User(1),
                new DateTime(2026, 12, 1), new DateTime(2026, 12, 31), 3);

            Assert.AreEqual(1, filtered.Rows.Count);
            Assert.AreEqual(inRange, Convert.ToInt32(filtered.Rows[0]["id_panen"]));
            Assert.AreEqual(3, Convert.ToInt32(filtered.Rows[0]["id_status_barang"]));
        }

        [TestMethod]
        public void LaporanRepository_ReturnsEarliestTransactionDateForInitialFilter()
        {
            int first = CreatePanen(User(1));
            int second = CreatePanen(User(1));
            using (var connection = Open())
            using (var command = new SQLiteCommand("UPDATE tb_panen SET tgl_masuk=@date WHERE id_panen=@id;", connection))
            {
                command.Parameters.AddWithValue("@date", new DateTime(2025, 2, 5, 9, 15, 0));
                command.Parameters.AddWithValue("@id", first);
                command.ExecuteNonQuery();
                command.Parameters["@date"].Value = new DateTime(2025, 3, 10, 11, 30, 0);
                command.Parameters["@id"].Value = second;
                command.ExecuteNonQuery();
            }

            DateTime? earliest = new LaporanService(panenRepository).GetEarliestTransactionDate(User(1));
            Assert.IsTrue(earliest.HasValue);
            Assert.AreEqual(new DateTime(2025, 2, 5), earliest.Value);
        }

        [TestMethod]
        public void SavePanen_FuturePriceTimestampStillRequiresDailyConfirmation()
        {
            using (var connection = Open())
            using (var command = new SQLiteCommand("UPDATE tb_komoditas SET tgl_update_harga=@date WHERE id_komoditas=1;", connection))
            {
                command.Parameters.AddWithValue("@date", DateTime.Today.AddDays(1).AddHours(8));
                command.ExecuteNonQuery();
            }

            var panen = new Panen
            {
                IdPetani = 1, IdKomoditas = 1, IdKualitas = 1, BeratKg = 1,
                HargaSaatTransaksi = 100, PersenPenalti = 0, TotalUang = 100
            };
            HargaBasiException exception = Assert.ThrowsException<HargaBasiException>(
                () => panenService.Save(panen, User(2), false));

            Assert.IsFalse(exception.HargaBerubah);
            Assert.IsTrue(exception.BelumDiperbaruiHariIni);
            Assert.AreEqual(0, Count("tb_panen"));
        }

        [TestMethod]
        public void Database_EnforcesForeignKeysOnEveryNewConnection()
        {
            using (var connection = Open())
            {
                Assert.AreEqual(1, Convert.ToInt32(Scalar(connection, "PRAGMA foreign_keys;")));
                using (var command = new SQLiteCommand(@"INSERT INTO tb_panen(no_transaksi,tgl_masuk,id_petani,id_komoditas,id_kualitas,id_petugas,id_status_barang,berat_kg,harga_saat_transaksi,persen_penalti,total_uang)
VALUES('BAD-FK',@date,999,1,1,1,1,1,100,0,100);", connection))
                {
                    command.Parameters.AddWithValue("@date", DateTime.Now);
                    Assert.ThrowsException<SQLiteException>(() => command.ExecuteNonQuery());
                }
            }
        }

        [TestMethod]
        public void Login_MapsJokoSupirToSupirRole_NotAdmin()
        {
            Pengguna pengguna = new LoginController().Masuk("joko_supir", "12345");
            Assert.IsNotNull(pengguna);
            Assert.AreEqual(3, pengguna.IdPengguna);
            Assert.AreEqual(3, pengguna.IdRole);
            Assert.AreEqual("Supir", pengguna.Peran);
        }


        [TestMethod]
        public void Login_PreservesLeadingAndTrailingPasswordSpaces()
        {
            const string passwordWithSpaces = "  kata-sandi-uji  ";
            string hash, salt;
            int iterations;
            PasswordHasher.CreateCredentials(passwordWithSpaces, out hash, out salt, out iterations);
            using (var connection = Open())
            using (var command = new SQLiteCommand(@"UPDATE tb_kredensial
SET password_hash=@hash,salt=@salt,iterasi=@iterations,tgl_ubah=@changed WHERE id_pengguna=2;", connection))
            {
                command.Parameters.AddWithValue("@hash", hash);
                command.Parameters.AddWithValue("@salt", salt);
                command.Parameters.AddWithValue("@iterations", iterations);
                command.Parameters.AddWithValue("@changed", DateTime.Now);
                Assert.AreEqual(1, command.ExecuteNonQuery());
            }

            Pengguna loggedIn = new LoginController().Masuk("gudang", passwordWithSpaces);
            Assert.IsNotNull(loggedIn);
            Assert.AreEqual(2, loggedIn.IdRole);
            Assert.IsNull(new LoginController().Masuk("gudang", "kata-sandi-uji"));
        }

        [TestMethod]
        public void ManifestAuthorization_UsesTheSuppliedUserInsteadOfAStaleSession()
        {
            // Simulate an Admin object left in a shared/static session while the
            // current form is operating for the authenticated Supir account.
            SesiPengguna.SaatIni = User(1);
            var controller = new PanenController(panenRepository);

            var manifest = controller.AmbilDataMuatan(User(3));

            Assert.IsNotNull(manifest);
        }

        [TestMethod]
        public void ChangeOwnPassword_UpdatesSeparatedCredentialWithoutChangingUserId()
        {
            SesiPengguna.SaatIni = User(2);
            new PenggunaController().GantiPasswordSendiri("12345", "password-baru");

            Assert.IsNotNull(new LoginController().Masuk("gudang", "password-baru"));
            Assert.IsNull(new LoginController().Masuk("gudang", "12345"));
            Assert.AreEqual(3, Count("tb_pengguna"));
            Assert.AreEqual(3, Count("tb_kredensial"));
        }

        [TestMethod]
        public void SavePanen_GeneratesDailyNumberAndPersistsPriceSnapshot()
        {
            Pengguna gudang = User(2);
            var panen = new Panen
            {
                IdPetani = 1,
                IdKomoditas = 1,
                IdKualitas = 2,
                BeratKg = 2.5,
                HargaSaatTransaksi = 100,
                PersenPenalti = 5,
                TotalUang = 1
            };
            panenService.Save(panen, gudang, false);

            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT no_transaksi,harga_saat_transaksi,persen_penalti,total_uang,id_petugas,id_status_barang FROM tb_panen WHERE no_transaksi=@number;", connection))
            {
                command.Parameters.AddWithValue("@number", panen.NoTransaksi);
                using (var reader = command.ExecuteReader())
                {
                    Assert.IsTrue(reader.Read());
                    string number = Convert.ToString(reader["no_transaksi"]);
                    Assert.IsTrue(number.StartsWith("TRX-" + DateTime.Now.ToString("yyMMdd", CultureInfo.InvariantCulture) + "-", StringComparison.Ordinal));
                    Assert.AreEqual(100, Convert.ToInt32(reader["harga_saat_transaksi"]));
                    Assert.AreEqual(5d, Convert.ToDouble(reader["persen_penalti"]), 0.0001);
                    Assert.AreEqual(238L, Convert.ToInt64(reader["total_uang"]));
                    Assert.AreEqual(2, Convert.ToInt32(reader["id_petugas"]));
                    Assert.AreEqual(1, Convert.ToInt32(reader["id_status_barang"]));
                }
            }
        }

        [TestMethod]
        public void SavePanen_RejectsStaleDisplayedPriceUntilUserConfirmsCurrentSnapshot()
        {
            var panen = new Panen
            {
                IdPetani = 1, IdKomoditas = 1, IdKualitas = 1, BeratKg = 1,
                HargaSaatTransaksi = 90, PersenPenalti = 0, TotalUang = 90
            };
            HargaBasiException exception = Assert.ThrowsException<HargaBasiException>(
                () => panenService.Save(panen, User(2), false));
            Assert.IsTrue(exception.HargaBerubah);
            Assert.AreEqual(100d, exception.PanenDihitungUlang.HargaSaatTransaksi);
            panenService.Save(exception.PanenDihitungUlang, User(2), true);
            Assert.AreEqual(1, Count("tb_panen"));
        }

        [TestMethod]
        public void CancelPanen_WritesActorReasonAndTimeAndUpdatesStatus()
        {
            int panenId = CreatePanen(User(2));
            panenService.Cancel(panenId, "Salah input berat", User(2));

            using (var connection = Open())
            using (var command = new SQLiteCommand(@"SELECT p.id_status_barang,c.id_pembatal,c.alasan,c.tgl_batal
FROM tb_panen p JOIN tb_pembatalan c ON c.id_panen=p.id_panen WHERE p.id_panen=@id;", connection))
            {
                command.Parameters.AddWithValue("@id", panenId);
                using (var reader = command.ExecuteReader())
                {
                    Assert.IsTrue(reader.Read());
                    Assert.AreEqual(3, Convert.ToInt32(reader["id_status_barang"]));
                    Assert.AreEqual(2, Convert.ToInt32(reader["id_pembatal"]));
                    Assert.AreEqual("Salah input berat", Convert.ToString(reader["alasan"]));
                    Assert.IsFalse(string.IsNullOrWhiteSpace(Convert.ToString(reader["tgl_batal"])));
                }
            }
        }

        [TestMethod]
        public void CancelPanen_RequiresReasonAndRejectsShippedTransaction()
        {
            int withoutReason = CreatePanen(User(1));
            Assert.ThrowsException<ArgumentException>(() => panenService.Cancel(withoutReason, "  ", User(1)));
            Assert.AreEqual(1, GetHarvestStatus(withoutReason));

            int shipped = CreatePanen(User(2));
            panenService.CreateShipment(new[] { shipped }, "Pabrik", "Alamat", null, User(3));
            Assert.ThrowsException<InvalidOperationException>(() => panenService.Cancel(shipped, "Alasan", User(1)));
            Assert.AreEqual(2, GetHarvestStatus(shipped));
            Assert.AreEqual(0, Count("tb_pembatalan"));
        }

        [TestMethod]
        public void CancelPanen_GudangCannotCancelAnotherUsersTransaction()
        {
            int panenId = CreatePanen(User(1));
            Assert.ThrowsException<UnauthorizedAccessException>(
                () => panenService.Cancel(panenId, "Alasan", User(2)));
            Assert.AreEqual(1, GetHarvestStatus(panenId));
        }

        [TestMethod]
        public void CancelPanen_GudangCannotCancelPreviousDayTransaction()
        {
            int panenId = CreatePanen(User(2));
            using (var connection = Open())
            using (var command = new SQLiteCommand("UPDATE tb_panen SET tgl_masuk=@date WHERE id_panen=@id;", connection))
            {
                command.Parameters.AddWithValue("@date", DateTime.Today.AddDays(-1));
                command.Parameters.AddWithValue("@id", panenId);
                command.ExecuteNonQuery();
            }
            Assert.ThrowsException<UnauthorizedAccessException>(
                () => panenService.Cancel(panenId, "Alasan", User(2)));
            Assert.AreEqual(1, GetHarvestStatus(panenId));
        }

        [TestMethod]
        public void CancelPanen_RollsBackStatusWhenAuditInsertFails()
        {
            int panenId = CreatePanen(User(1));
            using (var connection = Open())
            using (var command = new SQLiteCommand(@"CREATE TRIGGER fail_cancel_audit BEFORE INSERT ON tb_pembatalan
BEGIN SELECT RAISE(ABORT,'simulated audit failure'); END;", connection))
                command.ExecuteNonQuery();

            Assert.ThrowsException<SQLiteException>(() => panenService.Cancel(panenId, "Alasan", User(1)));
            Assert.AreEqual(1, GetHarvestStatus(panenId));
            Assert.AreEqual(0, Count("tb_pembatalan"));
        }

        [TestMethod]
        public void GetMuatan_RejectsGudangRole()
        {
            Assert.ThrowsException<UnauthorizedAccessException>(() => panenService.GetMuatan(User(2)));
        }

        [TestMethod]
        public void CreateShipment_CreatesUniqueWaybillAndUpdatesEverySelectedHarvest()
        {
            int first = CreatePanen(User(2));
            int second = CreatePanen(User(2));
            Pengiriman shipment = panenService.CreateShipment(new[] { first, second },
                "Pabrik Sejahtera", "Jl. Industri No. 8", "Pengiriman pagi", User(3));

            Assert.IsTrue(shipment.NoSuratJalan.StartsWith("SJ-" + DateTime.Now.ToString("yyMMdd", CultureInfo.InvariantCulture) + "-", StringComparison.Ordinal));
            Assert.AreEqual(1, Count("tb_pengiriman"));
            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT COUNT(*) FROM tb_panen WHERE id_pengiriman=@shipment AND id_status_barang=2;", connection))
            {
                command.Parameters.AddWithValue("@shipment", shipment.IdPengiriman);
                Assert.AreEqual(2, Convert.ToInt32(command.ExecuteScalar()));
            }
            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT id_pembuat,tujuan,alamat_tujuan,catatan FROM tb_pengiriman WHERE id_pengiriman=@id;", connection))
            {
                command.Parameters.AddWithValue("@id", shipment.IdPengiriman);
                using (var reader = command.ExecuteReader())
                {
                    Assert.IsTrue(reader.Read());
                    Assert.AreEqual(3, Convert.ToInt32(reader["id_pembuat"]));
                    Assert.AreEqual("Pabrik Sejahtera", Convert.ToString(reader["tujuan"]));
                    Assert.AreEqual("Jl. Industri No. 8", Convert.ToString(reader["alamat_tujuan"]));
                    Assert.AreEqual("Pengiriman pagi", Convert.ToString(reader["catatan"]));
                }
            }
        }

        [TestMethod]
        public void CreateShipment_RollsBackShipmentAndEarlierUpdatesWhenAnyHarvestIsInvalid()
        {
            int valid = CreatePanen(User(2));
            Assert.ThrowsException<InvalidOperationException>(() => panenService.CreateShipment(
                new[] { valid, 999999 }, "Pabrik", "Alamat", null, User(3)));
            Assert.AreEqual(0, Count("tb_pengiriman"));
            Assert.AreEqual(1, GetHarvestStatus(valid));
            Assert.AreEqual(0, GetShipmentId(valid));
        }

        [TestMethod]
        public void CreateShipment_RejectsUserWithoutPermission()
        {
            int panenId = CreatePanen(User(2));
            Assert.ThrowsException<UnauthorizedAccessException>(() => panenService.CreateShipment(
                new[] { panenId }, "Pabrik", "Alamat", null, User(2)));
            Assert.AreEqual(0, Count("tb_pengiriman"));
            Assert.AreEqual(1, GetHarvestStatus(panenId));
        }


        [TestMethod]
        public void SaveCommodity_ChangingNameOnly_DoesNotRefreshPriceAuditMetadata()
        {
            DateTime historicUpdate = DateTime.Today.AddDays(-3).AddHours(8).AddMinutes(25);
            using (var connection = Open())
            using (var command = new SQLiteCommand("UPDATE tb_komoditas SET tgl_update_harga=@date,id_pengubah_harga=1 WHERE id_komoditas=1;", connection))
            {
                command.Parameters.AddWithValue("@date", historicUpdate);
                command.ExecuteNonQuery();
            }

            new KomoditasRepository().Save(new Komoditas
            {
                IdKomoditas = 1,
                NamaKomoditas = "Jagung Premium",
                HargaPerKg = 100,
                IsAktif = 1
            }, 2);

            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT tgl_update_harga,id_pengubah_harga FROM tb_komoditas WHERE id_komoditas=1;", connection))
            using (var reader = command.ExecuteReader())
            {
                Assert.IsTrue(reader.Read());
                Assert.AreEqual(historicUpdate, Convert.ToDateTime(reader["tgl_update_harga"], CultureInfo.InvariantCulture));
                Assert.AreEqual(1, Convert.ToInt32(reader["id_pengubah_harga"]));
            }
        }

        [TestMethod]
        public void SaveCommodity_ChangingPrice_UpdatesPriceTimestampAndActor()
        {
            DateTime historicUpdate = DateTime.Today.AddDays(-3).AddHours(8).AddMinutes(25);
            using (var connection = Open())
            using (var command = new SQLiteCommand("UPDATE tb_komoditas SET tgl_update_harga=@date,id_pengubah_harga=1 WHERE id_komoditas=1;", connection))
            {
                command.Parameters.AddWithValue("@date", historicUpdate);
                command.ExecuteNonQuery();
            }

            DateTime beforeSave = DateTime.Now.AddSeconds(-2);
            new KomoditasRepository().Save(new Komoditas
            {
                IdKomoditas = 1,
                NamaKomoditas = "Jagung",
                HargaPerKg = 125,
                IsAktif = 1
            }, 2);

            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT tgl_update_harga,id_pengubah_harga FROM tb_komoditas WHERE id_komoditas=1;", connection))
            using (var reader = command.ExecuteReader())
            {
                Assert.IsTrue(reader.Read());
                DateTime updated = Convert.ToDateTime(reader["tgl_update_harga"], CultureInfo.InvariantCulture);
                Assert.IsTrue(updated >= beforeSave, "Price audit timestamp should record the current edit time.");
                Assert.AreEqual(2, Convert.ToInt32(reader["id_pengubah_harga"]));
            }
        }

        [TestMethod]
        public void InitializeDatabase_WhenMigrationFindsOrphanForeignKey_RollsBackEntireMigration()
        {
            using (var connection = Open())
            {
                Execute(connection, "PRAGMA foreign_keys=OFF;");
                string[] tables = { "tb_pembatalan", "tb_panen", "tb_pengiriman", "tb_tujuan", "tb_kredensial", "tb_pengguna", "tb_komoditas", "tb_petani", "tb_kualitas", "tb_status_barang", "tb_role", "tb_status_bayar" };
                foreach (string table in tables)
                    Execute(connection, "DROP TABLE IF EXISTS [" + table + "];");
                CreateLegacySchema(connection);
                Execute(connection, "UPDATE tb_panen SET id_petani=999 WHERE id_panen=1;");
            }

            Assert.ThrowsException<InvalidDataException>(() => Koneksi.InitializeDatabase());

            using (var connection = Open())
            {
                Assert.AreEqual(0, Convert.ToInt32(Scalar(connection, "PRAGMA user_version;")), "The failed migration must not advance the schema version.");
                Assert.AreEqual(2, Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM tb_pengguna;")), "Legacy user records must survive rollback.");
                Assert.AreEqual(999, Convert.ToInt32(Scalar(connection, "SELECT id_petani FROM tb_panen WHERE id_panen=1;")), "Legacy data must remain untouched after rollback.");
                Assert.AreEqual(1, Convert.ToInt32(Scalar(connection, "PRAGMA foreign_keys;")), "New connections must still enforce foreign keys.");
            }
            Assert.IsTrue(Directory.GetFiles(testDirectory, "agriva-tests.pre-phase1-*.db.bak").Any(), "A pre-migration backup must exist.");
        }


        [TestMethod]
        public void InitializeDatabase_CurrentVersionWithChangedQualityPenalty_FailsClosedWithoutResettingIt()
        {
            using (var connection = Open())
                Execute(connection, "UPDATE tb_kualitas SET persen_penalti=15 WHERE id_kualitas=3;");

            Assert.ThrowsException<InvalidDataException>(() => Koneksi.InitializeDatabase());
            using (var connection = Open())
                Assert.AreEqual(15d, GetPenalty(connection, 3), 0.0001d);
        }

        [TestMethod]
        public void InitializeDatabase_CurrentVersionWithIncompleteSchema_FailsClosed()
        {
            using (var connection = Open())
                Execute(connection, "DROP TABLE tb_kredensial;");

            Assert.ThrowsException<InvalidDataException>(() => Koneksi.InitializeDatabase());
        }

        [TestMethod]
        public void LegacyMigration_PreservesExistingUsersCredentialsAndBackfillsMissingAuditLinks()
        {
            // Ganti database fresh fixture dengan skema lama yang benar-benar digunakan ZIP unggahan.
            using (var connection = Open())
            {
                Execute(connection, "PRAGMA foreign_keys=OFF;");
                string[] tables = { "tb_pembatalan", "tb_panen", "tb_pengiriman", "tb_tujuan", "tb_kredensial", "tb_pengguna", "tb_komoditas", "tb_petani", "tb_kualitas", "tb_status_barang", "tb_role", "tb_status_bayar" };
                foreach (string table in tables)
                    using (var drop = new SQLiteCommand("DROP TABLE IF EXISTS [" + table + "];", connection)) drop.ExecuteNonQuery();
                CreateLegacySchema(connection);
            }
            Koneksi.InitializeDatabase();

            Pengguna supir = new LoginController().Masuk("joko_supir", "12345");
            Pengguna admin = new LoginController().Masuk("budi_admin", "12345");
            Assert.IsNotNull(supir);
            Assert.AreEqual(3, supir.IdPengguna);
            Assert.AreEqual(3, supir.IdRole);
            Assert.IsNotNull(admin);
            Assert.AreEqual(1, admin.IdRole);
            Assert.AreEqual(2, Count("tb_pengguna"));
            Assert.AreEqual(1, Count("tb_pembatalan"));
            Assert.AreEqual(1, Count("tb_pengiriman"));
            Assert.IsTrue(Directory.GetFiles(testDirectory, "agriva-tests.pre-phase1-*.db.bak").Any());
        }

        [TestMethod]
        public void Database_HasAllExpectedForeignKeysAndNoOrphanRows()
        {
            using (var connection = Open())
            {
                AssertForeignKey(connection, "tb_pengguna", "id_role", "tb_role", "id_role");
                AssertForeignKey(connection, "tb_kredensial", "id_pengguna", "tb_pengguna", "id_pengguna");
                AssertForeignKey(connection, "tb_komoditas", "id_pengubah_harga", "tb_pengguna", "id_pengguna");
                AssertForeignKey(connection, "tb_pengiriman", "id_pembuat", "tb_pengguna", "id_pengguna");
                AssertForeignKey(connection, "tb_panen", "id_petani", "tb_petani", "id_petani");
                AssertForeignKey(connection, "tb_panen", "id_komoditas", "tb_komoditas", "id_komoditas");
                AssertForeignKey(connection, "tb_panen", "id_kualitas", "tb_kualitas", "id_kualitas");
                AssertForeignKey(connection, "tb_panen", "id_petugas", "tb_pengguna", "id_pengguna");
                AssertForeignKey(connection, "tb_panen", "id_pengiriman", "tb_pengiriman", "id_pengiriman");
                AssertForeignKey(connection, "tb_panen", "id_status_barang", "tb_status_barang", "id_status_barang");
                AssertForeignKey(connection, "tb_pembatalan", "id_panen", "tb_panen", "id_panen");
                AssertForeignKey(connection, "tb_pembatalan", "id_pembatal", "tb_pengguna", "id_pengguna");

                using (var command = new SQLiteCommand("PRAGMA foreign_key_check;", connection))
                using (var reader = command.ExecuteReader())
                    Assert.IsFalse(reader.Read(), "Database fixture must not contain orphan foreign-key rows.");
            }
        }

        [TestMethod]
        public void EndToEnd_GudangRecordsHarvest_SupirShips_AdminSeesShipmentInReport()
        {
            Pengguna gudang = User(2);
            Pengguna supir = User(3);
            Pengguna admin = User(1);
            var panen = new Panen
            {
                IdPetani = 1, IdKomoditas = 1, IdKualitas = 2, BeratKg = 2.5,
                HargaSaatTransaksi = 100, PersenPenalti = 5, TotalUang = 0
            };

            panenService.Save(panen, gudang, false);
            int panenId = GetPanenIdByNumber(panen.NoTransaksi);

            DataTable manifest = panenService.GetMuatan(supir);
            Assert.AreEqual(1, manifest.Rows.Count);
            Assert.AreEqual(panenId, Convert.ToInt32(manifest.Rows[0]["id_panen"]));
            Assert.ThrowsException<UnauthorizedAccessException>(() => panenService.GetMuatan(gudang));

            Pengiriman shipment = panenService.CreateShipment(new[] { panenId },
                "Pabrik Terpadu", "Jl. Produksi No. 10", "Pengiriman uji end-to-end", supir);

            Assert.IsFalse(string.IsNullOrWhiteSpace(shipment.NoSuratJalan));
            Assert.AreEqual(0, panenService.GetMuatan(supir).Rows.Count,
                "Muatan yang sudah dikirim tidak boleh muncul lagi pada manifest.");

            DataTable report = new LaporanService(panenRepository).Get(admin, null, null, 2);
            Assert.AreEqual(1, report.Rows.Count);
            DataRow row = report.Rows[0];
            Assert.AreEqual(panen.NoTransaksi, Convert.ToString(row["no_transaksi"]));
            Assert.AreEqual("Dikirim", Convert.ToString(row["nama_status"]));
            Assert.AreEqual(shipment.NoSuratJalan, Convert.ToString(row["no_surat_jalan"]));
            Assert.AreEqual("Pabrik Terpadu", Convert.ToString(row["tujuan"]));
            Assert.AreEqual("Jl. Produksi No. 10", Convert.ToString(row["alamat_tujuan"]));
            Assert.AreEqual(238L, Convert.ToInt64(row["total_uang"]));

            NotaPanen receipt = panenService.GetReceipt(panenId, gudang);
            Assert.AreEqual(100m, receipt.HargaSaatTransaksi);
            Assert.AreEqual(5m, receipt.PersenPenalti);
            Assert.AreEqual(238m, receipt.TotalUang);
            Assert.ThrowsException<UnauthorizedAccessException>(() =>
                new LaporanService(panenRepository).Get(supir, null, null, null));

            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT id_status_barang,id_pengiriman FROM tb_panen WHERE id_panen=@id;", connection))
            {
                command.Parameters.AddWithValue("@id", panenId);
                using (var reader = command.ExecuteReader())
                {
                    Assert.IsTrue(reader.Read());
                    Assert.AreEqual(2, Convert.ToInt32(reader["id_status_barang"]));
                    Assert.AreEqual(shipment.IdPengiriman, Convert.ToInt32(reader["id_pengiriman"]));
                }
            }
        }

        [TestMethod]
        public void CreateShipment_AllowsAdminAsWaybillCreator()
        {
            int panenId = CreatePanen(User(2));
            Pengiriman shipment = panenService.CreateShipment(new[] { panenId },
                "Pabrik Admin", "Alamat Admin", null, User(1));

            Assert.IsNotNull(shipment);
            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT id_pembuat FROM tb_pengiriman WHERE id_pengiriman=@id;", connection))
            {
                command.Parameters.AddWithValue("@id", shipment.IdPengiriman);
                Assert.AreEqual(1, Convert.ToInt32(command.ExecuteScalar()));
            }
        }

        [TestMethod]
        public void Numbering_DoesNotReuseCancelledHarvestOrPreviousWaybillNumbers()
        {
            int cancelledPanen = CreatePanen(User(2));
            string firstTransactionNumber = GetPanenNumber(cancelledPanen);
            panenService.Cancel(cancelledPanen, "Uji nomor tidak digunakan ulang", User(1));

            int nextPanen = CreatePanen(User(2));
            string secondTransactionNumber = GetPanenNumber(nextPanen);
            Assert.AreNotEqual(firstTransactionNumber, secondTransactionNumber);
            AssertSequenceIncreasesWithinSameDay(firstTransactionNumber, secondTransactionNumber);
            Assert.AreEqual(3, GetHarvestStatus(cancelledPanen));
            Assert.AreEqual(1, Count("tb_pembatalan"));

            Pengiriman firstShipment = panenService.CreateShipment(new[] { nextPanen },
                "Tujuan Satu", "Alamat Satu", null, User(3));
            int anotherPanen = CreatePanen(User(2));
            Pengiriman secondShipment = panenService.CreateShipment(new[] { anotherPanen },
                "Tujuan Dua", "Alamat Dua", null, User(1));

            Assert.AreNotEqual(firstShipment.NoSuratJalan, secondShipment.NoSuratJalan);
            AssertSequenceIncreasesWithinSameDay(firstShipment.NoSuratJalan, secondShipment.NoSuratJalan);
            Assert.AreEqual(2, Count("tb_pengiriman"));
        }

        [TestMethod]
        public void LaporanExport_RequiresAdminAndExportsOnlySelectedStatus()
        {
            int stillInWarehouse = CreatePanen(User(2));
            int cancelled = CreatePanen(User(2));
            panenService.Cancel(cancelled, "Uji ekspor CSV", User(1));

            string path = Path.Combine(testDirectory, "laporan-batal.csv");
            var service = new LaporanService(panenRepository);
            Assert.ThrowsException<UnauthorizedAccessException>(() =>
                service.ExportCsv(path, null, null, 3, User(2)));
            Assert.IsFalse(File.Exists(path), "Unauthorized export must not create a file.");

            int exportedRows = service.ExportCsv(path, null, null, 3, User(1));
            Assert.AreEqual(1, exportedRows);
            Assert.IsTrue(File.Exists(path));
            string csv = File.ReadAllText(path, new System.Text.UTF8Encoding(true));
            StringAssert.Contains(csv, GetPanenNumber(cancelled));
            Assert.IsFalse(csv.Contains(GetPanenNumber(stillInWarehouse)),
                "CSV must respect the selected status filter.");
        }

        [TestMethod]
        public void BackupService_DoesNotOverwriteAnExistingBackup()
        {
            string backupPath = Path.Combine(testDirectory, "existing-backup.db");
            File.WriteAllText(backupPath, "keep existing backup");

            Assert.ThrowsException<IOException>(() =>
                new BackupService().BackupDatabase(databasePath, backupPath, User(1)));
            Assert.AreEqual("keep existing backup", File.ReadAllText(backupPath));
        }

        private static void AssertForeignKey(SQLiteConnection connection, string sourceTable,
            string sourceColumn, string targetTable, string targetColumn)
        {
            using (var command = new SQLiteCommand("PRAGMA foreign_key_list([" + sourceTable + "]);", connection))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (string.Equals(Convert.ToString(reader["table"]), targetTable, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(Convert.ToString(reader["from"]), sourceColumn, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(Convert.ToString(reader["to"]), targetColumn, StringComparison.OrdinalIgnoreCase))
                        return;
                }
            }
            Assert.Fail("Foreign key tidak ditemukan: " + sourceTable + "." + sourceColumn + " -> " + targetTable + "." + targetColumn);
        }

        private int GetPanenIdByNumber(string noTransaksi)
        {
            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT id_panen FROM tb_panen WHERE no_transaksi=@number;", connection))
            {
                command.Parameters.AddWithValue("@number", noTransaksi);
                return Convert.ToInt32(command.ExecuteScalar());
            }
        }

        private string GetPanenNumber(int idPanen)
        {
            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT no_transaksi FROM tb_panen WHERE id_panen=@id;", connection))
            {
                command.Parameters.AddWithValue("@id", idPanen);
                return Convert.ToString(command.ExecuteScalar());
            }
        }

        private static void AssertSequenceIncreasesWithinSameDay(string first, string second)
        {
            string[] firstParts = first.Split('-');
            string[] secondParts = second.Split('-');
            Assert.AreEqual(3, firstParts.Length);
            Assert.AreEqual(3, secondParts.Length);
            if (string.Equals(firstParts[1], secondParts[1], StringComparison.Ordinal))
                Assert.IsTrue(int.Parse(secondParts[2], CultureInfo.InvariantCulture) >
                              int.Parse(firstParts[2], CultureInfo.InvariantCulture),
                    "Nomor urut pada tanggal yang sama harus terus meningkat dan tidak digunakan ulang.");
        }

        private static void CreateLegacySchema(SQLiteConnection connection)
        {
            Execute(connection, "CREATE TABLE tb_pengguna(id_pengguna INTEGER PRIMARY KEY,nama_lengkap TEXT,username TEXT UNIQUE,peran TEXT,id_role INTEGER,is_aktif INTEGER,password_hash TEXT);");
            Execute(connection, "CREATE TABLE tb_petani(id_petani INTEGER PRIMARY KEY,nama_petani TEXT,desa TEXT,no_telepon TEXT,luas_lahan_hektar REAL,is_aktif INTEGER);");
            Execute(connection, "CREATE TABLE tb_komoditas(id_komoditas INTEGER PRIMARY KEY,nama_komoditas TEXT UNIQUE,harga_per_kg REAL,tgl_update_harga TEXT,is_aktif INTEGER);");
            Execute(connection, "CREATE TABLE tb_kualitas(id_kualitas INTEGER PRIMARY KEY,nama_kualitas TEXT,persen_penalti REAL);");
            Execute(connection, "CREATE TABLE tb_status_barang(id_status_barang INTEGER PRIMARY KEY,nama_status TEXT);");
            Execute(connection, "CREATE TABLE tb_panen(id_panen INTEGER PRIMARY KEY,no_transaksi TEXT,tgl_masuk TEXT,id_petani INTEGER,id_komoditas INTEGER,id_kualitas INTEGER,id_petugas INTEGER,id_status_barang INTEGER,berat_kg REAL,harga_saat_transaksi REAL,persen_penalti REAL,total_uang REAL);");

            string hash = PasswordHasher.Hash("12345");
            using (var command = new SQLiteCommand("INSERT INTO tb_pengguna VALUES(1,'Budi Admin','budi_admin','Admin',1,1,@hash),(3,'Pak Joko','joko_supir','Supir',3,1,@hash);", connection))
            {
                command.Parameters.AddWithValue("@hash", hash);
                command.ExecuteNonQuery();
            }
            Execute(connection, "INSERT INTO tb_petani VALUES(1,'Petani Satu','Desa A','08123',1.5,1);");
            Execute(connection, "INSERT INTO tb_komoditas VALUES(1,'Jagung',100,'2026-12-22',1);");
            Execute(connection, "INSERT INTO tb_kualitas VALUES(1,'Grade A',0),(2,'Grade B',5),(3,'Grade C',10);");
            Execute(connection, "INSERT INTO tb_status_barang VALUES(1,'Di Gudang'),(2,'Terkirim'),(3,'Dibatalkan');");
            Execute(connection, @"INSERT INTO tb_panen VALUES
(1,'TRX-LEGACY-1','2026-12-22 10:00:00',1,1,1,1,1,1,100,0,100),
(2,'TRX-LEGACY-2','2026-12-22 10:05:00',1,1,2,1,2,2,100,5,190),
(3,'TRX-LEGACY-3','2026-12-22 10:10:00',1,1,3,3,3,3,100,10,270);");
            Execute(connection, "PRAGMA user_version=0;");
        }

        private static void Execute(SQLiteConnection connection, string sql)
        {
            using (var command = new SQLiteCommand(sql, connection)) command.ExecuteNonQuery();
        }

        private void SeedMasterData()
        {
            using (var connection = Open())
            {
                Execute(connection, "INSERT INTO tb_petani(id_petani,nama_petani,desa,no_telepon,luas_lahan_hektar,is_aktif) VALUES(1,'Petani Uji','Desa Uji','0812345',1.25,1);");
                using (var command = new SQLiteCommand(@"INSERT INTO tb_komoditas(id_komoditas,nama_komoditas,harga_per_kg,tgl_update_harga,is_aktif,id_pengubah_harga)
VALUES(1,'Komoditas Uji',100,@date,1,1);", connection))
                {
                    command.Parameters.AddWithValue("@date", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                    command.ExecuteNonQuery();
                }
            }
        }

        private int CreatePanen(Pengguna actor)
        {
            var panen = new Panen
            {
                IdPetani = 1, IdKomoditas = 1, IdKualitas = 1, BeratKg = 1,
                HargaSaatTransaksi = 100, PersenPenalti = 0, TotalUang = 100
            };
            panenService.Save(panen, actor, false);
            using (var connection = Open())
                return Convert.ToInt32(Scalar(connection, "SELECT MAX(id_panen) FROM tb_panen;"));
        }

        private static Pengguna User(int id)
        {
            int role = id;
            return new Pengguna { IdPengguna = id, IdRole = role, IsAktif = 1, Username = id == 1 ? "admin" : id == 2 ? "gudang" : "joko_supir" };
        }

        private SQLiteConnection Open()
        {
            var connection = Koneksi.GetConnection();
            connection.Open();
            return connection;
        }

        private int Count(string table)
        {
            using (var connection = Open())
                return Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM " + table + ";"));
        }

        private int GetHarvestStatus(int id)
        {
            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT id_status_barang FROM tb_panen WHERE id_panen=@id;", connection))
            {
                command.Parameters.AddWithValue("@id", id);
                return Convert.ToInt32(command.ExecuteScalar());
            }
        }

        private int GetShipmentId(int id)
        {
            using (var connection = Open())
            using (var command = new SQLiteCommand("SELECT COALESCE(id_pengiriman,0) FROM tb_panen WHERE id_panen=@id;", connection))
            {
                command.Parameters.AddWithValue("@id", id);
                return Convert.ToInt32(command.ExecuteScalar());
            }
        }

        private static object Scalar(SQLiteConnection connection, string sql)
        {
            using (var command = new SQLiteCommand(sql, connection)) return command.ExecuteScalar();
        }

        private static double GetPenalty(SQLiteConnection connection, int idKualitas)
        {
            using (var command = new SQLiteCommand("SELECT persen_penalti FROM tb_kualitas WHERE id_kualitas=@id;", connection))
            {
                command.Parameters.AddWithValue("@id", idKualitas);
                return Convert.ToDouble(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static int ColumnExists(SQLiteConnection connection, string table, string column)
        {
            using (var command = new SQLiteCommand("PRAGMA table_info(" + table + ");", connection))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                    if (string.Equals(Convert.ToString(reader["name"]), column, StringComparison.OrdinalIgnoreCase)) return 1;
            }
            return 0;
        }
    }
}
