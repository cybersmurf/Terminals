using System;
using System.Security.Cryptography;
using System.Text;

namespace Terminals.Data.DB.Access
{
    /// <summary>
    /// User name, domain and password of private items are stored encrypted by the Windows account of their owner (DPAPI),
    /// not by the key of the shared database password. Nobody else reads them, even directly from the database.
    /// In memory the values are encrypted by the persistence key like all other passwords.
    /// DPAPI keys are part of the user profile: on another computer without roaming profile the owner has to enter them again.
    /// </summary>
    internal class PrivateValueProtection
    {
        internal const string PREFIX = "$dpapi-user$";

        private static readonly byte[] entropy = Encoding.UTF8.GetBytes("Terminals.PrivateItem");

        private readonly PersistenceSecurity security;

        internal PrivateValueProtection(PersistenceSecurity security)
        {
            this.security = security;
        }

        internal static bool IsProtected(string storedValue)
        {
            return storedValue != null && storedValue.StartsWith(PREFIX, StringComparison.Ordinal);
        }

        /// <summary>
        /// Converts value encrypted by the persistence key to the value stored for private item.
        /// </summary>
        internal string ToStored(string encryptedValue)
        {
            if (string.IsNullOrEmpty(encryptedValue) || IsProtected(encryptedValue))
                return encryptedValue;

            string plain = this.security.DecryptPersistencePassword(encryptedValue);
            byte[] protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain ?? string.Empty), entropy,
                DataProtectionScope.CurrentUser);
            return PREFIX + Convert.ToBase64String(protectedBytes);
        }

        /// <summary>
        /// Encrypts all values of the credential by the owner. Use it only on a copy, which is stored.
        /// </summary>
        internal void ToStored(ICredentialBase credential)
        {
            credential.EncryptedUserName = this.ToStored(credential.EncryptedUserName);
            credential.EncryptedDomain = this.ToStored(credential.EncryptedDomain);
            credential.EncryptedPassword = this.ToStored(credential.EncryptedPassword);
        }

        /// <summary>
        /// Converts all loaded values of the credential back to the values encrypted by the persistence key.
        /// </summary>
        internal void FromStored(ICredentialBase credential)
        {
            credential.EncryptedUserName = this.FromStored(credential.EncryptedUserName);
            credential.EncryptedDomain = this.FromStored(credential.EncryptedDomain);
            credential.EncryptedPassword = this.FromStored(credential.EncryptedPassword);
        }

        /// <summary>
        /// Converts value stored for private item back to the value encrypted by the persistence key.
        /// Values of shared items are returned unchanged. Returns null, if the value can't be decrypted
        /// (other account or lost profile).
        /// </summary>
        internal string FromStored(string storedValue)
        {
            if (!IsProtected(storedValue))
                return storedValue;

            try
            {
                byte[] protectedBytes = Convert.FromBase64String(storedValue.Substring(PREFIX.Length));
                byte[] plainBytes = ProtectedData.Unprotect(protectedBytes, entropy, DataProtectionScope.CurrentUser);
                return this.security.EncryptPersistencePassword(Encoding.UTF8.GetString(plainBytes));
            }
            catch (CryptographicException exception)
            {
                Logging.Warn("Unable to decrypt value of private item: " + exception.Message);
                return null;
            }
            catch (FormatException exception)
            {
                Logging.Warn("Unable to decrypt value of private item: " + exception.Message);
                return null;
            }
        }
    }
}
