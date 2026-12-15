using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Plugins.Vnc.Rfb;

namespace Tests.Connections
{
    /// <summary>
    /// VNC server accepting one connection, the script runs on another thread.
    /// Exceptions of the script, including failed assertions, are thrown by <see cref="Wait"/>.
    /// </summary>
    internal sealed class FakeRfbServer : IDisposable
    {
        private readonly TcpListener listener;

        private readonly Task task;

        internal FakeRfbServer(Action<ServerStream> script)
        {
            this.listener = new TcpListener(IPAddress.Loopback, 0);
            this.listener.Start();
            this.Port = ((IPEndPoint)this.listener.LocalEndpoint).Port;
            this.task = Task.Run(() =>
            {
                using (TcpClient connection = this.listener.AcceptTcpClient())
                using (NetworkStream stream = connection.GetStream())
                {
                    stream.ReadTimeout = 10000;
                    script(new ServerStream(stream));
                    // let the client read everything before the connection is closed
                    try
                    {
                        connection.Client.Shutdown(SocketShutdown.Send);
                    }
                    catch (SocketException)
                    {
                        // the client already closed the connection
                    }
                }
            });
        }

        internal int Port { get; private set; }

        internal RfbClient Connect()
        {
            return RfbClient.Connect("127.0.0.1", this.Port, 10000);
        }

        internal void Wait()
        {
            if (!this.task.Wait(TimeSpan.FromSeconds(20)))
                Assert.Fail("Fake VNC server didn't finish.");
        }

        public void Dispose()
        {
            this.listener.Stop();
        }
    }

    internal sealed class ServerStream
    {
        private readonly Stream stream;

        internal ServerStream(Stream stream)
        {
            this.stream = stream;
        }

        internal byte[] Read(int count)
        {
            var buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = this.stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                    throw new EndOfStreamException();

                offset += read;
            }

            return buffer;
        }

        internal void Write(params byte[] data)
        {
            this.stream.Write(data, 0, data.Length);
        }

        internal void WriteU16(int value)
        {
            this.Write((byte)(value >> 8), (byte)value);
        }

        internal void WriteU32(uint value)
        {
            this.Write((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        }

        internal void WriteString(string text)
        {
            byte[] bytes = Encoding.GetEncoding(28591).GetBytes(text);
            this.WriteU32((uint)bytes.Length);
            this.Write(bytes);
        }

        internal void WriteServerInit(int width, int height, string name)
        {
            this.WriteU16(width);
            this.WriteU16(height);
            this.Write(new byte[16]);
            this.WriteString(name);
        }

        internal void WriteRectangle(int x, int y, int width, int height, int encoding)
        {
            this.WriteU16(x);
            this.WriteU16(y);
            this.WriteU16(width);
            this.WriteU16(height);
            this.WriteU32(unchecked((uint)encoding));
        }

        /// <summary>
        /// Version 3.8 without security up to the first update request.
        /// </summary>
        internal void Handshake(int width, int height)
        {
            this.Write(Encoding.ASCII.GetBytes("RFB 003.008\n"));
            this.Read(12);
            this.Write(1, 1);
            this.Read(1);
            this.WriteU32(0);
            this.Read(1);
            this.WriteServerInit(width, height, "Test");
            this.Read(20 + 24 + 10);
        }
    }
}
