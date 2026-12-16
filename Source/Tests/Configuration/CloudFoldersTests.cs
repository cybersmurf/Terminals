using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using Terminals.Configuration;

namespace Tests.Configuration
{
    [TestClass]
    public class CloudFoldersTests
    {
        private const string TEST_KEY = @"Software\Terminals.Tests";

        private string root;

        private string profile;

        private string appData;

        private string localAppData;

        private string registryPath;

        private RegistryKey registryRoot;

        private readonly Dictionary<string, string> environment = new Dictionary<string, string>();

        private readonly List<KeyValuePair<string, string>> drives = new List<KeyValuePair<string, string>>();

        [TestInitialize]
        public void CreateFolders()
        {
            this.root = Path.Combine(Path.GetTempPath(), "TerminalsCloudTests", Guid.NewGuid().ToString("N"));
            this.profile = this.CreateFolder("Profile");
            this.appData = this.CreateFolder(@"Profile\AppData\Roaming");
            this.localAppData = this.CreateFolder(@"Profile\AppData\Local");
            this.registryPath = TEST_KEY + @"\" + Guid.NewGuid().ToString("N");
            this.registryRoot = Registry.CurrentUser.CreateSubKey(this.registryPath);
        }

        [TestCleanup]
        public void DeleteFolders()
        {
            this.registryRoot.Dispose();
            Registry.CurrentUser.DeleteSubKeyTree(this.registryPath, false);
            if (Directory.Exists(this.root))
                Directory.Delete(this.root, true);
        }

        [TestMethod]
        public void OneDriveAccounts_FromRegistry_AreFoundWithNames()
        {
            string business = this.CreateFolder("OneDrive - Contoso");
            string personal = this.CreateFolder("OneDrive");
            this.WriteOneDriveAccount("Business1", business, "Contoso");
            this.WriteOneDriveAccount("Personal", personal, null);
            this.WriteOneDriveAccount("Business2", Path.Combine(this.root, "Missing"), "Removed");

            List<CloudFolder> found = this.Detect();

            Assert.AreEqual(2, found.Count, "Only existing folders are offered.");
            Assert.AreEqual("OneDrive (Contoso)", found.Single(folder => folder.Path == business).Name);
            Assert.AreEqual("OneDrive (Personal)", found.Single(folder => folder.Path == personal).Name);
        }

        [TestMethod]
        public void OneDrive_RegistryAndEnvironment_IsListedOnce()
        {
            string business = this.CreateFolder("OneDrive - Contoso");
            this.WriteOneDriveAccount("Business1", business, "Contoso");
            this.environment["OneDriveCommercial"] = business + @"\";
            this.environment["OneDrive"] = business;

            List<CloudFolder> found = this.Detect();

            Assert.AreEqual(1, found.Count, "Same folder from more sources has to be listed once.");
            Assert.AreEqual("Contoso", found[0].Account, "Registry with account name has priority.");
        }

        [TestMethod]
        public void OneDrive_OnlyEnvironment_IsFound()
        {
            string personal = this.CreateFolder("OneDrive");
            this.environment["OneDriveConsumer"] = personal;

            CloudFolder found = this.Detect().Single();

            Assert.AreEqual(CloudFolders.ONEDRIVE, found.Provider);
            Assert.AreEqual(personal, found.Path);
        }

        [TestMethod]
        public void GoogleDriveDrive_WithMyDrive_OffersOnlyMyDrive()
        {
            string drive = this.CreateFolder("G");
            string myDrive = this.CreateFolder(@"G\My Drive");
            this.CreateFolder(@"G\Shared drives");
            this.CreateFolder(@"G\.shortcut-targets-by-id");
            this.drives.Add(new KeyValuePair<string, string>(drive, CloudFolders.GOOGLE_DRIVE_LABEL));

            CloudFolder found = this.Detect().Single();

            Assert.AreEqual(CloudFolders.GOOGLE_DRIVE, found.Provider);
            Assert.AreEqual(myDrive, found.Path, "Files can't be written into the root of the drive.");
        }

        [TestMethod]
        public void GoogleDriveDrive_TranslatedNames_OffersVisibleTopFolders()
        {
            string drive = this.CreateFolder("G");
            this.CreateFolder(@"G\Můj disk");
            this.CreateFolder(@"G\Ostatní počítače");
            this.CreateFolder(@"G\$RECYCLE.BIN");
            this.drives.Add(new KeyValuePair<string, string>(drive, CloudFolders.GOOGLE_DRIVE_LABEL));
            this.drives.Add(new KeyValuePair<string, string>(this.CreateFolder("D"), "Data"));

            List<string> names = this.Detect().Select(folder => folder.Account).ToList();

            CollectionAssert.AreEquivalent(new[] { "Můj disk", "Ostatní počítače" }, names,
                "Without known 'My Drive' the user chooses from the visible folders.");
        }

        [TestMethod]
        public void GoogleDrive_MountPointFromRegistry_IsFound()
        {
            this.CreateFolder("GoogleDrive");
            string myDrive = this.CreateFolder(@"GoogleDrive\My Drive");
            using (RegistryKey key = this.registryRoot.CreateSubKey(CloudFolders.GOOGLE_DRIVE_KEY))
            {
                key.SetValue(CloudFolders.GOOGLE_DRIVE_MOUNT_VALUE, Path.Combine(this.root, "GoogleDrive"));
            }

            Assert.AreEqual(myDrive, this.Detect().Single().Path);
        }

        [TestMethod]
        public void GoogleDrive_MirroredMyDrive_IsFound()
        {
            string myDrive = this.CreateFolder(@"Profile\My Drive");

            CloudFolder found = this.Detect().Single();

            Assert.AreEqual(CloudFolders.GOOGLE_DRIVE, found.Provider);
            Assert.AreEqual(myDrive, found.Path);
        }

        [TestMethod]
        public void Dropbox_PersonalAndBusiness_AreFound()
        {
            string personal = this.CreateFolder("Dropbox");
            string business = this.CreateFolder("Dropbox (Contoso)");
            this.CreateFolder(@"Profile\AppData\Local\Dropbox");
            string json = String.Format("{{\"personal\": {{\"path\": \"{0}\", \"host\": 1}}, \"business\": {{\"path\": \"{1}\", \"is_team\": true}}}}",
                personal.Replace(@"\", @"\\"), business.Replace(@"\", @"\\"));
            File.WriteAllText(Path.Combine(this.localAppData, "Dropbox", "info.json"), json);

            List<string> names = this.Detect().Select(folder => folder.Name).ToList();

            CollectionAssert.AreEquivalent(new[] { "Dropbox (Personal)", "Dropbox (Business)" }, names);
        }

        [TestMethod]
        public void BrokenDropboxInfo_DoesntStopOtherClients()
        {
            this.CreateFolder(@"Profile\AppData\Roaming\Dropbox");
            File.WriteAllText(Path.Combine(this.appData, "Dropbox", "info.json"), "{ broken");
            string iCloud = this.CreateFolder(@"Profile\iCloudDrive");

            CloudFolder found = this.Detect().Single();

            Assert.AreEqual(iCloud, found.Path);
        }

        [TestMethod]
        public void ProfileFolders_ICloudAndBox_AreFound()
        {
            this.CreateFolder(@"Profile\iCloudDrive");
            this.CreateFolder(@"Profile\Box");

            List<string> providers = this.Detect().Select(folder => folder.Provider).ToList();

            CollectionAssert.AreEquivalent(new[] { CloudFolders.ICLOUD, CloudFolders.BOX }, providers);
        }

        [TestMethod]
        public void NextcloudConfig_SyncFolders_AreFound()
        {
            string first = this.CreateFolder("Nextcloud");
            string second = this.CreateFolder("Work");
            this.CreateFolder(@"Profile\AppData\Roaming\Nextcloud");
            string config = "[Accounts]\r\n0\\url=https://cloud.example.com\r\n" +
                            "0\\Folders\\1\\localPath=" + first.Replace('\\', '/') + "/\r\n" +
                            "0\\FoldersWithPlaceholders\\2\\localPath=" + second.Replace('\\', '/') + "/\r\n" +
                            "0\\Folders\\1\\targetPath=/\r\n";
            File.WriteAllText(Path.Combine(this.appData, "Nextcloud", "nextcloud.cfg"), config);

            List<string> paths = this.Detect().Select(folder => folder.Path).ToList();

            CollectionAssert.AreEquivalent(new[] { first, second }, paths);
        }

        [TestMethod]
        public void NothingInstalled_ReturnsEmptyList()
        {
            Assert.AreEqual(0, this.Detect().Count);
        }

        [TestMethod]
        public void FindContaining_ReturnsMostNestedFolder()
        {
            var oneDrive = new CloudFolder(CloudFolders.ONEDRIVE, string.Empty, @"C:\Users\me\OneDrive");
            var nested = new CloudFolder(CloudFolders.NEXTCLOUD, string.Empty, @"C:\Users\me\OneDrive\Nextcloud");
            var folders = new[] { oneDrive, nested };

            Assert.AreSame(oneDrive, CloudFolders.FindContaining(folders, @"C:\Users\me\OneDrive\Terminals Backups"));
            Assert.AreSame(oneDrive, CloudFolders.FindContaining(folders, @"c:\users\me\onedrive\"));
            Assert.AreSame(nested, CloudFolders.FindContaining(folders, @"C:\Users\me\OneDrive\Nextcloud\Backups"));
            Assert.IsNull(CloudFolders.FindContaining(folders, @"C:\Users\me\OneDrive2\Backups"), "Prefix of the name isn't a subfolder.");
            Assert.IsNull(CloudFolders.FindContaining(folders, string.Empty));
        }

        [TestMethod]
        public void BackupFolder_IsInsideSynchronizedFolder()
        {
            var folder = new CloudFolder(CloudFolders.DROPBOX, "Personal", @"C:\Users\me\Dropbox\");

            Assert.AreEqual(@"C:\Users\me\Dropbox", folder.Path, "Trailing separator is removed.");
            Assert.AreEqual(@"C:\Users\me\Dropbox\Terminals Backups", folder.BackupFolder);
            Assert.AreEqual(@"Dropbox (Personal): C:\Users\me\Dropbox", folder.ToString());
        }

        private List<CloudFolder> Detect()
        {
            var detector = new CloudFolders(new[] { this.registryRoot }, this.ReadEnvironment,
                this.profile, this.appData, this.localAppData, () => this.drives);
            return detector.Detect();
        }

        private string ReadEnvironment(string name)
        {
            string value;
            return this.environment.TryGetValue(name, out value) ? value : null;
        }

        private void WriteOneDriveAccount(string name, string folder, string displayName)
        {
            using (RegistryKey key = this.registryRoot.CreateSubKey(CloudFolders.ONEDRIVE_ACCOUNTS_KEY + @"\" + name))
            {
                key.SetValue("UserFolder", folder);
                if (displayName != null)
                    key.SetValue("DisplayName", displayName);
            }
        }

        private string CreateFolder(string relativePath)
        {
            string path = Path.Combine(this.root, relativePath);
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
