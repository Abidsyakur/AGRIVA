using System;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Controllers
{
    /// <summary>Adapter halaman dashboard; otorisasi dan orkestrasi berada pada DashboardService.</summary>
    public class DashboardController
    {
        private readonly DashboardService service;

        public DashboardController() : this(new DashboardService(new DashboardRepository())) { }

        public DashboardController(DashboardRepository repository)
            : this(new DashboardService(repository)) { }

        public DashboardController(DashboardService service)
        {
            if (service == null) throw new ArgumentNullException("service");
            this.service = service;
        }

        public DashboardStats AmbilStatistik()
        {
            return service.GetStats(SesiPengguna.SaatIni);
        }
    }
}
