using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Common;
using System.Drawing;
using System.Linq;
using Terminals.Connections;
using Terminals.Data.DB.Access;
using Terminals.Data.Sql;

namespace Terminals.Data.DB
{
    /// <summary>
    /// SQL persisted favorites container
    /// </summary>
    internal class Favorites : IFavorites, IEnumerable<DbFavorite>
    {
        private const string SELECT_COLUMNS =
            "SELECT [Id], [Name], [Protocol], [Port], [ServerName], [NewWindow], [DesktopShare], [Notes], {0} FROM [Favorites]";

        private const string SELECT_BY_PROTOCOLS = SELECT_COLUMNS + " WHERE [Protocol] IN @Protocols";

        private const string SELECT_BY_IDS = SELECT_COLUMNS + " WHERE [Id] IN @Ids";

        /// <summary>
        /// Lightweight query used by periodical refresh to find changed favorites.
        /// </summary>
        private const string SELECT_VERSIONS = "SELECT [Id], {0} FROM [Favorites] WHERE [Protocol] IN @Protocols";

        private const string SELECT_ACCESS_COLUMNS = ", [OwnerSid], [IsPrivate]";

        private const string SELECT_CONFLICT =
            "SELECT [Name], [Protocol], [Port], [ServerName], [Notes]{0} FROM [Favorites] WHERE [Id] = @Id";

        private const string SELECT_CONFLICT_AUDIT = ", [ModifiedAt], [ModifiedBy], [ModifiedFrom]";

        private const string SELECT_CREDENTIAL_BASES =
            @"SELECT [CredentialBaseId] FROM [Security]
              WHERE [FavoriteId] IN @Ids AND [CredentialBaseId] IS NOT NULL";

        private const string DELETE_HISTORY = "DELETE FROM [History] WHERE [FavoriteId] IN @Ids";

        private const string DELETE_MEMBERSHIP = "DELETE FROM [FavoritesInGroup] WHERE [FavoriteId] IN @Ids";

        private const string DELETE_SECURITY = "DELETE FROM [Security] WHERE [FavoriteId] IN @Ids";

        private const string DELETE_DISPLAY = "DELETE FROM [DisplayOptions] WHERE [FavoriteId] IN @Ids";

        private const string DELETE_EXECUTE = "DELETE FROM [BeforeConnectExecute] WHERE [FavoriteId] IN @Ids";

        private const string DELETE_FAVORITES = "DELETE FROM [Favorites] WHERE [Id] IN @Ids";

        // only the credentials owned by favorites, never stored credential sets
        private const string DELETE_CREDENTIAL_BASES =
            @"DELETE FROM [CredentialBase] WHERE [Id] IN @Ids
              AND [Id] NOT IN (SELECT [Id] FROM [Credentials])";

        /// <summary>
        /// Keeps the number of parameters in one command far bellow limits of all supported databases.
        /// </summary>
        private const int BATCH_SIZE = 500;

        /// <summary>
        /// Identifier and version of stored favorite
        /// </summary>
        private class RowVersion
        {
            public int Id { get; set; }

            public long? Version { get; set; }
        }

        private readonly Groups groups;

        private readonly StoredCredentials credentials;

        private readonly DataDispatcher dispatcher;

        private readonly EntitiesCache<DbFavorite> cache = new EntitiesCache<DbFavorite>();

        private List<DbFavorite> Cached
        {
            get { return this.cache.ToList(); }
        }

        private bool isLoaded;

        private readonly FavoritesBatchActions batchActions;

        private readonly ConnectionManager connectionManager;

        private readonly DbFavoriteImagesStore favoriteIcons;

        private SqlDatabase Database
        {
            get { return this.groups.Database; }
        }

        internal AccessControl Access
        {
            get { return this.groups.Access; }
        }

        internal Favorites(SqlPersistence persistence, Groups groups, StoredCredentials credentials,
            ConnectionManager connectionManager, FavoriteIcons favoriteIcons)
        {
            this.groups = groups;
            this.credentials = credentials;
            this.dispatcher = persistence.Dispatcher;
            this.connectionManager = connectionManager;
            this.favoriteIcons = new DbFavoriteImagesStore(this.dispatcher, favoriteIcons, groups.Database);
            this.batchActions = new FavoritesBatchActions(this, this.cache, persistence);
        }

        IFavorite IFavorites.this[Guid favoriteId]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(favorite => favorite.Guid == favoriteId);
            }
        }

        IFavorite IFavorites.this[string favoriteName]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(favorite =>
                            favorite.Name.Equals(favoriteName, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        public void Add(IFavorite favorite)
        {
            var favoritesToAdd = new List<IFavorite> { favorite };
            this.Add(favoritesToAdd);
        }

        public void Add(List<IFavorite> favorites)
        {
            try
            {
                this.TryAdd(favorites);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Add, favorites, this, exception,
                    "Unable to add favorite to database.");
            }
            catch (AccessDeniedException exception)
            {
                this.dispatcher.ReportAccessDenied(exception.Message);
            }
        }

        private void TryAdd(List<IFavorite> favorites)
        {
            List<DbFavorite> toAdd = favorites.Cast<DbFavorite>().ToList();
            toAdd.ForEach(this.Access.DemandAddFavorite);

            using (DbSession session = this.Database.OpenTransaction())
            {
                foreach (DbFavorite favorite in toAdd)
                {
                    favorite.InsertToDatabase(session);
                    this.favoriteIcons.UpdateImageInDatabase(favorite, session);
                    favorite.LoadVersion(session);
                }

                session.Commit();
            }

            this.Access.Invalidate();
            this.cache.Add(toAdd);
            this.dispatcher.ReportFavoritesAdded(favorites);
        }

        public void Update(IFavorite favorite)
        {
            try
            {
                this.TryUpdateFavorite(favorite);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Update, favorite, this, exception,
                    "Unable to update favorite in database");
            }
            catch (AccessDeniedException exception)
            {
                this.ReportDenied(new List<DbFavorite> { favorite as DbFavorite }, exception);
            }
        }

        /// <summary>
        /// Informs the user and replaces not saved changes of the favorites by their stored state.
        /// </summary>
        internal void ReportDenied(List<DbFavorite> notSaved, AccessDeniedException exception)
        {
            this.dispatcher.ReportAccessDenied(exception.Message);
            this.Access.Invalidate();
            foreach (DbFavorite favorite in notSaved)
            {
                favorite.Version = null; // forces reload
                favorite.ReleaseLoadedDetails();
            }

            this.groups.RefreshCache();
            this.RefreshCache();
        }

        private void TryUpdateFavorite(IFavorite favorite)
        {
            var toUpdate = favorite as DbFavorite;
            this.UpdateResolvingConflict(toUpdate, overwrite =>
            {
                bool updated = this.UpdateInDatabase(toUpdate, overwrite);
                this.ReportFavoriteUpdate(toUpdate, updated);
            });
        }

        /// <summary>
        /// Runs the update checking the version of the favorite. If someone else changed the favorite in the meantime,
        /// the update is rolled back and the dispatcher asks, which change should win.
        /// </summary>
        /// <param name="toUpdate">The favorite with my changes</param>
        /// <param name="update">Runs the update, parameter is true to overwrite without check of the version.</param>
        private void UpdateResolvingConflict(DbFavorite toUpdate, Action<bool> update)
        {
            try
            {
                update(false);
            }
            catch (ConcurrentUpdateException)
            {
                // transaction is already rolled back, don't hold any lock while the user decides
                FavoriteUpdateConflict conflict = this.LoadConflict(toUpdate);
                if (conflict == null || this.dispatcher.ResolveUpdateConflict(conflict) == UpdateConflictResolution.Overwrite)
                    update(true); // if already deleted, the update reports it
                else
                    this.RefreshCache(); // replaces my changed instance by the stored one
            }
        }

        private FavoriteUpdateConflict LoadConflict(DbFavorite favorite)
        {
            using (DbSession session = this.Database.Open())
            {
                string audit = this.Database.SupportsAudit ? SELECT_CONFLICT_AUDIT : string.Empty;
                var conflict = session.QueryFirstOrDefault<FavoriteUpdateConflict>(string.Format(SELECT_CONFLICT, audit),
                    new { favorite.Id });

                if (conflict == null)
                    return null;

                conflict.Favorite = favorite;
                if (conflict.ModifiedAt.HasValue)
                    conflict.ModifiedAt = DateTime.SpecifyKind(conflict.ModifiedAt.Value, DateTimeKind.Utc);

                return conflict;
            }
        }

        private bool UpdateInDatabase(DbFavorite toUpdate, bool overwrite)
        {
            // passwords of the favorite becoming private or shared are stored again, so they have to be loaded
            if (this.Access.DemandEditFavorite(toUpdate))
            {
                toUpdate.Details.Load();
                toUpdate.Details.LoadProtocolProperties();
            }

            using (DbSession session = this.Database.OpenTransaction())
            {
                if (!toUpdate.UpdateInDatabase(session, !overwrite))
                    return false;

                this.favoriteIcons.UpdateImageInDatabase(toUpdate, session);
                toUpdate.LoadVersion(session);
                session.Commit();
                return true;
            }
        }

        private void ReportFavoriteUpdate(DbFavorite toUpdate, bool updated)
        {
            if (updated)
            {
                this.cache.Update(toUpdate);
                this.dispatcher.ReportFavoriteUpdated(toUpdate);
            }
            else // item already removed by someone else
            {
                this.cache.Delete(toUpdate);
                this.dispatcher.ReportFavoriteDeleted(toUpdate);
            }
        }

        public void UpdateFavorite(IFavorite favorite, List<IGroup> newGroups)
        {
            try
            {
                this.UpdateResolvingConflict(favorite as DbFavorite, overwrite =>
                {
                    using (DbSession unitOfWork = this.Database.OpenUnitOfWork())
                    {
                        // do it in one transaction, because here we do more things at once
                        this.TryUpdateFavorite(favorite, newGroups, overwrite);
                        unitOfWork.Commit();
                    }
                });
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(UpdateFavorite, favorite, newGroups, this, exception,
                    "Unable to update favorite and its groups in database.");
            }
            catch (AccessDeniedException exception)
            {
                this.ReportDenied(new List<DbFavorite> { favorite as DbFavorite }, exception);
            }
        }

        private void TryUpdateFavorite(IFavorite favorite, List<IGroup> newGroups, bool overwrite)
        {
            // update the favorite first, to find the concurrent change before the groups are changed
            var toUpdate = favorite as DbFavorite;
            bool updated = this.UpdateInDatabase(toUpdate, overwrite);

            if (updated)
            {
                // commit newly created groups first, otherwise we cant add into them
                List<IGroup> addedGroups = this.groups.AddToDatabase(newGroups);
                UpdateGroupsMembership(favorite, newGroups);
                this.dispatcher.ReportGroupsAdded(addedGroups);
            }

            this.ReportFavoriteUpdate(toUpdate, updated);
        }

        private void UpdateGroupsMembership(IFavorite favorite, List<IGroup> newGroups)
        {
            List<IGroup> redundantGroups = ListsHelper.GetMissingSourcesInTarget(favorite.Groups, newGroups);
            List<IGroup> missingGroups = ListsHelper.GetMissingSourcesInTarget(newGroups, favorite.Groups);
            Data.Favorites.AddIntoMissingGroups(this.groups, favorite, missingGroups);
            Data.Groups.RemoveFavoritesFromGroups(new List<IFavorite> { favorite }, redundantGroups);
        }

        public void Delete(IFavorite favorite)
        {
            var favoritesToDelete = new List<IFavorite> { favorite };
            Delete(favoritesToDelete);
        }

        public void Delete(List<IFavorite> favorites)
        {
            try
            {
                this.TryDelete(favorites);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Delete, favorites, this, exception,
                                                  "Unable to delete favorites from database");
            }
            catch (AccessDeniedException exception)
            {
                this.dispatcher.ReportAccessDenied(exception.Message);
            }
        }

        private void TryDelete(List<IFavorite> favorites)
        {
            List<DbFavorite> favoritesToDelete = favorites.Cast<DbFavorite>().ToList();
            this.Access.DemandEditFavorites(favoritesToDelete);
            List<int> ids = favoritesToDelete.Select(favorite => favorite.Id).ToList();

            // favorites already removed by someone else are removed only from the cache
            using (DbSession session = this.Database.OpenTransaction())
            {
                for (int index = 0; index < ids.Count; index += BATCH_SIZE)
                {
                    List<int> batch = ids.Skip(index).Take(BATCH_SIZE).ToList();
                    DeleteFromDatabase(session, batch);
                }

                session.Commit();
            }

            this.Access.Invalidate();
            this.groups.RefreshCache();
            this.FinishRemove(favorites, favoritesToDelete);
        }

        private static void DeleteFromDatabase(DbSession session, List<int> ids)
        {
            var parameters = new { Ids = ids };
            List<int> credentialBases = session.Query<int>(SELECT_CREDENTIAL_BASES, parameters);
            session.Execute(DELETE_HISTORY, parameters);
            session.Execute(DELETE_MEMBERSHIP, parameters);
            session.Execute(DELETE_SECURITY, parameters);
            session.Execute(DELETE_DISPLAY, parameters);
            session.Execute(DELETE_EXECUTE, parameters);
            session.Execute(DELETE_FAVORITES, parameters);

            if (credentialBases.Count > 0)
                session.Execute(DELETE_CREDENTIAL_BASES, new { Ids = credentialBases });
        }

        private void FinishRemove(List<IFavorite> favorites, List<DbFavorite> favoritesToDelete)
        {
            this.cache.Delete(favoritesToDelete);
            this.dispatcher.ReportFavoritesDeleted(favorites);
        }

        public SortableList<IFavorite> ToListOrderedByDefaultSorting()
        {
            return Data.Favorites.OrderByDefaultSorting(this);
        }

        public void ApplyCredentialsToAllFavorites(List<IFavorite> selectedFavorites, ICredentialSet credential)
        {
            try
            {
                this.TryApplyCredentials(selectedFavorites, credential);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(ApplyCredentialsToAllFavorites, selectedFavorites, credential,
                     this, exception, "Unable to set credentials on favorites.");
            }
        }

        private void TryApplyCredentials(List<IFavorite> selectedFavorites, ICredentialSet credential)
        {
            Data.Favorites.ApplyCredentialsToFavorites(selectedFavorites, credential);
            this.batchActions.SaveAndReportFavoritesUpdated(selectedFavorites);
        }

        public void SetPasswordToAllFavorites(List<IFavorite> selectedFavorites, string newPassword)
        {
            this.batchActions.SetPasswordToFavorites(selectedFavorites, newPassword);
        }

        public void ApplyDomainNameToAllFavorites(List<IFavorite> selectedFavorites, string newDomainName)
        {
            this.batchActions.ApplyDomainNameToFavorites(selectedFavorites, newDomainName);
        }

        public void ApplyUserNameToAllFavorites(List<IFavorite> selectedFavorites, string newUserName)
        {
            this.batchActions.ApplyUserNameToFavorites(selectedFavorites, newUserName);
        }

        public void UpdateFavoriteIcon(IFavorite favorite, string imageFilePath)
        {
            var toUpdate = favorite as DbFavorite;
            if (toUpdate == null)
                return;

            this.favoriteIcons.AssingNewIcon(toUpdate, imageFilePath);
        }

        public Image LoadFavoriteIcon(IFavorite favorite)
        {
            var toUpdate = favorite as DbFavorite;
            this.favoriteIcons.LoadImageFromDatabase(toUpdate);
            return toUpdate.ToolBarIconImage;
        }

        private void EnsureCache()
        {
            if (isLoaded)
                return;

            List<DbFavorite> loaded = LoadFromDatabase();
            this.cache.Add(loaded);
            this.isLoaded = true;
        }

        /// <summary>
        /// Synchronizes the cache with database. Only identifiers and versions of all favorites are loaded,
        /// the complete rows only for new and changed favorites. Not changed favorites keep their loaded details.
        /// </summary>
        internal void RefreshCache()
        {
            List<RowVersion> stored = this.LoadVersions();
            if (stored == null)
                return; // database not available, already reported

            Dictionary<int, DbFavorite> cached = this.Cached.ToDictionary(favorite => favorite.Id);
            var storedIds = new HashSet<int>(stored.Select(row => row.Id));
            List<DbFavorite> redundant = cached.Values.Where(favorite => !storedIds.Contains(favorite.Id)).ToList();
            List<int> changedIds = stored.Where(row => IsNewOrChanged(row, cached))
                .Select(row => row.Id)
                .ToList();

            List<DbFavorite> loaded = this.LoadFromDatabase(changedIds);
            List<DbFavorite> missing = loaded.Where(favorite => !cached.ContainsKey(favorite.Id)).ToList();
            List<DbFavorite> toUpdate = loaded.Where(favorite => cached.ContainsKey(favorite.Id)).ToList();

            this.cache.Add(missing);
            this.cache.Delete(redundant);
            this.cache.Update(toUpdate);

            var missingToReport = missing.Cast<IFavorite>().ToList();
            var redundantToReport = redundant.Cast<IFavorite>().ToList();
            var updatedToReport = toUpdate.Cast<IFavorite>().ToList();

            this.dispatcher.ReportFavoritesAdded(missingToReport);
            this.dispatcher.ReportFavoritesDeleted(redundantToReport);
            this.dispatcher.ReportFavoritesUpdated(updatedToReport);
        }

        private static bool IsNewOrChanged(RowVersion stored, Dictionary<int, DbFavorite> cached)
        {
            DbFavorite favorite;
            if (!cached.TryGetValue(stored.Id, out favorite))
                return true;

            return !favorite.Version.HasValue || !stored.Version.HasValue || favorite.Version.Value != stored.Version.Value;
        }

        private List<RowVersion> LoadVersions()
        {
            try
            {
                string[] knownProtocols = this.connectionManager.GetAvailableProtocols();
                using (DbSession session = this.Database.Open())
                {
                    string sql = string.Format(SELECT_VERSIONS, session.Dialect.SelectRowVersion("Version"));
                    List<RowVersion> versions = session.Query<RowVersion>(sql, new { Protocols = knownProtocols });
                    // favorites, which became hidden, are removed from the cache, visible again are loaded
                    return versions.Where(row => this.Access.CanReadFavorite(row.Id)).ToList();
                }
            }
            catch (DbException exception)
            {
                return this.dispatcher.ReportFunctionError(this.LoadVersions, this, exception,
                    "Unable to load favorites from database.");
            }
        }

        private List<DbFavorite> LoadFromDatabase(List<int> ids)
        {
            try
            {
                return this.TryLoadFromDatabase(ids);
            }
            catch (DbException exception)
            {
                return this.dispatcher.ReportFunctionError(this.LoadFromDatabase, ids, this, exception,
                    "Unable to load favorites from database.");
            }
        }

        private List<DbFavorite> TryLoadFromDatabase(List<int> ids)
        {
            var loaded = new List<DbFavorite>();
            if (ids.Count == 0)
                return loaded;

            using (DbSession session = this.Database.Open())
            {
                string sql = string.Format(SELECT_BY_IDS, this.SelectedColumns(session));
                for (int index = 0; index < ids.Count; index += BATCH_SIZE)
                {
                    List<int> batch = ids.Skip(index).Take(BATCH_SIZE).ToList();
                    loaded.AddRange(session.Query<DbFavorite>(sql, new { Ids = batch }));
                }
            }

            loaded.ForEach(this.PrepareFavorite);
            return loaded;
        }

        private List<DbFavorite> LoadFromDatabase()
        {
            try
            {
                return this.TryLoadFromDatabase();
            }
            catch (DbException exception)
            {
                return this.dispatcher.ReportFunctionError(LoadFromDatabase, this, exception,
                    "Unable to load favorites from database.");
            }
        }

        private List<DbFavorite> TryLoadFromDatabase()
        {
            string[] knownProtocols = this.connectionManager.GetAvailableProtocols();

            using (DbSession session = this.Database.Open())
            {
                List<DbFavorite> favorites = session.Query<DbFavorite>(string.Format(SELECT_BY_PROTOCOLS, this.SelectedColumns(session)),
                    new { Protocols = knownProtocols });
                favorites = favorites.Where(favorite => this.Access.CanReadFavorite(favorite.Id)).ToList();
                favorites.ForEach(this.PrepareFavorite);
                return favorites;
            }
        }

        private string SelectedColumns(DbSession session)
        {
            string version = session.Dialect.SelectRowVersion("Version");
            return this.Access.Enabled ? version + SELECT_ACCESS_COLUMNS : version;
        }

        private void PrepareFavorite(DbFavorite favorite)
        {
            favorite.AssignStores(this.groups, this.credentials, this.dispatcher);
            // not real change, but synchronizing loaded properties to empty state, before details are loaded from DB.
            var correctOptions = this.connectionManager.UpdateProtocolPropertiesByProtocol(favorite.Protocol, new EmptyOptions());
            favorite.AssignProtocol(favorite.Protocol, correctOptions);
        }

        #region IEnumerable members

        IEnumerator<IFavorite> IEnumerable<IFavorite>.GetEnumerator()
        {
            return GetEnumerator();
        }

        public IEnumerator<DbFavorite> GetEnumerator()
        {
            this.EnsureCache();
            return this.cache.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        #endregion

        public override string ToString()
        {
            return string.Format("Favorites:Cached={0}", this.cache.Count());
        }
    }
}
