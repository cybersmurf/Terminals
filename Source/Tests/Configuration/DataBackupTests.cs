using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;

namespace Tests.Configuration
{
    [TestClass]
    public class DataBackupTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 15, 10, 20, 30);

        private string root;

        private string source;

        private string target;

        [TestInitialize]
        public void CreateFolders()
        {
            this.root = Path.Combine(Path.GetTempPath(), "TerminalsBackupTests", Guid.NewGuid().ToString("N"));
            this.source = Path.Combine(this.root, "Data");
            this.target = Path.Combine(this.root, "Backups");
            Directory.CreateDirectory(this.source);
        }

        [TestCleanup]
        public void DeleteFolders()
        {
            if (Directory.Exists(this.root))
                Directory.Delete(this.root, true);
        }

        [TestMethod]
        public void Run_CreatesArchiveWithFilesAndDirectories_SkipsMissingSources()
        {
            string favorites = this.WriteSourceFile("Favorites.xml", "<favorites />");
            this.WriteSourceFile(@"Thumbs\first.png", "first");
            this.WriteSourceFile(@"Thumbs\Icons\second.png", "second");
            var backup = new DataBackup(this.target, DataBackup.DEFAULT_KEEP_COUNT);
            backup.AddFile(favorites);
            backup.AddFile(Path.Combine(this.source, "Missing.xml"));
            backup.AddDirectory(Path.Combine(this.source, "Thumbs"), "Thumbs");
            backup.AddDirectory(Path.Combine(this.source, "MissingDirectory"), "MissingDirectory");

            string archive = backup.Run(Now);

            Assert.AreEqual("Terminals-backup-20261215-102030.zip", Path.GetFileName(archive), "The name has to contain the time.");
            Dictionary<string, string> entries = ReadArchive(archive);
            CollectionAssert.AreEquivalent(new[] { "Favorites.xml", "Thumbs/first.png", "Thumbs/Icons/second.png" },
                entries.Keys.ToArray(), "Archive has to contain existing files with directory structure only.");
            Assert.AreEqual("<favorites />", entries["Favorites.xml"], "File content has to be stored as it is.");
            Assert.AreEqual(0, Directory.GetFiles(this.target, "*.tmp").Length, "Temporary archive has to be removed.");
        }

        [TestMethod]
        public void Run_FilesWithTheSameName_AreStoredUnderUniqueNames()
        {
            string first = this.WriteSourceFile(@"First\Favorites.xml", "first");
            string second = this.WriteSourceFile(@"Second\Favorites.xml", "second");
            var backup = new DataBackup(this.target, DataBackup.DEFAULT_KEEP_COUNT);
            backup.AddFile(first);
            backup.AddFile(second);

            Dictionary<string, string> entries = ReadArchive(backup.Run(Now));

            Assert.AreEqual("first", entries["Favorites.xml"]);
            Assert.AreEqual("second", entries["Favorites_2.xml"], "Second file can't overwrite the first one.");
        }

        [TestMethod]
        public void Run_FileOpenedForWriting_IsBackedUp()
        {
            string favorites = this.WriteSourceFile("Favorites.xml", "opened");
            var backup = new DataBackup(this.target, DataBackup.DEFAULT_KEEP_COUNT);
            backup.AddFile(favorites);

            Dictionary<string, string> entries;
            using (new FileStream(favorites, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
            {
                entries = ReadArchive(backup.Run(Now));
            }

            Assert.AreEqual("opened", entries["Favorites.xml"], "Application may keep the file open.");
        }

        [TestMethod]
        public void Run_MoreArchivesThanKeepCount_RemovesTheOldest()
        {
            var backup = new DataBackup(this.target, 3);
            backup.AddFile(this.WriteSourceFile("Favorites.xml", "data"));

            for (int day = 0; day < 5; day++)
            {
                backup.Run(Now.AddDays(day));
            }

            string[] expected =
            {
                "Terminals-backup-20261219-102030.zip",
                "Terminals-backup-20261218-102030.zip",
                "Terminals-backup-20261217-102030.zip"
            };
            string[] kept = backup.FindBackups().Select(file => file.Name).ToArray();
            CollectionAssert.AreEqual(expected, kept, "Only the newest archives have to be kept.");
        }

        [TestMethod]
        public void Run_TwiceInTheSameSecond_CreatesBothArchives()
        {
            var backup = new DataBackup(this.target, DataBackup.DEFAULT_KEEP_COUNT);
            backup.AddFile(this.WriteSourceFile("Favorites.xml", "data"));

            string first = backup.Run(Now);
            string second = backup.Run(Now);

            Assert.AreNotEqual(first, second);
            Assert.AreEqual(2, backup.FindBackups().Count, "Manual backup can't overwrite the previous one.");
        }

        [TestMethod]
        public void IsDue_RespectsAutomaticInterval()
        {
            var backup = new DataBackup(this.target, DataBackup.DEFAULT_KEEP_COUNT);
            backup.AddFile(this.WriteSourceFile("Favorites.xml", "data"));
            Assert.IsTrue(backup.IsDue(Now), "Not existing backup folder means no backup yet.");

            backup.Run(Now);

            Assert.AreEqual(Now, backup.FindLastBackupTime(), "The time is taken from the archive name.");
            Assert.IsFalse(backup.IsDue(Now.AddHours(23)), "Backup is done only once a day.");
            Assert.IsTrue(backup.IsDue(Now.Add(DataBackup.AutomaticInterval)), "Backup is due after one day.");
        }

        [TestMethod]
        public void Run_OpenedSqliteDatabase_StoresConsistentCopy()
        {
            string database = Path.Combine(this.source, "Terminals.db");
            var builder = new SqliteConnectionStringBuilder { DataSource = database, Pooling = false };
            string extracted = Path.Combine(this.root, "Restored.db");

            using (var connection = new SqliteConnection(builder.ToString()))
            {
                connection.Open();
                Execute(connection, "CREATE TABLE Favorites (Name TEXT); INSERT INTO Favorites VALUES ('server');");
                var backup = new DataBackup(this.target, DataBackup.DEFAULT_KEEP_COUNT);
                backup.AddSqliteDatabase(database);

                // the application keeps the database open, while the backup runs
                string archive = backup.Run(Now);
                ExtractEntry(archive, "Terminals.db", extracted);
            }

            var restoredBuilder = new SqliteConnectionStringBuilder { DataSource = extracted, Pooling = false };
            using (var restored = new SqliteConnection(restoredBuilder.ToString()))
            {
                restored.Open();
                using (SqliteCommand command = restored.CreateCommand())
                {
                    command.CommandText = "SELECT Name FROM Favorites";
                    Assert.AreEqual("server", command.ExecuteScalar(), "Backup has to contain the database data.");
                }
            }
        }

        [TestMethod]
        public void NormalizeKeepCount_KeepsValueInAllowedRange()
        {
            Assert.AreEqual(1, DataBackup.NormalizeKeepCount(0));
            Assert.AreEqual(5, DataBackup.NormalizeKeepCount(5));
            Assert.AreEqual(DataBackup.MAX_KEEP_COUNT, DataBackup.NormalizeKeepCount(int.MaxValue));
        }

        [TestMethod]
        public void Constructor_EmptyFolder_Throws()
        {
            Assert.ThrowsExactly<ArgumentException>(() => new DataBackup(" ", 1));
        }

        private string WriteSourceFile(string relativePath, string content)
        {
            string fullPath = Path.Combine(this.source, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllText(fullPath, content);
            return fullPath;
        }

        private static void Execute(SqliteConnection connection, string sql)
        {
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = sql;
                command.ExecuteNonQuery();
            }
        }

        private static Dictionary<string, string> ReadArchive(string archive)
        {
            using (var zip = new ZipArchive(File.OpenRead(archive), ZipArchiveMode.Read))
            {
                return zip.Entries.ToDictionary(entry => entry.FullName, ReadEntry);
            }
        }

        private static string ReadEntry(ZipArchiveEntry entry)
        {
            using (var reader = new StreamReader(entry.Open()))
            {
                return reader.ReadToEnd();
            }
        }

        private static void ExtractEntry(string archive, string entryName, string targetFile)
        {
            using (var zip = new ZipArchive(File.OpenRead(archive), ZipArchiveMode.Read))
            using (Stream entry = zip.GetEntry(entryName).Open())
            using (FileStream file = File.Create(targetFile))
            {
                entry.CopyTo(file);
            }
        }
    }
}
