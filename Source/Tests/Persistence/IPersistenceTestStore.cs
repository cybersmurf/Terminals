using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;

namespace Tests.Persistence
{
    /// <summary>
    /// Test store behind one persistence implementation used by the shared persistence contract tests.
    /// Implementations must not depend on persistence internals (like Entity framework context),
    /// so the same contract can be verified against any future store implementation.
    /// </summary>
    internal interface IPersistenceTestStore
    {
        /// <summary>
        /// Prepares empty store before each test.
        /// </summary>
        void Reset(TestContext testContext);

        /// <summary>
        /// Creates new initialized persistence instance connected to the same store.
        /// Each instance has its own cache, so newly created instance sees only persisted data.
        /// </summary>
        IPersistence CreatePersistence();

        /// <summary>
        /// Removes all data created by the test.
        /// </summary>
        void Cleanup();
    }
}
