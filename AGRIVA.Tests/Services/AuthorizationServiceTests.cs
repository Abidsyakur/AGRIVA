using Microsoft.VisualStudio.TestTools.UnitTesting;
using AGRIVA.Models;
using AGRIVA.Services;
using System;

namespace AGRIVA.Tests.Services
{
    [TestClass]
    public class AuthorizationServiceTests
    {
        private readonly AuthorizationService authorization = new AuthorizationService();

        private static Pengguna User(int role, int active = 1)
        {
            return new Pengguna { IdPengguna = role, IdRole = role, IsAktif = active };
        }

        [TestMethod]
        public void Admin_HasManagementCancellationAndShipmentPermissions()
        {
            Pengguna admin = User(1);
            Assert.IsTrue(authorization.HasPermission(admin, AppPermission.KelolaMaster));
            Assert.IsTrue(authorization.HasPermission(admin, AppPermission.BatalkanPanen));
            Assert.IsTrue(authorization.HasPermission(admin, AppPermission.BuatSuratJalan));
            Assert.IsTrue(authorization.HasPermission(admin, AppPermission.LihatLaporan));
            Assert.IsTrue(authorization.HasPermission(admin, AppPermission.BackupDb));
        }

        [TestMethod]
        public void Gudang_CanInputPanenAndCancelOwnButCannotManageMasterOrReports()
        {
            Pengguna gudang = User(2);
            Assert.IsTrue(authorization.HasPermission(gudang, AppPermission.InputPanen));
            Assert.IsTrue(authorization.HasPermission(gudang, AppPermission.KelolaPetani));
            Assert.IsTrue(authorization.HasPermission(gudang, AppPermission.BatalkanPanenSendiri));
            Assert.IsFalse(authorization.HasPermission(gudang, AppPermission.KelolaMaster));
            Assert.IsFalse(authorization.HasPermission(gudang, AppPermission.BatalkanPanen));
            Assert.IsFalse(authorization.HasPermission(gudang, AppPermission.LihatLaporan));
        }

        [TestMethod]
        public void Supir_CanCreateShipmentButCannotViewDashboardOrReports()
        {
            Pengguna supir = User(3);
            Assert.IsTrue(authorization.HasPermission(supir, AppPermission.BuatSuratJalan));
            Assert.IsFalse(authorization.HasPermission(supir, AppPermission.LihatDashboard));
            Assert.IsFalse(authorization.HasPermission(supir, AppPermission.LihatLaporan));
            Assert.IsFalse(authorization.HasPermission(supir, AppPermission.InputPanen));
        }

        [TestMethod]
        public void PermissionMatrix_ExactlyMatchesPrdForAdminGudangAndSupir()
        {
            var expected = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.HashSet<AppPermission>>
            {
                { 1, new System.Collections.Generic.HashSet<AppPermission>
                    { AppPermission.LihatDashboard, AppPermission.KelolaMaster, AppPermission.KelolaPetani,
                      AppPermission.InputPanen, AppPermission.BatalkanPanen, AppPermission.BuatSuratJalan,
                      AppPermission.LihatLaporan, AppPermission.BackupDb, AppPermission.KelolaPengguna,
                      AppPermission.GantiPasswordSendiri } },
                { 2, new System.Collections.Generic.HashSet<AppPermission>
                    { AppPermission.LihatDashboard, AppPermission.KelolaPetani, AppPermission.InputPanen,
                      AppPermission.BatalkanPanenSendiri, AppPermission.GantiPasswordSendiri } },
                { 3, new System.Collections.Generic.HashSet<AppPermission>
                    { AppPermission.BuatSuratJalan, AppPermission.GantiPasswordSendiri } }
            };

            foreach (var role in expected)
            {
                foreach (AppPermission permission in Enum.GetValues(typeof(AppPermission)))
                {
                    Assert.AreEqual(role.Value.Contains(permission),
                        authorization.HasPermission(User(role.Key), permission),
                        string.Format("Role {0} permission {1} tidak sesuai matriks PRD.", role.Key, permission));
                }
            }
        }

        [TestMethod]
        public void UnknownRoleAndInvalidPermission_HaveNoAccess()
        {
            Assert.IsFalse(authorization.HasPermission(User(0), AppPermission.LihatDashboard));
            Assert.IsFalse(authorization.HasPermission(User(4), AppPermission.GantiPasswordSendiri));
            Assert.IsFalse(authorization.HasPermission(User(1), (AppPermission)999));
        }

        [TestMethod]
        public void NullOrInactiveUser_HasNoPermission()
        {
            Assert.IsFalse(authorization.HasPermission(null, AppPermission.LihatDashboard));
            Assert.IsFalse(authorization.HasPermission(User(1, 0), AppPermission.LihatDashboard));
            Assert.ThrowsException<UnauthorizedAccessException>(
                () => authorization.Demand(User(1, 0), AppPermission.BackupDb));
        }
    }
}
