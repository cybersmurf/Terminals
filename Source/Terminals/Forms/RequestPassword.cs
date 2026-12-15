using System;
using System.Windows.Forms;
using Terminals.Data;

namespace Terminals.Security
{
    internal partial class RequestPassword : Form
    {
        internal RequestPassword()
        {
            InitializeComponent();
        }

        private string Password
        {
            get
            {
                return this.PasswordTextBox.Text;
            }
        }

        private void OkButton_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.OK;
            this.Hide();
        }

        private void SetWrongPasswordInfo()
        {
            this.PasswordTextBox.Focus();
            this.PasswordTextBox.Text = "";
            this.label2.Visible = true;
        }

        private void CancelPasswordButton_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;
            this.Hide();
        }

        private void PasswordTextBox_TextChanged(object sender, EventArgs e)
        {
            this.label2.Visible = false;
        }

        internal static AuthenticationPrompt KnowsUserPassword(bool previousTrySuccess)
        {
            using (RequestPassword requestPassword = new RequestPassword())
            {
                if(previousTrySuccess)
                    requestPassword.SetWrongPasswordInfo();

                requestPassword.ShowDialog();
                return CreatePromptResults(requestPassword);
            }
        }

        /// <summary>
        /// Asks for password of other secret store, returns null, if the user canceled it.
        /// Shown on the UI thread, also when called from other thread.
        /// </summary>
        internal static string AskForPassword(string title, bool previousFailed)
        {
            Form owner = Application.OpenForms.Count > 0 ? Application.OpenForms[0] : null;
            if (owner != null && owner.InvokeRequired)
                return (string)owner.Invoke(new Func<string, bool, string>(AskForPassword), title, previousFailed);

            using (var requestPassword = new RequestPassword())
            {
                requestPassword.Text = title;
                if (previousFailed)
                    requestPassword.SetWrongPasswordInfo();

                requestPassword.ShowDialog(owner);
                return requestPassword.DialogResult == DialogResult.OK ? requestPassword.Password : null;
            }
        }

        private static AuthenticationPrompt CreatePromptResults(RequestPassword requestPassword)
        {
            bool canceled = requestPassword.DialogResult == DialogResult.Cancel;
            return new AuthenticationPrompt
                {
                    Password = requestPassword.Password,
                    Canceled = canceled
                };
        }
    }
}