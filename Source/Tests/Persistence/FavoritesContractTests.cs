using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals;
using Terminals.Connections.VNC;
using Terminals.Data;
using Terminals.Data.Credentials;
using Tests.Connections;
using Tests.Helpers;

namespace Tests.Persistence
{
    /// <summary>
    /// Shared contract of favorites storage.
    /// </summary>
    public abstract class FavoritesContractTests : PersistenceContractTests
    {
        private const string NOTES = "Contract notes";

        private const string DESKTOP_SHARE = @"\\contract\share";

        [TestMethod]
        public void Add_NewInstanceLoadsFavoriteProperties()
        {
            IFavorite favorite = this.CreateFavorite();
            favorite.Port = 3390;
            favorite.Notes = NOTES;
            favorite.NewWindow = true;
            favorite.DesktopShare = DESKTOP_SHARE;
            this.Writer.Favorites.Add(favorite);

            IFavorite loaded = this.Reload().Favorites[favorite.Id];

            Assert.IsNotNull(loaded, "Favorite wasn't persisted.");
            Assert.AreEqual(FAVORITE_NAME, loaded.Name, "Name wasn't persisted.");
            Assert.AreEqual(SERVER_NAME, loaded.ServerName, "Server name wasn't persisted.");
            Assert.AreEqual(3390, loaded.Port, "Port wasn't persisted.");
            Assert.AreEqual(NOTES, loaded.Notes, "Notes weren't persisted.");
            Assert.IsTrue(loaded.NewWindow, "New window wasn't persisted.");
            Assert.AreEqual(DESKTOP_SHARE, loaded.DesktopShare, "Desktop share wasn't persisted.");
        }

        [TestMethod]
        public void AddList_NewInstanceLoadsAllFavorites()
        {
            var favorites = new List<IFavorite>()
            {
                this.CreateFavorite("ContractA"),
                this.CreateFavorite("ContractB")
            };

            this.Writer.Favorites.Add(favorites);

            Assert.AreEqual(2, this.Reload().Favorites.Count(), "Not all favorites were persisted.");
        }

        [TestMethod]
        public void Update_NewInstanceLoadsChangedOptions()
        {
            IFavorite favorite = this.AddFavorite();
            favorite.ServerName = "changed.server.local";
            favorite.Display.Colors = Colors.Bits24;
            favorite.Display.Width = 1024;
            favorite.Display.Height = 768;
            IBeforeConnectExecuteOptions execute = favorite.ExecuteBeforeConnect;
            execute.Execute = true;
            execute.Command = "cmd.exe";
            execute.CommandArguments = "/c echo";
            execute.InitialDirectory = @"C:\Temp";
            execute.WaitForExit = true;
            this.Writer.Favorites.Update(favorite);

            IFavorite loaded = this.Reload().Favorites[favorite.Id];

            Assert.AreEqual("changed.server.local", loaded.ServerName, "Server name wasn't updated.");
            Assert.AreEqual(Colors.Bits24, loaded.Display.Colors, "Display colors weren't updated.");
            Assert.AreEqual(1024, loaded.Display.Width, "Display width wasn't updated.");
            Assert.AreEqual(768, loaded.Display.Height, "Display height wasn't updated.");
            IBeforeConnectExecuteOptions loadedExecute = loaded.ExecuteBeforeConnect;
            Assert.IsTrue(loadedExecute.Execute, "Execute flag wasn't updated.");
            Assert.AreEqual("cmd.exe", loadedExecute.Command, "Command wasn't updated.");
            Assert.AreEqual("/c echo", loadedExecute.CommandArguments, "Command arguments weren't updated.");
            Assert.AreEqual(@"C:\Temp", loadedExecute.InitialDirectory, "Initial directory wasn't updated.");
            Assert.IsTrue(loadedExecute.WaitForExit, "Wait for exit wasn't updated.");
        }

        [TestMethod]
        public void UpdateRdpOptions_NewInstanceLoadsProtocolProperties()
        {
            IFavorite favorite = this.AddFavorite();
            var rdpOptions = (IForceConsoleOptions)favorite.ProtocolProperties;
            rdpOptions.ConnectToConsole = true;
            this.Writer.Favorites.Update(favorite);

            IFavorite loaded = this.Reload().Favorites[favorite.Id];

            var loadedOptions = loaded.ProtocolProperties as IForceConsoleOptions;
            Assert.IsNotNull(loadedOptions, "Rdp protocol properties weren't persisted.");
            Assert.IsTrue(loadedOptions.ConnectToConsole, "Rdp protocol property wasn't persisted.");
        }

        [TestMethod]
        public void UpdateWithoutLoadedOptions_NewInstanceLoadsOriginalProtocolProperties()
        {
            Guid favoriteId = this.AddFavoriteConnectedToConsole();
            IPersistence secondWriter = this.Reload();
            IFavorite notLoaded = secondWriter.Favorites[favoriteId];
            notLoaded.Notes = NOTES;
            secondWriter.Favorites.Update(notLoaded);

            this.AssertConnectsToConsole(favoriteId);
        }

        [TestMethod]
        public void ApplyCredentialsWithoutLoadedOptions_NewInstanceLoadsOriginalProtocolProperties()
        {
            Guid favoriteId = this.AddFavoriteConnectedToConsole();
            IPersistence secondWriter = this.Reload();
            ICredentialSet credential = secondWriter.Factory.CreateCredentialSet();
            credential.Name = "ContractCredential";
            secondWriter.Credentials.Add(credential);
            var notLoaded = new List<IFavorite>() { secondWriter.Favorites[favoriteId] };
            secondWriter.Favorites.ApplyCredentialsToAllFavorites(notLoaded, credential);

            this.AssertConnectsToConsole(favoriteId);
        }

        private Guid AddFavoriteConnectedToConsole()
        {
            IFavorite favorite = this.AddFavorite();
            ((IForceConsoleOptions)favorite.ProtocolProperties).ConnectToConsole = true;
            this.Writer.Favorites.Update(favorite);
            return favorite.Id;
        }

        private void AssertConnectsToConsole(Guid favoriteId)
        {
            IFavorite loaded = this.Reload().Favorites[favoriteId];
            var loadedOptions = loaded.ProtocolProperties as IForceConsoleOptions;
            Assert.IsNotNull(loadedOptions, "Rdp protocol properties weren't persisted.");
            Assert.IsTrue(loadedOptions.ConnectToConsole, "Not loaded protocol properties were overwritten.");
        }

        [TestMethod]
        public void ChangeProtocolToVnc_NewInstanceLoadsProtocolAndOptions()
        {
            IFavorite favorite = this.AddFavorite();
            TestConnectionManager.Instance.ChangeProtocol(favorite, VncConnectionPlugin.VNC);
            this.Writer.Favorites.Update(favorite);

            IFavorite loaded = this.Reload().Favorites[favorite.Id];

            Assert.AreEqual(VncConnectionPlugin.VNC, loaded.Protocol, "Protocol wasn't updated.");
            // Because of dynamic loading, types compare is not possible.
            string optionsType = loaded.ProtocolProperties.GetType().FullName;
            Assert.AreEqual("Terminals.Data.VncOptions", optionsType, "Protocol properties weren't updated.");
        }

        [TestMethod]
        public void SecurityCredentials_NewInstanceResolvesStoredValues()
        {
            IFavorite favorite = this.CreateFavorite();
            var guarded = new GuardedSecurity(this.Writer, favorite.Security);
            guarded.UserName = VALIDATION_VALUE;
            guarded.Domain = VALIDATION_VALUE_B;
            guarded.Password = VALIDATION_VALUE;
            this.Writer.Favorites.Add(favorite);

            IPersistence reloaded = this.Reload();
            IFavorite loaded = reloaded.Favorites[favorite.Id];
            var resolved = new GuardedSecurity(reloaded, loaded.Security);

            Assert.AreEqual(VALIDATION_VALUE, resolved.UserName, "User name wasn't persisted.");
            Assert.AreEqual(VALIDATION_VALUE_B, resolved.Domain, "Domain wasn't persisted.");
            Assert.AreEqual(VALIDATION_VALUE, resolved.Password, "Password wasn't persisted.");
        }

        [TestMethod]
        public void Delete_NewInstanceDoesntLoadDeletedFavorite()
        {
            IFavorite toDelete = this.AddFavorite("ContractToDelete");
            this.AddFavorite("ContractToKeep");

            this.Writer.Favorites.Delete(toDelete);

            IPersistence reloaded = this.Reload();
            Assert.IsNull(reloaded.Favorites[toDelete.Id], "Favorite wasn't deleted.");
            Assert.AreEqual(1, reloaded.Favorites.Count(), "Other favorite was affected by delete.");
        }

        [TestMethod]
        public void DeleteList_NewInstanceLoadsNoFavorite()
        {
            var favorites = new List<IFavorite>()
            {
                this.AddFavorite("ContractA"),
                this.AddFavorite("ContractB")
            };

            this.Writer.Favorites.Delete(favorites);

            Assert.AreEqual(0, this.Reload().Favorites.Count(), "Favorites weren't deleted.");
        }

        [DeploymentItem(ImageAssert.IMAGE_FILE)]
        [TestMethod]
        public void UpdateFavoriteIcon_NewInstanceLoadsIcon()
        {
            IFavorite favorite = this.AddFavorite();
            this.Writer.Favorites.UpdateFavoriteIcon(favorite, ImageAssert.IMAGE_FILE);
            this.Writer.Favorites.Update(favorite);
            Image expected = this.Writer.Favorites.LoadFavoriteIcon(favorite);

            IPersistence reloaded = this.Reload();
            IFavorite loaded = reloaded.Favorites[favorite.Id];
            Image loadedIcon = reloaded.Favorites.LoadFavoriteIcon(loaded);

            Assert.IsNotNull(loadedIcon, "Icon wasn't persisted.");
            Assert.IsTrue(ImageAssert.AreEqual(expected, loadedIcon), "Persisted icon doesn't match.");
        }
    }
}
