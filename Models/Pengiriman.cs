using System;
using System.Collections.Generic;

namespace AGRIVA.Models
{
    public class MuatanPengirimanItem
    {
        public int IdPanen { get; set; }
        public string NamaKomoditas { get; set; }
        public string NamaPetani { get; set; }
        public string NamaKualitas { get; set; }
        public decimal BeratKg { get; set; }
    }

    public class Pengiriman
    {
        public const string StatusSiapBerangkat = "Siap Berangkat";
        public const string StatusDalamPerjalanan = "Dalam Perjalanan";
        public const string StatusSelesai = "Selesai";

        public int IdPengiriman { get; set; }
        public string NoSuratJalan { get; set; }
        public DateTime TanggalKirim { get; set; }
        public string Tujuan { get; set; }
        public string AlamatTujuan { get; set; }
        public string Catatan { get; set; }
        public int IdPembuat { get; set; }
        public int? IdSupir { get; set; }
        public string NamaSupir { get; set; }
        public string NoKendaraan { get; set; }
        public string StatusPengiriman { get; set; } = StatusSiapBerangkat;
        public DateTime? TanggalBerangkat { get; set; }
        public DateTime? TanggalSelesai { get; set; }
        public List<MuatanPengirimanItem> DaftarMuatan { get; set; } = new List<MuatanPengirimanItem>();
    }
}
