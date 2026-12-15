using Terminals.Plugins.Vnc.Rfb;

namespace Terminals.Connections
{
    internal class FakeVNCConnection : Connection
    {
        public override bool Connected { get { return true; } }

        internal void SendSpecialKeys(VncSpecialKeys keys)
        {
        }

        public override bool Connect()
        {
            return true;
        }
    }
}