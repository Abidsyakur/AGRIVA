using System;
using AGRIVA.Models;

namespace AGRIVA.Services
{
    public sealed class HargaBasiException : Exception
    {
        public Panen PanenDihitungUlang { get; private set; }
        public PricingSnapshot Snapshot { get; private set; }
        public bool HargaBerubah { get; private set; }
        public bool BelumDiperbaruiHariIni { get; private set; }

        public HargaBasiException(Panen panen, PricingSnapshot snapshot, bool hargaBerubah, bool belumDiperbaruiHariIni)
            : base(BuatPesan(snapshot, hargaBerubah, belumDiperbaruiHariIni))
        {
            PanenDihitungUlang = panen;
            Snapshot = snapshot;
            HargaBerubah = hargaBerubah;
            BelumDiperbaruiHariIni = belumDiperbaruiHariIni;
        }

        private static string BuatPesan(PricingSnapshot snapshot, bool berubah, bool basi)
        {
            string tanggal = snapshot == null || !snapshot.TanggalUpdateHarga.HasValue
                ? "belum tercatat"
                : snapshot.TanggalUpdateHarga.Value.ToString("dd MMMM yyyy HH:mm");
            if (berubah && basi)
                return "Harga/penalti berubah dan harga komoditas belum diperbarui hari ini (pembaruan terakhir: " + tanggal + "). Konfirmasi nilai terbaru sebelum menyimpan.";
            if (berubah)
                return "Harga atau penalti kualitas berubah sejak ditampilkan. Konfirmasi nilai terbaru sebelum menyimpan.";
            return "Harga komoditas belum diperbarui hari ini (pembaruan terakhir: " + tanggal + "). Konfirmasi untuk tetap menggunakan harga saat ini.";
        }
    }
}
