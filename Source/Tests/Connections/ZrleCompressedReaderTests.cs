using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using VncSharp;

namespace Tests.Connections
{
    /// <summary>
    /// ZRLE keeps one zlib stream for the whole connection, each rectangle ends with a sync flush.
    /// The chunks were compressed by zlib (compression level 9, Z_SYNC_FLUSH after each chunk);
    /// the second chunk refers to data of the first one.
    /// </summary>
    [TestClass]
    public class ZrleCompressedReaderTests
    {
        private const string FIRST_CHUNK = "eNrs02c3F2AAhvF/aShaSNLQRMksWopSKiVS0UBCC6FdGkbIShnJjNJORhpSJBqKUpFCg/aiJU3l3G/u132A5yP8znUuSfvO3XsPHKo7ysjUfI6tk8uqjd6BO6MTDhzLzLl07VZFzbO3n77/bSur0GvAEJ2R4yfPmL1g8XLPDdsCwqLi9x/NOJt3pbS8uu7Nx6bmNjJyPfupaxuMmzTdar7DMvd1W/xDI+NSjqSfuVh08+7D2tcN3/5IdeympKKqOcLQxGzWvEVLV67d7Be8Ozb58MnTFwpv3Hnw5OWHxt+tO3Tt0XfwsOFjJky1tLFf4rbGyzdoV0zSwbTs3MvFZZWPX7z/8lMi3UWxzyANvdHGU2bOtXV2Xb3JZ0f4nsTU41k5Bddv33/0/N3nH//adVIgbKHjCk/CzuVfLSVMXrm/OmEe67f6E1Zyr6qWMDUtfUPCtodExBL29FV9I2FjJ06zJGzvvkNphH391UqaMAtrO2fCTpw6X0AYahCGGoShBmGoQRhqEIYahKEGYahBGGoQhhqEoQZhqEEYahCGGoShBmGoQRhqEIYahKEGYahBGGoQhhqEoQZhqEEYahCGGoShBmGoQRhqEIYahKEGYahBGGoQhhoS8Y/4R/wj/hH/iH/EP+If8Y/4R/wj/hH/iH/EP+Kf//ynBQAA//8=";

        private const string SECOND_CHUNK = "Gk3jo2l8tI4YrSNG889o/hnNP6P5ZzT/jOaf0fxDWf5hYGRiZmFlY+fg5OLm4eXjFxAUEhYRFROXkJSSlpGVk1dQVFJWUVVT19DU0tbR1dM3MDQyNjE1M7ewtLK2sbWzd3B0cnZxdXP38PTy9vH18w8IDAoOCQ0Lj4iMio6JjYtPSExKTklNS8/IzMrOyc3LLygsKi4pLSuvqKyqrqmtq29obGpuaW1r7+js6u7p7eufMHHS5ClTp02fMXPW7Dlz581fsHDR4iVLly1fsXLV6jVr163fsHHT5i1bt23fsXPX7j179+0/cPDQ4SNHjx0/cfLU6TNnz52/cPHS5StXr12/cfPW7Tt3791/8PDR4ydPnz1/8fLV6zdv373/8PHT5y9fv33/8fPX7z9///0f9f+o/0ey/wEAAAD//w==";

        private static readonly byte[] firstData = Enumerable.Range(0, 5000)
            .Select(i => (byte)((i * 7 + i / 13) % 256))
            .ToArray();

        private static readonly byte[] secondData = firstData.Skip(100).Take(2900)
            .Concat(Enumerable.Repeat(Enumerable.Range(0, 256).Select(i => (byte)i), 4).SelectMany(b => b))
            .ToArray();

        [TestMethod]
        public void TwoRectangles_DecodeStream_ReadsDecompressedData()
        {
            var reader = new RfbProtocol.ZRLECompressedReader(CreateConnection(FIRST_CHUNK, SECOND_CHUNK));

            reader.DecodeStream();
            CollectionAssert.AreEqual(firstData, reader.ReadBytes(firstData.Length));

            reader.DecodeStream();
            Assert.AreEqual(secondData[0], reader.ReadByte(), "Single byte reads subencoding and palette indexes.");
            CollectionAssert.AreEqual(secondData.Skip(1).Take(3).ToArray(), reader.ReadBytes(3), "Three bytes read CPIXEL.");
            ushort expected = BitConverter.ToUInt16(secondData, 4);
            Assert.AreEqual(expected, reader.ReadUInt16(), "Other BinaryReader methods read decompressed data too.");
            CollectionAssert.AreEqual(secondData.Skip(6).ToArray(), reader.ReadBytes(secondData.Length - 6));
        }

        [TestMethod]
        public void SlowConnection_DecodeStream_ReadsWholeChunk()
        {
            var connection = new OneByteStream(CreateConnection(FIRST_CHUNK));
            var reader = new RfbProtocol.ZRLECompressedReader(connection);

            reader.DecodeStream();

            CollectionAssert.AreEqual(firstData, reader.ReadBytes(firstData.Length));
        }

        [TestMethod]
        public void MoreThanRectangleData_Read_ThrowsEndOfStream()
        {
            var reader = new RfbProtocol.ZRLECompressedReader(CreateConnection(FIRST_CHUNK));
            reader.DecodeStream();
            reader.ReadBytes(firstData.Length);

            Assert.ThrowsExactly<EndOfStreamException>(() => reader.ReadByte());
        }

        [TestMethod]
        public void TruncatedChunk_DecodeStream_ThrowsEndOfStream()
        {
            byte[] chunk = Convert.FromBase64String(FIRST_CHUNK);
            var connection = new MemoryStream();
            WriteSize(connection, chunk.Length);
            connection.Write(chunk, 0, chunk.Length - 10);
            connection.Position = 0;
            var reader = new RfbProtocol.ZRLECompressedReader(connection);

            Assert.ThrowsExactly<EndOfStreamException>(() => reader.DecodeStream());
        }

        [TestMethod]
        public void InvalidSize_DecodeStream_ThrowsInvalidData()
        {
            var connection = new MemoryStream(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF });
            var reader = new RfbProtocol.ZRLECompressedReader(connection);

            Assert.ThrowsExactly<InvalidDataException>(() => reader.DecodeStream());
        }

        [TestMethod]
        public void NotZlibData_DecodeStream_ThrowsInvalidData()
        {
            var connection = new MemoryStream();
            WriteSize(connection, 4);
            connection.Write(new byte[] { 0x12, 0x34, 0x56, 0x78 }, 0, 4);
            connection.Position = 0;
            var reader = new RfbProtocol.ZRLECompressedReader(connection);

            Assert.ThrowsExactly<InvalidDataException>(() => reader.DecodeStream());
        }

        private static MemoryStream CreateConnection(params string[] chunks)
        {
            var connection = new MemoryStream();
            foreach (string encoded in chunks)
            {
                byte[] chunk = Convert.FromBase64String(encoded);
                WriteSize(connection, chunk.Length);
                connection.Write(chunk, 0, chunk.Length);
            }

            connection.Position = 0;
            return connection;
        }

        private static void WriteSize(Stream connection, int size)
        {
            byte[] bigEndian = { (byte)(size >> 24), (byte)(size >> 16), (byte)(size >> 8), (byte)size };
            connection.Write(bigEndian, 0, 4);
        }

        /// <summary>
        /// Network stream returning the data in the smallest possible pieces.
        /// </summary>
        private class OneByteStream : MemoryStream
        {
            public OneByteStream(MemoryStream source)
                : base(source.ToArray())
            {
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                return base.Read(buffer, offset, Math.Min(count, 1));
            }
        }
    }
}
