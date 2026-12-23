// Тихий ПК — розділ «Тиша»: оцінка тиші (чисті розрахунки) та елементи, з яких складені його сторінки.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace TyhyiPK
{
    // Один рядок оцінки: скільки балів дано з можливих і що можна зробити.
    class ScorePart
    {
        public string Key, Name, Note, Act;      // Act — напис дії (null — уже добре)
        public int Got, Max;
        public bool Known = true;
    }

    // «Оцінка тиші» 0…100: усе, від чого залежить шум комп'ютера. Невідомі показники не рахуються.
    // Ті самі правила — у mac/Sources/Silence.swift.
    static class SilenceScore
    {
        static int Part(double v, double good, double bad, int max) { return (int)Math.Round(max * Math.Max(0, Math.Min(1, (bad - v) / (bad - good)))); }

        public static List<ScorePart> Parts(double temp, double fan, double load, string mode, int dust, int autorun)
        {
            var l = new List<ScorePart>();
            var t = new ScorePart { Key = "temp", Name = "Температура", Max = 25, Known = !double.IsNaN(temp) };
            if (t.Known)
            {
                t.Got = Part(temp, 55, 90, 25);
                t.Note = Math.Round(temp) + "°. " + (t.Got >= 20 ? "Вентиляторам нема чого охолоджувати." : t.Got >= 10 ? "Вентилятори крутяться швидше, ніж могли б." : "Гаряче, тому вентилятори працюють на повну.");
                if (t.Got < 20) t.Act = "Що гріє";
            }
            l.Add(t);
            var f = new ScorePart { Key = "fan", Name = "Вентилятор", Max = 20, Known = !double.IsNaN(fan) };
            if (f.Known)
            {
                f.Got = Part(fan, 1200, 4500, 20);
                f.Note = fan < 1 ? "Стоїть, його зовсім не чути." : Math.Round(fan) + " об/хв. " + (f.Got >= 16 ? "Майже не чути." : f.Got >= 8 ? "Помітно в тихій кімнаті." : "Його добре чути.");
                if (f.Got < 16) f.Act = "Послухати";
            }
            l.Add(f);
            var c = new ScorePart { Key = "load", Name = "Навантаження", Max = 20, Known = load >= 0 };
            if (c.Known)
            {
                c.Got = Part(load, 12, 70, 20);
                c.Note = "Процесор зайнятий на " + Math.Round(load) + "%. " + (c.Got >= 16 ? "Нічого зайвого не працює." : "Закрий важку програму, якщо вона зараз не потрібна.");
                if (c.Got < 16) c.Act = "Програми";
            }
            l.Add(c);
            var m = new ScorePart { Key = "mode", Name = "Режим", Max = 15, Known = mode != null };
            if (m.Known)
            {
                m.Got = mode == "silent" || mode == "eco" || mode == "quiet" ? 15 : mode == "normal" ? 6 : 0;
                m.Note = m.Got == 15 ? "Тихий режим уже працює." : mode == "normal" ? "«Тихий» прибере зайвий нагрів і шум." : "Режим для швидкості: процесор гріється сильніше.";
                if (m.Got < 15) m.Act = "Увімкнути «Тихий»";
            }
            l.Add(m);
            var d = new ScorePart { Key = "dust", Name = "Охолодження", Max = 10, Known = dust >= 0 };
            if (d.Known)
            {
                d.Got = dust == 0 ? 10 : dust == 1 ? 5 : 0;
                d.Note = dust == 0 ? "Пилу не видно." : dust == 1 ? "Гріється трохи сильніше, ніж раніше." : "Схоже, час почистити від пилу.";
                if (dust > 0) d.Act = "Подивитися";
            }
            l.Add(d);
            var a = new ScorePart { Key = "autorun", Name = "Автозапуск", Max = 10, Known = autorun >= 0 };
            if (a.Known)
            {
                a.Got = Part(autorun, 6, 20, 10);
                a.Note = autorun + " " + Word(autorun, "програма стартує", "програми стартують", "програм стартує") + " разом із системою." + (a.Got >= 8 ? "" : " Зайві працюють у фоні весь день.");
                if (a.Got < 8) a.Act = "Прибрати зайве";
            }
            l.Add(a);
            return l;
        }

        static string Word(int n, string one, string few, string many)
        {
            int h = n % 100, d = n % 10;
            return h >= 11 && h <= 14 ? many : d == 1 ? one : d >= 2 && d <= 4 ? few : many;
        }

        // −1, якщо відомо замало.
        public static int Total(List<ScorePart> l)
        {
            int max = l.Where(p => p.Known).Sum(p => p.Max);
            return max < 40 ? -1 : (int)Math.Round(100.0 * l.Where(p => p.Known).Sum(p => p.Got) / max);
        }

        public static string Title(int s) { return s < 0 ? "Збираю дані…" : s >= 90 ? "Повна тиша." : s >= 75 ? "Спокійно й тихо." : s >= 55 ? "Може бути тихіше." : "Є що стишити."; }

        public static string Test()
        {
            var best = Parts(45, 0, 5, "quiet", 0, 4);
            if (Total(best) != 100 || best.Any(p => p.Act != null)) return "найкраща: " + Total(best);
            if (Total(Parts(95, 5200, 95, "boost", 2, 30)) != 0) return "найгірша: " + Total(Parts(95, 5200, 95, "boost", 2, 30));
            var some = Parts(double.NaN, double.NaN, 10, "normal", -1, 5);
            if (Total(some) != 80) return "без датчиків: " + Total(some);
            if (Total(Parts(double.NaN, double.NaN, -1, "quiet", -1, -1)) != -1) return "замало даних";
            return null;
        }
    }

    // Велике кільце: оцінка або зворотний відлік.
    class RingView : UiControl
    {
        public double Part;                 // 0…1
        public string Big = "", Small = "";
        public Color? Tint;
        static Font big;
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            if (big == null) big = new Font("Segoe UI Semibold", 32f);
            float w = Ui.S(13), d = Math.Min(Width, Height) - w - 2;
            var r = new RectangleF((Width - d) / 2, (Height - d) / 2, d, d);
            var c = Tint ?? Ui.Blue;
            using (var p = new Pen(Ui.Fill, w)) g.DrawEllipse(p, r);
            if (Part > 0.002)
                using (var b = new LinearGradientBrush(RectangleF.Inflate(r, w, w), c, Ui.Mix(c, Color.White, 0.28f), 60f))
                using (var p = new Pen(b, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(p, r, -90, (float)(360 * Math.Min(1, Part)));
            int cy = Height / 2;
            Ui.Text(g, Big, big, new Rectangle(0, cy - Ui.S(40), Width, Ui.S(58)), Ui.Ink, Ui.Center);
            Ui.Text(g, Small, Ui.Small, new Rectangle(0, cy + Ui.S(18), Width, Ui.S(20)), Ui.Ink2, Ui.Center);
        }
    }

    // Рядки оцінки з балами й дією праворуч.
    class ScoreList : UiControl
    {
        public List<ScorePart> Items = new List<ScorePart>();
        public event Action<string> Clicked;
        int hover = -1;
        public const int RowH = 54;

        Rectangle ActRect(int i) { return new Rectangle(Width - Ui.S(160), Ui.S(RowH) * i + Ui.S(11), Ui.S(156), Ui.S(32)); }
        int Hit(Point p) { for (int i = 0; i < Items.Count; i++) if (Items[i].Known && Items[i].Act != null && ActRect(i).Contains(p)) return i; return -1; }

        protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); int h = Hit(e.Location); if (h >= 0 && e.Button == MouseButtons.Left && Clicked != null) Clicked(Items[h].Key); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            for (int i = 0; i < Items.Count; i++)
            {
                var it = Items[i];
                int y = Ui.S(RowH) * i, h = Ui.S(RowH);
                if (i > 0) using (var p = new Pen(Ui.Separator, Math.Max(1f, Ui.Scale))) g.DrawLine(p, 0, y, Width, y);
                double q = it.Known ? it.Got / (double)it.Max : 0;
                var c = !it.Known ? Ui.Ink3 : q >= 0.75 ? Ui.Green : q >= 0.4 ? Ui.Orange : Ui.Red;
                float d = Ui.S(34);
                var r = new RectangleF(Ui.S(2), y + (h - d) / 2f, d, d);
                Ui.FillRound(g, r, d / 2, Color.FromArgb(Ui.Dark ? 50 : 34, c));
                Ui.Text(g, it.Known ? it.Got.ToString() : "—", Ui.BodySemi, Rectangle.Round(r), c, Ui.Center);
                int right = it.Act != null && it.Known ? Ui.S(166) : Ui.S(4), x = Ui.S(48);
                Ui.Text(g, it.Name, Ui.BodySemi, new Rectangle(x, y + Ui.S(8), Width - x - right, Ui.S(20)), Ui.Ink, Ui.Left);
                Ui.Text(g, it.Known ? it.Note : "Поки не видно, тому не враховано.", Ui.Small, new Rectangle(x, y + Ui.S(27), Width - x - right, Ui.S(20)), Ui.Ink2, Ui.Left);
                if (it.Act != null && it.Known)
                {
                    var a = ActRect(i);
                    Ui.FillRound(g, a, a.Height / 2f, i == hover ? Ui.FillHover : Ui.Fill);
                    Ui.Text(g, it.Act, Ui.BodySemi, a, Ui.Blue, Ui.Center);
                }
                else if (it.Known) Ui.Text(g, "добре", Ui.Small, new Rectangle(Width - Ui.S(80), y, Ui.S(76), h), Ui.Green, Ui.Right);
            }
        }
    }

    // Плитки звуків: клік вмикає, смужка внизу — гучність.
    class SoundTiles : UiControl
    {
        public readonly double[] Level = new double[CalmSynth.Count];     // 0 — вимкнено
        public readonly double[] Saved = Enumerable.Repeat(0.7, CalmSynth.Count).ToArray();
        public event Action Changed;
        int hover = -1, drag = -1;
        public static readonly Color[] Tints = { Color.FromArgb(142, 142, 147), Color.FromArgb(0, 122, 255), Color.FromArgb(0, 160, 190), Color.FromArgb(52, 170, 120), Color.FromArgb(240, 110, 30), Color.FromArgb(110, 90, 230) };

        int Cols { get { return Width > Ui.S(800) ? 6 : 3; } }
        RectangleF Tile(int i)
        {
            float gap = Ui.S(10), w = (Width - 1 - gap * (Cols - 1)) / Cols, h = Ui.S(112);
            return new RectangleF((i % Cols) * (w + gap), (i / Cols) * (h + gap), w, h);
        }
        RectangleF Slider(int i) { var t = Tile(i); return new RectangleF(t.X + Ui.S(14), t.Bottom - Ui.S(24), t.Width - Ui.S(28), Ui.S(6)); }
        int Hit(Point p) { for (int i = 0; i < Level.Length; i++) if (Tile(i).Contains(p)) return i; return -1; }

        void SetAt(int i, int x)
        {
            var s = Slider(i);
            Saved[i] = Level[i] = Math.Max(0.05, Math.Min(1, (x - s.X) / s.Width));
            Invalidate();
            if (Changed != null) Changed();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int i = Hit(e.Location);
            if (i < 0 || e.Button != MouseButtons.Left) return;
            if (Level[i] > 0 && e.Y >= Slider(i).Y - Ui.S(10)) { drag = i; SetAt(i, e.X); return; }
            Level[i] = Level[i] > 0 ? 0 : Saved[i];
            Invalidate();
            if (Changed != null) Changed();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag >= 0) { SetAt(drag, e.X); return; }
            int h = Hit(e.Location);
            if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = -1; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            for (int i = 0; i < Level.Length; i++)
            {
                var t = Tile(i);
                bool on = Level[i] > 0;
                var c = Tints[i];
                if (on)
                    using (var p = Ui.Round(t, Ui.S(12)))
                    using (var b = new LinearGradientBrush(RectangleF.Inflate(t, 1, 1), c, Ui.Mix(c, Color.Black, 0.22f), 70f)) g.FillPath(b, p);
                else Ui.FillRound(g, t, Ui.S(12), i == hover ? Ui.FillHover : Ui.Fill);
                float isz = Ui.S(24);
                Icons.Draw(g, CalmSynth.Keys[i], new RectangleF(t.X + Ui.S(14), t.Y + Ui.S(14), isz, isz), on ? Color.White : c);
                Ui.Text(g, CalmSynth.Names[i], Ui.BodySemi, new Rectangle((int)t.X + Ui.S(14), (int)t.Y + Ui.S(48), (int)t.Width - Ui.S(20), Ui.S(22)), on ? Color.White : Ui.Ink, Ui.Left);
                var s = Slider(i);
                if (!on) { Ui.Text(g, "вимкнено", Ui.Small, new Rectangle((int)t.X + Ui.S(14), (int)t.Y + Ui.S(72), (int)t.Width - Ui.S(20), Ui.S(20)), Ui.Ink3, Ui.Left); continue; }
                Ui.FillRound(g, s, s.Height / 2, Color.FromArgb(80, 255, 255, 255));
                Ui.FillRound(g, new RectangleF(s.X, s.Y, Math.Max(s.Height, s.Width * (float)Level[i]), s.Height), s.Height / 2, Color.White);
                float k = Ui.S(14), kx = s.X + s.Width * (float)Level[i] - k / 2;
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, Math.Max(s.X - 1, Math.Min(s.Right - k + 1, kx)), s.Y + s.Height / 2 - k / 2, k, k);
            }
        }
    }

    // Повзунок загальної гучності.
    class SliderBar : UiControl
    {
        double v = 0.6;
        bool drag;
        public event Action Changed;
        public double Value { get { return v; } set { v = Math.Max(0, Math.Min(1, value)); Invalidate(); } }
        public SliderBar() { Cursor = Cursors.Hand; }
        void At(int x) { float k = Ui.S(20); Value = (x - k / 2) / (Width - k); if (Changed != null) Changed(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { drag = true; At(e.X); } }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag) At(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = false; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            float k = Ui.S(20), h = Ui.S(6), y = Height / 2f;
            float x = k / 2 + (Width - k) * (float)v;
            Ui.FillRound(g, new RectangleF(k / 2, y - h / 2, Width - k, h), h / 2, Ui.Fill);
            Ui.FillRound(g, new RectangleF(k / 2, y - h / 2, Math.Max(h, x - k / 2), h), h / 2, Ui.Blue);
            using (var b = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillEllipse(b, x - k / 2, y - k / 2 + Ui.S(1), k - 1, k - 1);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x - k / 2 + 0.5f, y - k / 2, k - 1, k - 1);
        }
    }

    // ── Пошук по програмі (Ctrl+K) ──
    class Cmd { public string Title, Hint, Words = "", Icon; public Action Run; }

    static class CmdSearch
    {
        const string En = "qwertyuiop[]asdfghjkl;'zxcvbnm,.", Ua = "йцукенгшщзхїфівапролджєячсмитьбю";
        // «nbif» → «тиша»: забув перемкнути розкладку.
        public static string Swap(string s) { return new string(s.Select(c => { int i = En.IndexOf(c); return i < 0 ? c : Ua[i]; }).ToArray()); }
        static string Norm(string s) { return s.ToLowerInvariant().Replace('’', '\'').Replace('ʼ', '\'').Replace("«", "").Replace("»", ""); }

        static int Score(Cmd c, string q)
        {
            string t = Norm(c.Title), all = t + " " + Norm(c.Hint) + " " + Norm(c.Words);
            int sum = 0;
            foreach (string w in q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                // Відмінки: довше слово порівнюємо без закінчення.
                string stem = w.Length >= 6 ? w.Substring(0, w.Length - 2) : w;
                if (t.StartsWith(w)) sum += 100;
                else if ((" " + t).Contains(" " + stem)) sum += 60;
                else if ((" " + all).Contains(" " + stem)) sum += 30;
                else if (all.Contains(stem) && stem.Length >= 3) sum += 10;
                else return 0;
            }
            return sum;
        }

        public static List<Cmd> Find(List<Cmd> l, string query)
        {
            string q = Norm(query).Trim();
            if (q == "") return l.Take(8).ToList();
            var r = l.Select((c, i) => new { c, i, s = Math.Max(Score(c, q), Score(c, Swap(q))) }).Where(x => x.s > 0).OrderByDescending(x => x.s).ThenBy(x => x.i).Select(x => x.c).Take(8).ToList();
            return r;
        }

        public static string Test()
        {
            var l = new List<Cmd> { new Cmd { Title = "Шумомір", Hint = "Тиша", Words = "гучність децибели мікрофон" }, new Cmd { Title = "Очищення", Hint = "Догляд", Words = "очистити сміття місце диск кеш" }, new Cmd { Title = "Батарея", Hint = "Датчики", Words = "заряд знос ємність" } };
            if (Find(l, "очист").Count != 1 || Find(l, "очист")[0].Title != "Очищення") return "очист";
            if (Find(l, "nbif")[0].Title != "Шумомір") return "розкладка";
            if (Find(l, "батареї")[0].Title != "Батарея") return "відмінок";
            if (Find(l, "ємність батареї").Count != 1) return "два слова";
            if (Find(l, "квазар").Count != 0) return "зайве";
            return null;
        }
    }

    class SearchForm : Form
    {
        readonly TextBox box = new TextBox();
        readonly List<Cmd> all;
        List<Cmd> show;
        int sel;
        const int RowH = 46, Head = 58;

        public SearchForm(List<Cmd> cmds, Form owner)
        {
            all = cmds;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Solid(Ui.Card);
            box.BorderStyle = BorderStyle.None;
            box.Font = Ui.Brand;
            box.BackColor = BackColor;
            box.ForeColor = Ui.Ink;
            box.Bounds = new Rectangle(Ui.S(52), Ui.S(16), Ui.S(440), Ui.S(28));
            box.TextChanged += (s, e) => { sel = 0; Fill(); };
            Controls.Add(box);
            Width = Ui.S(520);
            Fill();
            Location = new Point(owner.Left + (owner.Width - Width) / 2, owner.Top + Ui.S(110));
            Deactivate += (s, e) => Close();
        }
        static Color Solid(Color c) { return c.A == 255 ? c : Ui.Dark ? Color.FromArgb(38, 38, 52) : Color.White; }

        void Fill()
        {
            show = CmdSearch.Find(all, box.Text);
            Height = Ui.S(Head + 10) + Ui.S(RowH) * Math.Max(1, show.Count);
            using (var p = Ui.Round(new RectangleF(0, 0, Width, Height), Ui.S(14))) { var o = Region; Region = new Region(p); if (o != null) o.Dispose(); }
            Invalidate();
        }
        void Go() { if (sel >= show.Count) return; var c = show[sel]; Close(); c.Run(); }

        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Escape) { Close(); return true; }
            if (k == Keys.Enter) { Go(); return true; }
            if (k == Keys.Down) { sel = Math.Min(show.Count - 1, sel + 1); Invalidate(); return true; }
            if (k == Keys.Up) { sel = Math.Max(0, sel - 1); Invalidate(); return true; }
            return base.ProcessCmdKey(ref m, k);
        }
        int Hit(int y) { int i = (y - Ui.S(Head)) / Ui.S(RowH); return y < Ui.S(Head) || i >= show.Count ? -1 : i; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = Hit(e.Y); if (h >= 0 && h != sel) { sel = h; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); int h = Hit(e.Y); if (h >= 0) { sel = h; Go(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Icons.Draw(g, "search", new RectangleF(Ui.S(20), Ui.S(20), Ui.S(19), Ui.S(19)), Ui.Blue);
            var line = Ui.Mix(BackColor, Ui.Ink, 0.12f);
            using (var p = new Pen(line, Math.Max(1f, Ui.Scale)))
            {
                g.DrawLine(p, 0, Ui.S(Head) - Ui.S(4), Width, Ui.S(Head) - Ui.S(4));
                using (var b = Ui.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Ui.S(14))) g.DrawPath(p, b);
            }
            if (show.Count == 0) { Ui.Text(g, "Нічого не знайшов. Спробуй інше слово.", Ui.Body, new Rectangle(Ui.S(20), Ui.S(Head), Width - Ui.S(40), Ui.S(RowH)), Ui.Ink2, Ui.Left); return; }
            for (int i = 0; i < show.Count; i++)
            {
                var c = show[i];
                var r = new Rectangle(Ui.S(8), Ui.S(Head) + Ui.S(RowH) * i, Width - Ui.S(16), Ui.S(RowH) - Ui.S(2));
                bool on = i == sel;
                if (on) Ui.FillRound(g, r, Ui.S(10), Ui.Blue);
                Icons.Draw(g, c.Icon ?? "overview", new RectangleF(r.X + Ui.S(13), r.Y + (r.Height - Ui.S(18)) / 2f, Ui.S(18), Ui.S(18)), on ? Color.White : Ui.Blue);
                Ui.Text(g, c.Title, Ui.BodySemi, new Rectangle(r.X + Ui.S(44), r.Y, r.Width - Ui.S(190), r.Height), on ? Color.White : Ui.Ink, Ui.Left);
                Ui.Text(g, c.Hint, Ui.Small, new Rectangle(r.Right - Ui.S(160), r.Y, Ui.S(146), r.Height), on ? Color.White : Ui.Ink2, Ui.Right);
            }
        }
    }
}
