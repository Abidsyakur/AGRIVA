using System;
using System.Data;
using System.Data.SQLite;
using System.IO;
using AGRIVA.Data;

namespace AGRIVA
{
    /// <summary>Factory koneksi SQLite. Foreign key diaktifkan pada setiap koneksi yang dibuka.</summary>
    public static class Koneksi
    {
        private static string databasePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "agriva.db");

        public static string DatabasePath { get { return databasePath; } }

        public static void SetDatabasePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path database wajib diisi.", "path");
            databasePath = Path.GetFullPath(path);
        }

        public static SQLiteConnection GetConnection()
        {
            return CreateConnectionForPath(databasePath);
        }

        internal static SQLiteConnection CreateConnectionForPath(string path)
        {
            var builder = new SQLiteConnectionStringBuilder
            {
                DataSource = path,
                Version = 3,
                ForeignKeys = true
            };
            var connection = new SQLiteConnection(builder.ConnectionString);
            connection.StateChange += EnsureForeignKeysOnOpen;
            return connection;
        }

        private static void EnsureForeignKeysOnOpen(object sender, StateChangeEventArgs args)
        {
            if (args.CurrentState != ConnectionState.Open) return;
            var connection = sender as SQLiteConnection;
            if (connection == null) return;
            using (var command = new SQLiteCommand("PRAGMA foreign_keys=ON;", connection)) command.ExecuteNonQuery();
        }

        public static bool TestConnection()
        {
            try
            {
                using (SQLiteConnection connection = GetConnection())
                {
                    connection.Open();
                    using (var command = new SQLiteCommand("PRAGMA foreign_keys;", connection))
                        return Convert.ToInt32(command.ExecuteScalar()) == 1;
                }
            }
            catch { return false; }
        }

        public static void InitializeDatabase()
        {
            DatabaseInitializer.Initialize(databasePath);
        }
    }
}
