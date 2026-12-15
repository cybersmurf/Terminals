using System;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Integration.Import.MRemoteNG;

namespace Tests.Integrations
{
    /// <summary>
    /// Vectors were generated independently by Python "cryptography" AESGCM:
    /// random key, nonce, associated data and plain text, nonce lengths 8, 12, 16 and 60 bytes.
    /// </summary>
    [TestClass]
    public class GcmDecryptorTests
    {
        private static readonly GcmVector[] vectors =
        {
            new GcmVector("2a4d73baaf2fb28689decd75889894bbea52c99375c83fd98a0a8a5102faff2c", "51da3e95bc3190d332479e7f", "", "00a206cd72ca48176826fee434c8a336", ""),
            new GcmVector("bc8790b96fa29670485a51d30b31beee22f7f608c8d98ea1bedbf53ed5480e96", "9fcb67f6783d9cca182ed09d", "", "ebae545433e5d7ad1bb0f83dbd37a699c5ef75645a9af52cfaf588957c9cd542", "e57a295ad442ea3fb4e706d6ae13f2bf"),
            new GcmVector("d7ad72097eec8f02daee4c2e9e444caabb9f87158e62fcca9c8d2207cebf1fb6", "0487447c5021b6f39c0d39c9", "304234fd2fd1324735c2fc0d40c5c21eaebbaaec", "820ea345ccb4d956839b4ab9f93fe89b0d54dc62fddd15d51de724b9c607d41b35e2bfcbbe30e4b3bc8ac2ff7f2b87566bca045b24", "381c755f3168a160f8e4f5e8b0c7d2cf611c9ac168c904aeaa0ac63d6a934d57bf59cc4b8c"),
            new GcmVector("01595a0eab8a3ced5321e5ae1cc981f35dabade0ebc6ef79af48f8b885cf46c2", "a1641745300fd635ed3816286dee5042", "22d3d95f61eb50455b6e30a3d0c52790", "2313497986e84c0cae22d08db456999b", ""),
            new GcmVector("ac3a475d11d35c48e375bca0bf41af6326945f867dad7023c4b7c7ed20064b98", "09e6000c23f1eb2e3e26a1e82f31b1fb", "25f2c1dc983aac35a552fc86e58f8b4a", "6d8a2c4cd11082043e820aac70491a9d8505a0d2ec", "35e3e04cf6"),
            new GcmVector("132a7aee84cab70f2de9874248940c0edad81c029575dbebeb1c6228a4f9b823", "43d2023cfa2c2caf4c133946b2bf2af6", "90fa96efd7d402b15dd335c406aece15", "b62f67b59a8faf9ce4289a7668f42d54862eed4cbf77c563cb2f89fcc2861f4fd2287dc4cc27dbe4ef6433f261ccc1fd663b99f52adf07a5fcbd07c7348994ed8bcc5e5e8b3a5043d2f856c67292eec8", "ed647efc43ee73807ff02e48c5cfcc3ad01ed71d25f46321cbdb9d41d1bd11bc59991b9de635c95ed625f537155a687ff83a156025244655c6f6eacc661cb19a"),
            new GcmVector("db017cefb271d6739c33a91611b4db493d375cf48f34b608c8b9766a940d2126", "529cec1df15d5c990fff269842c9cec4", "1dacdec15e4ea8", "ee886529f828bf26831978dff51e02e033ddea5d535dbad08db32463be345bb23b10af5fd88cb015e0c62a47335b290fc3077e5bf4e881fecf964e06cd406ad0a6e054d585d35035b82beb04ee6664c805f282e1f714cbf417e4d9173467ba923b257628d2540f24196631895d0ca022d341c9d9", "59a09bf72b5d19732329ae4ae9b000832dbb6abfeddba439e4addc0878d4cb25e7bb46e28f3bbe77def315dd82c179725fe6e652fd5c49759870518ae2ecbbb63678afcf68b03932604874861a6ddeb6bb5bfda5a906dd234dc58f3a5c91321edaab07a9"),
            new GcmVector("35d1845904dbe0f7af6474cbdc5aa5c2396be5431355dc01f23bf12e68bf1a8f", "ffcb15324956b3c0", "", "8b4c32fd4ae8b2f98c69997f5eae5ac78835150527b93d9c64ac094ea27190f614f9691e6e3d149d87c017a301cb0d8cc7", "447784263df3b57b1c1395114f4f5ef35c63446d1e75655962fa48d38f684e1cf5"),
            new GcmVector("892a56ed5e9f25524e4b98afbc11813785ead43475ee03cdb58e09a8cc7e88a0", "6dca14e763c2773210b84fbe9235a99aac7943dee2309a462a0f44e77c8361396eb882d9473989702bbed1d578fddfe275a839db905b7c2c3f79000f", "52b7fd", "f093553f861ec914bfbc8e5bd42265dddfc15e63b44d688aaa329c6bc7458161ab", "968d085c6f3600a9602e6c2ea257c2f0d1"),
        };

        [TestMethod]
        public void KnownVectors_DecryptToPlainText()
        {
            for (int index = 0; index < vectors.Length; index++)
            {
                GcmVector vector = vectors[index];
                byte[] decrypted = GcmDecryptor.Decrypt(vector.Key, vector.Nonce, vector.CipherText, vector.AssociatedData);
                CollectionAssert.AreEqual(vector.PlainText, decrypted, "Vector " + index + " wasn't decrypted.");
            }
        }

        [TestMethod]
        public void ChangedCipherText_Throws()
        {
            GcmVector vector = vectors[5];
            var cipherText = (byte[])vector.CipherText.Clone();
            cipherText[3] ^= 1;
            AssertThrowsCryptographicException(() => GcmDecryptor.Decrypt(vector.Key, vector.Nonce, cipherText, vector.AssociatedData));
        }

        [TestMethod]
        public void ChangedTag_Throws()
        {
            GcmVector vector = vectors[4];
            var cipherText = (byte[])vector.CipherText.Clone();
            cipherText[cipherText.Length - 1] ^= 0x80;
            AssertThrowsCryptographicException(() => GcmDecryptor.Decrypt(vector.Key, vector.Nonce, cipherText, vector.AssociatedData));
        }

        [TestMethod]
        public void ChangedAssociatedData_Throws()
        {
            GcmVector vector = vectors[3];
            var associatedData = (byte[])vector.AssociatedData.Clone();
            associatedData[0] ^= 1;
            AssertThrowsCryptographicException(() => GcmDecryptor.Decrypt(vector.Key, vector.Nonce, vector.CipherText, associatedData));
        }

        [TestMethod]
        public void TooShortData_Throws()
        {
            GcmVector vector = vectors[0];
            AssertThrowsCryptographicException(() => GcmDecryptor.Decrypt(vector.Key, vector.Nonce, new byte[10], vector.AssociatedData));
        }

        private static void AssertThrowsCryptographicException(Action action)
        {
            try
            {
                action();
            }
            catch (CryptographicException)
            {
                return;
            }

            Assert.Fail("CryptographicException was expected.");
        }

        private sealed class GcmVector
        {
            public GcmVector(string key, string nonce, string associatedData, string cipherText, string plainText)
            {
                this.Key = FromHex(key);
                this.Nonce = FromHex(nonce);
                this.AssociatedData = FromHex(associatedData);
                this.CipherText = FromHex(cipherText);
                this.PlainText = FromHex(plainText);
            }

            public byte[] Key { get; }
            public byte[] Nonce { get; }
            public byte[] AssociatedData { get; }
            public byte[] CipherText { get; }
            public byte[] PlainText { get; }

            private static byte[] FromHex(string hex)
            {
                var result = new byte[hex.Length / 2];
                for (int index = 0; index < result.Length; index++)
                {
                    result[index] = Convert.ToByte(hex.Substring(index * 2, 2), 16);
                }

                return result;
            }
        }
    }
}
