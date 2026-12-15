using System.IO;
using Microsoft.Data.Sqlite;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    /// <summary>
    /// SQLite store in temporary file created by the schema migrations once per test run.
    /// Doesn't need any server, so it runs everywhere.
    /// Test classes using this store need to deploy the native SQLite library, because MSTest deploys
    /// only managed assemblies, when any test of the class requires deployment.
    /// </summary>
    internal class SqlitePersistenceTestStore : DialectPersistenceTestStore
    {
        internal const string NATIVE_X64_DIRECTORY = @"runtimes\win-x64\native";

        internal const string NATIVE_X64 = NATIVE_X64_DIRECTORY + @"\e_sqlite3.dll";

        internal const string NATIVE_X86_DIRECTORY = @"runtimes\win-x86\native";

        internal const string NATIVE_X86 = NATIVE_X86_DIRECTORY + @"\e_sqlite3.dll";

        private static readonly object creationLock = new object();

        private static string connectionString;

        internal override IDbDialect Dialect { get; } = new SqliteDialect();

        internal override string ConnectionString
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
