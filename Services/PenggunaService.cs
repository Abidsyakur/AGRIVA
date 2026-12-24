using System;
using System.Data;
using AGRIVA.Models;
using AGRIVA.Repositories;

namespace AGRIVA.Services
{
    /// <summary>Aturan bisnis akun, role, reset password, dan ganti password sendiri.</summary>
    public sealed class PenggunaService
    {
        // UI manajemen pengguna saat ini belum menyediakan input password awal.
        // Pertahankan kredensial awal yang sudah berlaku agar kontrak frontend tidak berubah.
        public const string InitialPassword = "12345";

        private readonly IPenggunaRepository repository;
        private readonly AuthorizationService authorization;

        public PenggunaService(IPenggunaRepository repository)
            : this(repository, new AuthorizationService()) { }

        public PenggunaService(IPenggunaRepository repository, AuthorizationService authorization)
        {
            if (repository == null) throw new ArgumentNullException("repository");
            if (authorization == null) throw new ArgumentNullException("authorization");
            this.repository = repository;
            this.authorization = authorization;
        }

        public DataTable GetAll(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaPengguna);
            return repository.GetAll();
        }

        public void Save(Pengguna pengguna, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaPengguna);
            if (pengguna == null) throw new ArgumentNullException("pengguna");
            if (string.IsNullOrWhiteSpace(pengguna.NamaLengkap)) throw new ArgumentException("Nama lengkap wajib diisi.", "pengguna");
            if (string.IsNullOrWhiteSpace(pengguna.Username)) throw new ArgumentException("Nama pengguna wajib diisi.", "pengguna");
            if (pengguna.IdRole < 1 || pengguna.IdRole > 3) throw new ArgumentException("Peran pengguna tidak valid.", "pengguna");
            if (pengguna.IsAktif != 0 && pengguna.IsAktif != 1) throw new ArgumentException("Status pengguna tidak valid.", "pengguna");

            if (pengguna.IdPengguna <= 0) repository.Add(pengguna, InitialPassword);
            else repository.Update(pengguna);
        }

        public void ResetPassword(int idPengguna, string passwordBaru, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaPengguna);
            if (idPengguna <= 0) throw new ArgumentOutOfRangeException("idPengguna");
            ValidatePassword(passwordBaru, "passwordBaru");
            repository.ChangePassword(idPengguna, passwordBaru);
        }

        public string ResetPasswordToTemporary(int idPengguna, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.KelolaPengguna);
            if (idPengguna <= 0) throw new ArgumentOutOfRangeException("idPengguna");
            string temporaryPassword = TemporaryPasswordGenerator.Generate();
            repository.ChangePassword(idPengguna, temporaryPassword);
            return temporaryPassword;
        }

        public void ChangeOwnPassword(string passwordLama, string passwordBaru, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.GantiPasswordSendiri);
            ValidatePassword(passwordLama, "passwordLama");
            ValidatePassword(passwordBaru, "passwordBaru");

            Pengguna stored = repository.GetByUsername(actor.Username);
            if (stored == null || stored.IdPengguna != actor.IdPengguna ||
                !PasswordHasher.Verify(passwordLama, stored.PasswordHash))
                throw new UnauthorizedAccessException("Password lama tidak sesuai.");

            repository.ChangePassword(actor.IdPengguna, passwordBaru);
            actor.PasswordHash = null;
            actor.Salt = null;
            actor.Iterasi = 0;
            actor.TanggalUbahKredensial = null;
        }

        private static void ValidatePassword(string password, string parameterName)
        {
            if (string.IsNullOrEmpty(password)) throw new ArgumentException("Password wajib diisi.", parameterName);
        }
    }
}
