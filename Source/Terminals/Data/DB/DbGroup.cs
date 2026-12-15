namespace Terminals.Data.DB
{
    /// <summary>
    /// Stored values of one row in Groups table.
    /// </summary>
    internal partial class DbGroup
    {
        public DbGroup()
        {
        }

        public int Id { get; set; }

        public string Name { get; set; }
    }
}
