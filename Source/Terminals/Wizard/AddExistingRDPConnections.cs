using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using Terminals.Connections;
using Terminals.Data;
using Terminals.Integration.Import;
using Terminals.Network;

namespace Terminals.Wizard
{
    internal partial class AddExistingRDPConnections : UserControl
    {
        private CancellationTokenSource discoveryCancellation;
        private int pendingRequests;

        private ConnectionManager connectionManager;

        public delegate void DiscoveryCompleted();
        public event DiscoveryCompleted OnDiscoveryCompleted;

        public List<FavoriteConfigurationElement> DiscoveredConnections { get; private set; }

        public AddExistingRDPConnections()
        {
            this.DiscoveredConnections = new List<FavoriteConfigurationElement>();

            InitializeComponent();

            this.dataGridView1.Visible = false;
            this.Disposed += (sender, args) => this.CancelDiscovery();
        }

        public void StartImport(ConnectionManager connectionManager)
        {
            this.connectionManager = connectionManager;
            ImportFromRegistry();
            ScanLocalNetwork();
        }

        private void ImportFromRegistry()
        {
            List<FavoriteConfigurationElement> favoritesFromRegistry = ImportRdpRegistry.Import(this.connectionManager);
            lock (this.DiscoveredConnections)
            {
                this.DiscoveredConnections.AddRange(favoritesFromRegistry);
            }
        }

        /// <summary>
        /// Looks for the supported protocol ports on all computers in the local network (last address number 1-254).
        /// </summary>
        private async void ScanLocalNetwork()
        {
            if (this.discoveryCancellation != null)
                return;

            this.discoveryCancellation = new CancellationTokenSource();
            CancellationToken cancellation = this.discoveryCancellation.Token;
            try
            {
                IPAddress localAddress = LocalNetwork.GetPreferredAddress();
                if (localAddress != null)
                {
                    List<IPAddress> addresses = TcpPortScanner.GetAddresses(localAddress, 1, 254);
                    List<int> ports = this.connectionManager.SupportedPorts()
                        .Select(port => (int)port)
                        .Where(TcpPortScanner.IsValidPort)
                        .Distinct()
                        .ToList();
                    this.pendingRequests = addresses.Count * ports.Count;
                    this.UpdateConnections();
                    var scanner = new TcpPortScanner();
                    await scanner.ScanAsync(addresses, ports, this.OnPortProbed, cancellation);
                }
            }
            catch (Exception e)
            {
                Logging.Error("Port Scan error", e);
            }
            finally
            {
                this.discoveryCancellation.Dispose();
                this.discoveryCancellation = null;
                this.pendingRequests = 0;
            }

            if (!cancellation.IsCancellationRequested && !this.IsDisposed)
                this.CompleteDiscovery();
        }

        internal void CancelDiscovery()
        {
            if (this.discoveryCancellation != null)
                this.discoveryCancellation.Cancel();
        }

        private void CompleteDiscovery()
        {
            this.UpdateConnections();
            if (this.OnDiscoveryCompleted != null)
                this.OnDiscoveryCompleted();
        }

        // called from worker threads
        private void OnPortProbed(PortScanResult result)
        {
            if (result.IsOpen)
                this.AddFavorite(result.RemoteEndPoint);

            if (this.IsDisposed || !this.IsHandleCreated)
                return;

            try
            {
                this.BeginInvoke(new Action(this.ProbeFinished));
            }
            catch (InvalidOperationException)
            {
                // the wizard was closed meanwhile
            }
        }

        private void ProbeFinished()
        {
            if (this.pendingRequests > 0)
                this.pendingRequests--;

            this.UpdateConnections();
        }

        private void AddFavorite(IPEndPoint endPoint)
        {
            try
            {
                string protocol = this.connectionManager.GetPortName(endPoint.Port);
                string serverName = endPoint.Address.ToString();
                string connectionName = String.Format("{0}_{1}", serverName, protocol);
                FavoriteConfigurationElement newFavorite =
                    FavoritesFactory.CreateNewFavorite(this.connectionManager, connectionName, serverName, endPoint.Port);

                AddFavoriteToDiscovered(newFavorite);
            }
            catch (Exception e)
            {
                Logging.Error("Add Favorite Error", e);
            }
        }

        private void AddFavoriteToDiscovered(FavoriteConfigurationElement newFavorite)
        {
            lock (this.DiscoveredConnections)
            {
                this.DiscoveredConnections.Add(newFavorite);
            }
        }

        private void UpdateConnections()
        {
            int discovered;
            lock (this.DiscoveredConnections)
            {
                discovered = this.DiscoveredConnections.Count;
            }

            ConnectionsCountLabel.Text = discovered.ToString();
            PendingRequestsLabel.Text = this.pendingRequests.ToString();
        }

        /// <summary>
        /// hidden egg to show the connections.  Just click on the connections count label to show and update the list
        /// </summary>
        private void ConnectionsCountLabel_Click(object sender, EventArgs e)
        {
            try
            {
                List<BindingElement> list = new List<BindingElement>();
                foreach (FavoriteConfigurationElement elm in this.DiscoveredConnections)
                {
                    BindingElement be = new BindingElement();
                    be.Element = string.Format("{0}:{1}", elm.ServerName, elm.Protocol);
                    list.Add(be);
                }

                this.dataGridView1.DataSource = list;
                this.dataGridView1.Visible = true;
                Application.DoEvents();
            }
            catch (Exception exc)
            {
                Logging.Info("Connections Count Label", exc);
            }
        }
    }

    /// <summary>
    /// Data grid binding class to show discovered connection name in grid
    /// </summary>
    internal class BindingElement
    {
        public string Element { get; set; }
    }
}