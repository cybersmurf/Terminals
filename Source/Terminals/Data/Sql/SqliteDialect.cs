using System.Collections.Generic;
using System.Data.Common;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Terminals.Configuration;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// SQLite database stored in local file. Intended for one user,
    /// SQLite isn't suitable for concurrent access to the file from more computers (network share).
    /// </summary>
    internal class SqliteDialect : IDbDialect
    {
        internal const string ID = "Sqlite";

        internal const string DEFAULT_FILE_NAME = "Terminals.db";

        public string Id { get { return ID; } }

        public string DisplayName { get { return "SQLite"; } }

        public string DefaultConnectionString
        {
            get
            {
                var builder = new SqliteConnectionStringBuilder();
                builder.DataSource = FileLocations.GetFullPath(DEFAULT_FILE_NAME);
                return builder.ToString();
            }
        }

        public bool MigratesOnStartup { get { return true; } }

        public bool SupportsServerDiscovery { get { return false; } }

        public string TableExistsQuery
        {
            get { return "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @TableName"; }
        }

        public DbConnection CreateConnection(string connectionString)
        {
            // foreign keys are disabled by default in SQLite, but the schema relies on them
            var builder = new SqliteConnectionStringBuilder(connectionString);
            builder.ForeignKeys = true;
            return new SqliteConnection(builder.ToString());
        }

        public DbConnectionStringBuilder CreateConnectionStringBuilder(string connectionString)
        {
            return new SqliteConnectionStringBuilder(connectionString ?? string.Empty);
        }

        public Task<List<string>> FindServersAsync()
        {
            return Task.FromResult(new List<string>());
        }

        /// <summary>
        /// The file is the database, there is nothing to choose from.
        /// </summary>
        public List<string> FindDatabases(string connectionString)
        {
            return new List<string>();
        }

        public string TranslateSql(string sql)
        {
            // SQLite understands [bracket] quoted identifiers
            return sql;
        }

        public string AppendSelectIdentity(string insertSql, string idColumn)
        {
            return insertSql + "; SELECT last_insert_rowid();";
        }

        public string SelectRowVersion(string column)
        {
            return this.RowVersion(column);
        }

        public string RowVersion(string column)
        {
            // maintained by trigger, see the schema
            return string.Format("[{0}]", column);
        }

        public string TouchRowVersion(string column)
        {
            // the trigger increases the version with each update of the row
            return string.Empty;
        }
    }
}
