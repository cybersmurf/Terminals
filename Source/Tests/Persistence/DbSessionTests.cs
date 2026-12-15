using System.Collections.Generic;
#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    /// <summary>
    /// Verifies the Dapper based session against SQL Server LocalDB using only temporary tables.
    /// </summary>
    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class DbSessionTests
    {
        private const string CREATE_TABLE =
            "CREATE TABLE [#Items] ([Id] int IDENTITY(1,1) PRIMARY KEY, [Name] nvarchar(20) NULL)";

        private const string INSERT = "INSERT INTO [#Items] ([Name]) VALUES (@Name)";

        private readonly SqlDatabase database = new SqlDatabase(new SqlServerDialect(), CreateConnectionString);

        [TestMethod]
        public void TwoInserts_Insert_ReturnsGeneratedIdentities()
        {
            using (DbSession session = this.database.OpenTransaction())
            {
                session.Execute(CREATE_TABLE);
                int first = session.Insert(INSERT, new { Name = "A" });
                int second = session.Insert(INSERT, new { Name = "B" });

                Assert.AreEqual(1, first);
                Assert.AreEqual(2, second);
            }
        }

        [TestMethod]
        public void InsertedRows_Query_ReturnsMappedValues()
        {
            using (DbSession session = this.database.Open())
            {
                session.Execute(CREATE_TABLE);
                session.Insert(INSERT, new { Name = "A" });
                session.Insert(INSERT, new { Name = (string)null });

                List<Item> items = session.Query<Item>("SELECT [Id], [Name] FROM [#Items] ORDER BY [Id]");

                Assert.AreEqual(2, items.Count);
                Assert.AreEqual("A", items[0].Name);
                Assert.IsNull(items[1].Name, "Null values have to be mapped as null.");
            }
        }

        [TestMethod]
        public void NotExistingRow_Execute_ReturnsNoAffectedRows()
        {
            using (DbSession session = this.database.Open())
            {
                session.Execute(CREATE_TABLE);
                int affected = session.Execute("UPDATE [#Items] SET [Name] = @Name WHERE [Id] = @Id", new { Name = "X", Id = 5 });
                Assert.AreEqual(0, affected, "Update of removed item has to be detectable.");
            }
        }

        private static string CreateConnectionString()
        {
            var builder = new SqlConnectionStringBuilder();
            builder.DataSource = @"(localdb)\MSSQLLocalDB";
            builder.IntegratedSecurity = true;
            return builder.ToString();
        }

        private class Item
        {
            public int Id { get; set; }

            public string Name { get; set; }
        }
    }
}
