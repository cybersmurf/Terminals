using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals;
using Terminals.Common.Connections;
using Terminals.Integration.Import;
using Terminals.Integration.Import.Devolutions;
using Tests.FilePersisted;

namespace Tests.Integrations
{
    [TestClass]
    public class DevolutionsRdmImporterTests : FilePersistedTestLab
    {
        /// <summary>
        /// Structure of current Remote Desktop Manager export, values are invented.
        /// </summary>
        private const string CURRENT_EXPORT = @"<?xml version=""1.0"" encoding=""utf-8""?>
<RDMExport>
  <Connections>
    <Connection>
      <ConnectionType>Group</ConnectionType>
      <Group>Customers</Group>
      <ID>0b0c5f4e-6a43-4f43-9d3b-0a1f1d0e0001</ID>
      <Name>Customers</Name>
      <GroupDetails><UserName>operator</UserName><Domain>EXAMPLE</Domain></GroupDetails>
    </Connection>
    <Connection>
      <ConnectionType>Credential</ConnectionType>
      <ID>{5a1b6d7e-0000-4000-8000-000000000001}</ID>
      <Name>Linux root</Name>
      <Credentials><UserName>root</UserName><SafePassword>bm90LWEtcGFzc3dvcmQ=</SafePassword></Credentials>
    </Connection>
    <Connection>
      <Url>dc01.example.test:3390</Url>
      <ConnectionType>RDPConfigured</ConnectionType>
      <Description>Domain controller</Description>
      <Group>Customers\Contoso</Group>
      <ID>60c2394b-b5c6-483d-a43a-8578700e2b04</ID>
      <Name>DC01</Name>
      <RDP>
        <Domain>CONTOSO</Domain>
        <SafePassword>oeBWbm90LWEtcGFzc3dvcmQ=</SafePassword>
        <UserName>admin</UserName>
      </RDP>
    </Connection>
    <Connection>
      <ConnectionType>SSHShell</ConnectionType>
      <CredentialConnectionID>5A1B6D7E-0000-4000-8000-000000000001</CredentialConnectionID>
      <Group>Customers\Contoso\Linux</Group>
      <ID>7b9d1f3a-5c6e-4f8b-9d0e-2f4a6b8c0d2e</ID>
      <Name>web01</Name>
      <Terminal><Host>192.0.2.21</Host><HostPort>2222</HostPort></Terminal>
    </Connection>
    <Connection>
      <ConnectionType>VNC</ConnectionType>
      <CredentialConnectionID>1310CF82-6FAB-4B7A-9EEA-3E2E451CA2CF</CredentialConnectionID>
      <Group>Customers</Group>
      <ID>11111111-0000-0000-0000-000000000020</ID>
      <Name>kiosk</Name>
      <VNC><Host>kiosk.example.test</Host></VNC>
    </Connection>
    <Connection>
      <ConnectionType>WebBrowser</ConnectionType>
      <ID>11111111-0000-0000-0000-000000000021</ID>
      <Name>Portal</Name>
      <WebBrowserUrl>https://portal.example.test:8443/login</WebBrowserUrl>
    </Connection>
    <Connection>
      <ConnectionType>TeamViewer</ConnectionType>
      <ID>11111111-0000-0000-0000-000000000022</ID>
      <Name>Remote support</Name>
    </Connection>
  </Connections>
  <DatabaseID>9d1f3b5c-7e8a-4b0d-9f2a-4b6c8d0e2f4a</DatabaseID>
  <Version>2</Version>
</RDMExport>";

        private const string OLDER_EXPORT = @"<?xml version=""1.0""?>
<ArrayOfConnection>
  <Connection>
    <ConnectionType>RDPConfigured</ConnectionType>
    <Name>Terminal server</Name>
    <Url>[2001:db8::10]:3391</Url>
    <RDP><UserName>EXAMPLE\user</UserName></RDP>
  </Connection>
</ArrayOfConnection>";

        private string fileName;

        [TestInitialize]
        public void CreateFileName()
        {
            this.fileName = Path.Combine(Path.GetTempPath(), "Terminals-" + Guid.NewGuid().ToString("N") + ImportDevolutionsRdm.FILE_EXTENSION);
        }

        [TestCleanup]
        public void DeleteFile()
        {
            if (File.Exists(this.fileName))
                File.Delete(this.fileName);
        }

        [TestMethod]
        public void Import_CurrentExport_ImportsSupportedConnectionsOnly()
        {
            var importer = new ImportDevolutionsRdm();

            List<FavoriteConfigurationElement> imported = this.Import(importer, CURRENT_EXPORT);

            CollectionAssert.AreEqual(new[] { "DC01", "web01", "kiosk", "Portal" }, imported.ConvertAll(favorite => favorite.Name));
            Assert.AreEqual(1, importer.SkippedConnections, "TeamViewer");
        }

        [TestMethod]
        public void Import_Rdp_ImportsAddressCredentialsAndFolderWithoutPassword()
        {
            FavoriteConfigurationElement rdp = this.Import(new ImportDevolutionsRdm(), CURRENT_EXPORT)[0];

            Assert.AreEqual(KnownConnectionConstants.RDP, rdp.Protocol);
            Assert.AreEqual("dc01.example.test", rdp.ServerName);
            Assert.AreEqual(3390, rdp.Port);
            Assert.AreEqual("admin", rdp.UserName);
            Assert.AreEqual("CONTOSO", rdp.DomainName);
            Assert.AreEqual("Domain controller", rdp.Notes);
            Assert.AreEqual("Contoso", rdp.Tags, "The nearest folder is the tag.");
            Assert.IsTrue(string.IsNullOrEmpty(rdp.EncryptedPassword), "Encrypted RDM password isn't imported.");
        }

        [TestMethod]
        public void Import_Ssh_UsesTerminalSettingsAndCredentialEntry()
        {
            FavoriteConfigurationElement ssh = this.Import(new ImportDevolutionsRdm(), CURRENT_EXPORT)[1];

            Assert.AreEqual("SSH", ssh.Protocol);
            Assert.AreEqual("192.0.2.21", ssh.ServerName);
            Assert.AreEqual(2222, ssh.Port);
            Assert.AreEqual("root", ssh.UserName);
            Assert.AreEqual("Linux", ssh.Tags);
        }

        [TestMethod]
        public void Import_Vnc_InheritsFolderCredentialsAndUsesDefaultPort()
        {
            FavoriteConfigurationElement vnc = this.Import(new ImportDevolutionsRdm(), CURRENT_EXPORT)[2];

            Assert.AreEqual("VNC", vnc.Protocol);
            Assert.AreEqual("kiosk.example.test", vnc.ServerName);
            Assert.AreEqual(5900, vnc.Port);
            Assert.AreEqual("operator", vnc.UserName);
            Assert.AreEqual("EXAMPLE", vnc.DomainName);
        }

        [TestMethod]
        public void Import_WebBrowser_ImportsUrl()
        {
            FavoriteConfigurationElement web = this.Import(new ImportDevolutionsRdm(), CURRENT_EXPORT)[3];

            Assert.AreEqual(KnownConnectionConstants.HTTPS, web.Protocol);
            Assert.AreEqual("portal.example.test", web.ServerName);
            Assert.AreEqual(8443, web.Port);
            Assert.AreEqual("https://portal.example.test:8443/login", web.Url);
        }

        [TestMethod]
        public void Import_OlderExport_ImportsIpv6AddressAndDomainFromUserName()
        {
            FavoriteConfigurationElement rdp = this.Import(new ImportDevolutionsRdm(), OLDER_EXPORT)[0];

            Assert.AreEqual("2001:db8::10", rdp.ServerName);
            Assert.AreEqual(3391, rdp.Port);
            Assert.AreEqual("user", rdp.UserName);
            Assert.AreEqual("EXAMPLE", rdp.DomainName);
        }

        [TestMethod]
        public void Import_EncryptedExport_ReturnsNothing()
        {
            File.WriteAllBytes(this.fileName, new byte[] { 0x1F, 0x8B, 0x08, 0x00, 0x7A, 0x41 });

            List<FavoriteConfigurationElement> imported = new ImportDevolutionsRdm().ImportFavorites(this.fileName);

            Assert.AreEqual(0, imported.Count);
        }

        [TestMethod]
        public void Importers_RdmExtension_UsesDevolutionsImporter()
        {
            File.WriteAllText(this.fileName, OLDER_EXPORT);

            List<FavoriteConfigurationElement> imported = new Importers(this.Persistence).ImportFavorites(this.fileName);

            Assert.AreEqual("Terminal server", imported[0].Name);
            StringAssert.Contains(new Importers(this.Persistence).GetProvidersDialogFilter(), "*.rdm");
        }

        [TestMethod]
        [DataRow("host", "host", "")]
        [DataRow("host:3390", "host", "3390")]
        [DataRow("[2001:db8::1]:3390", "2001:db8::1", "3390")]
        [DataRow("2001:db8::1", "2001:db8::1", "")]
        public void SplitHostPort_ReturnsHostAndPort(string address, string expectedHost, string expectedPort)
        {
            string port;
            string host = ImportDevolutionsRdm.SplitHostPort(address, out port);

            Assert.AreEqual(expectedHost, host);
            Assert.AreEqual(expectedPort, port);
        }

        private List<FavoriteConfigurationElement> Import(ImportDevolutionsRdm importer, string content)
        {
            File.WriteAllText(this.fileName, content);
            return importer.ImportFavorites(this.fileName);
        }
    }
}
