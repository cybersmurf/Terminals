using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.Data.Sqlite;
using Terminals.Data.Sql;

namespace Terminals.Configuration
{
    /// <summary>
    /// Creates zip archive of user data files in the folder chosen by the user
    /// (for example a folder synchronized to OneDrive or a network share)
    /// and keeps only configured number of the newest archives.
    /// Passwords stay encrypted in the archive, because the data files are copied as they are.
    /// Server databases aren't included, their backup is up to the database administrator.
    /// </summary>
    internal class DataBackup
    {
        internal const string FILE_PREFIX = "Terminals-backup-";

        internal const string FILE_EXTENSION = ".zip";

        private const string TIMESTAMP_FORMAT = "yyyyMMdd-HHmmss";

        private const string TEMP_EXTENSION = ".tmp";

        internal const int DEFAULT_KEEP_COUNT = 10;

        internal const int MAX_KEEP_COUNT = 999;

        /// <summary>
        /// Gets the minimal time between two automatic backups.
        /// </summary>
        internal static readonly TimeSpan AutomaticInterval = TimeSpan.FromDays(1);

        private readonly List<KeyValuePair<string, string>> files = new List<KeyValuePair<string, string>>();

        private readonly List<KeyValuePair<string, string>> directories = new List<KeyValuePair<string, string>>();

        private readonly List<KeyValuePair<string, string>> sqliteDatabases = new List<KeyValuePair<string, string>>();

        /// <summary>
        /// Gets the folder, where the archives are stored.
        /// </summary>
        internal string TargetFolder { get; private set; }

        /// <summary>
        /// Gets the number of newest archives kept in the target folder.
        /// </summary>
        internal int KeepCount { get; private set; }

        internal static string DefaultFolder
        {
            get
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                return Path.Combine(documents, "Terminals Backups");
            }
        }

        internal DataBackup(string targetFolder, int keepCount)
        {
            if (String.IsNullOrWhiteSpace(targetFolder))
                throw new ArgumentException("Backup folder has to be defined.", nameof(targetFolder));

            this.TargetFolder = targetFolder;
            this.KeepCount = NormalizeKeepCount(keepCount);
        }

        /// <summary>
        /// Creates backup of all data files of the application defined by the settings.
        /// Reads the settings immediately, so the backup itself can run in background.
        /// </summary>
        internal static DataBackup FromSettings(Settings settings)
        {
            return FromSettings(settings, settings.BackupFolder, settings.BackupKeepCount);
        }

        /// <summary>
        /// Creates backup of all data files of the application defined by the settings,
        /// but stores them in given folder. Reads the settings immediately.
        /// </summary>
        internal static DataBackup FromSettings(Settings settings, string targetFolder, int keepCount)
        {
            var backup = new DataBackup(targetFolder, keepCount);
            FileLocations locations = settings.FileLocations;
            backup.AddFile(locations.Configuration);
            backup.AddFile(locations.Favorites);
            backup.AddFile(locations.Credentials);
            backup.AddFile(FileLocations.HistoryFullFileName);
            backup.AddFile(FileLocations.ToolStripsFullFileName);
            backup.AddDirectory(FileLocations.ThumbsDirectoryFullPath, FileLocations.THUMBS_DIRECTORY);

            if (UsesSqlite(settings))
                backup.AddSqliteDatabase(GetSqliteFile(settings.ConnectionString));

            return backup;
        }

        private static bool UsesSqlite(Settings settings)
        {
            const byte SQL_PERSISTENCE = 1;
            return settings.PersistenceType == SQL_PERSISTENCE &&
                   String.Equals(settings.DatabaseProvider, SqliteDialect.ID, StringComparison.OrdinalIgnoreCase);
        }

        private static string GetSqliteFile(string connectionString)
        {
            var builder = new SqliteConnectionStringBuilder(connectionString ?? string.Empty);
            return builder.DataSource;
        }

        internal static int NormalizeKeepCount(int keepCount)
        {
            if (keepCount < 1)
                return 1;

            return Math.Min(keepCount, MAX_KEEP_COUNT);
        }

        /// <summary>
        /// Adds the file to the archive under its file name. Missing files are skipped during the backup.
        /// </summary>
        internal void AddFile(string fullPath)
        {
            AddSource(this.files, fullPath, Path.GetFileName(fullPath ?? string.Empty));
        }

        /// <summary>
        /// Adds all files from the directory including subdirectories under given name.
        /// Missing directory is skipped during the backup.
        /// </summary>
        internal void AddDirectory(string fullPath, string entryName)
        {
            AddSource(this.directories, fullPath, entryName);
        }

        /// <summary>
        /// Adds consistent copy of SQLite database file. The database may be opened by the application,
        /// so the copy is created by SQLite backup, not as a file copy.
        /// </summary>
        internal void AddSqliteDatabase(string databaseFile)
        {
            AddSource(this.sqliteDatabases, databaseFile, Path.GetFileName(databaseFile ?? string.Empty));
        }

        private static void AddSource(List<KeyValuePair<string, string>> sources, string fullPath, string entryName)
        {
            if (String.IsNullOrWhiteSpace(fullPath) || String.IsNullOrWhiteSpace(entryName))
                return;

            sources.Add(new KeyValuePair<string, string>(fullPath, entryName));
        }

        /// <summary>
        /// Returns true, if there is no archive in target folder, which is newer than automatic backup interval.
        /// </summary>
        internal bool IsDue(DateTime now)
        {
            DateTime? last = this.FindLastBackupTime();
            return !last.HasValue || now - last.Value >= AutomaticInterval;
        }

        /// <summary>
        /// Gets the time of the newest archive in the target folder or null, if there is no archive.
        /// </summary>
        internal DateTime? FindLastBackupTime()
        {
            FileInfo newest = this.FindBackups().FirstOrDefault();
            if (newest == null)
                return null;

            return ParseTimestamp(newest);
        }

        /// <summary>
        /// Gets all archives in the target folder ordered from the newest.
        /// </summary>
        internal List<FileInfo> FindBackups()
        {
            var folder = new DirectoryInfo(this.TargetFolder);
            if (!folder.Exists)
                return new List<FileInfo>();

            return folder.GetFiles(FILE_PREFIX + "*" + FILE_EXTENSION)
                .Select(file => new { File = file, Time = ParseTimestamp(file) })
                .OrderByDescending(candidate => candidate.Time)
                .ThenByDescending(candidate => candidate.File.LastWriteTimeUtc)
                .Select(candidate => candidate.File)
                .ToList();
        }

        private static DateTime ParseTimestamp(FileInfo file)
        {
            string name = Path.GetFileNameWithoutExtension(file.Name);
            if (name.Length >= FILE_PREFIX.Length + TIMESTAMP_FORMAT.Length)
            {
                string timestamp = name.Substring(FILE_PREFIX.Length, TIMESTAMP_FORMAT.Length);
                DateTime parsed;
                if (DateTime.TryParseExact(timestamp, TIMESTAMP_FORMAT, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsed))
                    return parsed;
            }

            return file.LastWriteTime;
        }

        /// <summary>
        /// Creates new archive in target folder and removes the oldest archives over the keep count.
        /// The archive is written under temporary name first, so not finished archive never looks like a backup.
        /// Returns full path of created archive.
        /// </summary>
        internal string Run(DateTime now)
        {
            Directory.CreateDirectory(this.TargetFolder);
            string archive = this.CreateArchiveName(now);
            string tempArchive = archive + TEMP_EXTENSION;
            try
            {
                this.WriteArchive(tempArchive);
                File.Move(tempArchive, archive);
            }
            finally
            {
                DeleteIfExists(tempArchive);
            }

            this.RemoveOldBackups();
            return archive;
        }

        private string CreateArchiveName(DateTime now)
        {
            string baseName = FILE_PREFIX + now.ToString(TIMESTAMP_FORMAT, CultureInfo.InvariantCulture);
            string archive = Path.Combine(this.TargetFolder, baseName + FILE_EXTENSION);
            int counter = 2;
            while (File.Exists(archive))
            {
                archive = Path.Combine(this.TargetFolder, String.Format("{0}-{1}{2}", baseName, counter, FILE_EXTENSION));
                counter++;
            }

            return archive;
        }

        private void WriteArchive(string archiveFile)
        {
            using (var stream = new FileStream(archiveFile, FileMode.CreateNew, FileAccess.Write))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, string> file in this.files)
                {
                    AddFileEntry(zip, file.Key, UniqueEntryName(usedNames, file.Value));
                }

                foreach (KeyValuePair<string, string> directory in this.directories)
                {
                    AddDirectoryEntries(zip, directory.Key, UniqueEntryName(usedNames, directory.Value));
                }

                foreach (KeyValuePair<string, string> database in this.sqliteDatabases)
                {
                    AddSqliteEntry(zip, database.Key, UniqueEntryName(usedNames, database.Value));
                }
            }
        }

        private static string UniqueEntryName(HashSet<string> usedNames, string entryName)
        {
            string candidate = entryName;
            int counter = 2;
            while (!usedNames.Add(candidate))
            {
                candidate = String.Format("{0}_{1}{2}", Path.GetFileNameWithoutExtension(entryName), counter,
                    Path.GetExtension(entryName));
                counter++;
            }

            return candidate;
        }

        private static void AddFileEntry(ZipArchive zip, string sourceFile, string entryName)
        {
            if (!File.Exists(sourceFile))
                return;

            // the application may have the file open, read it even if somebody writes into it
            using (var source = new FileStream(sourceFile, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            {
                ZipArchiveEntry entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
                entry.LastWriteTime = File.GetLastWriteTime(sourceFile);
                using (Stream target = entry.Open())
                {
                    source.CopyTo(target);
                }
            }
        }

        private static void AddDirectoryEntries(ZipArchive zip, string sourceDirectory, string entryName)
        {
            if (!Directory.Exists(sourceDirectory))
                return;

            string root = Path.GetFullPath(sourceDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(root.Length).Replace(Path.DirectorySeparatorChar, '/');
                AddFileEntry(zip, file, entryName + "/" + relative);
            }
        }

        private static void AddSqliteEntry(ZipArchive zip, string databaseFile, string entryName)
        {
            if (!File.Exists(databaseFile))
                return;

            string copy = Path.Combine(Path.GetTempPath(), "Terminals-backup-" + Guid.NewGuid().ToString("N") + ".db");
            try
            {
                CopySqliteDatabase(databaseFile, copy);
                AddFileEntry(zip, copy, entryName);
            }
            finally
            {
                DeleteIfExists(copy);
            }
        }

        private static void CopySqliteDatabase(string databaseFile, string copy)
        {
            // no pooling, otherwise the pool keeps the copy open and it can't be deleted
            var sourceBuilder = new SqliteConnectionStringBuilder
            {
                DataSource = databaseFile,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            };

            var targetBuilder = new SqliteConnectionStringBuilder
            {
                DataSource = copy,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            };

            using (var source = new SqliteConnection(sourceBuilder.ToString()))
            using (var target = new SqliteConnection(targetBuilder.ToString()))
            {
                source.Open();
                target.Open();
                source.BackupDatabase(target);
            }
        }

        private void RemoveOldBackups()
        {
            foreach (FileInfo oldBackup in this.FindBackups().Skip(this.KeepCount))
            {
                try
                {
                    oldBackup.Delete();
                }
                catch (Exception exception)
                {
                    Logging.Error("Unable to delete old backup " + oldBackup.FullName, exception);
                }
            }
        }

        private static void DeleteIfExists(string file)
        {
            if (File.Exists(file))
                File.Delete(file);
        }
    }
}
