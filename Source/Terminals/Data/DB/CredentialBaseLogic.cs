using Terminals.Data.DB.Access;

namespace Terminals.Data.DB
{
    internal partial class DbCredentialBase : ICredentialBase
    {
        protected void CopyTo(DbCredentialBase copy)
        {
            copy.EncryptedUserName = this.EncryptedUserName;
            copy.EncryptedDomain = this.EncryptedDomain;
            copy.EncryptedPassword = this.EncryptedPassword;
        }

        /// <summary>
        /// Gets parameters of the row to store. Values of private item are encrypted by the Windows account of its owner.
        /// </summary>
        internal object ToStoredParameters(AccessControl access, bool isPrivate)
        {
            bool protect = isPrivate && access.Enabled;
            PrivateValueProtection protection = access.Protection;
            return new
            {
                this.Id,
                EncryptedUserName = protect ? protection.ToStored(this.EncryptedUserName) : this.EncryptedUserName,
                EncryptedDomain = protect ? protection.ToStored(this.EncryptedDomain) : this.EncryptedDomain,
                EncryptedPassword = protect ? protection.ToStored(this.EncryptedPassword) : this.EncryptedPassword
            };
        }

        /// <summary>
        /// Converts loaded values of private item to values encrypted by the persistence key.
        /// </summary>
        internal void FromStored(PrivateValueProtection protection)
        {
            this.EncryptedUserName = protection.FromStored(this.EncryptedUserName);
            this.EncryptedDomain = protection.FromStored(this.EncryptedDomain);
            this.EncryptedPassword = protection.FromStored(this.EncryptedPassword);
        }
    }
}
