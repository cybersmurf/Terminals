using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.DB.Access;
using Terminals.Data.Sql;
using Tests.Connections;
using Tests.FilePersisted;
using Tests.SqlPersisted;

namespace Tests.Persistence
{
    /// <summary>
    /// Database store of one dialect with schema created by the migrations.
    /// The store is cleared by plain SQL, so it doesn't depend on the persistence implementation.
    /// </summary>
    internal abstract class DialectPersistenceTestStore : ISqlPersistenceTestStore
    {
        /// <summary>
        /// Order respects foreign keys, dependent tables first.
        /// </summary>
        private static readonly string[] tablesToClear =
        {
            "GroupPermissions", "FavoritesInGroup", "History", "BeforeConnectExecute", "Security", "DisplayOptions", "Favorites",
            "Credentials", "CredentialBase"
        };

        private readonly Settings settings = Settings.Instance;

        internal abstract IDbDialect Dialect { get; }

        /// <summary>
        /// Gets connection string to migrated empty database, or null, if the database isn't available.
        /// </summary>
        internal abstract string ConnectionString { get; }

        public void Reset(TestContext testContext)
        {
            string connectionString = this.ConnectionString;
            if (connectionString == null)
                Assert.Inconclusive(string.Format("Database {0} isn't configured for tests.", this.Dialect.DisplayName));

            FilePersistedTestLab.SetDefaultFileLocations();
            this.settings.PersistenceSecurity = new SqlPersistenceSecurity();
            this.settings.DatabaseProvider = this.Dialect.Id;
            this.settings.ConnectionString = connectionString;
            this.settings.DatabaseMasterPassword = String.Empty;

            SqlDatabase database = this.CreateDatabase();
            using (DbSession session = database.Open())
            {
                session.Execute("UPDATE [Options] SET [Value] = '' WHERE [PropertyName] = 'MasterPasswordKey'");
                session.Execute("DELETE FROM [Options] WHERE [PropertyName] = 'PasswordFormat'");
            }

            ClearTables(database);
        }

        public IPersistence CreatePersistence()
        {
            return TestsLab.CreateSqlPersistence(TestConnectionManager.Instance, this.Dialect);
        }

        public SqlPersistence CreatePersistence(AccessPrincipal principal)
        {
            return TestsLab.CreateSqlPersistence(TestConnectionManager.Instance, this.Dialect, principal);
        }

        public void Cleanup()
        {
            if (this.ConnectionString != null)
                ClearTables(this.CreateDatabase());
        }

        private SqlDatabase CreateDatabase()
        {
            string current = this.ConnectionString;
            return new SqlDatabase(this.Dialect, () => current);
        }

        private static void ClearTables(SqlDatabase database)
        {
            using (DbSession session = database.OpenTransaction())
            {
                foreach (string table in tablesToClear)
                {
                    session.Execute("DELETE FROM [" + table + "]");
                }

                session.Execute("UPDATE [Groups] SET [ParentId] = NULL");
                session.Execute("DELETE FROM [Groups]");
                session.Commit();
            }
        }
    }
}
