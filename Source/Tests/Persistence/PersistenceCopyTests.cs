using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Common.Connections;
using Terminals.Configuration;
using Terminals.Connections.Rdp;
using Terminals.Data;
using Terminals.Data.Credentials;
using Terminals.Data.DB;
using Terminals.Data.Sql;
using Tests.Connections;
using Tests.FilePersisted;

namespace Tests.Persistence
{
    /// <summary>
    /// Copies data between the favorites file and SQLite database protected by database password,
    /// so the passwords have to be encrypted again by another key.
    /// </summary>
    [TestClass]
    public class PersistenceCopyTests
    {
        private const string DATABASE_PASSWORD = "DatabaseSecret";

        private const string FAVORITE_NAME = "Server A";

        private const string CREDENTIAL_NAME = "Admin";

        private const string CREDENTIAL_PASSWORD = "CredentialSecret";

        private const string FAVORITE_PASSWORD = "FavoriteSecret";

        private const string GATEWAY_PASSWORD = "GatewaySecret";

        private string databaseFile;

        private OtherStore database;

        private FavoriteIcons icons;

        [TestInitialize]
        public void CreateStores()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            DeleteDataFiles();
            this.icons = TestConnectionManager.CreateTestFavoriteIcons();

            this.databaseFile = Path.Combine(Path.GetTempPath(), "TerminalsCopyTest_" + Path.GetRandomFileName() + ".db");
            var builder = new SqliteConnectionStringBuilder { DataSource = this.databaseFile };
            string connectionString = builder.ToString();
            var sqlDatabase = new SqlDatabase(new SqliteDialect(), () => connectionString);
            new SchemaMigrator(sqlDatabase).Migrate();
            TestConnectionResult passwordSet = DatabasePasswordUpdate.UpdateMastrerPassord(sqlDatabase, string.Empty, DATABASE_PASSWORD);
            Assert.IsTrue(passwordSet.Successful, passwordSet.ErroMessage);
            this.database = OtherStore.Database(new SqliteDialect(), connectionString, DATABASE_PASSWORD);
        }

        [TestCleanup]
        public void DeleteStores()
        {
            DeleteDataFiles();
            SqliteConnection.ClearAllPools();
            if (File.Exists(this.databaseFile))
                File.Delete(this.databaseFile);
        }

        [TestMethod]
        public void FileToDatabase_Run_CopiesFavoritesGroupsAndCredentials()
        {
            IPersistence file = FilePersistedTestLab.CreateFilePersistence();
            FillStore(file);

            PersistenceCopyResult result = this.Copy(file, this.OpenDatabase(file, true), new PersistenceCopyOptions());

            Assert.AreEqual(1, result.FavoritesCopied);
            Assert.AreEqual(2, result.GroupsCreated);
            Assert.AreEqual(1, result.CredentialsCopied);
            AssertCopiedStore(this.OpenDatabase(file, false));
        }

        [TestMethod]
        public void DatabaseToFile_Run_CopiesFavoritesGroupsAndCredentials()
        {
            IPersistence emptyFile = FilePersistedTestLab.CreateFilePersistence();
            IPersistence sqlite = this.OpenDatabase(emptyFile, true);
            FillStore(sqlite);

            IPersistence file = OtherStore.File().Open(sqlite, true, this.icons, TestConnectionManager.Instance);
            this.Copy(sqlite, file, new PersistenceCopyOptions());

            AssertCopiedStore(FilePersistedTestLab.CreateFilePersistence());
        }

        [TestMethod]
        public void WithoutCredentials_Run_CopiesFavoriteWithoutCredentialReference()
        {
            IPersistence file = FilePersistedTestLab.CreateFilePersistence();
            FillStore(file);
            var options = new PersistenceCopyOptions { CopyCredentials = false };

            PersistenceCopyResult result = this.Copy(file, this.OpenDatabase(file, true), options);

            IPersistence check = this.OpenDatabase(file, false);
            Assert.AreEqual(0, result.CredentialsCopied);
            Assert.AreEqual(0, check.Credentials.Count());
            IFavorite copied = check.Favorites[FAVORITE_NAME];
            Assert.AreEqual(System.Guid.Empty, copied.Security.Credential);
            Assert.AreEqual(FAVORITE_PASSWORD, new GuardedCredential(copied.Security, check.Security).Password);
        }

        [TestMethod]
        public void ExistingFavorite_RunSkipping_KeepsTargetFavorite()
        {
            PersistenceCopyResult result = this.CopyTwice(DuplicateFavorites.Skip);

            IPersistence check = this.OpenDatabase(FilePersistedTestLab.CreateFilePersistence(), false);
            Assert.AreEqual(1, result.FavoritesSkipped);
            Assert.AreEqual(1, result.CredentialsSkipped, "Existing credential set has to be reused.");
            Assert.AreEqual("changed.server.local", check.Favorites[FAVORITE_NAME].ServerName);
        }

        [TestMethod]
        public void ExistingFavorite_RunOverwriting_ReplacesTargetFavorite()
        {
            this.CopyTwice(DuplicateFavorites.Overwrite);

            IPersistence check = this.OpenDatabase(FilePersistedTestLab.CreateFilePersistence(), false);
            Assert.AreEqual(1, check.Favorites.Count());
            Assert.AreEqual("a.server.local", check.Favorites[FAVORITE_NAME].ServerName);
        }

        [TestMethod]
        public void ExistingFavorite_RunRenaming_AddsCopyWithNewName()
        {
            this.CopyTwice(DuplicateFavorites.Rename);

            IPersistence check = this.OpenDatabase(FilePersistedTestLab.CreateFilePersistence(), false);
            Assert.AreEqual(2, check.Favorites.Count());
            IFavorite renamed = check.Favorites[FAVORITE_NAME + "_(copy)"];
            Assert.IsNotNull(renamed, "Copy has to be added under new name.");
            Assert.AreEqual("Child", renamed.Groups.Single().Name);
        }

        [TestMethod]
        public void FileToFile_Open_RefusesTheSameStore()
        {
            IPersistence file = FilePersistedTestLab.CreateFilePersistence();

            Assert.ThrowsExactly<System.InvalidOperationException>(() =>
                OtherStore.File().Open(file, true, this.icons, TestConnectionManager.Instance));
        }

        private PersistenceCopyResult CopyTwice(DuplicateFavorites duplicates)
        {
            IPersistence file = FilePersistedTestLab.CreateFilePersistence();
            FillStore(file);
            IPersistence sqlite = this.OpenDatabase(file, true);
            this.Copy(file, sqlite, new PersistenceCopyOptions());
            IFavorite target = sqlite.Favorites[FAVORITE_NAME];
            target.ServerName = "changed.server.local";
            sqlite.Favorites.Update(target);

            return this.Copy(file, sqlite, new PersistenceCopyOptions { Duplicates = duplicates });
        }

        private PersistenceCopyResult Copy(IPersistence source, IPersistence target, PersistenceCopyOptions options)
        {
            return new PersistenceCopy(source, target, this.icons, options).Run();
        }

        private IPersistence OpenDatabase(IPersistence current, bool asTarget)
        {
            return this.database.Open(current, asTarget, this.icons, TestConnectionManager.Instance);
        }

        private static void FillStore(IPersistence persistence)
        {
            ICredentialSet credential = persistence.Factory.CreateCredentialSet();
            credential.Name = CREDENTIAL_NAME;
            var guardedCredential = new GuardedCredential(credential, persistence.Security);
            guardedCredential.UserName = "admin";
            guardedCredential.Password = CREDENTIAL_PASSWORD;
            persistence.Credentials.Add(credential);

            IGroup parent = persistence.Factory.CreateGroup("Parent");
            persistence.Groups.Add(parent);
            IGroup child = persistence.Factory.CreateGroup("Child");
            child.Parent = parent;
            persistence.Groups.Add(child);

            IFavorite favorite = persistence.Factory.CreateFavorite();
            favorite.Name = FAVORITE_NAME;
            favorite.ServerName = "a.server.local";
            favorite.Notes = "Copied notes";
            TestConnectionManager.Instance.ChangeProtocol(favorite, KnownConnectionConstants.RDP);
            favorite.Port = 3390;
            favorite.Display.Width = 1280;
            favorite.ExecuteBeforeConnect.Command = "cmd.exe";
            favorite.Security.Credential = credential.Id;
            new GuardedCredential(favorite.Security, persistence.Security).Password = FAVORITE_PASSWORD;
            var rdpOptions = (RdpOptions)favorite.ProtocolProperties;
            new GuardedCredential(rdpOptions.TsGateway.Security, persistence.Security).Password = GATEWAY_PASSWORD;
            persistence.Favorites.Add(favorite);
            persistence.Groups.AddFavorite(child, favorite);
        }

        private static void AssertCopiedStore(IPersistence copied)
        {
            ICredentialSet credential = copied.Credentials[CREDENTIAL_NAME];
            Assert.IsNotNull(credential, "Stored credential set wasn't copied.");
            Assert.AreEqual(CREDENTIAL_PASSWORD, new GuardedCredential(credential, copied.Security).Password,
                "Password of credential set has to be encrypted by the target key.");

            IGroup child = copied.Groups["Child"];
            Assert.IsNotNull(child, "Group wasn't copied.");
            Assert.AreEqual("Parent", child.Parent.Name, "Groups hierarchy wasn't copied.");

            IFavorite favorite = copied.Favorites[FAVORITE_NAME];
            Assert.IsNotNull(favorite, "Favorite wasn't copied.");
            Assert.AreEqual("a.server.local", favorite.ServerName);
            Assert.AreEqual(3390, favorite.Port);
            Assert.AreEqual("Copied notes", favorite.Notes);
            Assert.AreEqual(1280, favorite.Display.Width);
            Assert.AreEqual("cmd.exe", favorite.ExecuteBeforeConnect.Command);
            Assert.AreEqual("Child", favorite.Groups.Single().Name);
            Assert.AreEqual(credential.Id, favorite.Security.Credential, "Favorite has to reference the copied credential set.");
            Assert.AreEqual(FAVORITE_PASSWORD, new GuardedCredential(favorite.Security, copied.Security).Password);
            var rdpOptions = (RdpOptions)favorite.ProtocolProperties;
            Assert.AreEqual(GATEWAY_PASSWORD, new GuardedCredential(rdpOptions.TsGateway.Security, copied.Security).Password,
                "Gateway password has to be encrypted by the target key.");
        }

        private static void DeleteDataFiles()
        {
            FileLocations locations = Settings.Instance.FileLocations;
            File.Delete(locations.Favorites);
            File.Delete(locations.Credentials);
            File.Delete(FileLocations.HistoryFullFileName);
        }
    }
}
