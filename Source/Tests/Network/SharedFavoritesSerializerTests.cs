using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals;
using Terminals.Network;

namespace Tests.Network
{
    [TestClass]
    public class SharedFavoritesSerializerTests
    {
        [TestMethod]
        public void SerializedFavorites_Deserialize_ReturnsSameValues()
        {
            var source = new List<SharedFavorite>
            {
                new SharedFavorite
                {
                    Name = "Server A",
                    ServerName = "server-a",
                    Protocol = "RDP",
                    Port = 3389,
                    DesktopSize = DesktopSize.FullScreen,
                    Colors = Colors.Bits32,
                    RedirectedDrives = new List<string> { "C:", "D:" },
                    Tags = "Prod,Web"
                },
                new SharedFavorite { Name = "Server B", ServerName = "server-b", Protocol = "SSH", Port = 22 }
            };

            byte[] data = SharedFavoritesSerializer.Serialize(source);
            List<SharedFavorite> received = SharedFavoritesSerializer.Deserialize(new MemoryStream(data));

            Assert.HasCount(2, received);
            SharedFavorite first = received[0];
            Assert.AreEqual("Server A", first.Name);
            Assert.AreEqual("server-a", first.ServerName);
            Assert.AreEqual(3389, first.Port);
            Assert.AreEqual(DesktopSize.FullScreen, first.DesktopSize);
            Assert.AreEqual(Colors.Bits32, first.Colors);
            CollectionAssert.AreEqual(new[] { "C:", "D:" }, first.RedirectedDrives);
            Assert.AreEqual("Prod,Web", first.Tags);
            Assert.AreEqual("SSH", received[1].Protocol);
        }

        [TestMethod]
        public void DocumentWithDtd_Deserialize_IsRejected()
        {
            const string xml = "<?xml version=\"1.0\"?><!DOCTYPE x [<!ENTITY e SYSTEM \"file:///c:/windows/win.ini\">]>" +
                               "<ArrayOfSharedFavorite><SharedFavorite><Name>&e;</Name></SharedFavorite></ArrayOfSharedFavorite>";
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

            Assert.Throws<System.InvalidOperationException>(() => SharedFavoritesSerializer.Deserialize(stream));
        }
    }
}
