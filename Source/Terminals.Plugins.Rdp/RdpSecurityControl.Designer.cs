namespace Terminals.Forms.EditFavorite
{
    partial class RdpSecurityControl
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
            this.panel2 = new System.Windows.Forms.Panel();
            this.SecurityStartFullScreenCheckbox = new System.Windows.Forms.CheckBox();
            this.label25 = new System.Windows.Forms.Label();
            this.SecurityWorkingFolderTextBox = new System.Windows.Forms.TextBox();
            this.label24 = new System.Windows.Forms.Label();
            this.SecuriytStartProgramTextbox = new System.Windows.Forms.TextBox();
            this.SecuritySettingsEnabledCheckbox = new System.Windows.Forms.CheckBox();
            this.chkConnectToConsole = new System.Windows.Forms.CheckBox();
            this.EnableNLAAuthenticationCheckbox = new System.Windows.Forms.CheckBox();
            this.EnableTLSAuthenticationCheckbox = new System.Windows.Forms.CheckBox();
            this.EnableEncryptionCheckbox = new System.Windows.Forms.CheckBox();
            this.EntraIdAuthenticationCheckbox = new System.Windows.Forms.CheckBox();
            this.lblCredentialProtection = new System.Windows.Forms.Label();
            this.cmbCredentialProtection = new System.Windows.Forms.ComboBox();
            this.lblKdcProxyName = new System.Windows.Forms.Label();
            this.txtKdcProxyName = new System.Windows.Forms.TextBox();
            this.panel2.SuspendLayout();
            this.SuspendLayout();
            // 
            // panel2
            // 
            this.panel2.Controls.Add(this.SecurityStartFullScreenCheckbox);
            this.panel2.Controls.Add(this.label25);
            this.panel2.Controls.Add(this.SecurityWorkingFolderTextBox);
            this.panel2.Controls.Add(this.label24);
            this.panel2.Controls.Add(this.SecuriytStartProgramTextbox);
            this.panel2.Enabled = false;
            this.panel2.Location = new System.Drawing.Point(3, 112);
            this.panel2.Name = "panel2";
            this.panel2.Size = new System.Drawing.Size(434, 99);
            this.panel2.TabIndex = 3;
            // 
            // SecurityStartFullScreenCheckbox
            // 
            this.SecurityStartFullScreenCheckbox.AutoSize = true;
            this.SecurityStartFullScreenCheckbox.Location = new System.Drawing.Point(6, 67);
            this.SecurityStartFullScreenCheckbox.Name = "SecurityStartFullScreenCheckbox";
            this.SecurityStartFullScreenCheckbox.Size = new System.Drawing.Size(104, 17);
            this.SecurityStartFullScreenCheckbox.TabIndex = 4;
            this.SecurityStartFullScreenCheckbox.Text = "Start Full Screen";
            this.SecurityStartFullScreenCheckbox.UseVisualStyleBackColor = true;
            // 
            // label25
            // 
            this.label25.AutoSize = true;
            this.label25.Location = new System.Drawing.Point(3, 40);
            this.label25.Name = "label25";
            this.label25.Size = new System.Drawing.Size(82, 13);
            this.label25.TabIndex = 3;
            this.label25.Text = "Working Folder:";
            // 
            // SecurityWorkingFolderTextBox
            // 
            this.SecurityWorkingFolderTextBox.Location = new System.Drawing.Point(116, 37);
            this.SecurityWorkingFolderTextBox.Name = "SecurityWorkingFolderTextBox";
            this.SecurityWorkingFolderTextBox.Size = new System.Drawing.Size(286, 20);
            this.SecurityWorkingFolderTextBox.TabIndex = 2;
            // 
            // label24
            // 
            this.label24.AutoSize = true;
            this.label24.Location = new System.Drawing.Point(3, 10);
            this.label24.Name = "label24";
            this.label24.Size = new System.Drawing.Size(74, 13);
            this.label24.TabIndex = 1;
            this.label24.Text = "Start Program:";
            // 
            // SecuriytStartProgramTextbox
            // 
            this.SecuriytStartProgramTextbox.Location = new System.Drawing.Point(116, 7);
            this.SecuriytStartProgramTextbox.Name = "SecuriytStartProgramTextbox";
            this.SecuriytStartProgramTextbox.Size = new System.Drawing.Size(286, 20);
            this.SecuriytStartProgramTextbox.TabIndex = 0;
            // 
            // SecuritySettingsEnabledCheckbox
            // 
            this.SecuritySettingsEnabledCheckbox.AutoSize = true;
            this.SecuritySettingsEnabledCheckbox.Location = new System.Drawing.Point(9, 89);
            this.SecuritySettingsEnabledCheckbox.Name = "SecuritySettingsEnabledCheckbox";
            this.SecuritySettingsEnabledCheckbox.Size = new System.Drawing.Size(156, 17);
            this.SecuritySettingsEnabledCheckbox.TabIndex = 2;
            this.SecuritySettingsEnabledCheckbox.Text = "Enabled Program execution";
            this.SecuritySettingsEnabledCheckbox.UseVisualStyleBackColor = true;
            this.SecuritySettingsEnabledCheckbox.CheckedChanged += new System.EventHandler(this.SecuritySettingsEnabledCheckbox_CheckedChanged);
            // 
            // chkConnectToConsole
            // 
            this.chkConnectToConsole.AutoSize = true;
            this.chkConnectToConsole.Location = new System.Drawing.Point(9, 3);
            this.chkConnectToConsole.Name = "chkConnectToConsole";
            this.chkConnectToConsole.Size = new System.Drawing.Size(119, 17);
            this.chkConnectToConsole.TabIndex = 21;
            this.chkConnectToConsole.Text = "Co&nnect to Console";
            this.chkConnectToConsole.UseVisualStyleBackColor = true;
            // 
            // EnableNLAAuthenticationCheckbox
            // 
            this.EnableNLAAuthenticationCheckbox.AutoSize = true;
            this.EnableNLAAuthenticationCheckbox.Checked = true;
            this.EnableNLAAuthenticationCheckbox.CheckState = System.Windows.Forms.CheckState.Checked;
            this.EnableNLAAuthenticationCheckbox.Location = new System.Drawing.Point(9, 46);
            this.EnableNLAAuthenticationCheckbox.Name = "EnableNLAAuthenticationCheckbox";
            this.EnableNLAAuthenticationCheckbox.Size = new System.Drawing.Size(154, 17);
            this.EnableNLAAuthenticationCheckbox.TabIndex = 34;
            this.EnableNLAAuthenticationCheckbox.Text = "Enable NLA Authentication";
            this.EnableNLAAuthenticationCheckbox.UseVisualStyleBackColor = true;
            // 
            // EnableTLSAuthenticationCheckbox
            // 
            this.EnableTLSAuthenticationCheckbox.AutoSize = true;
            this.EnableTLSAuthenticationCheckbox.Checked = true;
            this.EnableTLSAuthenticationCheckbox.CheckState = System.Windows.Forms.CheckState.Checked;
            this.EnableTLSAuthenticationCheckbox.Location = new System.Drawing.Point(9, 26);
            this.EnableTLSAuthenticationCheckbox.Name = "EnableTLSAuthenticationCheckbox";
            this.EnableTLSAuthenticationCheckbox.Size = new System.Drawing.Size(153, 17);
            this.EnableTLSAuthenticationCheckbox.TabIndex = 33;
            this.EnableTLSAuthenticationCheckbox.Text = "Enable TLS Authentication";
            this.EnableTLSAuthenticationCheckbox.UseVisualStyleBackColor = true;
            // 
            // EnableEncryptionCheckbox
            // 
            this.EnableEncryptionCheckbox.AutoSize = true;
            this.EnableEncryptionCheckbox.Location = new System.Drawing.Point(9, 66);
            this.EnableEncryptionCheckbox.Name = "EnableEncryptionCheckbox";
            this.EnableEncryptionCheckbox.Size = new System.Drawing.Size(112, 17);
            this.EnableEncryptionCheckbox.TabIndex = 35;
            this.EnableEncryptionCheckbox.Text = "Enable Encryption";
            this.EnableEncryptionCheckbox.UseVisualStyleBackColor = true;
            // 
            // EntraIdAuthenticationCheckbox
            // 
            this.EntraIdAuthenticationCheckbox.AutoSize = true;
            this.EntraIdAuthenticationCheckbox.Location = new System.Drawing.Point(200, 26);
            this.EntraIdAuthenticationCheckbox.Name = "EntraIdAuthenticationCheckbox";
            this.EntraIdAuthenticationCheckbox.Size = new System.Drawing.Size(196, 17);
            this.EntraIdAuthenticationCheckbox.TabIndex = 36;
            this.EntraIdAuthenticationCheckbox.Text = "Sign in with Microsoft Entra ID";
            this.EntraIdAuthenticationCheckbox.UseVisualStyleBackColor = true;
            // 
            // lblCredentialProtection
            // 
            this.lblCredentialProtection.AutoSize = true;
            this.lblCredentialProtection.Location = new System.Drawing.Point(197, 49);
            this.lblCredentialProtection.Name = "lblCredentialProtection";
            this.lblCredentialProtection.Size = new System.Drawing.Size(103, 13);
            this.lblCredentialProtection.TabIndex = 37;
            this.lblCredentialProtection.Text = "Protect credentials:";
            // 
            // cmbCredentialProtection
            // 
            this.cmbCredentialProtection.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbCredentialProtection.FormattingEnabled = true;
            this.cmbCredentialProtection.Items.AddRange(new object[] {
            "No",
            "Restricted Admin mode",
            "Remote Credential Guard"});
            this.cmbCredentialProtection.Location = new System.Drawing.Point(310, 46);
            this.cmbCredentialProtection.Name = "cmbCredentialProtection";
            this.cmbCredentialProtection.Size = new System.Drawing.Size(170, 21);
            this.cmbCredentialProtection.TabIndex = 38;
            // 
            // lblKdcProxyName
            // 
            this.lblKdcProxyName.AutoSize = true;
            this.lblKdcProxyName.Location = new System.Drawing.Point(197, 76);
            this.lblKdcProxyName.Name = "lblKdcProxyName";
            this.lblKdcProxyName.Size = new System.Drawing.Size(63, 13);
            this.lblKdcProxyName.TabIndex = 39;
            this.lblKdcProxyName.Text = "KDC proxy:";
            // 
            // txtKdcProxyName
            // 
            this.txtKdcProxyName.Location = new System.Drawing.Point(310, 73);
            this.txtKdcProxyName.Name = "txtKdcProxyName";
            this.txtKdcProxyName.Size = new System.Drawing.Size(170, 20);
            this.txtKdcProxyName.TabIndex = 40;
            // 
            // RdpSecurityControl
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.txtKdcProxyName);
            this.Controls.Add(this.lblKdcProxyName);
            this.Controls.Add(this.cmbCredentialProtection);
            this.Controls.Add(this.lblCredentialProtection);
            this.Controls.Add(this.EntraIdAuthenticationCheckbox);
            this.Controls.Add(this.EnableEncryptionCheckbox);
            this.Controls.Add(this.EnableNLAAuthenticationCheckbox);
            this.Controls.Add(this.EnableTLSAuthenticationCheckbox);
            this.Controls.Add(this.chkConnectToConsole);
            this.Controls.Add(this.panel2);
            this.Controls.Add(this.SecuritySettingsEnabledCheckbox);
            this.Name = "RdpSecurityControl";
            this.Size = new System.Drawing.Size(590, 365);
            this.panel2.ResumeLayout(false);
            this.panel2.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Panel panel2;
        private System.Windows.Forms.CheckBox SecurityStartFullScreenCheckbox;
        private System.Windows.Forms.Label label25;
        private System.Windows.Forms.TextBox SecurityWorkingFolderTextBox;
        private System.Windows.Forms.Label label24;
        private System.Windows.Forms.TextBox SecuriytStartProgramTextbox;
        private System.Windows.Forms.CheckBox SecuritySettingsEnabledCheckbox;
        private System.Windows.Forms.CheckBox chkConnectToConsole;
        private System.Windows.Forms.CheckBox EnableNLAAuthenticationCheckbox;
        private System.Windows.Forms.CheckBox EnableTLSAuthenticationCheckbox;
        private System.Windows.Forms.CheckBox EntraIdAuthenticationCheckbox;
        private System.Windows.Forms.CheckBox EnableEncryptionCheckbox;
        private System.Windows.Forms.Label lblCredentialProtection;
        private System.Windows.Forms.ComboBox cmbCredentialProtection;
        private System.Windows.Forms.Label lblKdcProxyName;
        private System.Windows.Forms.TextBox txtKdcProxyName;
    }
}
