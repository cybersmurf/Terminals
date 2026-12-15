using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Data.Credentials;
using Terminals.Data.DB;
using Terminals.Data.DB.Access;
using Terminals.Data.Sql;
using Terminals.Security;

namespace Tests.Persistence
{
    /// <summary>
    /// Private items and permissions of folders for Windows accounts in the shared database.
    /// Each user opens its own persistence instance, so only the stored state is shared.
    /// </summary>
    public abstract class AccessControlContractTests : PersistenceContractTests
    {
        private const string FOLDER = "AccessFolder";

        private const string PARENT = "AccessParent";

        private const string ORIGINAL = "AccessOriginal";

        private const string CHANGED = "AccessChanged";

        private readonly List<string> denied = new List<string>();

        [TestMethod]
        public void NewDatabase_SupportsAccessControl()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);

            Assert.IsTrue(alice.Database.SupportsAccessControl, "Migrations didn't create schema version 3.");
            Assert.AreEqual(0, alice.Access.GetPermissions(null).Count);
        }

        [TestMethod]
        public void PrivateFavorite_IsVisibleOnlyToOwner()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            IFavorite favorite = AddFavorite(alice, ORIGINAL, true);

            Assert.IsNull(this.Open(AccessRulesTests.Bob).Favorites[favorite.Id], "Other user sees private connection.");
            IFavorite loaded = this.Open(AccessRulesTests.Alice).Favorites[favorite.Id];
            Assert.IsNotNull(loaded, "Owner doesn't see its private connection.");
            Assert.IsTrue(((IAccessControlled)loaded).IsPrivate);
            Assert.AreEqual(AccessRulesTests.ALICE, ((IAccessControlled)loaded).OwnerSid, "Owner wasn't stored.");
        }

        [TestMethod]
        public void OpenDatabase_AnybodyChangesSharedFavorite()
        {
            IFavorite favorite = AddFavorite(this.Open(AccessRulesTests.Alice), ORIGINAL, false);

            SqlPersistence bob = this.Open(AccessRulesTests.Bob);
            IFavorite toChange = bob.Favorites[favorite.Id];
            toChange.Name = CHANGED;
            bob.Favorites.Update(toChange);

            Assert.AreEqual(0, this.denied.Count, "Database without permissions has to be open.");
            Assert.AreEqual(CHANGED, this.Open(AccessRulesTests.Alice).Favorites[favorite.Id].Name);
        }

        [TestMethod]
        public void ReadPermission_DeniesChangeAndKeepsStoredValues()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            SetRootAdministrator(alice);
            IGroup folder = AddGroup(alice, FOLDER);
            IFavorite favorite = AddFavoriteInto(alice, folder, ORIGINAL);
            alice.Access.SetPermissions(Id(folder), Entries(AccessRulesTests.BOB, PermissionLevel.Read));

            SqlPersistence bob = this.Open(AccessRulesTests.Bob);
            IFavorite toChange = bob.Favorites[favorite.Id];
            Assert.IsNotNull(toChange, "Read permission doesn't show the connection.");
            toChange.Name = CHANGED;
            bob.Favorites.Update(toChange);

            Assert.AreEqual(1, this.denied.Count, "Denied change wasn't reported.");
            Assert.AreEqual(ORIGINAL, this.Open(AccessRulesTests.Alice).Favorites[favorite.Id].Name, "Denied change was stored.");
            Assert.AreEqual(ORIGINAL, bob.Favorites[favorite.Id].Name, "Denied change stays in the cache.");
        }

        [TestMethod]
        public void PermissionOfWindowsGroup_AllowsItsMemberToChange()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            SetRootAdministrator(alice);
            IGroup folder = AddGroup(alice, FOLDER);
            IFavorite favorite = AddFavoriteInto(alice, folder, ORIGINAL);
            alice.Access.SetPermissions(Id(folder), Entries(AccessRulesTests.EDITORS, PermissionLevel.Edit));

            SqlPersistence bob = this.Open(AccessRulesTests.Bob);
            IFavorite toChange = bob.Favorites[favorite.Id];
            toChange.Name = CHANGED;
            bob.Favorites.Update(toChange);

            Assert.AreEqual(0, this.denied.Count);
            Assert.AreEqual(CHANGED, this.Open(AccessRulesTests.Alice).Favorites[favorite.Id].Name);
        }

        [TestMethod]
        public void FolderWithoutPermission_IsHiddenWithItsFavorites()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            alice.Access.SetPermissions(null, Entries(AccessRulesTests.ALICE, PermissionLevel.Manage)
                .Concat(Entries(AccessRulesTests.BOB, PermissionLevel.Read)).ToList());
            IGroup folder = AddGroup(alice, FOLDER);
            IFavorite hidden = AddFavoriteInto(alice, folder, ORIGINAL);
            IFavorite outside = AddFavorite(alice, CHANGED, false);
            alice.Access.SetPermissions(Id(folder), Entries(AccessRulesTests.ALICE, PermissionLevel.Edit));

            SqlPersistence bob = this.Open(AccessRulesTests.Bob);

            Assert.IsNull(bob.Groups[FOLDER], "Folder without permission is visible.");
            Assert.IsNull(bob.Favorites[hidden.Id], "Connection in hidden folder is visible.");
            Assert.IsNotNull(bob.Favorites[outside.Id], "Connection outside of folders follows database permission.");
            Assert.IsNotNull(this.Open(AccessRulesTests.Alice).Groups[FOLDER], "Administrator doesn't see the folder.");
        }

        [TestMethod]
        public void PermissionChange_AppliesByRefresh()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            SetRootAdministrator(alice);
            IGroup folder = AddGroup(alice, FOLDER);
            IFavorite favorite = AddFavoriteInto(alice, folder, ORIGINAL);
            SqlPersistence bob = this.Open(AccessRulesTests.Bob);
            Assert.IsNull(bob.Favorites[favorite.Id]);

            alice.Access.SetPermissions(Id(folder), Entries(AccessRulesTests.BOB, PermissionLevel.Read));
            bob.RefreshCache();

            Assert.IsNotNull(bob.Favorites[favorite.Id], "Connection didn't appear after permission was granted.");
            Assert.IsNotNull(bob.Groups[FOLDER], "Folder didn't appear after permission was granted.");
        }

        [TestMethod]
        public void RestrictedDatabase_DeniesSharedFavoriteWithoutEditPermission()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            alice.Access.SetPermissions(null, Entries(AccessRulesTests.ALICE, PermissionLevel.Manage)
                .Concat(Entries(AccessRulesTests.BOB, PermissionLevel.Read)).ToList());

            SqlPersistence bob = this.Open(AccessRulesTests.Bob);
            AddFavorite(bob, ORIGINAL, false);
            IFavorite own = AddFavorite(bob, CHANGED, true);

            Assert.AreEqual(1, this.denied.Count, "Shared connection without permission wasn't denied.");
            IPersistence check = this.Open(AccessRulesTests.Alice);
            Assert.IsNull(check.Favorites[ORIGINAL], "Denied connection was stored.");
            Assert.IsNotNull(this.Open(AccessRulesTests.Bob).Favorites[own.Id], "Private connection has to be allowed.");
        }

        [TestMethod]
        public void SetPermissions_RefusesToLockOutCurrentUser()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);

            Assert.ThrowsExactly<AccessDeniedException>(() =>
                alice.Access.SetPermissions(null, Entries(AccessRulesTests.BOB, PermissionLevel.Manage)));
            Assert.AreEqual(0, alice.Access.GetPermissions(null).Count, "Refused entries were stored.");
        }

        [TestMethod]
        public void SetPermissions_RequiresManagePermission()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            alice.Access.SetPermissions(null, Entries(AccessRulesTests.ALICE, PermissionLevel.Manage)
                .Concat(Entries(AccessRulesTests.BOB, PermissionLevel.Edit)).ToList());

            SqlPersistence bob = this.Open(AccessRulesTests.Bob);

            Assert.IsFalse(bob.Access.CanManagePermissions(null));
            Assert.ThrowsExactly<AccessDeniedException>(() =>
                bob.Access.SetPermissions(null, Entries(AccessRulesTests.BOB, PermissionLevel.Manage)));
        }

        [TestMethod]
        public void HiddenParent_ChildIsShownUnderRootAndKeepsStoredParent()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            SetRootAdministrator(alice);
            IGroup parent = AddGroup(alice, PARENT);
            IGroup child = AddGroup(alice, FOLDER);
            child.Parent = parent;
            alice.Groups.Update(child);
            alice.Access.SetPermissions(Id(child), Entries(AccessRulesTests.BOB, PermissionLevel.Manage));

            SqlPersistence bob = this.Open(AccessRulesTests.Bob);
            IGroup visible = bob.Groups[FOLDER];
            Assert.IsNull(bob.Groups[PARENT], "Parent without permission is visible.");
            Assert.IsNull(visible.Parent, "Hidden parent is shown.");
            visible.Name = CHANGED;
            bob.Groups.Update(visible);

            IGroup stored = this.Open(AccessRulesTests.Alice).Groups[CHANGED];
            Assert.AreEqual(0, this.denied.Count);
            Assert.IsNotNull(stored.Parent, "Change of the child lost its hidden parent.");
            Assert.AreEqual(PARENT, stored.Parent.Name);
        }

        [TestMethod]
        public void Rebuild_KeepsGroupWithFavoritesHiddenForTheUser()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            IGroup folder = AddGroup(alice, FOLDER);
            IFavorite favorite = AddFavorite(alice, ORIGINAL, true);
            alice.Groups.AddFavorite(folder, favorite);

            SqlPersistence bob = this.Open(AccessRulesTests.Bob);
            Assert.AreEqual(0, bob.Groups[FOLDER].Favorites.Count, "Private connection is visible in the folder.");
            bob.Groups.Rebuild();

            Assert.IsNotNull(this.Open(AccessRulesTests.Alice).Groups[FOLDER], "Folder with hidden connection was removed.");
        }

        [TestMethod]
        public void MakingFavoriteOfOtherUserPrivate_IsDenied()
        {
            IFavorite favorite = AddFavorite(this.Open(AccessRulesTests.Alice), ORIGINAL, false);

            SqlPersistence bob = this.Open(AccessRulesTests.Bob);
            IFavorite toChange = bob.Favorites[favorite.Id];
            ((IAccessControlled)toChange).IsPrivate = true;
            bob.Favorites.Update(toChange);

            Assert.AreEqual(1, this.denied.Count, "Only the owner may make the connection private.");
            Assert.IsNotNull(this.Open(AccessRulesTests.Bob).Favorites[favorite.Id], "Connection was hidden by other user.");
        }

        [TestMethod]
        public void PrivateFavoritePassword_IsEncryptedByOwnerAccount()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            IFavorite favorite = this.CreateFavoriteWithPassword(alice, true);
            alice.Favorites.Add(favorite);

            Assert.IsTrue(PrivateValueProtection.IsProtected(LoadStoredPassword(alice)), "Password isn't encrypted by the owner.");
            SqlPersistence reloaded = this.Open(AccessRulesTests.Alice);
            var resolved = new GuardedSecurity(reloaded, reloaded.Favorites[favorite.Id].Security);
            Assert.AreEqual(VALIDATION_VALUE, resolved.Password, "Owner can't read its password.");
            Assert.AreEqual(VALIDATION_VALUE_B, resolved.UserName);
        }

        [TestMethod]
        public void PrivateFavoriteGatewayPassword_IsEncryptedByOwnerAccount()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            IFavorite favorite = this.CreateFavoriteWithPassword(alice, true);
            SecurityOptions gateway = ((IContainsCredentials)favorite.ProtocolProperties).GetSecurity();
            new GuardedCredential(gateway, alice.Security).Password = VALIDATION_VALUE_B;
            alice.Favorites.Add(favorite);

            using (DbSession session = alice.Database.Open())
            {
                string stored = session.Query<string>("SELECT [ProtocolProperties] FROM [Favorites]").Single();
                StringAssert.Contains(stored, PrivateValueProtection.PREFIX, "Gateway password isn't encrypted by the owner.");
            }

            SqlPersistence reloaded = this.Open(AccessRulesTests.Alice);
            SecurityOptions loaded = ((IContainsCredentials)reloaded.Favorites[favorite.Id].ProtocolProperties).GetSecurity();
            Assert.AreEqual(VALIDATION_VALUE_B, new GuardedCredential(loaded, reloaded.Security).Password, "Owner can't read gateway password.");
        }

        [TestMethod]
        public void DatabasePasswordChange_KeepsPrivatePasswordsReadable()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            IFavorite favorite = this.CreateFavoriteWithPassword(alice, true);
            SecurityOptions gateway = ((IContainsCredentials)favorite.ProtocolProperties).GetSecurity();
            new GuardedCredential(gateway, alice.Security).Password = VALIDATION_VALUE_B;
            alice.Favorites.Add(favorite);
            Settings settings = Settings.Instance;
            string original = settings.DatabaseMasterPassword;

            try
            {
                TestConnectionResult changed = DatabasePasswordUpdate.UpdateMastrerPassord(alice.Database, string.Empty, "AccessNewPassword");
                Assert.IsTrue(changed.Successful, changed.ErroMessage);
                settings.DatabaseMasterPassword = "AccessNewPassword";

                SqlPersistence reloaded = this.Open(AccessRulesTests.Alice);
                IFavorite loaded = reloaded.Favorites[favorite.Id];
                Assert.AreEqual(VALIDATION_VALUE, new GuardedSecurity(reloaded, loaded.Security).Password, "Private password was damaged.");
                SecurityOptions loadedGateway = ((IContainsCredentials)loaded.ProtocolProperties).GetSecurity();
                Assert.AreEqual(VALIDATION_VALUE_B, new GuardedCredential(loadedGateway, reloaded.Security).Password,
                    "Private gateway password was damaged.");
            }
            finally
            {
                settings.DatabaseMasterPassword = original;
            }
        }

        [TestMethod]
        public void PasswordFormatUpgrade_WritesAuthenticatedPasswordsReadableAfterPasswordChange()
        {
            const string databasePassword = "FormatPassword";
            const string newDatabasePassword = "FormatPasswordB";
            Settings settings = Settings.Instance;
            string original = settings.DatabaseMasterPassword;

            try
            {
                SqlPersistence alice = this.Open(AccessRulesTests.Alice);
                Assert.IsTrue(DatabasePasswordUpdate.UpdateMastrerPassord(alice.Database, string.Empty, databasePassword).Successful);
                settings.DatabaseMasterPassword = databasePassword;
                alice = this.Open(AccessRulesTests.Alice);
                IFavorite favorite = this.CreateFavoriteWithPassword(alice, false);
                SecurityOptions gateway = ((IContainsCredentials)favorite.ProtocolProperties).GetSecurity();
                new GuardedCredential(gateway, alice.Security).Password = VALIDATION_VALUE_B;
                alice.Favorites.Add(favorite);
                Assert.IsFalse(PasswordFunctions2.IsAuthenticatedFormat(LoadStoredPassword(alice)), "Legacy format is default.");
                Assert.IsFalse(DatabasePasswordUpdate.UsesAuthenticatedPasswordFormat(alice.Database));
                string storedKey = DatabaseConnections.TryGetMasterPasswordHash(alice.Database);

                TestConnectionResult upgraded = DatabasePasswordUpdate.UpgradePasswordFormat(alice.Database, databasePassword);

                Assert.IsTrue(upgraded.Successful, upgraded.ErroMessage);
                Assert.AreEqual(storedKey, DatabaseConnections.TryGetMasterPasswordHash(alice.Database),
                    "Database key changed, running clients would use the old one.");
                Assert.IsTrue(DatabasePasswordUpdate.UsesAuthenticatedPasswordFormat(alice.Database));
                Assert.IsTrue(PasswordFunctions2.IsAuthenticatedFormat(LoadStoredPassword(alice)), "Password wasn't converted.");
                StringAssert.Contains(LoadStoredProperties(alice), PasswordFunctions2.AUTHENTICATED_FORMAT_PREFIX, "Gateway password wasn't converted.");

                Assert.IsTrue(DatabasePasswordUpdate.UpdateMastrerPassord(alice.Database, databasePassword, newDatabasePassword).Successful);
                settings.DatabaseMasterPassword = newDatabasePassword;
                SqlPersistence reloaded = this.Open(AccessRulesTests.Alice);
                Assert.IsTrue(reloaded.Security.AuthenticatedPersistenceEncryption, "Database format isn't used after reload.");
                Assert.IsTrue(PasswordFunctions2.IsAuthenticatedFormat(LoadStoredPassword(reloaded)), "Password change returned legacy format.");
                IFavorite loaded = reloaded.Favorites[favorite.Id];
                Assert.AreEqual(VALIDATION_VALUE, new GuardedSecurity(reloaded, loaded.Security).Password);
                SecurityOptions loadedGateway = ((IContainsCredentials)loaded.ProtocolProperties).GetSecurity();
                Assert.AreEqual(VALIDATION_VALUE_B, new GuardedCredential(loadedGateway, reloaded.Security).Password);
            }
            finally
            {
                settings.DatabaseMasterPassword = original;
            }
        }

        [TestMethod]
        public void PasswordFormatUpgrade_WrongPassword_KeepsLegacyFormat()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            Assert.IsTrue(DatabasePasswordUpdate.UpdateMastrerPassord(alice.Database, string.Empty, "FormatPassword").Successful);

            TestConnectionResult upgraded = DatabasePasswordUpdate.UpgradePasswordFormat(alice.Database, "WrongPassword");

            Assert.IsFalse(upgraded.Successful);
            Assert.IsFalse(DatabasePasswordUpdate.UsesAuthenticatedPasswordFormat(alice.Database));
        }

        [TestMethod]
        public void FavoriteBecomingShared_StoresPasswordForEverybody()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            IFavorite favorite = this.CreateFavoriteWithPassword(alice, true);
            alice.Favorites.Add(favorite);

            SqlPersistence owner = this.Open(AccessRulesTests.Alice);
            IFavorite toShare = owner.Favorites[favorite.Id];
            ((IAccessControlled)toShare).IsPrivate = false;
            owner.Favorites.Update(toShare);

            Assert.IsFalse(PrivateValueProtection.IsProtected(LoadStoredPassword(alice)), "Shared password stays encrypted by the owner.");
            SqlPersistence bob = this.Open(AccessRulesTests.Bob);
            var resolved = new GuardedSecurity(bob, bob.Favorites[favorite.Id].Security);
            Assert.AreEqual(VALIDATION_VALUE, resolved.Password, "Other user can't read shared password.");
        }

        [TestMethod]
        public void PrivateCredential_IsHiddenAndEncryptedByOwner()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            ICredentialSet credential = alice.Factory.CreateCredentialSet();
            credential.Name = ORIGINAL;
            ((IAccessControlled)credential).IsPrivate = true;
            var guarded = new GuardedCredential(credential, alice.Security);
            guarded.Password = VALIDATION_VALUE;
            alice.Credentials.Add(credential);

            Assert.IsNull(this.Open(AccessRulesTests.Bob).Credentials[ORIGINAL], "Other user sees private credential.");
            Assert.IsTrue(PrivateValueProtection.IsProtected(LoadStoredPassword(alice)), "Password isn't encrypted by the owner.");
            SqlPersistence reloaded = this.Open(AccessRulesTests.Alice);
            var resolved = new GuardedCredential(reloaded.Credentials[ORIGINAL], reloaded.Security);
            Assert.AreEqual(VALIDATION_VALUE, resolved.Password, "Owner can't read its password.");
        }

        [TestMethod]
        public void DeleteGroup_DeletesItsPermissions()
        {
            SqlPersistence alice = this.Open(AccessRulesTests.Alice);
            IGroup folder = AddGroup(alice, FOLDER);
            alice.Access.SetPermissions(Id(folder), Entries(AccessRulesTests.ALICE, PermissionLevel.Manage));

            alice.Groups.Delete(folder);

            using (DbSession session = alice.Database.Open())
            {
                Assert.AreEqual(0, session.ExecuteScalar<int>("SELECT COUNT(*) FROM [GroupPermissions]"));
            }
        }

        private SqlPersistence Open(AccessPrincipal principal)
        {
            SqlPersistence persistence = ((ISqlPersistenceTestStore)this.Store).CreatePersistence(principal);
            persistence.Dispatcher.AccessDenied += this.denied.Add;
            return persistence;
        }

        private static void SetRootAdministrator(SqlPersistence persistence)
        {
            persistence.Access.SetPermissions(null, Entries(AccessRulesTests.ALICE, PermissionLevel.Manage));
        }

        private static List<GroupPermission> Entries(string sid, PermissionLevel level)
        {
            return new List<GroupPermission> { new GroupPermission { PrincipalSid = sid, PrincipalName = sid, Permission = (int)level } };
        }

        private static int? Id(IGroup group)
        {
            return ((DbGroup)group).Id;
        }

        private static IFavorite AddFavorite(IPersistence persistence, string name, bool isPrivate)
        {
            IFavorite favorite = persistence.Factory.CreateFavorite();
            favorite.Name = name;
            favorite.ServerName = SERVER_NAME;
            ((IAccessControlled)favorite).IsPrivate = isPrivate;
            persistence.Favorites.Add(favorite);
            return favorite;
        }

        private static IFavorite AddFavoriteInto(IPersistence persistence, IGroup group, string name)
        {
            IFavorite favorite = AddFavorite(persistence, name, false);
            persistence.Groups.AddFavorite(group, favorite);
            return favorite;
        }

        private static IGroup AddGroup(IPersistence persistence, string name)
        {
            IGroup group = persistence.Factory.CreateGroup(name);
            persistence.Groups.Add(group);
            return group;
        }

        private IFavorite CreateFavoriteWithPassword(IPersistence persistence, bool isPrivate)
        {
            IFavorite favorite = persistence.Factory.CreateFavorite();
            favorite.Name = ORIGINAL;
            favorite.ServerName = SERVER_NAME;
            ((IAccessControlled)favorite).IsPrivate = isPrivate;
            var guarded = new GuardedSecurity(persistence, favorite.Security);
            guarded.UserName = VALIDATION_VALUE_B;
            guarded.Password = VALIDATION_VALUE;
            return favorite;
        }

        private static string LoadStoredProperties(SqlPersistence persistence)
        {
            using (DbSession session = persistence.Database.Open())
            {
                return session.Query<string>("SELECT [ProtocolProperties] FROM [Favorites]").Single();
            }
        }

        private static string LoadStoredPassword(SqlPersistence persistence)
        {
            using (DbSession session = persistence.Database.Open())
            {
                return session.Query<string>("SELECT [EncryptedPassword] FROM [CredentialBase]").Single();
            }
        }
    }
}
