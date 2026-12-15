using System;

namespace Terminals.Data.DB
{
    /// <summary>
    /// The favorite was changed by someone else since it was loaded (its row version doesn't match).
    /// Thrown to roll back the transaction, before the user decides, which change to keep.
    /// </summary>
    internal class ConcurrentUpdateException : Exception
    {
        internal DbFavorite Favorite { get; private set; }

        internal ConcurrentUpdateException(DbFavorite favorite)
            : base(string.Format("Favorite '{0}' was changed by someone else.", favorite.Name))
        {
            this.Favorite = favorite;
        }
    }
}
