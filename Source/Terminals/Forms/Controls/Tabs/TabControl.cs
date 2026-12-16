using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TabControl
{
    /// <summary>
    /// Tab control with tab titles in the header, the tabs menu and the close button.
    /// Selected page fills the rest of the control, other pages are hidden.
    /// A tab can be moved by dragging its title; dropping it outside the header detaches it.
    /// Middle click on the title closes the tab.
    /// </summary>
    [DefaultEvent("TabControlItemSelectionChanged")]
    [DefaultProperty("Items")]
    public class TabControl : Panel, ISupportInitialize
    {
        private const int HEADER_PADDING = 8;
        private const int TAB_SPACING = 2;
        private const int TITLE_PADDING = 10;
        private const int MAX_TAB_WIDTH = 200;
        private const int DRAG_TOLERANCE = 5;

        private readonly TabControlItemCollection items = new TabControlItemCollection();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private TabControlItem selectedItem;
        private bool showTabs = true;
        private bool showBorder = true;
        private bool alwaysShowClose = true;
        private bool menuOpen;
        private bool initializing;

        /// <summary>
        /// Index of the first tab shown in the header, when all tabs don't fit.
        /// </summary>
        private int firstShownIndex;

        private Rectangle menuButton;
        private Rectangle closeButton;
        private bool mouseOnMenuButton;
        private bool mouseOnCloseButton;
        private bool mouseDownOnMenuButton;
        private bool mouseDownOnCloseButton;
        private TabControlItem tabAtMouseDown;
        private Point mouseDownLocation;
        private bool dragging;
        private TabControlItem titleUnderMouse;

        public event TabControlItemChangedHandler TabControlItemSelectionChanged;

        public event TabControlItemClosingHandler TabControlItemClosing;

        public event TabControlItemClosedHandler TabControlItemClosed;

        /// <summary>
        /// Tab title was dragged and dropped outside of the header.
        /// </summary>
        public event TabControlItemChangedHandler TabControlItemDetach;

        public event TabControlMouseOnTitleHandler TabControlMouseOnTitle;

        public event TabControlMouseLeftTitleHandler TabControlMouseLeftTitle;

        /// <summary>
        /// Tabs menu was filled with the tabs and can be extended before it is shown.
        /// </summary>
        public event EventHandler MenuItemsLoaded;

        public TabControl()
        {
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                          ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                          ControlStyles.Selectable, true);
            this.items.CollectionChanged += this.OnItemsChanged;
            this.menu.ItemClicked += this.OnMenuItemClicked;
            this.menu.VisibleChanged += this.OnMenuVisibleChanged;
            this.Size = new Size(350, 200);
            this.UpdateLayout();
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TabControlItemCollection Items
        {
            get { return this.items; }
        }

        /// <summary>
        /// Selected tab. Assigning null selects the first tab, if there is any.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TabControlItem SelectedItem
        {
            get { return this.selectedItem; }
            set
            {
                if (value == null)
                    value = this.items[0];
                else if (!this.items.Contains(value))
                    return;

                if (this.selectedItem == value)
                    return;

                this.ChangeSelection(value);
            }
        }

        [DefaultValue(true)]
        public bool ShowTabs
        {
            get { return this.showTabs; }
            set
            {
                if (this.showTabs == value)
                    return;

                this.showTabs = value;
                this.UpdateLayout();
            }
        }

        [DefaultValue(true)]
        public bool ShowBorder
        {
            get { return this.showBorder; }
            set
            {
                if (this.showBorder == value)
                    return;

                this.showBorder = value;
                this.UpdateLayout();
            }
        }

        /// <summary>
        /// Close button is shown also, when the selected tab can't be closed.
        /// </summary>
        [DefaultValue(true)]
        public bool AlwaysShowClose
        {
            get { return this.alwaysShowClose; }
            set
            {
                this.alwaysShowClose = value;
                this.Invalidate();
            }
        }

        /// <summary>
        /// Mouse movement over tab titles is reported by <see cref="TabControlMouseOnTitle"/>.
        /// </summary>
        [DefaultValue(false)]
        public bool ShowToolTipOnTitle { get; set; }

        /// <summary>
        /// Menu with all tabs shown by the menu button in the header.
        /// </summary>
        [Browsable(false)]
        public ContextMenuStrip Menu
        {
            get { return this.menu; }
        }

        [Browsable(false)]
        public bool MenuOpen
        {
            get { return this.menuOpen; }
        }

        /// <summary>
        /// Height of the header with tab titles, derived from the font, so it follows the DPI.
        /// </summary>
        internal int HeaderHeight
        {
            get { return this.Font.Height + HEADER_PADDING; }
        }

        internal Rectangle MenuButtonBounds
        {
            get { return this.menuButton; }
        }

        internal Rectangle CloseButtonBounds
        {
            get { return this.closeButton; }
        }

        public void AddTab(TabControlItem tabItem)
        {
            this.items.Add(tabItem);
        }

        /// <summary>
        /// Removes the tab without asking. If it was selected, the previous tab is selected.
        /// </summary>
        public void RemoveTab(TabControlItem tabItem)
        {
            int index = this.items.IndexOf(tabItem);
            if (index < 0)
                return;

            bool wasSelected = tabItem == this.selectedItem;
            this.items.Remove(tabItem);
            if (wasSelected)
            {
                TabControlItem next = this.items[index - 1] ?? this.items[0];
                this.ChangeSelection(next);
            }
        }

        /// <summary>
        /// Selects the tab and closes it, if <see cref="TabControlItemClosing"/> doesn't cancel it.
        /// </summary>
        public void CloseTab(TabControlItem tabItem)
        {
            if (tabItem == null || !this.items.Contains(tabItem))
                return;

            this.SelectedItem = tabItem;
            var closing = new TabControlItemClosingEventArgs(tabItem);
            this.TabControlItemClosing?.Invoke(closing);
            if (closing.Cancel || !tabItem.CanClose || !this.items.Contains(tabItem))
                return;

            this.RemoveTab(tabItem);
            this.TabControlItemClosed?.Invoke(this, new TabControlItemClosedEventArgs { Item = tabItem });
        }

        public TabControlItem GetTabItemByPoint(Point location)
        {
            foreach (TabControlItem item in this.items)
            {
                if (item.LocationIsInTitle(location))
                    return item;
            }

            return null;
        }

        public void BeginInit()
        {
            this.initializing = true;
        }

        public void EndInit()
        {
            this.initializing = false;
            this.UpdateLayout();
        }

        /// <summary>
        /// Fills the tabs menu sorted by title, lets listeners extend it and shows it under the menu button.
        /// </summary>
        internal void ShowTabsMenu()
        {
            this.LoadMenuItems();
            if (this.menu.Items.Count == 0)
                return;

            this.menuOpen = true;
            this.menu.Show(this, new Point(this.menuButton.Left, this.menuButton.Bottom + 2));
        }

        internal void LoadMenuItems()
        {
            this.menu.Items.Clear();
            var menuItems = new List<ToolStripMenuItem>();
            foreach (TabControlItem item in this.items)
            {
                var menuItem = new ToolStripMenuItem(item.Title) { Tag = item, Checked = item == this.selectedItem };
                menuItems.Add(menuItem);
            }

            menuItems.Sort((x, y) => string.Compare(x.Text, y.Text, StringComparison.CurrentCulture));
            this.menu.Items.AddRange(menuItems.ToArray());
            this.MenuItemsLoaded?.Invoke(this, EventArgs.Empty);
        }

        private void ChangeSelection(TabControlItem newSelected)
        {
            this.selectedItem = newSelected;
            this.SuspendLayout();
            foreach (TabControlItem item in this.items)
            {
                bool selected = item == newSelected;
                item.Selected = selected;
                item.Visible = selected || item.KeepVisibleWhenInactive;
            }

            if (newSelected != null)
                newSelected.BringToFront();

            this.ResumeLayout();
            this.UpdateLayout();
            this.TabControlItemSelectionChanged?.Invoke(new TabControlItemChangedEventArgs(newSelected, TabControlItemChangeTypes.SelectionChanged));
        }

        private void OnItemsChanged(object sender, CollectionChangeEventArgs e)
        {
            var item = (TabControlItem)e.Element;
            switch (e.Action)
            {
                case CollectionChangeAction.Add:
                    this.AddItemControl(item);
                    this.NotifyItemChanged(item, TabControlItemChangeTypes.Added);
                    break;
                case CollectionChangeAction.Remove:
                    this.RemoveItemControl(item);
                    this.NotifyItemChanged(item, TabControlItemChangeTypes.Removed);
                    break;
            }

            this.UpdateLayout();
        }

        private void AddItemControl(TabControlItem item)
        {
            item.Dock = DockStyle.Fill;
            item.Changed += this.OnItemChanged;
            bool select = this.selectedItem == null;
            item.Visible = select || item.KeepVisibleWhenInactive;
            // added control is the last in z-order, so it stays behind the selected item
            this.Controls.Add(item);
            if (select)
                this.ChangeSelection(item);
        }

        private void RemoveItemControl(TabControlItem item)
        {
            item.Changed -= this.OnItemChanged;
            item.Selected = false;
            item.IsDrawn = false;
            if (item == this.titleUnderMouse)
                this.titleUnderMouse = null;

            if (item == this.selectedItem)
                this.selectedItem = null;

            // the tab may be already moved to other tab control
            if (item.Parent == this)
                this.Controls.Remove(item);
        }

        private void NotifyItemChanged(TabControlItem item, TabControlItemChangeTypes changeType)
        {
            if (!this.items.IsSuspended)
                this.TabControlItemSelectionChanged?.Invoke(new TabControlItemChangedEventArgs(item, changeType));
        }

        private void OnItemChanged(object sender, EventArgs e)
        {
            this.UpdateLayout();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            this.UpdateLayout();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            this.UpdateLayout();
        }

        /// <summary>
        /// Computes the header buttons and tab titles bounds and the space left for the pages.
        /// </summary>
        private void UpdateLayout()
        {
            if (this.initializing)
                return;

            int border = this.showBorder ? 1 : 0;
            // without tabs keep one pixel, so mouse hover can show the tabs again
            int top = this.showTabs ? this.HeaderHeight + 1 : 1;
            this.Padding = new Padding(border, top, border, border);

            int headerHeight = this.HeaderHeight;
            int buttonSize = headerHeight - 6;
            int width = this.ClientSize.Width;
            this.closeButton = new Rectangle(width - buttonSize - 4, 3, buttonSize, buttonSize);
            this.menuButton = new Rectangle(this.closeButton.Left - buttonSize - 2, 3, buttonSize, buttonSize);
            this.LayoutTitles(this.menuButton.Left - 4);
            this.Invalidate();
        }

        private void LayoutTitles(int right)
        {
            int selectedIndex = this.items.IndexOf(this.selectedItem);
            int[] widths = this.MeasureTitles();
            this.firstShownIndex = Math.Min(this.firstShownIndex, Math.Max(0, this.items.Count - 1));
            if (selectedIndex >= 0)
                this.firstShownIndex = FirstIndexShowing(widths, selectedIndex, this.firstShownIndex, right - 4);

            int x = 4;
            for (int index = 0; index < this.items.Count; index++)
            {
                TabControlItem item = this.items[index];
                bool shown = this.showTabs && index >= this.firstShownIndex && x + widths[index] <= right;
                item.IsDrawn = shown;
                if (shown)
                {
                    item.StripRect = new RectangleF(x, 3, widths[index], this.HeaderHeight - 3);
                    x += widths[index] + TAB_SPACING;
                }
                else
                {
                    item.StripRect = RectangleF.Empty;
                }
            }
        }

        /// <summary>
        /// Returns the first tab index, from which the tabs fit into the available width including the selected tab.
        /// </summary>
        internal static int FirstIndexShowing(int[] widths, int selectedIndex, int currentFirst, int available)
        {
            int first = Math.Min(currentFirst, selectedIndex);
            while (first < selectedIndex && SpanWidth(widths, first, selectedIndex) > available)
                first++;

            return first;
        }

        private static int SpanWidth(int[] widths, int first, int last)
        {
            int width = 0;
            for (int index = first; index <= last; index++)
                width += widths[index] + TAB_SPACING;

            return width;
        }

        private int[] MeasureTitles()
        {
            var widths = new int[this.items.Count];
            using (var bold = new Font(this.Font, FontStyle.Bold))
            {
                for (int index = 0; index < widths.Length; index++)
                {
                    Size text = TextRenderer.MeasureText(this.items[index].Title, bold);
                    widths[index] = Math.Min(text.Width + 2 * TITLE_PADDING, MAX_TAB_WIDTH);
                }
            }

            return widths;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics graphics = e.Graphics;
            Color line = Blend(this.BackColor, this.ForeColor, 0.35f);
            if (this.showBorder)
            {
                using (var pen = new Pen(line))
                    graphics.DrawRectangle(pen, 0, 0, this.ClientSize.Width - 1, this.ClientSize.Height - 1);
            }

            if (!this.showTabs)
                return;

            int headerBottom = this.HeaderHeight;
            using (var pen = new Pen(line))
                graphics.DrawLine(pen, 0, headerBottom, this.ClientSize.Width, headerBottom);

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (TabControlItem item in this.items)
            {
                if (item.IsDrawn && item != this.selectedItem)
                    this.DrawTab(graphics, item, false);
            }

            if (this.selectedItem != null && this.selectedItem.IsDrawn)
                this.DrawTab(graphics, this.selectedItem, true);

            graphics.SmoothingMode = SmoothingMode.Default;
            if (this.items.Count > 0)
                this.DrawMenuButton(graphics);

            if (this.alwaysShowClose || (this.selectedItem != null && this.selectedItem.CanClose))
                this.DrawCloseButton(graphics);
        }

        private void DrawTab(Graphics graphics, TabControlItem item, bool selected)
        {
            RectangleF bounds = item.StripRect;
            Color fill = selected ? this.SelectedTabColor() : Blend(this.BackColor, this.ForeColor, 0.08f);
            Color line = Blend(this.BackColor, this.ForeColor, 0.35f);
            using (GraphicsPath path = CreateTabPath(bounds, selected))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(line))
            {
                graphics.FillPath(brush, path);
                graphics.DrawPath(pen, path);
            }

            if (selected)
            {
                // the selected tab is connected with the page under the header line
                using (var pen = new Pen(fill))
                    graphics.DrawLine(pen, bounds.Left + 1, this.HeaderHeight, bounds.Right - 1, this.HeaderHeight);
            }

            Rectangle textBounds = Rectangle.Round(bounds);
            textBounds.Inflate(-TITLE_PADDING / 2, 0);
            const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                          TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            if (selected)
            {
                using (var bold = new Font(this.Font, FontStyle.Bold))
                    TextRenderer.DrawText(graphics, item.Title, bold, textBounds, this.ForeColor, flags);
            }
            else
            {
                TextRenderer.DrawText(graphics, item.Title, this.Font, textBounds, this.ForeColor, flags);
            }
        }

        private static GraphicsPath CreateTabPath(RectangleF bounds, bool selected)
        {
            const float radius = 3;
            float top = selected ? bounds.Top - 1 : bounds.Top;
            var path = new GraphicsPath();
            path.AddLine(bounds.Left, bounds.Bottom, bounds.Left, top + radius);
            path.AddArc(bounds.Left, top, 2 * radius, 2 * radius, 180, 90);
            path.AddArc(bounds.Right - 2 * radius, top, 2 * radius, 2 * radius, 270, 90);
            path.AddLine(bounds.Right, top + radius, bounds.Right, bounds.Bottom);
            return path;
        }

        private void DrawMenuButton(Graphics graphics)
        {
            this.DrawButtonBackground(graphics, this.menuButton, this.mouseOnMenuButton || this.menuOpen);
            int size = Math.Max(3, this.menuButton.Width / 4);
            int centerX = this.menuButton.Left + this.menuButton.Width / 2;
            int centerY = this.menuButton.Top + this.menuButton.Height / 2;
            var arrow = new[]
            {
                new Point(centerX - size, centerY - size / 2),
                new Point(centerX + size + 1, centerY - size / 2),
                new Point(centerX, centerY + size / 2 + 1)
            };
            using (var brush = new SolidBrush(this.ForeColor))
                graphics.FillPolygon(brush, arrow);
        }

        private void DrawCloseButton(Graphics graphics)
        {
            this.DrawButtonBackground(graphics, this.closeButton, this.mouseOnCloseButton);
            Rectangle cross = this.closeButton;
            int inset = Math.Max(3, cross.Width / 3);
            cross.Inflate(-inset, -inset);
            using (var pen = new Pen(this.ForeColor, Math.Max(1.5f, this.Font.Height / 10f)))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.DrawLine(pen, cross.Left, cross.Top, cross.Right, cross.Bottom);
                graphics.DrawLine(pen, cross.Left, cross.Bottom, cross.Right, cross.Top);
                graphics.SmoothingMode = SmoothingMode.Default;
            }
        }

        private void DrawButtonBackground(Graphics graphics, Rectangle bounds, bool highlighted)
        {
            if (!highlighted)
                return;

            using (var brush = new SolidBrush(Blend(this.BackColor, this.ForeColor, 0.15f)))
                graphics.FillRectangle(brush, bounds);
        }

        private Color SelectedTabColor()
        {
            bool dark = this.BackColor.GetBrightness() < 0.5f;
            return dark ? Blend(this.BackColor, this.ForeColor, 0.2f) : SystemColors.Window;
        }

        private static Color Blend(Color background, Color foreground, float amount)
        {
            int Mix(int back, int fore) => (int)Math.Round(back + (fore - back) * amount);
            return Color.FromArgb(Mix(background.R, foreground.R), Mix(background.G, foreground.G), Mix(background.B, foreground.B));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            this.mouseDownLocation = e.Location;
            this.dragging = false;
            this.tabAtMouseDown = null;
            this.mouseDownOnMenuButton = false;
            this.mouseDownOnCloseButton = false;
            if (this.showTabs && e.Button == MouseButtons.Left)
            {
                this.mouseDownOnMenuButton = this.items.Count > 0 && this.menuButton.Contains(e.Location);
                this.mouseDownOnCloseButton = this.CloseButtonVisible && this.closeButton.Contains(e.Location);
                this.tabAtMouseDown = this.GetTabItemByPoint(e.Location);
            }

            if (!this.mouseDownOnMenuButton && !this.mouseDownOnCloseButton && this.tabAtMouseDown == null)
                base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            this.UpdateButtonHighlight(e.Location);
            this.UpdateTitleUnderMouse(e.Location);
            if (this.tabAtMouseDown != null && e.Button == MouseButtons.Left)
            {
                if (!this.dragging && this.MovedOutOfTolerance(e.Location))
                    this.dragging = true;

                if (this.dragging)
                    this.Cursor = this.IsOutsideHeader(e.Location) ? Cursors.SizeAll : Cursors.SizeWE;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool handled = false;
            try
            {
                if (e.Button == MouseButtons.Middle && this.showTabs)
                {
                    TabControlItem middleClicked = this.GetTabItemByPoint(e.Location);
                    if (middleClicked != null)
                    {
                        this.CloseTab(middleClicked);
                        handled = true;
                    }
                }
                else if (this.mouseDownOnCloseButton)
                {
                    handled = true;
                    if (this.closeButton.Contains(e.Location))
                        this.CloseTab(this.selectedItem);
                }
                else if (this.mouseDownOnMenuButton)
                {
                    handled = true;
                    if (this.menuButton.Contains(e.Location))
                        this.ShowTabsMenu();
                }
                else if (this.tabAtMouseDown != null)
                {
                    handled = true;
                    this.HandleTabMouseUp(e.Location);
                }
            }
            finally
            {
                this.tabAtMouseDown = null;
                this.dragging = false;
                this.mouseDownOnMenuButton = false;
                this.mouseDownOnCloseButton = false;
                this.Cursor = Cursors.Default;
            }

            if (!handled)
                base.OnMouseUp(e);
        }

        private void HandleTabMouseUp(Point location)
        {
            TabControlItem dragged = this.tabAtMouseDown;
            if (!this.dragging)
            {
                this.SelectedItem = dragged;
                return;
            }

            if (this.IsOutsideHeader(location))
            {
                this.TabControlItemDetach?.Invoke(new TabControlItemChangedEventArgs(dragged, TabControlItemChangeTypes.Changed));
                return;
            }

            this.MoveTab(dragged, location.X);
        }

        /// <summary>
        /// Moves the tab before the first shown tab, whose centre is right from the drop location.
        /// </summary>
        internal void MoveTab(TabControlItem dragged, int dropX)
        {
            // right from all tabs means after the last one
            int newIndex = this.items.Count;
            for (int index = 0; index < this.items.Count; index++)
            {
                TabControlItem item = this.items[index];
                if (item.IsDrawn && dropX < item.StripRect.Left + item.StripRect.Width / 2)
                {
                    newIndex = index;
                    break;
                }
            }

            if (this.items.IndexOf(dragged) < newIndex)
                newIndex--;

            this.items.Move(dragged, Math.Max(0, newIndex));
            this.SelectedItem = dragged;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            this.UpdateButtonHighlight(new Point(-1, -1));
            this.UpdateTitleUnderMouse(new Point(-1, -1));
        }

        private bool CloseButtonVisible
        {
            get { return this.alwaysShowClose || (this.selectedItem != null && this.selectedItem.CanClose); }
        }

        private void UpdateButtonHighlight(Point location)
        {
            bool onMenu = this.showTabs && this.menuButton.Contains(location);
            bool onClose = this.showTabs && this.closeButton.Contains(location);
            if (onMenu == this.mouseOnMenuButton && onClose == this.mouseOnCloseButton)
                return;

            this.mouseOnMenuButton = onMenu;
            this.mouseOnCloseButton = onClose;
            this.Invalidate(Rectangle.Union(this.menuButton, this.closeButton));
        }

        private void UpdateTitleUnderMouse(Point location)
        {
            TabControlItem item = this.showTabs ? this.GetTabItemByPoint(location) : null;
            if (this.titleUnderMouse != null && this.titleUnderMouse != item)
            {
                TabControlItem left = this.titleUnderMouse;
                this.titleUnderMouse = null;
                this.TabControlMouseLeftTitle?.Invoke(new TabControlMouseOnTitleEventArgs(left, location));
            }

            if (item != null && this.ShowToolTipOnTitle)
            {
                this.titleUnderMouse = item;
                this.TabControlMouseOnTitle?.Invoke(new TabControlMouseOnTitleEventArgs(item, location));
            }
        }

        private bool MovedOutOfTolerance(Point location)
        {
            return Math.Abs(location.X - this.mouseDownLocation.X) > DRAG_TOLERANCE ||
                   Math.Abs(location.Y - this.mouseDownLocation.Y) > DRAG_TOLERANCE;
        }

        private bool IsOutsideHeader(Point location)
        {
            bool outsideY = location.Y < -DRAG_TOLERANCE || location.Y > this.HeaderHeight + DRAG_TOLERANCE;
            bool outsideX = location.X < -DRAG_TOLERANCE || location.X > this.ClientSize.Width + DRAG_TOLERANCE;
            return outsideY || outsideX;
        }

        private void OnMenuItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            var clicked = e.ClickedItem.Tag as TabControlItem;
            if (clicked != null)
                this.SelectedItem = clicked;
        }

        private void OnMenuVisibleChanged(object sender, EventArgs e)
        {
            if (!this.menu.Visible)
            {
                this.menuOpen = false;
                this.Invalidate(this.menuButton);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                this.menu.Dispose();

            base.Dispose(disposing);
        }
    }
}
