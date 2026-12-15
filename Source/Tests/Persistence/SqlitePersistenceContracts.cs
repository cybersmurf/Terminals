using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.Persistence
{
    [TestClass]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X64, SqlitePersistenceTestStore.NATIVE_X64_DIRECTORY)]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X86, SqlitePersistenceTestStore.NATIVE_X86_DIRECTORY)]
    public class SqliteFavoritesContractTests : FavoritesContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlitePersistenceTestStore();
        }
    }

    [TestClass]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X64, SqlitePersistenceTestStore.NATIVE_X64_DIRECTORY)]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X86, SqlitePersistenceTestStore.NATIVE_X86_DIRECTORY)]
    public class SqliteGroupsContractTests : GroupsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlitePersistenceTestStore();
        }
    }

    [TestClass]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X64, SqlitePersistenceTestStore.NATIVE_X64_DIRECTORY)]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X86, SqlitePersistenceTestStore.NATIVE_X86_DIRECTORY)]
    public class SqliteCredentialsContractTests : CredentialsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlitePersistenceTestStore();
        }
    }

    [TestClass]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X64, SqlitePersistenceTestStore.NATIVE_X64_DIRECTORY)]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X86, SqlitePersistenceTestStore.NATIVE_X86_DIRECTORY)]
    public class SqliteHistoryContractTests : HistoryContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlitePersistenceTestStore();
        }
    }

    [TestClass]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X64, SqlitePersistenceTestStore.NATIVE_X64_DIRECTORY)]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X86, SqlitePersistenceTestStore.NATIVE_X86_DIRECTORY)]
    public class SqliteConcurrencyContractTests : DatabaseConcurrencyContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlitePersistenceTestStore();
        }
    }

    [TestClass]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X64, SqlitePersistenceTestStore.NATIVE_X64_DIRECTORY)]
    [DeploymentItem(SqlitePersistenceTestStore.NATIVE_X86, SqlitePersistenceTestStore.NATIVE_X86_DIRECTORY)]
    public class SqliteAccessControlContractTests : AccessControlContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new SqlitePersistenceTestStore();
        }
    }
}
