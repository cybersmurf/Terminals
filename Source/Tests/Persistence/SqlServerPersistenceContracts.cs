using Microsoft.VisualStudio.TestTools.UnitTesting;
using Tests.SqlPersisted;

namespace Tests.Persistence
{
    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerFavoritesContractTests : FavoritesContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerGroupsContractTests : GroupsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerCredentialsContractTests : CredentialsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerHistoryContractTests : HistoryContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerConcurrencyContractTests : DatabaseConcurrencyContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    public class SqlServerAccessControlContractTests : AccessControlContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }
}
