using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals;
using Terminals.Data;
using Tests.FilePersisted;

namespace Tests.Persistence
{
    /// <summary>
    /// Shared contract of connection history storage.
    /// May fail, when executed around midnight.
    /// </summary>
    public abstract class HistoryContractTests : PersistenceContractTests
    {
        [TestMethod]
        public void RecordHistoryItem_NewInstanceLoadsTodaysFavorite()
        {
            IFavorite favorite = this.AddFavoriteWithHistory();

            SortableList<IFavorite> todays = this.LoadTodaysHistory();

            Assert.AreEqual(1, todays.Count, "History item wasn't persisted.");
            Assert.AreEqual(favorite.Id, todays.Single().Id, "Wrong favorite was persisted in history.");
        }

        [TestMethod]
        public void Clear_NewInstanceLoadsNoHistory()
        {
            this.AddFavoriteWithHistory();

            this.Writer.ConnectionHistory.Clear();

            Assert.AreEqual(0, this.LoadTodaysHistory().Count, "History wasn't cleared.");
        }

        [TestMethod]
        public void DeleteFavorite_NewInstanceLoadsNoHistory()
        {
            IFavorite favorite = this.AddFavoriteWithHistory();

            this.Writer.Favorites.Delete(favorite);

            Assert.AreEqual(0, this.LoadTodaysHistory().Count, "History of deleted favorite remains.");
        }

        private IFavorite AddFavoriteWithHistory()
        {
            InjectionDateTime.SetTestDateTime();
            IFavorite favorite = this.AddFavorite();
            this.Writer.ConnectionHistory.RecordHistoryItem(favorite);
            return favorite;
        }

        private SortableList<IFavorite> LoadTodaysHistory()
        {
            return this.Reload().ConnectionHistory.GetDateItems(HistoryIntervals.TODAY);
        }
    }
}
