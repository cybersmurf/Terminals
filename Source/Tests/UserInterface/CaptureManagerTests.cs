using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals.CaptureManager;
using Terminals.Configuration;
using Terminals.Data;
using Tests.FilePersisted;

namespace Tests.UserInterface
{
    [TestClass]
    public class CaptureManagerTests
    {
        private string exportRoot;

        public TestContext TestContext { get; set; }

        [TestInitialize]
        public void CreateExportFolder()
        {
            this.exportRoot = Path.Combine(Path.GetTempPath(), "TerminalsCaptureTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(this.exportRoot);
        }

        [TestCleanup]
        public void DeleteExportFolder()
        {
            if (Directory.Exists(this.exportRoot))
                Directory.Delete(this.exportRoot, true);
        }

        [TestMethod]
        public void NoTab_PerformScreenCapture_TakesScreenShot()
        {
            this.ConfigureSettings();
            var expectedFiles = this.GetFilesCountInCaptureDirectory() + 1;
            var tabControl = new TabControl.TabControl();
            IFavorite favorite = new Mock<IFavorite>().Object;
            CaptureManager.PerformScreenCapture(tabControl, favorite);
            var actualFiles = this.GetFilesCountInCaptureDirectory();
            Assert.AreEqual(expectedFiles, actualFiles, "Screen capture should create new file in capture direcotry.");
        }

        [TestMethod]
        public void CopyCaptures_CreatesTargetFolderAndCopiesFiles()
        {
            string first = this.WriteExportSource("first.png", "first");
            string second = this.WriteExportSource("second.png", "second");
            string target = Path.Combine(this.exportRoot, "Export", "Shared");

            List<string> copies = CaptureManager.CopyCaptures(new[] { first, second }, target);

            CollectionAssert.AreEqual(new[] { Path.Combine(target, "first.png"), Path.Combine(target, "second.png") }, copies);
            Assert.AreEqual("second", File.ReadAllText(copies[1]), "Content has to be copied.");
            Assert.IsTrue(File.Exists(first), "Original capture has to stay in capture manager.");
        }

        [TestMethod]
        public void CopyCaptures_ExistingFile_IsNotOverwritten()
        {
            string capture = this.WriteExportSource("capture.png", "new");
            string target = Path.Combine(this.exportRoot, "Export");
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "capture.png"), "existing");

            List<string> firstCopy = CaptureManager.CopyCaptures(new[] { capture }, target);
            List<string> secondCopy = CaptureManager.CopyCaptures(new[] { capture }, target);

            Assert.AreEqual("existing", File.ReadAllText(Path.Combine(target, "capture.png")));
            Assert.AreEqual(Path.Combine(target, "capture (2).png"), firstCopy[0]);
            Assert.AreEqual(Path.Combine(target, "capture (3).png"), secondCopy[0]);
        }

        private string WriteExportSource(string name, string content)
        {
            string fullPath = Path.Combine(this.exportRoot, name);
            File.WriteAllText(fullPath, content);
            return fullPath;
        }

        private void ConfigureSettings()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            var settings = Settings.Instance;
            settings.CaptureRoot = this.TestContext.DeploymentDirectory;
            settings.EnableCaptureToFolder = true;
        }

        private int GetFilesCountInCaptureDirectory()
        {
            return Directory.GetFiles(this.TestContext.DeploymentDirectory).Length;
        }
    }
}
