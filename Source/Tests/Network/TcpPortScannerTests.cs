using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Network;

namespace Tests.Network
{
    [TestClass]
    public class TcpPortScannerTests
    {
        private const int TIMEOUT = 1000;

        private TcpListener listener;

        private int openPort;

        [TestInitialize]
        public void StartListener()
        {
            this.listener = new TcpListener(IPAddress.Loopback, 0);
            this.listener.Start();
            this.openPort = ((IPEndPoint)this.listener.LocalEndpoint).Port;
        }

        [TestCleanup]
        public void StopListener()
        {
            this.listener.Stop();
        }

        [TestMethod]
        public void ListeningPort_IsOpen_ReturnsTrue()
        {
            var endPoint = new IPEndPoint(IPAddress.Loopback, this.openPort);
            bool isOpen = TcpPortScanner.IsOpenAsync(endPoint, TIMEOUT, CancellationToken.None).Result;
            Assert.IsTrue(isOpen);
        }

        [TestMethod]
        public void ClosedPort_IsOpen_ReturnsFalse()
        {
            var endPoint = new IPEndPoint(IPAddress.Loopback, GetClosedPort());
            bool isOpen = TcpPortScanner.IsOpenAsync(endPoint, TIMEOUT, CancellationToken.None).Result;
            Assert.IsFalse(isOpen);
        }

        [TestMethod]
        public void UnreachableHost_IsOpen_ReturnsFalseAfterTimeout()
        {
            // TEST-NET-1 (RFC 5737) is not routed, the connection never completes
            var endPoint = new IPEndPoint(IPAddress.Parse("192.0.2.1"), 3389);
            Stopwatch watch = Stopwatch.StartNew();
            bool isOpen = TcpPortScanner.IsOpenAsync(endPoint, 300, CancellationToken.None).Result;
            watch.Stop();
            Assert.IsFalse(isOpen);
            Assert.IsTrue(watch.ElapsedMilliseconds < 5000, "The probe has to end after the timeout.");
        }

        [TestMethod]
        public void OpenAndClosedPort_Scan_ReportsEveryProbe()
        {
            int closedPort = GetClosedPort();
            List<PortScanResult> results = Scan(new TcpPortScanner(TIMEOUT, 4), new[] { this.openPort, closedPort });

            Assert.AreEqual(2, results.Count, "Every probed port has to be reported.");
            PortScanResult open = results.Single(r => r.RemoteEndPoint.Port == this.openPort);
            PortScanResult closed = results.Single(r => r.RemoteEndPoint.Port == closedPort);
            Assert.IsTrue(open.IsOpen);
            Assert.IsFalse(closed.IsOpen);
            Assert.AreEqual(IPAddress.Loopback, open.RemoteEndPoint.Address);
        }

        [TestMethod]
        public void InvalidAndDuplicatePorts_Scan_ProbesValidPortsOnce()
        {
            List<PortScanResult> results = Scan(new TcpPortScanner(TIMEOUT, 2),
                new[] { 0, this.openPort, this.openPort, 70000, -1 });

            Assert.AreEqual(1, results.Count);
            Assert.IsTrue(results[0].IsOpen);
        }

        [TestMethod]
        public void MorePortsThanConnections_Scan_ReportsAll()
        {
            int[] ports = Enumerable.Repeat(this.openPort, 1)
                .Concat(Enumerable.Range(0, 5).Select(i => GetClosedPort()))
                .Distinct()
                .ToArray();
            List<PortScanResult> results = Scan(new TcpPortScanner(TIMEOUT, 2), ports);

            Assert.AreEqual(ports.Length, results.Count);
            Assert.AreEqual(1, results.Count(r => r.IsOpen));
        }

        [TestMethod]
        public void CancelledScan_Scan_ReportsNothing()
        {
            var results = new ConcurrentBag<PortScanResult>();
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Task scan = new TcpPortScanner(TIMEOUT, 2).ScanAsync(new[] { IPAddress.Loopback },
                    new[] { this.openPort }, results.Add, cancellation.Token);
                Assert.IsTrue(scan.Wait(5000), "Cancelled scan has to finish.");
            }

            Assert.AreEqual(0, results.Count);
        }

        [TestMethod]
        public void ScanCancelledWhileRunning_Scan_Finishes()
        {
            var results = new ConcurrentBag<PortScanResult>();
            // probes may also fail fast without a route, only the end of the scan matters
            IPAddress unreachable = IPAddress.Parse("192.0.2.1");
            using (var cancellation = new CancellationTokenSource())
            {
                Task scan = new TcpPortScanner(10000, 4).ScanAsync(new[] { unreachable },
                    Enumerable.Range(1, 50), results.Add, cancellation.Token);
                cancellation.CancelAfter(200);
                Assert.IsTrue(scan.Wait(5000), "Cancellation has to end waiting for the connections.");
            }
        }

        [TestMethod]
        public void FailingCallback_Scan_Finishes()
        {
            Task scan = new TcpPortScanner(TIMEOUT, 2).ScanAsync(new[] { IPAddress.Loopback },
                new[] { this.openPort }, r => { throw new InvalidOperationException("Test"); }, CancellationToken.None);
            Assert.IsTrue(scan.Wait(5000));
        }

        [TestMethod]
        public void InvalidArguments_Constructor_Throws()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TcpPortScanner(0, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TcpPortScanner(1, 0));
        }

        [TestMethod]
        public void HostRange_GetAddresses_ReplacesLastNumber()
        {
            List<IPAddress> addresses = TcpPortScanner.GetAddresses(IPAddress.Parse("192.168.10.77"), 1, 254);
            Assert.AreEqual(254, addresses.Count);
            Assert.AreEqual(IPAddress.Parse("192.168.10.1"), addresses.First());
            Assert.AreEqual(IPAddress.Parse("192.168.10.254"), addresses.Last());
        }

        [TestMethod]
        public void SwappedAndOutOfRangeHosts_GetAddresses_ReturnsOrderedValidRange()
        {
            List<IPAddress> addresses = TcpPortScanner.GetAddresses(IPAddress.Parse("10.0.0.1"), 300, 250);
            CollectionAssert.AreEqual(Enumerable.Range(250, 6).Select(h => IPAddress.Parse("10.0.0." + h)).ToList(), addresses);
        }

        [TestMethod]
        public void IPv6Sample_GetAddresses_ReturnsEmpty()
        {
            Assert.AreEqual(0, TcpPortScanner.GetAddresses(IPAddress.IPv6Loopback, 1, 10).Count);
        }

        [TestMethod]
        public void SwappedPorts_TryParsePorts_ReturnsRange()
        {
            List<int> ports;
            Assert.IsTrue(TcpPortScanner.TryParsePorts("25", "21", out ports));
            CollectionAssert.AreEqual(new[] { 21, 22, 23, 24, 25 }, ports);
        }

        [TestMethod]
        public void InvalidPorts_TryParsePorts_ReturnsFalse()
        {
            List<int> ports;
            Assert.IsFalse(TcpPortScanner.TryParsePorts("0", "10", out ports));
            Assert.IsFalse(TcpPortScanner.TryParsePorts("1", "65536", out ports));
            Assert.IsFalse(TcpPortScanner.TryParsePorts("a", "10", out ports));
            Assert.AreEqual(0, ports.Count);
        }

        [TestMethod]
        public void ValidFields_TryParseAddresses_ReturnsHostRange()
        {
            List<IPAddress> addresses;
            Assert.IsTrue(TcpPortScanner.TryParseAddresses("192", "168", "1", "20", "10", out addresses));
            Assert.AreEqual(11, addresses.Count);
            Assert.AreEqual(IPAddress.Parse("192.168.1.10"), addresses.First());
            Assert.AreEqual(IPAddress.Parse("192.168.1.20"), addresses.Last());
        }

        [TestMethod]
        public void InvalidFields_TryParseAddresses_ReturnsFalse()
        {
            List<IPAddress> addresses;
            Assert.IsFalse(TcpPortScanner.TryParseAddresses("192", "168", "256", "1", "2", out addresses));
            Assert.IsFalse(TcpPortScanner.TryParseAddresses("192", "168", "1", "1", "x", out addresses));
            Assert.AreEqual(0, addresses.Count);
        }

        [TestMethod]
        public void ClassCNetwork_GetBroadcastAddress_SetsHostBits()
        {
            IPAddress broadcast = LocalNetwork.GetBroadcastAddress(IPAddress.Parse("192.168.1.10"), IPAddress.Parse("255.255.255.0"));
            Assert.AreEqual(IPAddress.Parse("192.168.1.255"), broadcast);
            Assert.IsNull(LocalNetwork.GetBroadcastAddress(IPAddress.IPv6Loopback, IPAddress.Parse("255.255.255.0")));
        }

        [TestMethod]
        public void Interfaces_SelectPreferredAddress_PrefersActiveAdapterWithGateway()
        {
            var interfaces = new[]
            {
                CreateInterface("127.0.0.1", OperationalStatus.Up, true, false),
                CreateInterface("169.254.10.10", OperationalStatus.Up, false, true),
                CreateInterface("10.0.0.5", OperationalStatus.Down, false, true),
                CreateInterface("172.16.0.5", OperationalStatus.Up, false, false),
                CreateInterface("192.168.1.5", OperationalStatus.Up, false, true)
            };

            Assert.AreEqual(IPAddress.Parse("192.168.1.5"), LocalNetwork.SelectPreferredAddress(interfaces));
            Assert.AreEqual(IPAddress.Parse("172.16.0.5"), LocalNetwork.SelectPreferredAddress(interfaces.Take(4)));
            Assert.IsNull(LocalNetwork.SelectPreferredAddress(interfaces.Take(3)));
        }

        [TestMethod]
        public void LocalComputer_GetIPv4Interfaces_ContainsLoopback()
        {
            List<LocalInterface> interfaces = LocalNetwork.GetIPv4Interfaces();
            Assert.IsTrue(interfaces.Any(i => i.IsLoopback && IPAddress.Loopback.Equals(i.Address)));
            Assert.IsTrue(interfaces.All(i => i.Address.AddressFamily == AddressFamily.InterNetwork));
        }

        [TestMethod]
        public void Listener_GetTcpConnections_ContainsListeningPort()
        {
            List<LocalTcpConnection> connections = LocalNetwork.GetTcpConnections();
            Assert.IsTrue(connections.Any(c => c.State == TcpState.Listen && c.LocalEndPoint.Port == this.openPort));
        }

        private static LocalInterface CreateInterface(string address, OperationalStatus status, bool loopback, bool gateway)
        {
            return new LocalInterface
            {
                Address = IPAddress.Parse(address),
                Status = status,
                IsLoopback = loopback,
                HasGateway = gateway
            };
        }

        private static List<PortScanResult> Scan(TcpPortScanner scanner, IEnumerable<int> ports)
        {
            var results = new ConcurrentBag<PortScanResult>();
            Task scan = scanner.ScanAsync(new[] { IPAddress.Loopback }, ports, results.Add, CancellationToken.None);
            Assert.IsTrue(scan.Wait(30000), "Scan has to finish.");
            return results.ToList();
        }

        private static int GetClosedPort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }
    }
}
