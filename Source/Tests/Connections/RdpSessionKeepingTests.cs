using System.IO;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals;
using Terminals.Common.Connections;
using Terminals.Connections;
using Terminals.Data;
using Terminals.Plugins.Rdp;

namespace Tests.Connections
{
    /// <summary>
    /// Keep alive, automatic reconnect, drawing in inactive tab and view only mode of RDP connections.
    /// </summary>
    [STATestClass]
    public class RdpSessionKeepingTests
    {
        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(-5, 0)]
        [DataRow(1, 10)]
        [DataRow(30, 30)]
        [DataRow(5000, 3600)]
        public void KeepAliveInterval_IsZeroOrInRange(int assigned, int expected)
        {
            var timeOuts = new RdpTimeOutOptions { KeepAliveInterval = assigned };
            Assert.AreEqual(expected, timeOuts.KeepAliveInterval);
        }

        [TestMethod]
        [DataRow(0, 1)]
        [DataRow(20, 20)]
        [DataRow(201, 200)]
        public void MaxReconnectAttempts_IsInRange(int assigned, int expected)
        {
            var timeOuts = new RdpTimeOutOptions { MaxReconnectAttempts = assigned };
            Assert.AreEqual(expected, timeOuts.MaxReconnectAttempts);
        }

        [TestMethod]
        public void Defaults_KeepOriginalBehavior()
        {
            var options = new RdpOptions();

            Assert.AreEqual(0, RdpSessionKeeping.ToKeepAliveMilliseconds(options.TimeOuts), "Keep alive is off.");
            Assert.IsFalse(options.TimeOuts.AutoReconnect, "Only Terminals reconnect is used.");
            Assert.AreEqual(0, RdpSessionKeeping.ToMaxReconnectAttempts(options.TimeOuts));
            Assert.AreEqual(20, options.TimeOuts.MaxReconnectAttempts);
            Assert.IsFalse(options.UserInterface.KeepRenderingWhenInactive);
            Assert.IsFalse(options.UserInterface.ViewOnly);
        }

        [TestMethod]
        public void ClientValues_AreConverted()
        {
            var timeOuts = new RdpTimeOutOptions { KeepAliveInterval = 30, AutoReconnect = true, MaxReconnectAttempts = 50 };

            Assert.AreEqual(30000, RdpSessionKeeping.ToKeepAliveMilliseconds(timeOuts));
            Assert.AreEqual(50, RdpSessionKeeping.ToMaxReconnectAttempts(timeOuts));
        }

        [TestMethod]
        public void Copy_KeepsAllNewOptions()
        {
            RdpOptions options = CreateConfiguredOptions();

            var copy = (RdpOptions)options.Copy();

            AssertConfiguredOptions(copy);
        }

        [TestMethod]
        public void ConfigFavorite_RoundTrip_KeepsAllNewOptions()
        {
            RdpOptions options = CreateConfiguredOptions();
            var configFavorite = new FavoriteConfigurationElement();
            new RdpOptionsConverter().ToConfigFavorite(CreateContext(options, configFavorite));
            var converted = new RdpOptions();

            new RdpOptionsConverter().FromConfigFavorite(CreateContext(converted, configFavorite));

            Assert.AreEqual(45, configFavorite.KeepAliveInterval);
            AssertConfiguredOptions(converted);
        }

        [TestMethod]
        public void XmlSerialization_KeepsAllNewOptions()
        {
            var serializer = new XmlSerializer(typeof(RdpOptions));
            var text = new StringWriter();
            serializer.Serialize(text, CreateConfiguredOptions());

            var deserialized = (RdpOptions)serializer.Deserialize(new StringReader(text.ToString()));

            AssertConfiguredOptions(deserialized);
        }

        [TestMethod]
        public void XmlSerialization_OldDataWithoutNewOptions_UsesDefaults()
        {
            const string OLD_XML = "<RdpOptions><TimeOuts><IdleTimeout>100</IdleTimeout></TimeOuts></RdpOptions>";
            var serializer = new XmlSerializer(typeof(RdpOptions));

            var deserialized = (RdpOptions)serializer.Deserialize(new StringReader(OLD_XML));

            Assert.AreEqual(100, deserialized.TimeOuts.IdleTimeout);
            Assert.AreEqual(0, deserialized.TimeOuts.KeepAliveInterval);
            Assert.IsFalse(deserialized.TimeOuts.AutoReconnect);
            Assert.AreEqual(20, deserialized.TimeOuts.MaxReconnectAttempts);
        }

        [TestMethod]
        public void ConfigFavorite_Defaults_KeepOriginalBehavior()
        {
            var configFavorite = new FavoriteConfigurationElement();

            Assert.AreEqual(0, configFavorite.KeepAliveInterval);
            Assert.IsFalse(configFavorite.AutoReconnect);
            Assert.AreEqual(20, configFavorite.MaxReconnectAttempts);
            Assert.IsFalse(configFavorite.KeepRenderingWhenInactive);
            Assert.IsFalse(configFavorite.ViewOnly);
        }

        [TestMethod]
        public void ApplyViewOnly_DisablesAndEnablesClient()
        {
            using (var form = new Form())
            using (var client = new TextBox())
            {
                form.Controls.Add(client);

                RDPConnection.ApplyViewOnly(client, form, true);
                Assert.IsFalse(client.Enabled, "View only doesn't let input in.");

                RDPConnection.ApplyViewOnly(client, form, false);
                Assert.IsTrue(client.Enabled);
            }
        }

        [TestMethod]
        public void ViewOnlyMenuItem_Click_TogglesConnection()
        {
            using (var connection = new RDPConnection())
            {
                ToolStripMenuItem item = RdpToolbarVisitor.CreateViewOnlyMenuItem(connection);
                Assert.IsFalse(item.Checked);

                item.PerformClick();
                Assert.IsTrue(connection.ViewOnly);
                Assert.IsTrue(RdpToolbarVisitor.CreateViewOnlyMenuItem(connection).Checked);

                item.PerformClick();
                Assert.IsFalse(connection.ViewOnly);
            }
        }

        [TestMethod]
        public void KeepRenderingWhenInactive_IsReadFromFavorite()
        {
            RdpOptions options = CreateConfiguredOptions();
            var favorite = new Mock<IFavorite>();
            favorite.Setup(f => f.ProtocolProperties).Returns(options);

            using (var connection = new RDPConnection())
            {
                Assert.IsFalse(connection.KeepRenderingWhenInactive, "Without favorite");
                connection.Favorite = favorite.Object;
                Assert.IsTrue(connection.KeepRenderingWhenInactive);
            }
        }

        private static RdpOptions CreateConfiguredOptions()
        {
            var options = new RdpOptions();
            options.TimeOuts.KeepAliveInterval = 45;
            options.TimeOuts.AutoReconnect = true;
            options.TimeOuts.MaxReconnectAttempts = 7;
            options.UserInterface.KeepRenderingWhenInactive = true;
            options.UserInterface.ViewOnly = true;
            return options;
        }

        private static void AssertConfiguredOptions(RdpOptions options)
        {
            Assert.AreEqual(45, options.TimeOuts.KeepAliveInterval);
            Assert.IsTrue(options.TimeOuts.AutoReconnect);
            Assert.AreEqual(7, options.TimeOuts.MaxReconnectAttempts);
            Assert.IsTrue(options.UserInterface.KeepRenderingWhenInactive);
            Assert.IsTrue(options.UserInterface.ViewOnly);
        }

        private static OptionsConversionContext CreateContext(RdpOptions options, FavoriteConfigurationElement configFavorite)
        {
            var favorite = new Mock<IFavorite>();
            favorite.Setup(f => f.ProtocolProperties).Returns(options);
            return new OptionsConversionContext(new Mock<IGuardedCredentialFactory> { DefaultValue = DefaultValue.Mock }.Object, favorite.Object, configFavorite);
        }
    }
}
