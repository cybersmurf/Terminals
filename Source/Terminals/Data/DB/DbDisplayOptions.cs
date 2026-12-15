namespace Terminals.Data.DB
{
    /// <summary>
    /// Stored values of one row in DisplayOptions table.
    /// </summary>
    internal partial class DbDisplayOptions
    {
        public int FavoriteId { get; set; }

        public int? Height { get; set; }

        public int? Width { get; set; }

        public byte? Size { get; set; }

        public byte? Colors { get; set; }
    }
}
