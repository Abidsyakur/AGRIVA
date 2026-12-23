using System;
using AGRIVA.Models;

namespace AGRIVA.Services
{
    public enum AppPermission
    {
        LihatDashboard,
        KelolaMaster,
        KelolaPetani,
        InputPanen,
        BatalkanPanen,
        BatalkanPanenSendiri,
        BuatSuratJalan,
        LihatLaporan,
        BackupDb,
        KelolaPengguna,
        GantiPasswordSendiri
    }

    /// <summary>Otorisasi berbasis ID role, bukan teks role dari tampilan.</summary>
    public class AuthorizationService
    {
        public bool HasPermission(Pengguna pengguna, AppPermission permission)
        {
            if (pengguna == null || pengguna.IsAktif != 1) return false;
            int role = pengguna.IdRole;
            switch (permission)
            {
                case AppPermission.LihatDashboard: return role == 1 || role == 2;
                case AppPermission.KelolaMaster: return role == 1;
                case AppPermission.KelolaPetani: return role == 1 || role == 2;
                case AppPermission.InputPanen: return role == 1 || role == 2;
                case AppPermission.BatalkanPanen: return role == 1;
                case AppPermission.BatalkanPanenSendiri: return role == 2;
                case AppPermission.BuatSuratJalan: return role == 1 || role == 3;
                case AppPermission.LihatLaporan: return role == 1;
                case AppPermission.BackupDb: return role == 1;
                case AppPermission.KelolaPengguna: return role == 1;
                case AppPermission.GantiPasswordSendiri: return role == 1 || role == 2 || role == 3;
                default: return false;
            }
        }

        public void Demand(Pengguna pengguna, AppPermission permission)
        {
            if (!HasPermission(pengguna, permission))
                throw new UnauthorizedAccessException("Akun tidak memiliki izin untuk operasi ini.");
        }

        public static Pengguna CurrentUser { get { return SesiPengguna.SaatIni; } }
    }
}
