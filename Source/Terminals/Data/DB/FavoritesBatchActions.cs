using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Terminals.Data.DB.Access;
using Terminals.Data.FilePersisted;
using Terminals.Data.Sql;

namespace Terminals.Data.DB
{
    /// <summary>
    /// Does required action on group of favorites
    /// </summary>
    internal class FavoritesBatchActions : FavoriteBatchUpdates
    {
        private readonly Favorites favorites;

        private readonly EntitiesCache<DbFavorite> cache;

        private readonly DataDispatcher dispatcher;

        internal FavoritesBatchActions(Favorites favorites, EntitiesCache<DbFavorite> cache, IPersistence persistence)
            : base(persistence)
        {
            this.favorites = favorites;
            this.cache = cache;
            this.dispatcher = persistence.Dispatcher;
        }

        internal override void ApplyUserNameToFavorites(List<IFavorite> selectedFavorites, string newUserName)
        {
            var values = new ApplyValueParams(base.ApplyUserNameToFavorites,
                                          selectedFavorites, newUserName, "UserName");
            this.ApplyValue(values);
        }

        internal override void ApplyDomainNameToFavorites(List<IFavorite> selectedFavorites, string newDomainName)
        {
            var values = new ApplyValueParams(base.ApplyDomainNameToFavorites,
                                          selectedFavorites, newDomainName, "DomainName");
            this.ApplyValue(values);
        }

        internal override void SetPasswordToFavorites(List<IFavorite> selectedFavorites, string newPassword)
        {
            var values = new ApplyValueParams(base.SetPasswordToFavorites,
                                          selectedFavorites, newPassword, "Password");
            this.ApplyValue(values);
        }

        private void ApplyValue(ApplyValueParams applyParams)
        {
            try
            {
                this.TryApplyValue(applyParams);
            }
            catch (DbException exception)
            {
                string message = string.Format("Unable to apply {0} to favorites", applyParams.PropertyName);
                this.dispatcher.ReportActionError(ApplyValue, applyParams, this, exception, message);
            }
        }

        private void TryApplyValue(ApplyValueParams applyParams)
        {
            applyParams.Action(applyParams.Favorites, applyParams.ValueToApply);
            this.SaveAndReportFavoritesUpdated(applyParams.Favorites);
        }

        /// <summary>
        /// Stores details (security) of all favorites in one transaction. If any of them was already removed,
        /// nothing is stored and the favorites cache is refreshed.
        /// </summary>
        internal void SaveAndReportFavoritesUpdated(List<IFavorite> selectedFavorites)
        {
            List<DbFavorite> dbFavorites = selectedFavorites.Cast<DbFavorite>().ToList();
            if (dbFavorites.Count == 0)
                return;

            bool allUpdated;
            try
            {
                this.favorites.Access.DemandEditFavorites(dbFavorites);
                allUpdated = SaveDetails(dbFavorites);
            }
            catch (AccessDeniedException exception)
            {
                this.favorites.ReportDenied(dbFavorites, exception);
                return;
            }

            if (allUpdated)
            {
                this.cache.Update(dbFavorites);
                this.dispatcher.ReportFavoritesUpdated(selectedFavorites);
            }
            else
            {
                this.favorites.RefreshCache();
            }
        }

        private static bool SaveDetails(List<DbFavorite> dbFavorites)
        {
            using (DbSession session = dbFavorites[0].Database.OpenTransaction())
            {
                foreach (DbFavorite favorite in dbFavorites)
                {
                    if (!favorite.UpdateDetailsInDatabase(session))
                        return false;

                    // the row version was changed, keep it to not report false conflict by next update
                    favorite.LoadVersion(session);
                }

                session.Commit();
                return true;
            }
        }
    }
}
