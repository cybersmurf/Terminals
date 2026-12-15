using System;
using System.Data.SqlClient;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Data;
using Tests.Connections;
using Tests.FilePersisted;
using Tests.SqlPersisted;

namespace Tests.Persistence
{
    /// <summary>
    /// MS SQL Server store using LocalDB and the deployed test database file.
    /// The store is cleared using plain ADO.NET, so it doesn't depend on the persistence implementation.
    /// Test classes using this store need to deploy the database files,
    /// see <see cref="TestsLab.DATABASE_MDF"/> and <see cref="TestsLab.DATABASE_LOG"/>.
    /// </summary>
    internal class SqlServerPersistenceTestStore : IPersistenceTestStore
    {
        /// <summary>
        /// Test category of tests requiring the LocalDB instance, allows to filter them out, where LocalDB isn't available.
        /// </summary>
        internal const string CATEGORY = "SqlServer";

        /// <summary>
        /// Order respects foreign keys, dependent tables first.
        /// </summary>
        private static readonly string[] tablesToClear =
        {
            "FavoritesInGroup", "History", "Favorites", "BeforeConnectExecute", "Security",
            "DisplayOptions", "Groups", "CredentialBase", "Credentials"
        };

        private readonly Settings settings = Settings.Instance;

        public void Reset(TestContext testContext)
        {
            string deploymentDirectory = testContext.DeploymentDirectory;
            RemoveReadOnlyAttribute(deploymentDirectory, "Terminals.mdf");
            RemoveReadOnlyAttribute(deploymentDirectory, "Terminals_log.ldf");
            FilePersistedTestLab.SetDefaultFileLocations();
            TestsLab.AssignDeploymentDirConnectionString(this.settings, deploymentDirectory);
            this.settings.DatabaseMasterPassword = String.Empty;
            this.ExecuteCommand("UPDATE Options SET Value = '' WHERE PropertyName = 'MasterPasswordKey'");
            this.ClearTables();
        }

        public IPersistence CreatePersistence()
        {
            return TestsLab.CreateSqlPersistence(TestConnectionManager.Instance);
        }

        public void Cleanup()
        {
            this.ClearTables();
        }

        private void ClearTables()
        {
            foreach (string table in tablesToClear)
            {
                this.ExecuteCommand("DELETE FROM " + table);
            }
        }

        private void ExecuteCommand(string commandText)
        {
            using (var connection = new SqlConnection(this.settings.ConnectionString))
            using (SqlCommand command = connection.CreateCommand())
            {
                connection.Open();
                command.CommandText = commandText;
                command.ExecuteNonQuery();
            }
        }

        private static void RemoveReadOnlyAttribute(string deploymentDirectory, string fileName)
        {
            string fullPath = Path.Combine(deploymentDirectory, fileName);
            File.SetAttributes(fullPath, FileAttributes.Normal);
        }
    }
}
