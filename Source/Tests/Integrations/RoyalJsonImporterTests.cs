using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using Terminals;
using Terminals.Common.Connections;
using Terminals.Configuration;
using Terminals.Integration.Import.RoyalTs;
using Tests.FilePersisted;
using Tests.Helpers;

namespace Tests.Integrations
{
    [TestClass]
    public class RoyalJsonImporterTests : FilePersistedTestLab
    {
        private const string FILE_NAME = "RoyalTs.rjson";
        private const string FILE = TestDataFiles.TESTDATA_DIRECTORY + FILE_NAME;

        public TestContext TestContext { get; set; }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Import_ImportsSupportedConnections_SkipsOthers()
        {
            var importer = new ImportRoyalJson(this.Persistence);
            List<FavoriteConfigurationElement> imported = importer.ImportFavorites(this.GetFileName());
            Assert.AreEqual(5, imported.Count);
            Assert.AreEqual(2, importer.SkippedConnections, "Serial port and TeamViewer");
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Import_RdpConnection_ImportsProperties()
        {
            FavoriteConfigurationElement favorite = this.Import()[0];
            Assert.AreEqual("Database server", favorite.Name);
            Assert.AreEqual(KnownConnectionConstants.RDP, favorite.Protocol);
            Assert.AreEqual("db01.example.local", favorite.ServerName);
            Assert.AreEqual(3390, favorite.Port);
            Assert.AreEqual("Primary database", favorite.Notes);
            Assert.IsTrue(favorite.ConnectToConsole);
            Assert.AreEqual("Servers", favorite.Tags);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Import_CredentialsFromParentFolder_ImportsCredential()
        {
            FavoriteConfigurationElement favorite = this.Import()[0];
            Assert.AreEqual("Administrator", favorite.UserName);
            Assert.AreEqual("EXAMPLE", favorite.DomainName);
            var security = new FavoriteConfigurationSecurity(this.Persistence, favorite);
            Assert.AreEqual("Test-Password-1", security.Password);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Import_LowerCasePropertyNames_ImportsSshWithDefaultPort()
        {
            FavoriteConfigurationElement favorite = this.Import()[1];
            Assert.AreEqual("SSH", favorite.Protocol);
            Assert.AreEqual(22, favorite.Port);
            Assert.AreEqual("root", favorite.UserName);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Import_PathAndCredentialName_ImportsTagAndCredential()
        {
            FavoriteConfigurationElement favorite = this.Import()[2];
            Assert.AreEqual("Telnet", favorite.Protocol);
            Assert.AreEqual(23, favorite.Port);
            Assert.AreEqual("Switches", favorite.Tags, "Path takes precedence over folder");
            Assert.AreEqual("Administrator", favorite.UserName);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Import_VncInRoot_ImportsWithoutTag()
        {
            FavoriteConfigurationElement favorite = this.Import()[3];
            Assert.AreEqual("VNC", favorite.Protocol);
            Assert.AreEqual(5900, favorite.Port);
            Assert.AreEqual(string.Empty, favorite.Tags);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Import_WebConnection_ImportsUrl()
        {
            FavoriteConfigurationElement favorite = this.Import()[4];
            Assert.AreEqual(KnownConnectionConstants.HTTPS, favorite.Protocol);
            Assert.AreEqual("https://intranet.example.local:8443/portal", favorite.Url);
            Assert.AreEqual("intranet.example.local", favorite.ServerName);
            Assert.AreEqual(8443, favorite.Port);
            Assert.AreEqual("Company portal", favorite.Notes);
        }

        [TestMethod]
        public void Import_InvalidFile_ReturnsEmptyList()
        {
            string fileName = Path.Combine(this.TestContext.DeploymentDirectory, "invalid.rjson");
            File.WriteAllText(fileName, "[ { \"Type\": \"Folder\" } ]");
            var importer = new ImportRoyalJson(this.Persistence);
            Assert.AreEqual(0, importer.ImportFavorites(fileName).Count, "Root array isn't valid RoyalJSON");
        }

        [TestMethod]
        [DataRow("Client A/Servers", "Servers")]
        [DataRow("Client A\\Servers\\", "Servers")]
        [DataRow("/Client A", "Client A")]
        [DataRow("", "Parent")]
        public void ResolveFolder_UsesLastPathFolder(string path, string expected)
        {
            var item = new JObject { { "Path", path } };
            Assert.AreEqual(expected, ImportRoyalJson.ResolveFolder(item, "Parent"));
        }

        [TestMethod]
        public void SplitDomain_SeparatesDomain()
        {
            string domain;
            Assert.AreEqual("user", ImportRoyalJson.SplitDomain("DOMAIN\\user", out domain));
            Assert.AreEqual("DOMAIN", domain);
            Assert.AreEqual("user@example.local", ImportRoyalJson.SplitDomain("user@example.local", out domain));
            Assert.AreEqual(string.Empty, domain);
        }

        private List<FavoriteConfigurationElement> Import()
        {
            return new ImportRoyalJson(this.Persistence).ImportFavorites(this.GetFileName());
        }

        private string GetFileName()
        {
            return Path.Combine(this.TestContext.DeploymentDirectory, FILE_NAME);
        }
    }
}
