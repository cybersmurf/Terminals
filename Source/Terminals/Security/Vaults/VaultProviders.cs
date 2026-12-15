using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Terminals.Security.Vaults
{
    /// <summary>
    /// "vault:wincred:target" - generic credential of current user in Windows Credential Manager.
    /// </summary>
    internal class WindowsCredentialVault : IPasswordVault
    {
        private readonly Func<string, string> readCredential;

        public WindowsCredentialVault()
            : this(WindowsCredentialStore.Read)
        {
        }

        internal WindowsCredentialVault(Func<string, string> readCredential)
        {
            this.readCredential = readCredential;
        }

        public string Name { get { return "wincred"; } }

        public string GetSecret(string reference)
        {
            string secret;
            try
            {
                secret = this.readCredential(reference);
            }
            catch (System.ComponentModel.Win32Exception exception)
            {
                throw new VaultException(string.Format("Unable to read Windows credential '{0}'.", reference), exception);
            }

            if (secret == null)
                throw new VaultException(string.Format("Windows credential '{0}' wasn't found.", reference));

            return secret;
        }
    }

    /// <summary>
    /// "vault:bitwarden:item" - password of Bitwarden item (id or name) using Bitwarden CLI "bw".
    /// The vault has to be unlocked and the session key set in BW_SESSION environment variable.
    /// </summary>
    internal class BitwardenVault : IPasswordVault
    {
        protected const string BW_SESSION = "BW_SESSION";

        protected readonly IVaultEnvironment environment;

        public BitwardenVault(IVaultEnvironment environment)
        {
            this.environment = environment;
        }

        public virtual string Name { get { return "bitwarden"; } }

        public string GetSecret(string reference)
        {
            IDictionary<string, string> variables = this.GetCommandVariables();
            string output = this.environment.RunCommandWithVariables("bw", variables, "get", "password", reference, "--nointeraction");
            return output.TrimEnd('\r', '\n');
        }

        /// <summary>
        /// Returns environment variables for the CLI process. Throws <see cref="VaultException"/>, if the vault is locked.
        /// </summary>
        protected virtual IDictionary<string, string> GetCommandVariables()
        {
            if (string.IsNullOrEmpty(this.environment.GetVariable(BW_SESSION)))
                throw new VaultException("Bitwarden vault is locked, unlock it by 'bw unlock' and set BW_SESSION environment variable.");

            return null;
        }
    }

    /// <summary>
    /// "vault:vaultwarden:item" - password of item on self-hosted Vaultwarden (or Bitwarden) server using Bitwarden CLI "bw".
    /// Optional VAULTWARDEN_APPDATA_DIR is a separate CLI profile directory (BITWARDENCLI_APPDATA_DIR),
    /// so the server can be used together with Bitwarden cloud. The profile is connected once by "bw config server url".
    /// Session key is taken from VAULTWARDEN_SESSION, without separate profile also from BW_SESSION.
    /// If VAULTWARDEN_SERVER is set, the server configured in the CLI profile has to match it.
    /// </summary>
    internal class VaultwardenVault : BitwardenVault
    {
        internal const string SESSION = "VAULTWARDEN_SESSION";

        internal const string APPDATA_DIR = "VAULTWARDEN_APPDATA_DIR";

        internal const string SERVER = "VAULTWARDEN_SERVER";

        private const string CLI_APPDATA_DIR = "BITWARDENCLI_APPDATA_DIR";

        /// <summary>
        /// Server and profile already compared with the CLI configuration, to don't run the CLI twice for each password.
        /// </summary>
        private string verifiedServer;

        public VaultwardenVault(IVaultEnvironment environment)
            : base(environment)
        {
        }

        public override string Name { get { return "vaultwarden"; } }

        protected override IDictionary<string, string> GetCommandVariables()
        {
            var variables = new Dictionary<string, string>();
            string appDataDir = this.environment.GetVariable(APPDATA_DIR);
            bool separateProfile = !string.IsNullOrEmpty(appDataDir);
            if (separateProfile)
                variables[CLI_APPDATA_DIR] = appDataDir;

            string session = this.environment.GetVariable(SESSION);
            if (string.IsNullOrEmpty(session) && !separateProfile)
                session = this.environment.GetVariable(BW_SESSION);

            if (string.IsNullOrEmpty(session))
                throw new VaultException("Vaultwarden vault is locked, unlock it by 'bw unlock' and set VAULTWARDEN_SESSION environment variable.");

            variables[BW_SESSION] = session;
            this.VerifyServer(variables, appDataDir);
            return variables;
        }

        private void VerifyServer(IDictionary<string, string> variables, string appDataDir)
        {
            string expected = NormalizeServer(this.environment.GetVariable(SERVER));
            if (string.IsNullOrEmpty(expected))
                return;

            string verified = expected + "|" + appDataDir;
            if (this.verifiedServer == verified)
                return;

            string configured = NormalizeServer(this.environment.RunCommandWithVariables("bw", variables, "config", "server"));
            if (!string.Equals(expected, configured, StringComparison.OrdinalIgnoreCase))
                throw new VaultException(string.Format("Bitwarden CLI is connected to '{0}' instead of '{1}', connect it by 'bw config server {1}'.",
                    configured, expected));

            this.verifiedServer = verified;
        }

        internal static string NormalizeServer(string server)
        {
            return server == null ? null : server.Trim().TrimEnd('/');
        }
    }

    /// <summary>
    /// "vault:keepass:group/entry#attribute" - attribute (default Password) of KeePass entry using KeePassXC CLI "keepassxc-cli".
    /// Database file is taken from KEEPASS_DATABASE environment variable, optional key file from KEEPASS_KEYFILE.
    /// Database password is asked once by <see cref="PasswordPrompt"/>, kept only in memory and passed by standard input.
    /// Database protected only by key file is opened without asking.
    /// </summary>
    internal class KeePassVault : IPasswordVault
    {
        private const string DEFAULT_ATTRIBUTE = "Password";

        private readonly IVaultEnvironment environment;

        private readonly object passwordLock = new object();

        private string databasePassword;

        private bool previousPasswordFailed;

        public KeePassVault(IVaultEnvironment environment)
        {
            this.environment = environment;
        }

        /// <summary>
        /// Asks the user for the database password, the argument is true, if the previous password failed.
        /// Returns null, if the user canceled it. Registered by the application, without it only key file can be used.
        /// </summary>
        internal static Func<bool, string> PasswordPrompt { get; set; }

        public string Name { get { return "keepass"; } }

        public string GetSecret(string reference)
        {
            string database = this.environment.GetVariable("KEEPASS_DATABASE");
            if (string.IsNullOrEmpty(database))
                throw new VaultException("KeePass vault requires KEEPASS_DATABASE environment variable with path to the database file.");

            string attribute;
            string entry = SplitAttribute(reference, out attribute);
            string keyFile = this.environment.GetVariable("KEEPASS_KEYFILE");
            bool hasKeyFile = !string.IsNullOrEmpty(keyFile);

            lock (this.passwordLock)
            {
                string password = this.ResolvePassword(hasKeyFile);
                var arguments = new List<string> { "show", "--quiet", "--attributes", attribute };
                if (hasKeyFile)
                    arguments.AddRange(new[] { "--key-file", keyFile });

                if (string.IsNullOrEmpty(password))
                    arguments.Add("--no-password");

                arguments.Add(database);
                arguments.Add(entry);

                try
                {
                    string output = this.environment.RunCommandWithInput("keepassxc-cli", password, arguments.ToArray());
                    this.databasePassword = password;
                    this.previousPasswordFailed = false;
                    return output.TrimEnd('\r', '\n');
                }
                catch (VaultException)
                {
                    // the password may be wrong, ask again next time
                    this.databasePassword = null;
                    this.previousPasswordFailed = true;
                    throw;
                }
            }
        }

        private string ResolvePassword(bool hasKeyFile)
        {
            if (this.databasePassword != null)
                return this.databasePassword;

            Func<bool, string> prompt = PasswordPrompt;
            string password = prompt != null ? prompt(this.previousPasswordFailed) : null;
            if (password == null && !hasKeyFile)
                throw new VaultException("KeePass database password wasn't entered.");

            return password ?? string.Empty;
        }

        internal static string SplitAttribute(string reference, out string attribute)
        {
            int separator = reference.LastIndexOf('#');
            attribute = separator < 0 ? DEFAULT_ATTRIBUTE : reference.Substring(separator + 1);
            if (attribute.Length == 0)
                attribute = DEFAULT_ATTRIBUTE;

            string entry = separator < 0 ? reference : reference.Substring(0, separator);
            if (string.IsNullOrWhiteSpace(entry))
                throw new VaultException("KeePass reference has to be 'group/entry[#attribute]'.");

            return entry;
        }
    }

    /// <summary>
    /// "vault:hashicorp:path#field" - field of HashiCorp Vault secret using HTTP API, e.g. "secret/data/servers/db01#password".
    /// Field defaults to "password". Supports KV version 2 (data.data) and version 1 (data).
    /// Server and token are taken from VAULT_ADDR and VAULT_TOKEN environment variables, optional VAULT_NAMESPACE.
    /// </summary>
    internal class HashiCorpVault : IPasswordVault
    {
        private const string DEFAULT_FIELD = "password";

        private readonly IVaultEnvironment environment;

        public HashiCorpVault(IVaultEnvironment environment)
        {
            this.environment = environment;
        }

        public string Name { get { return "hashicorp"; } }

        public string GetSecret(string reference)
        {
            string address = this.environment.GetVariable("VAULT_ADDR");
            string token = this.environment.GetVariable("VAULT_TOKEN");
            if (string.IsNullOrEmpty(address) || string.IsNullOrEmpty(token))
                throw new VaultException("HashiCorp Vault requires VAULT_ADDR and VAULT_TOKEN environment variables.");

            string field;
            string path = SplitField(reference, out field);
            Uri uri = CreateUri(address, path);
            var headers = new Dictionary<string, string> { { "X-Vault-Token", token } };
            string vaultNamespace = this.environment.GetVariable("VAULT_NAMESPACE");
            if (!string.IsNullOrEmpty(vaultNamespace))
                headers.Add("X-Vault-Namespace", vaultNamespace);

            string response = this.environment.HttpGet(uri, headers);
            return ReadField(response, field, reference);
        }

        internal static string SplitField(string reference, out string field)
        {
            int separator = reference.LastIndexOf('#');
            if (separator < 0)
            {
                field = DEFAULT_FIELD;
                return reference.Trim('/');
            }

            field = reference.Substring(separator + 1);
            if (field.Length == 0)
                field = DEFAULT_FIELD;

            return reference.Substring(0, separator).Trim('/');
        }

        private static Uri CreateUri(string address, string path)
        {
            Uri baseUri;
            if (!Uri.TryCreate(address.TrimEnd('/') + "/", UriKind.Absolute, out baseUri))
                throw new VaultException("VAULT_ADDR isn't valid address.");

            return new Uri(baseUri, "v1/" + path);
        }

        internal static string ReadField(string response, string field, string reference)
        {
            JObject data = VaultJson.Parse(response)["data"] as JObject;
            if (data == null)
                throw new VaultException(string.Format("HashiCorp Vault secret '{0}' has no data.", reference));

            // KV version 2 nests the values in data.data
            var nested = data["data"] as JObject;
            JToken value = (nested ?? data)[field];
            if (value == null || value.Type == JTokenType.Null)
                throw new VaultException(string.Format("HashiCorp Vault secret '{0}' doesn't contain field '{1}'.", reference, field));

            return value.ToString();
        }
    }

    /// <summary>
    /// "vault:azurekeyvault:vault-name/secret-name[/version]" - Azure Key Vault secret using REST API.
    /// Access token is obtained from Azure CLI ("az login" has to be done first).
    /// </summary>
    internal class AzureKeyVault : IPasswordVault
    {
        private const string API_VERSION = "7.4";

        private readonly IVaultEnvironment environment;

        public AzureKeyVault(IVaultEnvironment environment)
        {
            this.environment = environment;
        }

        public string Name { get { return "azurekeyvault"; } }

        public string GetSecret(string reference)
        {
            Uri uri = CreateSecretUri(reference);
            string token = this.environment.RunCommand("az", "account", "get-access-token",
                "--resource", "https://vault.azure.net", "--query", "accessToken", "--output", "tsv").Trim();
            if (string.IsNullOrEmpty(token))
                throw new VaultException("Azure CLI didn't return access token, sign in by 'az login'.");

            var headers = new Dictionary<string, string> { { "Authorization", "Bearer " + token } };
            string response = this.environment.HttpGet(uri, headers);
            JToken value = VaultJson.Parse(response)["value"];
            if (value == null)
                throw new VaultException(string.Format("Azure Key Vault secret '{0}' has no value.", reference));

            return value.ToString();
        }

        /// <summary>
        /// Vault name is 3-24 characters, letters, digits and hyphens.
        /// </summary>
        internal static Uri CreateSecretUri(string reference)
        {
            string[] parts = reference.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || parts.Length > 3 || !IsValidName(parts[0]) || !IsValidName(parts[1]))
                throw new VaultException("Azure Key Vault reference has to be 'vault-name/secret-name[/version]'.");

            string version = parts.Length == 3 ? "/" + Uri.EscapeDataString(parts[2]) : string.Empty;
            string address = string.Format("https://{0}.vault.azure.net/secrets/{1}{2}?api-version={3}",
                parts[0], parts[1], version, API_VERSION);
            return new Uri(address);
        }

        private static bool IsValidName(string name)
        {
            foreach (char character in name)
            {
                if (!char.IsLetterOrDigit(character) && character != '-')
                    return false;
            }

            return name.Length > 0 && name.Length <= 127;
        }
    }

    internal static class VaultJson
    {
        internal static JObject Parse(string response)
        {
            try
            {
                return JObject.Parse(response);
            }
            catch (JsonException exception)
            {
                throw new VaultException("Vault response isn't valid JSON.", exception);
            }
        }
    }
}
