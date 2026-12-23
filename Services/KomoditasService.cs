using System;
using System.Collections.Generic;
using System.Data;
using AGRIVA.Models;
using AGRIVA.Repositories;

namespace AGRIVA.Services
{
    /// <summary>Aturan bisnis master komoditas dan perubahan harga.</summary>
    public sealed class KomoditasService
    {
        private readonly IKomoditasRepository repository;
        private readonly AuthorizationService authorization;

        public KomoditasService(IKomoditasRepository repository)
            : this(repository, new AuthorizationService()) { }

        public KomoditasService(IKomoditasRepository repository, AuthorizationService authorization)
        {
            if (repository == null) throw new ArgumentNullException("repository");
            if (authorization == null) throw new ArgumentNullException("authorization");
            this.repository = repository;
            this.authorization = authorization;
        }

        public DataTable GetAll(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaMaster);
            return repository.GetAll();
        }

        public List<Komoditas> GetActive(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.InputPanen);
            return repository.GetActive();
        }

        public Komoditas GetById(int id, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaMaster);
            if (id <= 0) throw new ArgumentOutOfRangeException("id");
            return repository.GetById(id);
        }

        public void Save(Komoditas komoditas, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaMaster);
            if (komoditas == null) throw new ArgumentNullException("komoditas");
            if (string.IsNullOrWhiteSpace(komoditas.NamaKomoditas)) throw new ArgumentException("Nama produk harus diisi.", "komoditas");
            if (komoditas.HargaPerKg <= 0) throw new ArgumentException("Harga harus berupa angka lebih dari 0.", "komoditas");
            if (komoditas.IsAktif != 0 && komoditas.IsAktif != 1) throw new ArgumentException("Status komoditas tidak valid.", "komoditas");
            if (komoditas.IdKomoditas > 0 && repository.GetById(komoditas.IdKomoditas) == null)
                throw new InvalidOperationException("Komoditas tidak ditemukan.");
            repository.Save(komoditas, actor.IdPengguna);
        }

        public void Deactivate(int id, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaMaster);
            if (id <= 0) throw new ArgumentOutOfRangeException("id");
            if (repository.GetById(id) == null) throw new InvalidOperationException("Komoditas tidak ditemukan.");
            repository.Deactivate(id);
        }
    }
}
