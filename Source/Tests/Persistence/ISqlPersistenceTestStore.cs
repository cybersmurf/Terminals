using Terminals.Data.DB;
using Terminals.Data.DB.Access;

namespace Tests.Persistence
{
    /// <summary>
    /// Database store able to open the persistence as another Windows account.
    /// </summary>
    internal interface ISqlPersistenceTestStore : IPersistenceTestStore
    {
        /// <summary>
        /// Creates new initialized persistence, which applies permissions of the principal.
        /// </summary>
        SqlPersistence CreatePersistence(AccessPrincipal principal);
    }
}
