namespace Terminals.Data.DB
{
    /// <summary>
    /// Stored values of one row in Favorites table.
    /// </summary>
    internal partial class DbFavorite
    {
        public string Name { get; set; }

        public int Port { get; set; }

        public string ServerName { get; set; }

        public bool NewWindow { get; set; }

        public string DesktopShare { get; set; }

        public string Notes { get; set; }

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
