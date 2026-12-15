using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;

namespace Tests.Persistence
{
    /// <summary>
    /// Shared contract of groups storage.
    /// </summary>
    public abstract class GroupsContractTests : PersistenceContractTests
    {
        private const string GROUP_NAME = "ContractGroup";

        private const string PARENT_NAME = "ContractParent";

        [TestMethod]
        public void AddFavoriteToGroup_NewInstanceLoadsMembership()
        {
            IFavorite favorite = this.AddFavoriteInNewGroup();

            IPersistence reloaded = this.Reload();
            IGroup loadedGroup = reloaded.Groups[GROUP_NAME];
            IFavorite loadedFavorite = reloaded.Favorites[favorite.Id];

            Assert.IsNotNull(loadedGroup, "Group wasn't persisted.");
            Assert.AreEqual(1, loadedGroup.Favorites.Count, "Group membership wasn't persisted.");
            Assert.AreEqual(GROUP_NAME, loadedFavorite.Groups.Single().Name, "Favorite groups weren't persisted.");
        }

        [TestMethod]
        public void UpdateName_NewInstanceLoadsRenamedGroup()
        {
            IGroup group = this.AddGroup(GROUP_NAME);
            group.Name = "ContractRenamed";
            this.Writer.Groups.Update(group);

            IPersistence reloaded = this.Reload();

            Assert.IsNotNull(reloaded.Groups["ContractRenamed"], "Group name wasn't updated.");
            Assert.IsNull(reloaded.Groups[GROUP_NAME], "Original group name remains in the store.");
        }

        [TestMethod]
        public void UpdateParent_NewInstanceLoadsParent()
        {
            IGroup parent = this.AddGroup(PARENT_NAME);
            IGroup child = this.AddGroup(GROUP_NAME);
            child.Parent = parent;
            this.Writer.Groups.Update(child);

            IGroup loadedChild = this.Reload().Groups[GROUP_NAME];

            Assert.IsNotNull(loadedChild.Parent, "Parent group wasn't persisted.");
            Assert.AreEqual(PARENT_NAME, loadedChild.Parent.Name, "Wrong parent group was persisted.");
        }

        [TestMethod]
        public void Delete_NewInstanceKeepsFavoriteWithoutGroup()
        {
            IFavorite favorite = this.AddFavoriteInNewGroup();
            IGroup group = this.Writer.Groups[GROUP_NAME];

            this.Writer.Groups.Delete(group);

            IPersistence reloaded = this.Reload();
            IFavorite loadedFavorite = reloaded.Favorites[favorite.Id];
            Assert.IsNull(reloaded.Groups[GROUP_NAME], "Group wasn't deleted.");
            Assert.IsNotNull(loadedFavorite, "Favorite was deleted together with its group.");
            Assert.AreEqual(0, loadedFavorite.Groups.Count, "Favorite still references deleted group.");
        }

        [TestMethod]
        public void RemoveFavoriteFromGroup_NewInstanceLoadsNoMembership()
        {
            IFavorite favorite = this.AddFavoriteInNewGroup();
            IGroup secondGroup = this.AddGroup(PARENT_NAME);

            this.Writer.Favorites.UpdateFavorite(favorite, new List<IGroup>() { secondGroup });

            IFavorite loadedFavorite = this.Reload().Favorites[favorite.Id];
            Assert.AreEqual(PARENT_NAME, loadedFavorite.Groups.Single().Name, "Favorite groups weren't updated.");
        }

        private IFavorite AddFavoriteInNewGroup()
        {
            IFavorite favorite = this.AddFavorite();
            IGroup group = this.Writer.Factory.CreateGroup(GROUP_NAME);
            this.Writer.Favorites.UpdateFavorite(favorite, new List<IGroup>() { group });
            return favorite;
        }
    }
}
