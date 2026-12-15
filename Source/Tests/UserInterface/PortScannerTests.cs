using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Network;
using Tests.Helpers;

namespace Tests.UserInterface
{
    /// <summary>
    /// Drives the port scanner tool without showing it: only the window handle is created,
    /// so that the results can be marshalled to the control.
    /// </summary>
    [STATestClass]
    public class PortScannerTests
    {
        [TestMethod]
        public void LocalListener_Scan_ShowsOpenPort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                using (var scanner = new PortScanner())
                {
                    IntPtr handle = scanner.Handle;
                    FillRange(scanner, port.ToString(), (port + 1).ToString());

                    PrivateAccess.Invoke(scanner, "StartButton_Click", scanner, EventArgs.Empty);
                    var startButton = (Button)PrivateAccess.GetField(scanner, "StartButton");
                    Assert.IsFalse(startButton.Enabled, "Running scan can't be started again.");
                    WaitUntil(() => startButton.Enabled);

                    var grid = (DataGridView)PrivateAccess.GetField(scanner, "resultsGridView");
                    Assert.AreEqual(1, grid.Rows.Count, "Only the listening port is open.");
                    Assert.AreEqual(new IPEndPoint(IPAddress.Loopback, port).ToString(), grid.Rows[0].Cells[0].Value.ToString());
                    Assert.AreEqual("Outstanding requests: 0", GetStatus(scanner));
                }
            }
            finally
            {
                listener.Stop();
            }
        }

        [TestMethod]
        public void InvalidPortRange_Start_ShowsMessage()
        {
            using (var scanner = new PortScanner())
            {
                IntPtr handle = scanner.Handle;
                FillRange(scanner, "0", "80");

                PrivateAccess.Invoke(scanner, "StartButton_Click", scanner, EventArgs.Empty);

                StringAssert.Contains(GetStatus(scanner), "valid");
                Assert.IsTrue(((Button)PrivateAccess.GetField(scanner, "StartButton")).Enabled);
            }
        }

        private static void FillRange(PortScanner scanner, string firstPort, string lastPort)
        {
            SetText(scanner, "a", "127");
            SetText(scanner, "b", "0");
            SetText(scanner, "c", "0");
            SetText(scanner, "d", "1");
            SetText(scanner, "e", "1");
            SetText(scanner, "pa", firstPort);
            SetText(scanner, "pb", lastPort);
        }

        private static void SetText(PortScanner scanner, string field, string text)
        {
            ((TextBox)PrivateAccess.GetField(scanner, field)).Text = text;
        }

        private static string GetStatus(PortScanner scanner)
        {
            return ((Label)PrivateAccess.GetField(scanner, "ScanResultsLabel")).Text;
        }

        private static void WaitUntil(Func<bool> condition)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.IsTrue(watch.ElapsedMilliseconds < 15000, "Scan didn't finish in time.");
                Application.DoEvents();
                System.Threading.Thread.Sleep(10);
            }
        }
    }
}
