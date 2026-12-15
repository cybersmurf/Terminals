using System;
using System.Drawing;
using System.Windows.Forms;
using Terminals.Common.Connections;
using Terminals.Data;
using Terminals.Forms.EditFavorite;
using Terminals.Integration.Export;
using Terminals.Plugins.Vnc;
using Terminals.Plugins.Vnc.Properties;
using Terminals.Plugins.Vnc.Rfb;

namespace Terminals.Connections.VNC
{
    internal class VncConnectionPlugin : IConnectionPlugin, IOptionsExporterFactory,
        IToolbarExtenderFactory, IExtraDetection, IOptionsConverterFactory
    {
        internal const string VNC = "VNC";

        internal const int VncPort = 5900;

        private const int DETECTION_TIMEOUT = 3000;

        internal static readonly Image TreeIconVnc = Resources.treeIcon_vnc;

        public int Port { get { return VncPort; } }

        public string PortName { get { return VNC; } }

        // replaceable by tests, returns true, if VNC server listens on the port
        private readonly Func<string, int, bool> serviceCheck;

        public VncConnectionPlugin() : this(CheckRealService)
        {
        }

        internal VncConnectionPlugin(Func<string, int, bool> serviceCheck)
        {
            this.serviceCheck = serviceCheck;
        }

        public Connection CreateConnection()
        {
            //return new FakeVNCConnection();
            return new VNCConnection();
        }

        public Control[] CreateOptionsControls()
        {
            return new Control[] { new VncControl() { Name = "VNC" } };
        }

        public Type GetOptionsType()
        {
            return typeof (VncOptions);
        }

        public ProtocolOptions CreateOptions()
        {
            return new VncOptions();
        }

        public ITerminalsOptionsExport CreateOptionsExporter()
        {
            return new TerminalsVncExport();
        }

        public IToolbarExtender CreateToolbarExtender(ICurrenctConnectionProvider provider)
        {
            return new VncToolbarVisitor(provider);
        }

        public Image GetIcon()
        {
            return TreeIconVnc;
        }

        public bool IsValid(string ipAddress, int port)
        {
            try
            {
                return this.serviceCheck(ipAddress, port);
            }
            catch (Exception exc)
            {
                Logging.Error("VNC Port Scan Failed", exc);
                return false;
            }
        }

        /// <summary>
        /// The server sends its protocol version first, no authentication is needed to detect it.
        /// </summary>
        private static bool CheckRealService(string ipAddress, int port)
        {
            return RfbClient.IsRfbServer(ipAddress, port, DETECTION_TIMEOUT);
        }

        public IOptionsConverter CreatOptionsConverter()
        {
            return new VncOptionsConverter();
        }
    }
}
