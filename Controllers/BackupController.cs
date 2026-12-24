using System;
using AGRIVA.Models;
using AGRIVA.Services;

namespace AGRIVA.Controllers
{
    /// <summary>Adapter UI untuk BackupService.</summary>
    public class BackupController
    {
        private readonly BackupService service;

        public BackupController() : this(new BackupService()) { }

        public BackupController(AuthorizationService authorization)
            : this(new BackupService(authorization)) { }

        public BackupController(BackupService service)
        {
            if (service == null) throw new ArgumentNullException("service");
            this.service = service;
        }

        public void BackupDatabase(string sourcePath, string destinationPath, Pengguna actor)
        {
            service.BackupDatabase(sourcePath, destinationPath, actor);
        }
    }
}
