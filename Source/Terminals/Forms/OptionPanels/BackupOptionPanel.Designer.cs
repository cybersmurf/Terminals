using System;
using System.Windows.Forms;

namespace Terminals.Forms
{
    partial class BackupOptionPanel
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.panel1 = new System.Windows.Forms.Panel();
            this.groupBoxBackup = new System.Windows.Forms.GroupBox();
            this.lblInfo = new System.Windows.Forms.Label();
            this.lblLastBackup = new System.Windows.Forms.Label();
            this.btnOpenFolder = new System.Windows.Forms.Button();
            this.btnBackupNow = new System.Windows.Forms.Button();
            this.numKeepCount = new System.Windows.Forms.NumericUpDown();
            this.lblKeepCount = new System.Windows.Forms.Label();
            this.btnBrowse = new System.Windows.Forms.Button();
            this.txtBackupFolder = new System.Windows.Forms.TextBox();
            this.lblFolder = new System.Windows.Forms.Label();
            this.chkBackupEnabled = new System.Windows.Forms.CheckBox();
            this.panel1.SuspendLayout();
            this.groupBoxBackup.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numKeepCount)).BeginInit();
            this.SuspendLayout();
            //
            // panel1
            //
            this.panel1.Controls.Add(this.groupBoxBackup);
            this.panel1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panel1.Location = new System.Drawing.Point(0, 0);
            this.panel1.Name = "panel1";
            this.panel1.Size = new System.Drawing.Size(513, 333);
            this.panel1.TabIndex = 0;
            //
            // groupBoxBackup
            //
            this.groupBoxBackup.Controls.Add(this.lblInfo);
            this.groupBoxBackup.Controls.Add(this.lblLastBackup);
            this.groupBoxBackup.Controls.Add(this.btnOpenFolder);
            this.groupBoxBackup.Controls.Add(this.btnBackupNow);
            this.groupBoxBackup.Controls.Add(this.numKeepCount);
            this.groupBoxBackup.Controls.Add(this.lblKeepCount);
            this.groupBoxBackup.Controls.Add(this.btnBrowse);
            this.groupBoxBackup.Controls.Add(this.txtBackupFolder);
            this.groupBoxBackup.Controls.Add(this.lblFolder);
            this.groupBoxBackup.Controls.Add(this.chkBackupEnabled);
            this.groupBoxBackup.Location = new System.Drawing.Point(6, 3);
            this.groupBoxBackup.Name = "groupBoxBackup";
            this.groupBoxBackup.Size = new System.Drawing.Size(500, 290);
            this.groupBoxBackup.TabIndex = 0;
            this.groupBoxBackup.TabStop = false;
            //
            // chkBackupEnabled
            //
            this.chkBackupEnabled.AutoSize = true;
            this.chkBackupEnabled.Location = new System.Drawing.Point(6, 20);
            this.chkBackupEnabled.Name = "chkBackupEnabled";
            this.chkBackupEnabled.Size = new System.Drawing.Size(265, 17);
            this.chkBackupEnabled.TabIndex = 0;
            this.chkBackupEnabled.Text = "Back up data automatically once a day at startup";
            this.chkBackupEnabled.UseVisualStyleBackColor = true;
            //
            // lblFolder
            //
            this.lblFolder.AutoSize = true;
            this.lblFolder.Location = new System.Drawing.Point(6, 48);
            this.lblFolder.Name = "lblFolder";
            this.lblFolder.Size = new System.Drawing.Size(76, 13);
            this.lblFolder.TabIndex = 1;
            this.lblFolder.Text = "Backup folder:";
            //
            // txtBackupFolder
            //
            this.txtBackupFolder.Location = new System.Drawing.Point(6, 64);
            this.txtBackupFolder.Name = "txtBackupFolder";
            this.txtBackupFolder.Size = new System.Drawing.Size(371, 20);
            this.txtBackupFolder.TabIndex = 2;
            this.txtBackupFolder.Leave += new System.EventHandler(this.TxtBackupFolder_Leave);
            //
            // btnBrowse
            //
            this.btnBrowse.Location = new System.Drawing.Point(383, 62);
            this.btnBrowse.Name = "btnBrowse";
            this.btnBrowse.Size = new System.Drawing.Size(65, 23);
            this.btnBrowse.TabIndex = 3;
            this.btnBrowse.Text = "Browse...";
            this.btnBrowse.UseVisualStyleBackColor = true;
            this.btnBrowse.Click += new System.EventHandler(this.ButtonBrowse_Click);
            //
            // lblKeepCount
            //
            this.lblKeepCount.AutoSize = true;
            this.lblKeepCount.Location = new System.Drawing.Point(6, 98);
            this.lblKeepCount.Name = "lblKeepCount";
            this.lblKeepCount.Size = new System.Drawing.Size(140, 13);
            this.lblKeepCount.TabIndex = 4;
            this.lblKeepCount.Text = "Number of backups to keep:";
            //
            // numKeepCount
            //
            this.numKeepCount.Location = new System.Drawing.Point(160, 96);
            this.numKeepCount.Minimum = new decimal(new int[] {
            1,
            0,
            0,
            0});
            this.numKeepCount.Name = "numKeepCount";
            this.numKeepCount.Size = new System.Drawing.Size(60, 20);
            this.numKeepCount.TabIndex = 5;
            this.numKeepCount.Value = new decimal(new int[] {
            10,
            0,
            0,
            0});
            //
            // btnBackupNow
            //
            this.btnBackupNow.Location = new System.Drawing.Point(6, 128);
            this.btnBackupNow.Name = "btnBackupNow";
            this.btnBackupNow.Size = new System.Drawing.Size(100, 23);
            this.btnBackupNow.TabIndex = 6;
            this.btnBackupNow.Text = "Back up now";
            this.btnBackupNow.UseVisualStyleBackColor = true;
            this.btnBackupNow.Click += new System.EventHandler(this.ButtonBackupNow_Click);
            //
            // btnOpenFolder
            //
            this.btnOpenFolder.Location = new System.Drawing.Point(112, 128);
            this.btnOpenFolder.Name = "btnOpenFolder";
            this.btnOpenFolder.Size = new System.Drawing.Size(100, 23);
            this.btnOpenFolder.TabIndex = 7;
            this.btnOpenFolder.Text = "Open folder";
            this.btnOpenFolder.UseVisualStyleBackColor = true;
            this.btnOpenFolder.Click += new System.EventHandler(this.ButtonOpenFolder_Click);
            //
            // lblLastBackup
            //
            this.lblLastBackup.AutoSize = true;
            this.lblLastBackup.Location = new System.Drawing.Point(6, 162);
            this.lblLastBackup.Name = "lblLastBackup";
            this.lblLastBackup.Size = new System.Drawing.Size(98, 13);
            this.lblLastBackup.TabIndex = 8;
            this.lblLastBackup.Text = "Last backup: none";
            //
            // lblInfo
            //
            this.lblInfo.Location = new System.Drawing.Point(6, 188);
            this.lblInfo.Name = "lblInfo";
            this.lblInfo.Size = new System.Drawing.Size(488, 95);
            this.lblInfo.TabIndex = 9;
            this.lblInfo.Text = "The backup is a zip archive with configuration, favorites, credentials, history, " +
                "toolbar layout, favorite icons and SQLite database. A folder synchronized to OneDrive " +
                "or a network share keeps the backup also outside this computer.\r\n\r\n" +
                "Passwords stay encrypted in the archive. Use master password, if the folder is shared " +
                "or synchronized to a cloud. Server databases (SQL Server, PostgreSQL, MySQL) " +
                "are backed up by their administrator.";
            //
            // BackupOptionPanel
            //
            this.Controls.Add(this.panel1);
            this.Name = "BackupOptionPanel";
            this.Size = new System.Drawing.Size(513, 333);
            this.panel1.ResumeLayout(false);
            this.groupBoxBackup.ResumeLayout(false);
            this.groupBoxBackup.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numKeepCount)).EndInit();
            this.ResumeLayout(false);
        }

        #endregion

        private Panel panel1;
        private GroupBox groupBoxBackup;
        private CheckBox chkBackupEnabled;
        private Label lblFolder;
        private TextBox txtBackupFolder;
        private Button btnBrowse;
        private Label lblKeepCount;
        private NumericUpDown numKeepCount;
        private Button btnBackupNow;
        private Button btnOpenFolder;
        private Label lblLastBackup;
        private Label lblInfo;
    }
}
