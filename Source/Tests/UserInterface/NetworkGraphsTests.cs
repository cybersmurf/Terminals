using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Net.NetworkInformation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Network;
using Tests.Helpers;
using ZedGraph;
using PingControl = Terminals.Network.Ping;

namespace Tests.UserInterface
{
    /// <summary>
    /// Graphs in Ping and Trace route tools are rendered to bitmap only, no window is shown.
    /// Checks the ZedGraph package works on both .NET Framework and .NET.
    /// </summary>
    [STATestClass]
    public class NetworkGraphsTests
    {
        [TestMethod]
        public void PingResults_UpdateGraph_DrawsBothCurves()
        {
            using (var ping = new PingControl())
            {
                var replies = new List<PingReplyData>
                {
                    new PingReplyData(1, "Success", "host", "127.0.0.1", 32, 128, 10),
                    new PingReplyData(2, "Success", "host", "127.0.0.1", 32, 128, 30),
                    new PingReplyData(3, "Success", "host", "127.0.0.1", 32, 128, 20)
                };
                PrivateAccess.SetField(ping, "pingList", replies);

                PrivateAccess.Invoke(ping, "UpdateGraph");

                AssertGraphRendered((ZedGraphControl)PrivateAccess.GetField(ping, "ZGraph"), 3);
            }
        }

        [TestMethod]
        public void TraceRouteResults_UpdateGraph_DrawsBothCurves()
        {
            using (var traceRoute = new TraceRouteControl())
            {
                var hops = new List<TraceRouteHopData>
                {
                    new TraceRouteHopData(1, IPAddress.Parse("192.168.0.1"), 2, IPStatus.Success, false),
                    new TraceRouteHopData(2, IPAddress.Parse("10.0.0.1"), 15, IPStatus.Success, false)
                };
                PrivateAccess.SetField(traceRoute, "hopList", hops);

                PrivateAccess.Invoke(traceRoute, "UpdateGraph");

                AssertGraphRendered((ZedGraphControl)PrivateAccess.GetField(traceRoute, "ZGraph"), 2);
            }
        }

        private static void AssertGraphRendered(ZedGraphControl graph, int expectedPoints)
        {
            GraphPane pane = graph.GraphPane;
            Assert.AreEqual(2, pane.CurveList.Count, "Results and average curves are expected.");
            Assert.AreEqual(expectedPoints, pane.CurveList[0].Points.Count);

            using (Bitmap image = (Bitmap)pane.GetImage(400, 300, 96))
            {
                Assert.AreEqual(400, image.Width);
                Assert.IsTrue(ContainsColor(image, Color.Blue), "Blue results curve has to be drawn.");
                Assert.IsTrue(ContainsColor(image, Color.Red), "Red average curve has to be drawn.");
            }
        }

        private static bool ContainsColor(Bitmap image, Color expected)
        {
            for (int x = 0; x < image.Width; x++)
            {
                for (int y = 0; y < image.Height; y++)
                {
                    Color pixel = image.GetPixel(x, y);
                    if (pixel.R == expected.R && pixel.G == expected.G && pixel.B == expected.B)
                        return true;
                }
            }

            return false;
        }
    }
}
