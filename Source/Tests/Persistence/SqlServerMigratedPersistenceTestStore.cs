using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.Sql;
using Tests.Connections;
using Tests.FilePersisted;
using Tests.SqlPersisted;

namespace Tests.Persistence
{
    /// <summary>
    /// MS SQL Server store using a LocalDB database created by the schema migrations,
    /// to prove, that clean installation produces schema usable by the persistence.
    /// The database is created once per test run.
    /// </summary>
    internal class SqlServerMigratedPersistenceTestStore : IPersistenceTestStore
    {
        private const string DATABASE_NAME = "TerminalsMigratedContractTests";

        private static readonly object creationLock = new object();

        private static LocalDbDatabase database;

        private readonly Settings settings = Settings.Instance;

        public void Reset(TestContext testContext)
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            string connectionString = EnsureDatabase();
            this.settings.PersistenceSecurity = new SqlPersistenceSecurity();
            this.settings.ConnectionString = connectionString;
            this.settings.DatabaseMasterPassword = String.Empty;
            var testDatabase = new TestDatabase(connectionString);
            testDatabase.UpdateMasterPassword(string.Empty);
            ClearTables(testDatabase);
        }

        private static string EnsureDatabase()
        {
            lock (creationLock)
            {
                if (database == null)
                {
                    database = LocalDbDatabase.Create(DATABASE_NAME);
                    string connectionString = database.ConnectionString;
                    var sqlDatabase = new SqlDatabase(new SqlServerDialect(), () => connectionString);
                    new SchemaMigrator(sqlDatabase).Migrate();
                }

                return database.ConnectionString;
            }
        }

        public IPersistence CreatePersistence()
        {
            return TestsLab.CreateSqlPersistence(TestConnectionManager.Instance);
        }

        public void Cleanup()
        {
            ClearTables(new TestDatabase(this.settings.ConnectionString));
        }

        private static void ClearTables(TestDatabase testDatabase)
        {
            testDatabase.Execute("DELETE FROM [FavoritesInGroup]");
            testDatabase.Execute("DELETE FROM [History]");
            testDatabase.Execute("DELETE FROM [Favorites]");
            testDatabase.Execute("UPDATE [Groups] SET [ParentId] = NULL");
            testDatabase.Execute("DELETE FROM [Groups]");
            testDatabase.Execute("DELETE FROM [Credentials]");
            testDatabase.Execute("DELETE FROM [CredentialBase]");
        }
    }
}
