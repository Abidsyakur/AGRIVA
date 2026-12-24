using System;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Controllers
{
    /// <summary>Adapter login; proses verifikasi kredensial berada pada AuthenticationService.</summary>
    public class LoginController
    {
        private readonly AuthenticationService service;

        public LoginController() : this(new AuthenticationService(new PenggunaRepository())) { }

        // Constructor lama dipertahankan agar pemanggil yang sudah ada tetap kompatibel.
        public LoginController(PenggunaRepository repository)
            : this(new AuthenticationService(repository)) { }

        public LoginController(AuthenticationService service)
        {
            if (service == null) throw new ArgumentNullException("service");
            this.service = service;
        }

        public Pengguna Masuk(string username, string password)
        {
            return service.Authenticate(username, password);
        }
    }
}
