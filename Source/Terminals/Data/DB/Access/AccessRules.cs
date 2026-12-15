using System;
using System.Collections.Generic;
using System.Linq;

namespace Terminals.Data.DB.Access
{
    /// <summary>
    /// Resolves permissions of one account from folders (groups) and their permission entries.
    /// Doesn't touch the database, so the rules are tested alone.
    /// <list type="bullet">
    /// <item>Entries without folder apply to the whole database. Without them the database is open:
    /// everybody may do everything (the behavior before access control).</item>
    /// <item>Account with Manage on the whole database is administrator and manages all shared folders.</item>
    /// <item>Folder without own entries inherits its parent. Own entries replace the inherited ones,
    /// so a folder may be hidden even for people, who see its parent.</item>
    /// <item>Private item (connection, folder with its subfolders, credential) is visible only to its owner,
    /// even administrator doesn't see it.</item>
    /// <item>Connection gets the highest permission of its folders, connection without folder the database permission
    /// (its author has full permission).</item>
    /// </list>
    /// </summary>
    internal class AccessRules
    {
        private readonly AccessPrincipal principal;

        private readonly Dictionary<int, SecuredGroup> groups;

        private readonly Dictionary<int, List<GroupPermission>> groupEntries;

        private readonly List<GroupPermission> rootEntries;

        private readonly Dictionary<int, PermissionLevel> resolved = new Dictionary<int, PermissionLevel>();

        internal AccessRules(AccessPrincipal principal, IEnumerable<SecuredGroup> groups, IEnumerable<GroupPermission> permissions)
        {
            if (principal == null)
                throw new ArgumentNullException(nameof(principal));

            this.principal = principal;
            this.groups = (groups ?? Enumerable.Empty<SecuredGroup>())
                .GroupBy(group => group.Id)
                .ToDictionary(byId => byId.Key, byId => byId.First());

            List<GroupPermission> all = (permissions ?? Enumerable.Empty<GroupPermission>())
                .Where(entry => !string.IsNullOrEmpty(entry.PrincipalSid))
                .ToList();
            this.rootEntries = all.Where(entry => !entry.GroupId.HasValue).ToList();
            this.groupEntries = all.Where(entry => entry.GroupId.HasValue)
                .GroupBy(entry => entry.GroupId.Value)
                .ToDictionary(byGroup => byGroup.Key, byGroup => byGroup.ToList());

            this.RootLevel = this.ResolveRoot();
            this.IsAdministrator = this.IsRestricted && this.RootLevel == PermissionLevel.Manage;
        }

        internal AccessPrincipal Principal
        {
            get { return this.principal; }
        }

        /// <summary>
        /// True, if the database has entries for the whole database.
        /// Otherwise everybody has full permissions to the shared items.
        /// </summary>
        internal bool IsRestricted
        {
            get { return this.rootEntries.Count > 0; }
        }

        /// <summary>
        /// Permission to the whole database: connections and credentials outside folders and creating root folders.
        /// </summary>
        internal PermissionLevel RootLevel { get; private set; }

        internal bool IsAdministrator { get; private set; }

        internal bool IsPrivateToOther(string ownerSid, bool isPrivate)
        {
            return IsReallyPrivate(ownerSid, isPrivate) && !this.principal.IsUser(ownerSid);
        }

        internal PermissionLevel GetGroupLevel(int groupId)
        {
            PermissionLevel level;
            if (this.resolved.TryGetValue(groupId, out level))
                return level;

            level = this.ResolveGroup(groupId, new HashSet<int>());
            this.resolved[groupId] = level;
            return level;
        }

        /// <summary>
        /// Permission to a connection.
        /// </summary>
        /// <param name="ownerSid">Owner of the connection.</param>
        /// <param name="isPrivate">True for private connection.</param>
        /// <param name="groupIds">Folders, which contain the connection.</param>
        internal PermissionLevel GetFavoriteLevel(string ownerSid, bool isPrivate, IEnumerable<int> groupIds)
        {
            if (IsReallyPrivate(ownerSid, isPrivate))
                return this.OwnerLevel(ownerSid);

            List<int> ids = (groupIds ?? Enumerable.Empty<int>()).ToList();
            if (ids.Count == 0) // the author keeps access to its new connection until it is placed into a folder
                return this.principal.IsUser(ownerSid) ? PermissionLevel.Manage : this.RootLevel;

            return ids.Select(this.GetGroupLevel)
                .DefaultIfEmpty(PermissionLevel.None)
                .Max();
        }

        /// <summary>
        /// Permission to a stored credential. Shared credentials are readable by everybody,
        /// who is able to read the database, because connections in any folder may use them.
        /// </summary>
        internal PermissionLevel GetCredentialLevel(string ownerSid, bool isPrivate)
        {
            if (IsReallyPrivate(ownerSid, isPrivate))
                return this.OwnerLevel(ownerSid);

            return this.RootLevel == PermissionLevel.None ? PermissionLevel.Read : this.RootLevel;
        }

        /// <summary>
        /// Highest permission in any visible folder or in the whole database.
        /// </summary>
        internal PermissionLevel GetHighestLevel()
        {
            PermissionLevel highest = this.RootLevel;
            foreach (int groupId in this.groups.Keys)
            {
                PermissionLevel level = this.GetGroupLevel(groupId);
                if (level > highest)
                    highest = level;
            }

            return highest;
        }

        internal bool HasOwnEntries(int groupId)
        {
            return this.groupEntries.ContainsKey(groupId);
        }

        internal static bool IsReallyPrivate(string ownerSid, bool isPrivate)
        {
            // private item without owner can't be resolved, so it is shared
            return isPrivate && !string.IsNullOrEmpty(ownerSid);
        }

        private PermissionLevel OwnerLevel(string ownerSid)
        {
            return this.principal.IsUser(ownerSid) ? PermissionLevel.Manage : PermissionLevel.None;
        }

        private PermissionLevel ResolveRoot()
        {
            if (!this.IsRestricted)
                return PermissionLevel.Manage;

            return MaxMatching(this.rootEntries);
        }

        private PermissionLevel ResolveGroup(int groupId, HashSet<int> visited)
        {
            SecuredGroup group;
            if (!this.groups.TryGetValue(groupId, out group) || !visited.Add(groupId))
                return this.RootLevel;

            // the whole subtree of private folder belongs to its owner
            SecuredGroup privateFolder = this.FindPrivateFolder(group);
            if (privateFolder != null)
                return this.OwnerLevel(privateFolder.OwnerSid);

            if (this.IsAdministrator)
                return PermissionLevel.Manage;

            List<GroupPermission> entries;
            if (this.groupEntries.TryGetValue(groupId, out entries))
                return this.MaxMatching(entries);

            if (!group.ParentId.HasValue)
                return this.RootLevel;

            return this.ResolveParent(group.ParentId.Value, visited);
        }

        /// <summary>
        /// Finds the group itself or its nearest parent, which is private.
        /// </summary>
        private SecuredGroup FindPrivateFolder(SecuredGroup group)
        {
            var visited = new HashSet<int>();
            SecuredGroup current = group;
            while (current != null && visited.Add(current.Id))
            {
                if (IsReallyPrivate(current.OwnerSid, current.IsPrivate))
                    return current;

                if (!current.ParentId.HasValue || !this.groups.TryGetValue(current.ParentId.Value, out current))
                    return null;
            }

            return null;
        }

        private PermissionLevel ResolveParent(int parentId, HashSet<int> visited)
        {
            PermissionLevel cached;
            if (this.resolved.TryGetValue(parentId, out cached))
                return cached;

            PermissionLevel level = this.ResolveGroup(parentId, visited);
            this.resolved[parentId] = level;
            return level;
        }

        private PermissionLevel MaxMatching(IEnumerable<GroupPermission> entries)
        {
            return entries.Where(entry => this.principal.Matches(entry.PrincipalSid))
                .Select(entry => entry.Level)
                .DefaultIfEmpty(PermissionLevel.None)
                .Max();
        }
    }
}
