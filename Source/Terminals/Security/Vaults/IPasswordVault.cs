using System;

namespace Terminals.Security.Vaults
{
    /// <summary>
    /// External password vault, which returns the secret by its reference.
    /// </summary>
    internal interface IPasswordVault
    {
        /// <summary>
        /// Provider name used in the reference, e.g. "wincred".
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Returns the secret, throws <see cref="VaultException"/> if it can't be obtained.
        /// </summary>
        string GetSecret(string reference);
    }

    /// <summary>
    /// The secret can't be obtained from the vault. The message never contains the secret.
    /// </summary>
    [Serializable]
    internal class VaultException : Exception
    {
        public VaultException(string message)
            : base(message)
        {
        }

        public VaultException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
