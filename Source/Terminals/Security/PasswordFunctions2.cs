using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Terminals.Security
{
    /// <summary>
    /// Security encryption/decryption logic for stored passwords after version 2.0.
    /// This version resolves previous version problems.
    /// Used Algorithm and length of key and salt are identical with previous version.
    /// Passwords are stored as text combined of initialization vector + encrypted password.
    /// Master password key and stored password keys are based on random initialization vector.
    /// There is no stored master password key hash.
    /// Since version 4.1 the stored master password starts with "$pbkdf2-sha256$iterations$" prefix,
    /// which defines the key derivation. Stored master password without prefix uses legacy PBKDF2-HMAC-SHA1
    /// with 2121 iterations and is upgraded after next successful login.
    /// To create new master password key:
    /// 1. call <see cref="CalculateStoredMasterPasswordKey"/> method
    /// 2. call <see cref="CalculateMasterPasswordKey(string,string)"/> to get new master password key
    /// 
    /// Links:
    /// <seealso cref="http://msdn.microsoft.com/en-us/magazine/cc163913.aspx"/>
    /// <seealso cref="http://blogs.msdn.com/b/shawnfa/archive/2004/04/14/generating-a-key-from-a-password.aspx?Redirected=true"/>
    /// <seealso cref="http://msdn.microsoft.com/en-us/library/system.security.cryptography.rfc2898derivebytes.aspx"/>
    /// </summary>
    internal class PasswordFunctions2
    {
        /// <summary>
        /// Original iterations count of the stored master password without format prefix.
        /// </summary>
        private const int LEGACY_ITERATION_COUNT = 2121;

        /// <summary>
        /// OWASP recommendation (2023) for PBKDF2-HMAC-SHA256.
        /// </summary>
        internal const int CURRENT_ITERATION_COUNT = 600000;

        internal const string SHA256_FORMAT_PREFIX = "$pbkdf2-sha256$";
        
        /// <summary>
        /// Stronger, than in previous version
        /// </summary>
        private const int KEY_LENGTH = 32;
        
        /// <summary>
        /// Identical with previous version (16B).
        /// </summary>
        private const int IV_LENGTH = PasswordFunctions.IV_LENGTH;

        private static readonly RandomNumberGenerator saltGenerator = RandomNumberGenerator.Create();

        /// <summary>
        /// Ensures if, password entered by user is valid against storedPassword.
        /// </summary>
        /// <param name="password">Password entered by user</param>
        /// <param name="storedMasterPassword">Validation key, encrypted by masterPassword key,
        /// which should be identical to key, which we are able to generate from entered password</param>
        internal static bool MasterPasswordIsValid(string password, string storedMasterPassword)
        {
            KeyDerivation derivation = KeyDerivation.Parse(storedMasterPassword);
            // first part is master password key
            Tuple<byte[], byte[]> keyParts = SplitEncryptedPassword(derivation.StoredKey);
            // from the second part again first part is salt, second is not encrypted validation key
            Tuple<byte[], byte[]> validationParts = SplitEncryptedPassword(keyParts.Item2);
            
            // empty password check
            if (string.IsNullOrEmpty(password) && validationParts.Item1.Length == 0)
                return true;

            byte[] validationKey = CalculateMasterPasswordKey(password, validationParts.Item1, derivation);
            return FixedTimeEquals(validationKey, validationParts.Item2);
        }

        /// <summary>
        /// Returns true, if the stored master password is defined and uses obsolete key derivation.
        /// </summary>
        internal static bool IsLegacyStoredMasterPassword(string storedMasterPassword)
        {
            return !string.IsNullOrEmpty(storedMasterPassword) && KeyDerivation.Parse(storedMasterPassword).IsLegacy;
        }

        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left.Length != right.Length)
                return false;

            int difference = 0;
            for (int index = 0; index < left.Length; index++)
            {
                difference |= left[index] ^ right[index];
            }

            return difference == 0;
        }

        /// <summary>
        /// Replacement of v1 passwords <see cref="PasswordFunctions.ComputeMasterPasswordHash"/>
        /// </summary>
        internal static string CalculateStoredMasterPasswordKey(string password)
        {
            if (string.IsNullOrEmpty(password))
                return string.Empty;

            KeyDerivation derivation = KeyDerivation.Current;
            byte[] validationKeySalt = CreateRandomKeySalt();
            byte[] vaidationKey = CalculateMasterPasswordKey(password, validationKeySalt, derivation);
            byte[] validationKeyWithSalt = ConcatenatePasswordParts(validationKeySalt, vaidationKey);
            byte[] masterKeySalt = CreateRandomKeySalt();
            return derivation.Format(ConcatenatePasswordPartsToText(masterKeySalt, validationKeyWithSalt));
        }

        /// <summary>
        /// Calculates new master password key using key salt used for stored master password.
        /// Doesn't validate, if the stored master password is valid. Use only this overload on real data.
        /// For newly entered passwords, should be used always after <see cref="CalculateStoredMasterPasswordKey"/> method.
        /// </summary>
        /// <param name="password">master password for which the key has to be generated</param>
        /// <param name="storedMasterPassword">Not empty stored random key derived from master password,
        /// contains two key salt</param>
        internal static string CalculateMasterPasswordKey(string password, string storedMasterPassword)
        {
            if (string.IsNullOrEmpty(password))
                return string.Empty;
            KeyDerivation derivation = KeyDerivation.Parse(storedMasterPassword);
            byte[] keySalt = SplitEncryptedPassword(derivation.StoredKey).Item1;
            byte[] key = CalculateMasterPasswordKey(password, keySalt, derivation);
            return Convert.ToBase64String(key);
        }

        private static byte[] CalculateMasterPasswordKey(string password, byte[] keySalt, KeyDerivation derivation)
        {
            return Pbkdf2.DeriveKey(password, keySalt, derivation.Iterations, derivation.HashAlgorithm, KEY_LENGTH);
        }

        /// <summary>
        /// Key derivation parameters stored as prefix of the stored master password.
        /// </summary>
        private sealed class KeyDerivation
        {
            internal static readonly KeyDerivation Current =
                new KeyDerivation(HashAlgorithmName.SHA256, CURRENT_ITERATION_COUNT, string.Empty, false);

            private KeyDerivation(HashAlgorithmName hashAlgorithm, int iterations, string storedKey, bool isLegacy)
            {
                this.HashAlgorithm = hashAlgorithm;
                this.Iterations = iterations;
                this.StoredKey = storedKey;
                this.IsLegacy = isLegacy;
            }

            internal HashAlgorithmName HashAlgorithm { get; private set; }

            internal int Iterations { get; private set; }

            /// <summary>
            /// Base64 encoded stored master password without format prefix.
            /// </summary>
            internal string StoredKey { get; private set; }

            internal bool IsLegacy { get; private set; }

            internal static KeyDerivation Parse(string storedMasterPassword)
            {
                storedMasterPassword = storedMasterPassword ?? string.Empty;
                if (!storedMasterPassword.StartsWith(SHA256_FORMAT_PREFIX, StringComparison.Ordinal))
                    return new KeyDerivation(HashAlgorithmName.SHA1, LEGACY_ITERATION_COUNT, storedMasterPassword, true);

                string parameters = storedMasterPassword.Substring(SHA256_FORMAT_PREFIX.Length);
                int separator = parameters.IndexOf('$');
                int iterations;
                if (separator <= 0 || !int.TryParse(parameters.Substring(0, separator), NumberStyles.None,
                        CultureInfo.InvariantCulture, out iterations) || iterations <= 0)
                    throw new FormatException("Stored master password has invalid format.");

                return new KeyDerivation(HashAlgorithmName.SHA256, iterations, parameters.Substring(separator + 1), false);
            }

            internal string Format(string storedKey)
            {
                return SHA256_FORMAT_PREFIX + this.Iterations.ToString(CultureInfo.InvariantCulture) + "$" + storedKey;
            }
        }

        internal static string EncryptPassword(string password, string keyMaterial)
        {
            try
            {
                return TryEncryptPassword(password, keyMaterial);
            }
            catch (Exception exception)
            {
                Logging.Error("Error Encrypting Password", exception);
                return String.Empty;
            }
        }

        private static string TryEncryptPassword(string password, string keyMaterial)
        {
            if (string.IsNullOrEmpty(password))
                return string.Empty;

            if (string.IsNullOrEmpty(keyMaterial))
                return EncryptByEmptyKeyMaterial(password);

            return EncryptPasswordByRandomSalt(password, keyMaterial);
        }

        private static string EncryptPasswordByRandomSalt(string password, string keyMaterial)
        {
            byte[] initializationVector = CreateRandomKeySalt();
            byte[] passwordKey = Convert.FromBase64String(keyMaterial);
            return EncryptPassword(password, passwordKey, initializationVector);
        }

        private static string EncryptByEmptyKeyMaterial(string password)
        {
            byte[] initializationVector = CreateRandomKeySalt();
            byte[] passwordBytes = Encoding.Unicode.GetBytes(password);
            byte[] protectedPassword = ProtectedData.Protect(passwordBytes, initializationVector, DataProtectionScope.CurrentUser);
            return ConcatenatePasswordPartsToText(initializationVector, protectedPassword);
        }

        private static string EncryptPassword(string password, byte[] passwordKey, byte[] initializationVector)
        {
            byte[] passwordBytes = Encoding.Unicode.GetBytes(password);
            byte[] encryptedPassword = PasswordFunctions.EncryptByKey(passwordBytes, initializationVector, passwordKey);
            return ConcatenatePasswordPartsToText(initializationVector, encryptedPassword);
        }

        internal static string DecryptPassword(string encryptedPassword, string keyMaterial)
        {
            try
            {
                return TryDecryptPassword(encryptedPassword, keyMaterial);
            }
            catch (Exception exception)
            {
                Logging.Error("Error Decrypting Password", exception);
                return String.Empty;
            }
        }

        private static string TryDecryptPassword(string encryptedPassword, string keyMaterial)
        {
            if (string.IsNullOrEmpty(encryptedPassword) || encryptedPassword.Length < IV_LENGTH)
                return string.Empty;

            if (string.IsNullOrEmpty(keyMaterial))
                return DecryptByEmptyKeyMaterial(encryptedPassword);

            byte[] passwordKey = Convert.FromBase64String(keyMaterial);
            return DecryptPassword(encryptedPassword, passwordKey);
        }

        private static string DecryptByEmptyKeyMaterial(string encryptedPassword)
        {
            Tuple<byte[], byte[]> passwordParts = SplitEncryptedPassword(encryptedPassword);
            byte[] plaintext = ProtectedData.Unprotect(passwordParts.Item2, passwordParts.Item1, DataProtectionScope.CurrentUser);
            return Encoding.Unicode.GetString(plaintext);
        }

        private static string DecryptPassword(string encryptedPassword, byte[] passwordKey)
        {
            Tuple<byte[], byte[]> passwordParts = SplitEncryptedPassword(encryptedPassword);
            byte[] decrypted = PasswordFunctions.DecryptByKey(passwordParts.Item2, passwordParts.Item1, passwordKey);
            return Encoding.Unicode.GetString(decrypted);
        }

        private static string ConcatenatePasswordPartsToText(byte[] initializationVector, byte[] encryptedPassword)
        {
            byte[] encryptedResult = ConcatenatePasswordParts(initializationVector, encryptedPassword);
            return Convert.ToBase64String(encryptedResult);
        }

        private static byte[] ConcatenatePasswordParts(byte[] initializationVector, byte[] encryptedPassword)
        {
            byte[] encryptedResult = new byte[initializationVector.Length + encryptedPassword.Length];
            initializationVector.CopyTo(encryptedResult, 0);
            encryptedPassword.CopyTo(encryptedResult, initializationVector.Length);
            return encryptedResult;
        }

        /// <summary>
        /// Extracts initialization vector as Item1 and password bytes as Item2 from encryptedPassword.
        /// </summary>
        private static Tuple<byte[], byte[]> SplitEncryptedPassword(string encryptedPassword)
        {
            byte[] encryptedBytes = Convert.FromBase64String(encryptedPassword);
            return SplitEncryptedPassword(encryptedBytes);
        }

        private static Tuple<byte[], byte[]> SplitEncryptedPassword(byte[] encryptedBytes)
        {
            byte[] initializationVector = encryptedBytes.Take(IV_LENGTH).ToArray();
            byte[] passwordPart = encryptedBytes.Skip(IV_LENGTH).ToArray();
            return new Tuple<byte[], byte[]>(initializationVector, passwordPart);
        }

        private static byte[] CreateRandomKeySalt()
        {
            var initializationVector = new byte[IV_LENGTH];
            saltGenerator.GetBytes(initializationVector);
            return initializationVector;
        }
    }
}