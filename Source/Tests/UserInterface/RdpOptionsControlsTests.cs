using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals.Data;
using Terminals.Forms.EditFavorite;

namespace Tests.UserInterface
{
    /// <summary>
    /// Option controls are only created, never shown, so no window appears.
    /// </summary>
    [STATestClass]
    public class RdpOptionsControlsTests
    {
        [TestMethod]
        public void DisplayControl_SelectedMonitors_AreLoadedAndSaved()
        {
            var options = new RdpOptions();
            options.UserInterface.UseMultimon = true;
            options.UserInterface.SelectedMonitors = "1; 0";
            IFavorite favorite = CreateFavorite(options);

            using (var control = new RdpDisplayControl())
            {
                control.LoadFrom(favorite);
                options.UserInterface.SelectedMonitors = null;
                control.SaveTo(favorite);
            }

            Assert.AreEqual("1,0", options.UserInterface.SelectedMonitors, "Saved monitors are normalized");
        }

        [TestMethod]
        public void SecurityControl_EntraId_IsLoadedAndSaved()
        {
            var options = new RdpOptions();
            options.Security.EnableEntraIdAuthentication = true;
            IFavorite favorite = CreateFavorite(options);

            using (var control = new RdpSecurityControl())
            {
                control.LoadFrom(favorite);
                options.Security.EnableEntraIdAuthentication = false;
                control.SaveTo(favorite);
            }

            Assert.IsTrue(options.Security.EnableEntraIdAuthentication);
        }

        private static IFavorite CreateFavorite(RdpOptions options)
        {
            var favorite = new Mock<IFavorite> { DefaultValue = DefaultValue.Mock };
            favorite.Setup(f => f.ProtocolProperties).Returns(options);
            return favorite.Object;
        }
    }
}
