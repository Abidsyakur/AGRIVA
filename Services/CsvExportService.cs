using System;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text;

namespace AGRIVA.Services
{
    /// <summary>Ekspor laporan transaksi ke CSV UTF-8 dengan escaping RFC 4180.</summary>
    public sealed class CsvExportService
    {
        private static readonly string[] Columns =
        {
            "no_transaksi", "tgl_masuk", "nama_petani", "nama_komoditas",
            "nama_kualitas", "berat_kg", "harga_saat_transaksi", "persen_penalti",
            "total_uang", "nama_status", "nama_petugas", "no_surat_jalan", "tujuan", "alamat_tujuan"
        };

        private static readonly string[] TextColumns =
        {
            "no_transaksi", "nama_petani", "nama_komoditas", "nama_kualitas",
            "nama_status", "nama_petugas", "no_surat_jalan", "tujuan", "alamat_tujuan"
        };

        private static readonly string[] Headers =
        {
            "No. Transaksi", "Tanggal Masuk", "Nama Petani", "Komoditas",
            "Kualitas", "Berat (kg)", "Harga (Rp/kg)", "Penalti (%)",
            "Total (Rp)", "Status Barang", "Petugas", "No. Surat Jalan", "Tujuan", "Alamat Tujuan"
        };

        public void ExportLaporan(DataTable data, string destinationPath)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("Lokasi ekspor wajib dipilih.", "destinationPath");
            ValidateColumns(data);

            string fullPath = Path.GetFullPath(destinationPath);
            if (!string.Equals(Path.GetExtension(fullPath), ".csv", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("File ekspor harus menggunakan ekstensi .csv.", "destinationPath");
            string directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            using (var writer = new StreamWriter(fullPath, false, new UTF8Encoding(true)))
            {
                writer.WriteLine(BuildRow(Headers));
                foreach (DataRow row in data.Rows)
                {
                    var values = new string[Columns.Length];
                    for (int i = 0; i < Columns.Length; i++)
                    {
                        object raw = row[Columns[i]];
                        values[i] = FormatValue(raw, Columns[i]);
                    }
                    for (int i = 0; i < Columns.Length; i++)
                        if (Array.IndexOf(TextColumns, Columns[i]) >= 0 && LooksLikeFormula(values[i]))
                            values[i] = "'" + values[i];
                    writer.WriteLine(BuildRow(values));
                }
            }
        }

        public string EscapeForTesting(string value, bool isText)
        {
            string safe = value ?? string.Empty;
            if (isText && LooksLikeFormula(safe)) safe = "'" + safe;
            return Quote(safe);
        }

        private static void ValidateColumns(DataTable data)
        {
            foreach (string column in Columns)
                if (!data.Columns.Contains(column))
                    throw new InvalidOperationException("Kolom laporan tidak lengkap: " + column);
        }

        private static string FormatValue(object value, string column)
        {
            if (value == null || value == DBNull.Value) return string.Empty;
            if (column == "tgl_masuk")
            {
                DateTime date;
                if (DateTime.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out date))
                    return date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }
            if (column == "berat_kg" || column == "harga_saat_transaksi" || column == "persen_penalti" || column == "total_uang")
            {
                decimal number;
                if (decimal.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out number))
                    return number.ToString(CultureInfo.InvariantCulture);
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static string BuildRow(string[] values)
        {
            var escaped = new string[values.Length];
            for (int i = 0; i < values.Length; i++) escaped[i] = Quote(values[i] ?? string.Empty);
            return string.Join(",", escaped);
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
        }

        private static bool LooksLikeFormula(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            int index = 0;
            while (index < value.Length && char.IsWhiteSpace(value[index])) index++;
            if (index >= value.Length) return false;
            char first = value[index];
            return first == '=' || first == '+' || first == '-' || first == '@' || first == '\t' || first == '\r';
        }
    }
}
