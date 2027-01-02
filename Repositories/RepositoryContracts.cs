using System;
using System.Collections.Generic;
using System.Data;
using AGRIVA.Models;

namespace AGRIVA.Repositories
{
    /// <summary>Kontrak data access agar service tidak bergantung pada implementasi SQLite.</summary>
    public interface IPetaniRepository
    {
        DataTable GetAll();
        List<Petani> GetActive();
        int? GetActiveFlag(int idPetani);
        void Save(Petani petani);
    }

    public interface IKomoditasRepository
    {
        DataTable GetAll();
        List<Komoditas> GetActive();
        Komoditas GetById(int id);
        void Save(Komoditas komoditas, int idPengubahHarga);
        void Deactivate(int id);
    }

    public interface IPenggunaRepository
    {
        Pengguna GetByUsername(string username);
        DataTable GetAll();
        void Add(Pengguna pengguna, string initialPassword);
        void Update(Pengguna pengguna);
        void ChangePassword(int idPengguna, string newPassword);
    }

    public interface IDashboardRepository
    {
        DashboardStats GetStats();
    }

    public interface IKualitasRepository
    {
        List<Kualitas> GetAll();
    }

    public interface ILaporanRepository
    {
        DataTable GetAllForLaporan(DateTime? tanggalDari, DateTime? tanggalSampai, int? idStatusBarang);
        DateTime? GetEarliestTransactionDate();
    }

    public interface IPanenRepository : ILaporanRepository
    {
        PricingSnapshot GetPricingSnapshot(int idKomoditas, int idKualitas);
        NotaPanen GetNotaById(int idPanen);
        void Insert(Panen panen);
        DataTable GetAllForSetoran();
        DataTable GetAllForMuatan();
        void Cancel(int idPanen, string reason, Pengguna actor);
        Pengiriman CreateShipment(IEnumerable<int> selectedIds, string destination, string address, string note, Pengguna actor);
    }

    public interface IPengirimanRepository
    {
        List<Pengiriman> GetByDriver(int idSupir);
        Pengiriman GetById(int idPengiriman);
        void UpdateStatus(int idPengiriman, int idSupir,
            string expectedCurrentStatus, string nextStatus,
            DateTime timestamp);
    }
}
