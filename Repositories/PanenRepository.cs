using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using AGRIVA.Data;
using AGRIVA.Models;

namespace AGRIVA.Repositories
{
    /// <summary>Akses data panen, pembatalan, dan surat jalan.</summary>
    public class PanenRepository : IPanenRepository
    {
        public PricingSnapshot GetPricingSnapshot(int idKomoditas, int idKualitas)
        {
            const string sql = @"SELECT k.id_komoditas,k.nama_komoditas,k.harga_per_kg,k.tgl_update_harga,
q.id_kualitas,q.nama_kualitas,q.persen_penalti
FROM tb_komoditas k CROSS JOIN tb_kualitas q
WHERE k.id_komoditas=@commodity AND q.id_kualitas=@quality AND k.is_aktif=1;";
            using (var connection = Koneksi.GetConnection())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@commodity", idKomoditas);
                command.Parameters.AddWithValue("@quality", idKualitas);
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) throw new InvalidOperationException("Komoditas tidak aktif atau kualitas tidak ditemukan.");
                    return new PricingSnapshot
                    {
                        IdKomoditas = Convert.ToInt32(reader["id_komoditas"]),
                        IdKualitas = Convert.ToInt32(reader["id_kualitas"]),
                        NamaKomoditas = Convert.ToString(reader["nama_komoditas"]),
                        NamaKualitas = Convert.ToString(reader["nama_kualitas"]),
                        HargaPerKg = Convert.ToInt32(reader["harga_per_kg"]),
                        PersenPenalti = Convert.ToDouble(reader["persen_penalti"]),
                        TanggalUpdateHarga = reader["tgl_update_harga"] == DBNull.Value
                            ? (DateTime?)null
                            : ParseNullableDate(reader["tgl_update_harga"])
                    };
                }
            }
        }

        public NotaPanen GetNotaById(int idPanen)
        {
            if (idPanen <= 0) throw new ArgumentOutOfRangeException("idPanen");
            const string sql = @"SELECT p.id_panen,p.no_transaksi,p.tgl_masuk,pt.nama_petani,pt.desa,pt.no_telepon,
       k.nama_komoditas,q.nama_kualitas,p.berat_kg,p.harga_saat_transaksi,
       p.persen_penalti,p.total_uang,pg.nama_lengkap AS nama_petugas
FROM tb_panen p
JOIN tb_petani pt ON pt.id_petani=p.id_petani
JOIN tb_komoditas k ON k.id_komoditas=p.id_komoditas
JOIN tb_kualitas q ON q.id_kualitas=p.id_kualitas
JOIN tb_pengguna pg ON pg.id_pengguna=p.id_petugas
WHERE p.id_panen=@id;";
            using (var connection = Koneksi.GetConnection())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@id", idPanen);
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) throw new InvalidOperationException("Transaksi panen tidak ditemukan.");
                    return new NotaPanen
                    {
                        IdPanen = Convert.ToInt32(reader["id_panen"]),
                        NoTransaksi = Convert.ToString(reader["no_transaksi"]),
                        TanggalMasuk = Convert.ToDateTime(reader["tgl_masuk"], CultureInfo.InvariantCulture),
                        NamaPetani = Convert.ToString(reader["nama_petani"]),
                        DesaPetani = reader["desa"] == DBNull.Value ? string.Empty : Convert.ToString(reader["desa"]),
                        TeleponPetani = reader["no_telepon"] == DBNull.Value ? string.Empty : Convert.ToString(reader["no_telepon"]),
                        NamaKomoditas = Convert.ToString(reader["nama_komoditas"]),
                        NamaKualitas = Convert.ToString(reader["nama_kualitas"]),
                        BeratKg = Convert.ToDecimal(reader["berat_kg"], CultureInfo.InvariantCulture),
                        HargaSaatTransaksi = Convert.ToDecimal(reader["harga_saat_transaksi"], CultureInfo.InvariantCulture),
                        PersenPenalti = Convert.ToDecimal(reader["persen_penalti"], CultureInfo.InvariantCulture),
                        TotalUang = Convert.ToDecimal(reader["total_uang"], CultureInfo.InvariantCulture),
                        NamaPetugas = Convert.ToString(reader["nama_petugas"])
                    };
                }
            }
        }

        public void Insert(Panen panen)
        {
            if (panen == null) throw new ArgumentNullException("panen");
            using (var unit = new SqliteUnitOfWork())
            {
                DateTime now = DateTime.Now;
                if (string.IsNullOrWhiteSpace(panen.NoTransaksi))
                    panen.NoTransaksi = GenerateNumber(unit.Connection, unit.Transaction, "TRX-", now);
                panen.TanggalMasuk = now;
                using (var command = new SQLiteCommand(@"INSERT INTO tb_panen
(no_transaksi,tgl_masuk,id_petani,id_komoditas,id_kualitas,id_petugas,id_pengiriman,id_status_barang,
 berat_kg,harga_saat_transaksi,persen_penalti,total_uang)
VALUES(@number,@date,@farmer,@commodity,@quality,@officer,NULL,1,@weight,@price,@penalty,@total);", unit.Connection, unit.Transaction))
                {
                    command.Parameters.AddWithValue("@number", panen.NoTransaksi);
                    command.Parameters.AddWithValue("@date", now);
                    command.Parameters.AddWithValue("@farmer", panen.IdPetani);
                    command.Parameters.AddWithValue("@commodity", panen.IdKomoditas);
                    command.Parameters.AddWithValue("@quality", panen.IdKualitas);
                    command.Parameters.AddWithValue("@officer", panen.IdPetugas);
                    command.Parameters.AddWithValue("@weight", panen.BeratKg);
                    command.Parameters.AddWithValue("@price", Convert.ToInt32(Math.Round(panen.HargaSaatTransaksi, 0, MidpointRounding.AwayFromZero)));
                    command.Parameters.AddWithValue("@penalty", panen.PersenPenalti);
                    command.Parameters.AddWithValue("@total", Convert.ToInt64(Math.Round(panen.TotalUang, 0, MidpointRounding.AwayFromZero)));
                    command.ExecuteNonQuery();
                }
                unit.Commit();
            }
        }

        public DataTable GetAllForSetoran()
        {
            const string sql = @"SELECT p.id_panen,p.tgl_masuk,pt.nama_petani,k.nama_komoditas,
q.nama_kualitas,p.berat_kg,pg.nama_lengkap AS nama_petugas,p.no_transaksi,sb.nama_status,
p.id_petugas,p.id_status_barang
FROM tb_panen p
JOIN tb_petani pt ON p.id_petani=pt.id_petani
JOIN tb_komoditas k ON p.id_komoditas=k.id_komoditas
JOIN tb_kualitas q ON p.id_kualitas=q.id_kualitas
JOIN tb_pengguna pg ON p.id_petugas=pg.id_pengguna
JOIN tb_status_barang sb ON p.id_status_barang=sb.id_status_barang
ORDER BY p.id_panen DESC;";
            return ReadTable(sql);
        }

        public DataTable GetAllForMuatan()
        {
            const string sql = @"SELECT p.id_panen,k.nama_komoditas,pt.nama_petani,
q.nama_kualitas,p.berat_kg,p.tgl_masuk,sb.nama_status
FROM tb_panen p
JOIN tb_petani pt ON p.id_petani=pt.id_petani
JOIN tb_komoditas k ON p.id_komoditas=k.id_komoditas
JOIN tb_kualitas q ON p.id_kualitas=q.id_kualitas
JOIN tb_status_barang sb ON p.id_status_barang=sb.id_status_barang
WHERE p.id_status_barang=1
ORDER BY p.id_panen DESC;";
            return ReadTable(sql);
        }

        public DataTable GetAllForLaporan()
        {
            return GetAllForLaporan(null, null, null);
        }

        public DateTime? GetEarliestTransactionDate()
        {
            const string sql = "SELECT MIN(date(tgl_masuk)) FROM tb_panen WHERE tgl_masuk IS NOT NULL;";
            using (var connection = Koneksi.GetConnection())
            using (var command = new SQLiteCommand(sql, connection))
            {
                connection.Open();
                object value = command.ExecuteScalar();
                if (value == null || value == DBNull.Value) return null;

                DateTime parsed;
                string raw = Convert.ToString(value, CultureInfo.InvariantCulture);
                if (DateTime.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsed)) return parsed.Date;
                if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                    return parsed.Date;
                return null;
            }
        }

        public DataTable GetAllForLaporan(DateTime? tanggalDari, DateTime? tanggalSampai, int? idStatusBarang)
        {
            const string sql = @"SELECT p.id_panen,p.tgl_masuk,pt.nama_petani,k.nama_komoditas,
p.berat_kg,p.total_uang,sb.nama_status,p.id_status_barang,pg.nama_lengkap AS nama_petugas,
q.nama_kualitas,p.no_transaksi,p.harga_saat_transaksi,p.persen_penalti,
sh.no_surat_jalan,sh.tujuan,sh.alamat_tujuan
FROM tb_panen p
JOIN tb_petani pt ON p.id_petani=pt.id_petani
JOIN tb_komoditas k ON p.id_komoditas=k.id_komoditas
JOIN tb_status_barang sb ON p.id_status_barang=sb.id_status_barang
JOIN tb_pengguna pg ON p.id_petugas=pg.id_pengguna
JOIN tb_kualitas q ON p.id_kualitas=q.id_kualitas
LEFT JOIN tb_pengiriman sh ON p.id_pengiriman=sh.id_pengiriman
WHERE (@fromDate IS NULL OR date(p.tgl_masuk) >= date(@fromDate))
  AND (@toDate IS NULL OR date(p.tgl_masuk) <= date(@toDate))
  AND (@status IS NULL OR p.id_status_barang = @status)
ORDER BY p.id_panen DESC;";
            using (var connection = Koneksi.GetConnection())
            using (var command = new SQLiteCommand(sql, connection))
            using (var adapter = new SQLiteDataAdapter(command))
            {
                command.Parameters.AddWithValue("@fromDate", tanggalDari.HasValue
                    ? (object)tanggalDari.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value);
                command.Parameters.AddWithValue("@toDate", tanggalSampai.HasValue
                    ? (object)tanggalSampai.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value);
                command.Parameters.AddWithValue("@status", idStatusBarang.HasValue
                    ? (object)idStatusBarang.Value : DBNull.Value);
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }

        private static DataTable ReadTable(string sql)
        {
            using (var connection = Koneksi.GetConnection())
            using (var adapter = new SQLiteDataAdapter(sql, connection))
            {
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }

        public void Cancel(int idPanen, string reason, Pengguna actor)
        {
            if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Alasan pembatalan wajib diisi.", "reason");
            if (actor == null || actor.IdPengguna <= 0) throw new UnauthorizedAccessException("Sesi pengguna tidak valid.");
            using (var unit = new SqliteUnitOfWork())
            {
                int idPetugas;
                int status;
                DateTime tanggalMasuk;
                using (var select = new SQLiteCommand("SELECT id_petugas,id_status_barang,tgl_masuk FROM tb_panen WHERE id_panen=@id;", unit.Connection, unit.Transaction))
                {
                    select.Parameters.AddWithValue("@id", idPanen);
                    using (var reader = select.ExecuteReader())
                    {
                        if (!reader.Read()) throw new InvalidOperationException("Transaksi panen tidak ditemukan.");
                        idPetugas = Convert.ToInt32(reader["id_petugas"]);
                        status = Convert.ToInt32(reader["id_status_barang"]);
                        tanggalMasuk = Convert.ToDateTime(reader["tgl_masuk"], CultureInfo.InvariantCulture);
                    }
                }
                if (status != 1) throw new InvalidOperationException("Hanya transaksi berstatus Di Gudang yang dapat dibatalkan.");
                if (actor.IdRole == 2)
                {
                    if (idPetugas != actor.IdPengguna) throw new UnauthorizedAccessException("Gudang hanya dapat membatalkan transaksi yang dicatat sendiri.");
                    if (tanggalMasuk.Date != DateTime.Now.Date) throw new UnauthorizedAccessException("Gudang hanya dapat membatalkan transaksi pada hari yang sama.");
                }
                else if (actor.IdRole != 1)
                {
                    throw new UnauthorizedAccessException("Role tidak memiliki izin membatalkan transaksi.");
                }

                using (var update = new SQLiteCommand("UPDATE tb_panen SET id_status_barang=3 WHERE id_panen=@id AND id_status_barang=1 AND id_pengiriman IS NULL;", unit.Connection, unit.Transaction))
                {
                    update.Parameters.AddWithValue("@id", idPanen);
                    if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Status transaksi berubah. Pembatalan dibatalkan.");
                }
                using (var insert = new SQLiteCommand(@"INSERT INTO tb_pembatalan(id_panen,id_pembatal,alasan,tgl_batal)
VALUES(@panen,@actor,@reason,@date);", unit.Connection, unit.Transaction))
                {
                    insert.Parameters.AddWithValue("@panen", idPanen);
                    insert.Parameters.AddWithValue("@actor", actor.IdPengguna);
                    insert.Parameters.AddWithValue("@reason", reason.Trim());
                    insert.Parameters.AddWithValue("@date", DateTime.Now);
                    insert.ExecuteNonQuery();
                }
                unit.Commit();
            }
        }

        public Pengiriman CreateShipment(IEnumerable<int> selectedIds, string destination, string address, string note, Pengguna actor)
        {
            if (selectedIds == null) throw new ArgumentNullException("selectedIds");
            if (string.IsNullOrWhiteSpace(destination)) throw new ArgumentException("Tujuan wajib diisi.", "destination");
            if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("Alamat tujuan wajib diisi.", "address");
            if (actor == null || actor.IdPengguna <= 0) throw new UnauthorizedAccessException("Sesi pengguna tidak valid.");
            List<int> submittedIds = selectedIds.ToList();
            List<int> ids = submittedIds.Distinct().ToList();
            if (ids.Count == 0 || ids.Any(id => id <= 0)) throw new ArgumentException("Pilih minimal satu transaksi panen yang valid.", "selectedIds");
            if (ids.Count != submittedIds.Count) throw new ArgumentException("Daftar transaksi memuat ID duplikat.", "selectedIds");

            using (var unit = new SqliteUnitOfWork())
            {
                DateTime now = DateTime.Now;
                string number = GenerateNumber(unit.Connection, unit.Transaction, "SJ-", now);
                int shipmentId;
                using (var insert = new SQLiteCommand(@"INSERT INTO tb_pengiriman(no_surat_jalan,tgl_kirim,tujuan,alamat_tujuan,catatan,id_pembuat)
VALUES(@number,@date,@destination,@address,@note,@creator); SELECT last_insert_rowid();", unit.Connection, unit.Transaction))
                {
                    insert.Parameters.AddWithValue("@number", number);
                    insert.Parameters.AddWithValue("@date", now);
                    insert.Parameters.AddWithValue("@destination", destination.Trim());
                    insert.Parameters.AddWithValue("@address", address.Trim());
                    insert.Parameters.AddWithValue("@note", string.IsNullOrWhiteSpace(note) ? (object)DBNull.Value : note.Trim());
                    insert.Parameters.AddWithValue("@creator", actor.IdPengguna);
                    shipmentId = Convert.ToInt32(insert.ExecuteScalar());
                }

                using (var update = new SQLiteCommand(@"UPDATE tb_panen SET id_pengiriman=@shipment,id_status_barang=2
WHERE id_panen=@id AND id_status_barang=1 AND id_pengiriman IS NULL;", unit.Connection, unit.Transaction))
                {
                    update.Parameters.Add("@shipment", DbType.Int32).Value = shipmentId;
                    var idParameter = update.Parameters.Add("@id", DbType.Int32);
                    foreach (int id in ids)
                    {
                        idParameter.Value = id;
                        if (update.ExecuteNonQuery() != 1)
                            throw new InvalidOperationException("Salah satu transaksi sudah berubah status atau sudah terhubung ke surat jalan. Seluruh proses dibatalkan.");
                    }
                }
                unit.Commit();
                return new Pengiriman
                {
                    IdPengiriman = shipmentId,
                    NoSuratJalan = number,
                    TanggalKirim = now,
                    Tujuan = destination.Trim(),
                    AlamatTujuan = address.Trim(),
                    Catatan = note,
                    IdPembuat = actor.IdPengguna
                };
            }
        }

        private static DateTime? ParseNullableDate(object value)
        {
            DateTime parsed;
            if (value == null || value == DBNull.Value) return null;
            if (DateTime.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal, out parsed)) return parsed;
            return null;
        }

        private static string GenerateNumber(SQLiteConnection connection, SQLiteTransaction transaction, string prefix, DateTime date)
        {
            string dailyPrefix = prefix + date.ToString("yyMMdd", CultureInfo.InvariantCulture) + "-";
            using (var command = new SQLiteCommand(@"SELECT COALESCE(MAX(CAST(substr(no_transaksi_or_sj, length(@prefix)+1) AS INTEGER)),0)+1
FROM (SELECT no_transaksi AS no_transaksi_or_sj FROM tb_panen WHERE no_transaksi LIKE @pattern
UNION ALL SELECT no_surat_jalan AS no_transaksi_or_sj FROM tb_pengiriman WHERE no_surat_jalan LIKE @pattern);", connection, transaction))
            {
                command.Parameters.AddWithValue("@prefix", dailyPrefix);
                command.Parameters.AddWithValue("@pattern", dailyPrefix + "%");
                // Prefix TRX and SJ are unique namespaces; both UNION branches use the prefix filter.
                int next = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
                return dailyPrefix + next.ToString("D3", CultureInfo.InvariantCulture);
            }
        }
    }
}
