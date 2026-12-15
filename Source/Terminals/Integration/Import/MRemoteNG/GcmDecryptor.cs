using System;
using System.Security.Cryptography;

namespace Terminals.Integration.Import.MRemoteNG
{
    /// <summary>
    /// Minimal AES-GCM decryption (NIST SP 800-38D) supporting any nonce length.
    /// mRemoteNG uses 128 bit nonces, which System.Security.Cryptography.AesGcm does not accept
    /// and which isn't available on .NET Framework at all.
    /// </summary>
    internal static class GcmDecryptor
    {
        private const int BLOCK_SIZE = 16;

        /// <summary>
        /// Decrypts cipher text followed by authentication tag.
        /// </summary>
        /// <exception cref="CryptographicException">Authentication tag doesn't match.</exception>
        internal static byte[] Decrypt(byte[] key, byte[] nonce, byte[] cipherTextWithTag, byte[] associatedData, int tagLength = 16)
        {
            if (nonce == null || nonce.Length == 0)
                throw new ArgumentException("Nonce is required.", nameof(nonce));

            if (tagLength < 12 || tagLength > BLOCK_SIZE)
                throw new ArgumentOutOfRangeException(nameof(tagLength));

            int cipherTextLength = cipherTextWithTag.Length - tagLength;
            if (cipherTextLength < 0)
                throw new CryptographicException("Encrypted data are too short.");

            associatedData = associatedData ?? new byte[0];

            using (Aes aes = Aes.Create())
            {
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;
                aes.Key = key;
                using (ICryptoTransform encryptor = aes.CreateEncryptor())
                {
                    byte[] hashKey = EncryptBlock(encryptor, new byte[BLOCK_SIZE]);
                    byte[] j0 = CreatePreCounterBlock(hashKey, nonce);
                    byte[] hash = GHash(hashKey, associatedData, associatedData.Length, cipherTextWithTag, cipherTextLength);
                    byte[] tagMask = EncryptBlock(encryptor, j0);

                    int difference = 0;
                    for (int index = 0; index < tagLength; index++)
                    {
                        difference |= hash[index] ^ tagMask[index] ^ cipherTextWithTag[cipherTextLength + index];
                    }

                    if (difference != 0)
                        throw new CryptographicException("The authentication tag doesn't match.");

                    return CounterMode(encryptor, j0, cipherTextWithTag, cipherTextLength);
                }
            }
        }

        private static byte[] CreatePreCounterBlock(byte[] hashKey, byte[] nonce)
        {
            if (nonce.Length == 12)
            {
                var j0 = new byte[BLOCK_SIZE];
                Buffer.BlockCopy(nonce, 0, j0, 0, 12);
                j0[15] = 1;
                return j0;
            }

            // J0 = GHASH(IV || 0^(s+64) || [len(IV)]64)
            return GHash(hashKey, new byte[0], 0, nonce, nonce.Length);
        }

        private static byte[] CounterMode(ICryptoTransform encryptor, byte[] j0, byte[] input, int length)
        {
            var output = new byte[length];
            var counter = (byte[])j0.Clone();
            for (int offset = 0; offset < length; offset += BLOCK_SIZE)
            {
                IncrementCounter(counter);
                byte[] keyStream = EncryptBlock(encryptor, counter);
                int count = Math.Min(BLOCK_SIZE, length - offset);
                for (int index = 0; index < count; index++)
                {
                    output[offset + index] = (byte)(input[offset + index] ^ keyStream[index]);
                }
            }

            return output;
        }

        private static void IncrementCounter(byte[] counter)
        {
            for (int index = BLOCK_SIZE - 1; index >= BLOCK_SIZE - 4; index--)
            {
                if (++counter[index] != 0)
                    return;
            }
        }

        private static byte[] EncryptBlock(ICryptoTransform encryptor, byte[] block)
        {
            var output = new byte[BLOCK_SIZE];
            encryptor.TransformBlock(block, 0, BLOCK_SIZE, output, 0);
            return output;
        }

        private static byte[] GHash(byte[] hashKey, byte[] first, int firstLength, byte[] second, int secondLength)
        {
            ulong keyHigh = ReadUInt64(hashKey, 0);
            ulong keyLow = ReadUInt64(hashKey, 8);
            ulong high = 0;
            ulong low = 0;
            AbsorbPadded(first, firstLength, keyHigh, keyLow, ref high, ref low);
            AbsorbPadded(second, secondLength, keyHigh, keyLow, ref high, ref low);
            high ^= (ulong)firstLength * 8;
            low ^= (ulong)secondLength * 8;
            Multiply(keyHigh, keyLow, ref high, ref low);

            var result = new byte[BLOCK_SIZE];
            WriteUInt64(result, 0, high);
            WriteUInt64(result, 8, low);
            return result;
        }

        private static void AbsorbPadded(byte[] data, int length, ulong keyHigh, ulong keyLow, ref ulong high, ref ulong low)
        {
            var block = new byte[BLOCK_SIZE];
            for (int offset = 0; offset < length; offset += BLOCK_SIZE)
            {
                int count = Math.Min(BLOCK_SIZE, length - offset);
                Array.Clear(block, 0, BLOCK_SIZE);
                Buffer.BlockCopy(data, offset, block, 0, count);
                high ^= ReadUInt64(block, 0);
                low ^= ReadUInt64(block, 8);
                Multiply(keyHigh, keyLow, ref high, ref low);
            }
        }

        /// <summary>
        /// Multiplication in GF(2^128) using the GCM bit order, result replaces (high, low).
        /// </summary>
        private static void Multiply(ulong keyHigh, ulong keyLow, ref ulong high, ref ulong low)
        {
            ulong resultHigh = 0;
            ulong resultLow = 0;
            ulong vHigh = keyHigh;
            ulong vLow = keyLow;

            for (int bit = 0; bit < 128; bit++)
            {
                ulong word = bit < 64 ? high : low;
                int shift = 63 - (bit % 64);
                // branch free accumulate
                ulong mask = 0UL - ((word >> shift) & 1UL);
                resultHigh ^= vHigh & mask;
                resultLow ^= vLow & mask;

                ulong reduce = 0UL - (vLow & 1UL);
                vLow = (vLow >> 1) | (vHigh << 63);
                vHigh = (vHigh >> 1) ^ (0xE100000000000000UL & reduce);
            }

            high = resultHigh;
            low = resultLow;
        }

        private static ulong ReadUInt64(byte[] buffer, int offset)
        {
            ulong value = 0;
            for (int index = 0; index < 8; index++)
            {
                value = (value << 8) | buffer[offset + index];
            }

            return value;
        }

        private static void WriteUInt64(byte[] buffer, int offset, ulong value)
        {
            for (int index = 7; index >= 0; index--)
            {
                buffer[offset + index] = (byte)value;
                value >>= 8;
            }
        }
    }
}
