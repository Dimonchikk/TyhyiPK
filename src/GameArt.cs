// Тихий ПК — обкладинки ігор у розділі «Ігри → Графіка».
// Звідки: 1) кеш Steam на цьому ПК; 2) магазин Steam (офіційна картинка гри) — завантажується один раз і лежить у папці даних програми.
// 3) ігри, яких немає в Steam (Fortnite, Minecraft, Roblox, Valorant, LoL), — офіційна картинка з Microsoft Store.
// У саму програму картинки не вшиті. Поки картинки немає (наприклад, без інтернету) — кольорова плитка зі значком гри.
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
        static readonly Dictionary<string, Bitmap> art = new Dictionary<string, Bitmap>();
        static readonly Dictionary<string, DateTime> tried = new Dictionary<string, DateTime>();
        static readonly Dictionary<string, Bitmap> sized = new Dictionary<string, Bitmap>();   // лише потік вікна
        public static event Action Loaded;   // з фонового потоку: з'явилася нова обкладинка
        static string CacheDir { get { return Path.Combine(Power.StateDir, "covers"); } }

        // Підвантажити обкладинки всіх ігор у фоні. Невдалу спробу (немає інтернету) повторюємо не частіше ніж раз на хвилину.
        public static void Load(IEnumerable<GameDef> games)
        {
            var need = new List<GameDef>();
            lock (gate)
                foreach (var g in games)
                {
                    DateTime at;
                    if (g.ArtKey == null || art.ContainsKey(g.ArtKey)) continue;
                    if (tried.TryGetValue(g.ArtKey, out at) && (DateTime.UtcNow - at).TotalMinutes < 1) continue;
                    tried[g.ArtKey] = DateTime.UtcNow;
                    need.Add(g);
                }
            if (need.Count == 0) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                foreach (var g in need)
                {
                    Bitmap b = null;
                    try { b = Open(GameTune.CoverOf(g)) ?? Open(Path.Combine(CacheDir, g.ArtKey + ".jpg")) ?? Download(g); } catch { }
                    if (b == null) continue;
                    lock (gate) art[g.ArtKey] = b;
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
            {
                if (img.Width < 100 || img.Height < 40) return null;
                // Тримаємо в пам'яті невелику копію: ігор 50, а оригінал буває 3840×2160.
                float k = Math.Min(1f, 480f / img.Width);
                var b = new Bitmap((int)(img.Width * k), (int)(img.Height * k));
                using (var g = Graphics.FromImage(b))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(img, 0, 0, b.Width, b.Height);
                }
                if (Blank(b)) { b.Dispose(); return null; }
                return b;
            }
        }

        // Одноколірна заглушка замість обкладинки (Steam віддає таку, коли картинка лежить за іншою адресою).
        static bool Blank(Bitmap b)
        {
            int lo = 255, hi = 0;
            for (int y = 1; y < 12; y++)
                for (int x = 1; x < 24; x++)
                {
                    var c = b.GetPixel(b.Width * x / 24, b.Height * y / 12);
                    lo = Math.Min(lo, Math.Min(c.R, Math.Min(c.G, c.B)));
                    hi = Math.Max(hi, Math.Max(c.R, Math.Max(c.G, c.B)));
                }
            return hi - lo < 16;
        }

        static Bitmap Download(GameDef g)
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }   // TLS 1.2
            var urls = new List<string>();
            string catalogError = null;
            if (g.SteamId > 0)
            {
                urls.Add("steam-api");   // справжню адресу обкладинки знає каталог магазину
                urls.Add("https://cdn.cloudflare.steamstatic.com/steam/apps/" + g.SteamId + "/header.jpg");   // запасна: для новіших ігор тут лежить сіра заглушка
            }
            else
            {
                string u = null;
                try { u = StoreUrl(Json("https://displaycatalog.mp.microsoft.com/v7.0/products?market=US&languages=en-us&bigIds=" + g.StoreId)); }
                catch (Exception ex) { catalogError = ex.Message; }
                foreach (string x in new[] { u, g.ArtUrl })
                    if (x != null) { urls.Add(x + "?w=960&h=540"); urls.Add(x); }   // спершу зменшена копія: оригінал буває 3840×2160
            }
            // Пробуємо адреси по черзі, доки одна не дасть справжню картинку.
            string log = catalogError == null ? "" : "каталог: " + catalogError + "\r\n";
            foreach (string url in urls)
            {
                if (url == null) continue;
                try
                {
                    string from = url == "steam-api" ? HeaderUrl(Json("https://store.steampowered.com/api/appdetails?filters=basic&appids=" + g.SteamId)) : url;
                    if (from == null) { log += url + ": немає картинки\r\n"; continue; }
                    byte[] data = Fetch(from, 24 << 20);
                    var b = Decode(data);
                    if (b == null) { log += url + ": порожня або замала картинка\r\n"; continue; }
                    try { Directory.CreateDirectory(CacheDir); File.WriteAllBytes(Path.Combine(CacheDir, g.ArtKey + ".jpg"), data); } catch { }
                    return b;
                }
                catch (Exception ex) { log += url + ": " + ex.Message + "\r\n"; }
            }
            try { Directory.CreateDirectory(CacheDir); File.WriteAllText(Path.Combine(CacheDir, "error-" + g.Key + ".txt"), log); } catch { }
            return null;
        }

        static string Json(string url) { return System.Text.Encoding.UTF8.GetString(Fetch(url, 16 << 20)); }

        // Широка картинка гри: з назвою (TitledHeroArt), а якщо такої немає — без назви (SuperHeroArt).
        public static string StoreUrl(string json)
        {
            foreach (string purpose in new[] { "TitledHeroArt", "SuperHeroArt" })
                foreach (Match o in Regex.Matches(json, "\\{[^{}]*\"ImagePurpose\"\\s*:\\s*\"" + purpose + "\"[^{}]*\\}"))
                {
                    var m = Regex.Match(o.Value, "\"Uri\"\\s*:\\s*\"([^\"]+)\"");
                    if (!m.Success) continue;
                    string s = m.Groups[1].Value.Replace("\\/", "/");
                    if (s.StartsWith("//")) s = "https:" + s;
                    Uri u;
                    if (Uri.TryCreate(s, UriKind.Absolute, out u) && u.Scheme == "https" && u.Host.EndsWith(".microsoft.com", StringComparison.OrdinalIgnoreCase)
                        || u != null && u.Scheme == "https" && u.Host.EndsWith(".s-microsoft.com", StringComparison.OrdinalIgnoreCase))
                        return u.GetLeftPart(UriPartial.Path);
                }
            return null;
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
            req.Timeout = req.ReadWriteTimeout = 30000;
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
            string key = g.ArtKey + ":" + w + "x" + h;
            Bitmap res;
            if (sized.TryGetValue(key, out res)) return res;
            lock (gate)
            {
                Bitmap src;
                if (g.ArtKey == null || !art.TryGetValue(g.ArtKey, out src)) return null;
                float k = Math.Max(w / (float)src.Width, h / (float)src.Height);
                float dw = src.Width * k, dh = src.Height * k;
                res = new Bitmap(w, h);
                using (var gr = Graphics.FromImage(res))
                {
                    gr.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gr.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    // У картинок Microsoft Store (16:9) логотип угорі — зайве обрізаємо лише знизу.
                    gr.DrawImage(src, (w - dw) / 2f, g.SteamId == 0 ? 0 : (h - dh) / 2f, dw, dh);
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
