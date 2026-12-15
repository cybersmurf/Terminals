using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Terminals.Security
{
    /// <summary>
    /// PBKDF2 key derivation with HMAC-SHA1 or HMAC-SHA256.
    /// On .NET Framework the managed Rfc2898DeriveBytes is about 15x slower than native implementation,
    /// which is a problem for recommended iteration counts, so the Windows CNG implementation is used there.
    /// </summary>
    internal static class Pbkdf2
    {
        internal static byte[] DeriveKey(string password, byte[] salt, int iterations, HashAlgorithmName hashAlgorithm, int length)
        {
            if (iterations <= 0)
                throw new ArgumentOutOfRangeException(nameof(iterations));

            byte[] passwordBytes = Encoding.UTF8.GetBytes(password ?? string.Empty);
            try
            {
#if NETFRAMEWORK
                return DeriveByCng(passwordBytes, salt, iterations, hashAlgorithm, length);
#else
                return Rfc2898DeriveBytes.Pbkdf2(passwordBytes, salt, iterations, hashAlgorithm, length);
#endif
            }
            finally
            {
                Array.Clear(passwordBytes, 0, passwordBytes.Length);
            }
        }

#if NETFRAMEWORK
        private const int BCRYPT_ALG_HANDLE_HMAC_FLAG = 0x00000008;

        private static byte[] DeriveByCng(byte[] password, byte[] salt, int iterations, HashAlgorithmName hashAlgorithm, int length)
        {
            IntPtr algorithm;
            int status = NativeMethods.BCryptOpenAlgorithmProvider(out algorithm, ResolveAlgorithmId(hashAlgorithm), null, BCRYPT_ALG_HANDLE_HMAC_FLAG);
            ThrowOnError(status, "BCryptOpenAlgorithmProvider");
            try
            {
                var result = new byte[length];
                status = NativeMethods.BCryptDeriveKeyPBKDF2(algorithm, password, password.Length, salt, salt.Length,
                    (ulong)iterations, result, result.Length, 0);
                ThrowOnError(status, "BCryptDeriveKeyPBKDF2");
                return result;
            }
            finally
            {
                NativeMethods.BCryptCloseAlgorithmProvider(algorithm, 0);
            }
        }

        private static string ResolveAlgorithmId(HashAlgorithmName hashAlgorithm)
        {
            if (hashAlgorithm == HashAlgorithmName.SHA1)
                return "SHA1";

            if (hashAlgorithm == HashAlgorithmName.SHA256)
                return "SHA256";

            throw new NotSupportedException("Unsupported hash algorithm " + hashAlgorithm.Name);
        }

        private static void ThrowOnError(int status, string function)
        {
            if (status != 0)
                throw new CryptographicException(string.Format("{0} failed with status 0x{1:X8}.", function, status),
                    new Win32Exception(status));
        }

        private static class NativeMethods
        {
            [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
            internal static extern int BCryptOpenAlgorithmProvider(out IntPtr phAlgorithm, string pszAlgId, string pszImplementation, int dwFlags);

            [DllImport("bcrypt.dll")]
            internal static extern int BCryptCloseAlgorithmProvider(IntPtr hAlgorithm, int dwFlags);

            [DllImport("bcrypt.dll")]
            internal static extern int BCryptDeriveKeyPBKDF2(IntPtr hPrf, byte[] pbPassword, int cbPassword, byte[] pbSalt, int cbSalt,
                ulong cIterations, byte[] pbDerivedKey, int cbDerivedKey, int dwFlags);
        }
#endif
    }
}
