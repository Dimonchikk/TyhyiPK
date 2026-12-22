// Тихий ПК — обкладинки ігор у розділі «Ігри → Графіка».
// Звідки: 1) кеш Steam на цьому ПК; 2) магазин Steam (офіційна картинка гри) — завантажується один раз і лежить у папці даних програми.
// У саму програму картинки не вшиті. Ігри, яких немає в Steam, отримують кольорову плитку зі значком свого .exe.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace TyhyiPK
{
    static class GameArt
    {
        static readonly object gate = new object();
        static readonly Dictionary<int, Bitmap> art = new Dictionary<int, Bitmap>();
        static readonly Dictionary<int, DateTime> tried = new Dictionary<int, DateTime>();
        static readonly Dictionary<string, Bitmap> sized = new Dictionary<string, Bitmap>();   // лише потік вікна
        public static event Action Loaded;   // з фонового потоку: з'явилася нова обкладинка
        static string CacheDir { get { return Path.Combine(Power.StateDir, "covers"); } }

        // Підвантажити обкладинки всіх ігор у фоні. Невдалу спробу (немає інтернету) повторюємо не частіше ніж раз на 10 хвилин.
        public static void Load(IEnumerable<GameDef> games)
        {
            var need = new List<GameDef>();
            lock (gate)
                foreach (var g in games)
                {
                    DateTime at;
                    if (g.SteamId == 0 || art.ContainsKey(g.SteamId)) continue;
                    if (tried.TryGetValue(g.SteamId, out at) && (DateTime.UtcNow - at).TotalMinutes < 10) continue;
                    tried[g.SteamId] = DateTime.UtcNow;
                    need.Add(g);
                }
            if (need.Count == 0) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                foreach (var g in need)
                {
                    Bitmap b = null;
                    try { b = Open(GameTune.CoverOf(g)) ?? Open(Path.Combine(CacheDir, g.SteamId + ".jpg")) ?? Download(g.SteamId); } catch { }
                    if (b == null) continue;
                    lock (gate) art[g.SteamId] = b;
                    var h = Loaded;
                    if (h != null) try { h(); } catch { }
                }
            });
        }

        static Bitmap Open(string file)
        {
            if (file == null || !File.Exists(file)) return null;
            try { return Decode(File.ReadAllBytes(file)); } catch { return null; }
        }

        static Bitmap Decode(byte[] data)
        {
            using (var ms = new MemoryStream(data))
            using (var img = Image.FromStream(ms))
                return img.Width < 100 || img.Height < 40 ? null : new Bitmap(img);
        }

        static Bitmap Download(int id)
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }   // TLS 1.2
            string url = null;
            try
            {
                string json = System.Text.Encoding.UTF8.GetString(Fetch("https://store.steampowered.com/api/appdetails?filters=basic&appids=" + id, 1 << 20));
                url = HeaderUrl(json);
            }
            catch { }
            byte[] data = null;
            if (url != null) try { data = Fetch(url, 4 << 20); } catch { }
            if (data == null) data = Fetch("https://cdn.cloudflare.steamstatic.com/steam/apps/" + id + "/header.jpg", 4 << 20);
            var b = Decode(data);
            if (b != null)
                try { Directory.CreateDirectory(CacheDir); File.WriteAllBytes(Path.Combine(CacheDir, id + ".jpg"), data); } catch { }
            return b;
        }

        // Адреса картинки з відповіді магазину; беремо лише з серверів Steam.
        public static string HeaderUrl(string json)
        {
            var m = Regex.Match(json, "\"header_image\"\\s*:\\s*\"([^\"]+)\"");
            Uri u;
            if (!m.Success || !Uri.TryCreate(m.Groups[1].Value.Replace("\\/", "/"), UriKind.Absolute, out u)) return null;
            return u.Scheme == "https" && u.Host.EndsWith(".steamstatic.com", StringComparison.OrdinalIgnoreCase) ? u.AbsoluteUri : null;
        }

        static byte[] Fetch(string url, int max)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "TyhyiPK/" + AppVersion.Text;
            req.Timeout = req.ReadWriteTimeout = 15000;
            using (var resp = req.GetResponse())
            using (var src = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                var buf = new byte[16384];
                int n;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, n);
                    if (ms.Length > max) throw new IOException("завеликий файл");
                }
                return ms.ToArray();
            }
        }

        // Обкладинка, підігнана під розмір (із заповненням, зайве обрізається по краях).
        static Bitmap Sized(GameDef g, int w, int h)
        {
            string key = g.SteamId + ":" + w + "x" + h;
            Bitmap res;
            if (sized.TryGetValue(key, out res)) return res;
            lock (gate)
            {
                Bitmap src;
                if (g.SteamId == 0 || !art.TryGetValue(g.SteamId, out src)) return null;
                float k = Math.Max(w / (float)src.Width, h / (float)src.Height);
                float dw = src.Width * k, dh = src.Height * k;
                res = new Bitmap(w, h);
                using (var gr = Graphics.FromImage(res))
                {
                    gr.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gr.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    gr.DrawImage(src, (w - dw) / 2f, (h - dh) / 2f, dw, dh);
                }
            }
            return sized[key] = res;
        }

        public static void Draw(Graphics g, GameDef game, Rectangle r, float rad, bool withName)
        {
            if (r.Width < 4 || r.Height < 4) return;
            using (var path = Ui.Round(r, rad))
            {
                var img = Sized(game, r.Width, r.Height);
                if (img != null)
                {
                    using (var br = new TextureBrush(img, WrapMode.Clamp))
                    {
                        br.TranslateTransform(r.X, r.Y);
                        g.FillPath(br, path);
                    }
                    return;
                }
                var c = AppIcons.TileColor(game.Name);
                using (var br = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Ui.Mix(c, Color.White, 0.12f), Ui.Mix(c, Color.Black, 0.35f), 60f))
                    g.FillPath(br, path);
            }
            float isz = withName ? r.Height * 0.40f : r.Height * 0.66f;
            var ir = new RectangleF(r.X + (r.Width - isz) / 2f, withName ? r.Y + r.Height * 0.16f : r.Y + (r.Height - isz) / 2f, isz, isz);
            var ico = AppIcons.Get(GameTune.ExeOf(game));
            if (ico != null)
            {
                var old = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(ico, ir);
                g.InterpolationMode = old;
            }
            else Icons.Draw(g, "game", ir, Color.White);
            if (withName)
                Ui.Text(g, game.Name, Ui.BodySemi, new Rectangle(r.X + Ui.S(6), r.Y + (int)(r.Height * 0.62f), r.Width - Ui.S(12), Ui.S(24)), Color.White, Ui.Center);
        }
    }

    // Велика обкладинка вибраної гри.
    class CoverBox : UiControl
    {
        GameDef game;
        public GameDef Game { get { return game; } set { game = value; Invalidate(); } }

        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
        {
            var g = Prep(e);
            if (game != null) GameArt.Draw(g, game, new Rectangle(0, 0, Width - 1, Height - 1), Ui.S(10), true);
        }
    }
}
