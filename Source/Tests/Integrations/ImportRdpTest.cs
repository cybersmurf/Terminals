using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals;
using Terminals.Integration.Import;
using Tests.Imports;

namespace Tests.Integrations
{
    [TestClass]
    public class ImportRdpTest
    {
        private const string FILE_NAME = "toImport.rdp";

        private static string fileName;

        private static List<FavoriteConfigurationElement> imported;

        public TestContext TestContext { get; set; }

        [ClassInitialize]
        public static void SetupImporter(TestContext context)
        {
            // we want to import only once for all tests
            imported = ImportFileContent(context, ExportRdpTest.EXPECTED_CONTENT);
        }

        private static List<FavoriteConfigurationElement> ImportFileContent(TestContext context, string content)
        {
            fileName = Path.Combine(context.DeploymentDirectory, FILE_NAME);
            File.WriteAllText(fileName, content);
            var importer = new ImportRDP();
            return ((IImport)importer).ImportFavorites(fileName);
        }

        [TestMethod]
        public void RdpFile_Imports_OnlyOneFavorite()
        {
            Assert.AreEqual(1, imported.Count, "Rdp file always contains only one favorite");
        }

        [TestMethod]
        public void RdpFile_Imports_CorrectPort()
        {
            int importedPort = imported[0].Port;
            Assert.AreEqual(ExportRdpTest.CUSTOM_PORT, importedPort, "Content of the imported file wasnt parsed properly");
        }

        [TestMethod]
        public void UseMultimon_Imports_Enabled()
        {
            string content = ExportRdpTest.EXPECTED_CONTENT.Replace("use multimon:i:0", "use multimon:i:1");
            var fromModified = ImportFileContent(this.TestContext, content);
            Assert.IsTrue(fromModified[0].UseMultimon, "All monitors have to be imported from rdp file");
            Assert.IsFalse(imported[0].UseMultimon, "Disabled by default");
        }

        [TestMethod]
        public void SelectedMonitorsAndEntraId_Imports_Values()
        {
            string content = ExportRdpTest.EXPECTED_CONTENT
                .Replace("selectedmonitors:s:", "selectedmonitors:s:1,0")
                .Replace("enablerdsaadauth:i:0", "enablerdsaadauth:i:1");
            var fromModified = ImportFileContent(this.TestContext, content);
            Assert.AreEqual("1,0", fromModified[0].SelectedMonitors);
            Assert.IsTrue(fromModified[0].EnableEntraIdAuthentication);
            Assert.IsFalse(imported[0].EnableEntraIdAuthentication, "Disabled by default");
        }

        [TestMethod]
        public void MicrophoneLocationAndKdcProxy_Imports_Values()
        {
            string content = ExportRdpTest.EXPECTED_CONTENT
                .Replace("audiocapturemode:i:0", "audiocapturemode:i:1")
                .Replace("redirectlocation:i:0", "redirectlocation:i:1")
                .Replace("kdcproxyname:s:", "kdcproxyname:s:kdc.example.test ");
            var fromModified = ImportFileContent(this.TestContext, content);
            Assert.IsTrue(fromModified[0].RedirectMicrophone);
            Assert.IsTrue(fromModified[0].RedirectLocation);
            Assert.AreEqual("kdc.example.test", fromModified[0].KdcProxyName);
            Assert.IsFalse(imported[0].RedirectMicrophone, "Disabled by default");
            Assert.IsFalse(imported[0].RedirectLocation, "Disabled by default");
        }

        [TestMethod]
        public void AutoReconnect_Imports_Values()
        {
            string content = ExportRdpTest.EXPECTED_CONTENT
                .Replace("autoreconnection enabled:i:0", "autoreconnection enabled:i:1")
                .Replace("autoreconnect max retries:i:20", "autoreconnect max retries:i:7");
            var fromModified = ImportFileContent(this.TestContext, content);
            Assert.IsTrue(fromModified[0].AutoReconnect);
            Assert.AreEqual(7, fromModified[0].MaxReconnectAttempts);
            Assert.IsFalse(imported[0].AutoReconnect, "Disabled by default");
            Assert.AreEqual(20, imported[0].MaxReconnectAttempts);
        }

        [TestMethod]
        public void AutoReconnect_InvalidRetries_KeepsDefault()
        {
            string content = ExportRdpTest.EXPECTED_CONTENT
                .Replace("autoreconnect max retries:i:20", "autoreconnect max retries:i:many");
            var fromModified = ImportFileContent(this.TestContext, content);
            Assert.AreEqual(20, fromModified[0].MaxReconnectAttempts);
        }

        [TestMethod]
        public void ServerNameWithPort_Imports_CorrectPort()
        {
            string modifiedContent = CreatePortInServerName();
            var fromModified = ImportFileContent(this.TestContext, modifiedContent);
            int importedPort = fromModified[0].Port;
            Assert.AreEqual(3333, importedPort, "Sever name field can also contain port");
        }

        private static string CreatePortInServerName()
        {
            string modifiedContent = ExportRdpTest.EXPECTED_CONTENT
                .Replace("full address:s:ExportRdp", "full address:s:ExportRdp:3333");
            // otherwise the port is overriden
            return modifiedContent.Replace("server port:i:4444\r\n", string.Empty);
        }
    }
}
