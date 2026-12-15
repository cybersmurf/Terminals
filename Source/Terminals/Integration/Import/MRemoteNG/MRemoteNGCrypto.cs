using System;
using System.Security.Cryptography;
using System.Text;

namespace Terminals.Integration.Import.MRemoteNG
{
    /// <summary>
    /// Decrypts values stored in mRemoteNG connection files.
    /// Version 2.6 and newer: base64(salt[16] + nonce[16] + cipher text + tag[16]),
    /// key = PBKDF2-HMAC-SHA1(password, salt, KdfIterations, 32 bytes), AES-256-GCM, salt used as associated data.
    /// Older versions: base64(IV[16] + cipher text), key = MD5(password), AES-CBC with PKCS7 padding.
    /// </summary>
    internal sealed class MRemoteNGCrypto
    {
        /// <summary>
        /// Password used by mRemoteNG, when user didn't protect the file with own password.
        /// </summary>
        internal const string DEFAULT_PASSWORD = "mR3m";

        internal const int DEFAULT_ITERATIONS = 1000;

        private const int SALT_SIZE = 16;
        private const int NONCE_SIZE = 16;
        private const int TAG_SIZE = 16;
        private const int KEY_SIZE = 32;
        private const int IV_SIZE = 16;

        private readonly string password;
        private readonly int iterations;
        private readonly bool legacy;

        private MRemoteNGCrypto(string password, int iterations, bool legacy)
        {
            this.password = password ?? string.Empty;
            this.iterations = iterations;
            this.legacy = legacy;
        }

        internal static MRemoteNGCrypto CreateAead(string password, int iterations)
        {
            return new MRemoteNGCrypto(password, iterations > 0 ? iterations : DEFAULT_ITERATIONS, false);
        }

        internal static MRemoteNGCrypto CreateLegacy(string password)
        {
            return new MRemoteNGCrypto(password, 0, true);
        }

        /// <summary>
        /// Returns decrypted text, empty input results in empty string.
        /// </summary>
        /// <exception cref="CryptographicException">Wrong password or corrupted data.</exception>
        /// <exception cref="FormatException">Value isn't base64 encoded.</exception>
        internal string Decrypt(string encrypted)
        {
            if (string.IsNullOrEmpty(encrypted))
                return string.Empty;

            byte[] data = Convert.FromBase64String(encrypted.Trim());
            return this.legacy ? this.DecryptLegacy(data) : this.DecryptAead(data);
        }

        private string DecryptAead(byte[] data)
        {
            if (data.Length < SALT_SIZE + NONCE_SIZE + TAG_SIZE)
                throw new CryptographicException("Encrypted value is too short.");

            var salt = new byte[SALT_SIZE];
            Buffer.BlockCopy(data, 0, salt, 0, SALT_SIZE);
            var nonce = new byte[NONCE_SIZE];
            Buffer.BlockCopy(data, SALT_SIZE, nonce, 0, NONCE_SIZE);
            int payloadLength = data.Length - SALT_SIZE - NONCE_SIZE;
            var payload = new byte[payloadLength];
            Buffer.BlockCopy(data, SALT_SIZE + NONCE_SIZE, payload, 0, payloadLength);

            byte[] key = this.DeriveKey(salt);
            try
            {
                byte[] plain = GcmDecryptor.Decrypt(key, nonce, payload, salt, TAG_SIZE);
                return Encoding.UTF8.GetString(plain);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        private byte[] DeriveKey(byte[] salt)
        {
            byte[] passwordBytes = Encoding.UTF8.GetBytes(this.password);
#if NETFRAMEWORK
            using (var kdf = new Rfc2898DeriveBytes(passwordBytes, salt, this.iterations))
            {
                return kdf.GetBytes(KEY_SIZE);
            }
#else
            return Rfc2898DeriveBytes.Pbkdf2(passwordBytes, salt, this.iterations, HashAlgorithmName.SHA1, KEY_SIZE);
#endif
        }

        private string DecryptLegacy(byte[] data)
        {
            if (data.Length < IV_SIZE + 16)
                throw new CryptographicException("Encrypted value is too short.");

            using (Aes aes = Aes.Create())
            using (MD5 md5 = MD5.Create())
            {
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = md5.ComputeHash(Encoding.UTF8.GetBytes(this.password));
                var iv = new byte[IV_SIZE];
                Buffer.BlockCopy(data, 0, iv, 0, IV_SIZE);
                aes.IV = iv;

                using (ICryptoTransform decryptor = aes.CreateDecryptor())
                {
                    byte[] plain = decryptor.TransformFinalBlock(data, IV_SIZE, data.Length - IV_SIZE);
                    return DecodeStrict(plain);
                }
            }
        }

        /// <summary>
        /// CBC has no authentication, wrong password usually ends with invalid padding,
        /// but may also produce random bytes, which aren't valid UTF8.
        /// </summary>
        private static string DecodeStrict(byte[] plain)
        {
            try
            {
                var encoding = new UTF8Encoding(false, true);
                return encoding.GetString(plain);
            }
            catch (ArgumentException exception)
            {
                throw new CryptographicException("Decrypted value isn't valid text.", exception);
            }
        }
    }
}
