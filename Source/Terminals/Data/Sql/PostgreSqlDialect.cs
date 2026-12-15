using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Npgsql;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// PostgreSQL server dialect (Npgsql).
    /// </summary>
    internal class PostgreSqlDialect : IDbDialect
    {
        internal const string ID = "PostgreSql";

        private const string FIND_DATABASES_QUERY =
            "SELECT datname FROM pg_database WHERE datistemplate = false AND datname <> 'postgres' ORDER BY datname";

        /// <summary>
        /// Dapper sends lists to Npgsql as arrays and doesn't expand them, PostgreSQL needs ANY for arrays.
        /// </summary>
        private static readonly Regex inList = new Regex(@"\bIN\s+@(\w+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly ConcurrentDictionary<string, string> translated = new ConcurrentDictionary<string, string>();

        static PostgreSqlDialect()
        {
            // dates are stored without time zone like in other databases, don't validate the DateTime.Kind
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        }

        public string Id { get { return ID; } }

        public string DisplayName { get { return "PostgreSQL"; } }

        public string DefaultConnectionString
        {
            get { return "Host=localhost;Port=5432;Database=terminals;Username=terminals"; }
        }

        public bool MigratesOnStartup { get { return false; } }

        public bool SupportsServerDiscovery { get { return false; } }

        public string TableExistsQuery
        {
            get
            {
                return "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = current_schema() AND table_name = @TableName";
            }
        }

        public DbConnection CreateConnection(string connectionString)
        {
            return new NpgsqlConnection(connectionString);
        }

        public DbConnectionStringBuilder CreateConnectionStringBuilder(string connectionString)
        {
            return new NpgsqlConnectionStringBuilder(connectionString ?? string.Empty);
        }

        public Task<List<string>> FindServersAsync()
        {
            return Task.FromResult(new List<string>());
        }

        public List<string> FindDatabases(string connectionString)
        {
            var builder = new NpgsqlConnectionStringBuilder(connectionString ?? string.Empty);
            builder.Database = "postgres";
            using (DbConnection connection = this.CreateConnection(builder.ToString()))
            {
                connection.Open();
                return DbCommands.ReadStrings(connection, FIND_DATABASES_QUERY);
            }
        }

        public string TranslateSql(string sql)
        {
            return this.translated.GetOrAdd(sql, Translate);
        }

        private static string Translate(string sql)
        {
            string requoted = SqlIdentifiers.Requote(sql, '"', '"');
            return inList.Replace(requoted, "= ANY(@$1)");
        }

        public string AppendSelectIdentity(string insertSql, string idColumn)
        {
            return string.Format("{0} RETURNING \"{1}\"", insertSql, idColumn);
        }

        public string SelectRowVersion(string column)
        {
            return string.Format("{0} AS [{1}]", this.RowVersion(column), column);
        }

        public string RowVersion(string column)
        {
            // system column with id of the transaction, which created current row version, changes with each update
            return "CAST(CAST(xmin AS text) AS bigint)";
        }

        public string TouchRowVersion(string column)
        {
            // each update creates new row version with new xmin
            return string.Empty;
        }
    }
}
