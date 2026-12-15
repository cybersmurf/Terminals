using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using Terminals.Updates;

namespace Tests
{
    /// <summary>
    /// GitHub releases parsing, package selection and verified download of the package.
    /// </summary>
    [TestClass]
    public class UpdateReleasesTests
    {
        private const string RELEASES = @"[
{ ""tag_name"": ""v5.0.0-beta1"", ""prerelease"": true, ""published_at"": ""2026-12-01T10:00:00Z"" },
{ ""tag_name"": ""nightly"", ""published_at"": ""2026-12-02T10:00:00Z"" },
{ ""tag_name"": ""v4.2.0"", ""draft"": true, ""published_at"": null },
{ ""tag_name"": ""v4.1.0"", ""name"": ""Terminals 4.1"", ""published_at"": ""2026-11-20T10:00:00Z"",
  ""html_url"": ""https://example.test/releases/v4.1.0"",
  ""assets"": [
    { ""name"": ""SHA256SUMS.txt"", ""browser_download_url"": ""https://example.test/SHA256SUMS.txt"", ""size"": 200 },
    { ""name"": ""Terminals_v4.1.0_net10.zip"", ""browser_download_url"": ""https://example.test/net10.zip"", ""size"": 300, ""digest"": ""sha256:aa"" },
    { ""name"": ""Terminals_v4.1.0.zip"", ""browser_download_url"": ""https://example.test/net48.zip"", ""size"": 100 }
  ] },
{ ""tag_name"": ""4.0.1"", ""published_at"": ""2025-01-01T10:00:00Z"" }
]";

        private string downloadDirectory;

        public TestContext TestContext { get; set; }

        [TestInitialize]
        public void TestInitialize()
        {
            this.downloadDirectory = Path.Combine(this.TestContext.DeploymentDirectory, "Downloads_" + Guid.NewGuid().ToString("N"));
        }

        [TestCleanup]
        public void TestCleanup()
        {
            if (Directory.Exists(this.downloadDirectory))
                Directory.Delete(this.downloadDirectory, true);
        }

        [TestMethod]
        [DataRow("4.1.0", "4.1.0")]
        [DataRow("v4.1.0", "4.1.0")]
        [DataRow("V4.1", "4.1")]
        [DataRow("v4.1.0-beta2", "4.1.0")]
        [DataRow("5", "5.0")]
        public void ParseVersion_ValidTags(string tag, string expected)
        {
            Assert.AreEqual(new Version(expected), Release.ParseVersion(tag));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("nightly")]
        [DataRow("release-2026")]
        public void ParseVersion_InvalidTags_ReturnsNull(string tag)
        {
            Assert.IsNull(Release.ParseVersion(tag));
        }

        [TestMethod]
        public void SelectNewestRelease_IgnoresDraftsPrereleasesAndInvalidTags()
        {
            Release[] releases = JsonConvert.DeserializeObject<Release[]>(RELEASES);

            Release newest = UpdateManager.SelectNewestRelease(releases, new Version(4, 0, 1));

            Assert.AreEqual(new Version(4, 1, 0), newest.Version);
            Assert.AreEqual("https://example.test/releases/v4.1.0", newest.PageUrl);
        }

        [TestMethod]
        public void SelectNewestRelease_CurrentIsNewest_ReturnsNull()
        {
            Release[] releases = JsonConvert.DeserializeObject<Release[]>(RELEASES);

            Assert.IsNull(UpdateManager.SelectNewestRelease(releases, new Version(4, 1, 0)));
        }

        [TestMethod]
        public void SelectPackage_ReturnsPackageForRuntime()
        {
            Release release = JsonConvert.DeserializeObject<Release[]>(RELEASES).Single(r => r.TagName == "v4.1.0");

            Assert.AreEqual("Terminals_v4.1.0.zip", UpdateManager.SelectPackage(release.Assets, false).Name);
            Assert.AreEqual("Terminals_v4.1.0_net10.zip", UpdateManager.SelectPackage(release.Assets, true).Name);
            Assert.IsNull(UpdateManager.SelectPackage(null, false));
            Assert.IsNull(UpdateManager.SelectPackage(new List<ReleaseAsset>(), true));
        }

        [TestMethod]
        public void UpdateCheck_ReturnsReleasePageAndPackage()
        {
            var manager = new UpdateManager(() => RELEASES);
            Tests.FilePersisted.FilePersistedTestLab.SetDefaultFileLocations();
            if (File.Exists(Terminals.Configuration.FileLocations.LastUpdateCheck))
                File.Delete(Terminals.Configuration.FileLocations.LastUpdateCheck);

            ReleaseInfo info = manager.CheckForPublishedRelease(new Version(4, 0, 1));

            Assert.IsTrue(info.NewAvailable);
            Assert.AreEqual("4.1.0", info.Version);
            Assert.AreEqual("https://example.test/releases/v4.1.0", info.PageUrl);
            Assert.IsNotNull(info.Package, "Package for the running version has to be selected.");
        }

        [TestMethod]
        public void Download_ValidDigest_SavesFile()
        {
            byte[] content = Encoding.ASCII.GetBytes("package content");
            ReleaseAsset package = CreatePackage("Terminals_v4.1.0.zip", content, Sha256Digest(content));

            string file = this.Download(package, content);

            Assert.AreEqual(Path.Combine(this.downloadDirectory, "Terminals_v4.1.0.zip"), file);
            CollectionAssert.AreEqual(content, File.ReadAllBytes(file));
        }

        [TestMethod]
        public void Download_ExistingFile_UsesUniqueName()
        {
            byte[] content = Encoding.ASCII.GetBytes("package content");
            ReleaseAsset package = CreatePackage("Terminals_v4.1.0.zip", content, null);
            Directory.CreateDirectory(this.downloadDirectory);
            File.WriteAllText(Path.Combine(this.downloadDirectory, "Terminals_v4.1.0.zip"), "older download");

            string file = this.Download(package, content);

            Assert.AreEqual(Path.Combine(this.downloadDirectory, "Terminals_v4.1.0 (1).zip"), file);
        }

        [TestMethod]
        public void Download_WrongDigest_ThrowsAndDeletesFile()
        {
            byte[] content = Encoding.ASCII.GetBytes("package content");
            ReleaseAsset package = CreatePackage("Terminals_v4.1.0.zip", content, "sha256:" + new string('0', 64));

            AssertDownloadFails<InvalidDataException>(package, content);
            Assert.AreEqual(0, Directory.GetFiles(this.downloadDirectory).Length, "Not verified file can't stay on disk.");
        }

        [TestMethod]
        public void Download_WrongSize_Throws()
        {
            byte[] content = Encoding.ASCII.GetBytes("package content");
            ReleaseAsset package = CreatePackage("Terminals_v4.1.0.zip", content, null);
            package.Size = content.Length + 1;

            AssertDownloadFails<InvalidDataException>(package, content);
        }

        [TestMethod]
        public void Download_NameWithPath_Throws()
        {
            byte[] content = Encoding.ASCII.GetBytes("package content");
            ReleaseAsset package = CreatePackage(@"..\Terminals.exe", content, null);

            AssertDownloadFails<InvalidDataException>(package, content);
        }

        [TestMethod]
        public void ParseSha256_AcceptsOnlySha256Digest()
        {
            string hex = new string('a', 64);
            Assert.AreEqual(hex, UpdateDownloader.ParseSha256("sha256:" + hex));
            Assert.IsNull(UpdateDownloader.ParseSha256("sha512:" + hex));
            Assert.IsNull(UpdateDownloader.ParseSha256("sha256:abc"));
            Assert.IsNull(UpdateDownloader.ParseSha256(null));
        }

        private string Download(ReleaseAsset package, byte[] content)
        {
            using (var client = new HttpClient(new StaticContentHandler(content)))
            {
                var downloader = new UpdateDownloader(client);
                return downloader.DownloadAsync(package, this.downloadDirectory, CancellationToken.None).GetAwaiter().GetResult();
            }
        }

        private void AssertDownloadFails<TException>(ReleaseAsset package, byte[] content)
            where TException : Exception
        {
            try
            {
                this.Download(package, content);
            }
            catch (TException)
            {
                return;
            }

            Assert.Fail(typeof(TException).Name + " was expected.");
        }

        private static ReleaseAsset CreatePackage(string name, byte[] content, string digest)
        {
            return new ReleaseAsset
            {
                Name = name,
                DownloadUrl = "https://example.test/" + Uri.EscapeDataString(name),
                Size = content.Length,
                Digest = digest
            };
        }

        private static string Sha256Digest(byte[] content)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return "sha256:" + string.Concat(sha.ComputeHash(content).Select(b => b.ToString("x2")));
            }
        }

        private class StaticContentHandler : HttpMessageHandler
        {
            private readonly byte[] content;

            internal StaticContentHandler(byte[] content)
            {
                this.content = content;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(this.content) };
                return Task.FromResult(response);
            }
        }
    }
}
