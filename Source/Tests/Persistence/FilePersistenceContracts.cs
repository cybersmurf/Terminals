using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests.Persistence
{
    [TestClass]
    public class FileFavoritesContractTests : FavoritesContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new FilePersistenceTestStore();
        }
    }

    [TestClass]
    public class FileGroupsContractTests : GroupsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new FilePersistenceTestStore();
        }
    }

    [TestClass]
    public class FileCredentialsContractTests : CredentialsContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new FilePersistenceTestStore();
        }
    }

    [TestClass]
    public class FileHistoryContractTests : HistoryContractTests
    {
        internal override IPersistenceTestStore CreateStore()
        {
            return new FilePersistenceTestStore();
        }
    }
}
