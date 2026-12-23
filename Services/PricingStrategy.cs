using System;

namespace AGRIVA.Services
{
    public interface IPricingStrategy
    {
        decimal CalculateTotal(decimal beratKg, decimal hargaPerKg, decimal persenPenalti);
    }

    /// <summary>Strategi harga kualitas: penalti persentase dan pembulatan rupiah ke atas pada .5.</summary>
    /// <summary>Aturan bersama untuk menentukan apakah harga master diperbarui pada hari berjalan.</summary>
    public static class PricingFreshness
    {
        public static bool IsUpdatedToday(DateTime? updatedAt, DateTime today)
        {
            return updatedAt.HasValue && updatedAt.Value.Date == today.Date;
        }
    }

    public sealed class PercentagePenaltyPricingStrategy : IPricingStrategy
    {
        public decimal CalculateTotal(decimal beratKg, decimal hargaPerKg, decimal persenPenalti)
        {
            if (beratKg <= 0) throw new ArgumentOutOfRangeException("beratKg");
            if (hargaPerKg < 0) throw new ArgumentOutOfRangeException("hargaPerKg");
            if (persenPenalti < 0 || persenPenalti > 100) throw new ArgumentOutOfRangeException("persenPenalti");
            decimal multiplier = 1m - (persenPenalti / 100m);
            return decimal.Round(beratKg * hargaPerKg * multiplier, 0, MidpointRounding.AwayFromZero);
        }
    }
}
