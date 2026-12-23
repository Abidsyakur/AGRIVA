using System;

namespace AGRIVA.Models
{
    public class Pengiriman
    {
        public int IdPengiriman { get; set; }
        public string NoSuratJalan { get; set; }
        public DateTime TanggalKirim { get; set; }
        public string Tujuan { get; set; }
        public string AlamatTujuan { get; set; }
        public string Catatan { get; set; }
        public int IdPembuat { get; set; }
    }
}
