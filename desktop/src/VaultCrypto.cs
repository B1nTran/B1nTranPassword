using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace PasswordVault
{
    [DataContract]
    public class AccountEntry
    {
        [DataMember]
        public string Id { get; set; }

        [DataMember]
        public string Title { get; set; }

        [DataMember]
        public string Username { get; set; }

        [DataMember]
        public string Password { get; set; }

        [DataMember(EmitDefaultValue = false)]
        public string TotpSecret { get; set; }

        [DataMember]
        public string Note { get; set; }

        [DataMember]
        public string UpdatedAt { get; set; }
    }

    [DataContract]
    public class VaultData
    {
        [DataMember]
        public List<AccountEntry> Accounts { get; set; }

        [DataMember(EmitDefaultValue = false)]
        public string Padding { get; set; }

        public VaultData()
        {
            Accounts = new List<AccountEntry>();
        }
    }

    public static class VaultCrypto
    {
        private static readonly byte[] MagicHeader = new byte[] { 0x50, 0x56, 0x4C, 0x54 }; // "PVLT"
        private const byte FormatVersionV1 = 0x01;
        private const byte FormatVersionV2 = 0x02;
        private const int SaltSize = 32;
        private const int IvSize = 16;
        private const int KeySize = 32; // 256-bit AES key
        private const int MacKeySize = 32; // 256-bit HMAC key
        private const int MacSize = 32; // SHA-256 output
        private const int Pbkdf2IterationsV1 = 200000;
        private const int Pbkdf2IterationsV2 = 600000;

        /// <summary>
        /// PBKDF2-HMAC-SHA256 implementation compatible with .NET Framework 4.x.
        /// </summary>
        private static byte[] DeriveKeyMaterial(string password, byte[] salt, int iterations, int outputBytes)
        {
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
            try
            {
                using (var hmac = new HMACSHA256(passwordBytes))
                {
                    int hashLen = 32;
                    int blockCount = (outputBytes + hashLen - 1) / hashLen;
                    byte[] result = new byte[outputBytes];
                    byte[] saltAndBlock = new byte[salt.Length + 4];
                    Buffer.BlockCopy(salt, 0, saltAndBlock, 0, salt.Length);

                    int offset = 0;
                    for (int block = 1; block <= blockCount; block++)
                    {
                        saltAndBlock[salt.Length] = (byte)(block >> 24);
                        saltAndBlock[salt.Length + 1] = (byte)(block >> 16);
                        saltAndBlock[salt.Length + 2] = (byte)(block >> 8);
                        saltAndBlock[salt.Length + 3] = (byte)(block);

                        byte[] u = hmac.ComputeHash(saltAndBlock);
                        byte[] t = new byte[hashLen];
                        Buffer.BlockCopy(u, 0, t, 0, hashLen);

                        for (int i = 1; i < iterations; i++)
                        {
                            u = hmac.ComputeHash(u);
                            for (int j = 0; j < hashLen; j++)
                            {
                                t[j] ^= u[j];
                            }
                        }

                        int toCopy = Math.Min(hashLen, outputBytes - offset);
                        Buffer.BlockCopy(t, 0, result, offset, toCopy);
                        offset += toCopy;
                    }

                    return result;
                }
            }
            finally
            {
                Array.Clear(passwordBytes, 0, passwordBytes.Length);
            }
        }

        private static bool ConstantTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        private static byte[] RandomBytes(int length)
        {
            byte[] data = new byte[length];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(data);
            }
            return data;
        }

        public static string GenerateStrongPassword(int length)
        {
            const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            const string lower = "abcdefghijkmnopqrstuvwxyz";
            const string digits = "23456789";
            const string symbols = "!@#$%^&*()-_=+[]{}";
            string all = upper + lower + digits + symbols;

            if (length < 8) length = 8;

            char[] chars = new char[length];
            using (var rng = new RNGCryptoServiceProvider())
            {
                chars[0] = PickChar(rng, upper);
                chars[1] = PickChar(rng, lower);
                chars[2] = PickChar(rng, digits);
                chars[3] = PickChar(rng, symbols);
                for (int i = 4; i < length; i++)
                {
                    chars[i] = PickChar(rng, all);
                }

                // Fisher-Yates shuffle
                for (int i = length - 1; i > 0; i--)
                {
                    int j = NextInt(rng, i + 1);
                    char tmp = chars[i];
                    chars[i] = chars[j];
                    chars[j] = tmp;
                }
            }

            return new string(chars);
        }

        private static char PickChar(RNGCryptoServiceProvider rng, string alphabet)
        {
            return alphabet[NextInt(rng, alphabet.Length)];
        }

        private static int NextInt(RNGCryptoServiceProvider rng, int maxExclusive)
        {
            byte[] buf = new byte[4];
            uint limit = uint.MaxValue - (uint.MaxValue % (uint)maxExclusive);
            uint val;
            do
            {
                rng.GetBytes(buf);
                val = BitConverter.ToUInt32(buf, 0);
            } while (val >= limit);
            return (int)(val % (uint)maxExclusive);
        }

        public static void SaveVault(string filePath, VaultData data, string masterPassword)
        {
            // Random padding (192..576 random bytes as Base64) hides exact vault size & entry count
            using (var rng = new RNGCryptoServiceProvider())
            {
                int padLen = 192 + NextInt(rng, 384);
                data.Padding = Convert.ToBase64String(RandomBytes(padLen));
            }
            byte[] plaintext = Serialize(data);
            data.Padding = null;
            byte[] salt = RandomBytes(SaltSize);
            byte[] iv = RandomBytes(IvSize);
            byte[] keyMaterial = DeriveKeyMaterial(masterPassword, salt, Pbkdf2IterationsV2, KeySize + MacKeySize);

            byte[] encKey = new byte[KeySize];
            byte[] macKey = new byte[MacKeySize];
            Buffer.BlockCopy(keyMaterial, 0, encKey, 0, KeySize);
            Buffer.BlockCopy(keyMaterial, KeySize, macKey, 0, MacKeySize);

            try
            {
                byte[] ciphertext;
                using (var aes = new AesManaged())
                {
                    aes.KeySize = 256;
                    aes.BlockSize = 128;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = encKey;
                    aes.IV = iv;

                    using (var ms = new MemoryStream())
                    using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(plaintext, 0, plaintext.Length);
                        cs.FlushFinalBlock();
                        ciphertext = ms.ToArray();
                    }
                }

                int headerAndBodyLen = MagicHeader.Length + 1 + SaltSize + IvSize + ciphertext.Length;
                byte[] payload = new byte[headerAndBodyLen + MacSize];

                int pos = 0;
                Buffer.BlockCopy(MagicHeader, 0, payload, pos, MagicHeader.Length); pos += MagicHeader.Length;
                payload[pos++] = FormatVersionV2;
                Buffer.BlockCopy(salt, 0, payload, pos, SaltSize); pos += SaltSize;
                Buffer.BlockCopy(iv, 0, payload, pos, IvSize); pos += IvSize;
                Buffer.BlockCopy(ciphertext, 0, payload, pos, ciphertext.Length); pos += ciphertext.Length;

                using (var hmac = new HMACSHA256(macKey))
                {
                    byte[] mac = hmac.ComputeHash(payload, 0, headerAndBodyLen);
                    Buffer.BlockCopy(mac, 0, payload, pos, MacSize);
                }

                // Atomic write via temp file to prevent corruption
                string tempPath = filePath + ".tmp";
                File.WriteAllBytes(tempPath, payload);
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
                File.Move(tempPath, filePath);
            }
            finally
            {
                Array.Clear(plaintext, 0, plaintext.Length);
                Array.Clear(keyMaterial, 0, keyMaterial.Length);
                Array.Clear(encKey, 0, encKey.Length);
                Array.Clear(macKey, 0, macKey.Length);
            }
        }

        public static VaultData LoadVault(string filePath, string masterPassword)
        {
            byte[] payload = File.ReadAllBytes(filePath);
            int minLength = MagicHeader.Length + 1 + SaltSize + IvSize + 16 + MacSize;
            if (payload.Length < minLength)
            {
                throw new CryptographicException("File dữ liệu không hợp lệ hoặc đã bị hỏng.");
            }

            for (int i = 0; i < MagicHeader.Length; i++)
            {
                if (payload[i] != MagicHeader[i])
                {
                    throw new CryptographicException("Định dạng file vault không hợp lệ.");
                }
            }

            byte ver = payload[MagicHeader.Length];
            int iterations;
            if (ver == FormatVersionV1) iterations = Pbkdf2IterationsV1;
            else if (ver == FormatVersionV2) iterations = Pbkdf2IterationsV2;
            else throw new CryptographicException("Phiên bản file vault không được hỗ trợ.");

            int pos = MagicHeader.Length + 1;
            byte[] salt = new byte[SaltSize];
            Buffer.BlockCopy(payload, pos, salt, 0, SaltSize); pos += SaltSize;

            byte[] iv = new byte[IvSize];
            Buffer.BlockCopy(payload, pos, iv, 0, IvSize); pos += IvSize;

            int headerAndBodyLen = payload.Length - MacSize;
            int ciphertextLen = headerAndBodyLen - pos;
            byte[] ciphertext = new byte[ciphertextLen];
            Buffer.BlockCopy(payload, pos, ciphertext, 0, ciphertextLen);

            byte[] storedMac = new byte[MacSize];
            Buffer.BlockCopy(payload, headerAndBodyLen, storedMac, 0, MacSize);

            byte[] keyMaterial = DeriveKeyMaterial(masterPassword, salt, iterations, KeySize + MacKeySize);
            byte[] encKey = new byte[KeySize];
            byte[] macKey = new byte[MacKeySize];
            Buffer.BlockCopy(keyMaterial, 0, encKey, 0, KeySize);
            Buffer.BlockCopy(keyMaterial, KeySize, macKey, 0, MacKeySize);

            try
            {
                using (var hmac = new HMACSHA256(macKey))
                {
                    byte[] computedMac = hmac.ComputeHash(payload, 0, headerAndBodyLen);
                    if (!ConstantTimeEquals(storedMac, computedMac))
                    {
                        throw new CryptographicException("Sai mật khẩu chính hoặc dữ liệu đã bị chỉnh sửa.");
                    }
                }

                byte[] plaintext;
                using (var aes = new AesManaged())
                {
                    aes.KeySize = 256;
                    aes.BlockSize = 128;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = encKey;
                    aes.IV = iv;

                    using (var ms = new MemoryStream(ciphertext))
                    using (var cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Read))
                    using (var outMs = new MemoryStream())
                    {
                        cs.CopyTo(outMs);
                        plaintext = outMs.ToArray();
                    }
                }

                try
                {
                    return Deserialize(plaintext);
                }
                finally
                {
                    Array.Clear(plaintext, 0, plaintext.Length);
                }
            }
            finally
            {
                Array.Clear(keyMaterial, 0, keyMaterial.Length);
                Array.Clear(encKey, 0, encKey.Length);
                Array.Clear(macKey, 0, macKey.Length);
            }
        }

        private static byte[] Serialize(VaultData data)
        {
            var serializer = new DataContractJsonSerializer(typeof(VaultData));
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, data);
                return ms.ToArray();
            }
        }

        private static VaultData Deserialize(byte[] bytes)
        {
            var serializer = new DataContractJsonSerializer(typeof(VaultData));
            using (var ms = new MemoryStream(bytes))
            {
                var obj = serializer.ReadObject(ms) as VaultData;
                if (obj == null)
                {
                    return new VaultData();
                }
                if (obj.Accounts == null)
                {
                    obj.Accounts = new List<AccountEntry>();
                }
                return obj;
            }
        }
    }
}
