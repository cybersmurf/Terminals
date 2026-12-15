using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PacketDotNet;
using SharpPcap;

namespace Terminals.Network.Tools.Pcap
{
    /// <summary>
    /// One packet captured by the packet capture tool, keeps the raw data for the capture file
    /// and provides human readable description of its protocol layers.
    /// </summary>
    internal class CapturedPacket
    {
        private readonly Lazy<Packet> parsed;

        private string summary;

        internal CapturedPacket(RawCapture raw)
        {
            this.Raw = raw;
            this.parsed = new Lazy<Packet>(this.TryParse);
        }

        internal RawCapture Raw { get; private set; }

        internal DateTime Timestamp
        {
            get { return this.Raw.Timeval.Date.ToLocalTime(); }
        }

        internal byte[] Data
        {
            get { return this.Raw.Data; }
        }

        /// <summary>
        /// Length of the packet on the wire, captured data may be shorter.
        /// </summary>
        internal int PacketLength
        {
            get { return this.Raw.PacketLength; }
        }

        /// <summary>
        /// Short description of the most specific protocol, e.g. "TCP 10.0.0.1:51000 > 10.0.0.2:443".
        /// </summary>
        internal string Summary
        {
            get
            {
                if (this.summary == null)
                    this.summary = this.TryCreateSummary();

                return this.summary;
            }
        }

        internal static string CreateCaptureFileName(string folder, DateTime now)
        {
            return Path.Combine(folder, string.Format("Terminals_{0:yyyyMMdd_HHmmss}.pcap", now));
        }

        /// <summary>
        /// Lines of the detailed description of all protocol layers.
        /// </summary>
        internal IEnumerable<string> DescribeLayers()
        {
            Packet packet = this.parsed.Value;
            if (packet == null)
                return new[] { this.Summary };

            string verbose;
            try
            {
                verbose = packet.ToString(StringOutputType.Verbose);
            }
            catch (Exception exception) when (IsMalformedPacket(exception))
            {
                // layers are parsed lazily, malformed data fails first here
                return new[] { this.Summary };
            }

            return verbose.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.TrimEnd())
                .Where(line => line.Length > 0);
        }

        public override string ToString()
        {
            return string.Format("{0:HH:mm:ss.fff}  {1,5} B  {2}", this.Timestamp, this.PacketLength, this.Summary);
        }

        private Packet TryParse()
        {
            try
            {
                return Packet.ParsePacket(this.Raw.LinkLayerType, this.Raw.Data);
            }
            catch (Exception exception)
            {
                Logging.Info("Unable to parse captured packet", exception);
                return null;
            }
        }

        private string TryCreateSummary()
        {
            try
            {
                return this.CreateSummary();
            }
            catch (Exception exception) when (IsMalformedPacket(exception))
            {
                return "Malformed " + this.Raw.LinkLayerType;
            }
        }

        private static bool IsMalformedPacket(Exception exception)
        {
            return exception is IndexOutOfRangeException || exception is ArgumentException || exception is InvalidOperationException;
        }

        private string CreateSummary()
        {
            Packet packet = this.parsed.Value;
            if (packet == null)
                return "Unknown " + this.Raw.LinkLayerType;

            var arp = packet.Extract<ArpPacket>();
            if (arp != null)
                return string.Format("ARP {0} {1} > {2}", arp.Operation, arp.SenderProtocolAddress, arp.TargetProtocolAddress);

            var ip = packet.Extract<IPPacket>();
            if (ip == null)
                return LayerName(Innermost(packet));

            var tcp = packet.Extract<TcpPacket>();
            if (tcp != null)
                return string.Format("TCP {0}:{1} > {2}:{3}", ip.SourceAddress, tcp.SourcePort, ip.DestinationAddress, tcp.DestinationPort);

            var udp = packet.Extract<UdpPacket>();
            if (udp != null)
                return string.Format("UDP {0}:{1} > {2}:{3}", ip.SourceAddress, udp.SourcePort, ip.DestinationAddress, udp.DestinationPort);

            return string.Format("{0} {1} > {2}", ip.Protocol.ToString().ToUpperInvariant(), ip.SourceAddress, ip.DestinationAddress);
        }

        private static Packet Innermost(Packet packet)
        {
            while (packet.PayloadPacket != null)
                packet = packet.PayloadPacket;

            return packet;
        }

        private static string LayerName(Packet packet)
        {
            string name = packet.GetType().Name;
            const string SUFFIX = "Packet";
            return name.EndsWith(SUFFIX, StringComparison.Ordinal) ? name.Substring(0, name.Length - SUFFIX.Length) : name;
        }
    }
}
