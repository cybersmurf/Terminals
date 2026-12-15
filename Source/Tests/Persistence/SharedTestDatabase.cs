using Terminals.Configuration;
using Terminals.Data.DB;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    /// <summary>
    /// LocalDB database shared by all SQL Server persistence tests.
    /// It is created by the schema migrations once per test run, so the tests don't depend
    /// on attaching a binary database file, which LocalDB may refuse to upgrade.
    /// </summary>
    internal static class SharedTestDatabase
    {
        private const string DATABASE_NAME = "TerminalsTests";

        private static readonly object creationLock = new object();

        private static LocalDbDatabase database;

        internal static string ConnectionString
        {
            get
            {
                lock (creationLock)
                {
                    if (database == null)
                        database = CreateMigrated();

                    return database.ConnectionString;
                }
            }
        }

        /// <summary>
        /// Points the application settings to the shared test database.
        /// </summary>
        internal static void AssignConnectionString(Settings settings)
        {
            // Atleast to be able assign new connection string. Becasue of this we need application restart after persistence is changed.
            settings.PersistenceSecurity = new SqlPersistenceSecurity();
            settings.DatabaseProvider = SqlServerDialect.ID;
            settings.ConnectionString = ConnectionString;
        }

        private static LocalDbDatabase CreateMigrated()
        {
            LocalDbDatabase created = LocalDbDatabase.Create(DATABASE_NAME);
            string connectionString = created.ConnectionString;
            var sqlDatabase = new SqlDatabase(new SqlServerDialect(), () => connectionString);
            new SchemaMigrator(sqlDatabase).Migrate();
            return created;
        }
    }
}
