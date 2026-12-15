namespace Terminals.Forms
{
    partial class CopyDataForm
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

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.lblCurrentStore = new System.Windows.Forms.Label();
            this.directionGroupBox = new System.Windows.Forms.GroupBox();
            this.rbtnFromOther = new System.Windows.Forms.RadioButton();
            this.rbtnToOther = new System.Windows.Forms.RadioButton();
            this.otherStoreGroupBox = new System.Windows.Forms.GroupBox();
            this.btnTest = new System.Windows.Forms.Button();
            this.txtDatabasePassword = new System.Windows.Forms.TextBox();
            this.lblDatabasePassword = new System.Windows.Forms.Label();
            this.btnBrowseDatabaseFile = new System.Windows.Forms.Button();
            this.txtConnectionString = new System.Windows.Forms.TextBox();
            this.lblConnectionString = new System.Windows.Forms.Label();
            this.providerComboBox = new System.Windows.Forms.ComboBox();
            this.rbtnOtherDatabase = new System.Windows.Forms.RadioButton();
            this.rbtnOtherFile = new System.Windows.Forms.RadioButton();
            this.optionsGroupBox = new System.Windows.Forms.GroupBox();
            this.duplicatesComboBox = new System.Windows.Forms.ComboBox();
            this.lblDuplicates = new System.Windows.Forms.Label();
            this.chkCopyCredentials = new System.Windows.Forms.CheckBox();
            this.lblResult = new System.Windows.Forms.Label();
            this.btnCopy = new System.Windows.Forms.Button();
            this.btnClose = new System.Windows.Forms.Button();
            this.directionGroupBox.SuspendLayout();
            this.otherStoreGroupBox.SuspendLayout();
            this.optionsGroupBox.SuspendLayout();
            this.SuspendLayout();
            //
            // lblCurrentStore
            //
            this.lblCurrentStore.AutoSize = true;
            this.lblCurrentStore.Location = new System.Drawing.Point(12, 12);
            this.lblCurrentStore.Name = "lblCurrentStore";
            this.lblCurrentStore.Size = new System.Drawing.Size(76, 13);
            this.lblCurrentStore.TabIndex = 0;
            this.lblCurrentStore.Text = "Current store: ";
            //
            // directionGroupBox
            //
            this.directionGroupBox.Controls.Add(this.rbtnFromOther);
            this.directionGroupBox.Controls.Add(this.rbtnToOther);
            this.directionGroupBox.Location = new System.Drawing.Point(12, 34);
            this.directionGroupBox.Name = "directionGroupBox";
            this.directionGroupBox.Size = new System.Drawing.Size(500, 70);
            this.directionGroupBox.TabIndex = 1;
            this.directionGroupBox.TabStop = false;
            this.directionGroupBox.Text = "Direction";
            //
            // rbtnToOther
            //
            this.rbtnToOther.AutoSize = true;
            this.rbtnToOther.Checked = true;
            this.rbtnToOther.Location = new System.Drawing.Point(12, 20);
            this.rbtnToOther.Name = "rbtnToOther";
            this.rbtnToOther.Size = new System.Drawing.Size(250, 17);
            this.rbtnToOther.TabIndex = 0;
            this.rbtnToOther.TabStop = true;
            this.rbtnToOther.Text = "Copy from the current store to the other store";
            this.rbtnToOther.UseVisualStyleBackColor = true;
            //
            // rbtnFromOther
            //
            this.rbtnFromOther.AutoSize = true;
            this.rbtnFromOther.Location = new System.Drawing.Point(12, 43);
            this.rbtnFromOther.Name = "rbtnFromOther";
            this.rbtnFromOther.Size = new System.Drawing.Size(250, 17);
            this.rbtnFromOther.TabIndex = 1;
            this.rbtnFromOther.Text = "Copy from the other store to the current store";
            this.rbtnFromOther.UseVisualStyleBackColor = true;
            //
            // otherStoreGroupBox
            //
            this.otherStoreGroupBox.Controls.Add(this.btnTest);
            this.otherStoreGroupBox.Controls.Add(this.txtDatabasePassword);
            this.otherStoreGroupBox.Controls.Add(this.lblDatabasePassword);
            this.otherStoreGroupBox.Controls.Add(this.btnBrowseDatabaseFile);
            this.otherStoreGroupBox.Controls.Add(this.txtConnectionString);
            this.otherStoreGroupBox.Controls.Add(this.lblConnectionString);
            this.otherStoreGroupBox.Controls.Add(this.providerComboBox);
            this.otherStoreGroupBox.Controls.Add(this.rbtnOtherDatabase);
            this.otherStoreGroupBox.Controls.Add(this.rbtnOtherFile);
            this.otherStoreGroupBox.Location = new System.Drawing.Point(12, 110);
            this.otherStoreGroupBox.Name = "otherStoreGroupBox";
            this.otherStoreGroupBox.Size = new System.Drawing.Size(500, 160);
            this.otherStoreGroupBox.TabIndex = 2;
            this.otherStoreGroupBox.TabStop = false;
            this.otherStoreGroupBox.Text = "Other store";
            //
            // rbtnOtherFile
            //
            this.rbtnOtherFile.AutoSize = true;
            this.rbtnOtherFile.Location = new System.Drawing.Point(12, 20);
            this.rbtnOtherFile.Name = "rbtnOtherFile";
            this.rbtnOtherFile.Size = new System.Drawing.Size(140, 17);
            this.rbtnOtherFile.TabIndex = 0;
            this.rbtnOtherFile.Text = "Favorites file";
            this.rbtnOtherFile.UseVisualStyleBackColor = true;
            this.rbtnOtherFile.CheckedChanged += new System.EventHandler(this.OnOtherStoreTypeChanged);
            //
            // rbtnOtherDatabase
            //
            this.rbtnOtherDatabase.AutoSize = true;
            this.rbtnOtherDatabase.Checked = true;
            this.rbtnOtherDatabase.Location = new System.Drawing.Point(12, 46);
            this.rbtnOtherDatabase.Name = "rbtnOtherDatabase";
            this.rbtnOtherDatabase.Size = new System.Drawing.Size(74, 17);
            this.rbtnOtherDatabase.TabIndex = 1;
            this.rbtnOtherDatabase.TabStop = true;
            this.rbtnOtherDatabase.Text = "Database:";
            this.rbtnOtherDatabase.UseVisualStyleBackColor = true;
            this.rbtnOtherDatabase.CheckedChanged += new System.EventHandler(this.OnOtherStoreTypeChanged);
            //
            // providerComboBox
            //
            this.providerComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.providerComboBox.FormattingEnabled = true;
            this.providerComboBox.Location = new System.Drawing.Point(140, 45);
            this.providerComboBox.Name = "providerComboBox";
            this.providerComboBox.Size = new System.Drawing.Size(200, 21);
            this.providerComboBox.TabIndex = 2;
            this.providerComboBox.SelectedIndexChanged += new System.EventHandler(this.OnProviderSelectedIndexChanged);
            //
            // lblConnectionString
            //
            this.lblConnectionString.AutoSize = true;
            this.lblConnectionString.Location = new System.Drawing.Point(28, 77);
            this.lblConnectionString.Name = "lblConnectionString";
            this.lblConnectionString.Size = new System.Drawing.Size(94, 13);
            this.lblConnectionString.TabIndex = 3;
            this.lblConnectionString.Text = "Connection string:";
            //
            // txtConnectionString
            //
            this.txtConnectionString.Location = new System.Drawing.Point(140, 74);
            this.txtConnectionString.Name = "txtConnectionString";
            this.txtConnectionString.Size = new System.Drawing.Size(315, 20);
            this.txtConnectionString.TabIndex = 4;
            //
            // btnBrowseDatabaseFile
            //
            this.btnBrowseDatabaseFile.Location = new System.Drawing.Point(461, 72);
            this.btnBrowseDatabaseFile.Name = "btnBrowseDatabaseFile";
            this.btnBrowseDatabaseFile.Size = new System.Drawing.Size(28, 23);
            this.btnBrowseDatabaseFile.TabIndex = 5;
            this.btnBrowseDatabaseFile.Text = "...";
            this.btnBrowseDatabaseFile.UseVisualStyleBackColor = true;
            this.btnBrowseDatabaseFile.Click += new System.EventHandler(this.OnBtnBrowseDatabaseFileClick);
            //
            // lblDatabasePassword
            //
            this.lblDatabasePassword.AutoSize = true;
            this.lblDatabasePassword.Location = new System.Drawing.Point(28, 105);
            this.lblDatabasePassword.Name = "lblDatabasePassword";
            this.lblDatabasePassword.Size = new System.Drawing.Size(101, 13);
            this.lblDatabasePassword.TabIndex = 6;
            this.lblDatabasePassword.Text = "Database password:";
            //
            // txtDatabasePassword
            //
            this.txtDatabasePassword.Location = new System.Drawing.Point(140, 102);
            this.txtDatabasePassword.Name = "txtDatabasePassword";
            this.txtDatabasePassword.Size = new System.Drawing.Size(200, 20);
            this.txtDatabasePassword.TabIndex = 7;
            this.txtDatabasePassword.UseSystemPasswordChar = true;
            //
            // btnTest
            //
            this.btnTest.Location = new System.Drawing.Point(140, 128);
            this.btnTest.Name = "btnTest";
            this.btnTest.Size = new System.Drawing.Size(110, 23);
            this.btnTest.TabIndex = 8;
            this.btnTest.Text = "Test connection";
            this.btnTest.UseVisualStyleBackColor = true;
            this.btnTest.Click += new System.EventHandler(this.OnBtnTestClick);
            //
            // optionsGroupBox
            //
            this.optionsGroupBox.Controls.Add(this.duplicatesComboBox);
            this.optionsGroupBox.Controls.Add(this.lblDuplicates);
            this.optionsGroupBox.Controls.Add(this.chkCopyCredentials);
            this.optionsGroupBox.Location = new System.Drawing.Point(12, 276);
            this.optionsGroupBox.Name = "optionsGroupBox";
            this.optionsGroupBox.Size = new System.Drawing.Size(500, 76);
            this.optionsGroupBox.TabIndex = 3;
            this.optionsGroupBox.TabStop = false;
            this.optionsGroupBox.Text = "Options";
            //
            // chkCopyCredentials
            //
            this.chkCopyCredentials.AutoSize = true;
            this.chkCopyCredentials.Checked = true;
            this.chkCopyCredentials.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkCopyCredentials.Location = new System.Drawing.Point(12, 20);
            this.chkCopyCredentials.Name = "chkCopyCredentials";
            this.chkCopyCredentials.Size = new System.Drawing.Size(140, 17);
            this.chkCopyCredentials.TabIndex = 0;
            this.chkCopyCredentials.Text = "Copy stored credentials";
            this.chkCopyCredentials.UseVisualStyleBackColor = true;
            //
            // lblDuplicates
            //
            this.lblDuplicates.AutoSize = true;
            this.lblDuplicates.Location = new System.Drawing.Point(9, 48);
            this.lblDuplicates.Name = "lblDuplicates";
            this.lblDuplicates.Size = new System.Drawing.Size(190, 13);
            this.lblDuplicates.TabIndex = 1;
            this.lblDuplicates.Text = "Connection with the same name exists:";
            //
            // duplicatesComboBox
            //
            this.duplicatesComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.duplicatesComboBox.FormattingEnabled = true;
            this.duplicatesComboBox.Location = new System.Drawing.Point(210, 45);
            this.duplicatesComboBox.Name = "duplicatesComboBox";
            this.duplicatesComboBox.Size = new System.Drawing.Size(200, 21);
            this.duplicatesComboBox.TabIndex = 2;
            //
            // lblResult
            //
            this.lblResult.Location = new System.Drawing.Point(12, 360);
            this.lblResult.Name = "lblResult";
            this.lblResult.Size = new System.Drawing.Size(320, 60);
            this.lblResult.TabIndex = 4;
            //
            // btnCopy
            //
            this.btnCopy.Location = new System.Drawing.Point(356, 397);
            this.btnCopy.Name = "btnCopy";
            this.btnCopy.Size = new System.Drawing.Size(75, 23);
            this.btnCopy.TabIndex = 5;
            this.btnCopy.Text = "Copy";
            this.btnCopy.UseVisualStyleBackColor = true;
            this.btnCopy.Click += new System.EventHandler(this.OnBtnCopyClick);
            //
            // btnClose
            //
            this.btnClose.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.btnClose.Location = new System.Drawing.Point(437, 397);
            this.btnClose.Name = "btnClose";
            this.btnClose.Size = new System.Drawing.Size(75, 23);
            this.btnClose.TabIndex = 6;
            this.btnClose.Text = "Close";
            this.btnClose.UseVisualStyleBackColor = true;
            //
            // CopyDataForm
            //
            this.AcceptButton = this.btnCopy;
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this.btnClose;
            this.ClientSize = new System.Drawing.Size(524, 432);
            this.Controls.Add(this.btnClose);
            this.Controls.Add(this.btnCopy);
            this.Controls.Add(this.lblResult);
            this.Controls.Add(this.optionsGroupBox);
            this.Controls.Add(this.otherStoreGroupBox);
            this.Controls.Add(this.directionGroupBox);
            this.Controls.Add(this.lblCurrentStore);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "CopyDataForm";
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Copy data between stores";
            this.directionGroupBox.ResumeLayout(false);
            this.directionGroupBox.PerformLayout();
            this.otherStoreGroupBox.ResumeLayout(false);
            this.otherStoreGroupBox.PerformLayout();
            this.optionsGroupBox.ResumeLayout(false);
            this.optionsGroupBox.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.Label lblCurrentStore;
        private System.Windows.Forms.GroupBox directionGroupBox;
        private System.Windows.Forms.RadioButton rbtnFromOther;
        private System.Windows.Forms.RadioButton rbtnToOther;
        private System.Windows.Forms.GroupBox otherStoreGroupBox;
        private System.Windows.Forms.RadioButton rbtnOtherFile;
        private System.Windows.Forms.RadioButton rbtnOtherDatabase;
        private System.Windows.Forms.ComboBox providerComboBox;
        private System.Windows.Forms.Label lblConnectionString;
        private System.Windows.Forms.TextBox txtConnectionString;
        private System.Windows.Forms.Button btnBrowseDatabaseFile;
        private System.Windows.Forms.Label lblDatabasePassword;
        private System.Windows.Forms.TextBox txtDatabasePassword;
        private System.Windows.Forms.Button btnTest;
        private System.Windows.Forms.GroupBox optionsGroupBox;
        private System.Windows.Forms.CheckBox chkCopyCredentials;
        private System.Windows.Forms.Label lblDuplicates;
        private System.Windows.Forms.ComboBox duplicatesComboBox;
        private System.Windows.Forms.Label lblResult;
        private System.Windows.Forms.Button btnCopy;
        private System.Windows.Forms.Button btnClose;
    }
}
