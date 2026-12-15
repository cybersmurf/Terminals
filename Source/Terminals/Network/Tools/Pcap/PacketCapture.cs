using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SharpPcap;
using SharpPcap.LibPcap;
using Terminals.Network.Tools.Pcap;
using Terminals.Services;

namespace Terminals
{
    /// <summary>
    /// Captures packets on selected network interface using Npcap (SharpPcap).
    /// </summary>
    public partial class PacketCapture : UserControl
    {
        private readonly object packetsLock = new object();

        private List<CapturedPacket> packets = new List<CapturedPacket>();

        private List<CapturedPacket> newPackets = new List<CapturedPacket>();

        private int updateScheduled;

        private int hexBytesPerLine = 8;

        private List<LibPcapLiveDevice> devices = new List<LibPcapLiveDevice>();

        private LibPcapLiveDevice device;

        private CaptureFileWriterDevice captureFile;

        private string captureFileName;

        public PacketCapture()
        {
            InitializeComponent();
            this.Disposed += this.PacketCapture_Disposed;
        }

        private void PacketCapture_Disposed(object sender, EventArgs e)
        {
            if (this.device != null && this.device.Started)
                this.CloseDevice();
        }

        private void PacketCapture_Load(object sender, EventArgs e)
        {
            promiscuousCheckbox.Enabled = true;
            DumpToFileCheckbox.Enabled = true;
            StopCaptureButton.Enabled = false;
            this.ShowState(CaptureState.Stopped);
            this.webBrowser1.DocumentStream = new MemoryStream(Encoding.Default.GetBytes(Properties.Resources.Filtering));
            this.LoadDevices();
            this.PacketCapture_Resize(null, null);
        }

        private void LoadDevices()
        {
            if (!NpcapLibrary.EnsureLoaded())
            {
                this.DisableCapture("Npcap isn't installed.");
                ExternalLinks.ShowNpcapPage();
                return;
            }

            try
            {
                this.devices = LibPcapLiveDeviceList.Instance.ToList();
                foreach (LibPcapLiveDevice liveDevice in this.devices)
                {
                    comboBox1.Items.Add(GetDeviceName(liveDevice));
                }

                if (this.devices.Count > 0)
                    comboBox1.SelectedIndex = 0;
                else
                    this.DisableCapture("No network interface available for capture.");
            }
            catch (Exception exception) when (exception is DllNotFoundException || exception is BadImageFormatException ||
                                              exception is EntryPointNotFoundException || exception is PcapException)
            {
                Logging.Info("Npcap isn't installed correctly", exception);
                this.DisableCapture("Npcap isn't installed correctly: " + exception.Message);
            }
        }

        private void DisableCapture(string reason)
        {
            CaptureButton.Enabled = false;
            StopCaptureButton.Enabled = false;
            comboBox1.Enabled = false;
            this.textBox1.Text = reason;
        }

        private static string GetDeviceName(LibPcapLiveDevice liveDevice)
        {
            PcapInterface pcapInterface = liveDevice.Interface;
            if (!string.IsNullOrEmpty(pcapInterface.FriendlyName))
                return pcapInterface.FriendlyName;

            return string.IsNullOrEmpty(liveDevice.Description) ? liveDevice.Name : liveDevice.Description;
        }

        private void comboBox1_SelectedIndexChanged(object sender, EventArgs e)
        {
            int index = comboBox1.SelectedIndex;
            if (index < 0 || index >= this.devices.Count)
                return;

            this.device = this.devices[index];
            this.propertyGrid1.SelectedObject = this.device.Interface;
        }

        private void CaptureButton_Click(object sender, EventArgs e)
        {
            if (this.device == null)
                return;

            this.listBox1.Items.Clear();
            lock (this.packetsLock)
            {
                this.packets = new List<CapturedPacket>();
                this.newPackets = new List<CapturedPacket>();
            }

            try
            {
                this.StartCapture();
            }
            catch (Exception exception) when (exception is PcapException || exception is IOException || exception is UnauthorizedAccessException)
            {
                Logging.Error("Unable to start packet capture", exception);
                this.CloseDevice();
                MessageBox.Show("Unable to start packet capture: " + exception.Message, "Packet capture", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DumpToFileCheckbox.Enabled = false;
            promiscuousCheckbox.Enabled = false;
            comboBox1.Enabled = false;
            CaptureButton.Enabled = false;
            StopCaptureButton.Enabled = true;
            this.ShowState(CaptureState.Running);
        }

        private void StartCapture()
        {
            var configuration = new DeviceConfiguration
            {
                Mode = promiscuousCheckbox.Checked ? DeviceModes.Promiscuous : DeviceModes.None,
                ReadTimeout = 500
            };
            this.device.Open(configuration);
            this.SetFilter();

            if (DumpToFileCheckbox.Checked)
            {
                string folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                this.captureFileName = CapturedPacket.CreateCaptureFileName(folder, DateTime.Now);
                this.captureFile = new CaptureFileWriterDevice(this.captureFileName, FileMode.Create);
                this.captureFile.Open(this.device);
            }

            this.device.OnPacketArrival += this.Device_OnPacketArrival;
            this.device.OnCaptureStopped += this.Device_OnCaptureStopped;
            this.device.StartCapture();
        }

        private void SetFilter()
        {
            string filter = this.FilterTextBox.Text.Trim();
            if (string.IsNullOrEmpty(filter))
                return;

            try
            {
                this.device.Filter = filter;
            }
            catch (PcapException exception)
            {
                Logging.Info("Failed to set the filter: " + filter, exception);
                MessageBox.Show("Failed to set the filter: " + filter + "\r\n" + exception.Message, "Packet capture",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Device_OnPacketArrival(object sender, SharpPcap.PacketCapture e)
        {
            RawCapture raw = e.GetPacket();
            CaptureFileWriterDevice file = this.captureFile;
            if (file != null)
                file.Write(raw);

            lock (this.packetsLock)
            {
                var packet = new CapturedPacket(raw);
                this.packets.Add(packet);
                this.newPackets.Add(packet);
            }

            // packets arrive faster than the list can be updated, one pending update is enough
            if (Interlocked.Exchange(ref this.updateScheduled, 1) == 0)
                this.BeginInvokeSafe(this.UpdateUI);
        }

        private void Device_OnCaptureStopped(object sender, CaptureStoppedEventStatus status)
        {
            if (status == CaptureStoppedEventStatus.ErrorWhileCapturing)
                Logging.Error("Packet capture stopped because of error: " + this.device.LastError);
        }

        private void UpdateUI()
        {
            Interlocked.Exchange(ref this.updateScheduled, 0);
            List<CapturedPacket> toShow;
            lock (this.packetsLock)
            {
                toShow = this.newPackets;
                this.newPackets = new List<CapturedPacket>();
            }

            this.listBox1.BeginUpdate();
            this.listBox1.Items.AddRange(toShow.Cast<object>().ToArray());
            this.listBox1.EndUpdate();
        }

        private void StopCaptureButton_Click(object sender, EventArgs e)
        {
            CaptureButton.Enabled = false;
            StopCaptureButton.Enabled = false;
            this.ShowState(CaptureState.Stopping);
            // stop waits for the capture thread
            Task.Run(new Action(this.CloseDevice)).ContinueWith(task => this.CaptureStopped(), TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void CloseDevice()
        {
            LibPcapLiveDevice liveDevice = this.device;
            try
            {
                if (liveDevice.Started)
                    liveDevice.StopCapture();

                liveDevice.OnPacketArrival -= this.Device_OnPacketArrival;
                liveDevice.OnCaptureStopped -= this.Device_OnCaptureStopped;
                liveDevice.Close();
            }
            catch (PcapException exception)
            {
                Logging.Error("Unable to stop packet capture", exception);
            }

            CaptureFileWriterDevice file = this.captureFile;
            this.captureFile = null;
            if (file != null)
                file.Dispose();
        }

        private void CaptureStopped()
        {
            this.UpdateUI();
            CaptureButton.Enabled = true;
            comboBox1.Enabled = true;
            DumpToFileCheckbox.Enabled = true;
            promiscuousCheckbox.Enabled = true;
            this.ShowState(CaptureState.Stopped);

            if (DumpToFileCheckbox.Checked && File.Exists(this.captureFileName))
                ExternalLinks.ShowFileInExplorer(this.captureFileName);
        }

        private void ShowState(CaptureState state)
        {
            AmberPicture.Visible = state == CaptureState.Stopped;
            GreenPicture.Visible = state == CaptureState.Running;
            RedPicture.Visible = state == CaptureState.Stopping;
        }

        private void BeginInvokeSafe(MethodInvoker action)
        {
            if (this.IsDisposed || !this.IsHandleCreated)
                return;

            try
            {
                this.BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // control was disposed meanwhile
            }
        }

        private void listBox1_SelectedIndexChanged(object sender, EventArgs e)
        {
            var packet = listBox1.SelectedItem as CapturedPacket;
            if (packet == null)
                return;

            this.ShowHexView(packet);
            this.textBox1.Text = Encoding.Default.GetString(packet.Data);
            this.treeView1.BeginUpdate();
            this.treeView1.Nodes.Clear();
            TreeNode frame = this.treeView1.Nodes.Add("Frame");
            frame.Nodes.Add(string.Format("Date: {0:yyyy-MM-dd HH:mm:ss.ffffff}", packet.Timestamp));
            frame.Nodes.Add(string.Format("Packet length: {0}", packet.PacketLength));
            frame.Nodes.Add(string.Format("Captured length: {0}", packet.Data.Length));
            TreeNode layers = this.treeView1.Nodes.Add(packet.Summary);
            foreach (string line in packet.DescribeLayers())
            {
                layers.Nodes.Add(line);
            }

            this.treeView1.ExpandAll();
            this.treeView1.EndUpdate();
        }

        private void PacketCapture_Resize(object sender, EventArgs e)
        {
            int bytesPerLine = this.hexBox1.Width > 640 ? 16 : 8;
            if (bytesPerLine == this.hexBytesPerLine)
                return;

            this.hexBytesPerLine = bytesPerLine;
            this.ShowHexView(this.listBox1.SelectedItem as CapturedPacket);
        }

        private void ShowHexView(CapturedPacket packet)
        {
            this.hexBox1.Text = packet == null ? string.Empty : HexDump.Format(packet.Data, this.hexBytesPerLine);
        }

        private enum CaptureState
        {
            Stopped,
            Running,
            Stopping
        }
    }
}
