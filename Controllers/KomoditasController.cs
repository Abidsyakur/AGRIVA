using System;
using System.Collections.Generic;
using System.Data;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Controllers
{
    /// <summary>Adapter Windows Forms; seluruh aturan komoditas berada pada KomoditasService.</summary>
    public class KomoditasController
    {
        private readonly KomoditasService service;

        public KomoditasController() : this(new KomoditasService(new KomoditasRepository())) { }

        // Constructor lama dipertahankan agar kompatibel dengan pemanggil yang sudah ada.
        public KomoditasController(KomoditasRepository repository)
            : this(new KomoditasService(repository)) { }

        public KomoditasController(KomoditasService service)
        {
            if (service == null) throw new ArgumentNullException("service");
            this.service = service;
        }

        public DataTable AmbilSemua()
        {
            return service.GetAll(SesiPengguna.SaatIni);
        }

        public List<Komoditas> AmbilKomoditasAktif()
        {
            return service.GetActive(SesiPengguna.SaatIni);
        }

        public Komoditas AmbilBerdasarkanId(int id)
        {
            return service.GetById(id, SesiPengguna.SaatIni);
        }

        public void Simpan(Komoditas komoditas)
        {
            service.Save(komoditas, SesiPengguna.SaatIni);
        }

        public void Nonaktifkan(int id)
        {
            service.Deactivate(id, SesiPengguna.SaatIni);
        }
    }
}
