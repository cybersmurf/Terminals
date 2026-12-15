using Microsoft.VisualStudio.TestTools.UnitTesting;
using Tests.FilePersisted;

namespace Tests
{
    [TestClass]
    public static class TestAssemblySetup
    {
        /// <summary>
        /// Settings have to know the configuration file before any test touches them. Otherwise loading
        /// the configuration fails and the upgrade fallback shows message box, which blocks the test run.
        /// Tests running in the full set got the locations from other tests, but not when they run alone.
        /// </summary>
        [AssemblyInitialize]
        public static void AssignDefaultFileLocations(TestContext context)
        {
            FilePersistedTestLab.SetDefaultFileLocations();
        }
    }
}
