using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;

namespace Terminals.Configuration
{
    /// <summary>
    /// Finds local folders synchronized to cloud storages by their desktop clients,
    /// so the backup can be sent to OneDrive, Google Drive, Dropbox and others without accounts or API keys.
    /// Reads only the places, where the clients publish their folders. Only existing folders are returned.
    /// </summary>
    internal class CloudFolders
    {
        internal const string ONEDRIVE = "OneDrive";

        internal const string GOOGLE_DRIVE = "Google Drive";

        internal const string DROPBOX = "Dropbox";

        internal const string ICLOUD = "iCloud Drive";

        internal const string BOX = "Box";

        internal const string NEXTCLOUD = "Nextcloud";

        internal const string OWNCLOUD = "ownCloud";

        internal const string ONEDRIVE_ACCOUNTS_KEY = @"Software\Microsoft\OneDrive\Accounts";

        internal const string GOOGLE_DRIVE_KEY = @"Software\Google\DriveFS";

        internal const string GOOGLE_DRIVE_POLICY_KEY = @"Software\Policies\Google\DriveFS";

        internal const string GOOGLE_DRIVE_MOUNT_VALUE = "DefaultMountPoint";

        /// <summary>
        /// Volume label of the drive created by Google Drive for desktop.
        /// </summary>
        internal const string GOOGLE_DRIVE_LABEL = "Google Drive";

        internal const string GOOGLE_MY_DRIVE = "My Drive";

        private const string PERSONAL_ACCOUNT = "Personal";

        private const string BUSINESS_ACCOUNT = "Business";

        // Nextcloud and ownCloud clients: "0\Folders\1\localPath=C:/Users/me/Nextcloud/"
        private static readonly Regex syncFolderLine = new Regex(@"^\s*\d+\\Folders(?:WithPlaceholders)?\\\d+\\localPath\s*=\s*(.+?)\s*$",
            RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private readonly IList<RegistryKey> registryRoots;

        private readonly Func<string, string> readEnvironment;

        private readonly string userProfile;

        private readonly string appData;

        private readonly string localAppData;

        private readonly Func<IEnumerable<KeyValuePair<string, string>>> readDrives;

        public CloudFolders()
            : this(new[] { Registry.CurrentUser, Registry.LocalMachine },
                Environment.GetEnvironmentVariable,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                ReadLocalDrives)
        {
        }

        /// <param name="registryRoots">Registry keys searched in given order, current user first.</param>
        /// <param name="readEnvironment">Reads environment variable, returns null for missing variable.</param>
        /// <param name="userProfile">User profile folder.</param>
        /// <param name="appData">Roaming application data folder.</param>
        /// <param name="localAppData">Local application data folder.</param>
        /// <param name="readDrives">Returns root and volume label of local drives.</param>
        internal CloudFolders(IList<RegistryKey> registryRoots, Func<string, string> readEnvironment,
            string userProfile, string appData, string localAppData,
            Func<IEnumerable<KeyValuePair<string, string>>> readDrives)
        {
            this.registryRoots = registryRoots;
            this.readEnvironment = readEnvironment;
            this.userProfile = userProfile;
            this.appData = appData;
            this.localAppData = localAppData;
            this.readDrives = readDrives;
        }

        /// <summary>
        /// Finds existing synchronized folders. Each folder is listed once. A client,
        /// which can't be read, is skipped, so it never prevents finding the other ones.
        /// </summary>
        internal List<CloudFolder> Detect()
        {
            var candidates = new List<CloudFolder>();
            this.Collect(candidates, this.FindOneDrive);
            this.Collect(candidates, this.FindGoogleDrive);
            this.Collect(candidates, this.FindDropbox);
            this.Collect(candidates, () => this.FindInProfile(ICLOUD, "iCloudDrive"));
            this.Collect(candidates, () => this.FindInProfile(BOX, "Box"));
            this.Collect(candidates, () => FindSyncClientFolders(NEXTCLOUD, this.CombineAppData(NEXTCLOUD, "nextcloud.cfg")));
            this.Collect(candidates, () => FindSyncClientFolders(OWNCLOUD, this.CombineAppData(OWNCLOUD, "owncloud.cfg")));

            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return candidates.Where(folder => !String.IsNullOrEmpty(folder.Path) && paths.Add(folder.Path))
                .Where(folder => Directory.Exists(folder.Path))
                .ToList();
        }

        /// <summary>
        /// Returns the synchronized folder containing given folder or null, if the folder isn't synchronized.
        /// The most nested folder wins, e.g. a Nextcloud folder inside OneDrive.
        /// </summary>
        internal static CloudFolder FindContaining(IEnumerable<CloudFolder> folders, string folder)
        {
            return folders.Where(candidate => candidate.Contains(folder))
                .OrderByDescending(candidate => candidate.Path.Length)
                .FirstOrDefault();
        }

        private void Collect(List<CloudFolder> found, Func<IEnumerable<CloudFolder>> find)
        {
            try
            {
                found.AddRange(find());
            }
            catch (Exception exception)
            {
                Logging.Info("Unable to find cloud folder: " + exception.Message);
            }
        }

        private IEnumerable<CloudFolder> FindOneDrive()
        {
            var found = new List<CloudFolder>();
            RegistryKey currentUser = this.registryRoots.FirstOrDefault();
            if (currentUser != null)
            {
                using (RegistryKey accounts = currentUser.OpenSubKey(ONEDRIVE_ACCOUNTS_KEY))
                {
                    if (accounts != null)
                        found.AddRange(accounts.GetSubKeyNames().Select(name => ReadOneDriveAccount(accounts, name)));
                }
            }

            found.Add(new CloudFolder(ONEDRIVE, PERSONAL_ACCOUNT, this.readEnvironment("OneDriveConsumer")));
            found.Add(new CloudFolder(ONEDRIVE, BUSINESS_ACCOUNT, this.readEnvironment("OneDriveCommercial")));
            found.Add(new CloudFolder(ONEDRIVE, string.Empty, this.readEnvironment("OneDrive")));
            return found;
        }

        private static CloudFolder ReadOneDriveAccount(RegistryKey accounts, string name)
        {
            using (RegistryKey account = accounts.OpenSubKey(name))
            {
                string folder = account == null ? null : account.GetValue("UserFolder") as string;
                string displayName = account == null ? null : account.GetValue("DisplayName") as string;
                if (String.IsNullOrWhiteSpace(displayName))
                    displayName = name.StartsWith(PERSONAL_ACCOUNT, StringComparison.OrdinalIgnoreCase) ? PERSONAL_ACCOUNT : BUSINESS_ACCOUNT;

                return new CloudFolder(ONEDRIVE, displayName.Trim(), folder);
            }
        }

        private IEnumerable<CloudFolder> FindGoogleDrive()
        {
            var mountPoints = new List<string>();
            foreach (RegistryKey root in this.registryRoots)
            {
                mountPoints.Add(ReadMountPoint(root, GOOGLE_DRIVE_POLICY_KEY));
                mountPoints.Add(ReadMountPoint(root, GOOGLE_DRIVE_KEY));
            }

            mountPoints.AddRange(this.readDrives()
                .Where(drive => String.Equals(drive.Value, GOOGLE_DRIVE_LABEL, StringComparison.OrdinalIgnoreCase))
                .Select(drive => drive.Key));

            List<CloudFolder> found = mountPoints.Where(mountPoint => !String.IsNullOrWhiteSpace(mountPoint))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .SelectMany(FindMyDrive)
                .ToList();

            // mirrored "My Drive" and the folder of older Backup and Sync client
            found.Add(new CloudFolder(GOOGLE_DRIVE, string.Empty, this.CombineProfile(GOOGLE_MY_DRIVE)));
            found.Add(new CloudFolder(GOOGLE_DRIVE, string.Empty, this.CombineProfile(GOOGLE_DRIVE)));
            return found;
        }

        private static string ReadMountPoint(RegistryKey root, string keyPath)
        {
            using (RegistryKey key = root.OpenSubKey(keyPath))
            {
                string value = key == null ? null : key.GetValue(GOOGLE_DRIVE_MOUNT_VALUE) as string;
                if (String.IsNullOrWhiteSpace(value))
                    return null;

                value = Environment.ExpandEnvironmentVariables(value.Trim());
                // only drive letter, e.g. "G" or "G:"
                if (value.Length <= 2 && Char.IsLetter(value[0]) && (value.Length == 1 || value[1] == ':'))
                    return value[0] + @":\";

                return value;
            }
        }

        /// <summary>
        /// Files can be written only into "My Drive" of the mounted drive, not into its root.
        /// The folder name is translated, so if there is no "My Drive", all visible top level folders are offered
        /// and the user recognizes the right one.
        /// </summary>
        private static IEnumerable<CloudFolder> FindMyDrive(string mountPoint)
        {
            var root = new DirectoryInfo(mountPoint);
            if (!root.Exists)
                return Enumerable.Empty<CloudFolder>();

            List<DirectoryInfo> visible = root.GetDirectories()
                .Where(directory => (directory.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                .Where(directory => !directory.Name.StartsWith(".", StringComparison.Ordinal) &&
                                    !directory.Name.StartsWith("$", StringComparison.Ordinal))
                .OrderBy(directory => directory.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            DirectoryInfo myDrive = visible.FirstOrDefault(directory =>
                String.Equals(directory.Name, GOOGLE_MY_DRIVE, StringComparison.OrdinalIgnoreCase));
            if (myDrive != null)
                visible = new List<DirectoryInfo> { myDrive };

            return visible.Select(directory => new CloudFolder(GOOGLE_DRIVE, directory.Name, directory.FullName)).ToList();
        }

        private IEnumerable<CloudFolder> FindDropbox()
        {
            var found = new List<CloudFolder>();
            foreach (string folder in new[] { this.appData, this.localAppData })
            {
                if (String.IsNullOrEmpty(folder))
                    continue;

                string infoFile = Path.Combine(folder, DROPBOX, "info.json");
                if (File.Exists(infoFile))
                    found.AddRange(ParseDropboxInfo(File.ReadAllText(infoFile)));
            }

            return found;
        }

        /// <summary>
        /// Reads accounts from Dropbox info.json: {"personal": {"path": "..."}, "business": {"path": "..."}}.
        /// </summary>
        internal static List<CloudFolder> ParseDropboxInfo(string json)
        {
            var found = new List<CloudFolder>();
            JObject info = JObject.Parse(json);
            foreach (JProperty account in info.Properties())
            {
                var details = account.Value as JObject;
                string path = details == null ? null : (string)details["path"];
                if (!String.IsNullOrWhiteSpace(path))
                    found.Add(new CloudFolder(DROPBOX, ToAccountName(account.Name), path));
            }

            return found;
        }

        private static string ToAccountName(string key)
        {
            if (String.IsNullOrEmpty(key))
                return string.Empty;

            return Char.ToUpperInvariant(key[0]) + key.Substring(1);
        }

        private IEnumerable<CloudFolder> FindInProfile(string provider, string folderName)
        {
            return new[] { new CloudFolder(provider, string.Empty, this.CombineProfile(folderName)) };
        }

        private static IEnumerable<CloudFolder> FindSyncClientFolders(string provider, string configFile)
        {
            if (String.IsNullOrEmpty(configFile) || !File.Exists(configFile))
                return Enumerable.Empty<CloudFolder>();

            return ParseSyncClientConfig(provider, File.ReadAllText(configFile));
        }

        /// <summary>
        /// Reads synchronized folders from configuration of Nextcloud or ownCloud desktop client.
        /// </summary>
        internal static List<CloudFolder> ParseSyncClientConfig(string provider, string config)
        {
            return syncFolderLine.Matches(config ?? string.Empty)
                .Cast<Match>()
                .Select(match => match.Groups[1].Value.Replace('/', Path.DirectorySeparatorChar))
                .Select(path => new CloudFolder(provider, string.Empty, path))
                .ToList();
        }

        private string CombineProfile(string folderName)
        {
            return String.IsNullOrEmpty(this.userProfile) ? null : Path.Combine(this.userProfile, folderName);
        }

        private string CombineAppData(string folderName, string fileName)
        {
            return String.IsNullOrEmpty(this.appData) ? null : Path.Combine(this.appData, folderName, fileName);
        }

        /// <summary>
        /// Only local fixed drives, because asking a disconnected network drive for its label may take long.
        /// Google Drive for desktop creates local drive.
        /// </summary>
        private static IEnumerable<KeyValuePair<string, string>> ReadLocalDrives()
        {
            var drives = new List<KeyValuePair<string, string>>();
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                        drives.Add(new KeyValuePair<string, string>(drive.RootDirectory.FullName, drive.VolumeLabel));
                }
                catch (IOException)
                {
                    // drive disappeared or isn't accessible
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            return drives;
        }
    }
}
