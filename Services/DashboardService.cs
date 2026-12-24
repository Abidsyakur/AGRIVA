using System;
using AGRIVA.Models;
using AGRIVA.Repositories;

namespace AGRIVA.Services
{
    /// <summary>Service ringkasan dashboard untuk Admin dan Gudang.</summary>
    public sealed class DashboardService
    {
        private readonly IDashboardRepository repository;
        private readonly AuthorizationService authorization;

        public DashboardService(IDashboardRepository repository)
            : this(repository, new AuthorizationService()) { }

        public DashboardService(IDashboardRepository repository, AuthorizationService authorization)
        {
            if (repository == null) throw new ArgumentNullException("repository");
            if (authorization == null) throw new ArgumentNullException("authorization");
            this.repository = repository;
            this.authorization = authorization;
        }

        public DashboardStats GetStats(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.LihatDashboard);
            return repository.GetStats();
        }
    }
}
