using System;
using System.Data;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Controllers
{
    /// <summary>Adapter Windows Forms; aturan akun dan kredensial berada pada PenggunaService.</summary>
    public class PenggunaController
    {
        private readonly PenggunaService service;

        public PenggunaController() : this(new PenggunaService(new PenggunaRepository())) { }

        // Constructor lama dipertahankan untuk kompatibilitas.
        public PenggunaController(PenggunaRepository repository)
            : this(new PenggunaService(repository)) { }

        public PenggunaController(PenggunaService service)
        {
            if (service == null) throw new ArgumentNullException("service");
            this.service = service;
        }

        public DataTable AmbilSemua()
        {
            return service.GetAll(SesiPengguna.SaatIni);
        }

        public void GantiPasswordSendiri(string passwordLama, string passwordBaru)
        {
            service.ChangeOwnPassword(passwordLama, passwordBaru, SesiPengguna.SaatIni);
        }

        public void ResetPassword(int idPengguna, string passwordBaru)
        {
            service.ResetPassword(idPengguna, passwordBaru, SesiPengguna.SaatIni);
        }

        public string ResetPasswordSementara(int idPengguna)
        {
            return service.ResetPasswordToTemporary(idPengguna, SesiPengguna.SaatIni);
        }

        public void Simpan(Pengguna pengguna)
        {
            service.Save(pengguna, SesiPengguna.SaatIni);
        }
    }
}
