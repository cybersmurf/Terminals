using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Common;
using System.Drawing;
using System.Linq;
using Terminals.Connections;
using Terminals.Data.Sql;

namespace Terminals.Data.DB
{
    /// <summary>
    /// SQL persisted favorites container
    /// </summary>
    internal class Favorites : IFavorites, IEnumerable<DbFavorite>
    {
        private const string SELECT_BY_PROTOCOLS =
            @"SELECT [Id], [Name], [Protocol], [Port], [ServerName], [NewWindow], [DesktopShare], [Notes], {0}
              FROM [Favorites] WHERE [Protocol] IN @Protocols";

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
        private const int DELETE_BATCH_SIZE = 500;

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
        }

        private void TryAdd(List<IFavorite> favorites)
        {
            List<DbFavorite> toAdd = favorites.Cast<DbFavorite>().ToList();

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
        }

        private void TryUpdateFavorite(IFavorite favorite)
        {
            var toUpdate = favorite as DbFavorite;
            bool updated = this.UpdateInDatabase(toUpdate);
            this.ReportFavoriteUpdate(toUpdate, updated);
        }

        private bool UpdateInDatabase(DbFavorite toUpdate)
        {
            using (DbSession session = this.Database.OpenTransaction())
            {
                if (!toUpdate.UpdateInDatabase(session))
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
                using (DbSession unitOfWork = this.Database.OpenUnitOfWork())
                {
                    // do it in one transaction, because here we do more things at once
                    this.TryUpdateFavorite(favorite, newGroups);
                    unitOfWork.Commit();
                }
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(UpdateFavorite, favorite, newGroups, this, exception,
                    "Unable to update favorite and its groups in database.");
            }
        }

        private void TryUpdateFavorite(IFavorite favorite, List<IGroup> newGroups)
        {
            // commit newly created groups first, otherwise we cant add into them
            List<IGroup> addedGroups = this.groups.AddToDatabase(newGroups);
            UpdateGroupsMembership(favorite, newGroups);
            this.dispatcher.ReportGroupsAdded(addedGroups);

            var toUpdate = favorite as DbFavorite;
            bool updated = this.UpdateInDatabase(toUpdate);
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
        }

        private void TryDelete(List<IFavorite> favorites)
        {
            List<DbFavorite> favoritesToDelete = favorites.Cast<DbFavorite>().ToList();
            List<int> ids = favoritesToDelete.Select(favorite => favorite.Id).ToList();

            // favorites already removed by someone else are removed only from the cache
            using (DbSession session = this.Database.OpenTransaction())
            {
                for (int index = 0; index < ids.Count; index += DELETE_BATCH_SIZE)
                {
                    List<int> batch = ids.Skip(index).Take(DELETE_BATCH_SIZE).ToList();
                    DeleteFromDatabase(session, batch);
                }

                session.Commit();
            }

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

        internal void RefreshCache()
        {
            List<DbFavorite> newlyLoaded = LoadFromDatabase();
            List<DbFavorite> oldFavorites = this.Cached;

            List<DbFavorite> missing = ListsHelper.GetMissingSourcesInTarget(newlyLoaded, oldFavorites, new ByIdComparer<DbFavorite>());
            List<DbFavorite> redundant = ListsHelper.GetMissingSourcesInTarget(oldFavorites, newlyLoaded, new ByIdComparer<DbFavorite>());
            List<DbFavorite> toUpdate = newlyLoaded.Intersect(oldFavorites, new ChangedVersionComparer()).ToList();

            this.cache.Add(missing);
            this.cache.Delete(redundant);
            this.cache.Update(toUpdate);
            this.RefreshCachedItems();

            var missingToReport = missing.Cast<IFavorite>().ToList();
            var redundantToReport = redundant.Cast<IFavorite>().ToList();
            var updatedToReport = toUpdate.Cast<IFavorite>().ToList();

            this.dispatcher.ReportFavoritesAdded(missingToReport);
            this.dispatcher.ReportFavoritesDeleted(redundantToReport);
            this.dispatcher.ReportFavoritesUpdated(updatedToReport);
        }

        private void RefreshCachedItems()
        {
            foreach (DbFavorite favorite in this.cache)
            {
                favorite.ReleaseLoadedDetails();
            }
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
                List<DbFavorite> favorites = session.Query<DbFavorite>(string.Format(SELECT_BY_PROTOCOLS, session.Dialect.SelectRowVersion("Version")),
                    new { Protocols = knownProtocols });
                favorites.ForEach(this.PrepareFavorite);
                return favorites;
            }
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
