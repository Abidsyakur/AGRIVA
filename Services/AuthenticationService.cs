using System;
using System.Diagnostics;

using AGRIVA.Models;
using AGRIVA.Repositories;

namespace AGRIVA.Services
{
    /// <summary>Autentikasi username/password dan pemetaan role berdasarkan ID referensi.</summary>
    public sealed class AuthenticationService
    {
        private readonly IPenggunaRepository repository;

        public AuthenticationService(IPenggunaRepository repository)
        {
            if (repository == null) throw new ArgumentNullException("repository");
            this.repository = repository;
        }

        public Pengguna Authenticate(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password)) return null;

            string requestedUsername = username.Trim();
            Pengguna pengguna = repository.GetByUsername(requestedUsername);
            if (pengguna == null)
            {
                Debug.WriteLine("[AGRIVA AUTH] Login gagal: username tidak ditemukan. DB=" + global::AGRIVA.Koneksi.DatabasePath + "; username=" + requestedUsername);
                return null;
            }

            // Fail closed: hasil lookup harus menunjuk tepat ke username yang diminta.
            if (!string.Equals(pengguna.Username, requestedUsername, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Identitas akun hasil pencarian tidak cocok dengan username yang dimasukkan. Periksa database AGRIVA.");
            if (pengguna.IdPengguna <= 0 || pengguna.IsAktif != 1 || pengguna.IdRole < 1 || pengguna.IdRole > 3) return null;
            if (!PasswordHasher.Verify(password, pengguna.PasswordHash)) return null;

            pengguna.Peran = RoleNameFromId(pengguna.IdRole);
            Debug.WriteLine(string.Format("[AGRIVA AUTH] Login berhasil: DB={0}; requested={1}; resolved={2}; userId={3}; name={4}; roleId={5}; role={6}; active={7}",
                global::AGRIVA.Koneksi.DatabasePath, requestedUsername, pengguna.Username, pengguna.IdPengguna, pengguna.NamaLengkap,
                pengguna.IdRole, pengguna.Peran, pengguna.IsAktif));

            // Session hanya menerima identitas; data rahasia tidak dibawa keluar dari autentikasi.
            pengguna.PasswordHash = null;
            pengguna.Salt = null;
            pengguna.Iterasi = 0;
            pengguna.TanggalUbahKredensial = null;
            return pengguna;
        }

        private static string RoleNameFromId(int idRole)
        {
            switch (idRole)
            {
                case 1: return "Admin";
                case 2: return "Petugas Gudang";
                case 3: return "Supir";
                default: return "Role tidak valid";
            }
        }
    }
}
