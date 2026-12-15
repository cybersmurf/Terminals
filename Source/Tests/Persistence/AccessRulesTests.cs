using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data.DB.Access;

namespace Tests.Persistence
{
    /// <summary>
    /// Resolving of permissions without database.
    /// </summary>
    [TestClass]
    public class AccessRulesTests
    {
        internal const string ALICE = "S-1-5-21-1111111111-2222222222-3333333333-1001";

        internal const string BOB = "S-1-5-21-1111111111-2222222222-3333333333-1002";

        internal const string EDITORS = "S-1-5-21-1111111111-2222222222-3333333333-2001";

        private const int PARENT = 1;

        private const int CHILD = 2;

        private const int OTHER = 3;

        internal static AccessPrincipal Alice
        {
            get { return new AccessPrincipal(ALICE, @"TEST\alice", new string[0]); }
        }

        internal static AccessPrincipal Bob
        {
            get { return new AccessPrincipal(BOB, @"TEST\bob", new[] { EDITORS }); }
        }

        private readonly List<SecuredGroup> groups = new List<SecuredGroup>
        {
            new SecuredGroup { Id = PARENT },
            new SecuredGroup { Id = CHILD, ParentId = PARENT },
            new SecuredGroup { Id = OTHER }
        };

        [TestMethod]
        public void NoEntries_DatabaseIsOpenForEverybody()
        {
            AccessRules rules = this.CreateRules(Bob);

            Assert.IsFalse(rules.IsRestricted);
            Assert.IsFalse(rules.IsAdministrator, "Administrator exists only in restricted database.");
            Assert.AreEqual(PermissionLevel.Manage, rules.RootLevel);
            Assert.AreEqual(PermissionLevel.Manage, rules.GetGroupLevel(CHILD));
            Assert.AreEqual(PermissionLevel.Manage, rules.GetFavoriteLevel(ALICE, false, new[] { CHILD }));
        }

        [TestMethod]
        public void RootEntries_ApplyToFoldersWithoutOwnEntries()
        {
            AccessRules rules = this.CreateRules(Bob, Root(BOB, PermissionLevel.Read), Root(ALICE, PermissionLevel.Manage));

            Assert.IsTrue(rules.IsRestricted);
            Assert.IsFalse(rules.IsAdministrator);
            Assert.AreEqual(PermissionLevel.Read, rules.RootLevel);
            Assert.AreEqual(PermissionLevel.Read, rules.GetGroupLevel(CHILD), "Child inherits through its parent.");
        }

        [TestMethod]
        public void AccountWithoutEntry_SeesNothingInRestrictedDatabase()
        {
            AccessRules rules = this.CreateRules(Bob, Root(ALICE, PermissionLevel.Manage));

            Assert.AreEqual(PermissionLevel.None, rules.RootLevel);
            Assert.AreEqual(PermissionLevel.None, rules.GetGroupLevel(PARENT));
            Assert.AreEqual(PermissionLevel.None, rules.GetFavoriteLevel(ALICE, false, new int[0]));
        }

        [TestMethod]
        public void GroupEntry_AppliesToMembersOfTheGroup()
        {
            AccessRules rules = this.CreateRules(Bob, Root(ALICE, PermissionLevel.Manage), Entry(PARENT, EDITORS, PermissionLevel.Edit));

            Assert.AreEqual(PermissionLevel.Edit, rules.GetGroupLevel(PARENT));
            Assert.AreEqual(PermissionLevel.Edit, rules.GetGroupLevel(CHILD));
            Assert.AreEqual(PermissionLevel.None, rules.GetGroupLevel(OTHER));
        }

        [TestMethod]
        public void OwnEntries_ReplaceInheritedPermissions()
        {
            AccessRules rules = this.CreateRules(Bob, Root(ALICE, PermissionLevel.Manage), Root(BOB, PermissionLevel.Edit),
                Entry(CHILD, ALICE, PermissionLevel.Read));

            Assert.AreEqual(PermissionLevel.Edit, rules.GetGroupLevel(PARENT));
            Assert.AreEqual(PermissionLevel.None, rules.GetGroupLevel(CHILD), "Child with own entries hides itself.");
        }

        [TestMethod]
        public void HighestMatchingEntry_Wins()
        {
            AccessRules rules = this.CreateRules(Bob, Root(ALICE, PermissionLevel.Manage),
                Entry(PARENT, BOB, PermissionLevel.Read), Entry(PARENT, EDITORS, PermissionLevel.Manage));

            Assert.AreEqual(PermissionLevel.Manage, rules.GetGroupLevel(PARENT));
        }

        [TestMethod]
        public void Administrator_ManagesFoldersWithOwnEntries()
        {
            AccessRules rules = this.CreateRules(Alice, Root(ALICE, PermissionLevel.Manage), Entry(CHILD, BOB, PermissionLevel.Read));

            Assert.IsTrue(rules.IsAdministrator);
            Assert.AreEqual(PermissionLevel.Manage, rules.GetGroupLevel(CHILD));
        }

        [TestMethod]
        public void PrivateItems_AreVisibleOnlyToOwner()
        {
            this.groups.Add(new SecuredGroup { Id = 10, OwnerSid = ALICE, IsPrivate = true });
            this.groups.Add(new SecuredGroup { Id = 11, ParentId = 10 });
            AccessRules alice = this.CreateRules(Alice, Root(ALICE, PermissionLevel.Manage));
            AccessRules bob = this.CreateRules(Bob, Root(ALICE, PermissionLevel.Manage), Root(BOB, PermissionLevel.Manage));

            Assert.AreEqual(PermissionLevel.Manage, alice.GetFavoriteLevel(ALICE, true, new[] { CHILD }));
            Assert.AreEqual(PermissionLevel.None, bob.GetFavoriteLevel(ALICE, true, new[] { CHILD }), "Even administrator doesn't see private connection.");
            Assert.AreEqual(PermissionLevel.None, bob.GetGroupLevel(10), "Private folder is hidden.");
            Assert.AreEqual(PermissionLevel.None, bob.GetGroupLevel(11), "Subfolder of private folder is hidden.");
            Assert.AreEqual(PermissionLevel.Manage, alice.GetGroupLevel(11));
            Assert.AreEqual(PermissionLevel.None, bob.GetCredentialLevel(ALICE, true));
            Assert.AreEqual(PermissionLevel.Manage, alice.GetCredentialLevel(ALICE, true));
        }

        [TestMethod]
        public void PrivateItemWithoutOwner_IsShared()
        {
            AccessRules rules = this.CreateRules(Bob);

            Assert.IsFalse(AccessRules.IsReallyPrivate(null, true));
            Assert.AreEqual(PermissionLevel.Manage, rules.GetFavoriteLevel(string.Empty, true, new int[0]));
        }

        [TestMethod]
        public void Favorite_GetsHighestPermissionOfItsFolders()
        {
            AccessRules rules = this.CreateRules(Bob, Root(ALICE, PermissionLevel.Manage),
                Entry(PARENT, BOB, PermissionLevel.Read), Entry(OTHER, BOB, PermissionLevel.Edit));

            Assert.AreEqual(PermissionLevel.Edit, rules.GetFavoriteLevel(ALICE, false, new[] { PARENT, OTHER }));
            Assert.AreEqual(PermissionLevel.Read, rules.GetFavoriteLevel(ALICE, false, new[] { CHILD }));
        }

        [TestMethod]
        public void FavoriteWithoutFolder_AuthorKeepsPermission()
        {
            AccessRules rules = this.CreateRules(Bob, Root(ALICE, PermissionLevel.Manage), Root(BOB, PermissionLevel.Read));

            Assert.AreEqual(PermissionLevel.Manage, rules.GetFavoriteLevel(BOB, false, new int[0]));
            Assert.AreEqual(PermissionLevel.Read, rules.GetFavoriteLevel(ALICE, false, new int[0]));
        }

        [TestMethod]
        public void SharedCredentials_AreReadableByEverybody()
        {
            AccessRules rules = this.CreateRules(Bob, Root(ALICE, PermissionLevel.Manage));

            Assert.AreEqual(PermissionLevel.Read, rules.GetCredentialLevel(ALICE, false));
        }

        [TestMethod]
        public void HighestLevel_IncludesFolders()
        {
            AccessRules rules = this.CreateRules(Bob, Root(ALICE, PermissionLevel.Manage), Entry(OTHER, EDITORS, PermissionLevel.Edit));

            Assert.AreEqual(PermissionLevel.Edit, rules.GetHighestLevel());
        }

        [TestMethod]
        public void CyclicParents_DontLoopForever()
        {
            this.groups.Clear();
            this.groups.Add(new SecuredGroup { Id = 20, ParentId = 21 });
            this.groups.Add(new SecuredGroup { Id = 21, ParentId = 20 });
            AccessRules rules = this.CreateRules(Bob, Root(BOB, PermissionLevel.Edit), Root(ALICE, PermissionLevel.Manage));

            Assert.AreEqual(PermissionLevel.Edit, rules.GetGroupLevel(20));
        }

        [TestMethod]
        public void PermissionOutOfRange_IsClamped()
        {
            Assert.AreEqual(PermissionLevel.Manage, new GroupPermission { Permission = 7 }.Level);
            Assert.AreEqual(PermissionLevel.None, new GroupPermission { Permission = -1 }.Level);
        }

        [TestMethod]
        public void CurrentPrincipal_ContainsUserAndItsGroups()
        {
            AccessPrincipal current = AccessPrincipal.Current;

            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                Assert.AreEqual(identity.User.Value, current.UserSid);
                Assert.IsTrue(current.Matches(identity.User.Value));
                // everybody group is part of every token
                Assert.IsTrue(current.Matches("S-1-1-0"), "Groups of the token weren't loaded.");
                Assert.IsTrue(current.Sids.Count() > 1);
            }
        }

        [TestMethod]
        public void Principal_ComparesSidsCaseInsensitive()
        {
            Assert.IsTrue(Bob.Matches(EDITORS.ToLowerInvariant()));
            Assert.IsTrue(Bob.IsUser(BOB.ToLowerInvariant()));
            Assert.IsFalse(Bob.IsUser(EDITORS), "Group isn't the user.");
            Assert.IsFalse(Bob.Matches(null));
        }

        private AccessRules CreateRules(AccessPrincipal principal, params GroupPermission[] permissions)
        {
            return new AccessRules(principal, this.groups, permissions);
        }

        private static GroupPermission Root(string sid, PermissionLevel level)
        {
            return new GroupPermission { PrincipalSid = sid, Permission = (int)level };
        }

        private static GroupPermission Entry(int groupId, string sid, PermissionLevel level)
        {
            return new GroupPermission { GroupId = groupId, PrincipalSid = sid, Permission = (int)level };
        }
    }
}
