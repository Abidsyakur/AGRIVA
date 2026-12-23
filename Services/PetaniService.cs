using System;
using System.Collections.Generic;
using System.Data;
using AGRIVA.Models;
using AGRIVA.Repositories;

namespace AGRIVA.Services
{
    /// <summary>Aturan bisnis pengelolaan petani untuk Admin dan Gudang.</summary>
    public sealed class PetaniService
    {
        private readonly IPetaniRepository repository;
        private readonly AuthorizationService authorization;

        public PetaniService(IPetaniRepository repository)
            : this(repository, new AuthorizationService()) { }

        public PetaniService(IPetaniRepository repository, AuthorizationService authorization)
        {
            if (repository == null) throw new ArgumentNullException("repository");
            if (authorization == null) throw new ArgumentNullException("authorization");
            this.repository = repository;
            this.authorization = authorization;
        }

        public DataTable GetAll(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaPetani);
            return repository.GetAll();
        }

        public List<Petani> GetActive(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaPetani);
            return repository.GetActive();
        }

        public void Save(Petani petani, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaPetani);
            if (petani == null) throw new ArgumentNullException("petani");
            if (string.IsNullOrWhiteSpace(petani.NamaPetani)) throw new ArgumentException("Nama petani harus diisi.", "petani");
            if (petani.IsAktif != 0 && petani.IsAktif != 1) throw new ArgumentException("Status aktif petani tidak valid.", "petani");
            if (petani.IdPetani <= 0 && actor.IdRole == 2 && petani.IsAktif != 1)
                throw new UnauthorizedAccessException("Gudang hanya dapat mendaftarkan petani dengan status aktif.");

            if (petani.IdPetani > 0)
            {
                int? currentFlag = repository.GetActiveFlag(petani.IdPetani);
                if (!currentFlag.HasValue) throw new InvalidOperationException("Data petani tidak ditemukan.");
                if (actor.IdRole == 2 && currentFlag.Value != petani.IsAktif)
                    throw new UnauthorizedAccessException("Gudang tidak memiliki izin mengubah status aktif petani.");
            }
            repository.Save(petani);
        }
    }
}
