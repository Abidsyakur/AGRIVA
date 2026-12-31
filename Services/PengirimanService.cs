using System;
using System.Collections.Generic;
using AGRIVA.Models;
using AGRIVA.Repositories;

namespace AGRIVA.Services
{
    /// <summary>Business rules tugas pengiriman dan pembaruan status perjalanan Supir.</summary>
    public sealed class PengirimanService
    {
        private readonly IPengirimanRepository repository;
        private readonly AuthorizationService authorization;

        public PengirimanService(IPengirimanRepository repository)
            : this(repository, new AuthorizationService()) { }

        public PengirimanService(IPengirimanRepository repository, AuthorizationService authorization)
        {
            this.repository = repository ?? throw new ArgumentNullException("repository");
            this.authorization = authorization ?? throw new ArgumentNullException("authorization");
        }

        public List<Pengiriman> GetDriverShipments(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.LihatDashboardSupir);
            return repository.GetByDriver(actor.IdPengguna);
        }

        public Pengiriman GetShipmentDetail(int idPengiriman, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.BuatSuratJalan);
            if (idPengiriman <= 0) throw new ArgumentOutOfRangeException("idPengiriman");
            return repository.GetById(idPengiriman);
        }

        public void StartDeparture(int idPengiriman, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.UpdateStatusPengiriman);
            if (idPengiriman <= 0) throw new ArgumentOutOfRangeException("idPengiriman");
            repository.UpdateStatus(idPengiriman, actor.IdPengguna,
                Pengiriman.StatusSiapBerangkat, Pengiriman.StatusDalamPerjalanan, DateTime.Now);
        }

        public void MarkDelivered(int idPengiriman, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.UpdateStatusPengiriman);
            if (idPengiriman <= 0) throw new ArgumentOutOfRangeException("idPengiriman");
            repository.UpdateStatus(idPengiriman, actor.IdPengguna,
                Pengiriman.StatusDalamPerjalanan, Pengiriman.StatusSelesai, DateTime.Now);
        }
    }
}
