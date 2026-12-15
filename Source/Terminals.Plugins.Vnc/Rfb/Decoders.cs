using System;
using System.Drawing;
using System.IO;

namespace Terminals.Plugins.Vnc.Rfb
{
    /// <summary>
    /// Decoders of rectangle encodings for the pixel format requested by the client:
    /// 32 bits per pixel, little endian, red shift 16, green 8, blue 0 (RFC 6143, sections 7.7.1 - 7.7.6).
    /// </summary>
    internal static class Decoders
    {
        private const int BYTES_PER_PIXEL = 4;
        private const int HEXTILE_SIZE = 16;
        private const int ZRLE_TILE_SIZE = 64;

        private const int HEXTILE_RAW = 1;
        private const int HEXTILE_BACKGROUND = 2;
        private const int HEXTILE_FOREGROUND = 4;
        private const int HEXTILE_SUBRECTS = 8;
        private const int HEXTILE_COLOURED = 16;

        internal static void DecodeRaw(RfbStream stream, Framebuffer framebuffer, Rectangle target)
        {
            if (target.Width == 0 || target.Height == 0)
                return;

            var row = new byte[target.Width * BYTES_PER_PIXEL];
            var pixels = new int[target.Width];
            for (int y = 0; y < target.Height; y++)
            {
                stream.ReadExactly(row, 0, row.Length);
                ToPixels(row, 0, pixels, target.Width);
                framebuffer.SetPixels(new Rectangle(target.X, target.Y + y, target.Width, 1), pixels);
            }
        }

        internal static void DecodeCopyRect(RfbStream stream, Framebuffer framebuffer, Rectangle target)
        {
            int sourceX = stream.ReadU16();
            int sourceY = stream.ReadU16();
            var source = new Rectangle(sourceX, sourceY, target.Width, target.Height);
            if (!framebuffer.Contains(source))
                throw new InvalidDataException("CopyRect source is outside of the desktop.");

            framebuffer.Copy(sourceX, sourceY, target);
        }

        /// <summary>
        /// Tiles 16x16 from left to right and top to bottom. Background and foreground colors
        /// stay valid for the following tiles of the rectangle, until they are specified again.
        /// </summary>
        internal static void DecodeHextile(RfbStream stream, Framebuffer framebuffer, Rectangle target)
        {
            int background = 0;
            int foreground = 0;
            var tile = new int[HEXTILE_SIZE * HEXTILE_SIZE];
            var raw = new byte[HEXTILE_SIZE * HEXTILE_SIZE * BYTES_PER_PIXEL];
            for (int tileY = target.Top; tileY < target.Bottom; tileY += HEXTILE_SIZE)
            {
                for (int tileX = target.Left; tileX < target.Right; tileX += HEXTILE_SIZE)
                {
                    int width = Math.Min(HEXTILE_SIZE, target.Right - tileX);
                    int height = Math.Min(HEXTILE_SIZE, target.Bottom - tileY);
                    var bounds = new Rectangle(tileX, tileY, width, height);
                    int subencoding = stream.ReadU8();
                    if ((subencoding & HEXTILE_RAW) != 0)
                    {
                        stream.ReadExactly(raw, 0, width * height * BYTES_PER_PIXEL);
                        ToPixels(raw, 0, tile, width * height);
                        framebuffer.SetPixels(bounds, tile);
                        continue;
                    }

                    if ((subencoding & HEXTILE_BACKGROUND) != 0)
                        background = ReadPixel(stream);

                    if ((subencoding & HEXTILE_FOREGROUND) != 0)
                        foreground = ReadPixel(stream);

                    int count = width * height;
                    for (int index = 0; index < count; index++)
                        tile[index] = background;

                    if ((subencoding & HEXTILE_SUBRECTS) != 0)
                        ReadHextileSubrects(stream, tile, width, height, foreground, (subencoding & HEXTILE_COLOURED) != 0);

                    framebuffer.SetPixels(bounds, tile);
                }
            }
        }

        private static void ReadHextileSubrects(RfbStream stream, int[] tile, int width, int height, int foreground, bool coloured)
        {
            int subrects = stream.ReadU8();
            for (int subrect = 0; subrect < subrects; subrect++)
            {
                int color = coloured ? ReadPixel(stream) : foreground;
                int position = stream.ReadU8();
                int size = stream.ReadU8();
                int x = position >> 4;
                int y = position & 0x0F;
                int right = Math.Min(width, x + (size >> 4) + 1);
                int bottom = Math.Min(height, y + (size & 0x0F) + 1);
                for (int row = y; row < bottom; row++)
                {
                    for (int column = x; column < right; column++)
                        tile[row * width + column] = color;
                }
            }
        }

        /// <summary>
        /// Compressed length and data are read first, then the tiles 64x64 are decoded from the connection zlib stream.
        /// </summary>
        internal static void DecodeZrle(RfbStream stream, ZlibChunkStream zlib, Framebuffer framebuffer, Rectangle target)
        {
            uint length = stream.ReadU32();
            if (length > 64 * 1024 * 1024)
                throw new InvalidDataException("ZRLE rectangle is too large.");

            zlib.Append(stream.ReadBytes((int)length));
            var reader = new ZrleTileReader(zlib.Decompressed);
            var tile = new int[ZRLE_TILE_SIZE * ZRLE_TILE_SIZE];
            for (int tileY = target.Top; tileY < target.Bottom; tileY += ZRLE_TILE_SIZE)
            {
                for (int tileX = target.Left; tileX < target.Right; tileX += ZRLE_TILE_SIZE)
                {
                    int width = Math.Min(ZRLE_TILE_SIZE, target.Right - tileX);
                    int height = Math.Min(ZRLE_TILE_SIZE, target.Bottom - tileY);
                    reader.ReadTile(tile, width, height);
                    framebuffer.SetPixels(new Rectangle(tileX, tileY, width, height), tile);
                }
            }
        }

        private static int ReadPixel(RfbStream stream)
        {
            byte[] pixel = stream.ReadBytes(BYTES_PER_PIXEL);
            return pixel[0] | (pixel[1] << 8) | (pixel[2] << 16);
        }

        internal static void ToPixels(byte[] source, int offset, int[] target, int count)
        {
            for (int index = 0; index < count; index++)
            {
                int start = offset + index * BYTES_PER_PIXEL;
                target[index] = source[start] | (source[start + 1] << 8) | (source[start + 2] << 16);
            }
        }

        /// <summary>
        /// ZRLE tile: subencoding byte followed by raw, solid, packed palette, plain RLE or palette RLE data.
        /// Pixels are 3 byte CPIXELs, because the requested pixel format has depth 24.
        /// </summary>
        private sealed class ZrleTileReader
        {
            private const int CPIXEL_LENGTH = 3;

            private readonly Stream data;

            private readonly byte[] buffer = new byte[ZRLE_TILE_SIZE * ZRLE_TILE_SIZE * CPIXEL_LENGTH];

            private readonly int[] palette = new int[128];

            internal ZrleTileReader(Stream data)
            {
                this.data = data;
            }

            internal void ReadTile(int[] tile, int width, int height)
            {
                int count = width * height;
                int subencoding = this.ReadByte();
                if (subencoding == 0)
                {
                    this.ReadPixels(tile, count);
                }
                else if (subencoding == 1)
                {
                    int color = this.ReadPixel();
                    for (int index = 0; index < count; index++)
                        tile[index] = color;
                }
                else if (subencoding <= 16)
                {
                    this.ReadPackedPalette(tile, width, height, subencoding);
                }
                else if (subencoding == 128)
                {
                    this.ReadPlainRle(tile, count);
                }
                else if (subencoding >= 130)
                {
                    this.ReadPaletteRle(tile, count, subencoding - 128);
                }
                else
                {
                    throw new InvalidDataException("Unknown ZRLE subencoding " + subencoding + ".");
                }
            }

            private void ReadPackedPalette(int[] tile, int width, int height, int paletteSize)
            {
                this.ReadPalette(paletteSize);
                int bits = paletteSize == 2 ? 1 : paletteSize <= 4 ? 2 : 4;
                int rowLength = (width * bits + 7) / 8;
                int mask = (1 << bits) - 1;
                for (int y = 0; y < height; y++)
                {
                    this.Read(this.buffer, rowLength);
                    for (int x = 0; x < width; x++)
                    {
                        int bitPosition = x * bits;
                        int shift = 8 - bits - (bitPosition % 8);
                        int index = (this.buffer[bitPosition / 8] >> shift) & mask;
                        tile[y * width + x] = this.palette[index];
                    }
                }
            }

            private void ReadPlainRle(int[] tile, int count)
            {
                int index = 0;
                while (index < count)
                {
                    int color = this.ReadPixel();
                    int run = this.ReadRunLength();
                    index = Fill(tile, index, run, count, color);
                }
            }

            private void ReadPaletteRle(int[] tile, int count, int paletteSize)
            {
                this.ReadPalette(paletteSize);
                int index = 0;
                while (index < count)
                {
                    int paletteIndex = this.ReadByte();
                    int run = 1;
                    if ((paletteIndex & 0x80) != 0)
                    {
                        paletteIndex &= 0x7F;
                        run = this.ReadRunLength();
                    }

                    if (paletteIndex >= paletteSize)
                        throw new InvalidDataException("ZRLE palette index out of range.");

                    index = Fill(tile, index, run, count, this.palette[paletteIndex]);
                }
            }

            private static int Fill(int[] tile, int index, int run, int count, int color)
            {
                if (index + run > count)
                    throw new InvalidDataException("ZRLE run is longer than the tile.");

                for (int end = index + run; index < end; index++)
                    tile[index] = color;

                return index;
            }

            /// <summary>
            /// Run length is one plus the sum of bytes, bytes 255 continue the sum.
            /// </summary>
            private int ReadRunLength()
            {
                int length = 1;
                int value;
                do
                {
                    value = this.ReadByte();
                    length += value;
                    if (length > ZRLE_TILE_SIZE * ZRLE_TILE_SIZE)
                        throw new InvalidDataException("ZRLE run is longer than the tile.");
                }
                while (value == 255);

                return length;
            }

            private void ReadPalette(int size)
            {
                this.ReadPixels(this.palette, size);
            }

            private void ReadPixels(int[] target, int count)
            {
                this.Read(this.buffer, count * CPIXEL_LENGTH);
                for (int index = 0; index < count; index++)
                {
                    int start = index * CPIXEL_LENGTH;
                    target[index] = this.buffer[start] | (this.buffer[start + 1] << 8) | (this.buffer[start + 2] << 16);
                }
            }

            private int ReadPixel()
            {
                this.Read(this.buffer, CPIXEL_LENGTH);
                return this.buffer[0] | (this.buffer[1] << 8) | (this.buffer[2] << 16);
            }

            private int ReadByte()
            {
                int value = this.data.ReadByte();
                if (value < 0)
                    throw new EndOfStreamException("ZRLE data ended inside of a tile.");

                return value;
            }

            private void Read(byte[] target, int count)
            {
                RfbStream.ReadExactly(this.data, target, 0, count);
            }
        }
    }
}
