namespace Terminals.Data.DB
{
    /// <summary>
    /// Stored values of one row in BeforeConnectExecute table.
    /// </summary>
    internal partial class DbBeforeConnectExecute
    {
        public int FavoriteId { get; set; }

        /// <summary>
        /// Stored in Enabled column.
        /// </summary>
        public bool Execute { get; set; }

        public string Command { get; set; }

        public string CommandArguments { get; set; }

        public string InitialDirectory { get; set; }

        public bool WaitForExit { get; set; }
    }
}
