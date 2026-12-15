using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;
using Terminals.Data.Credentials;

namespace Tests.Persistence
{
    /// <summary>
    /// Shared contract of stored credentials.
    /// </summary>
    public abstract class CredentialsContractTests : PersistenceContractTests
    {
        private const string CREDENTIAL_NAME = "ContractCredential";

        [TestMethod]
        public void Add_NewInstanceResolvesStoredValues()
        {
            ICredentialSet credential = this.AddCredential();

            IPersistence reloaded = this.Reload();
            ICredentialSet loaded = reloaded.Credentials[credential.Id];

            Assert.IsNotNull(loaded, "Credential wasn't persisted.");
            Assert.AreEqual(CREDENTIAL_NAME, loaded.Name, "Credential name wasn't persisted.");
            var resolved = new GuardedCredential(loaded, reloaded.Security);
            Assert.AreEqual(VALIDATION_VALUE, resolved.UserName, "User name wasn't persisted.");
            Assert.AreEqual(VALIDATION_VALUE_B, resolved.Domain, "Domain wasn't persisted.");
            Assert.AreEqual(VALIDATION_VALUE, resolved.Password, "Password wasn't persisted.");
        }

        [TestMethod]
        public void Update_NewInstanceResolvesChangedValues()
        {
            ICredentialSet credential = this.AddCredential();
            credential.Name = "ContractRenamed";
            var guarded = new GuardedCredential(credential, this.Writer.Security);
            guarded.Password = VALIDATION_VALUE_B;
            this.Writer.Credentials.Update(credential);

            IPersistence reloaded = this.Reload();
            ICredentialSet loaded = reloaded.Credentials[credential.Id];

            Assert.AreEqual("ContractRenamed", loaded.Name, "Credential name wasn't updated.");
            var resolved = new GuardedCredential(loaded, reloaded.Security);
            Assert.AreEqual(VALIDATION_VALUE_B, resolved.Password, "Password wasn't updated.");
        }

        [TestMethod]
        public void Remove_NewInstanceLoadsNoCredential()
        {
            ICredentialSet credential = this.AddCredential();

            this.Writer.Credentials.Remove(credential);

            Assert.AreEqual(0, this.Reload().Credentials.Count(), "Credential wasn't removed.");
        }

        [TestMethod]
        public void FavoriteWithCredential_NewInstanceResolvesCredential()
        {
            ICredentialSet credential = this.AddCredential();
            IFavorite favorite = this.CreateFavorite();
            favorite.Security.Credential = credential.Id;
            this.Writer.Favorites.Add(favorite);

            IPersistence reloaded = this.Reload();
            IFavorite loaded = reloaded.Favorites[favorite.Id];

            Assert.AreEqual(credential.Id, loaded.Security.Credential, "Favorite credential wasn't persisted.");
            Assert.IsNotNull(reloaded.Credentials[loaded.Security.Credential], "Referenced credential wasn't resolved.");
            Assert.AreEqual(1, reloaded.Credentials.Count(), "Referenced credential was stored more than once.");
        }

        private ICredentialSet AddCredential()
        {
            ICredentialSet credential = this.Writer.Factory.CreateCredentialSet();
            credential.Name = CREDENTIAL_NAME;
            var guarded = new GuardedCredential(credential, this.Writer.Security);
            guarded.UserName = VALIDATION_VALUE;
            guarded.Domain = VALIDATION_VALUE_B;
            guarded.Password = VALIDATION_VALUE;
            this.Writer.Credentials.Add(credential);
            return credential;
        }
    }
}
