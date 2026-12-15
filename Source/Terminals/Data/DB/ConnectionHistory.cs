using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Terminals.Data.History;
using Terminals.Data.Sql;
using Terminals.History;
using Terminals.Network;

namespace Terminals.Data.DB
{
    /// <summary>
    /// SQl implementation of connections history.
    /// This doesn't cache the history table in entity framework, because of performance.
    /// </summary>
    internal class ConnectionHistory : IConnectionHistory
    {
        private const string SELECT_FAVORITES_BY_DATE =
            "SELECT DISTINCT [FavoriteId] FROM [History] WHERE @From < [Date] AND [Date] < @To";

        private const string COUNT_IN_SECOND =
            @"SELECT COUNT(*) FROM [History] WHERE [FavoriteId] = @FavoriteId AND [UserSid] = @UserSid
              AND [Date] >= @SecondStart AND [Date] < @SecondEnd";

        private const string INSERT =
            "INSERT INTO [History] ([FavoriteId], [Date], [UserSid]) VALUES (@FavoriteId, @Date, @UserSid)";

        private const string INSERT_WITH_AUDIT =
            @"INSERT INTO [History] ([FavoriteId], [Date], [UserSid], [UserName], [MachineName])
              VALUES (@FavoriteId, @Date, @UserSid, @UserName, @MachineName)";

        private const string DELETE_ALL = "DELETE FROM [History]";

        private readonly SqlDatabase database;

        /// <summary>
        /// Access the cached items, instead of retrieving them from database
        /// </summary>
        private readonly Favorites favorites;

        private DataDispatcher dispatcher;

        /// <summary>
        /// Cache older items than today only, because the history cant change.
        /// The reason is to don't reload these items from database.
        /// </summary>
        private readonly Dictionary<string, SortableList<IFavorite>> cache =
            new Dictionary<string, SortableList<IFavorite>>();

        public event HistoryRecorded HistoryRecorded;

        public event Action HistoryClear;

        internal ConnectionHistory(Favorites favorites, DataDispatcher dispatcher, SqlDatabase database)
        {
            this.favorites = favorites;
            this.dispatcher = dispatcher;
            this.database = database;
        }

        public SortableList<IFavorite> GetDateItems(string historyDateKey)
        {
            // cache older groups only
            if (historyDateKey == HistoryIntervals.TODAY)
                return this.LoadFromDatabaseByDate(historyDateKey);

            return this.LoadFromCache(historyDateKey);
        }

        private SortableList<IFavorite> LoadFromCache(string historyDateKey)
        {
            if (!this.cache.ContainsKey(historyDateKey))
            {
                SortableList<IFavorite> loaded = this.LoadFromDatabaseByDate(historyDateKey);
                this.cache.Add(historyDateKey, loaded);
            }

            return this.cache[historyDateKey];
        }

        private SortableList<IFavorite> LoadFromDatabaseByDate(string historyDateKey)
        {
            try
            {
                return this.TryLodFromDatabase(historyDateKey);
            }
            catch (DbException exception)
            {
                return this.dispatcher.ReportFunctionError(this.LoadFromDatabaseByDate, historyDateKey, this,
                     exception, "Unable to load history part form database.\r\nDatabase connection lost.");
            }
        }

        private SortableList<IFavorite> TryLodFromDatabase(string historyDateKey)
        {
            using (DbSession session = this.database.Open())
            {
                HistoryInterval interval = HistoryIntervals.GetIntervalByName(historyDateKey);
                // store holds dates in UTC
                List<int> favoriteIds = session.Query<int>(SELECT_FAVORITES_BY_DATE,
                    new { interval.From, interval.To });
                IEnumerable<DbFavorite> intervalFavorites =
                    this.favorites.Cast<DbFavorite>().Where(favorite => favoriteIds.Contains(favorite.Id));
                return Data.Favorites.OrderByDefaultSorting(intervalFavorites);
            }
        }

        public void RecordHistoryItem(IFavorite favorite)
        {
            var historyTarget = favorite as DbFavorite;
            if (historyTarget == null)
                return;

            // here we don't cache today's items, we always load the current state from database
            AddToDatabase(historyTarget);
        }

        private void AddToDatabase(DbFavorite historyTarget)
        {
            try
            {
                TryAddToDatabase(historyTarget);
                // don't report, if it wasn't successfully added
                this.FireOnHistoryRecorded(historyTarget);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(AddToDatabase, historyTarget, this, exception,
                         "Unable to save connection history.\r\nDatabase connection lost.");
            }
        }

        private void TryAddToDatabase(DbFavorite historyTarget)
        {
            using (DbSession session = this.database.OpenTransaction())
            {
                string userSid = WindowsUserIdentifiers.GetCurrentUserSid();
                // store holds dates in UTC
                DateTime date = Moment.Now;
                // the same favorite connected by the same user in the same second is recorded only once
                DateTime secondStart = date.AddTicks(-(date.Ticks % TimeSpan.TicksPerSecond));
                var parameters = new
                {
                    FavoriteId = historyTarget.Id,
                    Date = date,
                    UserSid = userSid,
                    SecondStart = secondStart,
                    SecondEnd = secondStart.AddSeconds(1),
                    AuditInfo.UserName,
                    AuditInfo.MachineName
                };

                int recorded = session.ExecuteScalar<int>(COUNT_IN_SECOND, parameters);
                if (recorded == 0)
                    session.Execute(this.database.SupportsAudit ? INSERT_WITH_AUDIT : INSERT, parameters);

                session.Commit();
            }
        }

        private void FireOnHistoryRecorded(IFavorite favorite)
        {
            if (this.HistoryRecorded != null)
            {
                var args = new HistoryRecordedEventArgs(favorite);
                this.HistoryRecorded(args);
            }
        }

        public void Clear()
        {
            try
            {
                TryClearHistory();
                if (HistoryClear != null)
                    HistoryClear();
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(this.Clear, this, exception,
                         "Unable to clear history.\r\nDatabase connection lost.");
            }
        }

        private void TryClearHistory()
        {
            using (DbSession session = this.database.Open())
            {
                session.Execute(DELETE_ALL);
            }
        }

        public override string ToString()
        {
            return string.Format("ConnectionHistory:Cached={0}", this.cache.Count());
        }
    }
}
