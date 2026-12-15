using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Terminals.Data.Sql;

namespace Terminals.Data.DB.Access
{
    /// <summary>
    /// Permissions of the current Windows account in the shared database. Works only with schema version 3 and newer,
    /// in older databases everybody may do everything. Loads owners of the items, folders, their permissions and
    /// membership of connections in folders at once and keeps them for a short time.
    /// <para>The permissions are enforced by the application only. Anybody who knows the database login can change
    /// the rows directly. Values of private items are encrypted by their owner (see <see cref="PrivateValueProtection"/>),
    /// so their confidentiality doesn't depend on the application.</para>
    /// </summary>
    internal class AccessControl
    {
        private const string SELECT_GROUPS = "SELECT [Id], [ParentId], [OwnerSid], [IsPrivate] FROM [Groups]";

        private const string SELECT_PERMISSIONS =
            "SELECT [Id], [GroupId], [PrincipalSid], [PrincipalName], [Permission] FROM [GroupPermissions]";

        private const string SELECT_FAVORITES = "SELECT [Id], [OwnerSid], [IsPrivate] FROM [Favorites]";

        private const string SELECT_MEMBERSHIP = "SELECT [FavoriteId], [GroupId] FROM [FavoritesInGroup]";

        private const string SELECT_CREDENTIAL = "SELECT [Id], [OwnerSid], [IsPrivate] FROM [Credentials] WHERE [Id] = @Id";

        private const string DELETE_GROUP_PERMISSIONS = "DELETE FROM [GroupPermissions] WHERE [GroupId] = @GroupId";

        private const string DELETE_ROOT_PERMISSIONS = "DELETE FROM [GroupPermissions] WHERE [GroupId] IS NULL";

        private const string INSERT_PERMISSION =
            @"INSERT INTO [GroupPermissions] ([GroupId], [PrincipalSid], [PrincipalName], [Permission])
              VALUES (@GroupId, @PrincipalSid, @PrincipalName, @Permission)";

        /// <summary>
        /// Demands use the loaded state at most this old, so changes of permissions by others apply soon.
        /// </summary>
        private static readonly TimeSpan maxAge = TimeSpan.FromSeconds(10);

        private readonly SqlDatabase database;

        private Snapshot snapshot;

        internal AccessControl(SqlDatabase database, AccessPrincipal principal, PersistenceSecurity security)
        {
            this.database = database;
            this.Principal = principal;
            this.Protection = new PrivateValueProtection(security);
        }

        /// <summary>
        /// Gets flag, if the database schema supports owners and permissions.
        /// </summary>
        internal bool Enabled
        {
            get { return this.database.SupportsAccessControl; }
        }

        internal AccessPrincipal Principal { get; }

        internal PrivateValueProtection Protection { get; }

        /// <summary>
        /// Gets the rules resolved from the loaded state. Never call it, if not <see cref="Enabled"/>.
        /// </summary>
        internal AccessRules Rules
        {
            get { return this.EnsureLoaded().Rules; }
        }

        /// <summary>
        /// Forces next access to load the state from database again.
        /// </summary>
        internal void Invalidate()
        {
            this.snapshot = null;
        }

        #region Visibility

        internal bool CanReadFavorite(int favoriteId)
        {
            return this.GetFavoriteLevel(favoriteId) >= PermissionLevel.Read;
        }

        internal PermissionLevel GetFavoriteLevel(int favoriteId)
        {
            if (!this.Enabled)
                return PermissionLevel.Manage;

            Snapshot current = this.EnsureLoaded();
            ItemOwner owner;
            if (!current.Favorites.TryGetValue(favoriteId, out owner))
                return current.Rules.RootLevel;

            return current.Rules.GetFavoriteLevel(owner.OwnerSid, owner.IsPrivate, current.GroupsOf(favoriteId));
        }

        internal bool CanReadGroup(int groupId)
        {
            return this.GetGroupLevel(groupId) >= PermissionLevel.Read;
        }

        internal PermissionLevel GetGroupLevel(int groupId)
        {
            if (!this.Enabled)
                return PermissionLevel.Manage;

            return this.Rules.GetGroupLevel(groupId);
        }

        /// <summary>
        /// Gets permission to the whole database (items outside of folders).
        /// </summary>
        internal PermissionLevel GetRootLevel()
        {
            if (!this.Enabled)
                return PermissionLevel.Manage;

            return this.Rules.RootLevel;
        }

        internal bool CanReadCredential(IAccessControlled credential)
        {
            if (!this.Enabled)
                return true;

            return this.Rules.GetCredentialLevel(credential.OwnerSid, credential.IsPrivate) >= PermissionLevel.Read;
        }

        /// <summary>
        /// Finds the nearest parent of the group, which the user is able to see.
        /// Hidden parents are skipped, so the visible folders still form a tree.
        /// </summary>
        internal int? FindVisibleParent(int? parentId)
        {
            if (!this.Enabled)
                return parentId;

            Snapshot current = this.EnsureLoaded();
            var visited = new HashSet<int>();
            while (parentId.HasValue && visited.Add(parentId.Value))
            {
                if (current.Rules.GetGroupLevel(parentId.Value) >= PermissionLevel.Read)
                    return parentId;

                SecuredGroup parent;
                if (!current.Groups.TryGetValue(parentId.Value, out parent))
                    return null;

                parentId = parent.ParentId;
            }

            return null;
        }

        /// <summary>
        /// Empty folder may be removed by "rebuild groups" only, if it is really empty (including connections and
        /// folders hidden for the user), the user manages it and the folder doesn't define own permissions.
        /// </summary>
        internal bool CanRemoveEmptyGroup(int groupId)
        {
            if (!this.Enabled)
                return true;

            Snapshot current = this.EnsureLoaded();
            return current.Rules.GetGroupLevel(groupId) == PermissionLevel.Manage &&
                   !current.Rules.HasOwnEntries(groupId) &&
                   !current.Membership.Any(row => row.GroupId == groupId) &&
                   !current.Groups.Values.Any(group => group.ParentId == groupId && !this.CanReadGroup(group.Id));
        }

        /// <summary>
        /// Gets flag, if the user may change permissions of the folder, or the whole database for null.
        /// </summary>
        internal bool CanManagePermissions(int? groupId)
        {
            if (!this.Enabled)
                return false;

            PermissionLevel level = groupId.HasValue ? this.GetGroupLevel(groupId.Value) : this.GetRootLevel();
            return level == PermissionLevel.Manage;
        }

        #endregion

        #region Demands

        /// <summary>
        /// Stamps the owner and checks the permission to add the connection.
        /// Private connection may add everybody, shared only who edits something in the database.
        /// </summary>
        internal void DemandAddFavorite(DbFavorite favorite)
        {
            if (!this.Enabled)
                return;

            favorite.OwnerSid = this.Principal.UserSid;
            if (AccessRules.IsReallyPrivate(favorite.OwnerSid, favorite.IsPrivate))
                return;

            if (this.Rules.GetHighestLevel() < PermissionLevel.Edit)
                throw Denied("You don't have permission to add shared connection '{0}'.", favorite.Name);
        }

        /// <summary>
        /// Checks the permission to change the connection using its stored state. Returns true,
        /// if the connection becomes private or shared, so its passwords have to be stored again.
        /// </summary>
        internal bool DemandEditFavorite(DbFavorite favorite)
        {
            if (!this.Enabled)
                return false;

            Snapshot current = this.EnsureLoaded();
            ItemOwner stored;
            if (!current.Favorites.TryGetValue(favorite.Id, out stored))
                return false; // deleted in the meantime, the update reports it

            this.DemandFavoriteLevel(current, favorite, PermissionLevel.Edit);
            return this.DemandPrivacyChange(favorite, stored, "connection");
        }

        /// <summary>
        /// Checks the permission to change details or delete the connections.
        /// </summary>
        internal void DemandEditFavorites(IEnumerable<DbFavorite> favorites)
        {
            if (!this.Enabled)
                return;

            Snapshot current = this.EnsureLoaded();
            foreach (DbFavorite favorite in favorites)
            {
                if (current.Favorites.ContainsKey(favorite.Id))
                    this.DemandFavoriteLevel(current, favorite, PermissionLevel.Edit);
            }
        }

        /// <summary>
        /// Adding to or removing from folder needs edit permission for the folder and also for the connection.
        /// </summary>
        internal void DemandChangeMembership(DbGroup group, IEnumerable<DbFavorite> favorites)
        {
            if (!this.Enabled)
                return;

            Snapshot current = this.EnsureLoaded();
            if (current.Rules.GetGroupLevel(group.Id) < PermissionLevel.Edit)
                throw Denied("You don't have permission to change connections in folder '{0}'.", group.Name);

            foreach (DbFavorite favorite in favorites)
            {
                if (current.Favorites.ContainsKey(favorite.Id))
                    this.DemandFavoriteLevel(current, favorite, PermissionLevel.Edit);
            }
        }

        /// <summary>
        /// Stamps the owner and checks the permission to create folder in its parent.
        /// </summary>
        internal void DemandAddGroup(DbGroup group, int? parentId)
        {
            if (!this.Enabled)
                return;

            group.OwnerSid = this.Principal.UserSid;
            if (AccessRules.IsReallyPrivate(group.OwnerSid, group.IsPrivate))
                return;

            PermissionLevel parentLevel = parentId.HasValue ? this.Rules.GetGroupLevel(parentId.Value) : this.Rules.RootLevel;
            if (parentLevel < PermissionLevel.Manage)
                throw Denied("You don't have permission to create folder '{0}' here.", group.Name);
        }

        /// <summary>
        /// Rename, move or change of privacy needs manage permission, move also manage permission for the new parent.
        /// </summary>
        internal void DemandEditGroup(DbGroup group, int? newParentId)
        {
            if (!this.Enabled)
                return;

            Snapshot current = this.EnsureLoaded();
            SecuredGroup stored;
            if (!current.Groups.TryGetValue(group.Id, out stored))
                return; // deleted in the meantime, the update reports it

            if (current.Rules.GetGroupLevel(group.Id) < PermissionLevel.Manage)
                throw Denied("You don't have permission to change folder '{0}'.", group.Name);

            if (newParentId != stored.ParentId)
            {
                PermissionLevel parentLevel = newParentId.HasValue
                    ? current.Rules.GetGroupLevel(newParentId.Value)
                    : current.Rules.RootLevel;

                if (parentLevel < PermissionLevel.Manage)
                    throw Denied("You don't have permission to move folder '{0}' there.", group.Name);
            }

            this.DemandPrivacyChange(group, new ItemOwner { OwnerSid = stored.OwnerSid, IsPrivate = stored.IsPrivate }, "folder");
        }

        internal void DemandDeleteGroup(DbGroup group)
        {
            if (!this.Enabled)
                return;

            Snapshot current = this.EnsureLoaded();
            if (current.Groups.ContainsKey(group.Id) && current.Rules.GetGroupLevel(group.Id) < PermissionLevel.Manage)
                throw Denied("You don't have permission to delete folder '{0}'.", group.Name);
        }

        /// <summary>
        /// Stamps the owner and checks the permission to add the credential.
        /// </summary>
        internal void DemandAddCredential(DbCredentialSet credential)
        {
            if (!this.Enabled)
                return;

            credential.OwnerSid = this.Principal.UserSid;
            if (AccessRules.IsReallyPrivate(credential.OwnerSid, credential.IsPrivate))
                return;

            if (this.Rules.RootLevel < PermissionLevel.Edit)
                throw Denied("You don't have permission to add shared credential '{0}'.", credential.Name);
        }

        internal void DemandEditCredential(DbCredentialSet credential)
        {
            if (!this.Enabled)
                return;

            ItemOwner stored = this.LoadCredentialOwner(credential.Id);
            if (stored == null)
                return; // deleted in the meantime

            this.DemandCredentialLevel(credential, stored);
            this.DemandPrivacyChange(credential, stored, "credential");
        }

        internal void DemandDeleteCredential(DbCredentialSet credential)
        {
            if (!this.Enabled)
                return;

            ItemOwner stored = this.LoadCredentialOwner(credential.Id);
            if (stored != null)
                this.DemandCredentialLevel(credential, stored);
        }

        #endregion

        #region Permissions

        /// <summary>
        /// Gets own permission entries of the folder, or of the whole database for null.
        /// </summary>
        internal List<GroupPermission> GetPermissions(int? groupId)
        {
            if (!this.Enabled)
                return new List<GroupPermission>();

            this.Invalidate();
            return this.EnsureLoaded().Permissions
                .Where(entry => entry.GroupId == groupId)
                .ToList();
        }

        /// <summary>
        /// Replaces permission entries of the folder, or of the whole database for null.
        /// Empty list means, that the folder inherits permissions of its parent (the whole database is open).
        /// </summary>
        /// <exception cref="AccessDeniedException">The user doesn't manage the folder, or would lose the permission to manage it.</exception>
        internal void SetPermissions(int? groupId, List<GroupPermission> entries)
        {
            if (!this.Enabled)
                throw new InvalidOperationException("The database doesn't support permissions. Upgrade its schema first.");

            this.Invalidate();
            Snapshot current = this.EnsureLoaded();
            if (!this.CanManagePermissions(groupId))
                throw Denied("You don't have permission to change permissions of {0}.", DescribeTarget(groupId));

            List<GroupPermission> normalized = Normalize(groupId, entries);
            List<GroupPermission> after = current.Permissions.Where(entry => entry.GroupId != groupId)
                .Concat(normalized)
                .ToList();
            var newRules = new AccessRules(this.Principal, current.Groups.Values, after);
            PermissionLevel newLevel = groupId.HasValue ? newRules.GetGroupLevel(groupId.Value) : newRules.RootLevel;
            if (newLevel < PermissionLevel.Manage)
                throw Denied("You would lose the permission to manage {0}. Keep an entry, which gives you Manage permission.",
                    DescribeTarget(groupId));

            using (DbSession session = this.database.OpenTransaction())
            {
                if (groupId.HasValue)
                    session.Execute(DELETE_GROUP_PERMISSIONS, new { GroupId = groupId.Value });
                else
                    session.Execute(DELETE_ROOT_PERMISSIONS);

                foreach (GroupPermission entry in normalized)
                {
                    session.Execute(INSERT_PERMISSION, new { entry.GroupId, entry.PrincipalSid, entry.PrincipalName, entry.Permission });
                }

                session.Commit();
            }

            this.Invalidate();
        }

        internal static void DeleteGroupPermissions(DbSession session, int groupId)
        {
            session.Execute(DELETE_GROUP_PERMISSIONS, new { GroupId = groupId });
        }

        private static List<GroupPermission> Normalize(int? groupId, IEnumerable<GroupPermission> entries)
        {
            return (entries ?? Enumerable.Empty<GroupPermission>())
                .Where(entry => !string.IsNullOrWhiteSpace(entry.PrincipalSid) && entry.Level > PermissionLevel.None)
                .GroupBy(entry => entry.PrincipalSid.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(bySid => new GroupPermission
                {
                    GroupId = groupId,
                    PrincipalSid = bySid.Key,
                    PrincipalName = bySid.Select(entry => entry.PrincipalName).FirstOrDefault(name => !string.IsNullOrEmpty(name)),
                    Permission = (int)bySid.Max(entry => entry.Level)
                })
                .ToList();
        }

        private static string DescribeTarget(int? groupId)
        {
            return groupId.HasValue ? "this folder" : "the whole database";
        }

        #endregion

        private void DemandFavoriteLevel(Snapshot current, DbFavorite favorite, PermissionLevel required)
        {
            ItemOwner stored = current.Favorites[favorite.Id];
            PermissionLevel level = current.Rules.GetFavoriteLevel(stored.OwnerSid, stored.IsPrivate, current.GroupsOf(favorite.Id));
            if (level < required)
                throw Denied("You don't have permission to change connection '{0}'.", favorite.Name);
        }

        private void DemandCredentialLevel(DbCredentialSet credential, ItemOwner stored)
        {
            if (this.Rules.GetCredentialLevel(stored.OwnerSid, stored.IsPrivate) < PermissionLevel.Edit)
                throw Denied("You don't have permission to change credential '{0}'.", credential.Name);
        }

        /// <summary>
        /// Only the owner may make its item private or shared. Item without owner is claimed by the first,
        /// who makes it private. Owner can't be changed otherwise. Returns true, if the privacy changes.
        /// </summary>
        private bool DemandPrivacyChange(IAccessControlled item, ItemOwner stored, string itemKind)
        {
            item.OwnerSid = stored.OwnerSid;
            if (item.IsPrivate == stored.IsPrivate)
                return false;

            if (string.IsNullOrEmpty(stored.OwnerSid))
            {
                item.OwnerSid = this.Principal.UserSid;
                return true;
            }

            if (!this.Principal.IsUser(stored.OwnerSid))
            {
                item.IsPrivate = stored.IsPrivate;
                throw Denied("Only the owner may make the {0} private or shared.", itemKind);
            }

            return true;
        }

        private ItemOwner LoadCredentialOwner(int credentialId)
        {
            using (DbSession session = this.database.Open())
            {
                return session.QueryFirstOrDefault<ItemOwner>(SELECT_CREDENTIAL, new { Id = credentialId });
            }
        }

        private static AccessDeniedException Denied(string format, params object[] args)
        {
            return new AccessDeniedException(string.Format(format, args));
        }

        private Snapshot EnsureLoaded()
        {
            Snapshot current = this.snapshot;
            if (current != null && current.Age.Elapsed < maxAge)
                return current;

            current = this.Load();
            this.snapshot = current;
            return current;
        }

        private Snapshot Load()
        {
            using (DbSession session = this.database.Open())
            {
                List<SecuredGroup> groups = session.Query<SecuredGroup>(SELECT_GROUPS);
                List<GroupPermission> permissions = session.Query<GroupPermission>(SELECT_PERMISSIONS);
                List<ItemOwner> favorites = session.Query<ItemOwner>(SELECT_FAVORITES);
                List<MembershipRow> membership = session.Query<MembershipRow>(SELECT_MEMBERSHIP);
                return new Snapshot(this.Principal, groups, permissions, favorites, membership);
            }
        }

        public override string ToString()
        {
            return string.Format("AccessControl:{0},Enabled={1}", this.Principal.UserName, this.Enabled);
        }

        /// <summary>
        /// Owner and privacy of a stored item.
        /// </summary>
        private class ItemOwner
        {
            public int Id { get; set; }

            public string OwnerSid { get; set; }

            public bool IsPrivate { get; set; }
        }

        private class MembershipRow
        {
            public int FavoriteId { get; set; }

            public int GroupId { get; set; }
        }

        /// <summary>
        /// State of the database loaded at once.
        /// </summary>
        private class Snapshot
        {
            private readonly Dictionary<int, List<int>> groupsOfFavorites;

            internal Snapshot(AccessPrincipal principal, List<SecuredGroup> groups, List<GroupPermission> permissions,
                List<ItemOwner> favorites, List<MembershipRow> membership)
            {
                this.Age = Stopwatch.StartNew();
                this.Groups = groups.GroupBy(group => group.Id).ToDictionary(byId => byId.Key, byId => byId.First());
                this.Permissions = permissions;
                this.Favorites = favorites.GroupBy(favorite => favorite.Id).ToDictionary(byId => byId.Key, byId => byId.First());
                this.Membership = membership;
                this.groupsOfFavorites = membership.GroupBy(row => row.FavoriteId)
                    .ToDictionary(byFavorite => byFavorite.Key, byFavorite => byFavorite.Select(row => row.GroupId).Distinct().ToList());
                this.Rules = new AccessRules(principal, groups, permissions);
            }

            internal Stopwatch Age { get; }

            internal AccessRules Rules { get; }

            internal Dictionary<int, SecuredGroup> Groups { get; }

            internal List<GroupPermission> Permissions { get; }

            internal Dictionary<int, ItemOwner> Favorites { get; }

            internal List<MembershipRow> Membership { get; }

            internal List<int> GroupsOf(int favoriteId)
            {
                List<int> groupIds;
                return this.groupsOfFavorites.TryGetValue(favoriteId, out groupIds) ? groupIds : new List<int>();
            }
        }
    }
}
