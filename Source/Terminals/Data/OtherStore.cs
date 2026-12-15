using System;
using Terminals.Connections;
using Terminals.Data.DB;
using Terminals.Data.Sql;

namespace Terminals.Data
{
    /// <summary>
    /// Store other than the one used by the application, from which or into which the data are copied.
    /// Either the favorites file or any supported database.
    /// </summary>
    internal class OtherStore
    {
        /// <summary>
        /// Gets the flag, if the store is the favorites file, otherwise it is the database.
        /// </summary>
        internal bool IsFile { get; private set; }

        internal IDbDialect Dialect { get; private set; }

        internal string ConnectionString { get; private set; }

        internal string DatabasePassword { get; private set; }

        private OtherStore()
        {
        }

        internal static OtherStore File()
        {
            return new OtherStore { IsFile = true };
        }

        internal static OtherStore Database(IDbDialect dialect, string connectionString, string databasePassword)
        {
            return new OtherStore
            {
                Dialect = dialect,
                ConnectionString = connectionString,
                DatabasePassword = databasePassword ?? string.Empty
            };
        }

        /// <summary>
        /// Opens the store as initialized persistence. Database used as target gets the schema created or upgraded,
        /// because the user wants to put data there. Source database is only read.
        /// </summary>
        /// <param name="current">Persistence used by the application, its security is reused by the file store.</param>
        /// <param name="asTarget">True, if the data will be copied into this store.</param>
        /// <param name="favoriteIcons">Not null icons provider</param>
        /// <param name="connectionManager">Not null connection manager</param>
        /// <exception cref="InvalidOperationException">The store isn't available.</exception>
        internal IPersistence Open(IPersistence current, bool asTarget, FavoriteIcons favoriteIcons,
            ConnectionManager connectionManager)
        {
            IPersistence opened = this.IsFile
                ? this.CreateFilePersistence(current, favoriteIcons, connectionManager)
                : this.CreateSqlPersistence(asTarget, favoriteIcons, connectionManager);

            if (!opened.Initialize())
                throw new InvalidOperationException("Unable to open the selected store.");

            return opened;
        }

        private IPersistence CreateFilePersistence(IPersistence current, FavoriteIcons favoriteIcons,
            ConnectionManager connectionManager)
        {
            if (current.TypeId == FilePersistence.TYPE_ID)
                throw new InvalidOperationException("The application already uses the favorites file.");

            // passwords in the file are encrypted by the application master password, which is already known
            var security = new PersistenceSecurity(current.Security);
            return new FilePersistence(security, favoriteIcons, connectionManager);
        }

        private IPersistence CreateSqlPersistence(bool asTarget, FavoriteIcons favoriteIcons, ConnectionManager connectionManager)
        {
            string connectionString = this.ConnectionString;
            var database = new SqlDatabase(this.Dialect, () => connectionString);

            if (asTarget)
                new SchemaMigrator(database).Migrate();

            TestConnectionResult connection = DatabaseConnections.TestConnection(database, this.DatabasePassword);
            if (!connection.Successful)
                throw new InvalidOperationException(connection.ErroMessage);

            string password = this.DatabasePassword;
            return new SqlPersistence(favoriteIcons, connectionManager, database, () => password);
        }

        public override string ToString()
        {
            return this.IsFile ? "OtherStore:File" : "OtherStore:" + this.Dialect.Id;
        }
    }
}
