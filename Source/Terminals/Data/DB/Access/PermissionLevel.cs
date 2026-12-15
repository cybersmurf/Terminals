namespace Terminals.Data.DB.Access
{
    /// <summary>
    /// Permission of an account to a folder (group) or to the whole database. Higher level includes the lower ones.
    /// Stored as number in the GroupPermissions table.
    /// </summary>
    internal enum PermissionLevel
    {
        /// <summary>
        /// The folder and its connections aren't visible.
        /// </summary>
        None = 0,

        /// <summary>
        /// Sees the folder and connects to its connections.
        /// </summary>
        Read = 1,

        /// <summary>
        /// Also adds, changes and deletes connections in the folder.
        /// </summary>
        Edit = 2,

        /// <summary>
        /// Also creates, renames and deletes subfolders and changes permissions of the folder.
        /// </summary>
        Manage = 3
    }
}
