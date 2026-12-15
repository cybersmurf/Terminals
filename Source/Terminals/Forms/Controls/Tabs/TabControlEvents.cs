using System;
using System.Drawing;

namespace TabControl
{
    /// <summary>
    /// What happened with the tab reported by <see cref="TabControl.TabControlItemSelectionChanged"/>.
    /// </summary>
    public enum TabControlItemChangeTypes
    {
        Added,
        Removed,
        Changed,
        SelectionChanged
    }

    public class TabControlItemChangedEventArgs : EventArgs
    {
        public TabControlItemChangedEventArgs(TabControlItem item, TabControlItemChangeTypes changeType)
        {
            this.Item = item;
            this.ChangeType = changeType;
        }

        public TabControlItem Item { get; private set; }

        public TabControlItemChangeTypes ChangeType { get; private set; }
    }

    public class TabControlItemClosingEventArgs : EventArgs
    {
        public TabControlItemClosingEventArgs(TabControlItem item)
        {
            this.Item = item;
        }

        public TabControlItem Item { get; set; }

        /// <summary>
        /// Set to true to keep the tab open.
        /// </summary>
        public bool Cancel { get; set; }
    }

    public class TabControlItemClosedEventArgs : EventArgs
    {
        public TabControlItem Item { get; set; }
    }

    public class TabControlMouseOnTitleEventArgs : EventArgs
    {
        public TabControlMouseOnTitleEventArgs(TabControlItem item, Point location)
        {
            this.Item = item;
            this.Location = location;
        }

        public TabControlItem Item { get; private set; }

        /// <summary>
        /// Mouse position in client coordinates of the tab control.
        /// </summary>
        public Point Location { get; private set; }
    }

    public delegate void TabControlItemChangedHandler(TabControlItemChangedEventArgs e);

    public delegate void TabControlItemClosingHandler(TabControlItemClosingEventArgs e);

    public delegate void TabControlItemClosedHandler(object sender, TabControlItemClosedEventArgs e);

    public delegate void TabControlMouseOnTitleHandler(TabControlMouseOnTitleEventArgs e);

    public delegate void TabControlMouseLeftTitleHandler(TabControlMouseOnTitleEventArgs e);
}
