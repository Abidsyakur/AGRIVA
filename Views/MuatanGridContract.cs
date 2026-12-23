using System;
using System.Collections.Generic;

namespace AGRIVA
{
    /// <summary>
    /// Defines the mutually exclusive column contracts for the Manifest and Report
    /// views that share one DataGridView. Keeping the contract independent of WinForms
    /// lets regression tests verify role defaults and grid-shape checks.
    /// </summary>
    public static class MuatanGridContract
    {
        private static readonly string[] ManifestColumns =
        {
            "colMuatanCheck",
            "colMuatanId",
            "colMuatanKomoditas",
            "colMuatanPetani",
            "colMuatanKualitas",
            "colMuatanBerat",
            "colMuatanTgl",
            "colMuatanStatus"
        };

        private static readonly string[] ReportColumns =
        {
            "colMuatanId",
            "colMuatanTgl",
            "colMuatanPetani",
            "colMuatanKomoditas",
            "colMuatanBerat",
            "colMuatanTotal",
            "colMuatanStatus",
            "colMuatanAksi",
            "colMuatanNoTrx"
        };

        /// <summary>Only Supir starts directly on the Manifest page.</summary>
        public static bool ShouldOpenManifestByDefault(int roleId)
        {
            return roleId == 3;
        }

        public static bool HasRequiredManifestColumns(IEnumerable<string> columnNames)
        {
            return ContainsAll(columnNames, ManifestColumns);
        }

        public static bool HasRequiredReportColumns(IEnumerable<string> columnNames)
        {
            return ContainsAll(columnNames, ReportColumns);
        }

        private static bool ContainsAll(IEnumerable<string> actualNames, IEnumerable<string> requiredNames)
        {
            if (actualNames == null) return false;

            var actual = new HashSet<string>(actualNames, StringComparer.OrdinalIgnoreCase);
            foreach (string required in requiredNames)
            {
                if (!actual.Contains(required)) return false;
            }
            return true;
        }
    }
}
