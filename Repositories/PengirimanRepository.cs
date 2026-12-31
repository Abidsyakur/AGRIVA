using System;
using System.Collections.Generic;
using System.Globalization;
using MySqlConnector;
using AGRIVA.Data;
using AGRIVA.Models;

namespace AGRIVA.Repositories
{
    /// <summary>Akses data tugas pengiriman dan pembaruan status perjalanan supir pada MySQL.</summary>
    public class PengirimanRepository : IPengirimanRepository
    {
        public List<Pengiriman> GetByDriver(int idSupir)
        {
            const string shipmentSql = @"SELECT s.id_pengiriman, s.no_surat_jalan, s.tgl_kirim, s.tujuan, s.alamat_tujuan,
       s.catatan, s.id_pembuat, s.id_supir, u.nama_lengkap AS nama_supir,
       s.no_kendaraan, s.status_pengiriman, s.tgl_berangkat, s.tgl_selesai
FROM tb_pengiriman s
LEFT JOIN tb_pengguna u ON u.id_pengguna = s.id_supir
WHERE s.id_supir = @supir
ORDER BY s.tgl_kirim DESC, s.id_pengiriman DESC;";

            const string itemSql = @"SELECT p.id_pengiriman, p.id_panen, k.nama_komoditas, pt.nama_petani, q.nama_kualitas, p.berat_kg
FROM tb_panen p
JOIN tb_pengiriman s ON s.id_pengiriman = p.id_pengiriman
JOIN tb_komoditas k ON k.id_komoditas = p.id_komoditas
JOIN tb_petani pt ON pt.id_petani = p.id_petani
JOIN tb_kualitas q ON q.id_kualitas = p.id_kualitas
WHERE s.id_supir = @supir
ORDER BY p.id_panen ASC;";

            var list = new List<Pengiriman>();
            var map = new Dictionary<int, Pengiriman>();

            using (var connection = Koneksi.GetConnection())
            {
                connection.Open();
                using (var command = new MySqlCommand(shipmentSql, connection))
                {
                    command.Parameters.AddWithValue("@supir", idSupir);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            Pengiriman shipment = ReadShipment(reader);
                            list.Add(shipment);
                            map[shipment.IdPengiriman] = shipment;
                        }
                    }
                }

                if (list.Count == 0) return list;

                using (var itemCommand = new MySqlCommand(itemSql, connection))
                {
                    itemCommand.Parameters.AddWithValue("@supir", idSupir);
                    using (var reader = itemCommand.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int shipmentId = Convert.ToInt32(reader["id_pengiriman"]);
                            Pengiriman target;
                            if (map.TryGetValue(shipmentId, out target))
                            {
                                target.DaftarMuatan.Add(ReadItem(reader));
                            }
                        }
                    }
                }
            }

            return list;
        }

        public Pengiriman GetById(int idPengiriman)
        {
            const string shipmentSql = @"SELECT s.id_pengiriman, s.no_surat_jalan, s.tgl_kirim, s.tujuan, s.alamat_tujuan,
       s.catatan, s.id_pembuat, s.id_supir, u.nama_lengkap AS nama_supir,
       s.no_kendaraan, s.status_pengiriman, s.tgl_berangkat, s.tgl_selesai
FROM tb_pengiriman s
LEFT JOIN tb_pengguna u ON u.id_pengguna = s.id_supir
WHERE s.id_pengiriman = @id;";

            const string itemSql = @"SELECT p.id_panen, k.nama_komoditas, pt.nama_petani, q.nama_kualitas, p.berat_kg
FROM tb_panen p
JOIN tb_komoditas k ON k.id_komoditas = p.id_komoditas
JOIN tb_petani pt ON pt.id_petani = p.id_petani
JOIN tb_kualitas q ON q.id_kualitas = p.id_kualitas
WHERE p.id_pengiriman = @id
ORDER BY p.id_panen ASC;";

            using (var connection = Koneksi.GetConnection())
            {
                connection.Open();
                Pengiriman shipment = null;
                using (var command = new MySqlCommand(shipmentSql, connection))
                {
                    command.Parameters.AddWithValue("@id", idPengiriman);
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        shipment = ReadShipment(reader);
                    }
                }

                using (var itemCommand = new MySqlCommand(itemSql, connection))
                {
                    itemCommand.Parameters.AddWithValue("@id", idPengiriman);
                    using (var reader = itemCommand.ExecuteReader())
                    {
                        while (reader.Read())
                            shipment.DaftarMuatan.Add(ReadItem(reader));
                    }
                }

                return shipment;
            }
        }

        public void UpdateStatus(int idPengiriman, int idSupir, string expectedCurrentStatus, string nextStatus, DateTime timestamp)
        {
            using (var unit = new MySqlUnitOfWork())
            {
                int? assignedDriver;
                string currentStatus;
                using (var check = new MySqlCommand(
                    "SELECT id_supir, status_pengiriman FROM tb_pengiriman WHERE id_pengiriman=@id FOR UPDATE;",
                    unit.Connection, unit.Transaction))
                {
                    check.Parameters.AddWithValue("@id", idPengiriman);
                    using (var reader = check.ExecuteReader())
                    {
                        if (!reader.Read())
                            throw new InvalidOperationException("Data pengiriman tidak ditemukan.");
                        assignedDriver = reader["id_supir"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["id_supir"]);
                        currentStatus = Convert.ToString(reader["status_pengiriman"]);
                    }
                }

                if (!assignedDriver.HasValue || assignedDriver.Value != idSupir)
                    throw new UnauthorizedAccessException("Pengiriman ini bukan tugas akun Supir yang sedang masuk.");

                if (!string.Equals(currentStatus, expectedCurrentStatus, StringComparison.Ordinal))
                    throw new InvalidOperationException("Status pengiriman saat ini (" + currentStatus + ") tidak dapat diubah ke " + nextStatus + ".");

                string updateSql = string.Equals(nextStatus, Pengiriman.StatusDalamPerjalanan, StringComparison.Ordinal)
                    ? "UPDATE tb_pengiriman SET status_pengiriman=@next, tgl_berangkat=@ts WHERE id_pengiriman=@id AND id_supir=@supir AND status_pengiriman=@expected;"
                    : "UPDATE tb_pengiriman SET status_pengiriman=@next, tgl_selesai=@ts WHERE id_pengiriman=@id AND id_supir=@supir AND status_pengiriman=@expected;";

                using (var update = new MySqlCommand(updateSql, unit.Connection, unit.Transaction))
                {
                    update.Parameters.AddWithValue("@next", nextStatus);
                    update.Parameters.AddWithValue("@ts", timestamp);
                    update.Parameters.AddWithValue("@id", idPengiriman);
                    update.Parameters.AddWithValue("@supir", idSupir);
                    update.Parameters.AddWithValue("@expected", expectedCurrentStatus);
                    if (update.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("Status pengiriman berubah secara bersamaan. Muat ulang dashboard.");
                }

                unit.Commit();
            }
        }

        private static Pengiriman ReadShipment(MySqlDataReader reader)
        {
            return new Pengiriman
            {
                IdPengiriman = Convert.ToInt32(reader["id_pengiriman"]),
                NoSuratJalan = Convert.ToString(reader["no_surat_jalan"]),
                TanggalKirim = Convert.ToDateTime(reader["tgl_kirim"], CultureInfo.InvariantCulture),
                Tujuan = Convert.ToString(reader["tujuan"]),
                AlamatTujuan = Convert.ToString(reader["alamat_tujuan"]),
                Catatan = reader["catatan"] == DBNull.Value ? null : Convert.ToString(reader["catatan"]),
                IdPembuat = Convert.ToInt32(reader["id_pembuat"]),
                IdSupir = reader["id_supir"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["id_supir"]),
                NamaSupir = reader["nama_supir"] == DBNull.Value ? "-" : Convert.ToString(reader["nama_supir"]),
                NoKendaraan = reader["no_kendaraan"] == DBNull.Value ? string.Empty : Convert.ToString(reader["no_kendaraan"]),
                StatusPengiriman = reader["status_pengiriman"] == DBNull.Value
                    ? Pengiriman.StatusSiapBerangkat
                    : Convert.ToString(reader["status_pengiriman"]),
                TanggalBerangkat = reader["tgl_berangkat"] == DBNull.Value
                    ? (DateTime?)null
                    : Convert.ToDateTime(reader["tgl_berangkat"], CultureInfo.InvariantCulture),
                TanggalSelesai = reader["tgl_selesai"] == DBNull.Value
                    ? (DateTime?)null
                    : Convert.ToDateTime(reader["tgl_selesai"], CultureInfo.InvariantCulture)
            };
        }

        private static MuatanPengirimanItem ReadItem(MySqlDataReader reader)
        {
            return new MuatanPengirimanItem
            {
                IdPanen = Convert.ToInt32(reader["id_panen"]),
                NamaKomoditas = Convert.ToString(reader["nama_komoditas"]),
                NamaPetani = Convert.ToString(reader["nama_petani"]),
                NamaKualitas = Convert.ToString(reader["nama_kualitas"]),
                BeratKg = Convert.ToDecimal(reader["berat_kg"], CultureInfo.InvariantCulture)
            };
        }
    }
}
