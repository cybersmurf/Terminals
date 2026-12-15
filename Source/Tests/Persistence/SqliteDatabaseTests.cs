using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.Sql;
using Tests.Connections;
using Tests.FilePersisted;
using Tests.SqlPersisted;

namespace Tests.Persistence
{
    /// <summary>
    /// Verifies SQLite dialect, its schema and sessions sharing one transaction in unit of work.
    /// Each test uses its own temporary database file.
    /// </summary>
    [TestClass]
    public class SqliteDatabaseTests
    {
        private const string CREATE_TABLE = "CREATE TABLE [Items] ([Id] INTEGER PRIMARY KEY AUTOINCREMENT, [Name] TEXT NULL)";

        private const string INSERT = "INSERT INTO [Items] ([Name]) VALUES (@Name)";

        private const string COUNT = "SELECT COUNT(*) FROM [Items]";

        private string file;

        private SqlDatabase database;

        private string connectionString;

        [TestInitialize]
        public void CreateDatabaseFile()
        {
            this.file = Path.Combine(Path.GetTempPath(), "TerminalsSqliteTest_" + Path.GetRandomFileName() + ".db");
            var builder = new SqliteConnectionStringBuilder();
            builder.DataSource = this.file;
            this.connectionString = builder.ToString();
            this.database = new SqlDatabase(new SqliteDialect(), () => this.connectionString);
        }

        [TestCleanup]
        public void DeleteDatabaseFile()
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(this.file))
                File.Delete(this.file);
        }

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
        public void NotCommittedUnitOfWork_Dispose_RollsBackNestedSessions()
        {
            this.CreateItemsTable();

            using (this.database.OpenUnitOfWork())
            {
                using (DbSession nested = this.database.OpenTransaction())
                {
                    nested.Execute(INSERT, new { Name = "A" });
                    nested.Commit(); // only the unit of work commits
                }

                using (DbSession nested = this.database.Open())
                {
                    Assert.AreEqual(1, nested.ExecuteScalar<int>(COUNT), "Nested sessions have to share the transaction.");
                }
            }

            Assert.AreEqual(0, this.CountItems(), "Not committed unit of work has to roll back all nested changes.");
        }

        [TestMethod]
        public void CommittedUnitOfWork_Commit_SavesNestedSessions()
        {
            this.CreateItemsTable();

            using (DbSession unitOfWork = this.database.OpenUnitOfWork())
            {
                using (DbSession nested = this.database.OpenTransaction())
                {
                    nested.Execute(INSERT, new { Name = "A" });
                }

                unitOfWork.Commit();
            }

            Assert.AreEqual(1, this.CountItems());
        }

        [TestMethod]
        public void DisposedUnitOfWork_Open_CreatesIndependentSession()
        {
            this.CreateItemsTable();
            using (this.database.OpenUnitOfWork())
            {
            }

            using (DbSession session = this.database.Open())
            {
                session.Execute(INSERT, new { Name = "A" });
            }

            Assert.AreEqual(1, this.CountItems(), "Session opened after the unit of work has to commit immediately.");
        }

        [TestMethod]
        public void EmptyFile_Migrate_CreatesLatestSchema()
        {
            var migrator = new SchemaMigrator(this.database);

            int applied = migrator.Migrate();

            Assert.AreEqual(migrator.LatestVersion, applied);
            Assert.AreEqual(migrator.LatestVersion, migrator.GetCurrentVersion());
            Assert.AreEqual(0, migrator.Migrate(), "Already migrated database has nothing to apply.");
        }

        [TestMethod]
        public void UpdatedFavorite_SelectRowVersion_ReturnsIncreasedVersion()
        {
            new SchemaMigrator(this.database).Migrate();
            string selectVersion = "SELECT " + this.database.Dialect.SelectRowVersion("Version") + " FROM [Favorites] WHERE [Id] = @Id";

            using (DbSession session = this.database.Open())
            {
                int id = session.Insert(@"INSERT INTO [Favorites] ([Name], [Protocol], [Port], [ServerName], [NewWindow])
                    VALUES ('A', 'RDP', 3389, 'server', 0)", null);
                long inserted = session.ExecuteScalar<long>(selectVersion, new { Id = id });
                session.Execute("UPDATE [Favorites] SET [Name] = 'B' WHERE [Id] = @Id", new { Id = id });
                long updated = session.ExecuteScalar<long>(selectVersion, new { Id = id });

                Assert.AreNotEqual(inserted, updated, "Version has to change with each update of the row.");
            }
        }

        [TestMethod]
        public void SchemaWithoutAudit_Persistence_SavesFavoritesAndHistory()
        {
            // server databases are upgraded only on request, so older schema has to be still supported
            string dialectId = this.database.Dialect.Id;
            var firstVersion = SchemaMigration.LoadEmbedded(dialectId).Where(migration => migration.Version == 1);
            new SchemaMigrator(this.database, firstVersion, SchemaMigration.LoadSchemaVersionsScript(dialectId)).Migrate();
            SqlPersistence persistence = this.CreatePersistence();
            Assert.IsFalse(persistence.Database.SupportsAudit, "Schema version 1 doesn't contain the audit columns.");

            IFavorite favorite = persistence.Factory.CreateFavorite();
            favorite.Name = "Old schema";
            favorite.ServerName = "old.server.local";
            persistence.Favorites.Add(favorite);
            favorite.ServerName = "changed.server.local";
            persistence.Favorites.Update(favorite);
            persistence.Favorites.ApplyUserNameToAllFavorites(new System.Collections.Generic.List<IFavorite> { favorite }, "user");
            persistence.ConnectionHistory.RecordHistoryItem(favorite);

            SqlPersistence checkPersistence = this.CreatePersistence();
            Assert.AreEqual("changed.server.local", checkPersistence.Favorites["Old schema"].ServerName);
        }

        private SqlPersistence CreatePersistence()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            var settings = Settings.Instance;
            settings.PersistenceSecurity = new SqlPersistenceSecurity();
            settings.DatabaseProvider = this.database.Dialect.Id;
            settings.ConnectionString = this.connectionString;
            settings.DatabaseMasterPassword = string.Empty;
            return TestsLab.CreateSqlPersistence(TestConnectionManager.Instance, new NotMigratingDialect(this.database.Dialect));
        }

        private void CreateItemsTable()
        {
            using (DbSession session = this.database.Open())
            {
                session.Execute(CREATE_TABLE);
            }
        }

        private int CountItems()
        {
            using (DbSession session = this.database.Open())
            {
                return session.ExecuteScalar<int>(COUNT);
            }
        }
    }
}
