using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Terminals.Plugins.Vnc.Rfb
{
    /// <summary>
    /// Shows the remote desktop of <see cref="RfbClient"/> and sends mouse and keyboard input to it.
    /// Updates from the receiving thread are collected into one dirty rectangle and copied
    /// to the bitmap on the UI thread.
    /// </summary>
    internal sealed class VncDesktop : ScrollableControl
    {
        private const int BUTTON_WHEEL_UP = 8;
        private const int BUTTON_WHEEL_DOWN = 16;

        private readonly object dirtyLock = new object();

        private readonly HashSet<uint> pressedKeys = new HashSet<uint>();

        private RfbClient client;

        private Bitmap bitmap;

        private Rectangle dirty = Rectangle.Empty;

        private bool updateQueued;

        private int buttons;

        private bool autoScale;

        private string lastClipboard;

        // only the newest server clipboard waits for the UI thread
        private string pendingClipboard;

        internal VncDesktop()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                          ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            this.BackColor = Color.FromArgb(32, 32, 32);
            this.TabStop = true;
            this.AutoScroll = true;
            this.ReadClipboard = ReadLocalClipboard;
            this.WriteClipboard = WriteLocalClipboard;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal bool ViewOnly { get; set; }

        /// <summary>
        /// Fits the desktop into the control keeping its aspect ratio instead of scrolling.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal bool ScaleToFit
        {
            get { return this.autoScale; }
            set
            {
                this.autoScale = value;
                this.UpdateScrolling();
                this.Invalidate();
            }
        }

        /// <summary>
        /// Clipboard access, replaceable by tests.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal Func<string> ReadClipboard { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal Action<string> WriteClipboard { get; set; }

        internal Bitmap Bitmap
        {
            get { return this.bitmap; }
        }

        internal void Attach(RfbClient rfbClient)
        {
            this.client = rfbClient;
            this.client.FramebufferUpdated += this.OnFramebufferUpdated;
            this.client.DesktopResized += this.OnDesktopResized;
            this.client.ClipboardReceived += this.OnClipboardReceived;
            this.UpdateScrolling();
        }

        internal void Detach()
        {
            if (this.client == null)
                return;

            this.client.FramebufferUpdated -= this.OnFramebufferUpdated;
            this.client.DesktopResized -= this.OnDesktopResized;
            this.client.ClipboardReceived -= this.OnClipboardReceived;
            this.client = null;
        }

        internal void SendSpecialKeys(VncSpecialKeys keys)
        {
            if (this.client == null || this.ViewOnly)
                return;

            uint[] combination = KeySymbols.GetCombination(keys);
            foreach (uint key in combination)
                this.client.SendKey(key, true);

            for (int index = combination.Length - 1; index >= 0; index--)
                this.client.SendKey(combination[index], false);
        }

        private void OnFramebufferUpdated(Rectangle changed)
        {
            lock (this.dirtyLock)
            {
                this.dirty = this.dirty.IsEmpty ? changed : Rectangle.Union(this.dirty, changed);
                if (this.updateQueued)
                    return;

                this.updateQueued = true;
            }

            // without handle the update stays dirty and is applied, when the handle is created
            if (!this.RunOnUiThread(this.ApplyUpdate))
            {
                lock (this.dirtyLock)
                    this.updateQueued = false;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            this.BeginInvoke(new Action(this.ApplyUpdate));
        }

        private void OnDesktopResized(Size size)
        {
            this.RunOnUiThread(this.UpdateScrolling);
        }

        private void OnClipboardReceived(string text)
        {
            lock (this.dirtyLock)
            {
                bool queued = this.pendingClipboard != null;
                this.pendingClipboard = text;
                if (queued)
                    return;
            }

            if (!this.RunOnUiThread(this.ApplyClipboard))
            {
                lock (this.dirtyLock)
                    this.pendingClipboard = null;
            }
        }

        private void ApplyClipboard()
        {
            string text;
            lock (this.dirtyLock)
            {
                text = this.pendingClipboard;
                this.pendingClipboard = null;
            }

            if (text == null)
                return;

            this.lastClipboard = text;
            this.WriteClipboard(text);
        }

        private bool RunOnUiThread(Action action)
        {
            try
            {
                if (!this.IsHandleCreated || this.IsDisposed)
                    return false;

                this.BeginInvoke(action);
                return true;
            }
            catch (InvalidOperationException)
            {
                // handle destroyed while closing the connection
                return false;
            }
        }

        /// <summary>
        /// Copies changed pixels from the framebuffer to the bitmap.
        /// </summary>
        internal void ApplyUpdate()
        {
            Rectangle changed;
            lock (this.dirtyLock)
            {
                changed = this.dirty;
                this.dirty = Rectangle.Empty;
                this.updateQueued = false;
            }

            Framebuffer framebuffer = this.client?.Framebuffer;
            if (framebuffer == null || changed.IsEmpty)
                return;

            lock (framebuffer.SyncRoot)
            {
                this.EnsureBitmap(framebuffer);
                changed.Intersect(framebuffer.Bounds);
                if (changed.IsEmpty)
                    return;

                CopyPixels(framebuffer, this.bitmap, changed);
            }

            this.Invalidate(this.ToScreen(changed));
        }

        private void EnsureBitmap(Framebuffer framebuffer)
        {
            if (this.bitmap != null && this.bitmap.Width == framebuffer.Width && this.bitmap.Height == framebuffer.Height)
                return;

            this.bitmap?.Dispose();
            this.bitmap = new Bitmap(framebuffer.Width, framebuffer.Height, PixelFormat.Format32bppRgb);
            this.UpdateScrolling();
        }

        private static void CopyPixels(Framebuffer framebuffer, Bitmap target, Rectangle area)
        {
            BitmapData data = target.LockBits(area, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                for (int row = 0; row < area.Height; row++)
                {
                    int start = (area.Y + row) * framebuffer.Width + area.X;
                    IntPtr line = IntPtr.Add(data.Scan0, row * data.Stride);
                    Marshal.Copy(framebuffer.Pixels, start, line, area.Width);
                }
            }
            finally
            {
                target.UnlockBits(data);
            }
        }

        private void UpdateScrolling()
        {
            Framebuffer framebuffer = this.client?.Framebuffer;
            this.AutoScroll = !this.autoScale;
            this.AutoScrollMinSize = this.autoScale || framebuffer == null ? Size.Empty : new Size(framebuffer.Width, framebuffer.Height);
            this.Invalidate();
        }

        /// <summary>
        /// Area in the control, where the desktop is drawn.
        /// </summary>
        internal Rectangle GetDesktopBounds()
        {
            Framebuffer framebuffer = this.client?.Framebuffer;
            if (framebuffer == null)
                return Rectangle.Empty;

            if (!this.autoScale)
                return new Rectangle(this.AutoScrollPosition, new Size(framebuffer.Width, framebuffer.Height));

            Size area = this.ClientSize;
            double scale = Math.Min((double)area.Width / framebuffer.Width, (double)area.Height / framebuffer.Height);
            if (scale <= 0)
                return Rectangle.Empty;

            int width = Math.Max(1, (int)(framebuffer.Width * scale));
            int height = Math.Max(1, (int)(framebuffer.Height * scale));
            return new Rectangle((area.Width - width) / 2, (area.Height - height) / 2, width, height);
        }

        private Rectangle ToScreen(Rectangle remote)
        {
            Framebuffer framebuffer = this.client?.Framebuffer;
            Rectangle bounds = this.GetDesktopBounds();
            if (framebuffer == null || bounds.IsEmpty)
                return Rectangle.Empty;

            double scaleX = (double)bounds.Width / framebuffer.Width;
            double scaleY = (double)bounds.Height / framebuffer.Height;
            int left = bounds.X + (int)Math.Floor(remote.X * scaleX);
            int top = bounds.Y + (int)Math.Floor(remote.Y * scaleY);
            int right = bounds.X + (int)Math.Ceiling(remote.Right * scaleX);
            int bottom = bounds.Y + (int)Math.Ceiling(remote.Bottom * scaleY);
            return Rectangle.FromLTRB(left - 1, top - 1, right + 1, bottom + 1);
        }

        internal Point ToRemote(Point local)
        {
            Framebuffer framebuffer = this.client?.Framebuffer;
            Rectangle bounds = this.GetDesktopBounds();
            if (framebuffer == null || bounds.IsEmpty)
                return Point.Empty;

            int x = (int)((local.X - bounds.X) * (double)framebuffer.Width / bounds.Width);
            int y = (int)((local.Y - bounds.Y) * (double)framebuffer.Height / bounds.Height);
            return new Point(Math.Max(0, Math.Min(x, framebuffer.Width - 1)), Math.Max(0, Math.Min(y, framebuffer.Height - 1)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle bounds = this.GetDesktopBounds();
            if (this.bitmap == null || bounds.IsEmpty)
            {
                e.Graphics.Clear(this.BackColor);
                return;
            }

            using (var background = new Region(this.ClientRectangle))
            {
                background.Exclude(bounds);
                using (var brush = new SolidBrush(this.BackColor))
                    e.Graphics.FillRegion(brush, background);
            }

            bool scaled = bounds.Width != this.bitmap.Width || bounds.Height != this.bitmap.Height;
            e.Graphics.InterpolationMode = scaled ? InterpolationMode.HighQualityBilinear : InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            // without mirrored edges the interpolation darkens the border of the scaled desktop
            using (var attributes = new ImageAttributes())
            {
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                e.Graphics.DrawImage(this.bitmap, bounds, 0, 0, this.bitmap.Width, this.bitmap.Height, GraphicsUnit.Pixel, attributes);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // painted by OnPaint
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            this.Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            this.Focus();
            this.buttons |= ToButtons(e.Button);
            this.SendPointer(e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            this.buttons &= ~ToButtons(e.Button);
            this.SendPointer(e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            this.SendPointer(e.Location);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // the base scrolls the control, the wheel belongs to the remote desktop
            int wheel = e.Delta > 0 ? BUTTON_WHEEL_UP : BUTTON_WHEEL_DOWN;
            int notches = Math.Max(1, Math.Abs(e.Delta) / SystemInformation.MouseWheelScrollDelta);
            for (int notch = 0; notch < notches; notch++)
            {
                this.SendPointer(e.Location, this.buttons | wheel);
                this.SendPointer(e.Location);
            }
        }

        internal static int ToButtons(MouseButtons button)
        {
            switch (button)
            {
                case MouseButtons.Left:
                    return 1;
                case MouseButtons.Middle:
                    return 2;
                case MouseButtons.Right:
                    return 4;
                default:
                    return 0;
            }
        }

        private void SendPointer(Point location)
        {
            this.SendPointer(location, this.buttons);
        }

        private void SendPointer(Point location, int mask)
        {
            if (this.client == null || this.ViewOnly)
                return;

            Point remote = this.ToRemote(location);
            this.Send(() => this.client.SendPointer(mask, remote.X, remote.Y));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (this.client == null || this.ViewOnly)
                return;

            uint keysym;
            if (KeySymbols.TryGetSpecial(e.KeyCode, out keysym))
            {
                this.pressedKeys.Add(keysym);
                this.SendKey(keysym, true);
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            // Ctrl+letter doesn't produce the letter as character
            if (e.Control && !e.Alt && KeySymbols.TryGetControlCharacter(e.KeyCode, e.Shift, out keysym))
            {
                this.SendKey(keysym, true);
                this.SendKey(keysym, false);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (this.client == null || this.ViewOnly)
                return;

            uint keysym;
            if (KeySymbols.TryGetSpecial(e.KeyCode, out keysym) && this.pressedKeys.Remove(keysym))
            {
                this.SendKey(keysym, false);
                e.Handled = true;
            }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (this.client == null || this.ViewOnly || char.IsControl(e.KeyChar))
                return;

            // AltGr is reported as Ctrl+Alt, the server would see the combination instead of the character
            bool altGr = this.pressedKeys.Contains(KeySymbols.CONTROL) && this.pressedKeys.Contains(KeySymbols.ALT);
            if (altGr)
            {
                this.SendKey(KeySymbols.CONTROL, false);
                this.SendKey(KeySymbols.ALT, false);
            }

            uint keysym = KeySymbols.FromCharacter(e.KeyChar);
            this.SendKey(keysym, true);
            this.SendKey(keysym, false);

            if (altGr)
            {
                this.SendKey(KeySymbols.ALT, true);
                this.SendKey(KeySymbols.CONTROL, true);
            }

            e.Handled = true;
        }

        private void SendKey(uint keysym, bool down)
        {
            this.Send(() => this.client.SendKey(keysym, down));
        }

        /// <summary>
        /// Lost connection is reported by the receiving thread, input is lost silently.
        /// </summary>
        private void Send(Action send)
        {
            try
            {
                send();
            }
            catch (Exception exception) when (exception is System.IO.IOException || exception is ObjectDisposedException)
            {
                Logging.Info("VNC input wasn't sent: " + exception.Message);
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            if (this.client == null || this.ViewOnly)
                return;

            string text = this.ReadClipboard();
            if (!string.IsNullOrEmpty(text) && text != this.lastClipboard)
            {
                this.lastClipboard = text;
                this.Send(() => this.client.SendClipboard(text));
            }
        }

        /// <summary>
        /// Keys released outside of the viewer would stay pressed on the server.
        /// </summary>
        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            if (this.client != null && !this.ViewOnly)
            {
                foreach (uint key in this.pressedKeys)
                    this.SendKey(key, false);
            }

            this.pressedKeys.Clear();
            this.buttons = 0;
        }

        private static string ReadLocalClipboard()
        {
            try
            {
                return Clipboard.ContainsText() ? Clipboard.GetText() : null;
            }
            catch (ExternalException)
            {
                return null;
            }
        }

        private static void WriteLocalClipboard(string text)
        {
            try
            {
                if (string.IsNullOrEmpty(text))
                    return;

                Clipboard.SetText(text);
            }
            catch (ExternalException exception)
            {
                Logging.Info("VNC clipboard wasn't copied: " + exception.Message);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.Detach();
                this.bitmap?.Dispose();
                this.bitmap = null;
            }

            base.Dispose(disposing);
        }
    }
}
