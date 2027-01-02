using System;
using System.Collections.Generic;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Controllers
{
    /// <summary>Adapter Windows Forms untuk fitur Dashboard Supir dan Status Pengiriman.</summary>
    public class PengirimanController
    {
        private readonly PengirimanService service;

        public PengirimanController() : this(new PengirimanService(new PengirimanRepository())) { }

        public PengirimanController(IPengirimanRepository repository)
            : this(new PengirimanService(repository)) { }

        public PengirimanController(PengirimanService service)
        {
            this.service = service ?? throw new ArgumentNullException("service");
        }

        public List<Pengiriman> AmbilTugasSupir(Pengguna supir)
        {
            return service.GetDriverShipments(supir);
        }

        public Pengiriman AmbilDetail(int idPengiriman, Pengguna actor)
        {
            return service.GetShipmentDetail(idPengiriman, actor);
        }

        public void MulaiBerangkat(int idPengiriman, Pengguna supir)
        {
            service.StartDeparture(idPengiriman, supir);
        }

        public void TandaiSelesai(int idPengiriman, Pengguna supir)
        {
            service.MarkDelivered(idPengiriman, supir);
        }
    }
}
