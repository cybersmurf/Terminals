using System;
using System.IO;
using System.Text;

namespace Terminals.Plugins.Vnc.Rfb
{
    /// <summary>
    /// Reads and writes RFB protocol values, all multi byte numbers are big endian (RFC 6143, section 7).
    /// Reading is done only by the receiving thread, writing is synchronized, because input events
    /// and update requests are sent from different threads.
    /// </summary>
    internal sealed class RfbStream
    {
        private readonly Stream input;

        private readonly Stream output;

        private readonly object writeLock = new object();

        private readonly byte[] number = new byte[4];

        internal RfbStream(Stream stream)
        {
            this.output = stream;
            // buffered reading avoids one system call per protocol value
            this.input = new BufferedStream(stream, 64 * 1024);
        }

        internal void ReadExactly(byte[] buffer, int offset, int count)
        {
            ReadExactly(this.input, buffer, offset, count);
        }

        internal static void ReadExactly(Stream stream, byte[] buffer, int offset, int count)
        {
            while (count > 0)
            {
                int read = stream.Read(buffer, offset, count);
                if (read <= 0)
                    throw new EndOfStreamException("The VNC server closed the connection.");

                offset += read;
                count -= read;
            }
        }

        internal byte[] ReadBytes(int count)
        {
            var buffer = new byte[count];
            this.ReadExactly(buffer, 0, count);
            return buffer;
        }

        internal void Skip(int count)
        {
            var buffer = new byte[Math.Min(count, 64 * 1024)];
            while (count > 0)
            {
                int part = Math.Min(count, buffer.Length);
                this.ReadExactly(buffer, 0, part);
                count -= part;
            }
        }

        internal byte ReadU8()
        {
            this.ReadExactly(this.number, 0, 1);
            return this.number[0];
        }

        internal ushort ReadU16()
        {
            this.ReadExactly(this.number, 0, 2);
            return (ushort)((this.number[0] << 8) | this.number[1]);
        }

        internal uint ReadU32()
        {
            this.ReadExactly(this.number, 0, 4);
            return ((uint)this.number[0] << 24) | ((uint)this.number[1] << 16) | ((uint)this.number[2] << 8) | this.number[3];
        }

        internal int ReadS32()
        {
            return unchecked((int)this.ReadU32());
        }

        /// <summary>
        /// Reads U32 length followed by Latin-1 text, used by failure reasons and cut text.
        /// Longer text than the limit is skipped and null is returned.
        /// </summary>
        internal string ReadString(int maxLength)
        {
            uint length = this.ReadU32();
            if (length > maxLength)
            {
                this.SkipLong(length);
                return null;
            }

            byte[] text = this.ReadBytes((int)length);
            return Latin1.GetString(text);
        }

        private void SkipLong(uint count)
        {
            while (count > 0)
            {
                int part = (int)Math.Min(count, int.MaxValue);
                this.Skip(part);
                count -= (uint)part;
            }
        }

        /// <summary>
        /// Characters outside of Latin-1 are replaced by question mark, not by similar letters.
        /// </summary>
        internal static Encoding Latin1 { get; } =
            Encoding.GetEncoding(28591, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);

        internal void Write(byte[] message)
        {
            lock (this.writeLock)
            {
                this.output.Write(message, 0, message.Length);
                this.output.Flush();
            }
        }

        internal static void PutU16(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value >> 8);
            buffer[offset + 1] = (byte)value;
        }

        internal static void PutU32(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }
    }
}
