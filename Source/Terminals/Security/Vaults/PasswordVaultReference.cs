using System;

namespace Terminals.Security.Vaults
{
    /// <summary>
    /// Reference to a secret stored in external password vault, used instead of the password itself.
    /// Format: "vault:provider:reference", e.g. "vault:wincred:TERMSRV/server01".
    /// The prefix and provider aren't case sensitive, the reference is passed to the provider as it is.
    /// </summary>
    internal sealed class PasswordVaultReference
    {
        internal const string PREFIX = "vault:";

        private PasswordVaultReference(string provider, string reference)
        {
            this.Provider = provider;
            this.Reference = reference;
        }

        internal string Provider { get; private set; }

        internal string Reference { get; private set; }

        internal static bool IsReference(string password)
        {
            return !string.IsNullOrEmpty(password) && password.StartsWith(PREFIX, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns null, if the password isn't a valid reference.
        /// </summary>
        internal static PasswordVaultReference Parse(string password)
        {
            if (!IsReference(password))
                return null;

            string value = password.Substring(PREFIX.Length);
            int separator = value.IndexOf(':');
            if (separator <= 0 || separator == value.Length - 1)
                return null;

            string provider = value.Substring(0, separator).Trim();
            string reference = value.Substring(separator + 1).Trim();
            if (provider.Length == 0 || reference.Length == 0)
                return null;

            return new PasswordVaultReference(provider, reference);
        }

        public override string ToString()
        {
            // never contains the secret itself
            return PREFIX + this.Provider + ":" + this.Reference;
        }
    }
}
