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
