using System.Collections.Generic;
using System.Data.Common;
#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data.DB;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    [TestClass]
    public class SqlServerDialectTests
    {
        private const string LOCALDB_SERVER = @"(localdb)\MSSQLLocalDB";

        private static readonly string[] systemDatabases = { "master", "tempdb", "model", "msdb" };

        [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
        [TestMethod]
        public void LocalDb_FindDatabases_ReturnsNoSystemDatabase()
        {
            var dialect = new SqlServerDialect();
            List<string> databases = dialect.FindDatabases(CreateLocalDbConnectionString());

            foreach (string systemDatabase in systemDatabases)
            {
                CollectionAssert.DoesNotContain(databases, systemDatabase, "System databases have to be excluded.");
            }
        }

        [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
        [TestMethod]
        public void ConnectionToDatabase_FindDatabases_IgnoresDatabasePart()
        {
            var builder = new SqlConnectionStringBuilder(CreateLocalDbConnectionString());
            builder.InitialCatalog = "NotExistingDatabase";
            builder.AttachDBFilename = @"C:\NotExisting\Terminals.mdf";
            var dialect = new SqlServerDialect();

            // would fail, if connected to the not existing database
            List<string> databases = dialect.FindDatabases(builder.ToString());

            Assert.IsNotNull(databases);
        }

        [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
        [TestMethod]
        public void NotAvailableServer_TryFindDatabases_ReturnsEmpty()
        {
            var dialect = new SqlServerDialect();
            const string NOT_AVAILABLE = @"Data Source=(localdb)\NotExistingTerminalsInstance;Integrated Security=True;Connect Timeout=1";

            List<string> databases = dialect.TryFindDatabases(NOT_AVAILABLE);

            Assert.AreEqual(0, databases.Count, "Not available server can't provide databases.");
        }

        [TestMethod]
        public void NoInstancesFound_FindServersAsync_ReturnsEmpty()
        {
            var dialect = new SqlServerDialect(new ServerInstancesSearcher(() => null));

            List<string> servers = dialect.FindServersAsync().Result;

            Assert.AreEqual(0, servers.Count, "No server can be found.");
        }

        [TestMethod]
        public void ConnectionString_CreateConnectionStringBuilder_ParsesValues()
        {
            var dialect = new SqlServerDialect();

            DbConnectionStringBuilder builder = dialect.CreateConnectionStringBuilder(CreateLocalDbConnectionString());

            Assert.AreEqual(LOCALDB_SERVER, ((SqlConnectionStringBuilder)builder).DataSource);
        }

        [TestMethod]
        public void NullConnectionString_CreateConnectionStringBuilder_ReturnsEmptyBuilder()
        {
            var dialect = new SqlServerDialect();

            DbConnectionStringBuilder builder = dialect.CreateConnectionStringBuilder(null);

            Assert.AreEqual(string.Empty, builder.ConnectionString);
        }

        [TestMethod]
        public void DefaultConnectionString_CreateConnection_CreatesSqlConnection()
        {
            var dialect = new SqlServerDialect();

            using (DbConnection connection = dialect.CreateConnection(dialect.DefaultConnectionString))
            {
                Assert.IsInstanceOfType(connection, typeof(SqlConnection));
            }
        }

        private static string CreateLocalDbConnectionString()
        {
            var builder = new SqlConnectionStringBuilder
            {
                DataSource = LOCALDB_SERVER,
                IntegratedSecurity = true
            };

            return builder.ToString();
        }
    }
}
