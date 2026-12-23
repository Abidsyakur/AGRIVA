using System;
using System.Collections.Generic;
using AGRIVA.Models;
using AGRIVA.Repositories;

namespace AGRIVA.Services
{
    /// <summary>Service baca master kualitas untuk proses input panen.</summary>
    public sealed class KualitasService
    {
        private readonly IKualitasRepository repository;
        private readonly AuthorizationService authorization;

        public KualitasService(IKualitasRepository repository)
            : this(repository, new AuthorizationService()) { }

        public KualitasService(IKualitasRepository repository, AuthorizationService authorization)
        {
            if (repository == null) throw new ArgumentNullException("repository");
            if (authorization == null) throw new ArgumentNullException("authorization");
            this.repository = repository;
            this.authorization = authorization;
        }

        public List<Kualitas> GetAll(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.InputPanen);
            return repository.GetAll();
        }
    }
}
