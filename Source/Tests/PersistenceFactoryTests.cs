using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.Sql;
using Tests.Connections;
using Tests.FilePersisted;
using Tests.Persistence;

namespace Tests
{
    [TestClass]
    public class PersistenceFactoryTests
    {
        // no password -> Initialize -> START
        // *password prompt ->     password valid ->  Persistence initialize -> START 
        //        (cancel) -> EXIT      (invalid) ->  *         (SQL failed) -> User wants fallbact from ->       Initialize -> START
        //                                                    (Files failed) -> EXIT                (NO) -> EXIT    (FAILED) -> EXIT

        private const string EXPECTED_PASSWORD = "ExpectedPassword";

        private const string NOT_EXISTING_DATABASE = @"Data Source=(localdb)\MSSQLLocalDB;AttachDbFilename=C:\NotExisting\Terminals.mdf;Integrated Security=True;";
        private bool passwordRequested;
        private bool exitCalled;
        private bool fallbackRequested;
        private PersistenceFactory factory;
        private AuthenticationPrompt authenticationPrompt;
        private Settings settings;
        public TestContext TestContext { get; set; }

        [TestInitialize]
        public void TestInitialize()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            this.settings = Settings.Instance;
            this.settings.PersistenceType = FilePersistence.TYPE_ID;
            this.settings.DatabaseProvider = string.Empty;
            this.passwordRequested = false;
            this.exitCalled = false;
            this.fallbackRequested = false;
            this.authenticationPrompt = new AuthenticationPrompt();
            this.factory = new PersistenceFactory(Settings.Instance, TestConnectionManager.Instance, TestConnectionManager.CreateTestFavoriteIcons());
        }

        [TestMethod]
        public void FilePersistenceNoMasterPassword_Authenticate_CallsNoCallback()
        {
            this.Authenticate(false, string.Empty);
            Assert.IsTrue(!this.exitCalled && !this.passwordRequested && !this.fallbackRequested);
        }

        [TestMethod]
        public void SqlPersistenceNoMasterPassword_Authenticate_CallsNoCallback()
        {
            this.SetupDatabasePersistence(true);
            this.Authenticate(false, string.Empty);
            Assert.IsTrue(!this.exitCalled && !this.passwordRequested && !this.fallbackRequested);
        }

        [TestMethod]
        public void SqlPersistenceMasterPassword_Authenticate_AsksForMasterPassword()
        {
            this.SetupDatabasePersistence(true);
            this.authenticationPrompt.Password = EXPECTED_PASSWORD;
            this.Authenticate();
            Assert.IsTrue(!this.exitCalled && this.passwordRequested && !this.fallbackRequested);
        }

        [TestMethod]
        public void SqlPersistenceMasterPasswordWrongConnectionStringNoFallBack_Authenticate_Exits()
        {
            this.SetupDatabasePersistence(false);
            this.authenticationPrompt.Password = EXPECTED_PASSWORD;
            this.Authenticate();
            Assert.IsTrue(this.exitCalled && this.passwordRequested && this.fallbackRequested);
        }

        [TestMethod]
        public void SqlPersistenceMasterPasswordWrongConnectionStringFallBack_Authenticate_CreatesFilePersistence()
        {
            this.SetupDatabasePersistence(false);
            this.authenticationPrompt.Password = EXPECTED_PASSWORD;
            this.Authenticate(true);
            Assert.IsTrue(!this.exitCalled && this.passwordRequested && this.fallbackRequested);
        }

        private void SetupDatabasePersistence(bool existingDatabase)
        {
            this.settings.PersistenceType = SqlPersistence.TYPE_ID;
            SharedTestDatabase.AssignConnectionString(this.settings);

            if (!existingDatabase)
                this.settings.ConnectionString = NOT_EXISTING_DATABASE;
        }

        [TestMethod]
        public void NoDatabaseProvider_CreatePersistence_CreatesSqlPersistence()
        {
            this.settings.PersistenceType = SqlPersistence.TYPE_ID;
            IPersistence persistence = this.factory.CreatePersistence();
            Assert.IsInstanceOfType(persistence, typeof(SqlPersistence), "Configurations without provider have to use MS SQL Server.");
        }

        [TestMethod]
        public void SqlServerProvider_CreatePersistence_CreatesSqlPersistence()
        {
            this.settings.PersistenceType = SqlPersistence.TYPE_ID;
            this.settings.DatabaseProvider = SqlServerDialect.ID;
            IPersistence persistence = this.factory.CreatePersistence();
            Assert.IsInstanceOfType(persistence, typeof(SqlPersistence));
        }

        [TestMethod]
        [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X64, SqlitePersistenceTestStore.NATIVE_X64_DIRECTORY)]
        [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X86, SqlitePersistenceTestStore.NATIVE_X86_DIRECTORY)]
        public void NewSqliteFile_Authenticate_CreatesSchemaAndStarts()
        {
            string file = Path.Combine(Path.GetTempPath(), "TerminalsStartupTest_" + Path.GetRandomFileName() + ".db");
            try
            {
                // no application master password, the file persistence is configured by test initialization
                this.SetupMasterPassword(string.Empty);
                this.settings.PersistenceType = SqlPersistence.TYPE_ID;
                this.settings.DatabaseProvider = SqliteDialect.ID;
                this.settings.PersistenceSecurity = new SqlPersistenceSecurity();
                this.settings.ConnectionString = new SqliteConnectionStringBuilder { DataSource = file }.ToString();

                IPersistence persistence = this.factory.CreatePersistence();
                IPersistence started = this.factory.AuthenticateByMasterPassword(persistence, this.SetupStartupUi(false).Object);

                Assert.IsTrue(!this.exitCalled && !this.fallbackRequested, "Empty SQLite file has to be initialized on startup.");
                Assert.AreSame(persistence, started);
                Assert.AreEqual(0, started.Favorites.Count());
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                File.Delete(file);
            }
        }

        [TestMethod]
        public void UnknownProvider_CreatePersistence_FallsBackToFilePersistence()
        {
            this.settings.PersistenceType = SqlPersistence.TYPE_ID;
            this.settings.DatabaseProvider = "UnknownDatabase";
            IPersistence persistence = this.factory.CreatePersistence();
            Assert.IsInstanceOfType(persistence, typeof(FilePersistence), "Not supported provider has to behave like not available database.");
        }

        [TestMethod]
        public void CancelPasswordPrompt_Authenticate_CallsExit()
        {
            this.authenticationPrompt.Canceled = true;
            this.Authenticate();
            Assert.IsTrue(this.exitCalled && this.passwordRequested && !this.fallbackRequested);
        }

        [TestMethod]
        public void FilePersistenceMasterPassword_Authenticate_AsksForMasterPassword()
        {
            this.authenticationPrompt.Password = EXPECTED_PASSWORD;
            this.Authenticate();
            Assert.IsTrue(!this.exitCalled && this.passwordRequested && !this.fallbackRequested);
        }

        private void Authenticate(bool userWantsFallback = false, string expectedMasterPassword = EXPECTED_PASSWORD)
        {
            this.SetupMasterPassword(expectedMasterPassword);
            Mock<IStartupUi> startupUiMock = this.SetupStartupUi(userWantsFallback);
            IPersistence persistence = this.factory.CreatePersistence();
            this.factory.AuthenticateByMasterPassword(persistence, startupUiMock.Object);
        }

        private void SetupMasterPassword(string expectedMasterPassword)
        {
            IPersistence persistence = this.factory.CreatePersistence();
            persistence.Initialize();
            persistence.Security.UpdateMasterPassword(expectedMasterPassword);
        }

        private Mock<IStartupUi> SetupStartupUi(bool userWantsFallback)
        {
            var startupUiMock = new Mock<IStartupUi>();
            startupUiMock.Setup(ui => ui.Exit())
                .Callback(() => this.exitCalled = true);
            startupUiMock.Setup(ui => ui.UserWantsFallback())
                .Returns(userWantsFallback)
                .Callback(() => this.fallbackRequested = true);
                
            startupUiMock.Setup(ui => ui.KnowsUserPassword(It.IsAny<bool>()))
                .Callback(() => this.passwordRequested = true)
                .Returns(this.authenticationPrompt);
            return startupUiMock;
        }
    }
}
