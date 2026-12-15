using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Data.Credentials;
using Terminals.Security;
using Tests.Connections;
using Tests.FilePersisted;
using Tests.Helpers;

namespace Tests.Passwords
{
    /// <summary>
    /// Upgrade of master password key derivation and master password remembered in Windows Credential Manager.
    /// </summary>
    [TestClass]
    public class MasterPasswordUpgradeTests
    {
        private const string MASTER_PASSWORD = "Upgrade master";
        private const string FAVORITE_PASSWORD = "Favorite secret";

        private Settings settings;
        private PersistenceFactory factory;
        private AuthenticationPrompt prompt;
        private int promptsCount;

        [TestInitialize]
        public void TestInitialize()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            this.settings = Settings.Instance;
            this.settings.PersistenceType = FilePersistence.TYPE_ID;
            this.settings.DatabaseProvider = string.Empty;
            File.Delete(this.settings.FileLocations.Favorites);
            this.factory = new PersistenceFactory(this.settings, TestConnectionManager.Instance, TestConnectionManager.CreateTestFavoriteIcons());
            this.prompt = new AuthenticationPrompt { Password = MASTER_PASSWORD };
            this.promptsCount = 0;
        }

        [TestCleanup]
        public void TestCleanup()
        {
            var security = new PersistenceSecurity { MasterPasswordStore = new FakeMasterPasswordStore() };
            security.UpdateMasterPassword(string.Empty);
            File.Delete(this.settings.FileLocations.Favorites);
        }

        [TestMethod]
        public void LegacyMasterPassword_Authenticate_UpgradesKeyDerivationAndKeepsPasswords()
        {
            Guid favoriteId = this.CreateFavoriteWithLegacyMasterPassword();

            IPersistence upgraded = this.AuthenticateAndInitialize();

            StringAssert.StartsWith(this.settings.MasterPasswordHash, PasswordFunctions2.SHA256_FORMAT_PREFIX);
            Assert.AreEqual(FAVORITE_PASSWORD, GetFavoritePassword(upgraded, favoriteId), "Password has to be readable after upgrade.");

            IPersistence reloaded = this.AuthenticateAndInitialize();
            Assert.AreEqual(FAVORITE_PASSWORD, GetFavoritePassword(reloaded, favoriteId), "Password has to be readable after restart.");
            Assert.AreEqual(2, this.promptsCount);
        }

        [TestMethod]
        public void CurrentMasterPassword_Authenticate_DoesntUpgrade()
        {
            new PersistenceSecurity { MasterPasswordStore = new FakeMasterPasswordStore() }.UpdateMasterPassword(MASTER_PASSWORD);
            string stored = this.settings.MasterPasswordHash;

            IPersistence persistence = this.factory.CreatePersistence();
            persistence.Security.MasterPasswordStore = new FakeMasterPasswordStore();
            persistence.Security.Authenticate(retry => this.prompt);

            Assert.IsFalse(persistence.Security.UpgradeKeyDerivationIfRequired());
            Assert.AreEqual(stored, this.settings.MasterPasswordHash);
        }

        [TestMethod]
        public void LegacyPasswordFormat_Authenticate_ReencryptsToAuthenticatedFormat()
        {
            Guid favoriteId = this.CreateFavoriteWithCurrentMasterPassword();
            this.settings.PasswordFormat = 1;

            IPersistence upgraded = this.AuthenticateAndInitialize();

            Assert.AreEqual(Settings.CURRENT_PASSWORD_FORMAT, this.settings.PasswordFormat);
            IFavorite favorite = upgraded.Favorites[favoriteId];
            Assert.IsTrue(PasswordFunctions2.IsAuthenticatedFormat(favorite.Security.EncryptedPassword));
            Assert.AreEqual(FAVORITE_PASSWORD, GetFavoritePassword(upgraded, favoriteId));

            IPersistence reloaded = this.AuthenticateAndInitialize();
            Assert.AreEqual(FAVORITE_PASSWORD, GetFavoritePassword(reloaded, favoriteId), "Password has to be readable after restart.");
        }

        [TestMethod]
        public void UpdateMasterPassword_KeepsDefaultDomainAndUserName()
        {
            PersistenceSecurity original = this.settings.PersistenceSecurity;
            var security = new PersistenceSecurity { MasterPasswordStore = new FakeMasterPasswordStore() };
            this.settings.PersistenceSecurity = security;
            try
            {
                security.UpdateMasterPassword(MASTER_PASSWORD);
                this.settings.DefaultDomain = "EXAMPLE";
                this.settings.DefaultUsername = "DefaultUser";

                security.UpdateMasterPassword("Changed master");

                Assert.AreEqual("EXAMPLE", this.settings.DefaultDomain);
                Assert.AreEqual("DefaultUser", this.settings.DefaultUsername);
            }
            finally
            {
                this.settings.DefaultDomain = string.Empty;
                this.settings.DefaultUsername = string.Empty;
                this.settings.PersistenceSecurity = original;
            }
        }

        [TestMethod]
        public void UpdateMasterPassword_RemovesPlainTextFlickrToken()
        {
            PersistenceSecurity original = this.settings.PersistenceSecurity;
            var security = new PersistenceSecurity { MasterPasswordStore = new FakeMasterPasswordStore() };
            this.settings.PersistenceSecurity = security;
            var section = (TerminalsConfigurationSection)PrivateAccess.Invoke(this.settings, "GetSection");
            try
            {
                section.FlickrToken = "legacy-token";

                security.UpdateMasterPassword(MASTER_PASSWORD);

                Assert.AreEqual(string.Empty, section.FlickrToken);
            }
            finally
            {
                section.FlickrToken = string.Empty;
                this.settings.PersistenceSecurity = original;
            }
        }

        [TestMethod]
        public void RememberedPassword_Authenticate_DoesntPrompt()
        {
            var store = new FakeMasterPasswordStore();
            new PersistenceSecurity { MasterPasswordStore = store }.UpdateMasterPassword(MASTER_PASSWORD);
            store.Password = MASTER_PASSWORD;

            var security = new PersistenceSecurity { MasterPasswordStore = store };
            bool authenticated = security.Authenticate(this.CountPrompt);

            Assert.IsTrue(authenticated);
            Assert.AreEqual(0, this.promptsCount);
            Assert.IsTrue(security.IsMasterPasswordRemembered);
        }

        [TestMethod]
        public void InvalidRememberedPassword_Authenticate_PromptsAndRemovesIt()
        {
            var store = new FakeMasterPasswordStore();
            new PersistenceSecurity { MasterPasswordStore = store }.UpdateMasterPassword(MASTER_PASSWORD);
            store.Password = "old password";

            var security = new PersistenceSecurity { MasterPasswordStore = store };
            bool authenticated = security.Authenticate(this.CountPrompt);

            Assert.IsTrue(authenticated);
            Assert.AreEqual(1, this.promptsCount);
            Assert.IsNull(store.Password, "Invalid remembered password has to be removed.");
        }

        [TestMethod]
        public void RememberMasterPassword_StoresValidatedPasswordAndFollowsChanges()
        {
            var store = new FakeMasterPasswordStore();
            var security = new PersistenceSecurity { MasterPasswordStore = store };
            security.UpdateMasterPassword(MASTER_PASSWORD);

            security.RememberMasterPassword(true);
            Assert.AreEqual(MASTER_PASSWORD, store.Password);

            security.UpdateMasterPassword("Changed master");
            Assert.AreEqual("Changed master", store.Password, "Remembered password follows the master password change.");

            security.UpdateMasterPassword(string.Empty);
            Assert.IsNull(store.Password, "Removed master password can't stay remembered.");
        }

        [TestMethod]
        public void RememberMasterPassword_False_RemovesPassword()
        {
            var store = new FakeMasterPasswordStore();
            var security = new PersistenceSecurity { MasterPasswordStore = store };
            security.UpdateMasterPassword(MASTER_PASSWORD);
            security.RememberMasterPassword(true);

            security.RememberMasterPassword(false);

            Assert.IsNull(store.Password);
        }

        private Guid CreateFavoriteWithLegacyMasterPassword()
        {
            IPersistence persistence = this.factory.CreatePersistence();
            persistence.Security.MasterPasswordStore = new FakeMasterPasswordStore();
            persistence.Initialize();
            IFavorite favorite = persistence.Factory.CreateFavorite();
            favorite.Name = "Legacy favorite";
            favorite.ServerName = "legacy.example.test";
            new GuardedSecurity(persistence, favorite.Security).Password = FAVORITE_PASSWORD;
            persistence.Favorites.Add(favorite);

            // emulate the configuration created by previous version
            string legacyStored = KeyDerivationTests.CreateLegacyStoredMasterPassword(MASTER_PASSWORD, KeyDerivationTests.CreateSalt(7));
            string legacyKey = PasswordFunctions2.CalculateMasterPasswordKey(MASTER_PASSWORD, legacyStored);
            ((FilePersistence)persistence).UpdatePasswordsByNewMasterPassword(legacyKey);
            this.settings.UpdateConfigurationPasswords(legacyKey, legacyStored);
            return favorite.Id;
        }

        private Guid CreateFavoriteWithCurrentMasterPassword()
        {
            new PersistenceSecurity { MasterPasswordStore = new FakeMasterPasswordStore() }.UpdateMasterPassword(MASTER_PASSWORD);
            IPersistence persistence = this.AuthenticateAndInitialize();
            this.promptsCount = 0;
            IFavorite favorite = persistence.Factory.CreateFavorite();
            favorite.Name = "Current favorite";
            favorite.ServerName = "current.example.test";
            new GuardedSecurity(persistence, favorite.Security).Password = FAVORITE_PASSWORD;
            persistence.Favorites.Add(favorite);
            return favorite.Id;
        }

        private IPersistence AuthenticateAndInitialize()
        {
            var startupUi = new Mock<IStartupUi>();
            startupUi.Setup(ui => ui.KnowsUserPassword(It.IsAny<bool>()))
                .Returns((bool retry) => this.CountPrompt(retry));
            startupUi.Setup(ui => ui.Exit())
                .Callback(() => Assert.Fail("Application shouldn't exit."));

            IPersistence persistence = this.factory.CreatePersistence();
            persistence.Security.MasterPasswordStore = new FakeMasterPasswordStore();
            return this.factory.AuthenticateByMasterPassword(persistence, startupUi.Object);
        }

        private AuthenticationPrompt CountPrompt(bool retry)
        {
            this.promptsCount++;
            return this.prompt;
        }

        private static string GetFavoritePassword(IPersistence persistence, Guid favoriteId)
        {
            IFavorite favorite = persistence.Favorites[favoriteId];
            return new GuardedSecurity(persistence, favorite.Security).Password;
        }

        private class FakeMasterPasswordStore : IMasterPasswordStore
        {
            internal string Password { get; set; }

            public string Load()
            {
                return this.Password;
            }

            public void Save(string masterPassword)
            {
                this.Password = masterPassword;
            }

            public void Remove()
            {
                this.Password = null;
            }
        }
    }
}
