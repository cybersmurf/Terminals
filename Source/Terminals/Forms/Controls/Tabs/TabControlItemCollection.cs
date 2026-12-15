using System.Collections.ObjectModel;
using System.ComponentModel;

namespace TabControl
{
    /// <summary>
    /// Pages of <see cref="TabControl"/>. Every change is reported by <see cref="CollectionChanged"/>,
    /// the owner keeps its child controls in sync with it.
    /// </summary>
    public class TabControlItemCollection : Collection<TabControlItem>
    {
        private int suspendCount;

        internal event CollectionChangeEventHandler CollectionChanged;

        /// <summary>
        /// While suspended, the owner doesn't report added and removed tabs to its listeners.
        /// The tabs are still added to and removed from the owner controls.
        /// </summary>
        public bool IsSuspended
        {
            get { return this.suspendCount > 0; }
        }

        /// <summary>
        /// Returns the tab or null, if the index is out of range.
        /// </summary>
        public new TabControlItem this[int index]
        {
            get
            {
                if (index < 0 || index >= this.Count)
                    return null;

                return base[index];
            }
        }

        public void SuspendEvents()
        {
            this.suspendCount++;
        }

        public void ResumeEvents()
        {
            if (this.suspendCount > 0)
                this.suspendCount--;
        }

        public void AddRange(TabControlItem[] items)
        {
            foreach (TabControlItem item in items)
                this.Add(item);
        }

        protected override void InsertItem(int index, TabControlItem item)
        {
            if (item == null || this.Contains(item))
                return;

            base.InsertItem(index, item);
            this.OnCollectionChanged(CollectionChangeAction.Add, item);
        }

        protected override void RemoveItem(int index)
        {
            TabControlItem item = base[index];
            base.RemoveItem(index);
            this.OnCollectionChanged(CollectionChangeAction.Remove, item);
        }

        protected override void SetItem(int index, TabControlItem item)
        {
            this.RemoveItem(index);
            this.InsertItem(index, item);
        }

        protected override void ClearItems()
        {
            for (int index = this.Count - 1; index >= 0; index--)
                this.RemoveItem(index);
        }

        /// <summary>
        /// Moves the tab to new position without removing it from the owner.
        /// </summary>
        internal void Move(TabControlItem item, int newIndex)
        {
            int oldIndex = this.IndexOf(item);
            if (oldIndex < 0 || oldIndex == newIndex)
                return;

            base.RemoveItem(oldIndex);
            base.InsertItem(newIndex, item);
            this.OnCollectionChanged(CollectionChangeAction.Refresh, item);
        }

        private void OnCollectionChanged(CollectionChangeAction action, TabControlItem item)
        {
            this.CollectionChanged?.Invoke(this, new CollectionChangeEventArgs(action, item));
        }
    }
}
