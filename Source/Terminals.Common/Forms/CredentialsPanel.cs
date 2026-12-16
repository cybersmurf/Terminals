using System;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Data;

namespace Terminals.Forms.Controls
{
    public partial class CredentialsPanel : UserControl
    {
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public IMRUSettings Settings { get; set; }

        private String favoritePassword = string.Empty;

        public const String HIDDEN_PASSWORD = "****************";

        /// <summary>
        /// Password may be a reference to external vault, which is resolved when connecting.
        /// </summary>
        internal const string VAULT_HINT = "Password, or reference to external vault resolved when connecting:\r\n" +
                                           "vault:wincred:<generic credential target>\r\n" +
                                           "vault:bitwarden:<item id or name>\r\n" +
                                           "vault:keepass:<group>/<entry>[#<attribute>]\r\n" +
                                           "vault:hashicorp:<path>#<field>\r\n" +
                                           "vault:azurekeyvault:<vault name>/<secret name>";

        public bool PasswordLoaded { get; private set; }

        public event EventHandler PasswordChanged
        {
            add { this.txtPassword.TextChanged += value; }
            remove { this.txtPassword.TextChanged -= value; }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Visible)]
        public int TextEditsLeft
        {
            get
            {
                return this.cmbUsers.Left;
            }
            set
            {
                int newWidth = this.cmbUsers.Left + this.cmbUsers.Width - value; 
                this.cmbUsers.Left = value;
                this.cmbDomains.Left = value;
                this.txtPassword.Left = value;
                this.cmbUsers.Width = newWidth;
                this.cmbDomains.Width = newWidth;
                this.txtPassword.Width = newWidth;
            }
        }

        public CredentialsPanel()
        {
            InitializeComponent();
            this.revealPwdButton.Click += this.RevealOrHidePwd;
            var passwordToolTip = new ToolTip(this.components) { AutoPopDelay = 15000 };
            passwordToolTip.SetToolTip(this.txtPassword, VAULT_HINT);
        }

        /// <summary>
        /// Keeps the edits at the top next to their labels and inside the panel. On .NET 10 the anchors
        /// placed them above the panel or over its right border, when the panel was scaled to its font.
        /// </summary>
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (this.tableLayoutPanel1 == null)
                return;

            int width = Math.Max(0, this.ClientSize.Width - this.tableLayoutPanel1.Left);
            this.tableLayoutPanel1.SetBounds(this.tableLayoutPanel1.Left, 0, width, this.tableLayoutPanel1.Height);
        }

        public void SetUserNameError(ErrorProvider errorProvider, string errroMessage)
        {
            errorProvider.SetIconAlignment(this.cmbUsers, ErrorIconAlignment.MiddleLeft);
            errorProvider.SetError(this.cmbUsers, errroMessage);
        }

        public void LoadMRUs()
        {
            this.cmbDomains.Items.AddRange(this.Settings.MRUDomainNames);
            this.cmbUsers.Items.AddRange(this.Settings.MRUUserNames);
        }

        public void SaveMRUs()
        {
            this.Settings.AddDomainMRUItem(cmbDomains.Text);
            this.Settings.AddUserMRUItem(cmbUsers.Text);
        }

        public void LoadDirectlyFrom(IGuardedCredential security)
        {
            this.LoadDomainAndUser(security);
            // here dont affect stored password
            this.txtPassword.Text = security.Password;
        }

        public void LoadFrom(IGuardedCredential security)
        {
            this.LoadDomainAndUser(security);
            this.favoritePassword = security.Password;
            this.CheckEncryptedPassword(security);
            this.LoadPassword();
        }

        private void LoadDomainAndUser(IGuardedCredential security)
        {
            this.cmbDomains.Text = security.Domain;
            this.cmbUsers.Text = security.UserName;
        }

        private void CheckEncryptedPassword(IGuardedCredential security)
        {
            if (!string.IsNullOrEmpty(this.favoritePassword) || string.IsNullOrEmpty(security.EncryptedPassword))
                return;

            MessageBox.Show("There was an issue with decrypting your password.\n\nPlease provide a new password and save the favorite.");
            this.txtPassword.Text = string.Empty;
            this.favoritePassword = string.Empty;
            this.txtPassword.Focus();
            security.Password = string.Empty;
        }

        private void LoadPassword()
        {
            this.PasswordLoaded = !string.IsNullOrEmpty(this.favoritePassword);
            this.txtPassword.Text = this.favoritePassword;
        }

        public void SaveTo(IGuardedCredential security)
        {
            this.SaveUserAndDomain(security);
            this.SavePassword(security);
        }

        public void SaveUserAndDomain(IGuardedCredential security)
        {
            security.Domain = this.cmbDomains.Text;
            security.UserName = this.cmbUsers.Text;
        }

        public void SavePassword(IGuardedCredential security)
        {
            if (this.txtPassword.Text != HIDDEN_PASSWORD)
                security.Password = this.txtPassword.Text;
            else
                security.Password = this.favoritePassword;
        }

        internal void RevealOrHidePwd(object sender, EventArgs e)
        {
            if (this.revealPwdButton.ImageIndex==1)
            {
                this.txtPassword.PasswordChar = '*';
                this.revealPwdButton.ImageIndex = 0;
            }
            else
            {
                this.txtPassword.PasswordChar = '\0';
                this.revealPwdButton.ImageIndex = 1;
            }
        }
    }
}

