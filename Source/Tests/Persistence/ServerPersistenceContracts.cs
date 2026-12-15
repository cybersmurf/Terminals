using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.Persistence
{
    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class PostgreSqlFavoritesContractTests : FavoritesContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.PostgreSql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class PostgreSqlGroupsContractTests : GroupsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.PostgreSql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class PostgreSqlCredentialsContractTests : CredentialsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.PostgreSql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class PostgreSqlHistoryContractTests : HistoryContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.PostgreSql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MySqlFavoritesContractTests : FavoritesContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MySql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MySqlGroupsContractTests : GroupsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MySql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MySqlCredentialsContractTests : CredentialsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MySql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MySqlHistoryContractTests : HistoryContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MySql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MariaDbFavoritesContractTests : FavoritesContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MariaDb();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MariaDbGroupsContractTests : GroupsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MariaDb();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MariaDbCredentialsContractTests : CredentialsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MariaDb();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MariaDbHistoryContractTests : HistoryContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MariaDb();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class PostgreSqlConcurrencyContractTests : DatabaseConcurrencyContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.PostgreSql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MySqlConcurrencyContractTests : DatabaseConcurrencyContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MySql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MariaDbConcurrencyContractTests : DatabaseConcurrencyContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MariaDb();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class PostgreSqlAccessControlContractTests : AccessControlContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.PostgreSql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MySqlAccessControlContractTests : AccessControlContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MySql();
        }
    }

    [TestClass]
    [TestCategory(ServerPersistenceTestStore.CATEGORY)]
    public class MariaDbAccessControlContractTests : AccessControlContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return ServerPersistenceTestStore.MariaDb();
        }
    }
}
