using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    /// <summary>
    /// Translation of SQL commands by server dialects, doesn't need any server.
    /// </summary>
    [TestClass]
    public class ServerDialectsTests
    {
        private const string DELETE = "DELETE FROM [Favorites] WHERE [Id] IN @Ids AND [Name] <> '[x]'";

        [TestMethod]
        public void PostgreSql_TranslateSql_QuotesIdentifiersAndUsesAnyForLists()
        {
            string translated = new PostgreSqlDialect().TranslateSql(DELETE);
            Assert.AreEqual("DELETE FROM \"Favorites\" WHERE \"Id\" = ANY(@Ids) AND \"Name\" <> '[x]'", translated);
        }

        [TestMethod]
        public void PostgreSql_AppendSelectIdentity_ReturnsIdColumn()
        {
            string insert = new PostgreSqlDialect().AppendSelectIdentity("INSERT INTO \"Groups\" (\"Name\") VALUES (@Name)", "Id");
            Assert.AreEqual("INSERT INTO \"Groups\" (\"Name\") VALUES (@Name) RETURNING \"Id\"", insert);
        }

        [TestMethod]
        public void MySql_TranslateSql_QuotesIdentifiersByBackticks()
        {
            string translated = new MySqlDialect().TranslateSql(DELETE);
            Assert.AreEqual("DELETE FROM `Favorites` WHERE `Id` IN @Ids AND `Name` <> '[x]'", translated);
        }

        [TestMethod]
        public void AllDialects_CreateConnectionStringBuilder_AcceptsDefaultConnectionString()
        {
            var dialects = new IDbDialect[] { new PostgreSqlDialect(), new MySqlDialect() };
            foreach (IDbDialect dialect in dialects)
            {
                var builder = dialect.CreateConnectionStringBuilder(dialect.DefaultConnectionString);
                Assert.IsTrue(builder.Count > 0, dialect.DisplayName + " default connection string isn't valid.");
            }
        }
    }
}
