using System.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Plugins.Vnc.Rfb;
using Tests.Connections;

namespace Tests.UserInterface
{
    /// <summary>
    /// Painting of the remote desktop, the control is drawn into bitmap without showing any window.
    /// </summary>
    [STATestClass]
    public class VncDesktopTests
    {
        [TestMethod]
        public void ScaleToFit_DrawToBitmap_PaintsDesktopCenteredWithBackground()
        {
            using (Bitmap painted = Paint(true, new Size(40, 10)))
            {
                Color background = Color.FromArgb(32, 32, 32);
                Assert.AreEqual(background.ToArgb(), painted.GetPixel(2, 5).ToArgb(), "Free space is filled by background.");
                // the scaled image is interpolated, colors are mixed near the middle
                Color left = painted.GetPixel(11, 5);
                Color right = painted.GetPixel(28, 5);
                Assert.IsTrue(left.R > 200 && left.B < 60, "Left half of the scaled desktop is red: " + left);
                Assert.IsTrue(right.B > 200 && right.R < 60, "Right half of the scaled desktop is blue: " + right);
            }
        }

        [TestMethod]
        public void WithoutScaling_DrawToBitmap_PaintsDesktopInOriginalSize()
        {
            using (Bitmap painted = Paint(false, new Size(40, 30)))
            {
                Assert.AreEqual(Color.Red.ToArgb(), painted.GetPixel(1, 1).ToArgb());
                Assert.AreEqual(Color.Blue.ToArgb(), painted.GetPixel(3, 1).ToArgb());
                Assert.AreEqual(Color.FromArgb(32, 32, 32).ToArgb(), painted.GetPixel(10, 10).ToArgb());
            }
        }

        /// <summary>
        /// Desktop 4x2 pixels, left half red and right half blue.
        /// </summary>
        private static Bitmap Paint(bool scale, Size size)
        {
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                s.Write(0, 0, 0, 1);
                s.WriteRectangle(0, 0, 4, 2, 0);
                for (int y = 0; y < 2; y++)
                {
                    s.Write(0, 0, 0xFF, 0, 0, 0, 0xFF, 0);
                    s.Write(0xFF, 0, 0, 0, 0xFF, 0, 0, 0);
                }

                s.Read(10);
            }))
            using (RfbClient client = server.Connect())
            using (var desktop = new VncDesktop { Size = size, ScaleToFit = scale })
            {
                client.Handshake(() => "password");
                desktop.Attach(client);
                client.ProcessMessage();
                server.Wait();
                desktop.ApplyUpdate();

                var painted = new Bitmap(size.Width, size.Height);
                desktop.DrawToBitmap(painted, new Rectangle(Point.Empty, size));
                return painted;
            }
        }
    }
}
