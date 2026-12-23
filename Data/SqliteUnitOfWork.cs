using System;
using System.Data.SQLite;

namespace AGRIVA.Data
{
    /// <summary>Unit of Work untuk memastikan beberapa perubahan SQLite bersifat atomik.</summary>
    public sealed class SqliteUnitOfWork : IDisposable
    {
        private bool completed;
        public SQLiteConnection Connection { get; private set; }
        public SQLiteTransaction Transaction { get; private set; }

        public SqliteUnitOfWork()
        {
            Connection = Koneksi.GetConnection();
            Connection.Open();
            Transaction = Connection.BeginTransaction();
        }

        public void Commit()
        {
            if (completed) throw new InvalidOperationException("Unit of Work sudah diselesaikan.");
            Transaction.Commit();
            completed = true;
        }

        public void Dispose()
        {
            if (!completed && Transaction != null)
            {
                try { Transaction.Rollback(); }
                catch { /* Preserve exception pemanggil; rollback tetap dicoba. */ }
            }
            if (Transaction != null) Transaction.Dispose();
            if (Connection != null) Connection.Dispose();
        }
    }
}
