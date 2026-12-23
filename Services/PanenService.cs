using System;
using System.Collections.Generic;
using System.Data;
using AGRIVA.Models;
using AGRIVA.Repositories;

namespace AGRIVA.Services
{
    /// <summary>Business rules untuk input panen, pembatalan, laporan, dan surat jalan.</summary>
    public class PanenService
    {
        private readonly IPanenRepository repository;
        private readonly AuthorizationService authorization;
        private readonly IPricingStrategy pricingStrategy;

        public PanenService(IPanenRepository repository)
            : this(repository, new AuthorizationService(), new PercentagePenaltyPricingStrategy()) { }

        public PanenService(IPanenRepository repository, AuthorizationService authorization, IPricingStrategy pricingStrategy)
        {
            this.repository = repository ?? throw new ArgumentNullException("repository");
            this.authorization = authorization ?? throw new ArgumentNullException("authorization");
            this.pricingStrategy = pricingStrategy ?? throw new ArgumentNullException("pricingStrategy");
        }

        public void Save(Panen panen, Pengguna actor, bool confirmLatestPrice)
        {
            authorization.Demand(actor, AppPermission.InputPanen);
            if (panen == null) throw new ArgumentNullException("panen");
            if (panen.IdPetani <= 0 || panen.IdKomoditas <= 0 || panen.IdKualitas <= 0)
                throw new ArgumentException("Petani, komoditas, dan kualitas wajib dipilih.");
            if (panen.BeratKg <= 0) throw new ArgumentException("Berat panen harus lebih dari nol.");

            PricingSnapshot latest = repository.GetPricingSnapshot(panen.IdKomoditas, panen.IdKualitas);
            bool changed = Convert.ToDecimal(panen.HargaSaatTransaksi) != latest.HargaPerKg ||
                           Convert.ToDecimal(panen.PersenPenalti) != Convert.ToDecimal(latest.PersenPenalti);
            bool notUpdatedToday = !PricingFreshness.IsUpdatedToday(latest.TanggalUpdateHarga, DateTime.Today);

            decimal total = pricingStrategy.CalculateTotal(Convert.ToDecimal(panen.BeratKg), latest.HargaPerKg,
                Convert.ToDecimal(latest.PersenPenalti));
            panen.HargaSaatTransaksi = latest.HargaPerKg;
            panen.PersenPenalti = latest.PersenPenalti;
            panen.TotalUang = Convert.ToDouble(total);
            panen.IdPetugas = actor.IdPengguna;
            panen.IdStatusBarang = 1;

            if ((changed || notUpdatedToday) && !confirmLatestPrice)
                throw new HargaBasiException(panen, latest, changed, notUpdatedToday);
            repository.Insert(panen);
        }

        public NotaPanen GetReceipt(int idPanen, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.InputPanen);
            if (idPanen <= 0) throw new ArgumentOutOfRangeException("idPanen");
            return repository.GetNotaById(idPanen);
        }

        public DataTable GetSetoran(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.InputPanen);
            return repository.GetAllForSetoran();
        }

        public DataTable GetMuatan(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.BuatSuratJalan);
            return repository.GetAllForMuatan();
        }

        public DataTable GetLaporan(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.LihatLaporan);
            return repository.GetAllForLaporan(null, null, null);
        }

        public void Cancel(int idPanen, string reason, Pengguna actor)
        {
            if (idPanen <= 0) throw new ArgumentException("Transaksi tidak valid.", "idPanen");
            if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Alasan pembatalan wajib diisi.", "reason");
            if (actor == null) throw new UnauthorizedAccessException("Sesi pengguna tidak valid.");
            if (actor.IdRole == 1) authorization.Demand(actor, AppPermission.BatalkanPanen);
            else if (actor.IdRole == 2) authorization.Demand(actor, AppPermission.BatalkanPanenSendiri);
            else throw new UnauthorizedAccessException("Role tidak memiliki izin membatalkan transaksi.");
            repository.Cancel(idPanen, reason, actor);
        }

        public Pengiriman CreateShipment(IEnumerable<int> ids, string destination, string address, string note, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.BuatSuratJalan);
            return repository.CreateShipment(ids, destination, address, note, actor);
        }
    }
}
