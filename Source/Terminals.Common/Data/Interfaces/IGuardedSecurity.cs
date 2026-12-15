namespace Terminals.Data
{
    public interface IGuardedSecurity : IGuardedCredential
    {
        /// <summary>
        /// Gets this credentials replaced first by Stored credential and then by default
        /// stored credentials for each value, if the value is empty
        /// </summary>
        IGuardedSecurity GetResolvedCredentials();

        /// <summary>
        /// Gets copy of this credentials, where only the password reference to external vault is replaced by the secret.
        /// Used for credentials, which don't fall back to the stored or default credentials (e.g. RD Gateway).
        /// </summary>
        IGuardedSecurity GetResolvedVaultPassword();

        void UpdateFromCredential(ICredentialSet credentials);
    }
}