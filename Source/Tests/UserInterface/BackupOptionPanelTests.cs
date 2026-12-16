using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Forms;
using Tests.Helpers;

namespace Tests.UserInterface
{
    [STATestClass]
    public class BackupOptionPanelTests
    {
        private static readonly string CloudRoot = Path.Combine(Path.GetTempPath(), "TerminalsBackupPanelTests");

        private readonly CloudFolder oneDrive = new CloudFolder(CloudFolders.ONEDRIVE, "Contoso", Path.Combine(CloudRoot, "OneDrive"));

        private readonly CloudFolder googleDrive = new CloudFolder(CloudFolders.GOOGLE_DRIVE, string.Empty, Path.Combine(CloudRoot, "My Drive"));

        private Settings settings;

        private string originalFolder;

        [TestInitialize]
        public void RememberSettings()
        {
            this.settings = Settings.Instance;
            this.originalFolder = this.settings.BackupFolder;
            this.settings.BackupFolder = Path.Combine(Path.GetTempPath(), "TerminalsLocalBackups");
        }

        [TestCleanup]
        public void RestoreSettings()
        {
            this.settings.BackupFolder = this.originalFolder;
        }

        [TestMethod]
        public void CloudFolder_Selected_SetsBackupFolderInside()
        {
            using (BackupOptionPanel panel = this.CreatePanel(true, this.oneDrive, this.googleDrive))
            {
                ComboBox cloud = Find<ComboBox>(panel, "cmbCloudFolder");
                Assert.AreEqual(3, cloud.Items.Count, "Hint and the found folders.");
                Assert.IsTrue(cloud.Enabled);
                StringAssert.Contains(Find<Label>(panel, "lblFolderState").Text, "only on this computer");

                cloud.SelectedIndex = 2;
                PrivateAccess.Invoke(panel, "CmbCloudFolder_SelectionChangeCommitted", cloud, EventArgs.Empty);
                panel.SaveSettings();

                Assert.AreEqual(this.googleDrive.BackupFolder, this.settings.BackupFolder);
                Assert.AreEqual("Google Drive sends the backup to the cloud.", Find<Label>(panel, "lblFolderState").Text);
            }
        }

        [TestMethod]
        public void SavedFolderInCloud_Loaded_SelectsTheCloudFolder()
        {
            this.settings.BackupFolder = Path.Combine(this.oneDrive.Path, "Backups", "Terminals");

            using (BackupOptionPanel panel = this.CreatePanel(true, this.oneDrive, this.googleDrive))
            {
                Assert.AreSame(this.oneDrive, Find<ComboBox>(panel, "cmbCloudFolder").SelectedItem);
                Assert.AreEqual("OneDrive (Contoso) sends the backup to the cloud.", Find<Label>(panel, "lblFolderState").Text);
            }
        }

        [TestMethod]
        public void NoCloudFolder_DisablesTheList()
        {
            using (BackupOptionPanel panel = this.CreatePanel(true))
            {
                ComboBox cloud = Find<ComboBox>(panel, "cmbCloudFolder");
                Assert.IsFalse(cloud.Enabled);
                StringAssert.StartsWith(cloud.Text, "No OneDrive, Google Drive");
            }
        }

        [TestMethod]
        public void FailedDetection_KeepsPanelUsable()
        {
            using (var panel = new BackupOptionPanel())
            {
                panel.DetectCloudFolders = () => { throw new UnauthorizedAccessException("denied"); };
                panel.IsMasterPasswordDefined = () => true;
                panel.LoadSettings();

                Assert.IsFalse(Find<ComboBox>(panel, "cmbCloudFolder").Enabled);
            }
        }

        [TestMethod]
        public void MasterPasswordWarning_ShownOnlyWithoutMasterPassword()
        {
            using (BackupOptionPanel withoutPassword = this.CreatePanel(false, this.oneDrive))
            using (BackupOptionPanel withPassword = this.CreatePanel(true, this.oneDrive))
            {
                Assert.IsTrue(Find<Label>(withoutPassword, "lblMasterPassword").Visible, "Without master password");
                Assert.IsFalse(Find<Label>(withPassword, "lblMasterPassword").Visible, "With master password");
            }
        }

        private BackupOptionPanel CreatePanel(bool masterPassword, params CloudFolder[] cloudFolders)
        {
            var panel = new BackupOptionPanel();
            panel.DetectCloudFolders = () => new List<CloudFolder>(cloudFolders);
            panel.IsMasterPasswordDefined = () => masterPassword;
            // visible state of the labels is evaluated only for created controls
            panel.CreateControl();
            panel.LoadSettings();
            return panel;
        }

        private static TControl Find<TControl>(Control parent, string name)
            where TControl : Control
        {
            return (TControl)parent.Controls.Find(name, true).Single();
        }
    }
}
