using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    /// <summary>
    /// Shared tests of database persistence used by more clients at once: optimistic locking with resolution
    /// of the conflict, incremental refresh of the cache and audit of changes.
    /// "Writer" and "other" are two clients connected to the same database.
    /// </summary>
    public abstract class DatabaseConcurrencyContractTests : PersistenceContractTests
    {
        private const string MINE = "mine.server.local";

        private const string THEIRS = "theirs.server.local";

        private FavoriteUpdateConflict conflict;

        private int conflictsCount;

        private SqlDatabase Database
        {
            get { return ((SqlPersistence)this.Writer).Database; }
        }

        [TestMethod]
        public void ChangedBySomeoneElse_UpdateDiscarding_KeepsTheirChanges()
        {
            IFavorite mine = this.PrepareConflict(UpdateConflictResolution.Discard);

            this.Writer.Favorites.Update(mine);

            Assert.IsNotNull(this.conflict, "Update of favorite changed by someone else has to report the conflict.");
            Assert.AreEqual(THEIRS, this.conflict.ServerName, "Conflict has to contain the stored values.");
            Assert.AreEqual(THEIRS, this.LoadStoredServerName(), "Discarded changes cant be saved.");
            Assert.AreEqual(THEIRS, this.Writer.Favorites[FAVORITE_NAME].ServerName, "Discard has to load the stored favorite.");
        }

        [TestMethod]
        public void ChangedBySomeoneElse_UpdateOverwriting_SavesMyChanges()
        {
            IFavorite mine = this.PrepareConflict(UpdateConflictResolution.Overwrite);

            this.Writer.Favorites.Update(mine);

            Assert.AreEqual(1, this.conflictsCount, "Conflict has to be reported once.");
            Assert.AreEqual(MINE, this.LoadStoredServerName(), "Overwrite has to save my changes.");
        }

        [TestMethod]
        public void ChangedBySomeoneElse_Update_ReportsWhoChangedIt()
        {
            IFavorite mine = this.PrepareConflict(UpdateConflictResolution.Discard);

            this.Writer.Favorites.Update(mine);

            Assert.AreEqual(AuditInfo.UserName, this.conflict.ModifiedBy);
            Assert.AreEqual(AuditInfo.MachineName, this.conflict.ModifiedFrom);
            Assert.IsTrue(this.conflict.ModifiedAt.HasValue, "Time of the last change has to be known.");
        }

        [TestMethod]
        public void ChangedBySomeoneElse_UpdateFavoriteDiscarding_DoesntChangeGroups()
        {
            IFavorite mine = this.PrepareConflict(UpdateConflictResolution.Discard);
            IGroup newGroup = this.Writer.Factory.CreateGroup("ConflictGroup");

            this.Writer.Favorites.UpdateFavorite(mine, new List<IGroup> { newGroup });

            IPersistence checkClient = this.Reload();
            Assert.IsNull(checkClient.Groups["ConflictGroup"], "Groups of discarded update cant be saved.");
            Assert.AreEqual(THEIRS, checkClient.Favorites[FAVORITE_NAME].ServerName);
        }

        [TestMethod]
        public void ChangedBySomeoneElse_UpdateWithoutHandler_LastUpdateWins()
        {
            IFavorite mine = this.AddFavorite();
            this.UpdateByOtherClient(favorite => favorite.ServerName = THEIRS);
            mine.ServerName = MINE;

            this.Writer.Favorites.Update(mine);

            Assert.AreEqual(MINE, this.LoadStoredServerName());
        }

        [TestMethod]
        public void RepeatedUpdates_Update_DoesntReportConflict()
        {
            IFavorite mine = this.AddFavorite();
            this.HandleConflicts(UpdateConflictResolution.Discard);

            mine.ServerName = THEIRS;
            this.Writer.Favorites.Update(mine);
            mine.ServerName = MINE;
            this.Writer.Favorites.UpdateFavorite(mine, new List<IGroup>());
            mine.ServerName = THEIRS;
            this.Writer.Favorites.Update(mine);

            Assert.AreEqual(0, this.conflictsCount, "Own changes cant be reported as conflict.");
            Assert.AreEqual(THEIRS, this.LoadStoredServerName());
        }

        [TestMethod]
        public void BatchChangeOfDetails_Update_DoesntReportConflict()
        {
            IFavorite mine = this.AddFavorite();
            this.HandleConflicts(UpdateConflictResolution.Discard);
            this.Writer.Favorites.ApplyUserNameToAllFavorites(new List<IFavorite> { mine }, VALIDATION_VALUE);

            mine.ServerName = MINE;
            this.Writer.Favorites.Update(mine);

            Assert.AreEqual(0, this.conflictsCount, "Own batch change cant be reported as conflict.");
            Assert.AreEqual(MINE, this.LoadStoredServerName());
        }

        [TestMethod]
        public void BatchChangeOfDetailsBySomeoneElse_Update_ReportsConflict()
        {
            IFavorite mine = this.AddFavorite();
            this.HandleConflicts(UpdateConflictResolution.Discard);
            IPersistence other = this.Reload();
            IFavorite theirs = other.Favorites[FAVORITE_NAME];
            other.Favorites.ApplyUserNameToAllFavorites(new List<IFavorite> { theirs }, VALIDATION_VALUE);

            mine.ServerName = MINE;
            this.Writer.Favorites.Update(mine);

            Assert.AreEqual(1, this.conflictsCount, "Change of details has to change version of the favorite.");
        }

        [TestMethod]
        public void ChangedBySomeoneElse_RefreshCache_ReplacesOnlyChangedFavorite()
        {
            IFavorite mine = this.AddFavorite();
            IFavorite notChanged = this.AddFavorite("NotChanged");
            // load the details, they have to survive the refresh
            Assert.IsNotNull(notChanged.Security);
            this.UpdateByOtherClient(favorite => favorite.ServerName = THEIRS);

            var favorites = (Terminals.Data.DB.Favorites)this.Writer.Favorites;
            favorites.RefreshCache();

            IFavorite refreshed = this.Writer.Favorites[FAVORITE_NAME];
            Assert.AreEqual(THEIRS, refreshed.ServerName, "Changed favorite has to be refreshed.");
            Assert.AreNotSame(mine, refreshed, "Changed favorite has to be loaded again.");
            var cachedNotChanged = (DbFavorite)this.Writer.Favorites["NotChanged"];
            Assert.AreSame(notChanged, cachedNotChanged, "Not changed favorite has to stay in cache.");
            Assert.IsTrue(cachedNotChanged.Details.Loaded, "Details of not changed favorite cant be released.");
        }

        [TestMethod]
        public void DeletedBySomeoneElse_RefreshCache_RemovesFavorite()
        {
            this.AddFavorite();
            this.AddFavorite("NotChanged");
            IPersistence other = this.Reload();
            other.Favorites.Delete(other.Favorites[FAVORITE_NAME]);

            var favorites = (Terminals.Data.DB.Favorites)this.Writer.Favorites;
            favorites.RefreshCache();

            Assert.IsNull(this.Writer.Favorites[FAVORITE_NAME], "Deleted favorite has to be removed from cache.");
            Assert.IsNotNull(this.Writer.Favorites["NotChanged"]);
        }

        [TestMethod]
        public void AddFavorite_StoresAuditOfTheChange()
        {
            this.AddFavorite();

            using (DbSession session = this.Database.Open())
            {
                var stored = session.QueryFirstOrDefault<FavoriteUpdateConflict>(
                    "SELECT [ModifiedBy], [ModifiedFrom], [ModifiedAt] FROM [Favorites] WHERE [Name] = @Name",
                    new { Name = FAVORITE_NAME });
                Assert.AreEqual(AuditInfo.UserName, stored.ModifiedBy);
                Assert.AreEqual(AuditInfo.MachineName, stored.ModifiedFrom);
                Assert.IsTrue(stored.ModifiedAt.HasValue);
            }
        }

        [TestMethod]
        public void RecordHistoryItem_StoresUserAndWorkstation()
        {
            IFavorite favorite = this.AddFavorite();

            this.Writer.ConnectionHistory.RecordHistoryItem(favorite);

            using (DbSession session = this.Database.Open())
            {
                var stored = session.QueryFirstOrDefault<HistoryAudit>("SELECT [UserName], [MachineName] FROM [History]");
                Assert.AreEqual(AuditInfo.UserName, stored.UserName);
                Assert.AreEqual(AuditInfo.MachineName, stored.MachineName);
            }
        }

        private IFavorite PrepareConflict(UpdateConflictResolution resolution)
        {
            IFavorite mine = this.AddFavorite();
            this.UpdateByOtherClient(favorite => favorite.ServerName = THEIRS);
            this.HandleConflicts(resolution);
            mine.ServerName = MINE;
            return mine;
        }

        private void UpdateByOtherClient(System.Action<IFavorite> change)
        {
            IPersistence other = this.Reload();
            IFavorite theirs = other.Favorites[FAVORITE_NAME];
            change(theirs);
            other.Favorites.Update(theirs);
        }

        private void HandleConflicts(UpdateConflictResolution resolution)
        {
            this.Writer.Dispatcher.UpdateConflict += (sender, args) =>
            {
                this.conflict = args;
                this.conflictsCount++;
                args.Resolution = resolution;
            };
        }

        private string LoadStoredServerName()
        {
            return this.Reload().Favorites[FAVORITE_NAME].ServerName;
        }

        private class HistoryAudit
        {
            public string UserName { get; set; }

            public string MachineName { get; set; }
        }
    }
}
