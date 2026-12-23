using System;
using System.Data;
using System.Collections.Generic;
using System.Linq;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Controllers
{
    /// <summary>Controller kompatibilitas antara Windows Forms dan business service panen.</summary>
    public class PanenController
    {
        private readonly PanenService service;
        private readonly LaporanService laporanService;

        public PanenController() : this(new PanenRepository()) { }

        public PanenController(PanenRepository repository)
            : this(new PanenService(repository), new LaporanService(repository)) { }

        public PanenController(PanenService service, LaporanService laporanService)
        {
            if (service == null) throw new ArgumentNullException("service");
            if (laporanService == null) throw new ArgumentNullException("laporanService");
            this.service = service;
            this.laporanService = laporanService;
        }

        public void Simpan(Panen panen) { Simpan(panen, false); }

        public void Simpan(Panen panen, bool konfirmasiHargaTerbaru)
        {
            if (panen == null) throw new ArgumentNullException("panen");
            if (panen.IdPetani <= 0 || panen.IdKomoditas <= 0 || panen.IdKualitas <= 0)
                throw new ArgumentException("Petani, komoditas, dan kualitas wajib dipilih.");
            if (panen.BeratKg <= 0) throw new ArgumentException("Berat panen harus lebih dari nol.");
            service.Save(panen, SesiPengguna.SaatIni, konfirmasiHargaTerbaru);
        }

        public DataTable AmbilRiwayatSetoran() { return service.GetSetoran(SesiPengguna.SaatIni); }
        public NotaPanen AmbilNota(int idPanen) { return service.GetReceipt(idPanen, SesiPengguna.SaatIni); }
        public DataTable AmbilDataMuatan() { return AmbilDataMuatan(SesiPengguna.SaatIni); }
        public DataTable AmbilDataMuatan(Pengguna pengguna) { return service.GetMuatan(pengguna); }
        public DataTable AmbilDataLaporan() { return AmbilDataLaporan(SesiPengguna.SaatIni); }
        public DataTable AmbilDataLaporan(Pengguna pengguna)
        {
            return laporanService.Get(pengguna, null, null, null);
        }
        public DataTable AmbilDataLaporan(Pengguna pengguna, DateTime? tanggalDari, DateTime? tanggalSampai, int? idStatusBarang)
        {
            return laporanService.Get(pengguna, tanggalDari, tanggalSampai, idStatusBarang);
        }

        public int EksporLaporanCsv(string destinationPath, DateTime? tanggalDari, DateTime? tanggalSampai, int? idStatusBarang)
        {
            return laporanService.ExportCsv(destinationPath, tanggalDari, tanggalSampai, idStatusBarang, SesiPengguna.SaatIni);
        }

        public DateTime? AmbilTanggalTransaksiPertama(Pengguna pengguna)
        {
            return laporanService.GetEarliestTransactionDate(pengguna);
        }

        public void Batalkan(int idPanen)
        {
            Batalkan(idPanen, "", SesiPengguna.SaatIni);
        }

        public void Batalkan(int idPanen, string alasan, Pengguna pelaku)
        {
            service.Cancel(idPanen, alasan, pelaku);
        }

        public Pengiriman BuatSuratJalan(IEnumerable<int> ids, string tujuan, string alamatTujuan, string catatan, Pengguna pembuat)
        {
            return service.CreateShipment(ids, tujuan, alamatTujuan, catatan, pembuat);
        }

        // Legacy API retained for frontend compile compatibility; a status-only update is no longer permitted.
        public void TandaiTerkirim(IEnumerable<int> ids)
        {
            if (ids == null) throw new ArgumentNullException("ids");
            List<int> list = ids.ToList();
            if (list.Count == 0) throw new ArgumentException("Pilih minimal satu muatan.", "ids");
            if (list.Any(id => id <= 0)) throw new ArgumentException("ID muatan tidak valid.", "ids");
            throw new InvalidOperationException("Surat jalan harus dibuat dengan tujuan dan alamat tujuan.");
        }
    }
}
