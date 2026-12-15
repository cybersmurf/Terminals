using System;
using System.Collections.Generic;
using System.Linq;

namespace Terminals.Security.Vaults
{
    /// <summary>
    /// Resolves passwords stored as references to external vaults, when the connection is opened.
    /// The secret isn't stored by Terminals, it is obtained from the vault every time.
    /// </summary>
    internal class PasswordVaults
    {
        private static readonly Lazy<PasswordVaults> instance = new Lazy<PasswordVaults>(CreateDefault);

        private readonly Dictionary<string, IPasswordVault> vaults;

        internal PasswordVaults(IEnumerable<IPasswordVault> vaults)
        {
            this.vaults = vaults.ToDictionary(vault => vault.Name, StringComparer.OrdinalIgnoreCase);
        }

        internal static PasswordVaults Default
        {
            get { return instance.Value; }
        }

        internal IEnumerable<string> ProviderNames
        {
            get { return this.vaults.Keys; }
        }

        private static PasswordVaults CreateDefault()
        {
            var environment = new VaultEnvironment();
            return new PasswordVaults(new IPasswordVault[]
            {
                new WindowsCredentialVault(),
                new BitwardenVault(environment),
                new VaultwardenVault(environment),
                new KeePassVault(environment),
                new HashiCorpVault(environment),
                new AzureKeyVault(environment)
            });
        }

        /// <summary>
        /// Returns the password itself, if it isn't vault reference, otherwise the secret from vault.
        /// Returns empty string, if the secret can't be obtained, the reason is logged.
        /// </summary>
        internal string Resolve(string password)
        {
            if (!PasswordVaultReference.IsReference(password))
                return password;

            try
            {
                return this.GetSecret(password);
            }
            catch (VaultException exception)
            {
                Logging.Error("Unable to obtain password from vault: " + exception.Message, exception.InnerException);
                return string.Empty;
            }
        }

        /// <summary>
        /// Throws <see cref="VaultException"/>, if the reference is invalid or the secret can't be obtained.
        /// </summary>
        internal string GetSecret(string password)
        {
            PasswordVaultReference reference = PasswordVaultReference.Parse(password);
            if (reference == null)
                throw new VaultException("Vault reference has to be in format 'vault:provider:reference'.");

            IPasswordVault vault;
            if (!this.vaults.TryGetValue(reference.Provider, out vault))
                throw new VaultException(string.Format("Unknown vault provider '{0}', supported: {1}.",
                    reference.Provider, string.Join(", ", this.vaults.Keys)));

            return vault.GetSecret(reference.Reference);
        }
    }
}
