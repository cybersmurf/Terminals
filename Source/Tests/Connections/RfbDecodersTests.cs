using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Plugins.Vnc.Rfb;

namespace Tests.Connections
{
    /// <summary>
    /// Rectangle encodings for 32 bits per pixel little endian. ZRLE data are wrapped into zlib stream
    /// by stored deflate blocks, which end on byte boundary like sync flushed data of real servers.
    /// </summary>
    [TestClass]
    public class RfbDecodersTests
    {
        private const int RED = 0xFF0000;
        private const int GREEN = 0x00FF00;
        private const int BLUE = 0x0000FF;
        private const int WHITE = 0xFFFFFF;

        /// <summary>
        /// Chunks compressed by zlib (compression level 9, Z_SYNC_FLUSH after each chunk),
        /// the second chunk refers to data of the first one.
        /// </summary>
        private const string FIRST_CHUNK = "eNrs02c3F2AAhvF/aShaSNLQRMksWopSKiVS0UBCC6FdGkbIShnJjNJORhpSJBqKUpFCg/aiJU3l3G/u132A5yP8znUuSfvO3XsPHKo7ysjUfI6tk8uqjd6BO6MTDhzLzLl07VZFzbO3n77/bSur0GvAEJ2R4yfPmL1g8XLPDdsCwqLi9x/NOJt3pbS8uu7Nx6bmNjJyPfupaxuMmzTdar7DMvd1W/xDI+NSjqSfuVh08+7D2tcN3/5IdeympKKqOcLQxGzWvEVLV67d7Be8Ozb58MnTFwpv3Hnw5OWHxt+tO3Tt0XfwsOFjJky1tLFf4rbGyzdoV0zSwbTs3MvFZZWPX7z/8lMi3UWxzyANvdHGU2bOtXV2Xb3JZ0f4nsTU41k5Bddv33/0/N3nH//adVIgbKHjCk/CzuVfLSVMXrm/OmEe67f6E1Zyr6qWMDUtfUPCtodExBL29FV9I2FjJ06zJGzvvkNphH391UqaMAtrO2fCTpw6X0AYahCGGoShBmGoQRhqEIYahKEGYahBGGoQhhqEoQZhqEEYahCGGoShBmGoQRhqEIYahKEGYahBGGoQhhqEoQZhqEEYahCGGoShBmGoQRhqEIYahKEGYahBGGoQhhoS8Y/4R/wj/hH/iH/EP+If8Y/4R/wj/hH/iH/EP+Kf//ynBQAA//8=";

        private const string SECOND_CHUNK = "Gk3jo2l8tI4YrSNG889o/hnNP6P5ZzT/jOaf0fxDWf5hYGRiZmFlY+fg5OLm4eXjFxAUEhYRFROXkJSSlpGVk1dQVFJWUVVT19DU0tbR1dM3MDQyNjE1M7ewtLK2sbWzd3B0cnZxdXP38PTy9vH18w8IDAoOCQ0Lj4iMio6JjYtPSExKTklNS8/IzMrOyc3LLygsKi4pLSuvqKyqrqmtq29obGpuaW1r7+js6u7p7eufMHHS5ClTp02fMXPW7Dlz581fsHDR4iVLly1fsXLV6jVr163fsHHT5i1bt23fsXPX7j179+0/cPDQ4SNHjx0/cfLU6TNnz52/cPHS5StXr12/cfPW7Tt3791/8PDR4ydPnz1/8fLV6zdv373/8PHT5y9fv33/8fPX7z9///0f9f+o/0ey/wEAAAD//w==";

        private static readonly byte[] firstData = Enumerable.Range(0, 5000)
            .Select(i => (byte)((i * 7 + i / 13) % 256))
            .ToArray();

        private static readonly byte[] secondData = firstData.Skip(100).Take(2900)
            .Concat(Enumerable.Repeat(Enumerable.Range(0, 256).Select(i => (byte)i), 4).SelectMany(b => b))
            .ToArray();

        [TestMethod]
        public void TwoPixels_DecodeRaw_StoresRgb()
        {
            var framebuffer = new Framebuffer(3, 2);
            RfbStream stream = CreateStream(new byte[] { 0, 0, 0xFF, 0, 0, 0xFF, 0, 0 });

            Decoders.DecodeRaw(stream, framebuffer, new Rectangle(1, 1, 2, 1));

            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, RED, GREEN }, framebuffer.Pixels);
        }

        [TestMethod]
        public void OverlappingArea_DecodeCopyRect_CopiesOriginalPixels()
        {
            var framebuffer = new Framebuffer(3, 1);
            framebuffer.SetPixels(new Rectangle(0, 0, 3, 1), new[] { RED, GREEN, BLUE });
            RfbStream stream = CreateStream(new byte[] { 0, 0, 0, 0 });

            Decoders.DecodeCopyRect(stream, framebuffer, new Rectangle(1, 0, 2, 1));

            CollectionAssert.AreEqual(new[] { RED, RED, GREEN }, framebuffer.Pixels);
        }

        [TestMethod]
        public void SourceOutsideOfDesktop_DecodeCopyRect_ThrowsInvalidData()
        {
            var framebuffer = new Framebuffer(3, 1);
            RfbStream stream = CreateStream(new byte[] { 0, 2, 0, 0 });

            Assert.ThrowsExactly<InvalidDataException>(() => Decoders.DecodeCopyRect(stream, framebuffer, new Rectangle(0, 0, 2, 1)));
        }

        [TestMethod]
        public void TwoTiles_DecodeHextile_KeepsBackgroundForNextTile()
        {
            var framebuffer = new Framebuffer(18, 2);
            var data = new List<byte>();
            data.Add(2 | 4 | 8); // background, foreground, subrectangles
            data.AddRange(Pixel(BLUE));
            data.AddRange(Pixel(WHITE));
            data.Add(1);
            data.Add(0x10); // x 1, y 0
            data.Add(0x01); // width 1, height 2
            data.Add(0); // second tile 2x2 uses the background of the first one

            Decoders.DecodeHextile(CreateStream(data.ToArray()), framebuffer, new Rectangle(0, 0, 18, 2));

            Assert.AreEqual(BLUE, framebuffer.GetPixel(0, 0));
            Assert.AreEqual(WHITE, framebuffer.GetPixel(1, 0));
            Assert.AreEqual(WHITE, framebuffer.GetPixel(1, 1));
            Assert.AreEqual(BLUE, framebuffer.GetPixel(2, 1));
            Assert.AreEqual(BLUE, framebuffer.GetPixel(17, 1), "Second tile is filled by the remembered background.");
        }

        [TestMethod]
        public void RawAndColouredTiles_DecodeHextile_ReadsPixels()
        {
            var framebuffer = new Framebuffer(17, 1);
            var data = new List<byte>();
            data.Add(2 | 8 | 16); // background, coloured subrectangles
            data.AddRange(Pixel(BLUE));
            data.Add(1);
            data.AddRange(Pixel(GREEN));
            data.Add(0xF0); // x 15, y 0
            data.Add(0x00);
            data.Add(1); // raw 1x1 tile
            data.AddRange(Pixel(RED));

            Decoders.DecodeHextile(CreateStream(data.ToArray()), framebuffer, new Rectangle(0, 0, 17, 1));

            Assert.AreEqual(BLUE, framebuffer.GetPixel(14, 0));
            Assert.AreEqual(GREEN, framebuffer.GetPixel(15, 0));
            Assert.AreEqual(RED, framebuffer.GetPixel(16, 0));
        }

        [TestMethod]
        public void AllSubencodings_DecodeZrle_DecodesTilesFromOneZlibStream()
        {
            var framebuffer = new Framebuffer(3, 2);
            var zlib = new ZlibChunkStream();
            var target = new Rectangle(0, 0, 3, 2);

            // solid
            Decoders.DecodeZrle(ZrleRectangle(true, Bytes(1, CPixel(GREEN))), zlib, framebuffer, target);
            CollectionAssert.AreEqual(Enumerable.Repeat(GREEN, 6).ToArray(), framebuffer.Pixels);

            // packed palette, 1 bit per pixel, every row starts on byte boundary
            Decoders.DecodeZrle(ZrleRectangle(false, Bytes(2, CPixel(RED), CPixel(BLUE), 0xA0, 0x40)), zlib, framebuffer, target);
            CollectionAssert.AreEqual(new[] { BLUE, RED, BLUE, RED, BLUE, RED }, framebuffer.Pixels);

            // plain RLE
            Decoders.DecodeZrle(ZrleRectangle(false, Bytes(128, CPixel(WHITE), 3, CPixel(RED), 1)), zlib, framebuffer, target);
            CollectionAssert.AreEqual(new[] { WHITE, WHITE, WHITE, WHITE, RED, RED }, framebuffer.Pixels);

            // palette RLE, the second index without run length is single pixel
            Decoders.DecodeZrle(ZrleRectangle(false, Bytes(130, CPixel(GREEN), CPixel(BLUE), 0x80, 4, 1)), zlib, framebuffer, target);
            CollectionAssert.AreEqual(new[] { GREEN, GREEN, GREEN, GREEN, GREEN, BLUE }, framebuffer.Pixels);

            // raw CPIXELs
            byte[] raw = Bytes(0, CPixel(RED), CPixel(GREEN), CPixel(BLUE), CPixel(WHITE), CPixel(RED), CPixel(GREEN));
            Decoders.DecodeZrle(ZrleRectangle(false, raw), zlib, framebuffer, target);
            CollectionAssert.AreEqual(new[] { RED, GREEN, BLUE, WHITE, RED, GREEN }, framebuffer.Pixels);
        }

        [TestMethod]
        public void PackedPaletteWithFourColors_DecodeZrle_ReadsTwoBitsPerPixel()
        {
            var framebuffer = new Framebuffer(5, 1);
            // indexes 3, 2, 1, 0, 3 = 11 10 01 00 | 11 000000
            byte[] tile = Bytes(4, CPixel(RED), CPixel(GREEN), CPixel(BLUE), CPixel(WHITE), 0xE4, 0xC0);

            Decoders.DecodeZrle(ZrleRectangle(true, tile), new ZlibChunkStream(), framebuffer, new Rectangle(0, 0, 5, 1));

            CollectionAssert.AreEqual(new[] { WHITE, BLUE, GREEN, RED, WHITE }, framebuffer.Pixels);
        }

        [TestMethod]
        public void RunLongerThan255_DecodeZrle_SumsRunBytes()
        {
            var framebuffer = new Framebuffer(64, 5);
            // 1 + 255 + 10 = 266 pixels, then 54 pixels
            byte[] tile = Bytes(128, CPixel(RED), 255, 10, CPixel(BLUE), 53);

            Decoders.DecodeZrle(ZrleRectangle(true, tile), new ZlibChunkStream(), framebuffer, new Rectangle(0, 0, 64, 5));

            Assert.AreEqual(266, framebuffer.Pixels.Count(pixel => pixel == RED));
            Assert.AreEqual(54, framebuffer.Pixels.Count(pixel => pixel == BLUE));
            Assert.AreEqual(BLUE, framebuffer.Pixels[266]);
        }

        [TestMethod]
        public void RectangleWiderThanTile_DecodeZrle_ReadsTwoTiles()
        {
            var framebuffer = new Framebuffer(65, 1);

            Decoders.DecodeZrle(ZrleRectangle(true, Bytes(1, CPixel(RED), 1, CPixel(BLUE))), new ZlibChunkStream(), framebuffer,
                new Rectangle(0, 0, 65, 1));

            Assert.AreEqual(RED, framebuffer.GetPixel(63, 0));
            Assert.AreEqual(BLUE, framebuffer.GetPixel(64, 0));
        }

        [TestMethod]
        public void RunLongerThanTile_DecodeZrle_ThrowsInvalidData()
        {
            var framebuffer = new Framebuffer(2, 1);
            RfbStream stream = ZrleRectangle(true, Bytes(128, CPixel(RED), 2));

            Assert.ThrowsExactly<InvalidDataException>(() =>
                Decoders.DecodeZrle(stream, new ZlibChunkStream(), framebuffer, new Rectangle(0, 0, 2, 1)));
        }

        [TestMethod]
        public void TooLargeRectangle_DecodeZrle_ThrowsInvalidData()
        {
            RfbStream stream = CreateStream(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF });

            Assert.ThrowsExactly<InvalidDataException>(() =>
                Decoders.DecodeZrle(stream, new ZlibChunkStream(), new Framebuffer(1, 1), new Rectangle(0, 0, 1, 1)));
        }

        [TestMethod]
        public void CompressedChunks_Decompressed_ContinuesInOneStream()
        {
            using (var zlib = new ZlibChunkStream())
            {
                zlib.Append(Convert.FromBase64String(FIRST_CHUNK));
                CollectionAssert.AreEqual(firstData, Read(zlib.Decompressed, firstData.Length));

                zlib.Append(Convert.FromBase64String(SECOND_CHUNK));
                CollectionAssert.AreEqual(secondData, Read(zlib.Decompressed, secondData.Length), "Second chunk refers to the first one.");
            }
        }

        [TestMethod]
        public void MoreThanChunkData_Decompressed_ThrowsEndOfStream()
        {
            using (var zlib = new ZlibChunkStream())
            {
                zlib.Append(Convert.FromBase64String(FIRST_CHUNK));
                Read(zlib.Decompressed, firstData.Length);

                Assert.ThrowsExactly<EndOfStreamException>(() => zlib.Decompressed.ReadByte());
            }
        }

        [TestMethod]
        public void UnreadDataOverLimit_Append_ThrowsInvalidData()
        {
            using (var zlib = new ZlibChunkStream(10))
            {
                zlib.Append(new byte[8]);

                Assert.ThrowsExactly<InvalidDataException>(() => zlib.Append(new byte[4]));
            }
        }

        [TestMethod]
        public void ReadData_Append_FreesLimit()
        {
            using (var zlib = new ZlibChunkStream(4000))
            {
                byte[] chunk = Convert.FromBase64String(FIRST_CHUNK);
                zlib.Append(chunk);
                Read(zlib.Decompressed, firstData.Length);

                zlib.Append(new byte[4000 - 100]);
            }
        }

        [TestMethod]
        public void NotZlibData_Decompressed_ThrowsInvalidData()
        {
            using (var zlib = new ZlibChunkStream())
            {
                zlib.Append(new byte[] { 0x12, 0x34, 0x56, 0x78 });

                Assert.ThrowsExactly<InvalidDataException>(() => zlib.Decompressed.ReadByte());
            }
        }

        private static byte[] Read(Stream stream, int count)
        {
            var buffer = new byte[count];
            RfbStream.ReadExactly(stream, buffer, 0, count);
            return buffer;
        }

        private static RfbStream CreateStream(byte[] data)
        {
            return new RfbStream(new MemoryStream(data));
        }

        /// <summary>
        /// ZRLE rectangle: big endian length and zlib data in one stored deflate block.
        /// </summary>
        private static RfbStream ZrleRectangle(bool first, byte[] tiles)
        {
            var compressed = new List<byte>();
            if (first)
                compressed.AddRange(new byte[] { 0x78, 0x01 });

            compressed.Add(0); // not final stored block
            compressed.Add((byte)tiles.Length);
            compressed.Add((byte)(tiles.Length >> 8));
            compressed.Add((byte)~tiles.Length);
            compressed.Add((byte)(~tiles.Length >> 8));
            compressed.AddRange(tiles);

            int length = compressed.Count;
            var message = new List<byte> { (byte)(length >> 24), (byte)(length >> 16), (byte)(length >> 8), (byte)length };
            message.AddRange(compressed);
            return CreateStream(message.ToArray());
        }

        private static byte[] Bytes(params object[] parts)
        {
            var bytes = new List<byte>();
            foreach (object part in parts)
            {
                var array = part as byte[];
                if (array != null)
                    bytes.AddRange(array);
                else
                    bytes.Add(Convert.ToByte(part));
            }

            return bytes.ToArray();
        }

        private static byte[] Pixel(int color)
        {
            return new[] { (byte)color, (byte)(color >> 8), (byte)(color >> 16), (byte)0 };
        }

        private static byte[] CPixel(int color)
        {
            return new[] { (byte)color, (byte)(color >> 8), (byte)(color >> 16) };
        }
    }
}
