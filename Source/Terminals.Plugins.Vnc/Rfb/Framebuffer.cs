using System;
using System.Drawing;

namespace Terminals.Plugins.Vnc.Rfb
{
    /// <summary>
    /// Copy of the remote screen. Pixels are 0x00RRGGBB values, row by row, the same memory layout
    /// as 32 bpp RGB bitmap. Decoders write from the receiving thread, the viewer copies the pixels
    /// to its bitmap on the UI thread, both under <see cref="SyncRoot"/>.
    /// </summary>
    internal sealed class Framebuffer
    {
        internal Framebuffer(int width, int height)
        {
            this.Resize(width, height);
        }

        internal object SyncRoot { get; } = new object();

        internal int Width { get; private set; }

        internal int Height { get; private set; }

        internal int[] Pixels { get; private set; }

        internal Rectangle Bounds
        {
            get { return new Rectangle(0, 0, this.Width, this.Height); }
        }

        internal void Resize(int width, int height)
        {
            if (width <= 0 || height <= 0 || (long)width * height > 64L * 1024 * 1024)
                throw new InvalidOperationException(string.Format("Not supported desktop size {0}x{1}.", width, height));

            lock (this.SyncRoot)
            {
                this.Width = width;
                this.Height = height;
                this.Pixels = new int[width * height];
            }
        }

        internal int GetPixel(int x, int y)
        {
            lock (this.SyncRoot)
            {
                return this.Pixels[y * this.Width + x];
            }
        }

        /// <summary>
        /// Copies pixels stored row by row with the width of the target rectangle.
        /// </summary>
        internal void SetPixels(Rectangle target, int[] source)
        {
            lock (this.SyncRoot)
            {
                for (int row = 0; row < target.Height; row++)
                {
                    Array.Copy(source, row * target.Width, this.Pixels, (target.Y + row) * this.Width + target.X, target.Width);
                }
            }
        }

        internal void Fill(Rectangle target, int color)
        {
            lock (this.SyncRoot)
            {
                for (int row = target.Top; row < target.Bottom; row++)
                {
                    int start = row * this.Width + target.X;
                    for (int index = start; index < start + target.Width; index++)
                        this.Pixels[index] = color;
                }
            }
        }

        /// <summary>
        /// Copies already displayed area, source and target may overlap.
        /// </summary>
        internal void Copy(int sourceX, int sourceY, Rectangle target)
        {
            lock (this.SyncRoot)
            {
                var copy = new int[target.Width * target.Height];
                for (int row = 0; row < target.Height; row++)
                    Array.Copy(this.Pixels, (sourceY + row) * this.Width + sourceX, copy, row * target.Width, target.Width);

                for (int row = 0; row < target.Height; row++)
                    Array.Copy(copy, row * target.Width, this.Pixels, (target.Y + row) * this.Width + target.X, target.Width);
            }
        }

        internal bool Contains(Rectangle rectangle)
        {
            return rectangle.X >= 0 && rectangle.Y >= 0 && rectangle.Width >= 0 && rectangle.Height >= 0 &&
                   rectangle.Right <= this.Width && rectangle.Bottom <= this.Height;
        }
    }
}
