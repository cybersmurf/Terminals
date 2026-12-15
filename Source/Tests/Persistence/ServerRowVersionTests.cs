using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    /// <summary>
    /// Row version, which detects favorites changed by someone else, has to change with each update.
    /// </summary>
    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class ServerRowVersionTests
    {
        [TestMethod]
        public void PostgreSql_UpdatedFavorite_ReturnsChangedVersion()
        {
            AssertVersionChanges(ServerPersistenceTestStore.PostgreSql());
        }

        [TestMethod]
        public void MySql_UpdatedFavorite_ReturnsChangedVersion()
        {
            AssertVersionChanges(ServerPersistenceTestStore.MySql());
        }

        [TestMethod]
        public void MariaDb_UpdatedFavorite_ReturnsChangedVersion()
        {
            AssertVersionChanges(ServerPersistenceTestStore.MariaDb());
        }

        private static void AssertVersionChanges(DialectPersistenceTestStore store)
        {
            string connectionString = store.ConnectionString;
            if (connectionString == null)
                Assert.Inconclusive(store.Dialect.DisplayName + " isn't configured for tests.");

            var database = new SqlDatabase(store.Dialect, () => connectionString);
            string selectVersion = "SELECT " + store.Dialect.SelectRowVersion("Version") + " FROM [Favorites] WHERE [Id] = @Id";

            using (DbSession session = database.Open())
            {
                int id = session.Insert(@"INSERT INTO [Favorites] ([Name], [Protocol], [Port], [ServerName], [NewWindow])
                    VALUES (@Name, 'RDP', 3389, 'server', @NewWindow)", new { Name = "RowVersion", NewWindow = false });
                long inserted = session.ExecuteScalar<long>(selectVersion, new { Id = id });
                session.Execute("UPDATE [Favorites] SET [Name] = 'Changed' WHERE [Id] = @Id", new { Id = id });
                long updated = session.ExecuteScalar<long>(selectVersion, new { Id = id });
                session.Execute("DELETE FROM [Favorites] WHERE [Id] = @Id", new { Id = id });

                Assert.AreNotEqual(inserted, updated, "Version has to change with each update of the row.");
            }
        }
    }
}
