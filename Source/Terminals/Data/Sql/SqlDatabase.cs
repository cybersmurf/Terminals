using System;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// Entry point to the database used as persistence. Opens sessions using the dialect
    /// and actual connection string (it may change in application settings at runtime).
    /// </summary>
    internal class SqlDatabase
    {
        private readonly Func<string> connectionString;

        internal IDbDialect Dialect { get; }

        internal SqlDatabase(IDbDialect dialect, Func<string> connectionString)
        {
            this.Dialect = dialect;
            this.connectionString = connectionString;
        }

        /// <summary>
        /// Opens new connection without transaction, each command is committed immediately.
        /// </summary>
        internal DbSession Open()
        {
            return new DbSession(this.Dialect, this.connectionString(), false);
        }

        /// <summary>
        /// Opens new connection with transaction, call Commit on the session to save the changes.
        /// </summary>
        internal DbSession OpenTransaction()
        {
            return new DbSession(this.Dialect, this.connectionString(), true);
        }
    }
}
