using System.Windows.Forms;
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

        [TestMethod]
        [DataRow(false, true)]
        [DataRow(true, false)]
        public void SecurityControl_CredentialProtectionAndKdcProxy_AreLoadedAndSaved(bool remoteGuard, bool restrictedAdmin)
        {
            var options = new RdpOptions();
            options.Security.RemoteCredentialGuard = remoteGuard;
            options.Security.RestrictedAdmin = restrictedAdmin;
            options.Security.KdcProxyName = "kdc.example.test";
            IFavorite favorite = CreateFavorite(options);

            using (var control = new RdpSecurityControl())
            {
                control.LoadFrom(favorite);
                options.Security.RemoteCredentialGuard = !remoteGuard;
                options.Security.RestrictedAdmin = !restrictedAdmin;
                options.Security.KdcProxyName = null;
                control.SaveTo(favorite);
            }

            Assert.AreEqual(remoteGuard, options.Security.RemoteCredentialGuard);
            Assert.AreEqual(restrictedAdmin, options.Security.RestrictedAdmin);
            Assert.AreEqual("kdc.example.test", options.Security.KdcProxyName);
        }

        [TestMethod]
        public void LocalResourcesControl_MicrophoneAndLocation_AreLoadedAndSaved()
        {
            var options = new RdpOptions();
            options.Redirect.Microphone = true;
            options.Redirect.Location = true;
            IFavorite favorite = CreateFavorite(options);

            using (var control = new RdpLocalResourcesControl())
            {
                control.LoadFrom(favorite);
                options.Redirect.Microphone = false;
                options.Redirect.Location = false;
                control.SaveTo(favorite);
            }

            Assert.IsTrue(options.Redirect.Microphone);
            Assert.IsTrue(options.Redirect.Location);
        }

        [TestMethod]
        public void ExtendedSettingsControl_HardwareGraphics_IsLoadedAndSaved()
        {
            var options = new RdpOptions();
            options.UserInterface.HardwareGraphics = true;
            IFavorite favorite = CreateFavorite(options);

            using (var control = new RdpExtendedSettingsControl())
            {
                control.LoadFrom(favorite);
                options.UserInterface.HardwareGraphics = false;
                control.SaveTo(favorite);
            }

            Assert.IsTrue(options.UserInterface.HardwareGraphics);
        }

        [TestMethod]
        public void ExtendedSettingsControl_SessionKeeping_IsLoadedAndSaved()
        {
            var options = new RdpOptions();
            options.TimeOuts.KeepAliveInterval = 30;
            options.TimeOuts.AutoReconnect = true;
            options.TimeOuts.MaxReconnectAttempts = 50;
            options.UserInterface.KeepRenderingWhenInactive = true;
            options.UserInterface.ViewOnly = true;
            IFavorite favorite = CreateFavorite(options);

            using (var control = new RdpExtendedSettingsControl())
            {
                control.LoadFrom(favorite);
                options.TimeOuts.KeepAliveInterval = 0;
                options.TimeOuts.AutoReconnect = false;
                options.TimeOuts.MaxReconnectAttempts = 1;
                options.UserInterface.KeepRenderingWhenInactive = false;
                options.UserInterface.ViewOnly = false;
                control.SaveTo(favorite);
            }

            Assert.AreEqual(30, options.TimeOuts.KeepAliveInterval);
            Assert.IsTrue(options.TimeOuts.AutoReconnect);
            Assert.AreEqual(50, options.TimeOuts.MaxReconnectAttempts);
            Assert.IsTrue(options.UserInterface.KeepRenderingWhenInactive);
            Assert.IsTrue(options.UserInterface.ViewOnly);
        }

        [TestMethod]
        public void ExtendedSettingsControl_ReconnectAttempts_EnabledOnlyWithAutoReconnect()
        {
            IFavorite favorite = CreateFavorite(new RdpOptions());

            using (var control = new RdpExtendedSettingsControl())
            {
                control.LoadFrom(favorite);
                var autoReconnect = (CheckBox)control.Controls["AutoReconnectCheckBox"];
                Control attempts = control.Controls["ReconnectAttemptsTextBox"];
                Assert.IsFalse(attempts.Enabled);

                autoReconnect.Checked = true;

                Assert.IsTrue(attempts.Enabled);
            }
        }

        private static IFavorite CreateFavorite(RdpOptions options)
        {
            var favorite = new Mock<IFavorite> { DefaultValue = DefaultValue.Mock };
            favorite.Setup(f => f.ProtocolProperties).Returns(options);
            return favorite.Object;
        }
    }
}
