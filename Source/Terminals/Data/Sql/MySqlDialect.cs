using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using MySqlConnector;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// MySQL and MariaDB server dialect (MySqlConnector).
    /// </summary>
    internal class MySqlDialect : IDbDialect
    {
        internal const string ID = "MySql";

        private static readonly string[] systemDatabases = { "information_schema", "mysql", "performance_schema", "sys" };

        private readonly ConcurrentDictionary<string, string> translated = new ConcurrentDictionary<string, string>();

        public string Id { get { return ID; } }

        public string DisplayName { get { return "MySQL / MariaDB"; } }

        public string DefaultConnectionString
        {
            get { return "Server=localhost;Port=3306;Database=terminals;User ID=terminals"; }
        }

        public bool MigratesOnStartup { get { return false; } }

        public bool SupportsServerDiscovery { get { return false; } }

        public string TableExistsQuery
        {
            get
            {
                return "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = @TableName";
            }
        }

        public DbConnection CreateConnection(string connectionString)
        {
            // number of matched (not changed) rows is needed to detect rows deleted by someone else
            var builder = new MySqlConnectionStringBuilder(connectionString);
            builder.UseAffectedRows = false;
            return new MySqlConnection(builder.ToString());
        }

        public DbConnectionStringBuilder CreateConnectionStringBuilder(string connectionString)
        {
            return new MySqlConnectionStringBuilder(connectionString ?? string.Empty);
        }

        public Task<List<string>> FindServersAsync()
        {
            return Task.FromResult(new List<string>());
        }

        public List<string> FindDatabases(string connectionString)
        {
            var builder = new MySqlConnectionStringBuilder(connectionString ?? string.Empty);
            builder.Database = string.Empty;
            using (DbConnection connection = this.CreateConnection(builder.ToString()))
            {
                connection.Open();
                return DbCommands.ReadStrings(connection, "SHOW DATABASES")
                    .Where(name => !systemDatabases.Contains(name.ToLowerInvariant()))
                    .OrderBy(name => name)
                    .ToList();
            }
        }

        public string TranslateSql(string sql)
        {
            return this.translated.GetOrAdd(sql, command => SqlIdentifiers.Requote(command, '`', '`'));
        }

        public string AppendSelectIdentity(string insertSql, string idColumn)
        {
            return insertSql + "; SELECT LAST_INSERT_ID();";
        }

        public string SelectRowVersion(string column)
        {
            return string.Format("{0} AS [{1}]", this.RowVersion(column), column);
        }

        public string RowVersion(string column)
        {
            // DATETIME(6) column updated by the server on each change of the row, see the schema
            return string.Format("TIMESTAMPDIFF(MICROSECOND, '2000-01-01 00:00:00', [{0}])", column);
        }

        public string TouchRowVersion(string column)
        {
            // ON UPDATE changes the column only if some other value changes
            return string.Format(", [{0}] = CURRENT_TIMESTAMP(6)", column);
        }
    }
}
