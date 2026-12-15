using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Terminals.Plugins.Vnc.Rfb
{
    /// <summary>
    /// Client side of the Remote Framebuffer protocol, RFC 6143. Supports protocol versions 3.3, 3.7 and 3.8,
    /// security types None and VNC authentication, encodings Raw, CopyRect, Hextile, ZRLE
    /// and DesktopSize pseudo encoding. Handshake runs on the calling thread, server messages are received
    /// by a background thread started by <see cref="Start"/>, all events are raised from that thread.
    /// </summary>
    internal sealed class RfbClient : IDisposable
    {
        internal const int ENCODING_RAW = 0;
        internal const int ENCODING_COPYRECT = 1;
        internal const int ENCODING_HEXTILE = 5;
        internal const int ENCODING_ZRLE = 16;
        internal const int ENCODING_DESKTOP_SIZE = -223;

        internal const byte SECURITY_INVALID = 0;
        internal const byte SECURITY_NONE = 1;
        internal const byte SECURITY_VNC = 2;

        private const int VERSION_LENGTH = 12;
        private const int MAX_TEXT_LENGTH = 1024 * 1024;

        private static readonly int[] ENCODINGS = { ENCODING_ZRLE, ENCODING_HEXTILE, ENCODING_COPYRECT, ENCODING_RAW, ENCODING_DESKTOP_SIZE };

        private readonly TcpClient tcp;

        private readonly Stream stream;

        private readonly RfbStream rfb;

        private readonly ZlibChunkStream zlib = new ZlibChunkStream();

        private Thread receiver;

        private volatile bool disposed;

        private bool fullUpdateRequired;

        internal RfbClient(Stream stream)
            : this(stream, null)
        {
        }

        private RfbClient(Stream stream, TcpClient tcp)
        {
            this.stream = stream;
            this.tcp = tcp;
            this.rfb = new RfbStream(stream);
        }

        /// <summary>
        /// Minor version of the protocol used for this connection: 3, 7 or 8.
        /// </summary>
        internal int MinorVersion { get; private set; }

        internal string DesktopName { get; private set; }

        internal Framebuffer Framebuffer { get; private set; }

        /// <summary>
        /// Area of the framebuffer changed by one update message.
        /// </summary>
        internal event Action<Rectangle> FramebufferUpdated;

        internal event Action<Size> DesktopResized;

        internal event Action<string> ClipboardReceived;

        internal event Action Bell;

        /// <summary>
        /// Connection was lost or the server sent invalid data. Not raised after <see cref="Dispose"/>.
        /// </summary>
        internal event Action<Exception> Disconnected;

        internal static RfbClient Connect(string host, int port, int timeoutMilliseconds)
        {
            var tcp = new TcpClient();
            try
            {
                if (!tcp.ConnectAsync(host, port).Wait(timeoutMilliseconds))
                    throw new TimeoutException(string.Format("VNC server {0}:{1} didn't respond.", host, port));

                tcp.NoDelay = true;
                tcp.ReceiveTimeout = timeoutMilliseconds;
                tcp.SendTimeout = timeoutMilliseconds;
                return new RfbClient(tcp.GetStream(), tcp);
            }
            catch (AggregateException exception)
            {
                tcp.Dispose();
                throw exception.InnerException ?? exception;
            }
            catch
            {
                tcp.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Reads the protocol version sent by the server first. Returns false, if the service on the port isn't VNC server.
        /// </summary>
        internal static bool IsRfbServer(string host, int port, int timeoutMilliseconds)
        {
            try
            {
                using (RfbClient client = Connect(host, port, timeoutMilliseconds))
                {
                    client.ReadServerVersion();
                    return true;
                }
            }
            catch (Exception exception) when (exception is IOException || exception is SocketException ||
                                              exception is TimeoutException || exception is RfbException)
            {
                return false;
            }
        }

        /// <summary>
        /// Protocol version, security and initialization (RFC 6143, sections 7.1 and 7.3).
        /// The password is asked only when the server requires VNC authentication.
        /// </summary>
        internal void Handshake(Func<string> getPassword)
        {
            this.MinorVersion = SelectMinorVersion(this.ReadServerVersion());
            this.rfb.Write(Encoding.ASCII.GetBytes(string.Format("RFB 003.00{0}\n", this.MinorVersion)));

            byte security = this.NegotiateSecurity();
            if (security == SECURITY_VNC)
                this.AuthenticateByPassword(getPassword());

            if (security == SECURITY_VNC || this.MinorVersion == 8)
                this.ReadSecurityResult();

            this.rfb.Write(new byte[] { 1 }); // ClientInit, shared desktop
            this.ReadServerInit();
            this.rfb.Write(CreateSetPixelFormat());
            this.rfb.Write(CreateSetEncodings(ENCODINGS));
            this.RequestUpdate(false);
        }

        /// <summary>
        /// RFC 6143, section 7.1.1: only 3.3, 3.7 and 3.8 are published, other versions are handled as 3.3.
        /// Apple Remote Desktop reports 3.889 and uses the handshake of 3.8.
        /// </summary>
        internal static int SelectMinorVersion(int serverMinor)
        {
            if (serverMinor == 8 || serverMinor == 889)
                return 8;

            return serverMinor == 7 ? 7 : 3;
        }

        private int ReadServerVersion()
        {
            byte[] version = this.rfb.ReadBytes(VERSION_LENGTH);
            return ParseVersion(version);
        }

        internal static int ParseVersion(byte[] version)
        {
            string text = Encoding.ASCII.GetString(version);
            int major = 0;
            int minor = 0;
            bool valid = text.StartsWith("RFB ") && text[7] == '.' && text[11] == '\n' &&
                         int.TryParse(text.Substring(4, 3), out major) && int.TryParse(text.Substring(8, 3), out minor);
            if (!valid)
                throw new RfbException("The service isn't VNC server.");

            if (major != 3)
                throw new RfbException(string.Format("Not supported VNC protocol version {0}.{1}.", major, minor));

            return minor;
        }

        private byte NegotiateSecurity()
        {
            if (this.MinorVersion == 3)
            {
                uint type = this.rfb.ReadU32();
                if (type == SECURITY_INVALID)
                    throw new RfbException(this.ReadFailureReason("The VNC server refused the connection."));

                if (type != SECURITY_NONE && type != SECURITY_VNC)
                    throw new RfbException(string.Format("Not supported VNC security type {0}.", type));

                return (byte)type;
            }

            int count = this.rfb.ReadU8();
            if (count == 0)
                throw new RfbException(this.ReadFailureReason("The VNC server refused the connection."));

            byte[] types = this.rfb.ReadBytes(count);
            byte selected = SelectSecurity(types);
            this.rfb.Write(new[] { selected });
            return selected;
        }

        /// <summary>
        /// None is preferred, because it means the server doesn't require password.
        /// </summary>
        internal static byte SelectSecurity(byte[] offered)
        {
            if (offered.Contains(SECURITY_NONE))
                return SECURITY_NONE;

            if (offered.Contains(SECURITY_VNC))
                return SECURITY_VNC;

            string types = string.Join(", ", offered.Select(type => type.ToString()));
            throw new RfbException("The VNC server offers only not supported security types: " + types +
                                   ". Allow VNC password authentication on the server.");
        }

        private void AuthenticateByPassword(string password)
        {
            byte[] challenge = this.rfb.ReadBytes(VncAuthentication.CHALLENGE_LENGTH);
            if (string.IsNullOrEmpty(password))
                throw new RfbException("The VNC server requires password.");

            byte[] response;
            try
            {
                response = VncAuthentication.Encrypt(challenge, password);
            }
            catch (CryptographicException exception)
            {
                throw new RfbException("The password can't be used for VNC authentication.", exception);
            }

            this.rfb.Write(response);
        }

        private void ReadSecurityResult()
        {
            uint result = this.rfb.ReadU32();
            if (result == 0)
                return;

            string reason = "VNC authentication failed.";
            if (this.MinorVersion == 8)
                reason = this.ReadFailureReason(reason);

            throw new RfbAuthenticationException(reason);
        }

        private string ReadFailureReason(string defaultReason)
        {
            string reason = this.rfb.ReadString(MAX_TEXT_LENGTH);
            return string.IsNullOrWhiteSpace(reason) ? defaultReason : reason;
        }

        private void ReadServerInit()
        {
            int width = this.rfb.ReadU16();
            int height = this.rfb.ReadU16();
            this.rfb.Skip(16); // server pixel format, the client asks for its own
            this.DesktopName = this.rfb.ReadString(MAX_TEXT_LENGTH) ?? string.Empty;
            this.Framebuffer = new Framebuffer(width, height);
        }

        /// <summary>
        /// 32 bits per pixel, depth 24, little endian, true colour, maximum 255, shifts red 16, green 8 and blue 0.
        /// </summary>
        internal static byte[] CreateSetPixelFormat()
        {
            var message = new byte[20];
            message[0] = 0;
            message[4] = 32;
            message[5] = 24;
            message[6] = 0;
            message[7] = 1;
            RfbStream.PutU16(message, 8, 255);
            RfbStream.PutU16(message, 10, 255);
            RfbStream.PutU16(message, 12, 255);
            message[14] = 16;
            message[15] = 8;
            message[16] = 0;
            return message;
        }

        internal static byte[] CreateSetEncodings(int[] encodings)
        {
            var message = new byte[4 + encodings.Length * 4];
            message[0] = 2;
            RfbStream.PutU16(message, 2, encodings.Length);
            for (int index = 0; index < encodings.Length; index++)
                RfbStream.PutU32(message, 4 + index * 4, unchecked((uint)encodings[index]));

            return message;
        }

        internal void Start()
        {
            if (this.tcp != null)
                this.tcp.ReceiveTimeout = 0;

            this.receiver = new Thread(this.Receive)
            {
                IsBackground = true,
                Name = "VNC receiver"
            };
            this.receiver.Start();
        }

        private void Receive()
        {
            try
            {
                while (!this.disposed)
                    this.ProcessMessage();
            }
            catch (Exception exception)
            {
                if (!this.disposed)
                    this.Disconnected?.Invoke(exception);
            }
        }

        /// <summary>
        /// Reads and processes one server message (RFC 6143, section 7.6).
        /// </summary>
        internal void ProcessMessage()
        {
            int type = this.rfb.ReadU8();
            switch (type)
            {
                case 0:
                    this.ReadFramebufferUpdate();
                    break;
                case 1:
                    this.rfb.Skip(3);
                    int colors = this.rfb.ReadU16();
                    this.rfb.Skip(colors * 6);
                    break;
                case 2:
                    this.Bell?.Invoke();
                    break;
                case 3:
                    this.rfb.Skip(3);
                    string text = this.rfb.ReadString(MAX_TEXT_LENGTH);
                    if (text != null)
                        this.ClipboardReceived?.Invoke(ToWindowsLines(text));
                    break;
                default:
                    throw new RfbException(string.Format("Unknown VNC server message {0}.", type));
            }
        }

        private void ReadFramebufferUpdate()
        {
            this.rfb.Skip(1);
            int rectangles = this.rfb.ReadU16();
            Rectangle changed = Rectangle.Empty;
            for (int index = 0; index < rectangles; index++)
            {
                var target = new Rectangle(this.rfb.ReadU16(), this.rfb.ReadU16(), this.rfb.ReadU16(), this.rfb.ReadU16());
                int encoding = this.rfb.ReadS32();
                if (encoding == ENCODING_DESKTOP_SIZE)
                {
                    this.ResizeDesktop(target.Size);
                    changed = this.Framebuffer.Bounds;
                    continue;
                }

                this.DecodeRectangle(target, encoding);
                changed = changed.IsEmpty ? target : Rectangle.Union(changed, target);
            }

            if (!changed.IsEmpty)
                this.FramebufferUpdated?.Invoke(changed);

            bool incremental = !this.fullUpdateRequired;
            this.fullUpdateRequired = false;
            this.RequestUpdate(incremental);
        }

        private void ResizeDesktop(Size size)
        {
            this.Framebuffer.Resize(size.Width, size.Height);
            this.fullUpdateRequired = true;
            this.DesktopResized?.Invoke(size);
        }

        private void DecodeRectangle(Rectangle target, int encoding)
        {
            if (!this.Framebuffer.Contains(target))
                throw new RfbException("The VNC server sent rectangle outside of the desktop.");

            switch (encoding)
            {
                case ENCODING_RAW:
                    Decoders.DecodeRaw(this.rfb, this.Framebuffer, target);
                    break;
                case ENCODING_COPYRECT:
                    Decoders.DecodeCopyRect(this.rfb, this.Framebuffer, target);
                    break;
                case ENCODING_HEXTILE:
                    Decoders.DecodeHextile(this.rfb, this.Framebuffer, target);
                    break;
                case ENCODING_ZRLE:
                    Decoders.DecodeZrle(this.rfb, this.zlib, this.Framebuffer, target);
                    break;
                default:
                    throw new RfbException(string.Format("The VNC server sent not requested encoding {0}.", encoding));
            }
        }

        internal void RequestUpdate(bool incremental)
        {
            var message = new byte[10];
            message[0] = 3;
            message[1] = (byte)(incremental ? 1 : 0);
            Framebuffer framebuffer = this.Framebuffer;
            RfbStream.PutU16(message, 6, framebuffer.Width);
            RfbStream.PutU16(message, 8, framebuffer.Height);
            this.rfb.Write(message);
        }

        /// <summary>
        /// Key is X Window System keysym.
        /// </summary>
        internal void SendKey(uint keysym, bool down)
        {
            var message = new byte[8];
            message[0] = 4;
            message[1] = (byte)(down ? 1 : 0);
            RfbStream.PutU32(message, 4, keysym);
            this.rfb.Write(message);
        }

        /// <summary>
        /// Buttons 1 left, 2 middle, 4 right, 8 wheel up, 16 wheel down.
        /// </summary>
        internal void SendPointer(int buttons, int x, int y)
        {
            Framebuffer framebuffer = this.Framebuffer;
            var message = new byte[6];
            message[0] = 5;
            message[1] = (byte)buttons;
            RfbStream.PutU16(message, 2, Math.Max(0, Math.Min(x, framebuffer.Width - 1)));
            RfbStream.PutU16(message, 4, Math.Max(0, Math.Min(y, framebuffer.Height - 1)));
            this.rfb.Write(message);
        }

        /// <summary>
        /// The protocol transfers Latin-1 text with line feeds, other characters are replaced by question mark.
        /// </summary>
        internal void SendClipboard(string text)
        {
            byte[] content = RfbStream.Latin1.GetBytes((text ?? string.Empty).Replace("\r\n", "\n"));
            var message = new byte[8 + content.Length];
            message[0] = 6;
            RfbStream.PutU32(message, 4, (uint)content.Length);
            Array.Copy(content, 0, message, 8, content.Length);
            this.rfb.Write(message);
        }

        private static string ToWindowsLines(string text)
        {
            return text.Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        public void Dispose()
        {
            if (this.disposed)
                return;

            this.disposed = true;
            this.stream.Dispose();
            this.tcp?.Dispose();
            this.zlib.Dispose();
        }
    }

    internal class RfbException : Exception
    {
        internal RfbException(string message)
            : base(message)
        {
        }

        internal RfbException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    internal sealed class RfbAuthenticationException : RfbException
    {
        internal RfbAuthenticationException(string message)
            : base(message)
        {
        }
    }
}
