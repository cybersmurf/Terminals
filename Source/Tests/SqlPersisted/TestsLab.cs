using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Connections;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.Sql;
using Tests.Connections;
using Tests.FilePersisted;
using Tests.Persistence;

namespace Tests.SqlPersisted
{
    /// <summary>
    /// Shared configured store used by all SQL persistence tests
    /// </summary>
    public class TestsLab
    {
        protected const string FAVORITE_NAME = "test";

        protected const string FAVORITE_SERVERNAME = "test_server";

        /// <summary>
        /// Gets sample text value to be checked in tests when used as password, user name or another tested value
        /// </summary>
        protected const string VALIDATION_VALUE = "AAA";

        /// <summary>
        /// Gets second sample text value to be checked in tests when used as password, user name or another tested value
        /// </summary>
        protected const string VALIDATION_VALUE_B = "BBB";

        private readonly Settings settings = Settings.Instance;
        /// <summary>
        ///Gets or sets the test context which provides
        ///information about and functionality for the current test run.
        ///</summary>
        public TestContext TestContext { get; set; }

        /// <summary>
        /// Gets the data store on which tests should be performed
        /// </summary>
        internal SqlPersistence PrimaryPersistence { get; private set; }

        internal SqlPersistence SecondaryPersistence { get; private set; }

        /// <summary>
        /// Gets second connector to lab database. Used to check, if data reached the store
        /// </summary>
        internal TestDatabase CheckDatabase { get; private set; }

        internal IFavorites PrimaryFavorites
        {
            get
            {
                return this.PrimaryPersistence.Favorites;
            }
        }

        internal IFavorites SecondaryFavorites
        {
            get
            {
                return this.SecondaryPersistence.Favorites;
            }
        }

        internal IFactory PrimaryFactory { get { return this.PrimaryPersistence.Factory; } }

        /// <summary>
        /// Initializes data connectors on beginning of each test.
        /// </summary>
        protected void InitializeTestLab()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            this.SetTestDatabaseConnectionString();

            // first reset the database password, then continue with other initializations
            this.CheckDatabase = new TestDatabase(this.settings.ConnectionString);
            this.CheckDatabase.UpdateMasterPassword(String.Empty);

            this.PrimaryPersistence = CreateSqlPersistence();
            this.SecondaryPersistence = CreateSqlPersistence();

            this.ClearTestLab(); // because of failed previous tests
        }

        private static SqlPersistence CreateSqlPersistence()
        {
            return CreateSqlPersistence(TestConnectionManager.Instance);
        }

        internal static SqlPersistence CreateSqlPersistence(ConnectionManager connectionManager)
        {
            return CreateSqlPersistence(connectionManager, new SqlServerDialect());
        }

        internal static SqlPersistence CreateSqlPersistence(ConnectionManager connectionManager, IDbDialect dialect,
            Terminals.Data.DB.Access.AccessPrincipal principal = null)
        {
            var icons = TestConnectionManager.CreateTestFavoriteIcons();
            var persistence = new SqlPersistence(icons, connectionManager, dialect);
            persistence.Principal = principal;
            persistence.Initialize();
            return persistence;
        }

        protected void SetTestDatabaseConnectionString()
        {
            SharedTestDatabase.AssignConnectionString(this.settings);
        }

        /// <summary>
        /// Cleans up all tables in test database
        /// </summary>
        protected void ClearTestLab()
        {
            const string DELETE_COMMAND = @"DELETE FROM ";
            // first clear dependences from both Favorites and groups table because of constraints
            TestDatabase checkQueries = this.CheckDatabase;

            checkQueries.Execute(DELETE_COMMAND + "FavoritesInGroup");
            checkQueries.Execute(DELETE_COMMAND + "History");

            checkQueries.Execute(DELETE_COMMAND + "BeforeConnectExecute");
            checkQueries.Execute(DELETE_COMMAND + "Security");
            checkQueries.Execute(DELETE_COMMAND + "DisplayOptions");
            checkQueries.Execute(DELETE_COMMAND + "Favorites");
            checkQueries.Execute("UPDATE Groups SET ParentId = NULL");
            checkQueries.Execute(DELETE_COMMAND + "Groups");

            checkQueries.Execute(DELETE_COMMAND + "Credentials");
            checkQueries.Execute(DELETE_COMMAND + "CredentialBase");
        }

        /// <summary>
        /// Creates new test favorite using primary persistence. Returns this newly created instance.
        /// Doesn't add it to the persistence.
        /// </summary>
        internal DbFavorite CreateTestFavorite()
        {
            var favorite = this.PrimaryFactory.CreateFavorite() as DbFavorite;
            favorite.Name = FAVORITE_NAME;
            favorite.ServerName = FAVORITE_SERVERNAME;
            return favorite;
        }

        /// <summary>
        /// Creates test favorite and adds it to the primary persistence.
        /// Returns newly created favorite
        /// </summary>
        internal DbFavorite AddFavoriteToPrimaryPersistence()
        {
            DbFavorite favorite = this.CreateTestFavorite();
            this.PrimaryFavorites.Add(favorite);
            return favorite;
        }

        protected void AssertStoredCredentialsCount()
        {
            int storedCredentials = this.CheckDatabase.Count("CredentialBase");
            Assert.AreEqual(1, storedCredentials, "Apply credentials changed the credentials count");
        }
    }
}
