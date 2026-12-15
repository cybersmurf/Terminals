using System;

namespace Terminals.Data.DB
{
    /// <summary>
    /// Identification of the user and workstation stored with changes and connection history.
    /// </summary>
    internal static class AuditInfo
    {
        /// <summary>
        /// Gets name of the current user including the domain, e.g. "DOMAIN\user".
        /// </summary>
        internal static string UserName
        {
            get
            {
                string domain = Environment.UserDomainName;
                string user = Environment.UserName;
                return string.IsNullOrEmpty(domain) ? user : domain + "\\" + user;
            }
        }

        /// <summary>
        /// Gets name of the workstation.
        /// </summary>
        internal static string MachineName
        {
            get { return Environment.MachineName; }
        }
    }
}
