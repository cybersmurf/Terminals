using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;
using Unified;

namespace Tests.Integrations
{
    [TestClass]
    public class SerializeTests
    {
        [TestMethod]
        public void ProtocolOptions_SerializeXMLAsText_HasNoDeclaration()
        {
            var options = new RdpOptions();
            options.TsGateway.HostName = "gateway";

            string serialized = Serialize.SerializeXMLAsText(options);

            Assert.StartsWith("<RdpOptions", serialized);
            var loaded = (RdpOptions)Serialize.DeSerializeXML(serialized, typeof(RdpOptions));
            Assert.AreEqual("gateway", loaded.TsGateway.HostName);
        }
    }
}
