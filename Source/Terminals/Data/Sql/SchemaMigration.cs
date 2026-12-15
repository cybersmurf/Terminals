using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// One versioned SQL script changing the database schema. Scripts are embedded resources
    /// named "Terminals.Migrations.{dialect}.{version}_{description}.sql".
    /// </summary>
    internal class SchemaMigration
    {
        internal const string RESOURCE_PREFIX = "Terminals.Migrations.";

        internal const string SCHEMA_VERSIONS_SCRIPT = "SchemaVersions";

        private const string EXTENSION = ".sql";

        internal int Version { get; }

        internal string Description { get; }

        internal string Script { get; }

        internal SchemaMigration(int version, string description, string script)
        {
            this.Version = version;
            this.Description = description;
            this.Script = script;
        }

        /// <summary>
        /// Loads all numbered migrations of the dialect ordered by version.
        /// </summary>
        internal static List<SchemaMigration> LoadEmbedded(string dialectId)
        {
            var migrations = new List<SchemaMigration>();
            string prefix = RESOURCE_PREFIX + dialectId + ".";
            Assembly assembly = typeof(SchemaMigration).Assembly;

            foreach (string resourceName in assembly.GetManifestResourceNames())
            {
                SchemaMigration migration = TryParse(assembly, resourceName, prefix);
                if (migration != null)
                    migrations.Add(migration);
            }

            migrations.Sort((first, second) => first.Version.CompareTo(second.Version));
            return migrations;
        }

        /// <summary>
        /// Loads the script creating the table of applied migrations for required dialect.
        /// </summary>
        internal static string LoadSchemaVersionsScript(string dialectId)
        {
            string resourceName = RESOURCE_PREFIX + dialectId + "." + SCHEMA_VERSIONS_SCRIPT + EXTENSION;
            return ReadResource(typeof(SchemaMigration).Assembly, resourceName);
        }

        private static SchemaMigration TryParse(Assembly assembly, string resourceName, string prefix)
        {
            if (!resourceName.StartsWith(prefix, StringComparison.Ordinal) ||
                !resourceName.EndsWith(EXTENSION, StringComparison.OrdinalIgnoreCase))
                return null;

            string fileName = resourceName.Substring(prefix.Length, resourceName.Length - prefix.Length - EXTENSION.Length);
            int separator = fileName.IndexOf('_');
            int version;
            if (separator <= 0 || !int.TryParse(fileName.Substring(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out version))
                return null;

            string description = fileName.Substring(separator + 1);
            string script = ReadResource(assembly, resourceName);
            return new SchemaMigration(version, description, script);
        }

        private static string ReadResource(Assembly assembly, string resourceName)
        {
            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new InvalidOperationException("Missing database script " + resourceName);

                using (var reader = new StreamReader(stream))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        public override string ToString()
        {
            return string.Format("SchemaMigration:{0}_{1}", this.Version, this.Description);
        }
    }
}
