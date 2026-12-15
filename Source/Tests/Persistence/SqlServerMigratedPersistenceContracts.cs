using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.Persistence
{
    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerMigratedFavoritesContractTests : FavoritesContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerMigratedPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerMigratedGroupsContractTests : GroupsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerMigratedPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerMigratedCredentialsContractTests : CredentialsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerMigratedPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerMigratedHistoryContractTests : HistoryContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerMigratedPersistenceTestStore();
        }
    }
}
