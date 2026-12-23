using System;

namespace AGRIVA.Models
{
    public class PricingSnapshot
    {
        public int IdKomoditas { get; set; }
        public int IdKualitas { get; set; }
        public int HargaPerKg { get; set; }
        public double PersenPenalti { get; set; }
        public string NamaKomoditas { get; set; }
        public string NamaKualitas { get; set; }
        public DateTime? TanggalUpdateHarga { get; set; }
    }
}
