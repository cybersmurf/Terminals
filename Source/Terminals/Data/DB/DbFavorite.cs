using Terminals.Data.DB.Access;

namespace Terminals.Data.DB
{
    /// <summary>
    /// Stored values of one row in Favorites table.
    /// </summary>
    internal partial class DbFavorite : IAccessControlled
    {
        public string Name { get; set; }

        public int Port { get; set; }

        public string ServerName { get; set; }

        public bool NewWindow { get; set; }

        public string DesktopShare { get; set; }

        public string Notes { get; set; }

        /// <summary>
        /// Security identifier of the Windows account, which created the item (schema version 3).
        /// </summary>
        public string OwnerSid { get; set; }

        /// <summary>
        /// Private item is visible only to its owner (schema version 3).
        /// </summary>
        public bool IsPrivate { get; set; }

        /// <summary>
        /// Gets or sets the stamp changed by the database on each change of the row.
        /// Null, if not loaded from database yet.
        /// </summary>
        public long? Version { get; set; }

        public DbBeforeConnectExecute ExecuteBeforeConnect { get; set; }

        public DbDisplayOptions Display { get; set; }

        public DbSecurityOptions Security { get; set; }
    }
}
