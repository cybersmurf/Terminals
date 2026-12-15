using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;

namespace Terminals.Data.DB.Access
{
    /// <summary>
    /// Windows account of the current user with security identifiers of all its groups (including AD groups).
    /// The groups come from the logon token, so no LDAP query is needed.
    /// </summary>
    internal class AccessPrincipal
    {
        private static readonly Lazy<AccessPrincipal> current = new Lazy<AccessPrincipal>(CreateCurrent);

        private readonly HashSet<string> sids;

        internal AccessPrincipal(string userSid, string userName, IEnumerable<string> groupSids)
        {
            if (string.IsNullOrEmpty(userSid))
                throw new ArgumentNullException(nameof(userSid));

            this.UserSid = userSid;
            this.UserName = userName ?? string.Empty;
            this.sids = new HashSet<string>(groupSids ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            this.sids.Add(userSid);
        }

        /// <summary>
        /// Gets the account of the user running Terminals.
        /// </summary>
        internal static AccessPrincipal Current
        {
            get { return current.Value; }
        }

        internal string UserSid { get; private set; }

        internal string UserName { get; private set; }

        /// <summary>
        /// Security identifiers of the user and of all its groups.
        /// </summary>
        internal IEnumerable<string> Sids
        {
            get { return this.sids; }
        }

        /// <summary>
        /// True, if the identifier is the user or one of its groups.
        /// </summary>
        internal bool Matches(string sid)
        {
            return !string.IsNullOrEmpty(sid) && this.sids.Contains(sid);
        }

        internal bool IsUser(string sid)
        {
            return !string.IsNullOrEmpty(sid) && string.Equals(this.UserSid, sid, StringComparison.OrdinalIgnoreCase);
        }

        internal static AccessPrincipal FromWindowsIdentity(WindowsIdentity identity)
        {
            IEnumerable<string> groups = identity.Groups == null
                ? Enumerable.Empty<string>()
                : identity.Groups.OfType<SecurityIdentifier>().Select(group => group.Value);
            return new AccessPrincipal(identity.User.Value, identity.Name, groups);
        }

        private static AccessPrincipal CreateCurrent()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                return FromWindowsIdentity(identity);
            }
        }

        public override string ToString()
        {
            return string.Format("AccessPrincipal:{0}", this.UserName);
        }
    }
}
