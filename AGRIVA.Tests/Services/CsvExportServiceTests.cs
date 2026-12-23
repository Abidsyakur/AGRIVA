using System;
using System.Data;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using AGRIVA.Services;

namespace AGRIVA.Tests.Services
{
    [TestClass]
    public class CsvExportServiceTests
    {
        [TestMethod]
        public void ExportLaporan_EscapesQuotesCommasNewlinesAndUnicode()
        {
            string directory = Path.Combine(Path.GetTempPath(), "AGRIVA.Csv." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "laporan.csv");
            try
            {
                DataTable data = CreateTable();
                data.Rows.Add("TRX-260101-001", new DateTime(2026, 1, 1, 9, 30, 0),
                    "Petani, \"Jaya\"\nGroup", "Jagung", "Grade A", 1.25m, 5000, 0, 6250,
                    "Di Gudang", "Budi", DBNull.Value, DBNull.Value, DBNull.Value);

                new CsvExportService().ExportLaporan(data, path);
                string csv = File.ReadAllText(path, Encoding.UTF8);

                StringAssert.Contains(csv, "\"Petani, \"\"Jaya\"\"\nGroup\"");
                StringAssert.Contains(csv, "\"1.25\"");
                StringAssert.Contains(csv, "No. Transaksi");
            }
            finally
            {
                try { Directory.Delete(directory, true); } catch { }
            }
        }

        [TestMethod]
        public void ExportLaporan_PrefixesSpreadsheetFormulaInTextFields()
        {
            var service = new CsvExportService();
            string safe = service.EscapeForTesting("=HYPERLINK(\"http://bad\")", true);
            string numeric = service.EscapeForTesting("-125", false);

            Assert.AreEqual("\"'=HYPERLINK(\"\"http://bad\"\")\"", safe);
            Assert.AreEqual("\"-125\"", numeric);
        }

        [TestMethod]
        public void ExportLaporan_RejectsNonCsvExtension()
        {
            DataTable data = CreateTable();
            string destination = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            Assert.ThrowsException<ArgumentException>(() => new CsvExportService().ExportLaporan(data, destination));
            Assert.IsFalse(File.Exists(destination));
        }

        [TestMethod]
        public void ExportLaporan_RejectsIncompleteReportSchema()
        {
            var data = new DataTable();
            data.Columns.Add("no_transaksi");
            Assert.ThrowsException<InvalidOperationException>(() =>
                new CsvExportService().ExportLaporan(data, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".csv")));
        }

        private static DataTable CreateTable()
        {
            var table = new DataTable();
            table.Columns.Add("no_transaksi", typeof(string));
            table.Columns.Add("tgl_masuk", typeof(DateTime));
            table.Columns.Add("nama_petani", typeof(string));
            table.Columns.Add("nama_komoditas", typeof(string));
            table.Columns.Add("nama_kualitas", typeof(string));
            table.Columns.Add("berat_kg", typeof(decimal));
            table.Columns.Add("harga_saat_transaksi", typeof(decimal));
            table.Columns.Add("persen_penalti", typeof(decimal));
            table.Columns.Add("total_uang", typeof(decimal));
            table.Columns.Add("nama_status", typeof(string));
            table.Columns.Add("nama_petugas", typeof(string));
            table.Columns.Add("no_surat_jalan", typeof(string));
            table.Columns.Add("tujuan", typeof(string));
            table.Columns.Add("alamat_tujuan", typeof(string));
            return table;
        }
    }
}
