using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace PasswordVault
{
    public class ImportedTotpAccount
    {
        public string Title { get; set; }
        public string Username { get; set; }
        public string SecretBase32 { get; set; }
    }

    /// <summary>
    /// Pure C# RFC 6238 TOTP generator + Google Authenticator otpauth-migration:// Protobuf decoder.
    /// Zero external dependencies, minimal memory footprint.
    /// </summary>
    public static class TotpHelper
    {
        private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        public static string CleanBase32(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "";
            var sb = new StringBuilder(input.Length);
            foreach (char c in input.ToUpperInvariant())
            {
                if (Base32Alphabet.IndexOf(c) >= 0)
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public static byte[] Base32Decode(string base32)
        {
            string cleaned = CleanBase32(base32);
            if (cleaned.Length == 0) return new byte[0];

            int byteCount = (cleaned.Length * 5) / 8;
            byte[] result = new byte[byteCount];
            int bitBuffer = 0;
            int bitsInBuffer = 0;
            int idx = 0;

            for (int i = 0; i < cleaned.Length; i++)
            {
                int val = Base32Alphabet.IndexOf(cleaned[i]);
                if (val < 0) continue;

                bitBuffer = (bitBuffer << 5) | val;
                bitsInBuffer += 5;

                if (bitsInBuffer >= 8)
                {
                    bitsInBuffer -= 8;
                    if (idx < result.Length)
                    {
                        result[idx++] = (byte)((bitBuffer >> bitsInBuffer) & 0xFF);
                    }
                }
            }

            return result;
        }

        public static string Base32Encode(byte[] data)
        {
            if (data == null || data.Length == 0) return "";
            var sb = new StringBuilder((data.Length * 8 + 4) / 5);
            int bitBuffer = 0;
            int bitsInBuffer = 0;

            for (int i = 0; i < data.Length; i++)
            {
                bitBuffer = (bitBuffer << 8) | data[i];
                bitsInBuffer += 8;
                while (bitsInBuffer >= 5)
                {
                    bitsInBuffer -= 5;
                    sb.Append(Base32Alphabet[(bitBuffer >> bitsInBuffer) & 0x1F]);
                }
            }
            if (bitsInBuffer > 0)
            {
                sb.Append(Base32Alphabet[(bitBuffer << (5 - bitsInBuffer)) & 0x1F]);
            }
            return sb.ToString();
        }

        public static int GetRemainingSeconds(int periodSeconds = 30)
        {
            long unixSeconds = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            int elapsed = (int)(unixSeconds % periodSeconds);
            return periodSeconds - elapsed;
        }

        public static string GenerateCode(string base32Secret, int digits = 6, int periodSeconds = 30)
        {
            long unixSeconds = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            return GenerateCodeAt(base32Secret, unixSeconds, digits, periodSeconds);
        }

        public static string GenerateCodeAt(string base32Secret, long unixSeconds, int digits = 6, int periodSeconds = 30)
        {
            byte[] key = Base32Decode(base32Secret);
            if (key.Length == 0) return "";

            try
            {
                long counter = unixSeconds / periodSeconds;
                byte[] counterBytes = new byte[8];
                for (int i = 7; i >= 0; i--)
                {
                    counterBytes[i] = (byte)(counter & 0xFF);
                    counter >>= 8;
                }

                byte[] hash;
                using (var hmac = new HMACSHA1(key))
                {
                    hash = hmac.ComputeHash(counterBytes);
                }

                int offset = hash[hash.Length - 1] & 0x0F;
                int binary =
                    ((hash[offset] & 0x7F) << 24) |
                    ((hash[offset + 1] & 0xFF) << 16) |
                    ((hash[offset + 2] & 0xFF) << 8) |
                    (hash[offset + 3] & 0xFF);

                int mod = 1;
                for (int i = 0; i < digits; i++) mod *= 10;
                int otp = binary % mod;
                return otp.ToString().PadLeft(digits, '0');
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        public static string FormatCode(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length != 6) return code ?? "";
            return code.Substring(0, 3) + " " + code.Substring(3, 3);
        }

        /// <summary>
        /// Parses:
        /// 1. Google Authenticator export URI: otpauth-migration://offline?data=...
        /// 2. Standard single TOTP URI: otpauth://totp/Issuer:user?secret=...&issuer=...
        /// 3. Raw Base32 secret key
        /// </summary>
        public static List<ImportedTotpAccount> ParseInput(string rawInput)
        {
            var results = new List<ImportedTotpAccount>();
            if (string.IsNullOrWhiteSpace(rawInput)) return results;

            string trimmed = rawInput.Trim();

            if (trimmed.StartsWith("otpauth-migration://", StringComparison.OrdinalIgnoreCase))
            {
                string dataParam = ExtractQueryParam(trimmed, "data");
                if (string.IsNullOrEmpty(dataParam))
                {
                    throw new FormatException("Link otpauth-migration không chứa tham số data.");
                }
                string unescaped = Uri.UnescapeDataString(dataParam).Replace(' ', '+');
                byte[] payload = Convert.FromBase64String(unescaped);
                DecodeMigrationPayload(payload, results);
                return results;
            }

            if (trimmed.StartsWith("otpauth://", StringComparison.OrdinalIgnoreCase))
            {
                var uri = new Uri(trimmed);
                string secret = CleanBase32(ExtractQueryParam(trimmed, "secret"));
                if (string.IsNullOrEmpty(secret))
                {
                    throw new FormatException("Link otpauth:// không chứa mã secret.");
                }
                string issuer = Uri.UnescapeDataString(ExtractQueryParam(trimmed, "issuer") ?? "");
                string label = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
                string title = issuer;
                string user = label;
                int colonIdx = label.IndexOf(':');
                if (colonIdx > 0)
                {
                    if (string.IsNullOrEmpty(title)) title = label.Substring(0, colonIdx).Trim();
                    user = label.Substring(colonIdx + 1).Trim();
                }
                if (string.IsNullOrEmpty(title)) title = string.IsNullOrEmpty(user) ? "Tài khoản 2FA" : user;

                results.Add(new ImportedTotpAccount
                {
                    Title = title,
                    Username = user,
                    SecretBase32 = secret
                });
                return results;
            }

            // Otherwise treat as raw Base32 secret key
            string clean = CleanBase32(trimmed);
            if (clean.Length < 8)
            {
                throw new FormatException("Mã khóa 2FA không hợp lệ (cần link otpauth-migration://, otpauth:// hoặc chuỗi Base32 >= 8 ký tự).");
            }
            results.Add(new ImportedTotpAccount
            {
                Title = "Tài khoản 2FA",
                Username = "",
                SecretBase32 = clean
            });
            return results;
        }

        private static string ExtractQueryParam(string uri, string paramName)
        {
            int qIdx = uri.IndexOf('?');
            if (qIdx < 0 || qIdx + 1 >= uri.Length) return null;
            string query = uri.Substring(qIdx + 1);
            string[] parts = query.Split('&');
            foreach (string part in parts)
            {
                int eq = part.IndexOf('=');
                if (eq > 0)
                {
                    string key = part.Substring(0, eq);
                    if (string.Equals(key, paramName, StringComparison.OrdinalIgnoreCase))
                    {
                        return part.Substring(eq + 1);
                    }
                }
            }
            return null;
        }

        // Minimal Protobuf wire decoder for Google Authenticator MigrationPayload
        // message MigrationPayload { repeated OtpParameters otp_parameters = 1; ... }
        // message OtpParameters { bytes secret = 1; string name = 2; string issuer = 3; ... }
        private static void DecodeMigrationPayload(byte[] data, List<ImportedTotpAccount> output)
        {
            int pos = 0;
            while (pos < data.Length)
            {
                ulong tag = ReadVarint(data, ref pos);
                int fieldNum = (int)(tag >> 3);
                int wireType = (int)(tag & 0x07);

                if (fieldNum == 1 && wireType == 2)
                {
                    int len = (int)ReadVarint(data, ref pos);
                    if (pos + len > data.Length) break;
                    var item = DecodeOtpParameters(data, pos, len);
                    if (item != null && !string.IsNullOrEmpty(item.SecretBase32))
                    {
                        output.Add(item);
                    }
                    pos += len;
                }
                else
                {
                    SkipField(data, ref pos, wireType);
                }
            }
        }

        private static ImportedTotpAccount DecodeOtpParameters(byte[] data, int start, int length)
        {
            int pos = start;
            int end = start + length;
            byte[] secret = null;
            string name = "";
            string issuer = "";

            while (pos < end)
            {
                ulong tag = ReadVarint(data, ref pos);
                int fieldNum = (int)(tag >> 3);
                int wireType = (int)(tag & 0x07);

                if (wireType == 2)
                {
                    int len = (int)ReadVarint(data, ref pos);
                    if (pos + len > end) break;
                    if (fieldNum == 1)
                    {
                        secret = new byte[len];
                        Buffer.BlockCopy(data, pos, secret, 0, len);
                    }
                    else if (fieldNum == 2)
                    {
                        name = Encoding.UTF8.GetString(data, pos, len);
                    }
                    else if (fieldNum == 3)
                    {
                        issuer = Encoding.UTF8.GetString(data, pos, len);
                    }
                    pos += len;
                }
                else
                {
                    SkipField(data, ref pos, wireType);
                }
            }

            if (secret == null || secret.Length == 0) return null;

            string title = issuer;
            string user = name;
            int colon = name.IndexOf(':');
            if (colon > 0)
            {
                if (string.IsNullOrEmpty(title)) title = name.Substring(0, colon).Trim();
                user = name.Substring(colon + 1).Trim();
            }
            if (string.IsNullOrEmpty(title)) title = string.IsNullOrEmpty(user) ? "Google Authenticator" : user;

            return new ImportedTotpAccount
            {
                Title = title,
                Username = user,
                SecretBase32 = Base32Encode(secret)
            };
        }

        private static ulong ReadVarint(byte[] data, ref int pos)
        {
            ulong result = 0;
            int shift = 0;
            while (pos < data.Length && shift < 64)
            {
                byte b = data[pos++];
                result |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
                shift += 7;
            }
            return result;
        }

        private static void SkipField(byte[] data, ref int pos, int wireType)
        {
            if (wireType == 0) ReadVarint(data, ref pos);
            else if (wireType == 1) pos += 8;
            else if (wireType == 2) pos += (int)ReadVarint(data, ref pos);
            else if (wireType == 5) pos += 4;
            else pos = data.Length;
        }
    }
}
