using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Data.Credentials;
using Terminals.Security;
using Terminals.Security.Vaults;
using Tests.FilePersisted;

namespace Tests.Passwords
{
    [TestClass]
    public class PasswordVaultTests : FilePersistedTestLab
    {
        private const string SECRET = "Vault-Secret-1";

        private FakeVaultEnvironment environment;

        [TestInitialize]
        public void Setup()
        {
            this.environment = new FakeVaultEnvironment();
        }

        [TestCleanup]
        public void Cleanup()
        {
            KeePassVault.PasswordPrompt = null;
        }

        [TestMethod]
        public void KeePass_WithoutDatabase_Throws()
        {
            KeePassVault.PasswordPrompt = failed => "kp-pass";
            Assert.Throws<VaultException>(() => new KeePassVault(this.environment).GetSecret("Servers/db01"));
            Assert.AreEqual(0, this.environment.Commands.Count);
        }

        [TestMethod]
        public void KeePass_PasswordAskedOnce_PassedByStandardInput()
        {
            this.environment.Variables["KEEPASS_DATABASE"] = @"C:\Vaults\team.kdbx";
            this.environment.CommandOutput = SECRET + "\r\n";
            int asked = 0;
            KeePassVault.PasswordPrompt = failed => { asked++; return "kp-pass"; };
            var vault = new KeePassVault(this.environment);

            Assert.AreEqual(SECRET, vault.GetSecret("Servers/db01"));
            Assert.AreEqual(SECRET, vault.GetSecret("Servers/db02"));

            Assert.AreEqual(1, asked, "Password has to be kept for next secrets.");
            Assert.AreEqual(@"keepassxc-cli show|--quiet|--attributes|Password|C:\Vaults\team.kdbx|Servers/db01", this.environment.Commands[0]);
            Assert.AreEqual("kp-pass", this.environment.LastInput);
        }

        [TestMethod]
        public void KeePass_KeyFileOnly_OpensWithoutPassword()
        {
            this.environment.Variables["KEEPASS_DATABASE"] = @"C:\Vaults\team.kdbx";
            this.environment.Variables["KEEPASS_KEYFILE"] = @"C:\Vaults\team.keyx";
            this.environment.CommandOutput = "admin";
            KeePassVault.PasswordPrompt = failed => null;

            Assert.AreEqual("admin", new KeePassVault(this.environment).GetSecret("Servers/db01#UserName"));

            Assert.AreEqual(@"keepassxc-cli show|--quiet|--attributes|UserName|--key-file|C:\Vaults\team.keyx|--no-password|C:\Vaults\team.kdbx|Servers/db01",
                this.environment.Commands[0]);
        }

        [TestMethod]
        public void KeePass_FailedCommand_AsksForPasswordAgain()
        {
            this.environment.Variables["KEEPASS_DATABASE"] = @"C:\Vaults\team.kdbx";
            this.environment.CommandOutput = SECRET;
            var previousFailed = new List<bool>();
            KeePassVault.PasswordPrompt = failed => { previousFailed.Add(failed); return "kp-pass"; };
            var vault = new KeePassVault(this.environment);
            this.environment.FailCommand = true;
            Assert.Throws<VaultException>(() => vault.GetSecret("Servers/db01"));

            this.environment.FailCommand = false;
            Assert.AreEqual(SECRET, vault.GetSecret("Servers/db01"));

            CollectionAssert.AreEqual(new[] { false, true }, previousFailed);
        }

        [TestMethod]
        public void KeePass_PasswordCanceled_Throws()
        {
            this.environment.Variables["KEEPASS_DATABASE"] = @"C:\Vaults\team.kdbx";
            KeePassVault.PasswordPrompt = failed => null;

            Assert.Throws<VaultException>(() => new KeePassVault(this.environment).GetSecret("Servers/db01"));
            Assert.AreEqual(0, this.environment.Commands.Count);
        }

        [TestMethod]
        public void KeePass_EmptyEntry_Throws()
        {
            string attribute;
            Assert.Throws<VaultException>(() => KeePassVault.SplitAttribute("#Password", out attribute));
            Assert.AreEqual("Group/Entry", KeePassVault.SplitAttribute("Group/Entry#", out attribute));
            Assert.AreEqual("Password", attribute);
        }

        [TestMethod]
        public void VaultEnvironment_PassesStandardInput()
        {
            string output = new VaultEnvironment().RunCommandWithInput("more", "vault-input");
            Assert.AreEqual("vault-input", output.Trim());
        }

        [TestMethod]
        public void VaultEnvironment_PassesVariablesOnlyToTool()
        {
            const string name = "TERMINALS_VAULT_TEST_VARIABLE";
            var variables = new Dictionary<string, string> { { name, "tool-only" } };

            string output = new VaultEnvironment().RunCommandWithVariables("set", variables, name);

            Assert.AreEqual(name + "=tool-only", output.Trim());
            Assert.IsNull(Environment.GetEnvironmentVariable(name), "Application environment isn't changed.");
        }

        [TestMethod]
        [DataRow("vault:wincred:TERMSRV/server01", "wincred", "TERMSRV/server01")]
        [DataRow("VAULT:HashiCorp: secret/data/db#password ", "HashiCorp", "secret/data/db#password")]
        [DataRow("vault:azurekeyvault:my-vault/db-password", "azurekeyvault", "my-vault/db-password")]
        public void Parse_ValidReference(string value, string provider, string reference)
        {
            PasswordVaultReference parsed = PasswordVaultReference.Parse(value);
            Assert.AreEqual(provider, parsed.Provider);
            Assert.AreEqual(reference, parsed.Reference);
        }

        [TestMethod]
        [DataRow("password")]
        [DataRow("vault:")]
        [DataRow("vault:wincred")]
        [DataRow("vault:wincred:")]
        [DataRow("vault::reference")]
        public void Parse_InvalidReference_ReturnsNull(string value)
        {
            Assert.IsNull(PasswordVaultReference.Parse(value));
        }

        [TestMethod]
        public void Resolve_PlainPassword_ReturnsItUnchanged()
        {
            var vaults = new PasswordVaults(new IPasswordVault[] { new FakeVault() });
            Assert.AreEqual("plain", vaults.Resolve("plain"));
            Assert.IsNull(vaults.Resolve(null));
        }

        [TestMethod]
        public void Resolve_Reference_ReturnsSecretFromVault()
        {
            var vault = new FakeVault();
            var vaults = new PasswordVaults(new IPasswordVault[] { vault });
            Assert.AreEqual(SECRET, vaults.Resolve("vault:fake:item 1"));
            Assert.AreEqual("item 1", vault.LastReference);
        }

        [TestMethod]
        public void Resolve_UnknownProviderOrFailure_ReturnsEmpty()
        {
            var vaults = new PasswordVaults(new IPasswordVault[] { new FakeVault { Fail = true } });
            Assert.AreEqual(string.Empty, vaults.Resolve("vault:unknown:item"));
            Assert.AreEqual(string.Empty, vaults.Resolve("vault:fake:item"));
            Assert.AreEqual(string.Empty, vaults.Resolve("vault:fake"));
        }

        [TestMethod]
        public void WindowsCredential_ReadsGenericCredential()
        {
            string target = "Terminals.Tests.Vault." + Guid.NewGuid().ToString("N");
            WindowsCredentialStore.Write(target, "user", SECRET);
            try
            {
                Assert.AreEqual(SECRET, new WindowsCredentialVault().GetSecret(target));
            }
            finally
            {
                WindowsCredentialStore.Delete(target);
            }
        }

        [TestMethod]
        public void WindowsCredential_Missing_Throws()
        {
            string target = "Terminals.Tests.Vault.Missing." + Guid.NewGuid().ToString("N");
            Assert.Throws<VaultException>(() => new WindowsCredentialVault().GetSecret(target));
        }

        [TestMethod]
        public void Bitwarden_Locked_Throws()
        {
            Assert.Throws<VaultException>(() => new BitwardenVault(this.environment).GetSecret("item"));
            Assert.AreEqual(0, this.environment.Commands.Count, "Locked vault doesn't run the CLI.");
        }

        [TestMethod]
        public void Bitwarden_Unlocked_RunsCliWithoutInteraction()
        {
            this.environment.Variables["BW_SESSION"] = "session";
            this.environment.CommandOutput = SECRET + "\r\n";

            string secret = new BitwardenVault(this.environment).GetSecret("Database server");

            Assert.AreEqual(SECRET, secret);
            Assert.AreEqual("bw get|password|Database server|--nointeraction", this.environment.Commands[0]);
        }

        [TestMethod]
        public void Vaultwarden_Locked_Throws()
        {
            Assert.Throws<VaultException>(() => new VaultwardenVault(this.environment).GetSecret("item"));
            Assert.AreEqual(0, this.environment.Commands.Count, "Locked vault doesn't run the CLI.");
        }

        [TestMethod]
        public void Vaultwarden_SeparateProfile_IgnoresBitwardenSession()
        {
            this.environment.Variables["BW_SESSION"] = "cloud-session";
            this.environment.Variables[VaultwardenVault.APPDATA_DIR] = @"C:\Profiles\Vaultwarden";

            Assert.Throws<VaultException>(() => new VaultwardenVault(this.environment).GetSecret("item"));
            Assert.AreEqual(0, this.environment.Commands.Count);
        }

        [TestMethod]
        public void Vaultwarden_SeparateProfile_PassesProfileAndSessionOnlyToCli()
        {
            this.environment.Variables[VaultwardenVault.SESSION] = "vw-session";
            this.environment.Variables[VaultwardenVault.APPDATA_DIR] = @"C:\Profiles\Vaultwarden";
            this.environment.CommandOutput = SECRET + "\n";

            string secret = new VaultwardenVault(this.environment).GetSecret("Database server");

            Assert.AreEqual(SECRET, secret);
            Assert.AreEqual("bw get|password|Database server|--nointeraction", this.environment.Commands[0]);
            Assert.AreEqual(@"C:\Profiles\Vaultwarden", this.environment.LastVariables["BITWARDENCLI_APPDATA_DIR"]);
            Assert.AreEqual("vw-session", this.environment.LastVariables["BW_SESSION"]);
        }

        [TestMethod]
        public void Vaultwarden_WithoutProfile_UsesBitwardenSession()
        {
            this.environment.Variables["BW_SESSION"] = "session";
            this.environment.CommandOutput = SECRET;

            string secret = new VaultwardenVault(this.environment).GetSecret("item");

            Assert.AreEqual(SECRET, secret);
            Assert.IsFalse(this.environment.LastVariables.ContainsKey("BITWARDENCLI_APPDATA_DIR"));
            Assert.AreEqual("session", this.environment.LastVariables["BW_SESSION"]);
        }

        [TestMethod]
        public void Vaultwarden_ServerMatches_IsVerifiedOnlyOnce()
        {
            this.environment.Variables[VaultwardenVault.SESSION] = "vw-session";
            this.environment.Variables[VaultwardenVault.SERVER] = "https://vault.example.test/";
            this.environment.CommandOutputs.Enqueue("https://VAULT.example.test\n");
            this.environment.CommandOutput = SECRET;
            var vault = new VaultwardenVault(this.environment);

            vault.GetSecret("first");
            vault.GetSecret("second");

            CollectionAssert.AreEqual(new[]
            {
                "bw config|server",
                "bw get|password|first|--nointeraction",
                "bw get|password|second|--nointeraction"
            }, this.environment.Commands);
        }

        [TestMethod]
        public void Vaultwarden_OtherServer_ThrowsWithoutReadingPassword()
        {
            this.environment.Variables[VaultwardenVault.SESSION] = "vw-session";
            this.environment.Variables[VaultwardenVault.SERVER] = "https://vault.example.test";
            this.environment.CommandOutput = "https://vault.bitwarden.com";

            var exception = Assert.Throws<VaultException>(() => new VaultwardenVault(this.environment).GetSecret("item"));

            StringAssert.Contains(exception.Message, "bw config server https://vault.example.test");
            Assert.AreEqual(1, this.environment.Commands.Count, "Password isn't read from other server.");
        }

        [TestMethod]
        public void Vaultwarden_IsRegisteredProvider()
        {
            CollectionAssert.Contains(new List<string>(PasswordVaults.Default.ProviderNames), "vaultwarden");
        }

        [TestMethod]
        public void HashiCorp_MissingEnvironment_Throws()
        {
            this.environment.Variables["VAULT_ADDR"] = "https://vault.example.local:8200";
            Assert.Throws<VaultException>(() => new HashiCorpVault(this.environment).GetSecret("secret/data/db"));
        }

        [TestMethod]
        public void HashiCorp_KeyValue2_ReadsFieldWithTokenAndNamespace()
        {
            this.SetVaultEnvironment();
            this.environment.Variables["VAULT_NAMESPACE"] = "team";
            this.environment.HttpResponse = "{\"data\":{\"data\":{\"password\":\"" + SECRET + "\",\"user\":\"admin\"},\"metadata\":{}}}";

            string secret = new HashiCorpVault(this.environment).GetSecret("secret/data/servers/db01");

            Assert.AreEqual(SECRET, secret);
            Assert.AreEqual("https://vault.example.local:8200/v1/secret/data/servers/db01", this.environment.LastUri.AbsoluteUri);
            Assert.AreEqual("token", this.environment.LastHeaders["X-Vault-Token"]);
            Assert.AreEqual("team", this.environment.LastHeaders["X-Vault-Namespace"]);
        }

        [TestMethod]
        public void HashiCorp_KeyValue1_ReadsCustomField()
        {
            this.SetVaultEnvironment();
            this.environment.HttpResponse = "{\"data\":{\"secret\":\"" + SECRET + "\"}}";
            Assert.AreEqual(SECRET, new HashiCorpVault(this.environment).GetSecret("kv/db01#secret"));
        }

        [TestMethod]
        public void HashiCorp_MissingField_Throws()
        {
            this.SetVaultEnvironment();
            this.environment.HttpResponse = "{\"data\":{\"data\":{\"user\":\"admin\"}}}";
            Assert.Throws<VaultException>(() => new HashiCorpVault(this.environment).GetSecret("secret/data/db01"));
        }

        [TestMethod]
        public void AzureKeyVault_UsesAzureCliTokenAndRestApi()
        {
            this.environment.CommandOutput = "access-token\n";
            this.environment.HttpResponse = "{\"value\":\"" + SECRET + "\",\"id\":\"x\"}";

            string secret = new AzureKeyVault(this.environment).GetSecret("my-vault/db-password");

            Assert.AreEqual(SECRET, secret);
            Assert.AreEqual("https://my-vault.vault.azure.net/secrets/db-password?api-version=7.4", this.environment.LastUri.AbsoluteUri);
            Assert.AreEqual("Bearer access-token", this.environment.LastHeaders["Authorization"]);
            StringAssert.StartsWith(this.environment.Commands[0], "az account|get-access-token|--resource|https://vault.azure.net");
        }

        [TestMethod]
        [DataRow("vault")]
        [DataRow("my vault/secret")]
        [DataRow("vault/secret/version/extra")]
        [DataRow("evil.example.com#/secret")]
        public void AzureKeyVault_InvalidReference_Throws(string reference)
        {
            Assert.Throws<VaultException>(() => AzureKeyVault.CreateSecretUri(reference));
        }

        [TestMethod]
        public void QuoteArgument_QuotesSpaces_RejectsShellCharacters()
        {
            Assert.AreEqual("\"my item\"", VaultEnvironment.QuoteArgument("my item"));
            Assert.AreEqual("item", VaultEnvironment.QuoteArgument("item"));
            Assert.Throws<VaultException>(() => VaultEnvironment.QuoteArgument("item & calc"));
            Assert.Throws<VaultException>(() => VaultEnvironment.QuoteArgument("item\" x"));
        }

        [TestMethod]
        public void VaultEnvironment_RunsCommandWithoutWindow()
        {
            string output = new VaultEnvironment().RunCommand("echo", "vault", "test");
            Assert.AreEqual("vault test", output.Trim());
        }

        [TestMethod]
        public void VaultEnvironment_MissingTool_Throws()
        {
            Assert.Throws<VaultException>(() => new VaultEnvironment().RunCommand("terminals-missing-vault-tool", "get"));
        }

        [TestMethod]
        public void FavoriteWithVaultReference_ResolvedCredentials_ContainSecretButStoredReferenceStays()
        {
            IFavorite favorite = this.Persistence.Factory.CreateFavorite();
            var guarded = new GuardedSecurity(this.Persistence, favorite.Security) { Vaults = new PasswordVaults(new IPasswordVault[] { new FakeVault() }) };
            guarded.Password = "vault:fake:db01";
            Settings settings = Settings.Instance;
            PersistenceSecurity original = settings.PersistenceSecurity;
            settings.PersistenceSecurity = this.Persistence.Security;
            try
            {
                IGuardedSecurity resolved = guarded.GetResolvedCredentials();

                Assert.AreEqual(SECRET, resolved.Password);
                Assert.AreEqual("vault:fake:db01", guarded.Password, "The secret can't be stored in the favorite.");
            }
            finally
            {
                settings.PersistenceSecurity = original;
            }
        }

        [TestMethod]
        public void GatewayWithVaultReference_ResolvedVaultPassword_ContainsSecretButStoredReferenceStays()
        {
            IFavorite favorite = this.Persistence.Factory.CreateFavorite();
            var guarded = new GuardedSecurity(this.Persistence, favorite.Security) { Vaults = new PasswordVaults(new IPasswordVault[] { new FakeVault() }) };
            guarded.UserName = "gateway-user";
            guarded.Password = "vault:fake:gateway";
            Settings settings = Settings.Instance;
            PersistenceSecurity original = settings.PersistenceSecurity;
            settings.PersistenceSecurity = this.Persistence.Security;
            try
            {
                IGuardedSecurity resolved = guarded.GetResolvedVaultPassword();

                Assert.AreEqual(SECRET, resolved.Password);
                Assert.AreEqual("gateway-user", resolved.UserName);
                Assert.AreEqual("vault:fake:gateway", guarded.Password, "The secret can't be stored in the favorite.");
            }
            finally
            {
                settings.PersistenceSecurity = original;
            }
        }

        private void SetVaultEnvironment()
        {
            this.environment.Variables["VAULT_ADDR"] = "https://vault.example.local:8200/";
            this.environment.Variables["VAULT_TOKEN"] = "token";
        }

        private class FakeVault : IPasswordVault
        {
            public string Name { get { return "fake"; } }

            public bool Fail { get; set; }

            public string LastReference { get; private set; }

            public string GetSecret(string reference)
            {
                if (this.Fail)
                    throw new VaultException("Failed");

                this.LastReference = reference;
                return SECRET;
            }
        }

        private class FakeVaultEnvironment : IVaultEnvironment
        {
            public Dictionary<string, string> Variables { get; } = new Dictionary<string, string>();

            public List<string> Commands { get; } = new List<string>();

            public string CommandOutput { get; set; }

            public string HttpResponse { get; set; }

            public Uri LastUri { get; private set; }

            public IDictionary<string, string> LastHeaders { get; private set; }

            public string GetVariable(string name)
            {
                string value;
                return this.Variables.TryGetValue(name, out value) ? value : null;
            }

            public string LastInput { get; private set; }

            public bool FailCommand { get; set; }

            public string RunCommand(string fileName, params string[] arguments)
            {
                return this.RunCommandWithInput(fileName, null, arguments);
            }

            public Queue<string> CommandOutputs { get; } = new Queue<string>();

            public IDictionary<string, string> LastVariables { get; private set; }

            public string RunCommandWithInput(string fileName, string input, params string[] arguments)
            {
                this.Commands.Add(fileName + " " + string.Join("|", arguments));
                this.LastInput = input;
                if (this.FailCommand)
                    throw new VaultException("Command failed");

                return this.CommandOutputs.Count > 0 ? this.CommandOutputs.Dequeue() : this.CommandOutput;
            }

            public string RunCommandWithVariables(string fileName, IDictionary<string, string> variables, params string[] arguments)
            {
                this.LastVariables = variables ?? new Dictionary<string, string>();
                return this.RunCommandWithInput(fileName, null, arguments);
            }

            public string HttpGet(Uri uri, IDictionary<string, string> headers)
            {
                this.LastUri = uri;
                this.LastHeaders = headers;
                return this.HttpResponse;
            }
        }
    }
}
