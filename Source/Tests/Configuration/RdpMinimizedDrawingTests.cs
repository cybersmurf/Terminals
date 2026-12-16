using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using Terminals.Configuration;

namespace Tests.Configuration
{
    /// <summary>
    /// Works with own temporary key, the real setting of the Remote Desktop client isn't touched.
    /// </summary>
    [TestClass]
    public class RdpMinimizedDrawingTests
    {
        private const string TESTS_KEY = @"Software\Terminals.Tests";

        private string keyPath;

        private RdpMinimizedDrawing drawing;

        [TestInitialize]
        public void Setup()
        {
            this.keyPath = TESTS_KEY + @"\" + Guid.NewGuid().ToString("N");
            this.drawing = new RdpMinimizedDrawing(Registry.CurrentUser, this.keyPath);
        }

        [TestCleanup]
        public void Cleanup()
        {
            Registry.CurrentUser.DeleteSubKeyTree(this.keyPath, false);
            using (RegistryKey testsKey = Registry.CurrentUser.OpenSubKey(TESTS_KEY))
            {
                if (testsKey != null && testsKey.SubKeyCount == 0 && testsKey.ValueCount == 0)
                    Registry.CurrentUser.DeleteSubKey(TESTS_KEY, false);
            }
        }

        [TestMethod]
        public void KeepDrawing_MissingKey_IsFalse()
        {
            Assert.IsFalse(this.drawing.KeepDrawing);
        }

        [TestMethod]
        public void Save_True_WritesDword2()
        {
            this.drawing.Save(true);

            Assert.IsTrue(this.drawing.KeepDrawing);
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(this.keyPath))
            {
                Assert.AreEqual(RegistryValueKind.DWord, key.GetValueKind(RdpMinimizedDrawing.VALUE_NAME));
                Assert.AreEqual(2, key.GetValue(RdpMinimizedDrawing.VALUE_NAME));
            }
        }

        [TestMethod]
        public void Save_False_DeletesValue()
        {
            this.drawing.Save(true);

            this.drawing.Save(false);

            Assert.IsFalse(this.drawing.KeepDrawing);
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(this.keyPath))
            {
                Assert.IsNull(key.GetValue(RdpMinimizedDrawing.VALUE_NAME));
            }
        }

        [TestMethod]
        public void Save_False_KeepsOtherValue()
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(this.keyPath))
            {
                key.SetValue(RdpMinimizedDrawing.VALUE_NAME, 1, RegistryValueKind.DWord);
            }

            Assert.IsFalse(this.drawing.KeepDrawing);
            this.drawing.Save(false);

            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(this.keyPath))
            {
                Assert.AreEqual(1, key.GetValue(RdpMinimizedDrawing.VALUE_NAME), "Value of somebody else stays.");
            }
        }
    }
}
