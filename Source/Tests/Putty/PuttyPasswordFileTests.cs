using System;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Plugins.Putty;

namespace Tests.Putty
{
    [TestClass]
    public class PuttyPasswordFileTests
    {
        private string folder;

        [TestInitialize]
        public void Setup()
        {
            this.folder = Path.Combine(Path.GetTempPath(), "TerminalsTests", Guid.NewGuid().ToString("N"));
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(this.folder))
                Directory.Delete(this.folder, true);
        }

        [DataRow("plain", "plain")]
        [DataRow("my server", "\"my server\"")]
        [DataRow("", "\"\"")]
        [DataRow("a\"b", "\"a\\\"b\"")]
        [DataRow(@"C:\my dir\", "\"C:\\my dir\\\\\"")]
        [DataRow(@"C:\my dir\a\\b", "\"C:\\my dir\\a\\\\b\"")]
        [TestMethod]
        public void Quote_FollowsWindowsCommandLineRules(string value, string expected)
        {
            Assert.AreEqual(expected, ArgumentsBuilder.Quote(value));
        }

        [TestMethod]
        public void Create_WritesPasswordAsUtf8WithoutBom()
        {
            using (PuttyPasswordFile file = PuttyPasswordFile.Create("heslo-ěšč", this.folder))
            {
                byte[] content = File.ReadAllBytes(file.Path);
                CollectionAssert.AreEqual(new UTF8Encoding(false).GetBytes("heslo-ěšč"), content);
            }
        }

        [TestMethod]
        public void Dispose_DeletesFile()
        {
            string path;
            using (PuttyPasswordFile file = PuttyPasswordFile.Create("secret", this.folder))
            {
                path = file.Path;
                Assert.IsTrue(File.Exists(path));
            }

            Assert.IsFalse(File.Exists(path));
        }

        [TestMethod]
        public void Create_EmptyPassword_ReturnsNull()
        {
            Assert.IsNull(PuttyPasswordFile.Create(string.Empty, this.folder));
            Assert.IsNull(PuttyPasswordFile.Create(null, this.folder));
        }

        [TestMethod]
        public void BundledPutty_SupportsPasswordFile()
        {
            string putty = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins", "Putty", "Resources", "putty.exe");
            if (!File.Exists(putty))
                Assert.Inconclusive("PuTTY isn't in the output folder.");

            // -pwfile is available since 0.77, 0.81 fixed CVE-2024-31497 (P-521 key recovery)
            var version = System.Diagnostics.FileVersionInfo.GetVersionInfo(putty);
            Assert.IsTrue(new Version(version.FileMajorPart, version.FileMinorPart) >= new Version(0, 81), "PuTTY " + version.ProductVersion);
        }
    }
}
