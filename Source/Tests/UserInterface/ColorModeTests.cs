using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Configuration;
using Terminals.Forms;
using Tests.FilePersisted;

namespace Tests.UserInterface
{
    [STATestClass]
    public class ColorModeTests
    {
        private Settings settings;

        private ColorMode originalMode;

        [TestInitialize]
        public void TestInitialize()
        {
            FilePersistedTestLab.SetDefaultFileLocations();
            this.settings = Settings.Instance;
            this.originalMode = this.settings.ColorMode;
        }

        [TestCleanup]
        public void TestCleanup()
        {
            this.settings.ColorMode = this.originalMode;
        }

        [DataRow(null, ColorMode.Classic)]
        [DataRow("", ColorMode.Classic)]
        [DataRow("dark", ColorMode.Dark)]
        [DataRow("System", ColorMode.System)]
        [DataRow("5", ColorMode.Classic)]
        [DataRow("Unknown", ColorMode.Classic)]
        [TestMethod]
        public void Parse_ReturnsKnownModeOrClassic(string value, ColorMode expected)
        {
            Assert.AreEqual(expected, ApplicationColorMode.Parse(value));
        }

        [TestMethod]
        public void ColorMode_Saved_IsReadBack()
        {
            this.settings.ColorMode = ColorMode.Dark;
            Assert.AreEqual(ColorMode.Dark, this.settings.ColorMode);
        }

        [TestMethod]
        public void InterfaceOptionPanel_SaveSettings_StoresColorModeOnlyWhereSupported()
        {
            this.settings.ColorMode = ColorMode.Classic;

            using (var panel = new InterfaceOptionPanel())
            {
                panel.LoadSettings();
                ComboBox comboBox = FindColorModeComboBox(panel);
                Assert.AreEqual(ApplicationColorMode.IsSupported, comboBox.Enabled, "Color mode can be changed only in .NET version");
                Assert.AreEqual(ColorMode.Classic, comboBox.SelectedItem, "Loaded");
                comboBox.SelectedItem = ColorMode.Dark;
                panel.SaveSettings();
            }

            ColorMode expected = ApplicationColorMode.IsSupported ? ColorMode.Dark : ColorMode.Classic;
            Assert.AreEqual(expected, this.settings.ColorMode, "Saved");
        }

        [TestMethod]
        public void CreateSystemColorsRenderer_UsesSystemColors()
        {
            var renderer = (ToolStripProfessionalRenderer)ApplicationColorMode.CreateSystemColorsRenderer();
            Assert.IsTrue(renderer.ColorTable.UseSystemColors);
        }

#if NET
#pragma warning disable WFO5001
        [DataRow(ColorMode.Classic, SystemColorMode.Classic)]
        [DataRow(ColorMode.System, SystemColorMode.System)]
        [DataRow(ColorMode.Dark, SystemColorMode.Dark)]
        [TestMethod]
        public void ToSystemColorMode_MapsAllModes(ColorMode mode, SystemColorMode expected)
        {
            Assert.AreEqual(expected, ApplicationColorMode.ToSystemColorMode(mode));
        }
#pragma warning restore WFO5001
#endif

        private static ComboBox FindColorModeComboBox(Control parent)
        {
            Control[] found = parent.Controls.Find("cmbColorMode", true);
            Assert.AreEqual(1, found.Length, "Color mode combo box");
            return (ComboBox)found[0];
        }
    }
}
