using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PacketDotNet;
using SharpPcap;
using SharpPcap.LibPcap;
using Terminals.Network.Tools.Pcap;

namespace Tests.Network
{
    [TestClass]
    public class PacketCaptureTests
    {
        private static readonly PhysicalAddress SOURCE_MAC = PhysicalAddress.Parse("00-11-22-33-44-55");
        private static readonly PhysicalAddress TARGET_MAC = PhysicalAddress.Parse("66-77-88-99-AA-BB");
        private static readonly IPAddress SOURCE_IP = IPAddress.Parse("10.0.0.1");
        private static readonly IPAddress TARGET_IP = IPAddress.Parse("10.0.0.2");

        public TestContext TestContext { get; set; }

        [TestMethod]
        public void Summary_TcpPacket_ContainsAddressesAndPorts()
        {
            var tcp = new TcpPacket(51000, 443);
            CapturedPacket packet = CreatePacket(CreateIpPacket(tcp));
            Assert.AreEqual("TCP 10.0.0.1:51000 > 10.0.0.2:443", packet.Summary);
        }

        [TestMethod]
        public void Summary_UdpPacket_ContainsAddressesAndPorts()
        {
            var udp = new UdpPacket(53000, 53);
            CapturedPacket packet = CreatePacket(CreateIpPacket(udp));
            Assert.AreEqual("UDP 10.0.0.1:53000 > 10.0.0.2:53", packet.Summary);
        }

        [TestMethod]
        public void Summary_IcmpPacket_ContainsUpperCaseProtocolAndAddresses()
        {
            var icmp = new IcmpV4Packet(new PacketDotNet.Utils.ByteArraySegment(new byte[8]));
            var ip = new IPv4Packet(SOURCE_IP, TARGET_IP) { PayloadPacket = icmp, Protocol = ProtocolType.Icmp };
            var ethernet = new EthernetPacket(SOURCE_MAC, TARGET_MAC, EthernetType.IPv4) { PayloadPacket = ip };
            ip.UpdateCalculatedValues();
            Assert.AreEqual("ICMP 10.0.0.1 > 10.0.0.2", CreatePacket(ethernet).Summary);
        }

        [TestMethod]
        public void Summary_ArpRequest_ContainsProtocolAddresses()
        {
            var arp = new ArpPacket(ArpOperation.Request, TARGET_MAC, TARGET_IP, SOURCE_MAC, SOURCE_IP);
            var ethernet = new EthernetPacket(SOURCE_MAC, PhysicalAddress.Parse("FF-FF-FF-FF-FF-FF"), EthernetType.Arp) { PayloadPacket = arp };
            CapturedPacket packet = CreatePacket(ethernet);
            Assert.AreEqual("ARP Request 10.0.0.1 > 10.0.0.2", packet.Summary);
        }

        [TestMethod]
        public void Summary_InvalidData_DoesNotThrow()
        {
            var raw = new RawCapture(LinkLayers.Ethernet, new PosixTimeval(), new byte[] { 1, 2, 3 });
            var packet = new CapturedPacket(raw);
            Assert.IsFalse(string.IsNullOrEmpty(packet.Summary));
            Assert.IsTrue(packet.DescribeLayers().Any(), "At least summary is described");
        }

        [TestMethod]
        public void DescribeLayers_TcpPacket_DescribesAllLayers()
        {
            CapturedPacket packet = CreatePacket(CreateIpPacket(new TcpPacket(51000, 443)));
            string description = string.Join("\n", packet.DescribeLayers());
            StringAssert.Contains(description, "Ethernet");
            StringAssert.Contains(description, "10.0.0.2");
            StringAssert.Contains(description, "443");
        }

        [TestMethod]
        public void ToString_ContainsTimeLengthAndSummary()
        {
            DateTime captured = new DateTime(2026, 12, 15, 14, 30, 5, 123, DateTimeKind.Utc);
            EthernetPacket ethernet = CreateIpPacket(new TcpPacket(51000, 443));
            var raw = new RawCapture(LinkLayers.Ethernet, new PosixTimeval(captured), ethernet.Bytes);
            var packet = new CapturedPacket(raw);

            string expected = string.Format("{0:HH:mm:ss.fff}  {1,5} B  TCP 10.0.0.1:51000 > 10.0.0.2:443",
                captured.ToLocalTime(), ethernet.Bytes.Length);
            Assert.AreEqual(expected, packet.ToString());
        }

        [TestMethod]
        public void CreateCaptureFileName_UsesTimestampAndPcapExtension()
        {
            string fileName = CapturedPacket.CreateCaptureFileName(@"C:\Captures", new DateTime(2026, 12, 15, 8, 5, 9));
            Assert.AreEqual(@"C:\Captures\Terminals_20261215_080509.pcap", fileName);
        }

        /// <summary>
        /// Needs Npcap, which isn't installed on build servers.
        /// </summary>
        [TestMethod]
        public void CaptureFile_WrittenPackets_AreReadBack()
        {
            if (!NpcapLibrary.EnsureLoaded())
                Assert.Inconclusive("Npcap isn't installed.");

            string file = Path.Combine(this.TestContext.TestRunDirectory ?? Path.GetTempPath(), Guid.NewGuid() + ".pcap");
            EthernetPacket ethernet = CreateIpPacket(new TcpPacket(51000, 443));
            try
            {
                using (var writer = new CaptureFileWriterDevice(file, FileMode.Create))
                {
                    writer.Open(new DeviceConfiguration { LinkLayerType = LinkLayers.Ethernet });
                    writer.Write(new RawCapture(LinkLayers.Ethernet, new PosixTimeval(DateTime.UtcNow), ethernet.Bytes));
                }

                using (var reader = new CaptureFileReaderDevice(file))
                {
                    reader.Open(new DeviceConfiguration());
                    PacketCapture capture;
                    Assert.AreEqual(GetPacketStatus.PacketRead, reader.GetNextPacket(out capture));
                    var packet = new CapturedPacket(capture.GetPacket());
                    Assert.AreEqual("TCP 10.0.0.1:51000 > 10.0.0.2:443", packet.Summary);
                }
            }
            finally
            {
                File.Delete(file);
            }
        }

        private static EthernetPacket CreateIpPacket(Packet transport)
        {
            var ip = new IPv4Packet(SOURCE_IP, TARGET_IP) { PayloadPacket = transport };
            var ethernet = new EthernetPacket(SOURCE_MAC, TARGET_MAC, EthernetType.IPv4) { PayloadPacket = ip };
            ip.UpdateCalculatedValues();
            return ethernet;
        }

        private static CapturedPacket CreatePacket(EthernetPacket ethernet)
        {
            var raw = new RawCapture(LinkLayers.Ethernet, new PosixTimeval(), ethernet.Bytes);
            return new CapturedPacket(raw);
        }
    }
}
