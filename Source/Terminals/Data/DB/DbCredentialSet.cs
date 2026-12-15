using Terminals.Data.DB.Access;

namespace Terminals.Data.DB
{
    /// <summary>
    /// Stored credential set, row in Credentials table joined with its CredentialBase row.
    /// </summary>
    internal partial class DbCredentialSet : DbCredentialBase, IAccessControlled
    {
        public string Name { get; set; }

        /// <summary>
        /// Security identifier of the Windows account, which created the item (schema version 3).
        /// </summary>
        public string OwnerSid { get; set; }

        /// <summary>
        /// Private item is visible only to its owner (schema version 3).
        /// </summary>
        public bool IsPrivate { get; set; }
    }
}
