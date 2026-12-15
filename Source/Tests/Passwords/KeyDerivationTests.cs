using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Security;

namespace Tests.Passwords
{
    [TestClass]
    public class KeyDerivationTests
    {
        private const string MASTER_PASSWORD = "Master password ěščř";
        private const int LEGACY_ITERATIONS = 2121;

        [TestMethod]
        public void Pbkdf2Sha256_KnownVectors()
        {
            // RFC 7914 section 11 and commonly published PBKDF2-HMAC-SHA256 vectors
            AssertDerivedKey("120fb6cffcf8b32c43e7225256c4f837a86548c92ccc35480805987cb70be17b", "password", "salt", 1, HashAlgorithmName.SHA256);
            AssertDerivedKey("c5e478d59288c841aa530db6845c4c8d962893a001ce4e11a4963873aa98134a", "password", "salt", 4096, HashAlgorithmName.SHA256);
        }

        [TestMethod]
        public void Pbkdf2Sha1_KnownVectors()
        {
            // RFC 6070
            AssertDerivedKey("0c60c80f961f0e71f3a9b524af6012062fe037a6", "password", "salt", 1, HashAlgorithmName.SHA1);
            AssertDerivedKey("4b007901b765489abead49d926f721d065a429c1", "password", "salt", 4096, HashAlgorithmName.SHA1);
        }

        [TestMethod]
        public void NewStoredMasterPassword_UsesSha256Format()
        {
            string stored = PasswordFunctions2.CalculateStoredMasterPasswordKey(MASTER_PASSWORD);

            string expectedPrefix = PasswordFunctions2.SHA256_FORMAT_PREFIX + PasswordFunctions2.CURRENT_ITERATION_COUNT + "$";
            StringAssert.StartsWith(stored, expectedPrefix);
            Assert.IsFalse(PasswordFunctions2.IsLegacyStoredMasterPassword(stored));
            Assert.IsTrue(PasswordFunctions2.MasterPasswordIsValid(MASTER_PASSWORD, stored));
            Assert.IsFalse(PasswordFunctions2.MasterPasswordIsValid("other password", stored));
        }

        [TestMethod]
        public void NewStoredMasterPassword_KeyIsDerivedBySha256()
        {
            string stored = PasswordFunctions2.CalculateStoredMasterPasswordKey(MASTER_PASSWORD);
            byte[] storedBytes = Convert.FromBase64String(stored.Substring(stored.LastIndexOf('$') + 1));
            byte[] masterSalt = new byte[16];
            Array.Copy(storedBytes, masterSalt, masterSalt.Length);

            string key = PasswordFunctions2.CalculateMasterPasswordKey(MASTER_PASSWORD, stored);

            byte[] expected = Pbkdf2.DeriveKey(MASTER_PASSWORD, masterSalt, PasswordFunctions2.CURRENT_ITERATION_COUNT, HashAlgorithmName.SHA256, 32);
            Assert.AreEqual(Convert.ToBase64String(expected), key);
        }

        [TestMethod]
        public void LegacyStoredMasterPassword_IsStillValid()
        {
            byte[] masterSalt = CreateSalt(1);
            string legacyStored = CreateLegacyStoredMasterPassword(MASTER_PASSWORD, masterSalt);

            Assert.IsTrue(PasswordFunctions2.IsLegacyStoredMasterPassword(legacyStored));
            Assert.IsTrue(PasswordFunctions2.MasterPasswordIsValid(MASTER_PASSWORD, legacyStored));
            Assert.IsFalse(PasswordFunctions2.MasterPasswordIsValid("other password", legacyStored));

            string key = PasswordFunctions2.CalculateMasterPasswordKey(MASTER_PASSWORD, legacyStored);
            byte[] expected = DeriveLegacy(MASTER_PASSWORD, masterSalt);
            Assert.AreEqual(Convert.ToBase64String(expected), key, "Legacy key has to stay compatible with stored passwords.");
        }

        [TestMethod]
        public void EmptyStoredMasterPassword_IsNotLegacy()
        {
            Assert.IsFalse(PasswordFunctions2.IsLegacyStoredMasterPassword(string.Empty));
            Assert.AreEqual(string.Empty, PasswordFunctions2.CalculateStoredMasterPasswordKey(string.Empty));
            Assert.IsTrue(PasswordFunctions2.MasterPasswordIsValid(string.Empty, string.Empty));
        }

        [TestMethod]
        public void InvalidIterationsInStoredMasterPassword_Throws()
        {
            string stored = PasswordFunctions2.SHA256_FORMAT_PREFIX + "abc$AAAA";
            try
            {
                PasswordFunctions2.MasterPasswordIsValid(MASTER_PASSWORD, stored);
            }
            catch (FormatException)
            {
                return;
            }

            Assert.Fail("FormatException was expected.");
        }

        /// <summary>
        /// Stored master password format used up to version 4.0: base64(masterSalt + validationSalt + validationKey),
        /// both keys derived by PBKDF2-HMAC-SHA1 with 2121 iterations.
        /// </summary>
        internal static string CreateLegacyStoredMasterPassword(string password, byte[] masterSalt)
        {
            byte[] validationSalt = CreateSalt(2);
            byte[] validationKey = DeriveLegacy(password, validationSalt);
            var stored = new byte[16 + 16 + 32];
            Array.Copy(masterSalt, 0, stored, 0, 16);
            Array.Copy(validationSalt, 0, stored, 16, 16);
            Array.Copy(validationKey, 0, stored, 32, 32);
            return Convert.ToBase64String(stored);
        }

        internal static byte[] CreateSalt(byte seed)
        {
            var salt = new byte[16];
            for (int index = 0; index < salt.Length; index++)
            {
                salt[index] = (byte)(seed * 31 + index);
            }

            return salt;
        }

        private static byte[] DeriveLegacy(string password, byte[] salt)
        {
            // independent implementation, the original code used Rfc2898DeriveBytes with SHA1
#pragma warning disable SYSLIB0041, SYSLIB0060
            using (var kdf = new Rfc2898DeriveBytes(password, salt, LEGACY_ITERATIONS))
#pragma warning restore SYSLIB0041, SYSLIB0060
            {
                return kdf.GetBytes(32);
            }
        }

        private static void AssertDerivedKey(string expectedHex, string password, string salt, int iterations, HashAlgorithmName hash)
        {
            int length = expectedHex.Length / 2;
            byte[] derived = Pbkdf2.DeriveKey(password, Encoding.ASCII.GetBytes(salt), iterations, hash, length);
            Assert.AreEqual(expectedHex, ToHex(derived), string.Format("{0} {1} iterations", hash.Name, iterations));
        }

        private static string ToHex(byte[] bytes)
        {
            var builder = new StringBuilder();
            foreach (byte value in bytes)
            {
                builder.Append(value.ToString("x2"));
            }

            return builder.ToString();
        }
    }
}
