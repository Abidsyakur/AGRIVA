using System;

namespace AGRIVA.Models
{
    /// <summary>Snapshot nota untuk transaksi panen yang telah tersimpan.</summary>
    public sealed class NotaPanen
    {
        public int IdPanen { get; set; }
        public string NoTransaksi { get; set; }
        public DateTime TanggalMasuk { get; set; }
        public string NamaPetani { get; set; }
        public string DesaPetani { get; set; }
        public string TeleponPetani { get; set; }
        public string NamaKomoditas { get; set; }
        public string NamaKualitas { get; set; }
        public decimal BeratKg { get; set; }
        public decimal HargaSaatTransaksi { get; set; }
        public decimal PersenPenalti { get; set; }
        public decimal TotalUang { get; set; }
        public string NamaPetugas { get; set; }
    }
}
