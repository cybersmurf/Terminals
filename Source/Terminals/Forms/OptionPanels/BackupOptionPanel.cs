using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Services;

namespace Terminals.Forms
{
    /// <summary>
    /// Automatic backup of the data files into folder chosen by the user.
    /// </summary>
    internal partial class BackupOptionPanel : UserControl, IOptionPanel
    {
        private const string CHOOSE_CLOUD_FOLDER = "Choose folder of OneDrive, Google Drive, Dropbox, ...";

        private const string NO_CLOUD_FOLDER = "No OneDrive, Google Drive, Dropbox or other cloud folder found";

        private readonly Settings settings = Settings.Instance;

        private List<CloudFolder> cloudFolders = new List<CloudFolder>();

        private bool updatingCloudSelection;

        public BackupOptionPanel()
        {
            InitializeComponent();
            this.numKeepCount.Maximum = DataBackup.MAX_KEEP_COUNT;
        }

        /// <summary>
        /// Gets or sets the detection of the cloud folders, replaceable in tests.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal Func<List<CloudFolder>> DetectCloudFolders { get; set; } = () => new CloudFolders().Detect();

        /// <summary>
        /// Gets or sets the check of the master password, replaceable in tests.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal Func<bool> IsMasterPasswordDefined { get; set; } =
            () => !String.IsNullOrEmpty(Settings.Instance.MasterPasswordHash);

        private string SelectedFolder
        {
            get
            {
                string folder = this.txtBackupFolder.Text.Trim();
                return String.IsNullOrEmpty(folder) ? DataBackup.DefaultFolder : folder;
            }
        }

        public void LoadSettings()
        {
            this.chkBackupEnabled.Checked = this.settings.BackupEnabled;
            this.txtBackupFolder.Text = this.settings.BackupFolder;
            this.txtBackupFolder.SelectionStart = this.txtBackupFolder.Text.Length;
            this.numKeepCount.Value = this.settings.BackupKeepCount;
            this.lblMasterPassword.Visible = !this.IsMasterPasswordDefined();
            this.LoadCloudFolders();
            this.UpdateFolderState();
        }

        private void LoadCloudFolders()
        {
            try
            {
                this.cloudFolders = this.DetectCloudFolders();
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to find cloud folders.", exception);
                this.cloudFolders = new List<CloudFolder>();
            }

            this.cmbCloudFolder.BeginUpdate();
            this.cmbCloudFolder.Items.Clear();
            bool found = this.cloudFolders.Count > 0;
            this.cmbCloudFolder.Items.Add(found ? CHOOSE_CLOUD_FOLDER : NO_CLOUD_FOLDER);
            foreach (CloudFolder folder in this.cloudFolders)
            {
                this.cmbCloudFolder.Items.Add(folder);
            }

            this.cmbCloudFolder.SelectedIndex = 0;
            this.cmbCloudFolder.Enabled = found;
            this.cmbCloudFolder.EndUpdate();
        }

        public void SaveSettings()
        {
            this.settings.BackupEnabled = this.chkBackupEnabled.Checked;
            this.settings.BackupFolder = this.txtBackupFolder.Text.Trim();
            this.settings.BackupKeepCount = (int)this.numKeepCount.Value;
        }

        private void ButtonBrowse_Click(object sender, EventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select the folder for backups";
                dialog.ShowNewFolderButton = true;
                if (Directory.Exists(this.SelectedFolder))
                    dialog.SelectedPath = this.SelectedFolder;

                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    this.txtBackupFolder.Text = dialog.SelectedPath;
                    this.txtBackupFolder.SelectionStart = this.txtBackupFolder.Text.Length;
                    this.UpdateFolderState();
                }
            }
        }

        private void CmbCloudFolder_SelectionChangeCommitted(object sender, EventArgs e)
        {
            var cloudFolder = this.cmbCloudFolder.SelectedItem as CloudFolder;
            if (cloudFolder == null || this.updatingCloudSelection)
                return;

            this.txtBackupFolder.Text = cloudFolder.BackupFolder;
            this.txtBackupFolder.SelectionStart = this.txtBackupFolder.Text.Length;
            this.UpdateFolderState();
        }

        /// <summary>
        /// Shows, who sends the selected folder to the cloud, and selects the cloud folder in the list.
        /// </summary>
        private void UpdateFolderState()
        {
            CloudFolder cloudFolder = CloudFolders.FindContaining(this.cloudFolders, this.SelectedFolder);
            this.lblFolderState.Text = cloudFolder == null
                ? "The backup stays only on this computer, choose a cloud folder to keep it also outside."
                : String.Format("{0} sends the backup to the cloud.", cloudFolder.Name);

            this.updatingCloudSelection = true;
            try
            {
                int index = cloudFolder == null ? 0 : this.cmbCloudFolder.Items.IndexOf(cloudFolder);
                this.cmbCloudFolder.SelectedIndex = Math.Max(index, 0);
            }
            finally
            {
                this.updatingCloudSelection = false;
            }

            this.UpdateLastBackupLabel();
        }

        private void ButtonBackupNow_Click(object sender, EventArgs e)
        {
            Cursor previousCursor = this.Cursor;
            this.Cursor = Cursors.WaitCursor;
            try
            {
                DataBackup backup = DataBackup.FromSettings(this.settings, this.SelectedFolder, (int)this.numKeepCount.Value);
                string archive = backup.Run(DateTime.Now);
                Logging.Info("Data backup created: " + archive);
                this.UpdateLastBackupLabel();
                string message = String.Format("The backup was created:\r\n{0}", archive);
                CloudFolder cloudFolder = CloudFolders.FindContaining(this.cloudFolders, archive);
                if (cloudFolder != null)
                    message += String.Format("\r\n\r\n{0} sends it to the cloud.", cloudFolder.Name);

                MessageBox.Show(this, message, "Terminals", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception exception)
            {
                Logging.Error("Data backup failed.", exception);
                string message = String.Format("Unable to create the backup.\r\n{0}", exception.Message);
                MessageBox.Show(this, message, "Terminals", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                this.Cursor = previousCursor;
            }
        }

        private void ButtonOpenFolder_Click(object sender, EventArgs e)
        {
            string folder = this.SelectedFolder;
            if (Directory.Exists(folder))
            {
                ExternalLinks.OpenPath(folder);
                return;
            }

            string message = String.Format("The folder doesn't exist yet, it will be created by the first backup.\r\n{0}", folder);
            MessageBox.Show(this, message, "Terminals", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void TxtBackupFolder_Leave(object sender, EventArgs e)
        {
            this.UpdateFolderState();
        }

        private void UpdateLastBackupLabel()
        {
            this.lblLastBackup.Text = "Last backup: " + this.FindLastBackupText();
        }

        private string FindLastBackupText()
        {
            try
            {
                DateTime? last = new DataBackup(this.SelectedFolder, 1).FindLastBackupTime();
                return last.HasValue ? last.Value.ToString("g") : "none";
            }
            catch (Exception exception)
            {
                Logging.Info("Unable to find the last backup: " + exception.Message);
                return "unknown";
            }
        }
    }
}
