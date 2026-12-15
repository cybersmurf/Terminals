using System;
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
        private readonly Settings settings = Settings.Instance;

        public BackupOptionPanel()
        {
            InitializeComponent();
            this.numKeepCount.Maximum = DataBackup.MAX_KEEP_COUNT;
        }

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
            this.UpdateLastBackupLabel();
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
                    this.UpdateLastBackupLabel();
                }
            }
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
            this.UpdateLastBackupLabel();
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
