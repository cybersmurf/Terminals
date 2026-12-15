using System;
using System.IO;
using Microsoft.Data.Sqlite;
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
    /// SQLite store in temporary file created by the schema migrations once per test run.
    /// Doesn't need any server, so it runs everywhere.
    /// Test classes using this store need to deploy the native SQLite library, because MSTest deploys
    /// only managed assemblies, when any test of the class requires deployment.
    /// </summary>
    internal class SqlitePersistenceTestStore : IPersistenceTestStore
    {
        internal const string NATIVE_X64_DIRECTORY = @"runtimes\win-x64\native";

        internal const string NATIVE_X64 = NATIVE_X64_DIRECTORY + @"\e_sqlite3.dll";

        internal const string NATIVE_X86_DIRECTORY = @"runtimes\win-x86\native";

        internal const string NATIVE_X86 = NATIVE_X86_DIRECTORY + @"\e_sqlite3.dll";

        /// <summary>
        /// Order respects foreign keys, dependent tables first.
        /// </summary>
        private static readonly string[] tablesToClear =
        {
            "FavoritesInGroup", "History", "BeforeConnectExecute", "Security", "DisplayOptions", "Favorites",
            "Credentials", "CredentialBase"
        };

        private static readonly object creationLock = new object();

        private static string connectionString;

        private readonly Settings settings = Settings.Instance;

        internal static string ConnectionString
        {
            get
            {
                lock (creationLock)
                {
                    if (connectionString == null)
                        connectionString = CreateMigrated();

                    return connectionString;
                }
            }
        }

        public void Reset(TestContext testContext)
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            AssignConnectionString(this.settings);
            this.settings.DatabaseMasterPassword = String.Empty;
            SqlDatabase database = CreateDatabase();
            using (DbSession session = database.Open())
            {
                session.Execute("UPDATE [Options] SET [Value] = '' WHERE [PropertyName] = 'MasterPasswordKey'");
            }

            ClearTables(database);
        }

        internal static void AssignConnectionString(Settings settings)
        {
            settings.PersistenceSecurity = new SqlPersistenceSecurity();
            settings.DatabaseProvider = SqliteDialect.ID;
            settings.ConnectionString = ConnectionString;
        }

        public IPersistence CreatePersistence()
        {
            return TestsLab.CreateSqlPersistence(TestConnectionManager.Instance, new SqliteDialect());
        }

        public void Cleanup()
        {
            ClearTables(CreateDatabase());
        }

        private static SqlDatabase CreateDatabase()
        {
            string current = ConnectionString;
            return new SqlDatabase(new SqliteDialect(), () => current);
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

        private static string CreateMigrated()
        {
            string file = Path.Combine(Path.GetTempPath(), "TerminalsContractTests.db");
            SqliteConnection.ClearAllPools();
            if (File.Exists(file))
                File.Delete(file);

            var builder = new SqliteConnectionStringBuilder();
            builder.DataSource = file;
            string created = builder.ToString();
            var database = new SqlDatabase(new SqliteDialect(), () => created);
            new SchemaMigrator(database).Migrate();
            return created;
        }
    }
}
