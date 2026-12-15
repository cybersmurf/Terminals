using System;
using System.Collections.Generic;
using System.Linq;
#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SchemaMigratorTests
    {
        private const string DATABASE_PREFIX = "TerminalsMigratorTest_";

        private readonly SqlServerDialect dialect = new SqlServerDialect();

        private LocalDbDatabase localDb;

        private SqlDatabase database;

        [TestInitialize]
        public void CreateDatabase()
        {
            this.localDb = LocalDbDatabase.CreateUnique(DATABASE_PREFIX);
            string connectionString = this.localDb.ConnectionString;
            this.database = new SqlDatabase(this.dialect, () => connectionString);
        }

        [TestCleanup]
        public void DropDatabase()
        {
            this.localDb.Dispose();
        }

        [TestMethod]
        public void EmbeddedScripts_LoadEmbedded_StartWithInitialSchema()
        {
            List<SchemaMigration> migrations = SchemaMigration.LoadEmbedded(SqlServerDialect.ID);

            Assert.IsTrue(migrations.Count > 0, "SQL Server migrations aren't embedded.");
            Assert.AreEqual(SchemaMigrator.BASELINE_VERSION, migrations[0].Version, "The first migration has to create version 1.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(SchemaMigration.LoadSchemaVersionsScript(SqlServerDialect.ID)));
        }

        [TestMethod]
        public void EmptyDatabase_GetCurrentVersion_ReturnsZero()
        {
            Assert.AreEqual(0, new SchemaMigrator(this.database).GetCurrentVersion());
        }

        [TestMethod]
        public void EmptyDatabase_Migrate_CreatesLatestSchema()
        {
            var migrator = new SchemaMigrator(this.database);

            int applied = migrator.Migrate();

            Assert.AreEqual(migrator.LatestVersion, applied, "All migrations have to be applied to empty database.");
            Assert.AreEqual(migrator.LatestVersion, migrator.GetCurrentVersion());
            Assert.AreEqual(1, this.Scalar<int>("SELECT COUNT(*) FROM [Options] WHERE [PropertyName] = 'MasterPasswordKey'"),
                "Master password option has to be created.");
        }

        [TestMethod]
        public void MigratedDatabase_Migrate_AppliesNothing()
        {
            var migrator = new SchemaMigrator(this.database);
            migrator.Migrate();

            int applied = migrator.Migrate();

            Assert.AreEqual(0, applied);
        }

        [TestMethod]
        public void DatabaseWithoutVersions_Migrate_RecordsBaselineWithoutChangingSchema()
        {
            SchemaMigration initial = SchemaMigration.LoadEmbedded(SqlServerDialect.ID).First();
            this.Execute(initial.Script);
            this.Execute("INSERT INTO [Groups] ([Name]) VALUES ('Existing')");
            var migrator = new SchemaMigrator(this.database, new[] { initial }, this.LoadSchemaVersionsScript());

            int versionBefore = migrator.GetCurrentVersion();
            int applied = migrator.Migrate();

            Assert.AreEqual(SchemaMigrator.BASELINE_VERSION, versionBefore, "Database of older version has to be recognized.");
            Assert.AreEqual(0, applied, "Baseline schema can't be created again.");
            Assert.AreEqual(1, this.Scalar<int>("SELECT COUNT(*) FROM [SchemaVersions] WHERE [Version] = 1"));
            Assert.AreEqual(1, this.Scalar<int>("SELECT COUNT(*) FROM [Groups]"), "Existing data have to be kept.");
        }

        [TestMethod]
        public void NewerDatabase_Migrate_Throws()
        {
            var migrator = new SchemaMigrator(this.database);
            migrator.Migrate();
            this.Execute("INSERT INTO [SchemaVersions] ([Version], [Description], [AppliedOn]) VALUES (999, 'Future', GETUTCDATE())");

            Assert.ThrowsExactly<InvalidOperationException>(() => migrator.Migrate());
        }

        [TestMethod]
        public void FailingMigration_Migrate_KeepsPreviousVersion()
        {
            var migrations = new List<SchemaMigration>(SchemaMigration.LoadEmbedded(SqlServerDialect.ID));
            int failingVersion = migrations.Max(migration => migration.Version) + 1;
            migrations.Add(new SchemaMigration(failingVersion, "Failing", "CREATE TABLE [Broken] ([Id] int); SELECT 1/0;"));
            var migrator = new SchemaMigrator(this.database, migrations, this.LoadSchemaVersionsScript());

            Assert.ThrowsExactly<SqlException>(() => migrator.Migrate());

            Assert.AreEqual(failingVersion - 1, migrator.GetCurrentVersion(), "Failed migration can't be recorded.");
            Assert.AreEqual(0, this.Scalar<int>("SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Broken'"),
                "Failed migration has to be rolled back.");
        }

        private string LoadSchemaVersionsScript()
        {
            return SchemaMigration.LoadSchemaVersionsScript(SqlServerDialect.ID);
        }

        private void Execute(string sql)
        {
            using (DbSession session = this.database.Open())
            {
                session.Execute(sql);
            }
        }

        private T Scalar<T>(string sql)
        {
            using (DbSession session = this.database.Open())
            {
                return session.ExecuteScalar<T>(sql);
            }
        }
    }
}
