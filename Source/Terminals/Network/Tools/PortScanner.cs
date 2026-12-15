using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace Terminals.Network
{
    internal partial class PortScanner : UserControl
    {
        private CancellationTokenSource scanCancellation;

        private int outstanding;

        public PortScanner()
        {
            this.InitializeComponent();
            this.StopButton.Enabled = false;
            this.Disposed += (sender, args) => this.CancelScan();
        }

        private async void StartButton_Click(object sender, EventArgs e)
        {
            if (this.scanCancellation != null)
                return;

            List<IPAddress> addresses;
            List<int> ports;
            if (!TcpPortScanner.TryParseAddresses(a.Text, b.Text, c.Text, d.Text, this.e.Text, out addresses) ||
                !TcpPortScanner.TryParsePorts(pa.Text, pb.Text, out ports))
            {
                this.ScanResultsLabel.Text = "Enter valid address (0-255) and port (1-65535) ranges.";
                return;
            }

            this.PrepareResults();
            this.outstanding = addresses.Count * ports.Count;
            this.UpdateStatus();
            this.StartButton.Enabled = false;
            this.StopButton.Enabled = true;
            this.scanCancellation = new CancellationTokenSource();
            try
            {
                var scanner = new TcpPortScanner();
                await scanner.ScanAsync(addresses, ports, this.OnPortProbed, this.scanCancellation.Token);
            }
            catch (Exception exception)
            {
                Logging.Error("Port scan failed.", exception);
            }
            finally
            {
                this.scanCancellation.Dispose();
                this.scanCancellation = null;
                if (!this.IsDisposed)
                {
                    this.outstanding = 0;
                    this.StartButton.Enabled = true;
                    this.StopButton.Enabled = false;
                    this.UpdateStatus();
                }
            }
        }

        private void PrepareResults()
        {
            this.resultsGridView.Rows.Clear();
            if (this.resultsGridView.Columns.Count == 0)
            {
                this.resultsGridView.Columns.Add("EndPoint", "End Point");
                this.resultsGridView.Columns.Add("State", "State");
            }
        }

        // called from worker threads
        private void OnPortProbed(PortScanResult result)
        {
            if (this.IsDisposed || !this.IsHandleCreated)
                return;

            try
            {
                this.BeginInvoke(new Action(() => this.ShowResult(result)));
            }
            catch (InvalidOperationException)
            {
                // the control was closed meanwhile
            }
        }

        private void ShowResult(PortScanResult result)
        {
            if (this.IsDisposed || this.scanCancellation == null)
                return;

            this.outstanding--;
            if (result.IsOpen)
                this.resultsGridView.Rows.Add(result.RemoteEndPoint, "Open");

            this.UpdateStatus();
        }

        private void UpdateStatus()
        {
            this.ScanResultsLabel.Text = string.Format("Outstanding requests: {0}", Math.Max(this.outstanding, 0));
        }

        private void PortScanner_Load(object sender, EventArgs eargs)
        {
            try
            {
                IPAddress local = LocalNetwork.GetPreferredAddress();
                if (local == null)
                    return;

                string[] parts = local.ToString().Split('.');
                a.Text = parts[0];
                b.Text = parts[1];
                c.Text = parts[2];
                d.Text = parts[3];
                e.Text = parts[3];
            }
            catch (Exception exc)
            {
                Logging.Error("Connecting to the network interfaces", exc);
            }
        }

        private void StopButton_Click(object sender, EventArgs e)
        {
            this.CancelScan();
        }

        private void CancelScan()
        {
            if (this.scanCancellation != null)
                this.scanCancellation.Cancel();
        }

        private void A_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.OemPeriod)
            {
                b.Focus();
            }
        }

        private void B_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.OemPeriod)
            {
                c.Focus();
            }
        }

        private void C_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.OemPeriod)
            {
                d.Focus();
            }
        }

        private void D_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.OemPeriod)
            {
                this.e.Focus();
            }
        }

        private void E_KeyUp(object sender, KeyEventArgs earg)
        {
            if (earg.KeyCode == Keys.Enter || earg.KeyCode == Keys.OemPeriod)
            {
                pa.Focus();
            }
        }

        private void Pa_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.OemPeriod)
            {
                pb.Focus();
            }
        }

        private void Pb_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                StartButton_Click(null, null);
            }
        }

        private void CopyRemoteAddressToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (this.resultsGridView.SelectedCells.Count > 0 && this.resultsGridView.SelectedCells[0].RowIndex <= this.resultsGridView.Rows.Count)
            {
                string ip = this.resultsGridView.Rows[this.resultsGridView.SelectedCells[0].RowIndex].Cells[0].Value.ToString();
                if (ip != null && ip.IndexOf(":") > 0)
                {
                    ip = ip.Substring(0, ip.IndexOf(":"));
                    Clipboard.SetText(ip, TextDataFormat.Text);
                }
            }
        }
    }
}
