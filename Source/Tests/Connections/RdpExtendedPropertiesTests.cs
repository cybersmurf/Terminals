using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals;
using Terminals.Common.Connections;
using Terminals.Connections;
using Terminals.Data;
using Terminals.Plugins.Rdp;

namespace Tests.Connections
{
    [TestClass]
    public class RdpExtendedPropertiesTests
    {
        [TestMethod]
        [DataRow(null, "")]
        [DataRow("  ", "")]
        [DataRow("0", "0")]
        [DataRow("2, 0", "2,0")]
        [DataRow("1;0;1", "1,0")]
        [DataRow("0 1", "0,1")]
        public void NormalizeSelectedMonitors_ValidText_ReturnsCommaSeparatedIdentifiers(string monitors, string expected)
        {
            Assert.AreEqual(expected, RdpExtendedProperties.NormalizeSelectedMonitors(monitors));
        }

        [TestMethod]
        [DataRow("first")]
        [DataRow("0,-1")]
        [DataRow("1.5")]
        public void NormalizeSelectedMonitors_InvalidText_ReturnsNull(string monitors)
        {
            Assert.IsNull(RdpExtendedProperties.NormalizeSelectedMonitors(monitors));
        }

        [TestMethod]
        public void ApplySelectedMonitors_SupportedClient_AssignsNormalizedMonitors()
        {
            var client = new FakeExtendedSettings();

            bool applied = RdpExtendedProperties.ApplySelectedMonitors(client, "1; 0");

            Assert.IsTrue(applied);
            Assert.AreEqual("1,0", client.Properties[RdpExtendedProperties.SELECTED_MONITORS]);
        }

        [TestMethod]
        public void ApplySelectedMonitors_NoMonitors_AssignsNothing()
        {
            var client = new FakeExtendedSettings();

            Assert.IsTrue(RdpExtendedProperties.ApplySelectedMonitors(client, string.Empty));
            Assert.AreEqual(0, client.Properties.Count);
        }

        [TestMethod]
        public void ApplySelectedMonitors_InvalidMonitors_Throws()
        {
            Assert.ThrowsExactly<ArgumentException>(() => RdpExtendedProperties.ApplySelectedMonitors(new FakeExtendedSettings(), "left"));
        }

        [TestMethod]
        public void ApplySelectedMonitors_OldClient_ReturnsFalse()
        {
            Assert.IsFalse(RdpExtendedProperties.ApplySelectedMonitors(new object(), "0"));
        }

        [TestMethod]
        public void ApplyEntraIdAuthentication_SupportedClient_EnablesRdsAadAuth()
        {
            var client = new FakeExtendedSettings();

            Assert.IsTrue(RdpExtendedProperties.ApplyEntraIdAuthentication(client));
            Assert.AreEqual(true, client.Properties[RdpExtendedProperties.ENABLE_RDS_AAD_AUTH]);
        }

        [TestMethod]
        public void ApplyEntraIdAuthentication_OldClient_ReturnsFalse()
        {
            Assert.IsFalse(RdpExtendedProperties.ApplyEntraIdAuthentication(new object()));
        }

        [TestMethod]
        [DataRow(RdpExtendedProperties.REDIRECTED_AUTHENTICATION, true)]
        [DataRow(RdpExtendedProperties.RESTRICTED_LOGON, true)]
        [DataRow(RdpExtendedProperties.KDC_PROXY_NAME, false)]
        public void IsCredentialProtection_PropertyName_RecognizesProtection(string propertyName, bool expected)
        {
            Assert.AreEqual(expected, RdpExtendedProperties.IsCredentialProtection(propertyName));
        }

        [TestMethod]
        public void SessionProperties_Default_OnlySwitchOffMicrophone()
        {
            List<KeyValuePair<string, object>> properties = RdpExtendedProperties.GetSessionProperties(new RdpOptions());

            Assert.AreEqual(1, properties.Count);
            Assert.AreEqual(RdpExtendedProperties.AUDIO_CAPTURE_DEVICE, properties[0].Key);
            Assert.AreEqual("none", properties[0].Value);
        }

        [TestMethod]
        public void SessionProperties_AllOptions_UseDocumentedNames()
        {
            var options = new RdpOptions();
            options.Security.RemoteCredentialGuard = true;
            options.Security.KdcProxyName = " kdc.example.test ";
            options.Redirect.Microphone = true;
            options.Redirect.Location = true;
            options.UserInterface.HardwareGraphics = true;

            var properties = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> property in RdpExtendedProperties.GetSessionProperties(options))
                properties.Add(property.Key, property.Value);

            Assert.AreEqual(true, properties["RedirectedAuthentication"]);
            Assert.AreEqual("kdc.example.test", properties["KDCProxyName"]);
            Assert.AreEqual("default", properties["AudioCaptureDevice"]);
            Assert.AreEqual(true, properties["EnableLocationRedirection"]);
            Assert.AreEqual(true, properties["EnableHardwareMode"]);
            Assert.IsFalse(properties.ContainsKey("RestrictedLogon"));
        }

        [TestMethod]
        public void SessionProperties_RestrictedAdmin_UsesRestrictedLogon()
        {
            var options = new RdpOptions();
            options.Security.RestrictedAdmin = true;

            List<KeyValuePair<string, object>> properties = RdpExtendedProperties.GetSessionProperties(options);

            Assert.AreEqual("RestrictedLogon", properties[0].Key);
            Assert.AreEqual(true, properties[0].Value);
            Assert.IsTrue(RdpExtendedProperties.RequiresNetworkLevelAuthentication(options.Security));
            Assert.IsFalse(RdpExtendedProperties.RequiresNetworkLevelAuthentication(new RdpSecurityOptions()));
        }

        [TestMethod]
        public void SetProperty_Supported_PassesValueToClient()
        {
            var settings = new FakeExtendedSettings();

            Assert.IsTrue(RdpExtendedProperties.SetProperty(settings, "KDCProxyName", "kdc.example.test"));

            Assert.AreEqual("kdc.example.test", settings.Properties["KDCProxyName"]);
        }

        [TestMethod]
        public void ConfigFavorite_SecurityRedirectAndGraphics_AreConvertedBothWays()
        {
            var options = new RdpOptions();
            options.Security.RestrictedAdmin = true;
            options.Security.KdcProxyName = "kdc.example.test";
            options.Redirect.Microphone = true;
            options.Redirect.Location = true;
            options.UserInterface.HardwareGraphics = true;
            var configFavorite = new FavoriteConfigurationElement();
            new RdpOptionsConverter().ToConfigFavorite(CreateContext(options, configFavorite));
            var clone = (FavoriteConfigurationElement)configFavorite.Clone();

            var loaded = new RdpOptions();
            new RdpOptionsConverter().FromConfigFavorite(CreateContext(loaded, clone));
            var copy = (RdpOptions)loaded.Copy();

            Assert.IsTrue(copy.Security.RestrictedAdmin);
            Assert.IsFalse(copy.Security.RemoteCredentialGuard);
            Assert.AreEqual("kdc.example.test", copy.Security.KdcProxyName);
            Assert.IsTrue(copy.Redirect.Microphone);
            Assert.IsTrue(copy.Redirect.Location);
            Assert.IsTrue(copy.UserInterface.HardwareGraphics);
        }

        [TestMethod]
        public void ConfigFavorite_NewOptions_AreConvertedBothWays()
        {
            var options = new RdpOptions();
            options.UserInterface.SelectedMonitors = "1,0";
            options.Security.EnableEntraIdAuthentication = true;
            var configFavorite = new FavoriteConfigurationElement();
            new RdpOptionsConverter().ToConfigFavorite(CreateContext(options, configFavorite));

            var loaded = new RdpOptions();
            new RdpOptionsConverter().FromConfigFavorite(CreateContext(loaded, configFavorite));

            Assert.AreEqual("1,0", loaded.UserInterface.SelectedMonitors);
            Assert.IsTrue(loaded.Security.EnableEntraIdAuthentication);
        }

        [TestMethod]
        public void Copy_KeepsNewOptions()
        {
            var options = new RdpOptions();
            options.UserInterface.SelectedMonitors = "0";
            options.Security.EnableEntraIdAuthentication = true;

            var copy = (RdpOptions)options.Copy();

            Assert.AreEqual("0", copy.UserInterface.SelectedMonitors);
            Assert.IsTrue(copy.Security.EnableEntraIdAuthentication);
        }

        [TestMethod]
        public void ConfigFavoriteClone_KeepsMonitorsAndSecurity()
        {
            var favorite = new FavoriteConfigurationElement
            {
                UseMultimon = true,
                SelectedMonitors = "1",
                EnableEntraIdAuthentication = true,
                EnableEncryption = true,
                EnableCompression = false
            };

            var clone = (FavoriteConfigurationElement)favorite.Clone();

            Assert.IsTrue(clone.UseMultimon);
            Assert.AreEqual("1", clone.SelectedMonitors);
            Assert.IsTrue(clone.EnableEntraIdAuthentication);
            Assert.IsTrue(clone.EnableEncryption, "Encryption was cloned from compression");
        }

        private static OptionsConversionContext CreateContext(RdpOptions options, FavoriteConfigurationElement configFavorite)
        {
            var favorite = new Mock<IFavorite>();
            favorite.Setup(f => f.ProtocolProperties).Returns(options);
            return new OptionsConversionContext(new Mock<IGuardedCredentialFactory> { DefaultValue = DefaultValue.Mock }.Object, favorite.Object, configFavorite);
        }

        private class FakeExtendedSettings : IMsRdpExtendedSettings
        {
            internal Dictionary<string, object> Properties { get; } = new Dictionary<string, object>();

            public void set_Property(string bstrPropertyName, ref object pValue)
            {
                this.Properties[bstrPropertyName] = pValue;
            }

            public object get_Property(string bstrPropertyName)
            {
                return this.Properties[bstrPropertyName];
            }
        }
    }
}
