using System.Collections.Generic;
using System.Data.Common;
using System.Threading.Tasks;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    /// <summary>
    /// Behaves like the wrapped dialect, but doesn't upgrade the schema on startup like server databases,
    /// so the tests can use schema of older version.
    /// </summary>
    internal class NotMigratingDialect : IDbDialect
    {
        private readonly IDbDialect dialect;

        internal NotMigratingDialect(IDbDialect dialect)
        {
            this.dialect = dialect;
        }

        public string Id { get { return this.dialect.Id; } }

        public string DisplayName { get { return this.dialect.DisplayName; } }

        public string DefaultConnectionString { get { return this.dialect.DefaultConnectionString; } }

        public bool MigratesOnStartup { get { return false; } }

        public bool SupportsServerDiscovery { get { return this.dialect.SupportsServerDiscovery; } }

        public string TableExistsQuery { get { return this.dialect.TableExistsQuery; } }

        public DbConnection CreateConnection(string connectionString)
        {
            return this.dialect.CreateConnection(connectionString);
        }

        public DbConnectionStringBuilder CreateConnectionStringBuilder(string connectionString)
        {
            return this.dialect.CreateConnectionStringBuilder(connectionString);
        }

        public Task<List<string>> FindServersAsync()
        {
            return this.dialect.FindServersAsync();
        }

        public List<string> FindDatabases(string connectionString)
        {
            return this.dialect.FindDatabases(connectionString);
        }

        public string TranslateSql(string sql)
        {
            return this.dialect.TranslateSql(sql);
        }

        public string AppendSelectIdentity(string insertSql, string idColumn)
        {
            return this.dialect.AppendSelectIdentity(insertSql, idColumn);
        }

        public string SelectRowVersion(string column)
        {
            return this.dialect.SelectRowVersion(column);
        }

        public string RowVersion(string column)
        {
            return this.dialect.RowVersion(column);
        }

        public string TouchRowVersion(string column)
        {
            return this.dialect.TouchRowVersion(column);
        }
    }
}
