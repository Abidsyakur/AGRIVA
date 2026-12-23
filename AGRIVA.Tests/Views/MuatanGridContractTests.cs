using Microsoft.VisualStudio.TestTools.UnitTesting;
using AGRIVA;

namespace AGRIVA.Tests.Views
{
    [TestClass]
    public class MuatanGridContractTests
    {
        [TestMethod]
        public void Dashboard_DefaultsToManifestOnlyForDriver()
        {
            Assert.IsTrue(MuatanGridContract.ShouldOpenManifestByDefault(3));
            Assert.IsFalse(MuatanGridContract.ShouldOpenManifestByDefault(1));
            Assert.IsFalse(MuatanGridContract.ShouldOpenManifestByDefault(2));
        }

        [TestMethod]
        public void ManifestGridContract_RequiresCheckboxAndAllManifestColumns()
        {
            string[] manifestColumns =
            {
                "colMuatanCheck", "colMuatanId", "colMuatanKomoditas", "colMuatanPetani",
                "colMuatanKualitas", "colMuatanBerat", "colMuatanTgl", "colMuatanStatus"
            };
            Assert.IsTrue(MuatanGridContract.HasRequiredManifestColumns(manifestColumns));
            Assert.IsFalse(MuatanGridContract.HasRequiredManifestColumns(new[] { "colMuatanId", "colMuatanTgl" }));
        }

        [TestMethod]
        public void ReportGridContract_DoesNotMistakeReportGridForManifestGrid()
        {
            string[] reportColumns =
            {
                "colMuatanId", "colMuatanTgl", "colMuatanPetani", "colMuatanKomoditas",
                "colMuatanBerat", "colMuatanTotal", "colMuatanStatus", "colMuatanAksi", "colMuatanNoTrx"
            };
            Assert.IsTrue(MuatanGridContract.HasRequiredReportColumns(reportColumns));
            Assert.IsFalse(MuatanGridContract.HasRequiredManifestColumns(reportColumns));
            Assert.IsFalse(MuatanGridContract.HasRequiredReportColumns(new[] { "colMuatanCheck", "colMuatanPetani" }));
        }
    }
}
