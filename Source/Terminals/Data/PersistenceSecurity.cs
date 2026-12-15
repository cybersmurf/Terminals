using System;
using Terminals.Configuration;
using Terminals.Security;

namespace Terminals.Data
{
    /// <summary>
    /// Provides persistence authentication and manipulations with master password.
    /// Doesn't distinguish between application and persistence master password.
    /// </summary>
    internal class PersistenceSecurity
    {
        private readonly Settings settings = Settings.Instance;
        private bool isAuthenticated;

        /// <summary>
        /// Validated master password, kept to be able to remember it in Windows Credential Manager
        /// or upgrade the key derivation after persistence is initialized.
        /// </summary>
        private string masterPassword;

        /// <summary>
        /// Set, if the stored master password uses legacy key derivation, or the passwords
        /// in configuration and data file weren't encrypted by authenticated format yet.
        /// </summary>
        private bool keyDerivationUpgradeRequired;

        /// <summary>
        /// Allows to replace the Windows Credential Manager in tests.
        /// </summary>
        internal IMasterPasswordStore MasterPasswordStore { get; set; }

        protected string KeyMaterial { get; private set; }

        protected virtual string PersistenceKeyMaterial { get { return this.KeyMaterial; }  }

        /// <summary>
        /// Gets true, if persistence passwords are stored in authenticated format.
        /// </summary>
        internal virtual bool AuthenticatedPersistenceEncryption { get { return true; } }

        internal bool IsMasterPasswordDefined
        {
            get
            {
                return AuthenticationSequence.IsMasterPasswordDefined();
            }
        }

        internal event Action<string> OnUpdatePasswordsByNewMasterPassword;

        internal PersistenceSecurity()
        {
            this.KeyMaterial = string.Empty;
            this.MasterPasswordStore = new WindowsMasterPasswordStore();
        }

        /// <summary>
        /// Creates new instance and initializes internal state from sourceSecurity.
        /// </summary>
        /// <param name="sourceSecurity">Not null current security instance to initialize from.</param>
        internal PersistenceSecurity(PersistenceSecurity sourceSecurity)
        {
            this.KeyMaterial = sourceSecurity.KeyMaterial;
            this.masterPassword = sourceSecurity.masterPassword;
            this.keyDerivationUpgradeRequired = sourceSecurity.keyDerivationUpgradeRequired;
            this.MasterPasswordStore = sourceSecurity.MasterPasswordStore;
        }

        /// <summary>
        /// Gets true, if the master password is remembered in Windows Credential Manager.
        /// </summary>
        internal bool IsMasterPasswordRemembered
        {
            get { return this.MasterPasswordStore.Load() != null; }
        }

        internal bool Authenticate(Func<bool, AuthenticationPrompt> knowsUserPassword)
        {
            // don't prompt user third time for password when upgrading passwords from v2
            if (this.isAuthenticated)
                return true;

            if (this.TryAuthenticateByRememberedPassword())
            {
                this.isAuthenticated = true;
                return true;
            }

            var authentication = new AuthenticationSequence(this.IsMasterPasswordValid, knowsUserPassword);
            this.isAuthenticated = authentication.AuthenticateIfRequired();
            return this.isAuthenticated;
        }

        private bool TryAuthenticateByRememberedPassword()
        {
            if (!this.IsMasterPasswordDefined)
                return false;

            string remembered = this.MasterPasswordStore.Load();
            if (remembered == null)
                return false;

            if (this.IsMasterPasswordValid(remembered))
                return true;

            Logging.Warn("Master password remembered in Windows Credential Manager isn't valid, it was removed.");
            this.MasterPasswordStore.Remove();
            return false;
        }

        private Boolean IsMasterPasswordValid(string passwordToCheck)
        {
            string storedMasterPassword = this.settings.MasterPasswordHash;
            bool isValid = PasswordFunctions2.MasterPasswordIsValid(passwordToCheck, storedMasterPassword);
            if (isValid)
            {
                this.KeyMaterial = PasswordFunctions2.CalculateMasterPasswordKey(passwordToCheck, storedMasterPassword);
                this.masterPassword = passwordToCheck;
                this.keyDerivationUpgradeRequired = PasswordFunctions2.IsLegacyStoredMasterPassword(storedMasterPassword) ||
                                                    this.settings.PasswordFormat < Settings.CURRENT_PASSWORD_FORMAT;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Re-encrypts all passwords by key derived using current key derivation, if the stored master password
        /// still uses the legacy one. Call only after the persistence was initialized.
        /// </summary>
        /// <returns>True, if the upgrade was done.</returns>
        internal bool UpgradeKeyDerivationIfRequired()
        {
            if (!this.keyDerivationUpgradeRequired || string.IsNullOrEmpty(this.masterPassword))
                return false;

            try
            {
                this.UpdateMasterPassword(this.masterPassword);
                Logging.Info("Passwords were re-encrypted using PBKDF2-HMAC-SHA256 key and authenticated format.");
                return true;
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to upgrade master password key derivation", exception);
                return false;
            }
        }

        /// <summary>
        /// Stores the current master password to Windows Credential Manager or removes it from there.
        /// </summary>
        internal void RememberMasterPassword(bool remember)
        {
            if (remember && this.IsMasterPasswordDefined && !string.IsNullOrEmpty(this.masterPassword))
                this.MasterPasswordStore.Save(this.masterPassword);
            else
                this.MasterPasswordStore.Remove();
        }

        internal void UpdateMasterPassword(string newPassword)
        {
            bool remembered = this.IsMasterPasswordRemembered;
            string storedMasterPassword = PasswordFunctions2.CalculateStoredMasterPasswordKey(newPassword);
            string newMasterKey = PasswordFunctions2.CalculateMasterPasswordKey(newPassword, storedMasterPassword);

            // start of not secured transaction. Old key is still present,
            // but passwords are already encrypted by new Key
            if (this.OnUpdatePasswordsByNewMasterPassword != null)
                this.OnUpdatePasswordsByNewMasterPassword(newMasterKey);

            this.settings.UpdateConfigurationPasswords(newMasterKey, storedMasterPassword);
            // finish transaction, the passwords now reflect the new key
            this.KeyMaterial = newMasterKey;
            this.masterPassword = newPassword;
            this.keyDerivationUpgradeRequired = false;

            if (remembered)
                this.RememberMasterPassword(true);
        }

        /// <summary>
        /// Use only to resolve settings file passwords
        /// </summary>
        internal string DecryptPassword(string encryptedPassword)
        {
            return PasswordFunctions2.DecryptPassword(encryptedPassword, this.KeyMaterial);
        }

        /// <summary>
        /// Use only to store settings file passwords
        /// </summary>
        internal string EncryptPassword(string decryptedPassword)
        {
            return PasswordFunctions2.EncryptPassword(decryptedPassword, this.KeyMaterial);
        }

        /// <summary>
        /// Use only to resolve all other passwords except settings file passwords
        /// </summary>
        internal string DecryptPersistencePassword(string encryptedPassword)
        {
            return PasswordFunctions2.DecryptPassword(encryptedPassword, this.PersistenceKeyMaterial);
        }

        /// <summary>
        /// Use only to store all other passwords except settings file passwords
        /// </summary>
        internal string EncryptPersistencePassword(string decryptedPassword)
        {
            return PasswordFunctions2.EncryptPassword(decryptedPassword, this.PersistenceKeyMaterial, this.AuthenticatedPersistenceEncryption);
        }
    }
}
