using System;
using System.Windows.Forms;

namespace Terminals.Network
{
    internal partial class LocalConnections : UserControl
    {
        public LocalConnections()
        {
            InitializeComponent();

        }
        private void timer1_Tick(object sender, EventArgs e)
        {
            this.dataGridView1.DataSource = LocalNetwork.GetTcpConnections();
        }

        private void LocalConnections_Load(object sender, EventArgs e)
        {
            this.dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            timer1_Tick(null, null);
            timer1.Enabled = true;
            timer1.Start();
        }
    }
}
