using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals;
using Terminals.Configuration;
using Terminals.Integration.Import.RdcMan;
using Tests.FilePersisted;
using Tests.Helpers;

namespace Tests.Integrations
{
    /// <summary>
    /// RDCMan 2.7 and newer (Sysinternals) save the file in schema version 3.
    /// </summary>
    [TestClass]
    public class RdcManSchema3Tests : FilePersistedTestLab
    {
        private const string FILE_NAME = "RdcManSchema3.rdg";
        private const string FILE = TestDataFiles.TESTDATA_DIRECTORY + FILE_NAME;
        private const string LEGACY_FILE_NAME = "RdcManGroupsAndFavorites.rdg";
        private const string LEGACY_FILE = TestDataFiles.TESTDATA_DIRECTORY + LEGACY_FILE_NAME;

        public TestContext TestContext { get; set; }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_IsSupported()
        {
            var document = new Document(this.GetFileName());
            Assert.IsTrue(document.IsSchema3);
            Assert.IsTrue(document.IsSupported);
            Assert.IsFalse(document.IsVersion22);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_ImportsServersOfAllGroups_IgnoresSmartGroup()
        {
            List<FavoriteConfigurationElement> imported = this.Import();
            Assert.AreEqual(3, imported.Count);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_ImportsServerProperties()
        {
            FavoriteConfigurationElement server = this.Import()[0];
            Assert.AreEqual("Database server", server.Name);
            Assert.AreEqual("db01.example.local", server.ServerName);
            Assert.AreEqual("Primary database", server.Notes);
            Assert.AreEqual("DbUser", server.UserName);
            Assert.AreEqual("EXAMPLE", server.DomainName);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_ImportsGroupAsTag()
        {
            List<FavoriteConfigurationElement> imported = this.Import();
            Assert.AreEqual("Production", imported[0].Tags);
            Assert.AreEqual("Production", imported[1].Tags);
            Assert.AreEqual("Front end", imported[2].Tags, "The nearest group is used");
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_InheritsGroupSettings()
        {
            FavoriteConfigurationElement server = this.Import()[1];
            Assert.AreEqual(3390, server.Port);
            Assert.AreEqual("tsv://MS Terminal Services Plugin.1.Farm", server.LoadBalanceInfo);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_WithoutDisplayName_UsesServerName()
        {
            FavoriteConfigurationElement server = this.Import()[1];
            Assert.AreEqual("app01.example.local", server.Name);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_CredentialsProfileInFile_ImportsProfileCredentials()
        {
            FavoriteConfigurationElement server = this.Import()[1];
            Assert.AreEqual("ProfileUser", server.UserName);
            Assert.AreEqual("ProfileDomain", server.DomainName);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_ImportsNamedEnumerations()
        {
            FavoriteConfigurationElement server = this.Import()[0];
            Assert.AreEqual(RemoteSounds.DontPlay, server.Sounds);
            Assert.IsFalse(server.GrabFocusOnConnect, "Keyboard hook Remote");
            Assert.AreEqual(4, server.TsgwCredsSource, "Logon method Any");
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_ImportsLocalResources()
        {
            FavoriteConfigurationElement server = this.Import()[0];
            Assert.IsFalse(server.RedirectClipboard);
            Assert.IsTrue(server.RedirectPrinters);
            Assert.IsFalse(server.RedirectPorts);
            Assert.IsTrue(server.RedirectSmartCards);
            Assert.AreEqual("C:;D:", server.redirectedDrives);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_ImportsDesktop()
        {
            List<FavoriteConfigurationElement> imported = this.Import();
            Assert.AreEqual(DesktopSize.x1280, imported[0].DesktopSize);
            Assert.AreEqual(Colors.Bits24, imported[0].Colors);
            Assert.AreEqual(DesktopSize.FitToWindow, imported[2].DesktopSize);
            Assert.AreEqual(Colors.Bits32, imported[2].Colors);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_ImportsGateway()
        {
            FavoriteConfigurationElement server = this.Import()[0];
            Assert.AreEqual("gateway.example.local", server.TsgwHostname);
            Assert.AreEqual(2, server.TsgwUsageMethod, "Enabled with local bypass");
            Assert.IsTrue(server.TsgwSeparateLogin);
            Assert.AreEqual("GatewayUser", server.TsgwUsername);
            Assert.AreEqual("GATEWAY", server.TsgwDomain);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_NotDecryptablePassword_ImportsEmptyPassword()
        {
            FavoriteConfigurationElement server = this.Import()[0];
            var security = new FavoriteConfigurationSecurity(this.Persistence, server);
            Assert.AreEqual(string.Empty, security.Password);
        }

        [DeploymentItem(FILE)]
        [TestMethod]
        public void Schema3_PasswordProtectedByCurrentUser_ImportsPassword()
        {
            const string PASSWORD = "Test-Password-1";
            byte[] protectedBytes = ProtectedData.Protect(Encoding.Unicode.GetBytes(PASSWORD), null, DataProtectionScope.CurrentUser);
            string content = File.ReadAllText(this.GetFileName())
                .Replace("{PASSWORD}", System.Convert.ToBase64String(protectedBytes));
            string fileName = Path.Combine(this.TestContext.DeploymentDirectory, "RdcManSchema3Password.rdg");
            File.WriteAllText(fileName, content);

            FavoriteConfigurationElement server = new ImportRdcMan(this.Persistence).ImportFavorites(fileName)[0];
            var security = new FavoriteConfigurationSecurity(this.Persistence, server);
            Assert.AreEqual(PASSWORD, security.Password);
        }

        [DeploymentItem(LEGACY_FILE)]
        [TestMethod]
        public void Version22_ImportsGatewayUsageAndGroupTag()
        {
            string fileName = Path.Combine(this.TestContext.DeploymentDirectory, LEGACY_FILE_NAME);
            FavoriteConfigurationElement server = new ImportRdcMan(this.Persistence).ImportFavorites(fileName)[0];
            Assert.AreEqual(1, server.TsgwUsageMethod, "Enabled without local bypass");
            Assert.AreEqual("TSGWServer", server.TsgwHostname);
            Assert.AreEqual("GroupA1", server.Tags);
        }

        [TestMethod]
        [DataRow("1", 1)]
        [DataRow("Client", 0)]
        [DataRow("Remote", 1)]
        [DataRow("nosound", 2)]
        [DataRow("", 7)]
        [DataRow("Unknown", 7)]
        public void ParseEnumeration_ResolvesNumbersAndNames(string value, int expected)
        {
            Assert.AreEqual(expected, Schema.ParseEnumeration(value, 7, "Client", "Remote", "NoSound"));
        }

        [TestMethod]
        [DataRow("1024 x 576", 1024, 576)]
        [DataRow("1920x1080", 1920, 1080)]
        [DataRow("", 1024, 768)]
        [DataRow("invalid", 1024, 768)]
        public void ConvertSize_ParsesOrUsesDefault(string size, int width, int height)
        {
            Assert.AreEqual(new Size(width, height), FavoriteImporter.ConvertSize(size));
        }

        [TestMethod]
        public void ConvertGatewayUsageMethod_MapsToRdpValues()
        {
            Assert.AreEqual(0, FavoriteImporter.ConvertGatewayUsageMethod(false, true));
            Assert.AreEqual(1, FavoriteImporter.ConvertGatewayUsageMethod(true, false));
            Assert.AreEqual(2, FavoriteImporter.ConvertGatewayUsageMethod(true, true));
        }

        private List<FavoriteConfigurationElement> Import()
        {
            return new ImportRdcMan(this.Persistence).ImportFavorites(this.GetFileName());
        }

        private string GetFileName()
        {
            return Path.Combine(this.TestContext.DeploymentDirectory, FILE_NAME);
        }
    }
}
