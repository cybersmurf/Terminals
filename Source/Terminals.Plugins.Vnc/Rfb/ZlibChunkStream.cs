using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Terminals.Plugins.Vnc.Rfb
{
    /// <summary>
    /// One zlib stream for the whole connection, as ZRLE requires (RFC 6143, section 7.7.6).
    /// Compressed data of every rectangle are appended by <see cref="Append"/> and decompressed by
    /// <see cref="Decompressed"/>. The server ends each rectangle with sync flush, so the decompressed data
    /// of one rectangle never need data of the next one; asking for more fails with EndOfStreamException.
    /// The two byte zlib header at the start of the stream is checked and removed, because
    /// DeflateStream reads raw deflate data.
    /// </summary>
    internal sealed class ZlibChunkStream : Stream
    {
        private const int HEADER_LENGTH = 2;

        /// <summary>
        /// Compressed data not read yet, e.g. of empty rectangles, can't grow without limit.
        /// </summary>
        internal const long MAX_PENDING = 64L * 1024 * 1024;

        private readonly long maxPending;

        private long pending;

        private readonly Queue<byte[]> chunks = new Queue<byte[]>();

        private byte[] current;

        private int position;

        private int headerRemaining = HEADER_LENGTH;

        private readonly byte[] header = new byte[HEADER_LENGTH];

        internal ZlibChunkStream(long maxPending = MAX_PENDING)
        {
            this.maxPending = maxPending;
            this.Decompressed = new DeflateStream(this, CompressionMode.Decompress, true);
        }

        /// <summary>
        /// Stream of decompressed data.
        /// </summary>
        internal Stream Decompressed { get; private set; }

        internal void Append(byte[] chunk)
        {
            if (chunk.Length == 0)
                return;

            if (this.pending + chunk.Length > this.maxPending)
                throw new InvalidDataException("The VNC server sent too much ZRLE data, which wasn't used.");

            this.chunks.Enqueue(chunk);
            this.pending += chunk.Length;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            this.SkipHeader();
            if (!this.HasData())
                throw new EndOfStreamException("ZRLE rectangle doesn't contain enough compressed data.");

            int part = Math.Min(count, this.current.Length - this.position);
            Array.Copy(this.current, this.position, buffer, offset, part);
            this.position += part;
            this.pending -= part;
            return part;
        }

        private bool HasData()
        {
            while (this.current == null || this.position >= this.current.Length)
            {
                if (this.chunks.Count == 0)
                    return false;

                this.current = this.chunks.Dequeue();
                this.position = 0;
            }

            return true;
        }

        private void SkipHeader()
        {
            while (this.headerRemaining > 0)
            {
                if (!this.HasData())
                    throw new EndOfStreamException("ZRLE data doesn't contain zlib header.");

                this.header[HEADER_LENGTH - this.headerRemaining] = this.current[this.position++];
                this.pending--;
                this.headerRemaining--;
            }

            if (this.headerRemaining == 0)
            {
                this.headerRemaining = -1;
                ValidateHeader(this.header);
            }
        }

        /// <summary>
        /// Compression method 8 (deflate), header check sum and no preset dictionary.
        /// </summary>
        internal static void ValidateHeader(byte[] zlibHeader)
        {
            int methodAndInfo = zlibHeader[0];
            int flags = zlibHeader[1];
            bool deflate = (methodAndInfo & 0x0F) == 8 && (methodAndInfo >> 4) <= 7;
            bool checkSum = ((methodAndInfo << 8) | flags) % 31 == 0;
            bool dictionary = (flags & 0x20) != 0;
            if (!deflate || !checkSum || dictionary)
                throw new InvalidDataException("ZRLE data aren't zlib stream.");
        }

        public override bool CanRead { get { return true; } }

        public override bool CanSeek { get { return false; } }

        public override bool CanWrite { get { return false; } }

        public override long Length { get { throw new NotSupportedException(); } }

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

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                this.Decompressed.Dispose();

            base.Dispose(disposing);
        }
    }
}
