using System.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Tests.Services
{
    [TestClass]
    public class AuthenticationServiceTests
    {
        [TestMethod]
        public void Authenticate_MapsRoleFromIdAndClearsCredentialFields()
        {
            var repository = new FakePenggunaRepository
            {
                User = new Pengguna
                {
                    IdPengguna = 3,
                    Username = "joko_supir",
                    NamaLengkap = "Pak Joko",
                    IdRole = 3,
                    IsAktif = 1,
                    Peran = "Admin",
                    PasswordHash = PasswordHasher.Hash("12345"),
                    Salt = "salt",
                    Iterasi = 100000,
                    TanggalUbahKredensial = "2026-12-22"
                }
            };

            Pengguna result = new AuthenticationService(repository).Authenticate(" joko_supir ", "12345");

            Assert.IsNotNull(result);
            Assert.AreEqual(3, result.IdRole);
            Assert.AreEqual("Supir", result.Peran);
            Assert.AreEqual("joko_supir", result.Username);
            Assert.IsNull(result.PasswordHash);
            Assert.IsNull(result.Salt);
            Assert.AreEqual(0, result.Iterasi);
            Assert.IsNull(result.TanggalUbahKredensial);
        }

        [TestMethod]
        public void Authenticate_PreservesPasswordWhitespaceExactly()
        {
            var repository = new FakePenggunaRepository
            {
                User = new Pengguna
                {
                    IdPengguna = 2,
                    Username = "gudang",
                    IdRole = 2,
                    IsAktif = 1,
                    PasswordHash = PasswordHasher.Hash(" pass ")
                }
            };
            var service = new AuthenticationService(repository);

            Assert.IsNull(service.Authenticate("gudang", "pass"));
            Assert.IsNotNull(service.Authenticate("gudang", " pass "));
        }

        [TestMethod]
        public void Authenticate_RejectsInactiveOrInvalidRole()
        {
            var repository = new FakePenggunaRepository
            {
                User = new Pengguna
                {
                    IdPengguna = 1,
                    Username = "admin",
                    IdRole = 4,
                    IsAktif = 1,
                    PasswordHash = PasswordHasher.Hash("12345")
                }
            };
            Assert.IsNull(new AuthenticationService(repository).Authenticate("admin", "12345"));
        }

        private sealed class FakePenggunaRepository : IPenggunaRepository
        {
            public Pengguna User { get; set; }
            public Pengguna GetByUsername(string username) { return User; }
            public DataTable GetAll() { return new DataTable(); }
            public void Add(Pengguna pengguna, string initialPassword) { }
            public void Update(Pengguna pengguna) { }
            public void ChangePassword(int idPengguna, string newPassword) { }
        }
    }
}
