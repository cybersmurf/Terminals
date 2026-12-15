using Microsoft.VisualStudio.TestTools.UnitTesting;
using Tests.SqlPersisted;

namespace Tests.Persistence
{
    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    [DeploymentItem(TestsLab.DATABASE_LOG)]
    [DeploymentItem(TestsLab.DATABASE_MDF)]
    public class SqlServerFavoritesContractTests : FavoritesContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    [DeploymentItem(TestsLab.DATABASE_LOG)]
    [DeploymentItem(TestsLab.DATABASE_MDF)]
    public class SqlServerGroupsContractTests : GroupsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    [DeploymentItem(TestsLab.DATABASE_LOG)]
    [DeploymentItem(TestsLab.DATABASE_MDF)]
    public class SqlServerCredentialsContractTests : CredentialsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }

    [TestClass]
    [TestCategory(SqlServerPersistenceTestStore.CATEGORY)]
    [DeploymentItem(TestsLab.DATABASE_LOG)]
    [DeploymentItem(TestsLab.DATABASE_MDF)]
    public class SqlServerHistoryContractTests : HistoryContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlServerPersistenceTestStore();
        }
    }
}
