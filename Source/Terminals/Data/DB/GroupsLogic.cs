﻿using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Terminals.Data.DB.Access;
using Terminals.Data.Sql;

namespace Terminals.Data.DB
{
    /// <summary>
    /// SQL persisted groups container
    /// </summary>
    internal class Groups : IGroups
    {
        private const string SELECT_ALL = "SELECT [Id], [ParentId], [Name]{0} FROM [Groups]";

        private const string SELECT_ACCESS_COLUMNS = ", [OwnerSid], [IsPrivate]";

        private const string INSERT = "INSERT INTO [Groups] ([ParentId], [Name]{0}) VALUES (@ParentId, @Name{1})";

        private const string INSERT_ACCESS_VALUES = ", @OwnerSid, @IsPrivate";

        private const string UPDATE = "UPDATE [Groups] SET [ParentId] = @ParentId, [Name] = @Name{0} WHERE [Id] = @Id";

        private const string SET_ACCESS = ", [OwnerSid] = @OwnerSid, [IsPrivate] = @IsPrivate";

        private const string RESET_CHILDREN = "UPDATE [Groups] SET [ParentId] = NULL WHERE [ParentId] = @Id";

        private const string DELETE_MEMBERSHIP = "DELETE FROM [FavoritesInGroup] WHERE [GroupId] = @Id";

        private const string RESET_PARENT = "UPDATE [Groups] SET [ParentId] = NULL WHERE [Id] = @Id";

        private const string DELETE = "DELETE FROM [Groups] WHERE [Id] = @Id";

        private DataDispatcher dispatcher;

        private Favorites favorites;

        private readonly EntitiesCache<DbGroup> cache;

        private bool isLoaded;

        internal SqlDatabase Database { get; }

        internal AccessControl Access { get; }

        private List<DbGroup> Cached
        {
            get
            {
                this.CheckCache();
                return this.cache.ToList();
            }
        }

        /// <summary>
        /// Gets cached item by its database unique identifier
        /// </summary>
        internal DbGroup this[int id]
        {
            get
            {
                this.CheckCache();
                return this.cache.FirstOrDefault(candidate => candidate.Id == id);
            }
        }

        internal Groups(SqlDatabase database, AccessControl access)
        {
            this.Database = database;
            this.Access = access;
            this.cache = new EntitiesCache<DbGroup>();
        }

        public void AssignStores(DataDispatcher dispatcher, Favorites favorites)
        {
            this.dispatcher = dispatcher;
            this.favorites = favorites;
        }

        IGroup IGroups.this[string groupName]
        {
            get
            {
                this.CheckCache();
                return this.cache.FirstOrDefault(group =>
                    group.Name.Equals(groupName, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        public void Add(IGroup group)
        {
            try
            {
                this.TryAdd(group);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Add, group, this, exception, "Unable to add group to database.");
            }
            catch (AccessDeniedException exception)
            {
                this.dispatcher.ReportAccessDenied(exception.Message);
            }
        }

        private void TryAdd(IGroup group)
        {
            DbGroup toAdd = group as DbGroup;
            this.Access.DemandAddGroup(toAdd, ToParentId(toAdd));

            using (DbSession session = this.Database.Open())
            {
                this.InsertGroup(session, toAdd);
            }

            this.Access.Invalidate();

            this.cache.Add(toAdd);
            this.dispatcher.ReportGroupsAdded(new List<IGroup> {toAdd});
        }

        private void InsertGroup(DbSession session, DbGroup toAdd)
        {
            bool access = this.Access.Enabled;
            string sql = string.Format(INSERT, access ? SELECT_ACCESS_COLUMNS : string.Empty,
                access ? INSERT_ACCESS_VALUES : string.Empty);
            toAdd.Id = session.Insert(sql, ToParameters(toAdd));
            toAdd.StoredParentId = ToParentId(toAdd);
            toAdd.LoadedParentId = toAdd.StoredParentId;
        }

        private static object ToParameters(DbGroup group)
        {
            return new { group.Id, ParentId = ToParentId(group), group.Name, group.OwnerSid, group.IsPrivate };
        }

        /// <summary>
        /// Gets the parent to store. If the user didn't move the group, its parent hidden for the user is kept.
        /// </summary>
        private static int? ToParentId(DbGroup group)
        {
            var parent = group.Parent as DbGroup;
            int? parentId = parent != null && parent.Id != 0 ? parent.Id : (int?)null;
            if (group.Id != 0 && parentId == group.LoadedParentId)
                return group.StoredParentId;

            return parentId;
        }

        /// <summary>
        /// Inserts all not yet stored groups (identified by not assigned Id) and registers them in the cache.
        /// Returns the newly stored groups. Doesn't report the changes.
        /// </summary>
        internal List<IGroup> AddToDatabase(List<IGroup> groups)
        {
            List<DbGroup> toAdd = groups.Cast<DbGroup>()
                .Where(candidate => candidate.Id == 0)
                .ToList();

            if (toAdd.Count == 0)
                return new List<IGroup>();

            foreach (DbGroup group in toAdd)
            {
                this.Access.DemandAddGroup(group, ToParentId(group));
            }

            using (DbSession session = this.Database.OpenTransaction())
            {
                foreach (DbGroup group in toAdd)
                {
                    this.InsertGroup(session, group);
                }

                session.Commit();
            }

            this.Access.Invalidate();

            // the groups store has to know new groups, otherwise next membership update doesn't see them
            this.cache.Add(toAdd);
            return toAdd.Cast<IGroup>().ToList();
        }

        public void Update(IGroup group)
        {
            try
            {
                this.TryUpdateGroup(group);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Update, group, this, exception,
                    "Unable to update group in database");
            }
            catch (AccessDeniedException exception)
            {
                this.ReportDenied(exception);
            }
        }

        /// <summary>
        /// Informs the user and replaces not saved changes by the stored state.
        /// </summary>
        private void ReportDenied(AccessDeniedException exception)
        {
            this.dispatcher.ReportAccessDenied(exception.Message);
            this.Access.Invalidate();
            this.RefreshCache();
        }

        private void TryUpdateGroup(IGroup group)
        {
            var toUpdate = group as DbGroup;
            bool updated = this.UpdateInDatabase(toUpdate);
            this.ReportUpdated(toUpdate, updated);
        }

        private bool UpdateInDatabase(DbGroup toUpdate)
        {
            int? parentId = ToParentId(toUpdate);
            this.Access.DemandEditGroup(toUpdate, parentId);
            string sql = string.Format(UPDATE, this.Access.Enabled ? SET_ACCESS : string.Empty);

            using (DbSession session = this.Database.Open())
            {
                bool updated = session.Execute(sql, ToParameters(toUpdate)) > 0;
                toUpdate.StoredParentId = parentId;
                toUpdate.LoadedParentId = (toUpdate.Parent as DbGroup)?.Id;
                this.Access.Invalidate();
                return updated;
            }
        }

        private void ReportUpdated(DbGroup toUpdate, bool updated)
        {
            if (updated)
            {
                this.cache.Update(toUpdate);
                this.dispatcher.ReportGroupsUpdated(new List<IGroup>() { toUpdate });
            }
            else // item already removed by someone else
            {
                this.cache.Delete(toUpdate);
                this.dispatcher.ReportGroupsDeleted(new List<IGroup>() { toUpdate });
            }
        }

        public void Delete(IGroup group)
        {
            try
            {
                this.TryDelete(group);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Delete, group, this, exception, "Unable to remove group from database.");
            }
            catch (AccessDeniedException exception)
            {
                this.ReportDenied(exception);
            }
        }

        private void TryDelete(IGroup group)
        {
            var toDelete = group as DbGroup;
            this.Access.DemandDeleteGroup(toDelete);
            List<IFavorite> changedFavorites = group.Favorites;
            List<DbGroup> childs = this.CachedChilds(toDelete);
            bool deleted = this.DeleteFromDatabase(toDelete, childs);

            foreach (DbGroup child in childs)
            {
                child.Parent = null;
                this.ReportUpdated(child, true);
                this.cache.Delete(child);
            }

            this.FinishGroupRemove(group);

            if (deleted)
                this.dispatcher.ReportFavoritesUpdated(changedFavorites);
        }

        private bool DeleteFromDatabase(DbGroup toDelete, List<DbGroup> childs)
        {
            using (DbSession session = this.Database.OpenTransaction())
            {
                foreach (DbGroup child in childs)
                {
                    session.Execute(RESET_PARENT, new { child.Id });
                }

                var parameters = new { toDelete.Id };
                // also children hidden for the user
                session.Execute(RESET_CHILDREN, parameters);
                session.Execute(DELETE_MEMBERSHIP, parameters);
                this.DeletePermissions(session, toDelete.Id);
                bool deleted = session.Execute(DELETE, parameters) > 0;
                session.Commit();
                this.Access.Invalidate();
                return deleted;
            }
        }

        /// <summary>
        /// Foreign key cascade may be disabled (SQLite), so the permissions are deleted explicitly.
        /// </summary>
        private void DeletePermissions(DbSession session, int groupId)
        {
            if (this.Access.Enabled)
                AccessControl.DeleteGroupPermissions(session, groupId);
        }

        private List<DbGroup> CachedChilds(IGroup parent)
        {
            return this.cache.Where(candidate => parent.StoreIdEquals(candidate.Parent))
                .ToList();
        }

        private void FinishGroupRemove(IGroup group)
        {
            this.cache.Delete((DbGroup)group);
            this.dispatcher.ReportGroupsDeleted(new List<IGroup> { group });
        }

        public void Rebuild()
        {
            try
            {
                this.TryRebuild();
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Rebuild, this, exception, "Unable to rebuild groups.");
            }
        }

        public void AddFavorite(IGroup toUpdate, IFavorite favorite)
        {
            this.AddFavorites(toUpdate, new List<IFavorite> () { favorite });
        }

        public void AddFavorites(IGroup toUpdate, List<IFavorite> favorites)
        {
            try
            {
                this.TryAddFavorites((DbGroup)toUpdate, favorites);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(fs => this.AddFavorites(toUpdate, fs), favorites, this, exception,
                    "Unable to add favorite to database group.");
            }
            catch (AccessDeniedException exception)
            {
                this.dispatcher.ReportAccessDenied(exception.Message);
            }
        }

        internal void TryAddFavorites(DbGroup toUpdate, List<IFavorite> favorites)
        {
            this.Access.DemandChangeMembership(toUpdate, favorites.Cast<DbFavorite>());
            toUpdate.UpdateFavoritesMembershipInDatabase(favorites);
            this.Access.Invalidate();
            this.ReportGroupChanged(toUpdate);
            this.dispatcher.ReportFavoritesUpdated(favorites);
        }

        private void ReportGroupChanged(IGroup group)
        {
            this.dispatcher.ReportGroupsUpdated(new List<IGroup> { group });
        }

        private void TryRebuild()
        {
            List<DbGroup> emptyGroups = this.GetEmptyGroups();
            this.DeleteEmptyGroupsFromDatabase(emptyGroups);
            List<IGroup> toReport = this.DeleteFromCache(emptyGroups);
            this.dispatcher.ReportGroupsDeleted(toReport);
        }

        /// <summary>
        /// Call this method after the changes were committed into database,
        /// to let the cache in last state as long as possible and ensure, that the commit didn't fail.
        /// </summary>
        private List<IGroup> DeleteFromCache(List<DbGroup> emptyGroups)
        {
            this.cache.Delete(emptyGroups);
            return emptyGroups.Cast<IGroup>().ToList();
        }

        /// <summary>
        /// Doesn't remove them from cache, only from database
        /// </summary>
        private void DeleteEmptyGroupsFromDatabase(List<DbGroup> emptyGroups)
        {
            if (emptyGroups.Count == 0)
                return;

            using (DbSession session = this.Database.OpenTransaction())
            {
                // all of them are deleted, so first release references between them
                foreach (DbGroup group in emptyGroups)
                {
                    session.Execute(RESET_PARENT, new { group.Id });
                }

                foreach (DbGroup group in emptyGroups)
                {
                    var parameters = new { group.Id };
                    session.Execute(DELETE_MEMBERSHIP, parameters);
                    this.DeletePermissions(session, group.Id);
                    session.Execute(DELETE, parameters);
                }

                session.Commit();
            }

            this.Access.Invalidate();
        }

        /// <summary>
        /// Selects groups without favorites, which don't have any other child group, which stays in place.
        /// </summary>
        private List<DbGroup> GetEmptyGroups()
        {
            // connections and folders hidden for the user keep the group
            List<DbGroup> emptyGroups = this.cache.Where(group => ((IGroup)group).Favorites.Count == 0)
                .Where(group => this.Access.CanRemoveEmptyGroup(group.Id))
                .ToList();

            bool changed = true;
            while (changed)
            {
                List<DbGroup> parentsOfStaying = this.cache
                    .Where(candidate => !emptyGroups.Contains(candidate))
                    .Select(candidate => candidate.Parent as DbGroup)
                    .Where(parent => parent != null)
                    .ToList();

                int removed = emptyGroups.RemoveAll(group => parentsOfStaying.Any(parent => parent.Id == group.Id));
                changed = removed > 0;
            }

            return emptyGroups;
        }

        internal void RefreshCache()
        {
            List<DbGroup> newlyLoaded = this.Load(this.Cached);
            List<DbGroup> oldGroups = this.Cached;

            List<DbGroup> missing = ListsHelper.GetMissingSourcesInTarget(newlyLoaded, oldGroups);
            List<DbGroup> redundant = ListsHelper.GetMissingSourcesInTarget(oldGroups, newlyLoaded);
            this.cache.Add(missing);
            this.cache.Delete(redundant);
            this.RefreshLoaded();

            var missingToReport = missing.Cast<IGroup>().ToList();
            var redundantToReport = redundant.Cast<IGroup>().ToList();
            this.dispatcher.ReportGroupsRecreated(missingToReport, redundantToReport);
        }

        private void RefreshLoaded()
        {
            foreach (DbGroup group in this.cache)
            {
                group.ReleaseFavoriteIds();
            }
        }

        private void CheckCache()
        {
            if (isLoaded)
                return;

            List<DbGroup> loaded = this.Load(new List<DbGroup>());
            this.cache.Add(loaded);
            this.isLoaded = true;
        }

        private List<DbGroup> Load(List<DbGroup> toRefresh)
        {
            List<DbGroup> loaded = this.LoadFromDatabase(toRefresh);
            this.AssignGroupsContainer(loaded);
            return loaded;
        }

        private void AssignGroupsContainer(List<DbGroup> groups)
        {
            foreach (DbGroup group in groups)
            {
                group.AssignStores(this, this.dispatcher, this.favorites);
            }
        }

        private List<DbGroup> LoadFromDatabase(List<DbGroup> toRefresh)
        {
            try
            {
                return this.TryLoadFromDatabase(toRefresh);
            }
            catch (DbException exception)
            {
                return this.dispatcher.ReportFunctionError(LoadFromDatabase, toRefresh, this, exception,
                    "Unable to load groups from database");
            }
        }

        /// <summary>
        /// Loads all groups. Already cached instances are reused and updated by the stored values.
        /// </summary>
        private List<DbGroup> TryLoadFromDatabase(List<DbGroup> toRefresh)
        {
            List<GroupRow> rows;
            bool access = this.Access.Enabled;
            using (DbSession session = this.Database.Open())
            {
                rows = session.Query<GroupRow>(string.Format(SELECT_ALL, access ? SELECT_ACCESS_COLUMNS : string.Empty));
            }

            if (access)
                rows = rows.Where(row => this.Access.CanReadGroup(row.Id)).ToList();

            Dictionary<int, DbGroup> known = toRefresh.ToDictionary(group => group.Id);
            var loaded = new Dictionary<int, DbGroup>();

            foreach (GroupRow row in rows)
            {
                DbGroup group;
                if (!known.TryGetValue(row.Id, out group))
                    group = new DbGroup { Id = row.Id };

                group.Name = row.Name;
                group.OwnerSid = row.OwnerSid;
                group.IsPrivate = row.IsPrivate;
                group.StoredParentId = row.ParentId;
                loaded.Add(row.Id, group);
            }

            foreach (GroupRow row in rows)
            {
                DbGroup parent = null;
                int? parentId = access ? this.Access.FindVisibleParent(row.ParentId) : row.ParentId;
                if (parentId.HasValue)
                    loaded.TryGetValue(parentId.Value, out parent);

                DbGroup group = loaded[row.Id];
                group.Parent = parent;
                group.LoadedParentId = parent?.Id;
            }

            return loaded.Values.ToList();
        }

        internal List<DbGroup> GetGroupsContainingFavorite(int favoriteId)
        {
            this.CheckCache();
            return this.cache.Where(candidate => candidate.ContainsFavorite(favoriteId))
                .ToList();
        }

        #region IEnumerable members

        public IEnumerator<IGroup> GetEnumerator()
        {
            this.CheckCache();
            return this.cache.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        #endregion

        public override string ToString()
        {
            return string.Format("Groups:Cached={0}", this.cache.Count());
        }

        /// <summary>
        /// One row of the Groups table.
        /// </summary>
        private class GroupRow
        {
            public int Id { get; set; }

            public int? ParentId { get; set; }

            public string Name { get; set; }

            public string OwnerSid { get; set; }

            public bool IsPrivate { get; set; }
        }
    }
}
