using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals;
using Terminals.Common.Connections;
using Terminals.Integration.Import;
using Terminals.Integration.Import.JumpDesktop;
using Tests.FilePersisted;

namespace Tests.Integrations
{
    [TestClass]
    public class JumpDesktopImporterTests : FilePersistedTestLab
    {
        /// <summary>
        /// Like the examples in Jump Desktop documentation, including trailing commas.
        /// </summary>
        private const string RDP_COMPUTER = @"{
  ""TypeCode"": 1,
  ""UniqueId"": ""c1"",
  ""DisplayName"": ""Office PC"",
  ""TcpHostName"": ""office.example.test"",
  ""TcpPort"": 3390,
  ""ProtocolTypeCode"": 0,
  ""Username"": ""EXAMPLE\\worker"",
  ""Tags"": [""Office, Prague"", ""Work""],
  ""UseAllMonitors"": true,
  ""RDGatewayUniqueId"": ""g1"",
}";

        private const string VNC_COMPUTER = @"{ ""TypeCode"": 1, ""UniqueId"": ""c2"", ""DisplayName"": ""Raspberry"", ""TcpHostName"": ""192.0.2.30"", ""ProtocolTypeCode"": 1 }";

        private const string FLUID_COMPUTER = @"{ ""TypeCode"": 1, ""UniqueId"": ""c3"", ""DisplayName"": ""Mac"", ""TcpHostName"": ""mac.example.test"", ""ProtocolTypeCode"": 2 }";

        private const string GATEWAY = @"{ ""TypeCode"": 3, ""UniqueId"": ""g1"", ""DisplayName"": ""Gateway"", ""TcpHostName"": ""gw.example.test"", ""TcpPort"": 8443, ""Username"": ""gwuser"", ""Domain"": null, }";

        private const string SSH_SERVER = @"{ ""TypeCode"": 2, ""UniqueId"": ""s1"", ""DisplayName"": ""Bastion"", ""TcpHostName"": ""bastion.example.test"", ""TcpPort"": 22 }";

        private string fileName;

        [TestCleanup]
        public void DeleteFile()
        {
            if (this.fileName != null && File.Exists(this.fileName))
                File.Delete(this.fileName);
        }

        [TestMethod]
        public void Import_SingleRdpComputer_ImportsPropertiesAndTags()
        {
            this.WriteFile(ImportJumpDesktop.FILE_EXTENSION, RDP_COMPUTER);

            FavoriteConfigurationElement rdp = new ImportJumpDesktop().ImportFavorites(this.fileName)[0];

            Assert.AreEqual("Office PC", rdp.Name);
            Assert.AreEqual(KnownConnectionConstants.RDP, rdp.Protocol);
            Assert.AreEqual("office.example.test", rdp.ServerName);
            Assert.AreEqual(3390, rdp.Port);
            Assert.AreEqual("worker", rdp.UserName);
            Assert.AreEqual("EXAMPLE", rdp.DomainName);
            Assert.AreEqual("Office Prague,Work", rdp.Tags);
            Assert.IsTrue(rdp.UseMultimon);
            Assert.IsTrue(string.IsNullOrEmpty(rdp.TsgwHostname), "Gateway isn't part of single file.");
        }

        [TestMethod]
        public void Import_Archive_ImportsComputersWithGatewayAndSkipsFluid()
        {
            this.WriteArchive(RDP_COMPUTER, VNC_COMPUTER, FLUID_COMPUTER, GATEWAY, SSH_SERVER);
            var importer = new ImportJumpDesktop(ImportJumpDesktop.ARCHIVE_EXTENSION);

            List<FavoriteConfigurationElement> imported = importer.ImportFavorites(this.fileName);

            CollectionAssert.AreEqual(new[] { "Office PC", "Raspberry" }, imported.ConvertAll(favorite => favorite.Name));
            Assert.AreEqual(1, importer.SkippedConnections, "Fluid protocol");
            FavoriteConfigurationElement rdp = imported[0];
            Assert.AreEqual("gw.example.test:8443", rdp.TsgwHostname);
            Assert.AreEqual(1, rdp.TsgwUsageMethod);
            Assert.IsTrue(rdp.TsgwSeparateLogin);
            Assert.AreEqual("gwuser", rdp.TsgwUsername);
            Assert.AreEqual("EXAMPLE", rdp.TsgwDomain, "Missing gateway domain uses the computer domain.");
            Assert.AreEqual("VNC", imported[1].Protocol);
            Assert.AreEqual(5900, imported[1].Port);
        }

        [TestMethod]
        public void Import_ArchiveWithInvalidEntry_ImportsValidEntries()
        {
            this.WriteArchive(VNC_COMPUTER, "{ not json");

            List<FavoriteConfigurationElement> imported = new ImportJumpDesktop(ImportJumpDesktop.ARCHIVE_EXTENSION).ImportFavorites(this.fileName);

            Assert.AreEqual(1, imported.Count);
        }

        [TestMethod]
        public void ArchiveWithMoreEntriesThanLimit_LoadArchive_RefusesArchive()
        {
            this.WriteArchive(VNC_COMPUTER, VNC_COMPUTER, VNC_COMPUTER, VNC_COMPUTER);

            Assert.AreEqual(0, ImportJumpDesktop.LoadArchive(this.fileName, 3, ImportJumpDesktop.MAX_TOTAL_SIZE).Count);
            Assert.AreEqual(4, ImportJumpDesktop.LoadArchive(this.fileName, 4, ImportJumpDesktop.MAX_TOTAL_SIZE).Count);
        }

        [TestMethod]
        public void ArchiveUnderstatingEntries_LoadArchive_CountsRealDirectoryRecords()
        {
            this.WriteArchive(VNC_COMPUTER, VNC_COMPUTER, VNC_COMPUTER, VNC_COMPUTER);
            byte[] archive = File.ReadAllBytes(this.fileName);
            int end = archive.Length - 22; // end of central directory without comment
            Assert.AreEqual(0x06054b50u, BitConverter.ToUInt32(archive, end));
            archive[end + 8] = 1; // entries on this disk
            archive[end + 10] = 1; // all entries
            archive[end + 12] = 46; // directory size
            archive[end + 13] = 0;
            File.WriteAllBytes(this.fileName, archive);

            Assert.AreEqual(0, ImportJumpDesktop.LoadArchive(this.fileName, 3, ImportJumpDesktop.MAX_TOTAL_SIZE).Count);
        }

        [TestMethod]
        public void ArchiveWithLongNames_IsDirectoryAllowed_RefusesLargeDirectory()
        {
            this.fileName = Path.Combine(Path.GetTempPath(), "Terminals-" + Guid.NewGuid().ToString("N") + ImportJumpDesktop.ARCHIVE_EXTENSION);
            using (var archive = new ZipArchive(File.Create(this.fileName), ZipArchiveMode.Create))
            {
                for (int index = 0; index < 3; index++)
                    archive.CreateEntry(new string('x', 2000) + index + ".jump");
            }

            using (FileStream file = File.OpenRead(this.fileName))
            {
                Assert.IsFalse(ImportJumpDesktop.IsDirectoryAllowed(file, 3), "Names longer than 512 bytes on average are refused.");
                Assert.IsTrue(ImportJumpDesktop.IsDirectoryAllowed(file, 12));
            }
        }

        [TestMethod]
        public void DataAfterArchive_IsDirectoryAllowed_RefusesArchiveWithoutEndRecordInTail()
        {
            this.WriteArchive(VNC_COMPUTER);
            using (FileStream file = File.Open(this.fileName, FileMode.Append))
                file.Write(new byte[70000], 0, 70000);

            using (FileStream file = File.OpenRead(this.fileName))
                Assert.IsFalse(ImportJumpDesktop.IsDirectoryAllowed(file, 10));
        }

        [TestMethod]
        public void SplitArchiveMarks_IsDirectoryAllowed_RefusesArchive()
        {
            this.WriteArchive(VNC_COMPUTER);
            byte[] archive = File.ReadAllBytes(this.fileName);
            int end = archive.Length - 22;
            archive[end + 4] = 0xFF; // disk number, ZIP64 sentinel
            archive[end + 5] = 0xFF;

            using (var file = new MemoryStream(archive))
                Assert.IsFalse(ImportJumpDesktop.IsDirectoryAllowed(file, 10));
        }

        [TestMethod]
        public void ArchiveOverTotalSize_LoadArchive_StopsWithinLimit()
        {
            this.WriteArchive(VNC_COMPUTER, VNC_COMPUTER, VNC_COMPUTER);
            int entrySize = Encoding.UTF8.GetByteCount(VNC_COMPUTER);

            var entries = ImportJumpDesktop.LoadArchive(this.fileName, ImportJumpDesktop.MAX_ENTRIES, 2 * entrySize + 10);

            Assert.AreEqual(2, entries.Count);
        }

        [TestMethod]
        public void EntryWithUnusedValues_ParseEntry_KeepsOnlyUsedProperties()
        {
            string json = @"{ ""Unknown"": [[1, 2], {""a"": [3]}], ""TcpHostName"": {""nested"": 1}, ""DisplayName"": ""PC"",
                ""Tags"": [""A"", [""skipped""], {""b"": 1}, ""B""], ""TcpPort"": 3390, }";

            var entry = ImportJumpDesktop.ParseEntry(json);

            CollectionAssert.AreEquivalent(new[] { "DisplayName", "Tags", "TcpPort" }, entry.Properties().Select(p => p.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "A", "B" }, entry["Tags"].Select(t => (string)t).ToArray());
        }

        [TestMethod]
        public void EntryWithDifferentCaseAndLongValues_ParseEntry_KeepsCanonicalNames()
        {
            string json = "{ \"tcphostname\": \"first\", \"TCPHOSTNAME\": \"second\", \"Username\": \"" + new string('u', 2000) +
                          "\", \"Tags\": [null, \"\", \"Work\", \"work\"], \"DisplayName\": \"PC\", \"DisplayName\": {} }";

            var entry = ImportJumpDesktop.ParseEntry(json);

            CollectionAssert.AreEquivalent(new[] { "TcpHostName", "Tags" }, entry.Properties().Select(p => p.Name).ToArray());
            Assert.AreEqual("second", (string)entry["TcpHostName"]);
            CollectionAssert.AreEqual(new[] { "Work" }, entry["Tags"].Select(t => (string)t).ToArray());
        }

        [TestMethod]
        [DataRow("[1, 2]")]
        [DataRow("{ \"DisplayName\": \"PC\"")]
        public void NotCompleteObject_ParseEntry_Throws(string json)
        {
            Assert.Throws<Newtonsoft.Json.JsonException>(() => ImportJumpDesktop.ParseEntry(json));
        }

        [TestMethod]
        public void Importers_JumpExtensions_AreRegistered()
        {
            this.WriteArchive(VNC_COMPUTER);
            var importers = new Importers(this.Persistence);

            List<FavoriteConfigurationElement> imported = importers.ImportFavorites(this.fileName);

            Assert.AreEqual("Raspberry", imported[0].Name);
            string filter = importers.GetProvidersDialogFilter();
            StringAssert.Contains(filter, "*.jump");
            StringAssert.Contains(filter, "*.jdz");
        }

        private void WriteFile(string extension, string content)
        {
            this.fileName = Path.Combine(Path.GetTempPath(), "Terminals-" + Guid.NewGuid().ToString("N") + extension);
            File.WriteAllText(this.fileName, content);
        }

        private void WriteArchive(params string[] entries)
        {
            this.fileName = Path.Combine(Path.GetTempPath(), "Terminals-" + Guid.NewGuid().ToString("N") + ImportJumpDesktop.ARCHIVE_EXTENSION);
            using (var archive = new ZipArchive(File.Create(this.fileName), ZipArchiveMode.Create))
            {
                for (int index = 0; index < entries.Length; index++)
                {
                    ZipArchiveEntry entry = archive.CreateEntry("servers/Computer - " + index + ".jump");
                    using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
                        writer.Write(entries[index]);
                }
            }
        }
    }
}
