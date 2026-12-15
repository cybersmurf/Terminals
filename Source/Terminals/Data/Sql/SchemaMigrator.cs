using System;
using System.Collections.Generic;
using System.Linq;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// Creates or upgrades the database schema by versioned scripts of the dialect.
    /// Applied versions are recorded in SchemaVersions table. Database created by older Terminals
    /// (without the table, but with the Favorites table) is recognized as version 1.
    /// </summary>
    internal class SchemaMigrator
    {
        internal const string SCHEMA_VERSIONS_TABLE = "SchemaVersions";

        /// <summary>
        /// Version of the schema created by Terminals 3.x and 4.0, before the migrations were introduced.
        /// </summary>
        internal const int BASELINE_VERSION = 1;

        private const string BASELINE_TABLE = "Favorites";

        private const string SELECT_VERSION = "SELECT MAX([Version]) FROM [SchemaVersions]";

        private const string INSERT_VERSION =
            "INSERT INTO [SchemaVersions] ([Version], [Description], [AppliedOn]) VALUES (@Version, @Description, @AppliedOn)";

        private readonly SqlDatabase database;

        private readonly List<SchemaMigration> migrations;

        private readonly string schemaVersionsScript;

        /// <summary>
        /// Gets the version of the schema required by this application.
        /// </summary>
        internal int LatestVersion
        {
            get { return this.migrations.Count == 0 ? 0 : this.migrations.Max(migration => migration.Version); }
        }

        internal SchemaMigrator(SqlDatabase database)
            : this(database, SchemaMigration.LoadEmbedded(database.Dialect.Id),
                  SchemaMigration.LoadSchemaVersionsScript(database.Dialect.Id))
        {
        }

        internal SchemaMigrator(SqlDatabase database, IEnumerable<SchemaMigration> migrations, string schemaVersionsScript)
        {
            this.database = database;
            this.migrations = migrations.OrderBy(migration => migration.Version).ToList();
            this.schemaVersionsScript = schemaVersionsScript;
        }

        /// <summary>
        /// Returns version of the database schema. Zero means empty database.
        /// </summary>
        internal int GetCurrentVersion()
        {
            using (DbSession session = this.database.Open())
            {
                return this.GetCurrentVersion(session);
            }
        }

        private int GetCurrentVersion(DbSession session)
        {
            if (this.TableExists(session, SCHEMA_VERSIONS_TABLE))
                return session.ExecuteScalar<int?>(SELECT_VERSION) ?? 0;

            return this.TableExists(session, BASELINE_TABLE) ? BASELINE_VERSION : 0;
        }

        /// <summary>
        /// Applies all missing migrations, each of them in its own transaction.
        /// Returns number of applied migrations.
        /// </summary>
        /// <exception cref="InvalidOperationException">The database schema is newer than the application.</exception>
        internal int Migrate()
        {
            int current = this.EnsureSchemaVersions();
            if (current > this.LatestVersion)
            {
                string message = string.Format("Database schema version {0} is newer than supported version {1}.",
                    current, this.LatestVersion);
                throw new InvalidOperationException(message);
            }

            List<SchemaMigration> pending = this.migrations.Where(migration => migration.Version > current).ToList();
            foreach (SchemaMigration migration in pending)
            {
                this.Apply(migration);
            }

            this.database.ResetSchemaVersion();
            return pending.Count;
        }

        /// <summary>
        /// Creates the table of applied versions, if missing. Database of older Terminals is registered
        /// as baseline version, because its schema already exists. Returns the current version.
        /// </summary>
        private int EnsureSchemaVersions()
        {
            using (DbSession session = this.database.OpenTransaction())
            {
                if (this.TableExists(session, SCHEMA_VERSIONS_TABLE))
                    return this.GetCurrentVersion(session);

                bool existingSchema = this.TableExists(session, BASELINE_TABLE);
                session.Execute(this.schemaVersionsScript);

                int current = 0;
                if (existingSchema)
                {
                    RecordVersion(session, BASELINE_VERSION, "Existing database");
                    current = BASELINE_VERSION;
                }

                session.Commit();
                return current;
            }
        }

        private void Apply(SchemaMigration migration)
        {
            using (DbSession session = this.database.OpenTransaction())
            {
                session.Execute(migration.Script);
                RecordVersion(session, migration.Version, migration.Description);
                session.Commit();
            }
        }

        private static void RecordVersion(DbSession session, int version, string description)
        {
            session.Execute(INSERT_VERSION, new { Version = version, Description = description, AppliedOn = DateTime.UtcNow });
        }

        private bool TableExists(DbSession session, string tableName)
        {
            return session.ExecuteScalar<int>(this.database.Dialect.TableExistsQuery, new { TableName = tableName }) > 0;
        }
    }
}
