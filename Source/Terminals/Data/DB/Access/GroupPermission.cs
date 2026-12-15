namespace Terminals.Data.DB.Access
{
    /// <summary>
    /// One row of the GroupPermissions table: permission of a Windows account or group to a folder.
    /// Entry without GroupId applies to the whole database.
    /// </summary>
    internal class GroupPermission
    {
        public int Id { get; set; }

        public int? GroupId { get; set; }

        public string PrincipalSid { get; set; }

        /// <summary>
        /// Readable name of the account (DOMAIN\name) at the time it was added, only to show it.
        /// </summary>
        public string PrincipalName { get; set; }

        public int Permission { get; set; }

        internal PermissionLevel Level
        {
            get
            {
                if (this.Permission <= (int)PermissionLevel.None)
                    return PermissionLevel.None;

                if (this.Permission >= (int)PermissionLevel.Manage)
                    return PermissionLevel.Manage;

                return (PermissionLevel)this.Permission;
            }
        }

        public override string ToString()
        {
            return string.Format("GroupPermission:{0}={1}", this.PrincipalName ?? this.PrincipalSid, this.Level);
        }
    }

    /// <summary>
    /// Values of a group needed to resolve the permissions.
    /// </summary>
    internal class SecuredGroup
    {
        public int Id { get; set; }

        public int? ParentId { get; set; }

        public string OwnerSid { get; set; }

        public bool IsPrivate { get; set; }
    }
}
