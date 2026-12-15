using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace Terminals.Integration.Import.RdcMan
{
    internal class Document
    {
        private readonly XElement root;

        private readonly Properties properties;

        /// <summary>
        /// Gets true, if the file contains version element with value "2.2" (schema version 1).
        /// </summary>
        internal bool IsVersion22
        {
            get
            {
                XElement version = this.root.GetVersionElement();
                return version != null && version.Value == "2.2";
            }
        }

        /// <summary>
        /// Gets true, if the file was saved by RDCMan 2.7 or newer (Sysinternals), which use schema version 3.
        /// </summary>
        internal bool IsSchema3
        {
            get { return this.root.GetSchemaVersion() == "3"; }
        }

        internal bool IsSupported
        {
            get { return this.IsVersion22 || this.IsSchema3; }
        }

        internal IEnumerable<Group> Groups
        {
            get
            {
                return this.File.GetGroupElements()
                    .Select(group => new Group(group, this.properties));
            }
        }

        internal IEnumerable<Server> Servers
        {
            get
            {
                return this.File.GetServerElements()
                    .Select(server => new Server(server, this.properties));
            }
        }

        private XElement File
        {
            get
            {
                return this.root.GetFileElement();
            }
        }

        public Document(string fileName)
        {
            var document = XDocument.Load(fileName);
            this.root = document.Root;
            this.properties = new Properties(this.File);
        }

        public override string ToString()
        {
            return string.Format("RdcManDocument:Is2.2={0},IsSchema3={1},Groups={2},Servers={3}",
                this.IsVersion22, this.IsSchema3, this.Groups.Count(), this.Servers.Count());
        }
    }
}