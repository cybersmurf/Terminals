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
        private readonly IVaultEnvironment environment;

        public BitwardenVault(IVaultEnvironment environment)
        {
            this.environment = environment;
        }

        public string Name { get { return "bitwarden"; } }

        public string GetSecret(string reference)
        {
            if (string.IsNullOrEmpty(this.environment.GetVariable("BW_SESSION")))
                throw new VaultException("Bitwarden vault is locked, unlock it by 'bw unlock' and set BW_SESSION environment variable.");

            string output = this.environment.RunCommand("bw", "get", "password", reference, "--nointeraction");
            return output.TrimEnd('\r', '\n');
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
