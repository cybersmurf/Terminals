using System;
#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.DB.Access;
using Terminals.Data.Sql;
using Tests.Connections;
using Tests.FilePersisted;
using Tests.SqlPersisted;

namespace Tests.Persistence
{
    /// <summary>
    /// MS SQL Server store using the LocalDB database created by the schema migrations,
    /// see <see cref="SharedTestDatabase"/>.
    /// The store is cleared using plain ADO.NET, so it doesn't depend on the persistence implementation.
    /// </summary>
    internal class SqlServerPersistenceTestStore : ISqlPersistenceTestStore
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
            "GroupPermissions", "FavoritesInGroup", "History", "Favorites", "BeforeConnectExecute", "Security",
            "DisplayOptions", "Groups", "CredentialBase", "Credentials"
        };

        private readonly Settings settings = Settings.Instance;

        public void Reset(TestContext testContext)
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            SharedTestDatabase.AssignConnectionString(this.settings);
            this.settings.DatabaseMasterPassword = String.Empty;
            this.ExecuteCommand("UPDATE Options SET Value = '' WHERE PropertyName = 'MasterPasswordKey'");
            this.ExecuteCommand("DELETE FROM Options WHERE PropertyName = 'PasswordFormat'");
            this.ClearTables();
        }

        public IPersistence CreatePersistence()
        {
            return TestsLab.CreateSqlPersistence(TestConnectionManager.Instance);
        }

        public SqlPersistence CreatePersistence(AccessPrincipal principal)
        {
            return TestsLab.CreateSqlPersistence(TestConnectionManager.Instance, new SqlServerDialect(), principal);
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
    }
}
