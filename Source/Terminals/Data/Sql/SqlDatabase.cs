using System;
using System.Threading;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// Entry point to the database used as persistence. Opens sessions using the dialect
    /// and actual connection string (it may change in application settings at runtime).
    /// </summary>
    internal class SqlDatabase
    {
        private readonly Func<string> connectionString;

        /// <summary>
        /// Unit of work opened by current thread, all sessions opened inside it share its transaction.
        /// </summary>
        private readonly ThreadLocal<DbSession> unitOfWork = new ThreadLocal<DbSession>();

        internal IDbDialect Dialect { get; }

        internal SqlDatabase(IDbDialect dialect, Func<string> connectionString)
        {
            this.Dialect = dialect;
            this.connectionString = connectionString;
        }

        /// <summary>
        /// Opens new connection without transaction, each command is committed immediately.
        /// Inside unit of work returns session sharing its transaction.
        /// </summary>
        internal DbSession Open()
        {
            DbSession current = this.unitOfWork.Value;
            if (current != null)
                return current.CreateNested();

            return new DbSession(this.Dialect, this.connectionString(), false);
        }

        /// <summary>
        /// Opens new connection with transaction, call Commit on the session to save the changes.
        /// Inside unit of work returns session sharing its transaction.
        /// </summary>
        internal DbSession OpenTransaction()
        {
            DbSession current = this.unitOfWork.Value;
            if (current != null)
                return current.CreateNested();

            return new DbSession(this.Dialect, this.connectionString(), true);
        }

        /// <summary>
        /// Opens transaction shared by all sessions opened by current thread until the unit of work is disposed.
        /// Use it to change more things at once. Nested sessions don't commit, call Commit on the unit of work.
        /// Works with all providers, because only one connection is used (no distributed transaction).
        /// </summary>
        internal DbSession OpenUnitOfWork()
        {
            DbSession current = this.unitOfWork.Value;
            if (current != null)
                return current.CreateNested();

            var session = new DbSession(this.Dialect, this.connectionString(), true, () => this.unitOfWork.Value = null);
            this.unitOfWork.Value = session;
            return session;
        }
    }
}
