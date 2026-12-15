using System;
using System.Collections.Generic;
using Terminals.Data;

namespace Terminals.Integration.Import.RdcMan
{
    /// <summary>
    /// Free Microsoft tool xml based file.
    /// Supports goup nesting and properties inheritance.
    /// File version is stored in root properties.
    /// Groups dont have to be unique.
    /// File doesnt support mixing groups and servers on one level.
    /// </summary>
    internal class ImportRdcMan : IImport
    {
        private const string NAME = "Microsoft Remote Desktop Connection Manager";

        internal const string FILE_EXTENSION = ".rdg";
        private readonly IPersistence persistence;

        public ImportRdcMan(IPersistence persistence)
        {
            this.persistence = persistence;
        }

        public string Name { get { return NAME; } }

        public string KnownExtension { get { return FILE_EXTENSION; } }

        public List<FavoriteConfigurationElement> ImportFavorites(string fileName)
        {
            try
            {
                return TryImport(fileName);
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to import RdcMan file", exception);
                return new List<FavoriteConfigurationElement>();
            }
        }

        private List<FavoriteConfigurationElement> TryImport(string fileName)
        {
            var document = new Document(fileName);
            if (!document.IsSupported)
                throw new NotSupportedException("Rdc manager import supports only version 2.2 and 2.7 or newer (schema version 3)");

            var context = new ImportContext(this.persistence, document.Groups, document.Servers);
            context.ImportContent();
            return context.Imported;
        }
    }
}
