using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Security;

namespace Tests.Passwords
{
    /// <summary>
    /// Uses real Windows Credential Manager of current user, each test removes its own credential.
    /// </summary>
    [TestClass]
    public class WindowsCredentialStoreTests
    {
        private string targetName;

        [TestInitialize]
        public void TestInitialize()
        {
            this.targetName = "Terminals-Tests/" + Guid.NewGuid().ToString("N");
        }

        [TestCleanup]
        public void TestCleanup()
        {
            WindowsCredentialStore.Delete(this.targetName);
        }

        [TestMethod]
        public void WriteRead_ReturnsStoredSecret()
        {
            const string SECRET = "Master ěščřžýáíé \u263A password";
            WindowsCredentialStore.Write(this.targetName, "Terminals", SECRET);

            Assert.AreEqual(SECRET, WindowsCredentialStore.Read(this.targetName));
        }

        [TestMethod]
        public void Write_Twice_OverwritesSecret()
        {
            WindowsCredentialStore.Write(this.targetName, "Terminals", "first");
            WindowsCredentialStore.Write(this.targetName, "Terminals", "second");

            Assert.AreEqual("second", WindowsCredentialStore.Read(this.targetName));
        }

        [TestMethod]
        public void NotExisting_Read_ReturnsNullAndDeleteReturnsFalse()
        {
            Assert.IsNull(WindowsCredentialStore.Read(this.targetName));
            Assert.IsFalse(WindowsCredentialStore.Delete(this.targetName));
        }

        [TestMethod]
        public void Delete_RemovesSecret()
        {
            WindowsCredentialStore.Write(this.targetName, "Terminals", "secret");

            Assert.IsTrue(WindowsCredentialStore.Delete(this.targetName));
            Assert.IsNull(WindowsCredentialStore.Read(this.targetName));
        }

        [TestMethod]
        public void MasterPasswordStore_TargetNameDependsOnConfigurationFile()
        {
            string first = WindowsMasterPasswordStore.CreateTargetName(@"C:\Terminals\Terminals.config");
            string sameIgnoringCase = WindowsMasterPasswordStore.CreateTargetName(@"c:\terminals\terminals.config");
            string other = WindowsMasterPasswordStore.CreateTargetName(@"D:\Portable\Terminals.config");

            StringAssert.StartsWith(first, WindowsMasterPasswordStore.TARGET_PREFIX);
            Assert.AreEqual(first, sameIgnoringCase);
            Assert.AreNotEqual(first, other);
        }

        [TestMethod]
        public void MasterPasswordStore_SaveLoadRemove()
        {
            var store = new WindowsMasterPasswordStore(() => @"C:\Terminals-Tests\" + this.targetName + ".config");
            try
            {
                Assert.IsNull(store.Load());
                store.Save("Remembered master");
                Assert.AreEqual("Remembered master", store.Load());
                store.Remove();
                Assert.IsNull(store.Load());
            }
            finally
            {
                store.Remove();
            }
        }
    }
}
