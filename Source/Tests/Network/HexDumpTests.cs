using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Network.Tools.Pcap;

namespace Tests.Network
{
    [TestClass]
    public class HexDumpTests
    {
        [TestMethod]
        public void Format_ShowsOffsetBytesAndPrintableCharacters()
        {
            byte[] data = { 0x48, 0x69, 0x00, 0x7F, 0x41, 0x0A, 0x20, 0xFF, 0x7E };

            string dump = HexDump.Format(data, 8);

            string expected = "00000000  48 69 00 7F 41 0A 20 FF  Hi..A. .\r\n" +
                              "00000008  7E                       ~\r\n";
            Assert.AreEqual(expected, dump);
        }

        [TestMethod]
        public void Format_NoData_ReturnsEmpty()
        {
            Assert.AreEqual(string.Empty, HexDump.Format(null, 16));
            Assert.AreEqual(string.Empty, HexDump.Format(new byte[0], 16));
        }
    }
}
