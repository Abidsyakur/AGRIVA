using System;
using System.Data.SQLite;
using System.IO;
using AGRIVA.Models;

namespace AGRIVA.Services
{
    /// <summary>Aturan akses dan backup konsisten menggunakan SQLite online backup API.</summary>
    public sealed class BackupService
    {
        private readonly AuthorizationService authorization;

        public BackupService() : this(new AuthorizationService()) { }

        public BackupService(AuthorizationService authorization)
        {
            if (authorization == null) throw new ArgumentNullException("authorization");
            this.authorization = authorization;
        }

        public void BackupDatabase(string sourcePath, string destinationPath, Pengguna actor)
        {
            authorization.Demand(actor, AppPermission.BackupDb);
            if (string.IsNullOrWhiteSpace(sourcePath)) throw new ArgumentException("Path database wajib diisi.", "sourcePath");
            if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("Path backup wajib diisi.", "destinationPath");
            if (!File.Exists(sourcePath)) throw new FileNotFoundException("Database AGRIVA tidak ditemukan.", sourcePath);

            string sourceFullPath = Path.GetFullPath(sourcePath);
            string destinationFullPath = Path.GetFullPath(destinationPath);
            if (!string.Equals(Path.GetExtension(destinationFullPath), ".db", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("File backup harus menggunakan ekstensi .db.", "destinationPath");
            if (string.Equals(sourceFullPath, destinationFullPath, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Lokasi file backup tidak boleh sama dengan database sumber.");
            if (File.Exists(destinationFullPath))
                throw new IOException("File tujuan backup sudah ada. Pilih nama file lain agar backup lama tidak tertimpa.");

            string directory = Path.GetDirectoryName(destinationFullPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            try
            {
                using (SQLiteConnection source = Koneksi.CreateConnectionForPath(sourceFullPath))
                using (SQLiteConnection destination = Koneksi.CreateConnectionForPath(destinationFullPath))
                {
                    source.Open();
                    destination.Open();
                    source.BackupDatabase(destination, "main", "main", -1, null, 100);

                    using (var integrity = new SQLiteCommand("PRAGMA integrity_check;", destination))
                    {
                        string result = Convert.ToString(integrity.ExecuteScalar());
                        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Validasi integrity_check pada database backup gagal: " + result);
                    }
                    using (var foreignKeys = new SQLiteCommand("PRAGMA foreign_key_check;", destination))
                    using (var reader = foreignKeys.ExecuteReader())
                    {
                        if (reader.Read())
                            throw new InvalidDataException("Backup memiliki relasi foreign key yang tidak valid.");
                    }
                }
            }
            catch
            {
                DeleteIfExists(destinationFullPath);
                DeleteIfExists(destinationFullPath + "-wal");
                DeleteIfExists(destinationFullPath + "-shm");
                throw;
            }
        }

        private static void DeleteIfExists(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch { /* Jangan menutupi exception backup utama. */ }
        }
    }
}
