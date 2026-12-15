using System.Collections.Generic;
using System.Data.Common;
#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif
using System.Threading.Tasks;
using Terminals.Data.DB;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// Microsoft SQL Server (including Express and LocalDB) dialect.
    /// </summary>
    internal class SqlServerDialect : IDbDialect
    {
        internal const string ID = "SqlServer";

        private const string FIND_DATABASES_QUERY =
            "SELECT name FROM sys.databases WHERE name NOT IN ('master', 'tempdb', 'model', 'msdb') ORDER BY name;";

        private readonly ServerInstancesSearcher serverSearcher;

        public string Id { get { return ID; } }

        public string DisplayName { get { return "Microsoft SQL Server"; } }

        public string DefaultConnectionString
        {
            get
            {
                return @"Data Source=.\SQLEXPRESS;AttachDbFilename=|DataDirectory|\Data\Terminals.mdf;Integrated Security=True;User Instance=False";
            }
        }

        public bool MigratesOnStartup { get { return false; } }

        public bool SupportsServerDiscovery { get { return true; } }

        internal SqlServerDialect()
            : this(new ServerInstancesSearcher())
        {
        }

        internal SqlServerDialect(ServerInstancesSearcher serverSearcher)
        {
            this.serverSearcher = serverSearcher;
        }

        public DbConnection CreateConnection(string connectionString)
        {
            return new SqlConnection(connectionString);
        }

        public DbConnectionStringBuilder CreateConnectionStringBuilder(string connectionString)
        {
            return new SqlConnectionStringBuilder(connectionString ?? string.Empty);
        }

        public Task<List<string>> FindServersAsync()
        {
            return this.serverSearcher.FindSqlServerInstancesAsync();
        }

        public List<string> FindDatabases(string connectionString)
        {
            string serverConnectionString = ToServerConnectionString(connectionString);
            using (DbConnection connection = this.CreateConnection(serverConnectionString))
            {
                connection.Open();
                return DbCommands.ReadStrings(connection, FIND_DATABASES_QUERY);
            }
        }

        public string TranslateSql(string sql)
        {
            // all commands are written in SQL Server syntax
            return sql;
        }

        public string TableExistsQuery
        {
            get
            {
                return "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE' AND TABLE_NAME = @TableName";
            }
        }

        public string AppendSelectIdentity(string insertSql, string idColumn)
        {
            return insertSql + "; SELECT CAST(SCOPE_IDENTITY() AS int);";
        }

        public string SelectRowVersion(string column)
        {
            return string.Format("{0} AS [{1}]", this.RowVersion(column), column);
        }

        public string RowVersion(string column)
        {
            // timestamp (rowversion) is 8 bytes big endian number
            return string.Format("CAST([{0}] AS bigint)", column);
        }

        public string TouchRowVersion(string column)
        {
            // timestamp changes with each update of the row
            return string.Empty;
        }

        private static string ToServerConnectionString(string connectionString)
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            builder.InitialCatalog = string.Empty;
            builder.AttachDBFilename = string.Empty;
            return builder.ToString();
        }
    }
}
