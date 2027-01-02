// Тихий ПК — «Мережа» людською мовою: хто стоїть за адресою і скільки програма зараз завантажує.
// Назви беруться з кешу DNS самої Windows та зі зворотного запиту DNS; стороннім службам адреси не надсилаються.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;

namespace TyhyiPK
{
    static class NetNames
    {
        static readonly Dictionary<string, string> known = new Dictionary<string, string>();   // IP → назва вузла ("" — не вдалося дізнатися)
        static readonly HashSet<string> wanted = new HashSet<string>();
        static readonly Dictionary<string, DateTime> retry = new Dictionary<string, DateTime>();

        // Власні мережі великих компаній: для адрес, чию назву DNS не знає.
        static string Range(byte[] b)
        {
            if (b.Length != 4) return null;
            int x = b[0], y = b[1], z = b[2];
            if (x == 149 && y == 154 && z >= 160 && z < 176 || x == 91 && y == 108) return "Telegram";
            if (x == 160 && y == 79 && z >= 104 && z < 112) return "Claude";
            if (x == 140 && y == 82 && z >= 112 && z < 128) return "GitHub";
            if (x == 142 && (y == 250 || y == 251) || x == 172 && (y == 217 || y == 253) || x == 216 && y == 58 && z >= 192 && z < 224 || x == 74 && y == 125) return "Google";
            if (x == 52 && y >= 96 && y < 112 || x == 40 && y >= 64 && y < 128 || x == 13 && y == 107 || x == 150 && y == 171 || x == 204 && y == 79 && z >= 195 && z < 198 || x == 20 || x == 4 && y >= 144) return "Microsoft";
            if (x == 104 && y >= 16 && y < 32 || x == 172 && y >= 64 && y < 72 || x == 162 && (y == 158 || y == 159)) return "сервери Cloudflare";
            if (x == 151 && y == 101) return "сервери Fastly";
            return null;
        }

        static DateTime cacheAt = DateTime.MinValue;

        static readonly string[][] Brands =
        {
            new[] { "YouTube", "youtube.com", "ytimg.com", "googlevideo.com", "youtu.be" },
            new[] { "Google", "google.com", "1e100.net", "googleapis.com", "gstatic.com", "googleusercontent.com", "gvt1.com", "gvt2.com", "google.com.ua", "doubleclick.net", "app-measurement.com", "googlesyndication.com", "google-analytics.com", "googletagmanager.com" },
            new[] { "Claude", "claude.ai", "anthropic.com", "claudeusercontent.com", "claude.com" },
            new[] { "ChatGPT", "openai.com", "chatgpt.com", "oaiusercontent.com" },
            new[] { "Microsoft", "microsoft.com", "windows.com", "windowsupdate.com", "live.com", "office.com", "office.net", "office365.com", "msedge.net", "a-msedge.net", "l-msedge.net", "azure.com", "azureedge.net", "windows.net", "msn.com", "bing.com", "skype.com", "microsoftonline.com", "msftconnecttest.com", "outlook.com", "s-microsoft.com", "trafficmanager.net", "msauth.net", "sharepoint.com", "azurefd.net" },
            new[] { "Telegram", "telegram.org", "t.me", "telegram.me" },
            new[] { "Steam", "steampowered.com", "steamcontent.com", "steamserver.net", "steamstatic.com", "steamcommunity.com" },
            new[] { "Discord", "discord.com", "discord.gg", "discordapp.com", "discordapp.net", "discord.media" },
            new[] { "Epic Games", "epicgames.com", "epicgames.dev", "fortnite.com", "unrealengine.com" },
            new[] { "Roblox", "roblox.com", "rbxcdn.com" },
            new[] { "Facebook", "facebook.com", "fbcdn.net", "facebook.net" }, new[] { "Instagram", "instagram.com", "cdninstagram.com" }, new[] { "WhatsApp", "whatsapp.com", "whatsapp.net" },
            new[] { "Viber", "viber.com" }, new[] { "TikTok", "tiktok.com", "tiktokcdn.com", "tiktokv.com" }, new[] { "Spotify", "spotify.com", "scdn.co", "spotifycdn.com" },
            new[] { "Netflix", "netflix.com", "nflxvideo.net" }, new[] { "Twitch", "twitch.tv", "ttvnw.net" }, new[] { "GitHub", "github.com", "githubusercontent.com", "github.io", "githubapp.com" },
            new[] { "Tailscale", "tailscale.com", "tailscale.io", "ts.net" }, new[] { "NVIDIA", "nvidia.com", "geforce.com", "nvidiagrid.net" }, new[] { "AMD", "amd.com" }, new[] { "Lenovo", "lenovo.com", "lenovomm.com" },
            new[] { "Apple", "apple.com", "icloud.com", "aaplimg.com", "mzstatic.com" }, new[] { "Mozilla", "mozilla.org", "mozilla.com", "firefox.com", "mozilla.net" }, new[] { "Opera", "opera.com" },
            new[] { "Adobe", "adobe.com", "adobe.io", "typekit.net" }, new[] { "Dropbox", "dropbox.com", "dropboxapi.com" }, new[] { "Zoom", "zoom.us" }, new[] { "Battle.net", "battle.net", "blizzard.com" },
            new[] { "EA", "ea.com", "origin.com" }, new[] { "Ubisoft", "ubisoft.com", "ubi.com" }, new[] { "Riot Games", "riotgames.com", "pvp.net" }, new[] { "Ollama", "ollama.com", "ollama.ai" },
            new[] { "сервери Amazon", "amazonaws.com", "cloudfront.net", "awsglobalaccelerator.com" }, new[] { "сервери Cloudflare", "cloudflare.com", "cloudflare.net", "one.one.one.one" },
            new[] { "сервери Akamai", "akamaitechnologies.com", "akamaiedge.net", "akamai.net", "akadns.net", "edgekey.net", "edgesuite.net" }, new[] { "сервери Fastly", "fastly.net", "fastlylb.net" },
            new[] { "сервери Google", "bc.googleusercontent.com" },
        };

        // Назва для людини: відома компанія або коротка адреса сайту.
        public static string Brand(string host)
        {
            host = (host ?? "").Trim().TrimEnd('.').ToLowerInvariant();
            if (host == "") return null;
            string best = null;
            int len = 0;
            foreach (var b in Brands)
                for (int i = 1; i < b.Length; i++)
                    if (b[i].Length > len && (host == b[i] || host.EndsWith("." + b[i]))) { best = b[0]; len = b[i].Length; }
            if (best != null) return best;
            var p = host.Split('.');
            if (p.Length < 2) return null;
            int take = p.Length > 2 && p[p.Length - 1].Length == 2 && (p[p.Length - 2].Length <= 3) ? 3 : 2;      // rozetka.com.ua, bbc.co.uk
            return string.Join(".", p.Skip(p.Length - take));
        }

        public static string Of(IPAddress ip)
        {
            string key = ip.ToString(), host;
            var b = ip.GetAddressBytes();
            lock (known)
            {
                DateTime again;
                if (!known.TryGetValue(key, out host) || host == "" && (!retry.TryGetValue(key, out again) || DateTime.UtcNow > again)) { wanted.Add(key); retry[key] = DateTime.UtcNow.AddSeconds(30); }
            }
            return Brand(host) ?? Range(b) ?? key;
        }

        // Дізнатися назви нових адрес (у фоновому потоці; до наступного оновлення списку вони вже будуть).
        public static void Learn()
        {
            List<string> ask;
            lock (known) ask = wanted.ToList();
            if (ask.Count == 0) return;
            if ((DateTime.UtcNow - cacheAt).TotalSeconds > 2)
            {
                cacheAt = DateTime.UtcNow;
                try
                {
                    using (var s = new ManagementObjectSearcher(@"root\StandardCimv2", "SELECT Entry, Data, Type FROM MSFT_DNSClientCache"))
                        foreach (ManagementObject o in s.Get())
                            using (o)
                            {
                                int type = Convert.ToInt32(o["Type"]);
                                if (type != 1 && type != 28) continue;
                                IPAddress a;
                                string entry = Convert.ToString(o["Entry"]);
                                if (entry == "" || !IPAddress.TryParse(Convert.ToString(o["Data"]), out a)) continue;
                                lock (known) { string k = a.ToString(); if (wanted.Contains(k)) { known[k] = entry; wanted.Remove(k); } }
                            }
                }
                catch { }
            }
            lock (known) ask = wanted.Take(12).ToList();
            foreach (string q in ask)
            {
                string ip = q;
                lock (known) wanted.Remove(ip);
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string host = "";
                    try { host = Dns.GetHostEntry(IPAddress.Parse(ip)).HostName; if (host == ip) host = ""; } catch { }
                    lock (known) { if (known.Count > 3000) known.Clear(); known[ip] = host; }
                });
            }
        }

        public static string Test()
        {
            var t = new[] { "waw07s05-in-f3.1e100.net|Google", "rr4---sn-x.googlevideo.com|YouTube", "api.anthropic.com|Claude", "67.1.2.34.bc.googleusercontent.com|сервери Google", "www.rozetka.com.ua|rozetka.com.ua",
                "cdn.example.org|example.org", "settings-win.data.microsoft.com|Microsoft", "notgoogle.com|notgoogle.com" };
            foreach (var x in t) { var p = x.Split('|'); if (Brand(p[0]) != p[1]) return p[0] + " → " + Brand(p[0]); }
            return Brand("") == null ? null : "порожня назва";
        }
    }

    // Скільки байтів за секунду отримує кожне TCP-з'єднання (лічильники самої Windows, потрібні права адміністратора).
    // QUIC (частина сайтів у Chrome) іде повз TCP, тож його тут не видно.
    static class NetSpeed
    {
        [DllImport("iphlpapi.dll")]
        static extern uint SetPerTcpConnectionEStats(byte[] row, int type, byte[] rw, uint rwVer, uint rwSize, uint offset);
        [DllImport("iphlpapi.dll")]
        static extern uint SetPerTcp6ConnectionEStats(byte[] row, int type, byte[] rw, uint rwVer, uint rwSize, uint offset);
        [DllImport("iphlpapi.dll")]
        static extern uint GetPerTcpConnectionEStats(byte[] row, int type, byte[] rw, uint rwVer, uint rwSize, IntPtr ros, uint rosVer, uint rosSize, byte[] rod, uint rodVer, uint rodSize);
        [DllImport("iphlpapi.dll")]
        static extern uint GetPerTcp6ConnectionEStats(byte[] row, int type, byte[] rw, uint rwVer, uint rwSize, IntPtr ros, uint rosVer, uint rosSize, byte[] rod, uint rodVer, uint rodSize);

        const int Data = 1;      // TcpConnectionEstatsData
        static Dictionary<string, ulong> prev = new Dictionary<string, ulong>(), next = new Dictionary<string, ulong>();
        static DateTime prevAt = DateTime.MinValue, now = DateTime.MinValue;

        public static double Read(Conn c)
        {
            try
            {
                if (now == DateTime.MinValue) now = DateTime.UtcNow;
                bool v4 = c.Row.Length == 20;
                string key = BitConverter.ToString(c.Row, 4);
                ulong was;
                bool seen = prev.TryGetValue(key, out was);
                if (!seen)
                {
                    var on = new byte[] { 1 };
                    if ((v4 ? SetPerTcpConnectionEStats(c.Row, Data, on, 0, 1, 0) : SetPerTcp6ConnectionEStats(c.Row, Data, on, 0, 1, 0)) != 0) return 0;
                }
                var rw = new byte[1];
                var rod = new byte[96];
                if ((v4 ? GetPerTcpConnectionEStats(c.Row, Data, rw, 0, 1, IntPtr.Zero, 0, 0, rod, 0, 96) : GetPerTcp6ConnectionEStats(c.Row, Data, rw, 0, 1, IntPtr.Zero, 0, 0, rod, 0, 96)) != 0 || rw[0] == 0) return 0;
                ulong got = BitConverter.ToUInt64(rod, 16);      // DataBytesIn
                next[key] = got;
                double dt = (now - prevAt).TotalSeconds;
                return seen && got >= was && dt > 0.5 && dt < 30 ? (got - was) / dt : 0;
            }
            catch { return 0; }
        }

        public static void EndRound()
        {
            prev = next; next = new Dictionary<string, ulong>();
            prevAt = now; now = DateTime.MinValue;
        }

        public static string Text(double bps)
        {
            double mb = bps / (1 << 20);
            return mb >= 10 ? Math.Round(mb) + " МБ/с" : mb >= 0.1 ? mb.ToString("0.0") + " МБ/с" : Math.Round(bps / 1024) + " КБ/с";
        }
    }
}
