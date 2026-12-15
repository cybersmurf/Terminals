using System;
using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using Terminals.Configuration;

namespace Terminals.Security
{
    /// <summary>
    /// Place where the master password can be remembered, so user isn't prompted for it at startup.
    /// </summary>
    internal interface IMasterPasswordStore
    {
        /// <summary>
        /// Returns remembered master password or null, if not remembered.
        /// </summary>
        string Load();

        void Save(string masterPassword);

        void Remove();
    }

    /// <summary>
    /// Remembers master password in Windows Credential Manager of current user.
    /// The credential name is unique for each configuration file, because each configuration
    /// (e.g. portable installation) may use different master password.
    /// </summary>
    internal class WindowsMasterPasswordStore : IMasterPasswordStore
    {
        internal const string TARGET_PREFIX = "Terminals/MasterPassword/";

        private const string USER_NAME = "Terminals";

        private readonly Func<string> resolveConfigurationFile;

        internal WindowsMasterPasswordStore()
            : this(() => Settings.Instance.FileLocations.Configuration)
        {
        }

        internal WindowsMasterPasswordStore(Func<string> resolveConfigurationFile)
        {
            this.resolveConfigurationFile = resolveConfigurationFile;
        }

        internal string TargetName
        {
            get { return CreateTargetName(this.resolveConfigurationFile()); }
        }

        public string Load()
        {
            try
            {
                return WindowsCredentialStore.Read(this.TargetName);
            }
            catch (Win32Exception exception)
            {
                Logging.Error("Unable to read master password from Windows Credential Manager", exception);
                return null;
            }
        }

        public void Save(string masterPassword)
        {
            WindowsCredentialStore.Write(this.TargetName, USER_NAME, masterPassword);
        }

        public void Remove()
        {
            try
            {
                WindowsCredentialStore.Delete(this.TargetName);
            }
            catch (Win32Exception exception)
            {
                Logging.Error("Unable to remove master password from Windows Credential Manager", exception);
            }
        }

        internal static string CreateTargetName(string configurationFile)
        {
            string normalized = (configurationFile ?? string.Empty).Trim().ToUpperInvariant();
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(normalized));
                var builder = new StringBuilder(TARGET_PREFIX);
                for (int index = 0; index < 8; index++)
                {
                    builder.Append(hash[index].ToString("x2"));
                }

                return builder.ToString();
            }
        }
    }
}
