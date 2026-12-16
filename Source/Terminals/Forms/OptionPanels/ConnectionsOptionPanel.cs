using System;
using System.IO;
using System.Security;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Connections;

namespace Terminals.Forms
{
    internal partial class ConnectionsOptionPanel : UserControl, IOptionPanel
    {
        private readonly Settings settings = Settings.Instance;

        private readonly RdpMinimizedDrawing minimizedDrawing = new RdpMinimizedDrawing();
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal IConnectionExtra CurrentTerminal { get; set; }

        public ConnectionsOptionPanel()
        {
            InitializeComponent();
            this.EvaluatedDesktopShareLabel.Text = String.Empty;
        }

        public void LoadSettings()
        {
            this.validateServerNamesCheckbox.Checked = settings.ForceComputerNamesAsURI;
            this.warnDisconnectCheckBox.Checked = settings.WarnOnConnectionClose;
            this.tryReconnectCheckBox.Checked = settings.AskToReconnect;
            this.txtDefaultDesktopShare.Text = settings.DefaultDesktopShare;
            this.PortscanTimeoutTextBox.Text = settings.PortScanTimeoutSeconds.ToString();
            this.restoreWindowCheckbox.Checked = settings.RestoreWindowOnLastTerminalDisconnect;
            this.LoadMinimizedDrawing();
        }

        private void LoadMinimizedDrawing()
        {
            try
            {
                this.keepDrawingMinimizedCheckBox.Checked = this.minimizedDrawing.KeepDrawing;
            }
            catch (Exception exception) when (IsRegistryError(exception))
            {
                Logging.Error("Unable to read the Remote Desktop client setting for minimized window.", exception);
                this.keepDrawingMinimizedCheckBox.Enabled = false;
            }
        }

        private void SaveMinimizedDrawing()
        {
            if (!this.keepDrawingMinimizedCheckBox.Enabled)
                return;

            try
            {
                this.minimizedDrawing.Save(this.keepDrawingMinimizedCheckBox.Checked);
            }
            catch (Exception exception) when (IsRegistryError(exception))
            {
                Logging.Error("Unable to save the Remote Desktop client setting for minimized window.", exception);
            }
        }

        public void SaveSettings()
        {
            settings.ForceComputerNamesAsURI = this.validateServerNamesCheckbox.Checked;
            settings.WarnOnConnectionClose = this.warnDisconnectCheckBox.Checked;
            settings.AskToReconnect = this.tryReconnectCheckBox.Checked;
            settings.DefaultDesktopShare = this.txtDefaultDesktopShare.Text;
            settings.RestoreWindowOnLastTerminalDisconnect = this.restoreWindowCheckbox.Checked;
            settings.PortScanTimeoutSeconds = this.ResolveTimeOut();
            this.SaveMinimizedDrawing();
        }

        private static bool IsRegistryError(Exception exception)
        {
            return exception is SecurityException || exception is UnauthorizedAccessException || exception is IOException;
        }

        private int ResolveTimeOut()
        {
            Int32 timeout = 5;
            Int32.TryParse(this.PortscanTimeoutTextBox.Text, out timeout);
            if (timeout <= 0 || timeout >= 60)
                timeout = 5;
            return timeout;
        }

        private void txtDefaultDesktopShare_TextChanged(object sender, EventArgs e)
        {
            var desktopShares = new DesktopShares(this.CurrentTerminal, this.txtDefaultDesktopShare.Text);
            this.EvaluatedDesktopShareLabel.Text = desktopShares.EvaluateDesktopShare();
        }
    }
}
