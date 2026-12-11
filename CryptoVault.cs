using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace CortXWinApp {
    public static class CryptoVault {
        private const string ALPHABET = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const string VERIFY_KEY_HASH = "e8b494a3cb2994d628123c45c32c8d4ff2832423d8d83059aa63e1f45cc54d11";
        private const string APP_SALT = "cx_official_master_v7_salt_9f3a";
        private const string KEY_SCOPE = "CORTEX_OFFICIAL_MASTER_V7";
        private const int M = 61;
        private static readonly int[] K_PART = new int[]{ 190, 65, 132, 125, 91, 37, 44, 195, 158, 160, 50, 112, 48, 109, 141, 253, 44, 39, 77, 237, 189, 38, 53, 235, 8, 160, 227, 81, 10, 135, 178, 223 };

        private static byte[] Sha256Bytes(byte[] data) {
            using (var sha = SHA256.Create()) return sha.ComputeHash(data);
        }

        private static bool FixedEquals(byte[] a, byte[] b) {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private static string ToHex(byte[] b) {
            return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
        }

        public static byte[] ReadEmbedded(string suffix) {
            var asm = Assembly.GetExecutingAssembly();
            foreach (var name in asm.GetManifestResourceNames()) {
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) {
                    using (var s = asm.GetManifestResourceStream(name))
                    using (var ms = new MemoryStream()) {
                        s.CopyTo(ms);
                        return ms.ToArray();
                    }
                }
            }
            throw new FileNotFoundException("Asset missing: " + suffix);
        }

        public static string GetDeviceCode() {
            try {
                string guid = "";
                try {
                    using (var rk = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography")) {
                        if (rk != null && rk.GetValue("MachineGuid") != null) guid = rk.GetValue("MachineGuid").ToString();
                    }
                } catch {}
                if (string.IsNullOrEmpty(guid)) guid = Environment.MachineName;
                string nonceDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CortXApps");
                Directory.CreateDirectory(nonceDir);
                string noncePath = Path.Combine(nonceDir, "HTML_إلى_APK_و_exe_خفيف_cx_nonce.dat");
                string installNonce = "";
                try {
                    if (File.Exists(noncePath)) installNonce = File.ReadAllText(noncePath).Trim();
                    if (string.IsNullOrEmpty(installNonce)) {
                        byte[] rnd = new byte[16];
                        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(rnd);
                        installNonce = ToHex(rnd);
                        File.WriteAllText(noncePath, installNonce);
                    }
                } catch { installNonce = "HTML_إلى_APK_و_exe_خفيف"; }
                string raw = guid + "|" + Environment.MachineName + "|" + Environment.ProcessorCount + "|HTML_إلى_APK_و_exe_خفيف|" + installNonce + "|" + APP_SALT;
                byte[] h = Sha256Bytes(Encoding.UTF8.GetBytes(raw));
                for (int r = 0; r < 3; r++) h = Sha256Bytes(h);
                var sb = new StringBuilder(14);
                for (int i = 0; i < 12; i++) {
                    if (i == 4 || i == 8) sb.Append('-');
                    sb.Append(ALPHABET[h[i] % 32]);
                }
                return sb.ToString();
            } catch { return "WIN0-0000-0000"; }
        }

        private static byte[] DeriveWrapKey(string deviceCode, string expiry) {
            byte[] h = Sha256Bytes(Encoding.UTF8.GetBytes("CX-WRAP-V2|" + deviceCode + "|" + KEY_SCOPE + "|" + expiry + "|" + APP_SALT));
            for (int i = 0; i < 2000; i++) {
                byte[] suf = Encoding.UTF8.GetBytes("|" + i + "|" + deviceCode);
                byte[] comb = new byte[h.Length + suf.Length];
                Buffer.BlockCopy(h, 0, comb, 0, h.Length);
                Buffer.BlockCopy(suf, 0, comb, h.Length, suf.Length);
                h = Sha256Bytes(comb);
            }
            return h;
        }

        private static byte[] B64UrlDecode(string s) {
            string t = s.Replace('-', '+').Replace('_', '/');
            while (t.Length % 4 != 0) t += "=";
            return Convert.FromBase64String(t);
        }

        private static string DecryptAesPayload(byte[] encAll, byte[] aesKey) {
            int macOff = encAll.Length - 32;
            byte[] ivAndCipher = new byte[macOff];
            byte[] fileMac = new byte[32];
            Buffer.BlockCopy(encAll, 0, ivAndCipher, 0, macOff);
            Buffer.BlockCopy(encAll, macOff, fileMac, 0, 32);
            using (var hmac = new HMACSHA256(aesKey)) {
                byte[] calcMac = hmac.ComputeHash(ivAndCipher);
                if (!FixedEquals(calcMac, fileMac)) throw new Exception("ملف التطبيق تالف أو معدل!");
            }
            byte[] iv = new byte[16];
            byte[] cipher = new byte[macOff - 16];
            Buffer.BlockCopy(ivAndCipher, 0, iv, 0, 16);
            Buffer.BlockCopy(ivAndCipher, 16, cipher, 0, cipher.Length);
            byte[] plain = null;
            try {
                using (var aes = Aes.Create()) {
                    aes.Key = aesKey; aes.IV = iv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                    using (var dec = aes.CreateDecryptor()) {
                        plain = dec.TransformFinalBlock(cipher, 0, cipher.Length);
                        return Encoding.UTF8.GetString(plain);
                    }
                }
            } finally {
                if (plain != null) Array.Clear(plain, 0, plain.Length);
            }
        }

        public static string DecryptBundled(string assetSuffix) {
            byte[] k = new byte[K_PART.Length];
            for (int i = 0; i < K_PART.Length; i++) k[i] = (byte)((K_PART[i] ^ ((M + i * 31) & 0xFF)) & 0xFF);
            try { return DecryptAesPayload(ReadEmbedded(assetSuffix), k); }
            finally { Array.Clear(k, 0, k.Length); }
        }

        public static string VerifyAndDecryptPaid(string token, out long remDays) {
            remDays = -1;
            if (string.IsNullOrWhiteSpace(token)) throw new Exception("الرجاء إدخال رمز التفعيل.");
            string clean = token.Trim().Replace(" ", "").Replace("\n", "").Replace("\r", "").Replace("\t", "");
            var parts = clean.Split('.');
            if (parts.Length != 4 || parts[0] != "CX2") throw new Exception("صيغة رمز التفعيل غير صحيحة (يجب أن يبدأ بـ CX2.).");
            string exp = parts[1], wrappedB64 = parts[2], macB64 = parts[3];

            if (exp != "LIFETIME") {
                DateTime expDt;
                if (DateTime.TryParseExact(exp, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out expDt)) {
                    if (DateTime.Now.Date > expDt.Date) throw new Exception("انتهت صلاحية اشتراكك — تواصل معنا للتجديد.");
                    remDays = Math.Max(0, (long)(expDt.Date - DateTime.Now.Date).TotalDays);
                }
            }

            string dev = GetDeviceCode();
            byte[] wrapped = B64UrlDecode(wrappedB64);
            if (wrapped.Length != 32) throw new Exception("رمز التفعيل تالف.");
            byte[] wrapKey = DeriveWrapKey(dev, exp);
            byte[] aesKey = new byte[32];
            try {
                for (int i = 0; i < 32; i++) aesKey[i] = (byte)(wrapped[i] ^ wrapKey[i]);
                using (var ms = new MemoryStream()) {
                    byte[] p1 = Encoding.UTF8.GetBytes("CX-VERIFY-V2|");
                    byte[] p2 = Encoding.UTF8.GetBytes("|" + APP_SALT);
                    ms.Write(p1, 0, p1.Length);
                    ms.Write(aesKey, 0, aesKey.Length);
                    ms.Write(p2, 0, p2.Length);
                    string candHash = ToHex(Sha256Bytes(ms.ToArray()));
                    if (candHash != VERIFY_KEY_HASH) throw new Exception("رمز التفعيل غير صالح أو مخصص لجهاز آخر!");
                }
                using (var hmac = new HMACSHA256(aesKey)) {
                    byte[] expMac = hmac.ComputeHash(Encoding.UTF8.GetBytes("CX2|" + dev + "|" + KEY_SCOPE + "|" + exp + "|" + wrappedB64));
                    byte[] expMac16 = new byte[16];
                    Buffer.BlockCopy(expMac, 0, expMac16, 0, 16);
                    if (!FixedEquals(expMac16, B64UrlDecode(macB64))) throw new Exception("توقيع رمز التفعيل غير صالح!");
                }
                return DecryptAesPayload(ReadEmbedded("app.enc"), aesKey);
            } finally {
                Array.Clear(wrapKey, 0, wrapKey.Length);
                Array.Clear(aesKey, 0, aesKey.Length);
            }
        }
    }
}
