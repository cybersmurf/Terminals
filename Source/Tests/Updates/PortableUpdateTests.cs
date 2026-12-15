using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Updates;

namespace Tests.Updates
{
    /// <summary>
    /// Replacement of portable installation by downloaded package. The update script runs hidden
    /// and doesn't start any application in tests.
    /// </summary>
    [TestClass]
    public class PortableUpdateTests
    {
        private string root;
        private string install;
        private string work;

        [TestInitialize]
        public void Setup()
        {
            this.root = Path.Combine(Path.GetTempPath(), "TerminalsPortableUpdateTests", Guid.NewGuid().ToString("N"));
            this.install = Path.Combine(this.root, "Terminals portable");
            this.work = Path.Combine(this.root, "work");
            Directory.CreateDirectory(this.install);
            File.WriteAllText(Path.Combine(this.install, "Terminals.exe"), "old exe");
            File.WriteAllText(Path.Combine(this.install, "Library.dll"), "old library");
            Directory.CreateDirectory(Path.Combine(this.install, "Data"));
            File.WriteAllText(Path.Combine(this.install, "Data", "Favorites.xml"), "user data");
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(this.root))
                Directory.Delete(this.root, true);
        }

        [TestMethod]
        public void WritableFolderWithApplication_IsPortable()
        {
            Assert.IsTrue(PortableUpdate.IsPortableInstallation(this.install));
            Assert.AreEqual(0, Directory.GetFiles(this.install, "WriteAccessCheck*").Length, "Probe file has to be removed.");
        }

        [TestMethod]
        public void FolderWithoutApplication_IsntPortable()
        {
            Assert.IsFalse(PortableUpdate.IsPortableInstallation(this.work));
        }

        [TestMethod]
        public void ProgramFiles_IsntPortable()
        {
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            Assert.IsFalse(PortableUpdate.IsPortableInstallation(Path.Combine(programFiles, "Terminals")));
        }

        [TestMethod]
        public void Extract_ValidPackage_ExtractsIntoStaging()
        {
            string package = this.CreatePackage(("Terminals.exe", "new exe"), ("Plugins/Rdp/Rdp.dll", "plugin"));
            var update = new PortableUpdate(this.install, this.work);

            update.Extract(package);

            Assert.AreEqual("new exe", File.ReadAllText(Path.Combine(update.StagingDirectory, "Terminals.exe")));
            Assert.AreEqual("plugin", File.ReadAllText(Path.Combine(update.StagingDirectory, "Plugins", "Rdp", "Rdp.dll")));
        }

        [TestMethod]
        public void Extract_EntryOutsideOfFolder_Throws()
        {
            string package = this.CreatePackage(("Terminals.exe", "new exe"), ("../evil.txt", "evil"));
            var update = new PortableUpdate(this.install, this.work);

            Assert.Throws<InvalidDataException>(() => update.Extract(package));
            Assert.IsFalse(File.Exists(Path.Combine(this.work, "evil.txt")));
        }

        [TestMethod]
        public void Extract_PackageWithoutApplication_Throws()
        {
            string package = this.CreatePackage(("readme.txt", "text"));
            Assert.Throws<InvalidDataException>(() => new PortableUpdate(this.install, this.work).Extract(package));
        }

        [TestMethod]
        public void Script_ReplacesFiles_KeepsUserDataAndBackup()
        {
            string package = this.CreatePackage(("Terminals.exe", "new exe"), ("Plugins/Web/Web.dll", "new plugin"));
            var update = new PortableUpdate(this.install, this.work);
            update.Extract(package);

            RunScript(update, 0);

            Assert.AreEqual("new exe", File.ReadAllText(Path.Combine(this.install, "Terminals.exe")));
            Assert.AreEqual("new plugin", File.ReadAllText(Path.Combine(this.install, "Plugins", "Web", "Web.dll")));
            Assert.AreEqual("old library", File.ReadAllText(Path.Combine(this.install, "Library.dll")), "Files not in package stay.");
            Assert.AreEqual("user data", File.ReadAllText(Path.Combine(this.install, "Data", "Favorites.xml")));
            Assert.AreEqual("old exe", File.ReadAllText(Path.Combine(update.BackupDirectory, "Terminals.exe")));
            Assert.IsFalse(Directory.Exists(update.StagingDirectory), "Staging folder is removed.");
            StringAssert.Contains(File.ReadAllText(update.LogFile), "Terminals were updated, 2 files replaced");
        }

        [TestMethod]
        public void Script_WaitsForProcessToExit()
        {
            string package = this.CreatePackage(("Terminals.exe", "new exe"));
            var update = new PortableUpdate(this.install, this.work);
            update.Extract(package);
            Process waiting = StartHiddenPing(3);

            Stopwatch watch = Stopwatch.StartNew();
            RunScript(update, waiting.Id);

            Assert.IsTrue(waiting.HasExited, "The script has to wait until the process exits.");
            Assert.IsTrue(watch.Elapsed >= TimeSpan.FromSeconds(1));
            Assert.AreEqual("new exe", File.ReadAllText(Path.Combine(this.install, "Terminals.exe")));
        }

        [TestMethod]
        public void Script_LockedFile_RestoresPreviousVersion()
        {
            string package = this.CreatePackage(("Library.dll", "new library"), ("Terminals.exe", "new exe"));
            var update = new PortableUpdate(this.install, this.work);
            update.Extract(package);

            using (new FileStream(Path.Combine(this.install, "Terminals.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                RunScript(update, 0);
            }

            Assert.AreEqual("old library", File.ReadAllText(Path.Combine(this.install, "Library.dll")), "Replaced file has to be restored.");
            Assert.AreEqual("old exe", File.ReadAllText(Path.Combine(this.install, "Terminals.exe")));
            string log = File.ReadAllText(update.LogFile);
            StringAssert.Contains(log, "Update failed");
            StringAssert.Contains(log, "Previous version was restored");
        }

        private static void RunScript(PortableUpdate update, int processId)
        {
            using (Process script = update.Start(processId, null))
            {
                Assert.IsTrue(script.WaitForExit(120000), "Update script didn't finish.");
            }
        }

        private static Process StartHiddenPing(int seconds)
        {
            var startInfo = new ProcessStartInfo("ping.exe", "-n " + seconds + " 127.0.0.1")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            return Process.Start(startInfo);
        }

        private string CreatePackage(params (string Name, string Content)[] entries)
        {
            Directory.CreateDirectory(this.root);
            string package = Path.Combine(this.root, "Terminals_v9.9.9.zip");
            using (FileStream stream = File.Create(package))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var entry in entries)
                {
                    ZipArchiveEntry zipEntry = archive.CreateEntry(entry.Name);
                    using (var writer = new StreamWriter(zipEntry.Open(), new UTF8Encoding(false)))
                    {
                        writer.Write(entry.Content);
                    }
                }
            }

            return package;
        }
    }
}
