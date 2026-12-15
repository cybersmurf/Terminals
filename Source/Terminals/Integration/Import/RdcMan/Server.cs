using System.Xml.Linq;

namespace Terminals.Integration.Import.RdcMan
{
    internal class Server : Properties 
    {
        internal string DisplayName
        {
            get
            {
                return this.PropertiesElement.GetDisplayName();
            }
        }

        public Server(XElement serverElement, Properties parentProperties)
            : base(serverElement, parentProperties)
        {
        }

        public override string ToString()
        {
            return string.Format("RdcManServer:Name={0}", this.DisplayName);
        }
    }
}