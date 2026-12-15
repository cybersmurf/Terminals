using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.DB.Access;
using Terminals.Forms;
using Tests.Persistence;

namespace Tests.UserInterface
{
    /// <summary>
    /// Editor of folder permissions is driven without showing it.
    /// </summary>
    [STATestClass]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X64, SqlitePersistenceTestStore.NATIVE_X64_DIRECTORY)]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X86, SqlitePersistenceTestStore.NATIVE_X86_DIRECTORY)]
    public class FolderPermissionsFormTests
    {
        private readonly SqlitePersistenceTestStore store = new SqlitePersistenceTestStore();

        public TestContext TestContext { get; set; }

        [TestInitialize]
        public void ResetStore()
        {
            this.store.Reset(this.TestContext);
        }

        [TestCleanup]
        public void CleanupStore()
        {
            this.store.Cleanup();
        }

        [TestMethod]
        public void FolderWithoutPermissions_SuggestsCurrentUserAndStoresRestriction()
        {
            SqlPersistence alice = this.store.CreatePersistence(AccessRulesTests.Alice);
            IGroup folder = alice.Factory.CreateGroup("UiFolder");
            alice.Groups.Add(folder);
            int folderId = ((DbGroup)folder).Id;

            using (var form = new FolderPermissionsForm(alice.Access, alice.Groups, (DbGroup)folder))
            {
                Assert.IsFalse(form.Restricted, "Folder without entries inherits its parent.");
                Assert.AreEqual(1, form.AccountsCount, "Current user isn't suggested.");
                form.Restricted = true;
                form.AddEntry(new GroupPermission { PrincipalSid = AccessRulesTests.BOB, PrincipalName = @"TEST\bob", Permission = 1 });
                form.AddEntry(new GroupPermission { PrincipalSid = AccessRulesTests.BOB, PrincipalName = @"TEST\bob", Permission = 3 });

                Assert.AreEqual(2, form.AccountsCount, "Account was added twice.");
                Assert.IsNull(form.Save());
            }

            List<GroupPermission> stored = alice.Access.GetPermissions(folderId);
            Assert.AreEqual(2, stored.Count);
            Assert.AreEqual(PermissionLevel.Manage, stored.Single(entry => entry.PrincipalSid == AccessRulesTests.ALICE).Level);
            Assert.AreEqual(PermissionLevel.Read, stored.Single(entry => entry.PrincipalSid == AccessRulesTests.BOB).Level);
        }

        [TestMethod]
        public void NotRestrictedDatabase_StoresNoEntries()
        {
            SqlPersistence alice = this.store.CreatePersistence(AccessRulesTests.Alice);
            alice.Access.SetPermissions(null, new List<GroupPermission>
            {
                new GroupPermission { PrincipalSid = AccessRulesTests.ALICE, Permission = 3 }
            });

            using (var form = new FolderPermissionsForm(alice.Access, alice.Groups, null))
            {
                Assert.IsTrue(form.Restricted);
                form.Restricted = false;
                Assert.AreEqual(0, form.Entries.Count);
                Assert.IsNull(form.Save());
            }

            Assert.AreEqual(0, alice.Access.GetPermissions(null).Count, "Database wasn't opened again.");
        }

        [TestMethod]
        public void ResolveAccount_TranslatesWellKnownSid()
        {
            GroupPermission everyone = FolderPermissionsForm.ResolveAccount("S-1-1-0");

            Assert.IsNotNull(everyone);
            Assert.AreEqual("S-1-1-0", everyone.PrincipalSid);
            Assert.IsFalse(string.IsNullOrEmpty(everyone.PrincipalName));
            Assert.IsNull(FolderPermissionsForm.ResolveAccount(" "));
            Assert.IsNull(FolderPermissionsForm.ResolveAccount("S-not-a-sid"));
        }

        [TestMethod]
        public void ResolveAccount_TranslatesAccountName()
        {
            GroupPermission everyone = FolderPermissionsForm.ResolveAccount("S-1-1-0");

            GroupPermission byName = FolderPermissionsForm.ResolveAccount(everyone.PrincipalName);

            Assert.IsNotNull(byName, "Name of well known group wasn't resolved.");
            Assert.AreEqual("S-1-1-0", byName.PrincipalSid);
        }
    }
}
