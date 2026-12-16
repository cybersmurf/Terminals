using System;
using System.IO;

namespace Terminals.Configuration
{
    /// <summary>
    /// Local folder synchronized to a cloud storage by its desktop client (OneDrive, Google Drive, Dropbox, ...).
    /// Files written into the folder are sent to the cloud by the client, Terminals doesn't need the account.
    /// </summary>
    internal class CloudFolder
    {
        internal const string BACKUP_FOLDER_NAME = "Terminals Backups";

        internal CloudFolder(string provider, string account, string path)
        {
            this.Provider = provider;
            this.Account = account;
            this.Path = NormalizePath(path);
        }

        /// <summary>
        /// Gets the name of the cloud service, e.g. "OneDrive".
        /// </summary>
        internal string Provider { get; private set; }

        /// <summary>
        /// Gets the account or folder kind to distinguish more folders of the same service, may be empty.
        /// </summary>
        internal string Account { get; private set; }

        /// <summary>
        /// Gets the full path of the synchronized folder.
        /// </summary>
        internal string Path { get; private set; }

        /// <summary>
        /// Gets the folder for backups inside the synchronized folder.
        /// </summary>
        internal string BackupFolder
        {
            get { return System.IO.Path.Combine(this.Path, BACKUP_FOLDER_NAME); }
        }

        /// <summary>
        /// Gets the service name including the account, e.g. "OneDrive (Contoso)".
        /// </summary>
        internal string Name
        {
            get
            {
                if (String.IsNullOrEmpty(this.Account))
                    return this.Provider;

                return String.Format("{0} ({1})", this.Provider, this.Account);
            }
        }

        /// <summary>
        /// Returns true, if the folder is this synchronized folder or any of its subfolders.
        /// </summary>
        internal bool Contains(string folder)
        {
            string normalized = NormalizePath(folder);
            if (String.IsNullOrEmpty(normalized) || String.IsNullOrEmpty(this.Path))
                return false;

            if (String.Equals(normalized, this.Path, StringComparison.OrdinalIgnoreCase))
                return true;

            string parent = this.Path.EndsWith(System.IO.Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? this.Path
                : this.Path + System.IO.Path.DirectorySeparatorChar;
            return normalized.StartsWith(parent, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns full path without trailing separator (except of the drive root) or empty text for invalid path.
        /// </summary>
        internal static string NormalizePath(string path)
        {
            if (String.IsNullOrWhiteSpace(path))
                return string.Empty;

            try
            {
                string fullPath = System.IO.Path.GetFullPath(path.Trim());
                string root = System.IO.Path.GetPathRoot(fullPath);
                if (String.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase))
                    return fullPath;

                return fullPath.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException ||
                                              exception is PathTooLongException || exception is System.Security.SecurityException)
            {
                return string.Empty;
            }
        }

        public override string ToString()
        {
            return String.Format("{0}: {1}", this.Name, this.Path);
        }
    }
}
