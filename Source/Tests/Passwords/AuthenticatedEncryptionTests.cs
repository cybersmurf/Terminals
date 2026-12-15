using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Security;

namespace Tests.Passwords
{
    /// <summary>
    /// Passwords encrypted by master password key are stored in authenticated format (AES-CBC + HMAC-SHA256).
    /// </summary>
    [TestClass]
    public class AuthenticatedEncryptionTests
    {
        private const string PASSWORD = "Pässwörd ěščř 123";

        private static readonly string key = CreateKey(1);

        private static string CreateKey(byte seed)
        {
            var bytes = new byte[32];
            for (int index = 0; index < bytes.Length; index++)
            {
                bytes[index] = (byte)(seed + index);
            }

            return Convert.ToBase64String(bytes);
        }

        [TestMethod]
        public void Encrypt_UsesAuthenticatedFormat_AndDecrypts()
        {
            string encrypted = PasswordFunctions2.EncryptPassword(PASSWORD, key);

            StringAssert.StartsWith(encrypted, PasswordFunctions2.AUTHENTICATED_FORMAT_PREFIX);
            Assert.AreEqual(PASSWORD, PasswordFunctions2.DecryptPassword(encrypted, key));
        }

        [TestMethod]
        public void Encrypt_SamePasswordTwice_ProducesDifferentResults()
        {
            Assert.AreNotEqual(PasswordFunctions2.EncryptPassword(PASSWORD, key), PasswordFunctions2.EncryptPassword(PASSWORD, key));
        }

        [TestMethod]
        public void ModifiedCipherText_Decrypt_ReturnsEmpty()
        {
            string encrypted = PasswordFunctions2.EncryptPassword(PASSWORD, key);
            byte[] data = Convert.FromBase64String(encrypted.Substring(PasswordFunctions2.AUTHENTICATED_FORMAT_PREFIX.Length));
            data[20] ^= 0x01; // first cipher text block
            string modified = PasswordFunctions2.AUTHENTICATED_FORMAT_PREFIX + Convert.ToBase64String(data);

            Assert.AreEqual(string.Empty, PasswordFunctions2.DecryptPassword(modified, key));
        }

        [TestMethod]
        public void ModifiedInitializationVector_Decrypt_ReturnsEmpty()
        {
            string encrypted = PasswordFunctions2.EncryptPassword(PASSWORD, key);
            byte[] data = Convert.FromBase64String(encrypted.Substring(PasswordFunctions2.AUTHENTICATED_FORMAT_PREFIX.Length));
            data[0] ^= 0x80;
            string modified = PasswordFunctions2.AUTHENTICATED_FORMAT_PREFIX + Convert.ToBase64String(data);

            Assert.AreEqual(string.Empty, PasswordFunctions2.DecryptPassword(modified, key));
        }

        [TestMethod]
        public void TruncatedValue_Decrypt_ReturnsEmpty()
        {
            string truncated = PasswordFunctions2.AUTHENTICATED_FORMAT_PREFIX + Convert.ToBase64String(new byte[40]);
            Assert.AreEqual(string.Empty, PasswordFunctions2.DecryptPassword(truncated, key));
        }

        [TestMethod]
        public void OtherKey_Decrypt_ReturnsEmpty()
        {
            string encrypted = PasswordFunctions2.EncryptPassword(PASSWORD, key);
            Assert.AreEqual(string.Empty, PasswordFunctions2.DecryptPassword(encrypted, CreateKey(2)));
        }

        [TestMethod]
        public void LegacyFormat_IsStillReadable()
        {
            string legacy = PasswordFunctions2.EncryptPassword(PASSWORD, key, false);

            Assert.IsFalse(PasswordFunctions2.IsAuthenticatedFormat(legacy));
            Assert.AreEqual(PASSWORD, PasswordFunctions2.DecryptPassword(legacy, key));
        }

        [TestMethod]
        public void EmptyKeyMaterial_UsesDpapi()
        {
            string encrypted = PasswordFunctions2.EncryptPassword(PASSWORD, string.Empty);

            Assert.IsFalse(PasswordFunctions2.IsAuthenticatedFormat(encrypted));
            Assert.AreEqual(PASSWORD, PasswordFunctions2.DecryptPassword(encrypted, string.Empty));
        }

        [TestMethod]
        public void DatabasePersistence_KeepsLegacyFormat_FilePersistenceAuthenticated()
        {
            Assert.IsFalse(new SqlPersistenceSecurity().AuthenticatedPersistenceEncryption,
                "Database can be shared by older versions, which can't read the authenticated format.");
            Assert.IsTrue(new PersistenceSecurity().AuthenticatedPersistenceEncryption);
        }
    }
}
