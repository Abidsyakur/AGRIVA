using System;
using System.Data;
using AGRIVA.Models;
using AGRIVA.Repositories;

namespace AGRIVA.Services
{
    /// <summary>Service laporan transaksi; filter dan otorisasi dijalankan sebelum data dikembalikan.</summary>
    public sealed class LaporanService
    {
        private readonly ILaporanRepository repository;
        private readonly AuthorizationService authorization;
        private readonly CsvExportService csvExport;

        public LaporanService(ILaporanRepository repository)
            : this(repository, new AuthorizationService(), new CsvExportService()) { }

        public LaporanService(ILaporanRepository repository, AuthorizationService authorization)
            : this(repository, authorization, new CsvExportService()) { }

        public LaporanService(ILaporanRepository repository, AuthorizationService authorization, CsvExportService csvExport)
        {
            if (repository == null) throw new ArgumentNullException("repository");
            if (authorization == null) throw new ArgumentNullException("authorization");
            if (csvExport == null) throw new ArgumentNullException("csvExport");
            this.repository = repository;
            this.authorization = authorization;
            this.csvExport = csvExport;
        }

        public DateTime? GetEarliestTransactionDate(Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.LihatLaporan);
            return repository.GetEarliestTransactionDate();
        }

        public DataTable Get(Pengguna actor, DateTime? tanggalDari, DateTime? tanggalSampai, int? idStatusBarang)
        {
            authorization.Demand(actor, AppPermission.LihatLaporan);
            if (tanggalDari.HasValue && tanggalSampai.HasValue && tanggalDari.Value.Date > tanggalSampai.Value.Date)
                throw new ArgumentException("Tanggal awal tidak boleh melewati tanggal akhir.");
            if (idStatusBarang.HasValue && (idStatusBarang.Value < 1 || idStatusBarang.Value > 3))
                throw new ArgumentOutOfRangeException("idStatusBarang", "Status transaksi tidak valid.");
            return repository.GetAllForLaporan(
                tanggalDari.HasValue ? tanggalDari.Value.Date : (DateTime?)null,
                tanggalSampai.HasValue ? tanggalSampai.Value.Date : (DateTime?)null,
                idStatusBarang);
        }

        public int ExportCsv(string destinationPath, DateTime? tanggalDari, DateTime? tanggalSampai, int? idStatusBarang, Pengguna actor)
        {
            DataTable data = Get(actor, tanggalDari, tanggalSampai, idStatusBarang);
            csvExport.ExportLaporan(data, destinationPath);
            return data.Rows.Count;
        }
    }
}
