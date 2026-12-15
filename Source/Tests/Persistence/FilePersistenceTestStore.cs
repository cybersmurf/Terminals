using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Data;
using Tests.FilePersisted;

namespace Tests.Persistence
{
    /// <summary>
    /// Xml files based store in default file locations.
    /// </summary>
    internal class FilePersistenceTestStore : IPersistenceTestStore
    {
        public void Reset(TestContext testContext)
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            DeleteDataFiles();
        }

        public IPersistence CreatePersistence()
        {
            return FilePersistedTestLab.CreateFilePersistence();
        }

        public void Cleanup()
        {
            DeleteDataFiles();
        }

        private static void DeleteDataFiles()
        {
            FileLocations locations = Settings.Instance.FileLocations;
            File.Delete(locations.Favorites);
            File.Delete(locations.Credentials);
            File.Delete(FileLocations.HistoryFullFileName);
        }
    }
}
