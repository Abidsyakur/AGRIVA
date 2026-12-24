using System;
using System.Collections.Generic;
using AGRIVA.Models;
using AGRIVA.Repositories;
using AGRIVA.Services;

namespace AGRIVA.Controllers
{
    /// <summary>Adapter baca master kualitas melalui KualitasService.</summary>
    public class KualitasController
    {
        private readonly KualitasService service;

        public KualitasController() : this(new KualitasService(new KualitasRepository())) { }

        public KualitasController(KualitasRepository repository)
            : this(new KualitasService(repository)) { }

        public KualitasController(KualitasService service)
        {
            if (service == null) throw new ArgumentNullException("service");
            this.service = service;
        }

        public List<Kualitas> AmbilSemua()
        {
            return service.GetAll(SesiPengguna.SaatIni);
        }
    }
}
