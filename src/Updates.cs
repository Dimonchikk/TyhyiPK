// Тихий ПК — оновлення: сама питає GitHub (одразу після запуску й щогодини), який номер останнього релізу.
// Якщо ввімкнено «Оновлювати самостійно», завантажує інсталятор з релізу, звіряє його контрольну суму SHA-256
// з тією, що показує GitHub, і ставить нову версію тихо, коли ти не користуєшся ПК (налаштування зберігаються).
using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace TyhyiPK
{
    static class Updates
    {
        public const string Repo = "Dimonchikk/TyhyiPK";
        public const string Download = "https://github.com/" + Repo + "/releases/latest/download/Tykhyi-PK-setup.exe";
        public const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";
        public const string Telegram = "https://t.me/tyhyi_pk";   // канал з оновленнями
        static readonly TimeSpan Every = TimeSpan.FromMinutes(55);   // сама перевіряє щогодини (і одразу після запуску)

        public static bool Enabled
        {
            get { return Settings.GetBool("UpdateCheck", true); }
            set { Settings.SetBool("UpdateCheck", value); }
        }

        // Оновлюватися самостійно: завантажити й встановити без кнопок.
        public static bool Auto
        {
            get { return Settings.GetBool("UpdateAuto", true); }
            set { Settings.SetBool("UpdateAuto", value); }
        }

        // Новіша версія, якщо вона є (запам'ятовується між запусками), інакше null.
        public static string Latest
        {
            get
            {
                string v = Settings.Get("UpdateLatest", "");
                return v != "" && Newer(v, AppVersion.Text) ? v : null;
            }
        }

        // a новіша за b? Порівнюються числа: 3.10 новіша за 3.9.
        public static bool Newer(string a, string b)
        {
            int[] x = Parts(a), y = Parts(b);
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
                if (p != q) return p > q;
            }
            return false;
        }

        static int[] Parts(string v)
        {
            var list = new System.Collections.Generic.List<int>();
            foreach (string s in (v ?? "").TrimStart('v', 'V').Split('.'))
            {
                int n;
                list.Add(int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : 0);
            }
            return list.ToArray();
        }

        // Номер останнього опублікованого релізу або null (немає інтернету тощо).
        public static string Fetch()
        {
            try
            {
                try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }   // TLS 1.2
                var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repo + "/releases/latest");
                req.UserAgent = "TyhyiPK/" + AppVersion.Text;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 15000;
                req.ReadWriteTimeout = 15000;
                using (var resp = req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream()))
                {
                    string json = sr.ReadToEnd();
                    var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"[vV]?([0-9]+(?:\\.[0-9]+)*)\"");
                    if (!m.Success) return null;
                    // Контрольна сума інсталятора, яку рахує сам GitHub, — щоб перевірити завантажений файл.
                    var n = Regex.Match(json, "\"name\"\\s*:\\s*\"Tykhyi-PK-setup\\.exe\"");
                    var d = n.Success ? Regex.Match(json.Substring(n.Index, Math.Min(6000, json.Length - n.Index)), "\"digest\"\\s*:\\s*\"sha256:([0-9a-fA-F]{64})\"") : Match.Empty;
                    Settings.Set("UpdateDigest", d.Success ? m.Groups[1].Value + ":" + d.Groups[1].Value.ToLowerInvariant() : "");
                    return m.Groups[1].Value;
                }
            }
            catch { return null; }
        }

        // Чи пора перевіряти (раз на ~добу).
        public static bool Due
        {
            get
            {
                long ticks;
                if (!long.TryParse(Settings.Get("UpdateLast", "0"), out ticks)) return true;
                return DateTime.UtcNow - new DateTime(Math.Max(0, Math.Min(ticks, DateTime.MaxValue.Ticks)), DateTimeKind.Utc) >= Every;
            }
        }

        // Перевірити зараз. Повертає номер останнього релізу (або null, якщо не вдалося).
        public static string CheckNow()
        {
            string v = Fetch();
            if (v == null) return null;
            Settings.Set("UpdateLast", DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture));
            Settings.Set("UpdateLatest", v);
            return v;
        }
    
        static string UpdDir { get { return Path.Combine(Path.GetTempPath(), "TyhyiPK-update"); } }

        // Завантажити інсталятор версії v і перевірити: SHA-256 збігається з GitHub, усередині та сама версія.
        // Повертає шлях до перевіреного файлу або null.
        public static string DownloadVerified(string v, out string error)
        {
            error = null;
            string dg = Settings.Get("UpdateDigest", "");
            string want = dg.StartsWith(v + ":") ? dg.Substring(v.Length + 1) : "";
            if (want.Length != 64) { error = "GitHub не дав контрольну суму файлу"; return null; }
            string dir = Path.Combine(UpdDir, v), file = Path.Combine(dir, "Tykhyi-PK-setup.exe");
            try
            {
                if (File.Exists(file) && Sha256(file) == want) return file;
                Directory.CreateDirectory(dir);
                string part = file + ".part";
                try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
                var req = (HttpWebRequest)WebRequest.Create("https://github.com/" + Repo + "/releases/download/v" + v + "/Tykhyi-PK-setup.exe");
                req.UserAgent = "TyhyiPK/" + AppVersion.Text;
                req.Timeout = 30000;
                req.ReadWriteTimeout = 60000;
                using (var resp = req.GetResponse())
                using (var src = resp.GetResponseStream())
                using (var dst = File.Create(part))
                    src.CopyTo(dst);
                if (Sha256(part) != want) { File.Delete(part); error = "контрольна сума не збіглася"; return null; }
                string inner = null;
                try { inner = AssemblyName.GetAssemblyName(part).Version.ToString(); } catch { }
                if (inner == null || Newer(inner, v) || Newer(v, inner)) { File.Delete(part); error = "у файлі не та версія"; return null; }
                if (File.Exists(file)) File.Delete(file);
                File.Move(part, file);
                return file;
            }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }

        // Прибрати завантажені інсталятори старих версій.
        public static void CleanDownloads()
        {
            try { if (Directory.Exists(UpdDir)) Directory.Delete(UpdDir, true); } catch { }
        }
    }
}
