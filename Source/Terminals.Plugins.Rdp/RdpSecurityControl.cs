using System;
using System.Windows.Forms;
using Terminals.Data;

namespace Terminals.Forms.EditFavorite
{
    internal partial class RdpSecurityControl : UserControl, IProtocolOptionsControl
    {
        private const int NO_PROTECTION = 0;

        private const int RESTRICTED_ADMIN = 1;

        private const int REMOTE_CREDENTIAL_GUARD = 2;

        public RdpSecurityControl()
        {
            InitializeComponent();
            this.cmbCredentialProtection.SelectedIndex = NO_PROTECTION;
        }

        private void SecuritySettingsEnabledCheckbox_CheckedChanged(object sender, EventArgs e)
        {
            this.panel2.Enabled = this.SecuritySettingsEnabledCheckbox.Checked;
        }

        public void SaveTo(IFavorite favorite)
        {
            var rdpOptions = favorite.ProtocolProperties as RdpOptions;
            if (rdpOptions == null)
                return;

            rdpOptions.ConnectToConsole = this.chkConnectToConsole.Checked;

            rdpOptions.Security.EnableTLSAuthentication = this.EnableTLSAuthenticationCheckbox.Checked;
            rdpOptions.Security.EnableNLAAuthentication = this.EnableNLAAuthenticationCheckbox.Checked;
            rdpOptions.Security.EnableEncryption = this.EnableEncryptionCheckbox.Checked;
            rdpOptions.Security.EnableEntraIdAuthentication = this.EntraIdAuthenticationCheckbox.Checked;
            rdpOptions.Security.RestrictedAdmin = this.cmbCredentialProtection.SelectedIndex == RESTRICTED_ADMIN;
            rdpOptions.Security.RemoteCredentialGuard = this.cmbCredentialProtection.SelectedIndex == REMOTE_CREDENTIAL_GUARD;
            rdpOptions.Security.KdcProxyName = this.txtKdcProxyName.Text.Trim();

            rdpOptions.Security.Enabled = this.SecuritySettingsEnabledCheckbox.Checked;
            if (this.SecuritySettingsEnabledCheckbox.Checked)
            {
                rdpOptions.Security.WorkingFolder = this.SecurityWorkingFolderTextBox.Text;
                rdpOptions.Security.StartProgram = this.SecuriytStartProgramTextbox.Text;
                rdpOptions.FullScreen = this.SecurityStartFullScreenCheckbox.Checked;
            }
        }

        public void LoadFrom(IFavorite favorite)
        {
            var rdpOptions = favorite.ProtocolProperties as RdpOptions;
            if (rdpOptions == null)
                return;

            this.chkConnectToConsole.Checked = rdpOptions.ConnectToConsole;
            this.EnableTLSAuthenticationCheckbox.Checked = rdpOptions.Security.EnableTLSAuthentication;
            this.EnableNLAAuthenticationCheckbox.Checked = rdpOptions.Security.EnableNLAAuthentication;
            this.EnableEncryptionCheckbox.Checked = rdpOptions.Security.EnableEncryption;
            this.EntraIdAuthenticationCheckbox.Checked = rdpOptions.Security.EnableEntraIdAuthentication;
            this.cmbCredentialProtection.SelectedIndex = GetCredentialProtection(rdpOptions.Security);
            this.txtKdcProxyName.Text = rdpOptions.Security.KdcProxyName ?? string.Empty;
            this.SecuritySettingsEnabledCheckbox.Checked = rdpOptions.Security.Enabled;
            this.SecurityWorkingFolderTextBox.Text = rdpOptions.Security.WorkingFolder;
            this.SecuriytStartProgramTextbox.Text = rdpOptions.Security.StartProgram;
            this.SecurityStartFullScreenCheckbox.Checked = rdpOptions.FullScreen;
        }

        private static int GetCredentialProtection(RdpSecurityOptions security)
        {
            if (security.RemoteCredentialGuard)
                return REMOTE_CREDENTIAL_GUARD;

            return security.RestrictedAdmin ? RESTRICTED_ADMIN : NO_PROTECTION;
        }
    }
}
