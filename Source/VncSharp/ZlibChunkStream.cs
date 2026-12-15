using System;
using System.IO;
using System.IO.Compression;

namespace VncSharp
{
    /// <summary>
    /// Decompresses one zlib stream (RFC 1950), which arrives in chunks. ZRLE sends the data of each rectangle
    /// as a chunk ending with a sync flush and keeps the same stream for the whole connection, so later chunks
    /// refer to data of the earlier ones and one inflater has to read all of them.
    /// </summary>
    internal sealed class ZlibChunkStream : Stream
    {
        private const int ZLIB_HEADER_SIZE = 2;

        private readonly CompressedInput input = new CompressedInput();

        private readonly DeflateStream inflater;

        private readonly byte[] header = new byte[ZLIB_HEADER_SIZE];

        private int headerLength;

        private readonly byte[] buffer = new byte[64 * 1024];

        private int position;

        private int length;

        public ZlibChunkStream()
        {
            // the zlib header is checked here, the inflater reads the raw deflate data behind it
            this.inflater = new DeflateStream(this.input, CompressionMode.Decompress, true);
        }

        /// <summary>
        /// Adds next chunk of the compressed stream.
        /// </summary>
        public void AppendCompressed(byte[] data, int offset, int count)
        {
            while (this.headerLength < ZLIB_HEADER_SIZE && count > 0)
            {
                this.header[this.headerLength++] = data[offset++];
                count--;
                if (this.headerLength == ZLIB_HEADER_SIZE)
                    ValidateHeader(this.header);
            }

            this.input.Append(data, offset, count);
        }

        private static void ValidateHeader(byte[] header)
        {
            int compressionMethod = header[0] & 0x0F;
            bool presetDictionary = (header[1] & 0x20) != 0;
            bool checksumValid = ((header[0] << 8) | header[1]) % 31 == 0;
            if (compressionMethod != 8 || presetDictionary || !checksumValid)
                throw new InvalidDataException("ZRLE decoder: The data isn't a zlib stream.");
        }

        public override int Read(byte[] target, int offset, int count)
        {
            if (count == 0)
                return 0;

            if (this.position == this.length && !this.Fill())
                return 0;

            int copied = Math.Min(count, this.length - this.position);
            Buffer.BlockCopy(this.buffer, this.position, target, offset, copied);
            this.position += copied;
            return copied;
        }

        public override int ReadByte()
        {
            if (this.position == this.length && !this.Fill())
                return -1;

            return this.buffer[this.position++];
        }

        /// <summary>
        /// Decompresses as much as the received chunks allow. The inflater asks for more input
        /// only when it can't produce anything, so it never waits for data of the next chunk.
        /// </summary>
        private bool Fill()
        {
            this.position = 0;
            this.length = this.headerLength == ZLIB_HEADER_SIZE ? this.inflater.Read(this.buffer, 0, this.buffer.Length) : 0;
            return this.length > 0;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                this.inflater.Dispose();

            base.Dispose(disposing);
        }

        public override bool CanRead
        {
            get { return true; }
        }

        public override bool CanSeek
        {
            get { return false; }
        }

        public override bool CanWrite
        {
            get { return false; }
        }

        public override long Length
        {
            get { throw new NotSupportedException(); }
        }

        public override long Position
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] source, int offset, int count)
        {
            throw new NotSupportedException();
        }

        /// <summary>
        /// Received compressed data, which the inflater didn't read yet.
        /// </summary>
        private sealed class CompressedInput : Stream
        {
            private byte[] data = new byte[0];

            private int position;

            private int length;

            public void Append(byte[] source, int offset, int count)
            {
                int remaining = this.length - this.position;
                if (remaining + count > this.data.Length)
                {
                    var larger = new byte[Math.Max(remaining + count, this.data.Length * 2)];
                    Buffer.BlockCopy(this.data, this.position, larger, 0, remaining);
                    this.data = larger;
                }
                else if (this.position > 0)
                {
                    Buffer.BlockCopy(this.data, this.position, this.data, 0, remaining);
                }

                Buffer.BlockCopy(source, offset, this.data, remaining, count);
                this.position = 0;
                this.length = remaining + count;
            }

            public override int Read(byte[] target, int offset, int count)
            {
                int copied = Math.Min(count, this.length - this.position);
                Buffer.BlockCopy(this.data, this.position, target, offset, copied);
                this.position += copied;
                return copied;
            }

            public override bool CanRead
            {
                get { return true; }
            }

            public override bool CanSeek
            {
                get { return false; }
            }

            public override bool CanWrite
            {
                get { return false; }
            }

            public override long Length
            {
                get { throw new NotSupportedException(); }
            }

            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] source, int offset, int count)
            {
                throw new NotSupportedException();
            }
        }
    }
}
