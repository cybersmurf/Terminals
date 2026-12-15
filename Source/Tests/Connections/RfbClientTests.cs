using System;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Plugins.Vnc.Rfb;

namespace Tests.Connections
{
    /// <summary>
    /// Protocol handshake and server messages against fake VNC server listening on loopback.
    /// </summary>
    [TestClass]
    public class RfbClientTests
    {
        private const string PASSWORD = "secret";

        [TestMethod]
        public void Version38VncAuthentication_Handshake_InitializesDesktop()
        {
            byte[] challenge = Enumerable.Range(1, 16).Select(i => (byte)i).ToArray();
            byte[] response = null;
            byte[] clientVersion = null;
            byte[] pixelFormat = null;
            byte[] encodings = null;
            byte[] request = null;
            using (var server = new FakeRfbServer(s =>
            {
                s.Write(Encoding.ASCII.GetBytes("RFB 003.008\n"));
                clientVersion = s.Read(12);
                s.Write(2, 16, 2); // Tight is not supported, VNC authentication is used
                Assert.AreEqual(2, s.Read(1)[0], "VNC authentication has to be selected.");
                s.Write(challenge);
                response = s.Read(16);
                s.WriteU32(0);
                Assert.AreEqual(1, s.Read(1)[0], "Client asks for shared desktop.");
                s.WriteServerInit(4, 2, "Desktop");
                pixelFormat = s.Read(20);
                encodings = s.Read(24);
                request = s.Read(10);
            }))
            using (RfbClient client = server.Connect())
            {
                client.Handshake(() => PASSWORD);
                server.Wait();

                Assert.AreEqual("RFB 003.008\n", Encoding.ASCII.GetString(clientVersion));
                CollectionAssert.AreEqual(ExpectedResponse(challenge, PASSWORD), response);
                Assert.AreEqual("Desktop", client.DesktopName);
                Assert.AreEqual(4, client.Framebuffer.Width);
                Assert.AreEqual(2, client.Framebuffer.Height);
                CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 0, 32, 24, 0, 1, 0, 255, 0, 255, 0, 255, 16, 8, 0, 0, 0, 0 }, pixelFormat);
                CollectionAssert.AreEqual(new byte[] { 2, 0, 0, 5, 0, 0, 0, 16, 0, 0, 0, 5, 0, 0, 0, 1, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0x21 }, encodings);
                CollectionAssert.AreEqual(new byte[] { 3, 0, 0, 0, 0, 0, 0, 4, 0, 2 }, request, "First update is not incremental.");
            }
        }

        [TestMethod]
        public void WrongPassword_Handshake_ThrowsAuthenticationWithReason()
        {
            using (var server = new FakeRfbServer(s =>
            {
                s.Write(Encoding.ASCII.GetBytes("RFB 003.008\n"));
                s.Read(12);
                s.Write(1, 2);
                s.Read(1);
                s.Write(new byte[16]);
                s.Read(16);
                s.WriteU32(1);
                s.WriteString("Authentication failed");
            }))
            using (RfbClient client = server.Connect())
            {
                var exception = Assert.ThrowsExactly<RfbAuthenticationException>(() => client.Handshake(() => PASSWORD));
                Assert.AreEqual("Authentication failed", exception.Message);
                server.Wait();
            }
        }

        [TestMethod]
        public void Version33WithoutSecurity_Handshake_DoesNotAskPassword()
        {
            byte[] clientVersion = null;
            using (var server = new FakeRfbServer(s =>
            {
                s.Write(Encoding.ASCII.GetBytes("RFB 003.003\n"));
                clientVersion = s.Read(12);
                s.WriteU32(1); // None, version 3.3 doesn't send security result
                Assert.AreEqual(1, s.Read(1)[0]);
                s.WriteServerInit(2, 2, "Old");
                s.Read(20 + 24 + 10);
            }))
            using (RfbClient client = server.Connect())
            {
                client.Handshake(() => throw new InvalidOperationException("Password is not required."));
                server.Wait();

                Assert.AreEqual("RFB 003.003\n", Encoding.ASCII.GetString(clientVersion));
                Assert.AreEqual(3, client.MinorVersion);
                Assert.AreEqual("Old", client.DesktopName);
            }
        }

        [TestMethod]
        public void UnsupportedSecurity_Handshake_ThrowsWithOfferedTypes()
        {
            using (var server = new FakeRfbServer(s =>
            {
                s.Write(Encoding.ASCII.GetBytes("RFB 003.007\n"));
                s.Read(12);
                s.Write(2, 16, 19);
            }))
            using (RfbClient client = server.Connect())
            {
                var exception = Assert.ThrowsExactly<RfbException>(() => client.Handshake(() => PASSWORD));
                StringAssert.Contains(exception.Message, "16, 19");
                server.Wait();
            }
        }

        [TestMethod]
        public void EmptyPassword_Handshake_ThrowsPasswordRequired()
        {
            using (var server = new FakeRfbServer(s =>
            {
                s.Write(Encoding.ASCII.GetBytes("RFB 003.008\n"));
                s.Read(12);
                s.Write(1, 2);
                s.Read(1);
                s.Write(new byte[16]);
            }))
            using (RfbClient client = server.Connect())
            {
                var exception = Assert.ThrowsExactly<RfbException>(() => client.Handshake(() => string.Empty));
                StringAssert.Contains(exception.Message, "requires password");
                server.Wait();
            }
        }

        [TestMethod]
        [DataRow("RFB 003.008\n", 8)]
        [DataRow("RFB 003.889\n", 889)]
        [DataRow("RFB 003.003\n", 3)]
        public void ServerVersion_ParseVersion_ReturnsMinor(string version, int expected)
        {
            Assert.AreEqual(expected, RfbClient.ParseVersion(Encoding.ASCII.GetBytes(version)));
        }

        [TestMethod]
        [DataRow("SSH-2.0-Open")]
        [DataRow("RFB 004.001\n")]
        [DataRow("RFB 003.00x\n")]
        public void NotSupportedVersion_ParseVersion_Throws(string version)
        {
            Assert.ThrowsExactly<RfbException>(() => RfbClient.ParseVersion(Encoding.ASCII.GetBytes(version)));
        }

        [TestMethod]
        [DataRow(8, 8)]
        [DataRow(889, 8)]
        [DataRow(7, 7)]
        [DataRow(3, 3)]
        [DataRow(5, 3)]
        [DataRow(9, 3)]
        public void ServerMinor_SelectMinorVersion_UsesPublishedVersionsOnly(int serverMinor, int expected)
        {
            Assert.AreEqual(expected, RfbClient.SelectMinorVersion(serverMinor));
        }

        [TestMethod]
        public void NoneAndVncOffered_SelectSecurity_PrefersNone()
        {
            Assert.AreEqual(RfbClient.SECURITY_NONE, RfbClient.SelectSecurity(new byte[] { 2, 1 }));
        }

        [TestMethod]
        public void RawRectangle_ProcessMessage_UpdatesFramebufferAndRequestsIncrementalUpdate()
        {
            Rectangle updated = Rectangle.Empty;
            byte[] request = null;
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                s.Write(0, 0, 0, 1); // FramebufferUpdate with one rectangle
                s.WriteRectangle(1, 1, 2, 1, RfbClient.ENCODING_RAW);
                s.Write(0x33, 0x22, 0x11, 0, 0x66, 0x55, 0x44, 0);
                request = s.Read(10);
            }))
            using (RfbClient client = server.Connect())
            {
                client.FramebufferUpdated += rectangle => updated = rectangle;
                client.Handshake(() => PASSWORD);
                client.ProcessMessage();
                server.Wait();

                Assert.AreEqual(new Rectangle(1, 1, 2, 1), updated);
                Assert.AreEqual(0x112233, client.Framebuffer.GetPixel(1, 1));
                Assert.AreEqual(0x445566, client.Framebuffer.GetPixel(2, 1));
                Assert.AreEqual(0, client.Framebuffer.GetPixel(0, 1));
                CollectionAssert.AreEqual(new byte[] { 3, 1, 0, 0, 0, 0, 0, 4, 0, 2 }, request);
            }
        }

        [TestMethod]
        public void DesktopSize_ProcessMessage_ResizesAndRequestsFullUpdate()
        {
            Size resized = Size.Empty;
            byte[] request = null;
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                s.Write(0, 0, 0, 1);
                s.WriteRectangle(0, 0, 8, 6, RfbClient.ENCODING_DESKTOP_SIZE);
                request = s.Read(10);
            }))
            using (RfbClient client = server.Connect())
            {
                client.DesktopResized += size => resized = size;
                client.Handshake(() => PASSWORD);
                client.ProcessMessage();
                server.Wait();

                Assert.AreEqual(new Size(8, 6), resized);
                Assert.AreEqual(8, client.Framebuffer.Width);
                CollectionAssert.AreEqual(new byte[] { 3, 0, 0, 0, 0, 0, 0, 8, 0, 6 }, request);
            }
        }

        [TestMethod]
        public void RectangleOutsideOfDesktop_ProcessMessage_Throws()
        {
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                s.Write(0, 0, 0, 1);
                s.WriteRectangle(3, 0, 2, 1, RfbClient.ENCODING_RAW);
            }))
            using (RfbClient client = server.Connect())
            {
                client.Handshake(() => PASSWORD);
                Assert.ThrowsExactly<RfbException>(() => client.ProcessMessage());
                server.Wait();
            }
        }

        [TestMethod]
        public void ServerCutText_ProcessMessage_RaisesClipboardWithWindowsLines()
        {
            string received = null;
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                s.Write(3, 0, 0, 0);
                s.WriteString("first\ndéjà");
            }))
            using (RfbClient client = server.Connect())
            {
                client.ClipboardReceived += text => received = text;
                client.Handshake(() => PASSWORD);
                client.ProcessMessage();
                server.Wait();

                Assert.AreEqual("first\r\ndéjà", received);
            }
        }

        [TestMethod]
        public void TextWithNewLines_SendClipboard_SendsLatin1WithLineFeeds()
        {
            byte[] message = null;
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                message = s.Read(8 + 4);
            }))
            using (RfbClient client = server.Connect())
            {
                client.Handshake(() => PASSWORD);
                client.SendClipboard("a\r\néč");
                server.Wait();

                CollectionAssert.AreEqual(new byte[] { 6, 0, 0, 0, 0, 0, 0, 4, (byte)'a', 10, 0xE9, (byte)'?' }, message);
            }
        }

        [TestMethod]
        public void PointerOutsideOfDesktop_SendPointer_SendsNearestPosition()
        {
            byte[] message = null;
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                message = s.Read(6);
            }))
            using (RfbClient client = server.Connect())
            {
                client.Handshake(() => PASSWORD);
                client.SendPointer(5, 100, -3);
                server.Wait();

                CollectionAssert.AreEqual(new byte[] { 5, 5, 0, 3, 0, 0 }, message);
            }
        }

        [TestMethod]
        public void CtrlAltDel_SendSpecialKeys_PressesAndReleasesInReverseOrder()
        {
            byte[] messages = null;
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                messages = s.Read(6 * 8);
            }))
            using (RfbClient client = server.Connect())
            using (var desktop = new VncDesktop())
            {
                client.Handshake(() => PASSWORD);
                desktop.Attach(client);
                desktop.SendSpecialKeys(VncSpecialKeys.CtrlAltDel);
                server.Wait();

                var events = Enumerable.Range(0, 6)
                    .Select(i => string.Format("{0}:{1:x}", messages[i * 8 + 1], ToU32(messages, i * 8 + 4)))
                    .ToArray();
                CollectionAssert.AreEqual(new[] { "1:ffe3", "1:ffe9", "1:ffff", "0:ffff", "0:ffe9", "0:ffe3" }, events);
            }
        }

        [TestMethod]
        public void ViewOnly_SendSpecialKeys_SendsNothing()
        {
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                s.Write(2); // bell, client has nothing to send
            }))
            using (RfbClient client = server.Connect())
            using (var desktop = new VncDesktop { ViewOnly = true })
            {
                bool bell = false;
                client.Bell += () => bell = true;
                client.Handshake(() => PASSWORD);
                desktop.Attach(client);
                desktop.SendSpecialKeys(VncSpecialKeys.AltF4);
                client.ProcessMessage();
                server.Wait();
                Assert.IsTrue(bell);
            }
        }

        [TestMethod]
        public void FramebufferUpdate_ApplyUpdate_CopiesPixelsToBitmap()
        {
            using (var server = new FakeRfbServer(s =>
            {
                s.Handshake(4, 2);
                s.Write(0, 0, 0, 1);
                s.WriteRectangle(2, 1, 1, 1, RfbClient.ENCODING_RAW);
                s.Write(0x30, 0x20, 0x10, 0);
                s.Read(10);
            }))
            using (RfbClient client = server.Connect())
            using (var desktop = new VncDesktop { Size = new Size(8, 4), ScaleToFit = true })
            {
                client.Handshake(() => PASSWORD);
                desktop.Attach(client);
                client.ProcessMessage();
                server.Wait();
                desktop.ApplyUpdate();

                Assert.AreEqual(Color.FromArgb(255, 0x10, 0x20, 0x30), desktop.Bitmap.GetPixel(2, 1));
                Assert.AreEqual(new Point(3, 1), desktop.ToRemote(new Point(7, 3)), "Scaled position is converted to the desktop.");
            }
        }

        [TestMethod]
        public void NotVncService_IsRfbServer_ReturnsFalse()
        {
            using (var server = new FakeRfbServer(s => s.Write(Encoding.ASCII.GetBytes("SSH-2.0-OpenSSH\r\n"))))
            {
                Assert.IsFalse(RfbClient.IsRfbServer("127.0.0.1", server.Port, 5000));
                server.Wait();
            }
        }

        [TestMethod]
        public void VncService_IsRfbServer_ReturnsTrue()
        {
            using (var server = new FakeRfbServer(s => s.Write(Encoding.ASCII.GetBytes("RFB 003.008\n"))))
            {
                Assert.IsTrue(RfbClient.IsRfbServer("127.0.0.1", server.Port, 5000));
                server.Wait();
            }
        }

        [TestMethod]
        [DataRow((byte)0x01, (byte)0x80)]
        [DataRow((byte)0x70, (byte)0x0E)]
        [DataRow((byte)0xF0, (byte)0x0F)]
        public void Value_ReverseBits_ReturnsMirroredBits(byte value, byte expected)
        {
            Assert.AreEqual(expected, VncAuthentication.ReverseBits(value));
        }

        [TestMethod]
        public void LongPassword_CreateKey_UsesFirstEightCharacters()
        {
            byte[] key = VncAuthentication.CreateKey("password123");
            CollectionAssert.AreEqual(Encoding.ASCII.GetBytes("password").Select(VncAuthentication.ReverseBits).ToArray(), key);
        }

        [TestMethod]
        [DataRow('a', 0x61u)]
        [DataRow('\u00e9', 0xE9u)]
        [DataRow('\u010d', 0x0100010Du)]
        public void Character_FromCharacter_ReturnsKeysym(char character, uint expected)
        {
            Assert.AreEqual(expected, KeySymbols.FromCharacter(character));
        }

        [TestMethod]
        public void SpecialKeys_TryGetSpecial_ReturnsX11Keysyms()
        {
            uint keysym;
            Assert.IsTrue(KeySymbols.TryGetSpecial(System.Windows.Forms.Keys.F12, out keysym));
            Assert.AreEqual(0xffc9u, keysym);
            Assert.IsTrue(KeySymbols.TryGetSpecial(System.Windows.Forms.Keys.Enter, out keysym));
            Assert.AreEqual(0xff0du, keysym);
            Assert.IsFalse(KeySymbols.TryGetSpecial(System.Windows.Forms.Keys.A, out keysym), "Letters are sent as characters.");
        }

        [TestMethod]
        public void CtrlShiftLetter_TryGetControlCharacter_ReturnsUpperLetter()
        {
            uint keysym;
            Assert.IsTrue(KeySymbols.TryGetControlCharacter(System.Windows.Forms.Keys.C, true, out keysym));
            Assert.AreEqual((uint)'C', keysym);
            Assert.IsTrue(KeySymbols.TryGetControlCharacter(System.Windows.Forms.Keys.D5, false, out keysym));
            Assert.AreEqual((uint)'5', keysym);
        }

        /// <summary>
        /// DES of the challenge by the password with mirrored bits, computed independently of the client.
        /// </summary>
        private static byte[] ExpectedResponse(byte[] challenge, string password)
        {
            var key = new byte[8];
            byte[] characters = Encoding.ASCII.GetBytes(password);
            for (int index = 0; index < characters.Length && index < 8; index++)
            {
                int mirrored = 0;
                for (int bit = 0; bit < 8; bit++)
                {
                    if ((characters[index] & (1 << bit)) != 0)
                        mirrored |= 0x80 >> bit;
                }

                key[index] = (byte)mirrored;
            }

            using (DES des = DES.Create())
            {
                des.Mode = CipherMode.ECB;
                des.Padding = PaddingMode.None;
                des.Key = key;
                return des.CreateEncryptor().TransformFinalBlock(challenge, 0, challenge.Length);
            }
        }

        private static uint ToU32(byte[] buffer, int offset)
        {
            return ((uint)buffer[offset] << 24) | ((uint)buffer[offset + 1] << 16) | ((uint)buffer[offset + 2] << 8) | buffer[offset + 3];
        }
    }
}
