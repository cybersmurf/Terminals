using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TabControl;

namespace Tests.UserInterface
{
    /// <summary>
    /// The tab control is only created, never shown, so no window appears.
    /// </summary>
    [STATestClass]
    public class TabControlTests
    {
        private TestTabControl tabs;

        private TabControlItem first;

        private TabControlItem second;

        private TabControlItem third;

        [TestInitialize]
        public void Setup()
        {
            this.tabs = new TestTabControl { Size = new Size(800, 300) };
            this.first = new TabControlItem("Charlie", null);
            this.second = new TabControlItem("Alpha", null);
            this.third = new TabControlItem("Bravo", null);
            this.tabs.AddTab(this.first);
            this.tabs.AddTab(this.second);
            this.tabs.AddTab(this.third);
        }

        [TestCleanup]
        public void Cleanup()
        {
            this.tabs.Dispose();
        }

        [TestMethod]
        public void AddTab_FirstTab_IsSelectedAndAllAreChildControls()
        {
            Assert.AreSame(this.first, this.tabs.SelectedItem);
            Assert.IsTrue(this.first.Selected);
            Assert.IsFalse(this.second.Selected);
            Assert.AreEqual(3, this.tabs.Controls.Count);
            Assert.AreEqual(DockStyle.Fill, this.second.Dock);
        }

        [TestMethod]
        public void Titles_FitIntoHeader_AreDrawnInOrder()
        {
            Assert.IsTrue(this.tabs.Items.All(item => item.IsDrawn));
            Assert.IsTrue(this.first.StripRect.Right <= this.second.StripRect.Left);
            Assert.IsTrue(this.third.StripRect.Right < this.tabs.MenuButtonBounds.Left);
            Assert.AreEqual(this.tabs.HeaderHeight + 1, this.tabs.Padding.Top, "Pages are placed under the header.");
        }

        [TestMethod]
        public void ShowTabs_Disabled_KeepsOnePixelForMouseHover()
        {
            this.tabs.ShowTabs = false;

            Assert.AreEqual(1, this.tabs.Padding.Top);
            Assert.IsFalse(this.tabs.Items.Any(item => item.IsDrawn));
        }

        [TestMethod]
        public void RemoveTab_Selected_SelectsPreviousTab()
        {
            var changes = new List<TabControlItemChangedEventArgs>();
            this.tabs.SelectedItem = this.second;
            this.tabs.TabControlItemSelectionChanged += changes.Add;

            this.tabs.RemoveTab(this.second);

            Assert.AreSame(this.first, this.tabs.SelectedItem);
            Assert.IsFalse(this.second.Selected);
            Assert.AreEqual(2, this.tabs.Controls.Count);
            Assert.IsTrue(changes.Any(change => change.ChangeType == TabControlItemChangeTypes.SelectionChanged && change.Item == this.first));
        }

        [TestMethod]
        public void RemoveTab_LastTab_SelectsNothing()
        {
            this.tabs.RemoveTab(this.first);
            this.tabs.RemoveTab(this.second);
            this.tabs.RemoveTab(this.third);

            Assert.IsNull(this.tabs.SelectedItem);
            Assert.AreEqual(0, this.tabs.Controls.Count);
        }

        [TestMethod]
        public void SelectedItem_Null_SelectsFirstTab()
        {
            this.tabs.SelectedItem = this.third;
            this.tabs.Items.Remove(this.third);

            this.tabs.SelectedItem = null;

            Assert.AreSame(this.first, this.tabs.SelectedItem);
        }

        [TestMethod]
        public void CloseTab_Cancelled_KeepsTab()
        {
            bool closed = false;
            this.tabs.TabControlItemClosing += e => e.Cancel = true;
            this.tabs.TabControlItemClosed += (sender, e) => closed = true;

            this.tabs.CloseTab(this.second);

            Assert.IsTrue(this.tabs.Items.Contains(this.second));
            Assert.AreSame(this.second, this.tabs.SelectedItem, "Closed tab is selected first.");
            Assert.IsFalse(closed);
        }

        [TestMethod]
        public void CloseTab_Confirmed_RemovesTabAndReportsIt()
        {
            TabControlItem closed = null;
            this.tabs.TabControlItemClosed += (sender, e) => closed = e.Item;

            this.tabs.CloseTab(this.third);

            Assert.AreSame(this.third, closed);
            Assert.IsFalse(this.tabs.Items.Contains(this.third));
            Assert.AreSame(this.second, this.tabs.SelectedItem);
        }

        [TestMethod]
        public void Menu_ContainsTabsSortedByTitleAndCanBeExtended()
        {
            this.tabs.MenuItemsLoaded += (sender, e) => this.tabs.Menu.Items.Add(new ToolStripSeparator());

            this.tabs.LoadMenuItems();

            ToolStripItem[] menuItems = this.tabs.Menu.Items.Cast<ToolStripItem>().ToArray();
            CollectionAssert.AreEqual(new[] { "Alpha", "Bravo", "Charlie", string.Empty }, menuItems.Select(item => item.Text ?? string.Empty).ToArray());
            Assert.AreSame(this.second, menuItems[0].Tag);
            Assert.IsTrue(((ToolStripMenuItem)menuItems[2]).Checked, "Selected tab is checked.");
        }

        [TestMethod]
        public void ClickOnTitle_SelectsTab()
        {
            this.tabs.Click(MouseButtons.Left, Center(this.third), Center(this.third));

            Assert.AreSame(this.third, this.tabs.SelectedItem);
        }

        [TestMethod]
        public void MiddleClickOnTitle_ClosesTab()
        {
            this.tabs.Click(MouseButtons.Middle, Center(this.second), Center(this.second));

            Assert.IsFalse(this.tabs.Items.Contains(this.second));
        }

        [TestMethod]
        public void ClickOnCloseButton_ClosesSelectedTab()
        {
            this.tabs.SelectedItem = this.second;
            Point close = Center(this.tabs.CloseButtonBounds);

            this.tabs.Click(MouseButtons.Left, close, close);

            Assert.IsFalse(this.tabs.Items.Contains(this.second));
        }

        [TestMethod]
        public void DragTitleOutsideHeader_DetachesTab()
        {
            TabControlItem detached = null;
            this.tabs.TabControlItemDetach += e => detached = e.Item;
            Point down = Center(this.second);

            this.tabs.Click(MouseButtons.Left, down, new Point(down.X, 150));

            Assert.AreSame(this.second, detached);
            Assert.IsTrue(this.tabs.Items.Contains(this.second), "Owner removes the detached tab itself.");
        }

        [TestMethod]
        public void DragTitleInHeader_MovesTab()
        {
            Point down = Center(this.third);
            Point drop = new Point((int)this.first.StripRect.Left + 2, down.Y);

            this.tabs.Click(MouseButtons.Left, down, drop);

            CollectionAssert.AreEqual(new[] { this.third, this.first, this.second }, this.tabs.Items.ToArray());
            Assert.AreSame(this.third, this.tabs.SelectedItem);
        }

        [TestMethod]
        public void DragTitleBehindLastTab_MovesTabToEnd()
        {
            Point down = Center(this.first);
            Point drop = new Point((int)this.third.StripRect.Right - 2, down.Y);

            this.tabs.Click(MouseButtons.Left, down, drop);

            CollectionAssert.AreEqual(new[] { this.second, this.third, this.first }, this.tabs.Items.ToArray());
        }

        [TestMethod]
        public void TitleChange_UpdatesLayout()
        {
            float before = this.first.StripRect.Width;

            this.first.Title = "Much longer title of the first tab";

            Assert.IsTrue(this.first.StripRect.Width > before);
            Assert.IsTrue(this.first.StripRect.Right <= this.second.StripRect.Left);
        }

        [TestMethod]
        public void MouseOverTitle_ReportsEnteredAndLeftTitle()
        {
            var events = new List<string>();
            this.tabs.ShowToolTipOnTitle = true;
            this.tabs.TabControlMouseOnTitle += e => events.Add("on " + e.Item.Title);
            this.tabs.TabControlMouseLeftTitle += e => events.Add("left " + e.Item.Title);

            this.tabs.Move(Center(this.first));
            this.tabs.Move(new Point(5, 200));

            CollectionAssert.AreEqual(new[] { "on Charlie", "left Charlie" }, events);
        }

        [TestMethod]
        [DataRow(2, 0, 0)]
        [DataRow(3, 0, 1)]
        [DataRow(5, 0, 3)]
        [DataRow(1, 4, 1)]
        public void FirstIndexShowing_KeepsSelectedTabVisible(int selected, int currentFirst, int expected)
        {
            int[] widths = { 100, 100, 100, 100, 100, 100 };

            int first = TabControl.TabControl.FirstIndexShowing(widths, selected, currentFirst, 310);

            Assert.AreEqual(expected, first);
        }

        [TestMethod]
        public void SelectOtherTab_KeepVisibleItem_StaysVisibleBehindSelected()
        {
            var keepVisible = new KeepVisibleTabItem("Delta");
            this.tabs.AddTab(keepVisible);
            this.tabs.SelectedItem = keepVisible;

            this.tabs.SelectedItem = this.second;

            Assert.IsTrue(keepVisible.Visible, "Remote desktop keeps drawing.");
            Assert.IsFalse(keepVisible.Selected);
            Assert.IsFalse(this.first.Visible, "Other inactive tabs are hidden.");
            Assert.IsTrue(this.second.Visible);
            Assert.AreEqual(0, this.tabs.Controls.GetChildIndex(this.second), "Selected tab is on top.");
        }

        [TestMethod]
        public void AddTab_KeepVisibleItem_IsVisibleBehindSelected()
        {
            var keepVisible = new KeepVisibleTabItem("Delta");

            this.tabs.AddTab(keepVisible);

            Assert.AreSame(this.first, this.tabs.SelectedItem);
            Assert.IsTrue(keepVisible.Visible);
            Assert.IsTrue(this.tabs.Controls.GetChildIndex(keepVisible) > this.tabs.Controls.GetChildIndex(this.first));
        }

        private static Point Center(TabControlItem item)
        {
            return Point.Round(new PointF(item.StripRect.Left + item.StripRect.Width / 2, item.StripRect.Top + item.StripRect.Height / 2));
        }

        private static Point Center(Rectangle bounds)
        {
            return new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
        }

        private class KeepVisibleTabItem : TabControlItem
        {
            public KeepVisibleTabItem(string caption)
                : base(caption, null)
            {
            }

            public override bool KeepVisibleWhenInactive
            {
                get { return true; }
            }
        }

        private class TestTabControl : TabControl.TabControl
        {
            internal void Click(MouseButtons button, Point down, Point up)
            {
                this.OnMouseDown(new MouseEventArgs(button, 1, down.X, down.Y, 0));
                if (down != up)
                    this.OnMouseMove(new MouseEventArgs(button, 0, up.X, up.Y, 0));

                this.OnMouseUp(new MouseEventArgs(button, 1, up.X, up.Y, 0));
            }

            internal void Move(Point location)
            {
                this.OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, location.X, location.Y, 0));
            }
        }
    }
}
