using System.Security.Cryptography;

namespace Terminals.Plugins.Vnc.Rfb
{
    /// <summary>
    /// VNC authentication (RFC 6143, section 7.2.2): 16 byte challenge encrypted by DES in ECB mode.
    /// The key are the first 8 characters of the password padded by zeros; the bits of every key byte
    /// are reversed, as the original implementation used them.
    /// </summary>
    internal static class VncAuthentication
    {
        internal const int CHALLENGE_LENGTH = 16;

        internal static byte[] CreateKey(string password)
        {
            var key = new byte[8];
            byte[] characters = RfbStream.Latin1.GetBytes(password ?? string.Empty);
            for (int index = 0; index < key.Length && index < characters.Length; index++)
                key[index] = ReverseBits(characters[index]);

            return key;
        }

        /// <summary>
        /// Throws CryptographicException for weak DES keys, e.g. for empty password.
        /// </summary>
        internal static byte[] Encrypt(byte[] challenge, string password)
        {
            using (DES des = DES.Create())
            {
                des.Mode = CipherMode.ECB;
                des.Padding = PaddingMode.None;
                des.Key = CreateKey(password);
                using (ICryptoTransform encryptor = des.CreateEncryptor())
                {
                    return encryptor.TransformFinalBlock(challenge, 0, challenge.Length);
                }
            }
        }

        internal static byte ReverseBits(byte value)
        {
            int result = 0;
            for (int bit = 0; bit < 8; bit++)
            {
                result = (result << 1) | (value & 1);
                value >>= 1;
            }

            return (byte)result;
        }
    }
}
