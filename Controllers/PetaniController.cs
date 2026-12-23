using System;
using System.Collections.Generic;
using System.Data;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Controllers
{
    /// <summary>Adapter Windows Forms; seluruh aturan petani berada pada PetaniService.</summary>
    public class PetaniController
    {
        private readonly PetaniService service;

        public PetaniController() : this(new PetaniService(new PetaniRepository())) { }

        // Constructor lama dipertahankan agar pemanggil/test yang sudah ada tetap kompatibel.
        public PetaniController(PetaniRepository repository)
            : this(new PetaniService(repository)) { }

        public PetaniController(PetaniService service)
        {
            if (service == null) throw new ArgumentNullException("service");
            this.service = service;
        }

        public DataTable GetDataPetani()
        {
            return service.GetAll(SesiPengguna.SaatIni);
        }

        public List<Petani> AmbilPetaniAktif()
        {
            return service.GetActive(SesiPengguna.SaatIni);
        }

        public void SimpanPetani(Petani petani)
        {
            service.Save(petani, SesiPengguna.SaatIni);
        }
    }
}
