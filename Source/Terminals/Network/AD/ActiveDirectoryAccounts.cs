using System;
using System.Collections.Generic;
using System.DirectoryServices;
using System.Linq;
using System.Security.Principal;
using System.Text;

namespace Terminals.Network
{
    /// <summary>
    /// User or group found in Active Directory.
    /// </summary>
    internal class DirectoryAccount
    {
        internal string Sid { get; set; }

        /// <summary>
        /// DOMAIN\name used to show and resolve the account.
        /// </summary>
        internal string Name { get; set; }

        internal string DisplayName { get; set; }

        internal bool IsGroup { get; set; }

        public override string ToString()
        {
            string kind = this.IsGroup ? "group" : "user";
            if (string.IsNullOrEmpty(this.DisplayName) || string.Equals(this.DisplayName, this.Name, StringComparison.OrdinalIgnoreCase))
                return string.Format("{0} ({1})", this.Name, kind);

            return string.Format("{0} - {1} ({2})", this.Name, this.DisplayName, kind);
        }
    }

    /// <summary>
    /// Searches users and groups in the domain of the current user by ambiguous name resolution
    /// (account name, display name, first or last name, e-mail prefix).
    /// </summary>
    internal static class ActiveDirectoryAccounts
    {
        internal const int MAX_RESULTS = 50;

        private static readonly TimeSpan timeout = TimeSpan.FromSeconds(15);

        /// <summary>
        /// Builds LDAP filter for users and groups matching the text. Special characters are escaped (RFC 4515).
        /// </summary>
        internal static string CreateFilter(string text)
        {
            string escaped = EscapeFilterValue((text ?? string.Empty).Trim());
            return string.Format("(&(|(&(objectCategory=person)(objectClass=user))(objectCategory=group))(anr={0}))", escaped);
        }

        internal static string EscapeFilterValue(string value)
        {
            var escaped = new StringBuilder(value.Length);
            foreach (char character in value)
            {
                switch (character)
                {
                    case '\\':
                        escaped.Append(@"\5c");
                        break;
                    case '*':
                        escaped.Append(@"\2a");
                        break;
                    case '(':
                        escaped.Append(@"\28");
                        break;
                    case ')':
                        escaped.Append(@"\29");
                        break;
                    case '\0':
                        escaped.Append(@"\00");
                        break;
                    default:
                        escaped.Append(character);
                        break;
                }
            }

            return escaped.ToString();
        }

        /// <summary>
        /// Finds users and groups in the current domain. Returns empty list, if nothing was found.
        /// </summary>
        /// <exception cref="InvalidOperationException">The domain isn't available (computer outside of domain, network error).</exception>
        internal static List<DirectoryAccount> Search(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return new List<DirectoryAccount>();

            try
            {
                return SearchDomain(text);
            }
            catch (System.Runtime.InteropServices.COMException exception) // includes DirectoryServicesCOMException
            {
                throw new InvalidOperationException("Active Directory isn't available: " + exception.Message, exception);
            }
        }

        private static List<DirectoryAccount> SearchDomain(string text)
        {
            using (var root = new DirectoryEntry())
            using (var searcher = new DirectorySearcher(root))
            {
                searcher.Filter = CreateFilter(text);
                searcher.SizeLimit = MAX_RESULTS;
                searcher.ClientTimeout = timeout;
                searcher.ServerTimeLimit = timeout;
                searcher.PropertiesToLoad.AddRange(new[] { "objectSid", "sAMAccountName", "displayName", "objectClass" });

                using (SearchResultCollection results = searcher.FindAll())
                {
                    return results.Cast<SearchResult>()
                        .Select(ToAccount)
                        .Where(account => account != null)
                        .OrderBy(account => account.IsGroup)
                        .ThenBy(account => account.Name, StringComparer.CurrentCultureIgnoreCase)
                        .ToList();
                }
            }
        }

        private static DirectoryAccount ToAccount(SearchResult result)
        {
            var sidBytes = FirstValue(result, "objectSid") as byte[];
            if (sidBytes == null)
                return null;

            var sid = new SecurityIdentifier(sidBytes, 0);
            string accountName = FirstValue(result, "sAMAccountName") as string;
            return new DirectoryAccount
            {
                Sid = sid.Value,
                Name = TranslateToName(sid) ?? accountName ?? sid.Value,
                DisplayName = FirstValue(result, "displayName") as string,
                IsGroup = result.Properties["objectClass"].Cast<object>()
                    .Any(value => string.Equals(value as string, "group", StringComparison.OrdinalIgnoreCase))
            };
        }

        private static object FirstValue(SearchResult result, string property)
        {
            ResultPropertyValueCollection values = result.Properties[property];
            return values != null && values.Count > 0 ? values[0] : null;
        }

        private static string TranslateToName(SecurityIdentifier sid)
        {
            try
            {
                return ((NTAccount)sid.Translate(typeof(NTAccount))).Value;
            }
            catch (SystemException)
            {
                return null;
            }
        }
    }
}
