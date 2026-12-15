using Terminals.Data.DB.Access;

namespace Terminals.Data.DB
{
    /// <summary>
    /// Stored values of one row in Groups table.
    /// </summary>
    internal partial class DbGroup : IAccessControlled
    {
        public DbGroup()
        {
        }

        public int Id { get; set; }

        public string Name { get; set; }

        /// <summary>
        /// Security identifier of the Windows account, which created the item (schema version 3).
        /// </summary>
        public string OwnerSid { get; set; }

        /// <summary>
        /// Private item is visible only to its owner (schema version 3).
        /// </summary>
        public bool IsPrivate { get; set; }

        /// <summary>
        /// Parent stored in database. It differs from the shown parent, if the stored parent is hidden for the user.
        /// </summary>
        internal int? StoredParentId { get; set; }

        /// <summary>
        /// Identifier of the parent shown to the user, when the group was loaded.
        /// </summary>
        internal int? LoadedParentId { get; set; }
    }
}
