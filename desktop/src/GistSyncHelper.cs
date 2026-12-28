using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace PasswordVault
{
    public class SyncConfig
    {
        public string Token { get; set; }
        public string GistId { get; set; }
        public bool AutoPush { get; set; }
        public string LastSync { get; set; }

        public SyncConfig()
        {
            Token = "";
            GistId = "";
            AutoPush = true;
            LastSync = "";
        }
    }

    /// <summary>
    /// Zero-Knowledge GitHub Private Gist Sync compatible with B1n Everyday PWA (sync.js).
    /// - Encrypts local config with Windows DPAPI (CurrentUser).
    /// - Preserves iPhone habits & notes in b1n-everyday-sync.json when pushing vault.dat.
    /// </summary>
    public static class GistSyncHelper
    {
        private const string ApiBase = "https://api.github.com/gists";
        private const string SyncFileName = "b1n-everyday-sync.json";
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };

        static GistSyncHelper()
        {
            try
            {
                // TLS 1.2 (3072) + TLS 1.3 (12288)
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288;
            }
            catch
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            }
        }

        public static SyncConfig LoadConfig(string configPath)
        {
            if (string.IsNullOrEmpty(configPath) || !File.Exists(configPath)) return null;
            try
            {
                byte[] protectedBytes = File.ReadAllBytes(configPath);
                byte[] raw = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
                string json = Encoding.UTF8.GetString(raw);
                Array.Clear(raw, 0, raw.Length);
                return Json.Deserialize<SyncConfig>(json);
            }
            catch
            {
                return null;
            }
        }

        public static void SaveConfig(string configPath, SyncConfig cfg)
        {
            string json = Json.Serialize(cfg);
            byte[] raw = Encoding.UTF8.GetBytes(json);
            try
            {
                byte[] protectedBytes = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
                string tmp = configPath + ".tmp";
                File.WriteAllBytes(tmp, protectedBytes);
                if (File.Exists(configPath)) File.Delete(configPath);
                File.Move(tmp, configPath);
            }
            finally
            {
                Array.Clear(raw, 0, raw.Length);
            }
        }

        public static void DeleteConfig(string configPath)
        {
            try { if (File.Exists(configPath)) File.Delete(configPath); } catch { }
        }

        public static bool TryParseQuickString(string input, out string gistId, out string token)
        {
            gistId = "";
            token = "";
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            if (s.StartsWith("b1n-sync://", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring("b1n-sync://".Length);
            }
            int sep = s.IndexOf('|');
            if (sep <= 0) return false;
            gistId = s.Substring(0, sep).Trim();
            token = s.Substring(sep + 1).Trim();
            return !string.IsNullOrEmpty(gistId) && !string.IsNullOrEmpty(token);
        }

        public static string FormatQuickString(string gistId, string token)
        {
            return "b1n-sync://" + (gistId ?? "").Trim() + "|" + (token ?? "").Trim();
        }

        private static string SendJson(string method, string url, string token, string jsonBody)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.UserAgent = "B1n-Password-Desktop";
            req.Accept = "application/vnd.github+json";
            req.Headers["Authorization"] = "Bearer " + token.Trim();
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;

            if (jsonBody != null)
            {
                byte[] bodyBytes = Encoding.UTF8.GetBytes(jsonBody);
                req.ContentType = "application/json; charset=utf-8";
                req.ContentLength = bodyBytes.Length;
                using (var s = req.GetRequestStream())
                {
                    s.Write(bodyBytes, 0, bodyBytes.Length);
                }
            }

            try
            {
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
            catch (WebException wex)
            {
                HttpStatusCode code = 0;
                string detail = "";
                var errResp = wex.Response as HttpWebResponse;
                if (errResp != null)
                {
                    code = errResp.StatusCode;
                    try
                    {
                        using (var sr = new StreamReader(errResp.GetResponseStream(), Encoding.UTF8))
                        {
                            var parsed = Json.DeserializeObject(sr.ReadToEnd()) as Dictionary<string, object>;
                            if (parsed != null && parsed.ContainsKey("message") && parsed["message"] != null)
                                detail = parsed["message"].ToString();
                        }
                    }
                    catch { }
                }
                if (code == HttpStatusCode.Unauthorized) throw new Exception("Token GitHub không hợp lệ hoặc đã hết hạn.");
                if (code == HttpStatusCode.Forbidden) throw new Exception("Token thiếu quyền 'gist' hoặc bị giới hạn tốc độ.");
                if (code == HttpStatusCode.NotFound) throw new Exception("Không tìm thấy Gist ID này (hoặc Token không có quyền truy cập).");
                throw new Exception("Lỗi kết nối GitHub (" + (int)code + "): " + (!string.IsNullOrEmpty(detail) ? detail : wex.Message));
            }
        }

        private static Dictionary<string, object> FetchExistingPayload(string token, string gistId)
        {
            string respText = SendJson("GET", ApiBase + "/" + Uri.EscapeDataString(gistId.Trim()), token, null);
            var root = Json.DeserializeObject(respText) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("files")) return null;
            var files = root["files"] as Dictionary<string, object>;
            if (files == null || !files.ContainsKey(SyncFileName)) return null;
            var fileObj = files[SyncFileName] as Dictionary<string, object>;
            if (fileObj == null) return null;

            string content = fileObj.ContainsKey("content") && fileObj["content"] != null ? fileObj["content"].ToString() : "";
            bool truncated = fileObj.ContainsKey("truncated") && fileObj["truncated"] is bool && (bool)fileObj["truncated"];
            if (truncated && fileObj.ContainsKey("raw_url") && fileObj["raw_url"] != null)
            {
                using (var wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers.Add("User-Agent", "B1n-Password-Desktop");
                    content = wc.DownloadString(fileObj["raw_url"].ToString());
                }
            }
            if (string.IsNullOrWhiteSpace(content)) return null;
            return Json.DeserializeObject(content) as Dictionary<string, object>;
        }

        /// <summary>
        /// Pushes encrypted vault.dat to GitHub Secret Gist while preserving iPhone habits & notes.
        /// Creates a new Secret Gist if cfg.GistId is empty.
        /// </summary>
        public static string PushVault(SyncConfig cfg, string vaultPath)
        {
            if (cfg == null || string.IsNullOrWhiteSpace(cfg.Token))
                throw new Exception("Chưa nhập GitHub Token.");
            if (!File.Exists(vaultPath))
                throw new Exception("Chưa có file vault.dat để đẩy lên.");

            byte[] vaultBytes = File.ReadAllBytes(vaultPath);
            string b64 = Convert.ToBase64String(vaultBytes);

            Dictionary<string, object> payload = null;
            if (!string.IsNullOrWhiteSpace(cfg.GistId))
            {
                try { payload = FetchExistingPayload(cfg.Token, cfg.GistId); }
                catch { payload = null; }
            }
            if (payload == null)
            {
                payload = new Dictionary<string, object>
                {
                    { "version", 1 },
                    { "habits", new object[0] },
                    { "notes", new object[0] }
                };
            }

            payload["version"] = 1;
            payload["updatedAt"] = DateTime.UtcNow.ToString("o");
            payload["vault_pvlt_b64"] = b64;

            string fileContent = Json.Serialize(payload);
            var filesDict = new Dictionary<string, object>
            {
                { SyncFileName, new Dictionary<string, object> { { "content", fileContent } } }
            };

            string respText;
            if (string.IsNullOrWhiteSpace(cfg.GistId))
            {
                var reqBody = new Dictionary<string, object>
                {
                    { "description", "B1n Everyday Encrypted Sync (Zero-Knowledge PVLT)" },
                    { "public", false },
                    { "files", filesDict }
                };
                respText = SendJson("POST", ApiBase, cfg.Token, Json.Serialize(reqBody));
            }
            else
            {
                var reqBody = new Dictionary<string, object>
                {
                    { "files", filesDict }
                };
                respText = SendJson("PATCH", ApiBase + "/" + Uri.EscapeDataString(cfg.GistId.Trim()), cfg.Token, Json.Serialize(reqBody));
            }

            var respObj = Json.DeserializeObject(respText) as Dictionary<string, object>;
            if (respObj != null && respObj.ContainsKey("id") && respObj["id"] != null)
            {
                cfg.GistId = respObj["id"].ToString();
            }
            cfg.LastSync = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            return cfg.GistId;
        }

        /// <summary>
        /// Pulls encrypted vault.dat from GitHub Secret Gist and atomically writes it to vaultPath.
        /// Returns true if a valid PVLT vault was downloaded and written.
        /// </summary>
        public static bool PullVault(SyncConfig cfg, string vaultPath)
        {
            if (cfg == null || string.IsNullOrWhiteSpace(cfg.Token) || string.IsNullOrWhiteSpace(cfg.GistId))
                throw new Exception("Cần có đủ GitHub Token và Gist ID để tải về.");

            var payload = FetchExistingPayload(cfg.Token, cfg.GistId);
            if (payload == null || !payload.ContainsKey("vault_pvlt_b64") || payload["vault_pvlt_b64"] == null)
            {
                throw new Exception("Gist chưa có dữ liệu kho mật khẩu (vault_pvlt_b64 trống).");
            }

            string b64 = payload["vault_pvlt_b64"].ToString();
            if (string.IsNullOrWhiteSpace(b64))
            {
                throw new Exception("Gist chưa có dữ liệu kho mật khẩu. Hãy đẩy từ thiết bị kia trước.");
            }

            byte[] bytes = Convert.FromBase64String(b64);
            if (bytes.Length < 85 || bytes[0] != 0x50 || bytes[1] != 0x56 || bytes[2] != 0x4C || bytes[3] != 0x54)
            {
                throw new Exception("Dữ liệu trên Gist không phải định dạng chuẩn PVLT.");
            }

            string tmp = vaultPath + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            if (File.Exists(vaultPath)) File.Delete(vaultPath);
            File.Move(tmp, vaultPath);
            cfg.LastSync = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            return true;
        }
    }
}
