using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Terminals.Network
{
    /// <summary>
    /// Result of one probed port.
    /// </summary>
    internal class PortScanResult
    {
        public PortScanResult(IPEndPoint remoteEndPoint, bool isOpen)
        {
            this.RemoteEndPoint = remoteEndPoint;
            this.IsOpen = isOpen;
        }

        public IPEndPoint RemoteEndPoint { get; private set; }

        public bool IsOpen { get; private set; }
    }

    /// <summary>
    /// Finds open TCP ports by connecting to them. Unlike a SYN scan it needs neither raw sockets,
    /// which Windows doesn't allow for TCP, nor administrator rights.
    /// </summary>
    internal class TcpPortScanner
    {
        internal const int DEFAULT_TIMEOUT = 1000;

        internal const int DEFAULT_PARALLEL_CONNECTIONS = 128;

        internal const int MIN_PORT = 1;

        internal const int MAX_PORT = 65535;

        public TcpPortScanner()
            : this(DEFAULT_TIMEOUT, DEFAULT_PARALLEL_CONNECTIONS)
        {
        }

        public TcpPortScanner(int timeout, int maxParallelConnections)
        {
            if (timeout <= 0)
                throw new ArgumentOutOfRangeException(nameof(timeout));
            if (maxParallelConnections <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxParallelConnections));

            this.Timeout = timeout;
            this.MaxParallelConnections = maxParallelConnections;
        }

        /// <summary>
        /// Milliseconds to wait for a connection, before the port is reported as closed.
        /// </summary>
        public int Timeout { get; private set; }

        public int MaxParallelConnections { get; private set; }

        /// <summary>
        /// Probes every port on every address. The callback receives each result on a worker thread,
        /// nothing is reported after the cancellation. Completes, when all started probes finished.
        /// </summary>
        public async Task ScanAsync(IEnumerable<IPAddress> addresses, IEnumerable<int> ports,
            Action<PortScanResult> probed, CancellationToken cancellation)
        {
            List<int> validPorts = ports.Where(IsValidPort).Distinct().ToList();
            IEnumerable<IPEndPoint> endPoints = addresses.SelectMany(a => validPorts.Select(p => new IPEndPoint(a, p)));

            using (var throttle = new SemaphoreSlim(this.MaxParallelConnections))
            {
                foreach (IPEndPoint endPoint in endPoints)
                {
                    if (!await TryEnterAsync(throttle, cancellation).ConfigureAwait(false))
                        break;

                    // runs in parallel, the throttle limits the number of open connections
                    Task probe = this.ProbeAsync(endPoint, throttle, probed, cancellation);
                }

                // all slots free means all probes finished
                for (int slot = 0; slot < this.MaxParallelConnections; slot++)
                {
                    await throttle.WaitAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task<bool> TryEnterAsync(SemaphoreSlim throttle, CancellationToken cancellation)
        {
            try
            {
                await throttle.WaitAsync(cancellation).ConfigureAwait(false);
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        private async Task ProbeAsync(IPEndPoint endPoint, SemaphoreSlim throttle, Action<PortScanResult> probed,
            CancellationToken cancellation)
        {
            try
            {
                bool isOpen = await IsOpenAsync(endPoint, this.Timeout, cancellation).ConfigureAwait(false);
                if (!cancellation.IsCancellationRequested && probed != null)
                    probed(new PortScanResult(endPoint, isOpen));
            }
            catch (Exception exception)
            {
                Logging.Info("Port scan result wasn't processed.", exception);
            }
            finally
            {
                throttle.Release();
            }
        }

        /// <summary>
        /// True, if the connection was accepted within the timeout.
        /// </summary>
        internal static async Task<bool> IsOpenAsync(IPEndPoint endPoint, int timeout, CancellationToken cancellation)
        {
            using (var client = new TcpClient(endPoint.AddressFamily))
            using (var delayCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                Task connect = client.ConnectAsync(endPoint.Address, endPoint.Port);
                Task delay = Task.Delay(timeout, delayCancellation.Token);
                Task finished = await Task.WhenAny(connect, delay).ConfigureAwait(false);
                delayCancellation.Cancel();
                if (finished != connect)
                {
                    // closing the client ends the connection attempt, its failure is expected
                    ObserveFailure(connect);
                    return false;
                }

                try
                {
                    await connect.ConfigureAwait(false);
                    return client.Connected;
                }
                catch (SocketException)
                {
                    return false;
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }
            }
        }

        private static void ObserveFailure(Task task)
        {
            task.ContinueWith(t => t.Exception, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        internal static bool IsValidPort(int port)
        {
            return MIN_PORT <= port && port <= MAX_PORT;
        }

        /// <summary>
        /// Addresses from the same network as the sample, which differ only in the last number (firstHost to lastHost).
        /// </summary>
        internal static List<IPAddress> GetAddresses(IPAddress sample, int firstHost, int lastHost)
        {
            byte[] bytes = sample.GetAddressBytes();
            if (bytes.Length != 4)
                return new List<IPAddress>();

            Order(ref firstHost, ref lastHost);
            firstHost = Math.Max(firstHost, 0);
            lastHost = Math.Min(lastHost, 255);
            var result = new List<IPAddress>();
            for (int host = firstHost; host <= lastHost; host++)
            {
                bytes[3] = (byte)host;
                result.Add(new IPAddress(bytes));
            }

            return result;
        }

        /// <summary>
        /// Parses the port range from the port scanner fields, the bounds may be swapped.
        /// </summary>
        internal static bool TryParsePorts(string from, string to, out List<int> ports)
        {
            ports = new List<int>();
            int first;
            int last;
            if (!int.TryParse(from, out first) || !int.TryParse(to, out last))
                return false;

            Order(ref first, ref last);
            if (!IsValidPort(first) || !IsValidPort(last))
                return false;

            ports = Enumerable.Range(first, last - first + 1).ToList();
            return true;
        }

        /// <summary>
        /// Parses network part "a.b.c" and host range from the port scanner fields, the hosts may be swapped.
        /// </summary>
        internal static bool TryParseAddresses(string a, string b, string c, string firstHost, string lastHost,
            out List<IPAddress> addresses)
        {
            addresses = new List<IPAddress>();
            byte[] network = new byte[3];
            string[] parts = { a, b, c };
            for (int index = 0; index < parts.Length; index++)
            {
                if (!byte.TryParse(parts[index], out network[index]))
                    return false;
            }

            byte first;
            byte last;
            if (!byte.TryParse(firstHost, out first) || !byte.TryParse(lastHost, out last))
                return false;

            var sample = new IPAddress(new byte[] { network[0], network[1], network[2], 0 });
            addresses = GetAddresses(sample, first, last);
            return true;
        }

        private static void Order(ref int first, ref int last)
        {
            if (first <= last)
                return;

            int swap = first;
            first = last;
            last = swap;
        }
    }
}
