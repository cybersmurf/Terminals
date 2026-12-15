using System;
using System.IO;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Connections;

namespace Tests.UserInterface
{
    [TestClass]
    public class HighDpiTests
    {
        private const string WINFORMS_SECTION = "System.Windows.Forms.ApplicationConfigurationSection";

        [DataRow(96, 100u, 100u, false)]
        [DataRow(72, 100u, 100u, false)]
        [DataRow(120, 125u, 140u, true)]
        [DataRow(144, 150u, 140u, true)]
        [DataRow(168, 175u, 180u, true)]
        [DataRow(192, 200u, 180u, true)]
        [DataRow(2000, 500u, 180u, true)]
        [TestMethod]
        public void FromDpi_ResolvesDesktopAndDeviceScale(int dpi, uint desktopScale, uint deviceScale, bool scaled)
        {
            RdpScaleFactors factors = RdpScaleFactors.FromDpi(dpi);
            Assert.AreEqual(desktopScale, factors.DesktopScaleFactor, "Desktop scale");
            Assert.AreEqual(deviceScale, factors.DeviceScaleFactor, "Device scale");
            Assert.AreEqual(scaled, factors.IsScaled, "Scaled");
        }

        [TestMethod]
        public void ApplyTo_ClientWithoutExtendedSettings_ReturnsFalse()
        {
            RdpScaleFactors factors = RdpScaleFactors.FromDpi(144);
            Assert.IsFalse(factors.ApplyTo(new object()));
        }

        [TestMethod]
        public void ApplicationConfig_DeclaresDpiAwarenessOnlyForNetFramework()
        {
            string outputFolder = AppDomain.CurrentDomain.BaseDirectory;
#if NETFRAMEWORK
            string configFile = Path.Combine(outputFolder, "Terminals.exe.config");
#else
            string configFile = Path.Combine(outputFolder, "Terminals.dll.config");
#endif
            XElement section = XDocument.Load(configFile).Root.Element(WINFORMS_SECTION);
#if NETFRAMEWORK
            Assert.IsNotNull(section, "Windows Forms of .NET Framework read DPI awareness from configuration");
            // "SystemAware" isn't recognized by .NET Framework
            Assert.AreEqual("System", (string)section.Element("add").Attribute("value"));
#else
            Assert.IsNull(section, ".NET doesn't know the section and fails to load configuration with it");
#endif
        }
    }
}
