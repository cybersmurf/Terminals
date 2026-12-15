namespace Terminals.Data.DB.Access
{
    /// <summary>
    /// Item of the shared database, which has owner and may be private.
    /// </summary>
    internal interface IAccessControlled
    {
        /// <summary>
        /// Security identifier of the Windows account, which created the item. Empty for items
        /// created before the access control was introduced.
        /// </summary>
        string OwnerSid { get; set; }

        /// <summary>
        /// Private item is visible only to its owner.
        /// </summary>
        bool IsPrivate { get; set; }
    }
}
