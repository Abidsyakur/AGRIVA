using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Tests.Services
{
    [TestClass]
    public class BusinessServiceTests
    {
        [TestMethod]
        public void PetaniService_AllowsGudangToAddActiveFarmer()
        {
            var repository = new FakePetaniRepository();
            var service = new PetaniService(repository);
            service.Save(new Petani { NamaPetani = "Petani Baru", IsAktif = 1 }, User(2));
            Assert.AreEqual(1, repository.SaveCount);
        }

        [TestMethod]
        public void PetaniService_DeniesGudangWhenDeactivatingFarmer()
        {
            var repository = new FakePetaniRepository { CurrentActiveFlag = 1 };
            var service = new PetaniService(repository);
            Assert.ThrowsException<UnauthorizedAccessException>(() => service.Save(
                new Petani { IdPetani = 10, NamaPetani = "Petani", IsAktif = 0 }, User(2)));
            Assert.AreEqual(0, repository.SaveCount);
        }

        [TestMethod]
        public void PetaniService_DeniesSupirBeforeReadingRepository()
        {
            var repository = new FakePetaniRepository();
            var service = new PetaniService(repository);
            Assert.ThrowsException<UnauthorizedAccessException>(() => service.GetAll(User(3)));
            Assert.AreEqual(0, repository.ReadCount);
        }

        [TestMethod]
        public void KomoditasService_OnlyAdminCanChangeMasterPrice()
        {
            var repository = new FakeKomoditasRepository();
            var service = new KomoditasService(repository);
            Assert.ThrowsException<UnauthorizedAccessException>(() => service.Save(
                new Komoditas { NamaKomoditas = "Jagung", HargaPerKg = 5000, IsAktif = 1 }, User(2)));
            Assert.AreEqual(0, repository.SaveCount);

            service.Save(new Komoditas { NamaKomoditas = "Jagung", HargaPerKg = 5000, IsAktif = 1 }, User(1));
            Assert.AreEqual(1, repository.SaveCount);
            Assert.AreEqual(1, repository.LastUpdaterId);
        }

        [TestMethod]
        public void KomoditasService_AllowsGudangToReadActiveCommodityForHarvestInput()
        {
            var repository = new FakeKomoditasRepository();
            var result = new KomoditasService(repository).GetActive(User(2));
            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(1, repository.ActiveReadCount);
        }

        [TestMethod]
        public void PenggunaService_RestrictsUserManagementToAdmin()
        {
            var repository = new FakePenggunaRepository();
            var service = new PenggunaService(repository);
            Assert.ThrowsException<UnauthorizedAccessException>(() => service.GetAll(User(3)));
            Assert.ThrowsException<UnauthorizedAccessException>(() => service.ResetPassword(1, "password", User(2)));
            Assert.ThrowsException<UnauthorizedAccessException>(() => service.Save(
                new Pengguna { NamaLengkap = "Nama", Username = "user", IdRole = 2, IsAktif = 1 }, User(2)));
            Assert.AreEqual(0, repository.WriteCount);
        }

        [TestMethod]
        public void PenggunaService_AdminCreatesUserWithExistingInitialPasswordPolicy()
        {
            var repository = new FakePenggunaRepository();
            var service = new PenggunaService(repository);
            service.Save(new Pengguna
            {
                NamaLengkap = "Pengguna Baru",
                Username = "pengguna_baru",
                IdRole = 3,
                IsAktif = 1
            }, User(1));

            Assert.AreEqual(1, repository.WriteCount);
            Assert.AreEqual(PenggunaService.InitialPassword, repository.LastInitialPassword);
        }

        [TestMethod]
        public void PenggunaService_AdminCanResetPassword()
        {
            var repository = new FakePenggunaRepository();
            new PenggunaService(repository).ResetPassword(2, "password-baru", User(1));
            Assert.AreEqual(1, repository.ChangePasswordCount);
        }

        [TestMethod]
        public void PenggunaService_AdminCanGenerateTemporaryPasswordForReset()
        {
            var repository = new FakePenggunaRepository();
            string temporaryPassword = new PenggunaService(repository).ResetPasswordToTemporary(2, User(1));

            Assert.IsFalse(string.IsNullOrWhiteSpace(temporaryPassword));
            Assert.IsTrue(temporaryPassword.Length >= 12);
            Assert.AreEqual(temporaryPassword, repository.LastPassword);
            Assert.AreEqual(1, repository.ChangePasswordCount);
        }

        [TestMethod]
        public void TemporaryPasswordGenerator_ProducesDifferentStrongPasswords()
        {
            string first = TemporaryPasswordGenerator.Generate();
            string second = TemporaryPasswordGenerator.Generate();
            Assert.AreEqual(16, first.Length);
            Assert.AreNotEqual(first, second);
            Assert.IsTrue(first.Any(char.IsUpper));
            Assert.IsTrue(first.Any(char.IsLower));
            Assert.IsTrue(first.Any(char.IsDigit));
        }

        [TestMethod]
        public void PenggunaService_DeniesGudangTemporaryPasswordReset()
        {
            var repository = new FakePenggunaRepository();
            Assert.ThrowsException<UnauthorizedAccessException>(() =>
                new PenggunaService(repository).ResetPasswordToTemporary(2, User(2)));
            Assert.AreEqual(0, repository.ChangePasswordCount);
        }

        [TestMethod]
        public void PenggunaService_ChangeOwnPasswordVerifiesOldPasswordAndKeepsWhitespaceExact()
        {
            var repository = new FakePenggunaRepository
            {
                StoredUser = new Pengguna
                {
                    IdPengguna = 2,
                    Username = "gudang",
                    IdRole = 2,
                    IsAktif = 1,
                    PasswordHash = PasswordHasher.Hash(" old pass ")
                }
            };
            Pengguna actor = User(2);
            actor.IdPengguna = 2;
            actor.Username = "gudang";

            new PenggunaService(repository).ChangeOwnPassword(" old pass ", " new pass ", actor);

            Assert.AreEqual(1, repository.ChangePasswordCount);
            Assert.IsTrue(PasswordHasher.Verify(" new pass ", repository.StoredUser.PasswordHash));
            Assert.IsNull(actor.PasswordHash);
        }

        [TestMethod]
        public void PenggunaService_DeniesChangingAnotherUsersPasswordThroughOwnPasswordOperation()
        {
            var repository = new FakePenggunaRepository
            {
                StoredUser = new Pengguna
                {
                    IdPengguna = 99,
                    Username = "another",
                    PasswordHash = PasswordHasher.Hash("oldpass")
                }
            };
            Pengguna actor = User(2);
            actor.IdPengguna = 2;
            actor.Username = "gudang";
            Assert.ThrowsException<UnauthorizedAccessException>(() =>
                new PenggunaService(repository).ChangeOwnPassword("oldpass", "newpass", actor));
            Assert.AreEqual(0, repository.ChangePasswordCount);
        }

        [TestMethod]
        public void DashboardService_DeniesSupirAndDoesNotReadStatistics()
        {
            var repository = new FakeDashboardRepository();
            var service = new DashboardService(repository);
            Assert.ThrowsException<UnauthorizedAccessException>(() => service.GetStats(User(3)));
            Assert.AreEqual(0, repository.ReadCount);
            Assert.IsNotNull(service.GetStats(User(2)));
            Assert.AreEqual(1, repository.ReadCount);
        }

        [TestMethod]
        public void LaporanService_RequiresAdminAndPassesFiltersToRepository()
        {
            var repository = new FakeLaporanRepository();
            var service = new LaporanService(repository);
            DateTime from = new DateTime(2026, 12, 1);
            DateTime to = new DateTime(2026, 12, 15);

            Assert.ThrowsException<UnauthorizedAccessException>(() => service.Get(User(2), from, to, 1));
            Assert.AreEqual(0, repository.ReadCount);

            service.Get(User(1), from, to, 3);
            Assert.AreEqual(1, repository.ReadCount);
            Assert.AreEqual(from, repository.LastFrom.Value);
            Assert.AreEqual(to, repository.LastTo.Value);
            Assert.AreEqual(3, repository.LastStatus.Value);

            repository.EarliestDate = new DateTime(2025, 4, 12);
            Assert.ThrowsException<UnauthorizedAccessException>(() => service.GetEarliestTransactionDate(User(2)));
            Assert.AreEqual(new DateTime(2025, 4, 12), service.GetEarliestTransactionDate(User(1)).Value);
        }

        [TestMethod]
        public void LaporanService_RejectsInvalidDateRangeAndStatus()
        {
            var service = new LaporanService(new FakeLaporanRepository());
            Assert.ThrowsException<ArgumentException>(() => service.Get(User(1),
                new DateTime(2026, 12, 16), new DateTime(2026, 12, 15), null));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => service.Get(User(1), null, null, 4));
        }

        [TestMethod]
        public void KualitasService_AllowsHarvestRolesButDeniesSupir()
        {
            var repository = new FakeKualitasRepository();
            var service = new KualitasService(repository);
            Assert.AreEqual(1, service.GetAll(User(2)).Count);
            Assert.ThrowsException<UnauthorizedAccessException>(() => service.GetAll(User(3)));
            Assert.AreEqual(1, repository.ReadCount);
        }

        private static Pengguna User(int role)
        {
            return new Pengguna
            {
                IdPengguna = role,
                Username = "user" + role,
                NamaLengkap = "Pengguna Uji",
                IdRole = role,
                IsAktif = 1
            };
        }

        private sealed class FakePetaniRepository : IPetaniRepository
        {
            public int? CurrentActiveFlag { get; set; }
            public int ReadCount { get; private set; }
            public int SaveCount { get; private set; }
            public DataTable GetAll() { ReadCount++; return new DataTable(); }
            public List<Petani> GetActive() { ReadCount++; return new List<Petani>(); }
            public int? GetActiveFlag(int idPetani) { ReadCount++; return CurrentActiveFlag; }
            public void Save(Petani petani) { SaveCount++; }
        }

        private sealed class FakeKomoditasRepository : IKomoditasRepository
        {
            public int SaveCount { get; private set; }
            public int ActiveReadCount { get; private set; }
            public int LastUpdaterId { get; private set; }
            public DataTable GetAll() { return new DataTable(); }
            public List<Komoditas> GetActive() { ActiveReadCount++; return new List<Komoditas> { new Komoditas { IdKomoditas = 1 } }; }
            public Komoditas GetById(int id) { return null; }
            public void Save(Komoditas komoditas, int idPengubahHarga) { SaveCount++; LastUpdaterId = idPengubahHarga; }
            public void Deactivate(int id) { }
        }

        private sealed class FakePenggunaRepository : IPenggunaRepository
        {
            public Pengguna StoredUser { get; set; }
            public int WriteCount { get; private set; }
            public int ChangePasswordCount { get; private set; }
            public string LastInitialPassword { get; private set; }
            public string LastPassword { get; private set; }
            public Pengguna GetByUsername(string username) { return StoredUser; }
            public DataTable GetAll() { return new DataTable(); }
            public void Add(Pengguna pengguna, string initialPassword) { WriteCount++; LastInitialPassword = initialPassword; }
            public void Update(Pengguna pengguna) { WriteCount++; }
            public void ChangePassword(int idPengguna, string newPassword)
            {
                LastPassword = newPassword;
                WriteCount++;
                ChangePasswordCount++;
                string hash, salt;
                int iterations;
                PasswordHasher.CreateCredentials(newPassword, out hash, out salt, out iterations);
                if (StoredUser != null)
                    StoredUser.PasswordHash = PasswordHasher.FormatLegacy(hash, salt, iterations);
            }
        }

        private sealed class FakeDashboardRepository : IDashboardRepository
        {
            public int ReadCount { get; private set; }
            public DashboardStats GetStats() { ReadCount++; return new DashboardStats { PetaniAktif = 5 }; }
        }

        private sealed class FakeLaporanRepository : ILaporanRepository
        {
            public int ReadCount { get; private set; }
            public DateTime? LastFrom { get; private set; }
            public DateTime? LastTo { get; private set; }
            public int? LastStatus { get; private set; }
            public DateTime? EarliestDate { get; set; }
            public DateTime? GetEarliestTransactionDate() { ReadCount++; return EarliestDate; }
            public DataTable GetAllForLaporan(DateTime? tanggalDari, DateTime? tanggalSampai, int? idStatusBarang)
            {
                ReadCount++;
                LastFrom = tanggalDari;
                LastTo = tanggalSampai;
                LastStatus = idStatusBarang;
                return new DataTable();
            }
        }

        private sealed class FakeKualitasRepository : IKualitasRepository
        {
            public int ReadCount { get; private set; }
            public List<Kualitas> GetAll() { ReadCount++; return new List<Kualitas> { new Kualitas { IdKualitas = 1 } }; }
        }
    }
}
