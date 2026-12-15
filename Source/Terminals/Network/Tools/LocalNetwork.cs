using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Terminals.Network
{
    /// <summary>
    /// IPv4 address of a local network adapter, shown in the network interfaces list.
    /// </summary>
    internal class LocalInterface
    {
        public string Name { get; set; }

        public string Description { get; set; }

        public IPAddress Address { get; set; }

        public IPAddress SubnetMask { get; set; }

        public IPAddress BroadcastAddress { get; set; }

        public OperationalStatus Status { get; set; }

        public NetworkInterfaceType Type { get; set; }

        public bool IsLoopback { get; set; }

        public bool HasGateway { get; set; }

        public string PhysicalAddress { get; set; }

        public long Speed { get; set; }

        public int InterfaceIndex { get; set; }

        public bool IsUp
        {
            get { return this.Status == OperationalStatus.Up; }
        }
    }

    /// <summary>
    /// Row of the local TCP table: an established connection or a listening port.
    /// </summary>
    internal class LocalTcpConnection
    {
        public IPEndPoint LocalEndPoint { get; set; }

        public IPEndPoint RemoteEndPoint { get; set; }

        public TcpState State { get; set; }
    }

    /// <summary>
    /// Local adapters and TCP connections from System.Net.NetworkInformation.
    /// </summary>
    internal static class LocalNetwork
    {
        internal static List<LocalInterface> GetIPv4Interfaces()
        {
            var result = new List<LocalInterface>();
            foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                IPInterfaceProperties properties;
                try
                {
                    properties = adapter.GetIPProperties();
                }
                catch (NetworkInformationException)
                {
                    continue;
                }

                foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork)
                        result.Add(CreateInterface(adapter, properties, unicast));
                }
            }

            return result;
        }

        private static LocalInterface CreateInterface(NetworkInterface adapter, IPInterfaceProperties properties,
            UnicastIPAddressInformation unicast)
        {
            IPAddress mask = unicast.IPv4Mask;
            return new LocalInterface
            {
                Name = adapter.Name,
                Description = adapter.Description,
                Address = unicast.Address,
                SubnetMask = mask,
                BroadcastAddress = GetBroadcastAddress(unicast.Address, mask),
                Status = adapter.OperationalStatus,
                Type = adapter.NetworkInterfaceType,
                IsLoopback = adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback || IPAddress.IsLoopback(unicast.Address),
                HasGateway = properties.GatewayAddresses.Any(IsIPv4Gateway),
                PhysicalAddress = FormatPhysicalAddress(adapter),
                Speed = GetSpeed(adapter),
                InterfaceIndex = GetIPv4Index(properties)
            };
        }

        private static bool IsIPv4Gateway(GatewayIPAddressInformation gateway)
        {
            return gateway.Address.AddressFamily == AddressFamily.InterNetwork && !gateway.Address.Equals(IPAddress.Any);
        }

        private static string FormatPhysicalAddress(NetworkInterface adapter)
        {
            byte[] bytes = adapter.GetPhysicalAddress().GetAddressBytes();
            return string.Join("-", bytes.Select(b => b.ToString("X2")));
        }

        private static long GetSpeed(NetworkInterface adapter)
        {
            try
            {
                return adapter.Speed;
            }
            catch (NetworkInformationException)
            {
                return 0;
            }
        }

        private static int GetIPv4Index(IPInterfaceProperties properties)
        {
            try
            {
                IPv4InterfaceProperties ipv4 = properties.GetIPv4Properties();
                return ipv4 != null ? ipv4.Index : -1;
            }
            catch (NetworkInformationException)
            {
                return -1;
            }
        }

        internal static IPAddress GetBroadcastAddress(IPAddress address, IPAddress mask)
        {
            if (address == null || mask == null)
                return null;

            byte[] addressBytes = address.GetAddressBytes();
            byte[] maskBytes = mask.GetAddressBytes();
            if (addressBytes.Length != 4 || maskBytes.Length != 4)
                return null;

            var broadcast = new byte[4];
            for (int index = 0; index < 4; index++)
            {
                broadcast[index] = (byte)(addressBytes[index] | ~maskBytes[index]);
            }

            return new IPAddress(broadcast);
        }

        /// <summary>
        /// The address most likely used in the local network: an active adapter with a default gateway first.
        /// Null, if there is no usable adapter.
        /// </summary>
        internal static IPAddress GetPreferredAddress()
        {
            return SelectPreferredAddress(GetIPv4Interfaces());
        }

        internal static IPAddress SelectPreferredAddress(IEnumerable<LocalInterface> interfaces)
        {
            List<LocalInterface> candidates = interfaces
                .Where(i => i.IsUp && !i.IsLoopback && !IsLinkLocal(i.Address))
                .ToList();
            LocalInterface preferred = candidates.FirstOrDefault(i => i.HasGateway) ?? candidates.FirstOrDefault();
            return preferred != null ? preferred.Address : null;
        }

        private static bool IsLinkLocal(IPAddress address)
        {
            byte[] bytes = address.GetAddressBytes();
            return bytes.Length == 4 && bytes[0] == 169 && bytes[1] == 254;
        }

        internal static List<LocalTcpConnection> GetTcpConnections()
        {
            IPGlobalProperties properties = IPGlobalProperties.GetIPGlobalProperties();
            List<LocalTcpConnection> result = properties.GetActiveTcpListeners()
                .Select(CreateListener)
                .ToList();

            IEnumerable<LocalTcpConnection> connections = properties.GetActiveTcpConnections()
                .Select(c => new LocalTcpConnection
                {
                    LocalEndPoint = c.LocalEndPoint,
                    RemoteEndPoint = c.RemoteEndPoint,
                    State = c.State
                });
            result.AddRange(connections);
            return result;
        }

        private static LocalTcpConnection CreateListener(IPEndPoint listener)
        {
            IPAddress any = listener.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any;
            return new LocalTcpConnection
            {
                LocalEndPoint = listener,
                RemoteEndPoint = new IPEndPoint(any, 0),
                State = TcpState.Listen
            };
        }
    }
}
