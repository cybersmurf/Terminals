using System;
using System.Windows.Forms;
using Terminals.Data;
using Terminals.Plugins.Vnc.Rfb;

namespace Terminals.Connections
{
    /// <summary>
    /// VNC connection by own RFB protocol client.
    /// </summary>
    internal class VNCConnection : Connection
    {
        private const int CONNECT_TIMEOUT = 15000;

        private volatile bool connected;

        private RfbClient client;

        private VncDesktop desktop;

        public override bool Connected { get { return this.connected; } }

        internal void SendSpecialKeys(VncSpecialKeys keys)
        {
            this.desktop?.SendSpecialKeys(keys);
        }

        public override bool Connect()
        {
            try
            {
                var options = this.Favorite.ProtocolProperties as VncOptions ?? new VncOptions();
                int port = this.Favorite.Port + options.DisplayNumber;
                this.Text = "Connecting to VNC Server...";
                this.client = RfbClient.Connect(this.Favorite.ServerName, port, CONNECT_TIMEOUT);
                this.client.Handshake(() => this.ResolveFavoriteCredentials().Password);
                this.CreateDesktop(options);
                this.client.Disconnected += this.ClientDisconnected;
                this.client.Start();
                this.connected = true;
                this.Text = this.client.DesktopName;
                return true;
            }
            catch (Exception exception)
            {
                Logging.Error("Connecting to VNC", exception);
                this.LastError = exception.Message;
                this.CloseClient();
                return false;
            }
        }

        private void CreateDesktop(VncOptions options)
        {
            this.desktop = new VncDesktop
            {
                Dock = DockStyle.Fill,
                ViewOnly = options.ViewOnly,
                ScaleToFit = options.AutoScale
            };
            this.desktop.Attach(this.client);
            this.Controls.Add(this.desktop);
            this.desktop.BringToFront();
            this.desktop.Focus();
        }

        private void ClientDisconnected(Exception exception)
        {
            Logging.Error("VNC connection lost " + this.Favorite.Name, exception);
            this.connected = false;
            try
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                    this.BeginInvoke(new Action(this.FireDisconnected));
            }
            catch (InvalidOperationException)
            {
                // the connection is already closing
            }
        }

        private void CloseClient()
        {
            this.connected = false;
            if (this.desktop != null)
            {
                this.Controls.Remove(this.desktop);
                this.desktop.Dispose();
                this.desktop = null;
            }

            if (this.client != null)
            {
                this.client.Disconnected -= this.ClientDisconnected;
                this.client.Dispose();
                this.client = null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                this.CloseClient();

            base.Dispose(disposing);
        }
    }
}
