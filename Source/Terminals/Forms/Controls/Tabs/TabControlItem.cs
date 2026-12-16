using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace TabControl
{
    /// <summary>
    /// One page of <see cref="TabControl"/>. The page itself is a panel hosting the page content,
    /// its title is painted in the header of the tab control.
    /// </summary>
    [ToolboxItem(false)]
    [DefaultProperty("Title")]
    public class TabControlItem : Panel
    {
        private string title = string.Empty;

        /// <summary>
        /// Title or other property shown in the header was changed.
        /// </summary>
        public event EventHandler Changed;

        public TabControlItem()
            : this(string.Empty, null)
        {
        }

        public TabControlItem(string caption, Control displayControl)
        {
            this.BorderStyle = BorderStyle.None;
            this.CanClose = true;
            this.ToolTipText = string.Empty;
            this.title = caption ?? string.Empty;
            if (displayControl != null)
            {
                if (this.title.Length == 0)
                    this.title = displayControl.Text;

                this.Controls.Add(displayControl);
            }
        }

        /// <summary>
        /// Gets true, if the item has to stay visible behind the selected item, when it isn't selected.
        /// Some content, like remote desktop, stops drawing, when hidden.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public virtual bool KeepVisibleWhenInactive
        {
            get { return false; }
        }

        [DefaultValue("")]
        public string Title
        {
            get { return this.title; }
            set
            {
                string newTitle = value ?? string.Empty;
                if (this.title == newTitle)
                    return;

                this.title = newTitle;
                this.OnChanged();
            }
        }

        [DefaultValue("")]
        public string ToolTipText { get; set; }

        /// <summary>
        /// The tab can be closed by the user.
        /// </summary>
        [DefaultValue(true)]
        public bool CanClose { get; set; }

        /// <summary>
        /// The tab is currently selected in its tab control.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Selected { get; internal set; }

        /// <summary>
        /// The tab title fits into the header and is painted.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsDrawn { get; internal set; }

        /// <summary>
        /// Bounds of the title in the header, in client coordinates of the tab control.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public RectangleF StripRect { get; internal set; }

        internal bool LocationIsInTitle(Point location)
        {
            return this.IsDrawn && this.StripRect.Contains(location);
        }

        protected virtual void OnChanged()
        {
            this.Changed?.Invoke(this, EventArgs.Empty);
        }

        public override string ToString()
        {
            return "TabControlItem:" + this.Title;
        }
    }
}
