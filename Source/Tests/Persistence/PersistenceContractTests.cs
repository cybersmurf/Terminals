using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;

namespace Tests.Persistence
{
    /// <summary>
    /// Base of shared contract tests, which every persistence implementation has to pass.
    /// Data are written by one persistence instance and verified by a newly created instance
    /// connected to the same store, so only really persisted values are checked.
    /// The tests use only the public persistence interfaces, no store specific details.
    /// </summary>
    public abstract class PersistenceContractTests
    {
        protected const string FAVORITE_NAME = "ContractFavorite";

        protected const string SERVER_NAME = "contract.server.local";

        protected const string VALIDATION_VALUE = "AAA";

        protected const string VALIDATION_VALUE_B = "BBB";

        private IPersistenceTestStore store;

        public TestContext TestContext { get; set; }

        /// <summary>
        /// Gets the persistence instance used to write the tested data.
        /// </summary>
        internal IPersistence Writer { get; private set; }

        /// <summary>
        /// Gets the store, on which the contract is verified.
        /// </summary>
        internal IPersistenceTestStore Store
        {
            get { return this.store; }
        }

        /// <summary>
        /// Creates the store, on which the contract is verified.
        /// </summary>
        internal abstract IPersistenceTestStore CreateStore();

        [TestInitialize]
        public void InitializeContractStore()
        {
            this.store = this.CreateStore();
            this.store.Reset(this.TestContext);
            this.Writer = this.store.CreatePersistence();
        }

        [TestCleanup]
        public void CleanupContractStore()
        {
            this.store.Cleanup();
        }

        /// <summary>
        /// Creates new persistence instance connected to the same store as the writer.
        /// </summary>
        internal IPersistence Reload()
        {
            return this.store.CreatePersistence();
        }

        internal IFavorite CreateFavorite(string name = FAVORITE_NAME)
        {
            IFavorite favorite = this.Writer.Factory.CreateFavorite();
            favorite.Name = name;
            favorite.ServerName = SERVER_NAME;
            return favorite;
        }

        internal IFavorite AddFavorite(string name = FAVORITE_NAME)
        {
            IFavorite favorite = this.CreateFavorite(name);
            this.Writer.Favorites.Add(favorite);
            return favorite;
        }

        internal IGroup AddGroup(string name)
        {
            IGroup group = this.Writer.Factory.CreateGroup(name);
            this.Writer.Groups.Add(group);
            return group;
        }
    }
}
