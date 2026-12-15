using System;
using System.Collections.Concurrent;
using System.Data.Common;
using MySqlConnector;
using Npgsql;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    /// <summary>
    /// Store on PostgreSQL or MySQL/MariaDB server. The server is configured by environment variable
    /// containing connection string of user, who can create databases. The test database is created
    /// and migrated once per test run. Without the variable the tests are inconclusive.
    /// </summary>
    internal class ServerPersistenceTestStore : DialectPersistenceTestStore
    {
        internal const string POSTGRESQL_VARIABLE = "TERMINALS_TEST_POSTGRESQL";

        internal const string MYSQL_VARIABLE = "TERMINALS_TEST_MYSQL";

        internal const string MARIADB_VARIABLE = "TERMINALS_TEST_MARIADB";

        /// <summary>
        /// Test category of tests requiring the database server.
        /// </summary>
        internal const string CATEGORY = "DatabaseServer";

        private const string DATABASE_NAME = "terminals_contract_tests";

        /// <summary>
        /// Created databases by environment variable, empty string, if the variable isn't defined.
        /// </summary>
        private static readonly ConcurrentDictionary<string, Lazy<string>> databases =
            new ConcurrentDictionary<string, Lazy<string>>();

        private readonly string environmentVariable;

        internal override IDbDialect Dialect { get; }

        internal override string ConnectionString
        {
            get
            {
                Lazy<string> created = databases.GetOrAdd(this.environmentVariable,
                    variable => new Lazy<string>(() => CreateMigrated(this.Dialect, variable)));
                string connectionString = created.Value;
                return connectionString.Length == 0 ? null : connectionString;
            }
        }

        private ServerPersistenceTestStore(IDbDialect dialect, string environmentVariable)
        {
            this.Dialect = dialect;
            this.environmentVariable = environmentVariable;
        }

        internal static ServerPersistenceTestStore PostgreSql()
        {
            return new ServerPersistenceTestStore(new PostgreSqlDialect(), POSTGRESQL_VARIABLE);
        }

        internal static ServerPersistenceTestStore MySql()
        {
            return new ServerPersistenceTestStore(new MySqlDialect(), MYSQL_VARIABLE);
        }

        internal static ServerPersistenceTestStore MariaDb()
        {
            return new ServerPersistenceTestStore(new MySqlDialect(), MARIADB_VARIABLE);
        }

        /// <summary>
        /// Gets the server connection string from environment variable, null, if not defined.
        /// </summary>
        internal static string GetServerConnectionString(string environmentVariable)
        {
            string value = Environment.GetEnvironmentVariable(environmentVariable);
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private static string CreateMigrated(IDbDialect dialect, string environmentVariable)
        {
            string serverConnectionString = GetServerConnectionString(environmentVariable);
            if (serverConnectionString == null)
                return string.Empty;

            string connectionString = dialect is PostgreSqlDialect
                ? RecreatePostgreSqlDatabase(dialect, serverConnectionString)
                : RecreateMySqlDatabase(dialect, serverConnectionString);

            var database = new SqlDatabase(dialect, () => connectionString);
            new SchemaMigrator(database).Migrate();
            return connectionString;
        }

        private static string RecreatePostgreSqlDatabase(IDbDialect dialect, string serverConnectionString)
        {
            var builder = new NpgsqlConnectionStringBuilder(serverConnectionString);
            builder.Database = "postgres";
            Execute(dialect, builder.ToString(),
                "DROP DATABASE IF EXISTS \"" + DATABASE_NAME + "\" WITH (FORCE)",
                "CREATE DATABASE \"" + DATABASE_NAME + "\"");
            NpgsqlConnection.ClearAllPools();
            builder.Database = DATABASE_NAME;
            return builder.ToString();
        }

        private static string RecreateMySqlDatabase(IDbDialect dialect, string serverConnectionString)
        {
            var builder = new MySqlConnectionStringBuilder(serverConnectionString);
            builder.Database = string.Empty;
            Execute(dialect, builder.ToString(),
                "DROP DATABASE IF EXISTS `" + DATABASE_NAME + "`",
                "CREATE DATABASE `" + DATABASE_NAME + "` CHARACTER SET utf8mb4");
            MySqlConnection.ClearAllPools();
            builder.Database = DATABASE_NAME;
            return builder.ToString();
        }

        private static void Execute(IDbDialect dialect, string connectionString, params string[] commands)
        {
            using (DbConnection connection = dialect.CreateConnection(connectionString))
            {
                connection.Open();
                foreach (string commandText in commands)
                {
                    using (DbCommand command = connection.CreateCommand())
                    {
                        command.CommandText = commandText;
                        command.ExecuteNonQuery();
                    }
                }
            }
        }
    }
}
