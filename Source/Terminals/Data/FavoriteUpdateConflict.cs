using System;

namespace Terminals.Data
{
    /// <summary>
    /// How to finish update of favorite, which was changed by someone else in the meantime.
    /// </summary>
    internal enum UpdateConflictResolution
    {
        /// <summary>
        /// Save my changes, the changes made by someone else are lost.
        /// </summary>
        Overwrite,

        /// <summary>
        /// Throw away my changes and load the stored favorite.
        /// </summary>
        Discard
    }

    /// <summary>
    /// The favorite to update and its currently stored state, which was changed by someone else.
    /// Event handler decides by setting the <see cref="Resolution"/>, default is to overwrite.
    /// </summary>
    internal class FavoriteUpdateConflict : EventArgs
    {
        /// <summary>
        /// Gets the favorite with my changes.
        /// </summary>
        internal IFavorite Favorite { get; set; }

        public string Name { get; set; }

        public string Protocol { get; set; }

        public string ServerName { get; set; }

        public int Port { get; set; }

        public string Notes { get; set; }

        /// <summary>
        /// Gets or sets the time in UTC of the last change, null if the database doesn't support the audit.
        /// </summary>
        public DateTime? ModifiedAt { get; set; }

        public string ModifiedBy { get; set; }

        public string ModifiedFrom { get; set; }

        internal UpdateConflictResolution Resolution { get; set; }

        public override string ToString()
        {
            return string.Format("FavoriteUpdateConflict:{0},ModifiedBy={1}", this.Name, this.ModifiedBy);
        }
    }
}
