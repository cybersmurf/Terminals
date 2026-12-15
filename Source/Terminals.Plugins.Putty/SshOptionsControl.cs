using Terminals.Data;
using Terminals.Forms.EditFavorite;

namespace Terminals.Plugins.Putty
{
    public partial class SshOptionsControl : PuttyOptionsControl, IProtocolOptionsControl
    {
        public SshOptionsControl()
        {
            this.InitializeComponent();
            this.cmbSshVersion.SelectedIndex = 0;
        }

        protected override void LoadFrom(ProtocolOptions protocolOptions)
        {
            var sshOptions = protocolOptions as SshOptions;
            base.LoadFrom(sshOptions);

            if (null != sshOptions)
            {
                this.checkBoxX11Forwarding.Checked = sshOptions.X11Forwarding;
                this.checkBoxCompression.Checked = sshOptions.EnableCompression;
                this.checkBoxEnablePagentForwarding.Checked = sshOptions.EnablePagentForwarding;
                this.checkBoxEnablePagentAuthentication.Checked = sshOptions.EnablePagentAuthentication;
                this.cmbSshVersion.SelectedIndex = (int)sshOptions.SshVersion;
                this.textBoxPrivateKey.Text = sshOptions.PrivateKeyFile;
            }
        }

        protected override void SaveTo(ProtocolOptions protocolOptions)
        {
            var sshOptions = protocolOptions as SshOptions;
            base.SaveTo(sshOptions);

            if (null != sshOptions)
            {
                sshOptions.X11Forwarding = this.checkBoxX11Forwarding.Checked;
                sshOptions.EnableCompression = this.checkBoxCompression.Checked;
                sshOptions.EnablePagentForwarding = this.checkBoxEnablePagentForwarding.Checked;
                sshOptions.EnablePagentAuthentication = this.checkBoxEnablePagentAuthentication.Checked;
                sshOptions.SshVersion = (SshVersion)this.cmbSshVersion.SelectedIndex;
                string privateKey = this.textBoxPrivateKey.Text.Trim();
                sshOptions.PrivateKeyFile = string.IsNullOrEmpty(privateKey) ? null : privateKey;
            }
        }

        private void KeysButton_Click(object sender, System.EventArgs e)
        {
            Executables.LaunchPageant();
        }

        private void ButtonBrowsePrivateKey_Click(object sender, System.EventArgs e)
        {
            using (var dialog = new System.Windows.Forms.OpenFileDialog())
            {
                dialog.Title = "Select PuTTY private key";
                dialog.Filter = "PuTTY private key (*.ppk)|*.ppk|All files (*.*)|*.*";
                dialog.FileName = this.textBoxPrivateKey.Text;
                if (dialog.ShowDialog(this) == System.Windows.Forms.DialogResult.OK)
                    this.textBoxPrivateKey.Text = dialog.FileName;
            }
        }
    }
}
