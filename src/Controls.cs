// Тихий ПК — власні елементи інтерфейсу.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TyhyiPK
{
    class UiControl : Control
    {
        public bool OnBg;
        protected Color Back { get { return OnBg ? Ui.Bg : Ui.Card; } }

        public UiControl()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Font = Ui.Body;
        }

        protected Graphics Prep(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.PaintBack(g, this, Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            return g;
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    }

    // Сегментований перемикач (як у macOS) з анімованим «бігунком».
    class Segmented : UiControl
    {
        string[] items = new string[0];
        public Func<int, Color> Accent;
        public bool FitText;   // ширина сегментів за довжиною тексту (для головних вкладок)
        int selected = -1, hover = -1;
        float thumb = -1;
        readonly Timer anim = new Timer();
        public event Action<int> ItemClicked;

        public Segmented()
        {
            Cursor = Cursors.Hand;
            anim.Interval = 15;
            anim.Tick += (s, e) =>
            {
                float d = selected - thumb;
                if (Math.Abs(d) < 0.02f) { thumb = selected; anim.Stop(); }
                else thumb += d * 0.3f;
                Invalidate();
            };
        }

        public string[] Items
        {
            get { return items; }
            set { items = value ?? new string[0]; Invalidate(); }
        }

        public int Selected
        {
            get { return selected; }
            set
            {
                if (value == selected) return;
                selected = value;
                if (thumb >= 0 && selected >= 0 && Visible && IsHandleCreated) anim.Start();
                else { thumb = selected; anim.Stop(); Invalidate(); }
            }
        }

        float Pad { get { return Ui.S(2); } }

        // Межі сегментів: рівні або пропорційні до тексту.
        float[] Edges()
        {
            int n = Math.Max(1, items.Length);
            var e = new float[n + 1];
            float total = Width - 2 * Pad;
            e[0] = Pad;
            if (!FitText || items.Length == 0)
            {
                for (int i = 1; i <= n; i++) e[i] = Pad + total * i / n;
                return e;
            }
            var w = new float[n];
            float sum = 0;
            for (int i = 0; i < n; i++)
            {
                w[i] = TextRenderer.MeasureText(items[i], Ui.BodySemi, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                sum += w[i];
            }
            float extra = (total - sum) / n;
            for (int i = 0; i < n; i++) e[i + 1] = e[i] + w[i] + extra;
            e[n] = Pad + total;
            return e;
        }

        RectangleF Seg(float i)
        {
            var e = Edges();
            int n = e.Length - 1;
            int a = Math.Max(0, Math.Min(n - 1, (int)Math.Floor(i)));
            int b = Math.Min(n - 1, a + 1);
            float t = Math.Max(0, Math.Min(1, i - a));
            float x = e[a] + (e[b] - e[a]) * t;
            float w = (e[a + 1] - e[a]) + ((e[b + 1] - e[b]) - (e[a + 1] - e[a])) * t;
            return new RectangleF(x, Pad, w, Height - 2 * Pad);
        }

        int HitTest(Point p)
        {
            if (items.Length == 0) return -1;
            var e = Edges();
            for (int i = 0; i < items.Length; i++)
                if (p.X >= e[i] && p.X < e[i + 1]) return i;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            float rad = Ui.S(9);
            Ui.FillRound(g, new RectangleF(0, 0, Width - 1, Height - 1), rad, Enabled ? Ui.Fill : Ui.SegDisabled);
            if (Enabled && hover >= 0 && hover != selected)
                Ui.FillRound(g, Seg(hover), rad - Pad, Ui.FillHover);
            using (var pen = new Pen(Ui.SegSep, Math.Max(1f, Ui.Scale)))
            {
                for (int i = 1; i < items.Length; i++)
                {
                    if (thumb >= 0 && i > thumb - 1 && i < thumb + 2) continue;
                    if (hover >= 0 && (i == hover || i == hover + 1)) continue;
                    var r = Seg(i);
                    g.DrawLine(pen, r.X, r.Y + r.Height * 0.28f, r.X, r.Bottom - r.Height * 0.28f);
                }
            }
            if (thumb >= 0 && items.Length > 0)
            {
                var t = Seg(thumb);
                Ui.FillRound(g, new RectangleF(t.X, t.Y + Ui.S(1), t.Width, t.Height), rad - Pad,
                    Color.FromArgb(Enabled ? Ui.ShadowAlpha : Ui.ShadowAlpha / 3, 0, 0, 0));
                // У «Склі» вибраний сегмент зафарбований кольором режиму, а текст на ньому білий — так легше читати.
                Color thumbC = Ui.Thumb;
                if (Ui.Glass && Accent != null && selected >= 0 && selected < items.Length && Enabled)
                    thumbC = Color.FromArgb(170, Accent(selected));
                Ui.FillRound(g, t, rad - Pad, thumbC);
            }
            for (int i = 0; i < items.Length; i++)
            {
                var r = Rectangle.Round(Seg(i));
                r.Inflate(-Ui.S(3), 0);
                bool sel = i == selected;
                Color c = Enabled ? (sel ? (Accent != null && !Ui.Glass ? Accent(i) : Ui.Ink) : Ui.SegText) : Ui.Ink3;
                // У вузькому вікні сегменти вужчі — тоді текст дрібнішим шрифтом, щоб не обрізався.
                var f = sel ? Ui.BodySemi : Ui.Body;
                if (TextRenderer.MeasureText(items[i], Ui.BodySemi, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width > r.Width - Ui.S(8)) f = Ui.Small;
                Ui.Text(g, items[i], f, r, c, Ui.Center);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != hover) { hover = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!(Enabled && e.Button == MouseButtons.Left)) return;
            int i = HitTest(e.Location);
            if (i >= 0 && ItemClicked != null) ItemClicked(i);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        }
    }

    // Перемикач «увімк./вимк.» як в iOS.
    class Toggle : UiControl
    {
        bool on;
        float pos;
        readonly Timer anim = new Timer();
        public event EventHandler Changed;

        public Toggle()
        {
            Cursor = Cursors.Hand;
            anim.Interval = 15;
            anim.Tick += (s, e) =>
            {
                float target = on ? 1 : 0;
                float d = target - pos;
                if (Math.Abs(d) < 0.03f) { pos = target; anim.Stop(); }
                else pos += d * 0.3f;
                Invalidate();
            };
        }

        public bool Checked
        {
            get { return on; }
            set { on = value; pos = on ? 1 : 0; anim.Stop(); Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!(e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))) return;
            on = !on;
            anim.Start();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Ui.FillRound(g, r, r.Height / 2, Ui.Mix(Ui.ToggleOff, Ui.Green, pos));
            float pad = Ui.S(2);
            float d = r.Height - 2 * pad;
            float x = r.X + pad + pos * (r.Width - 2 * pad - d);
            using (var b = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
                g.FillEllipse(b, x, r.Y + pad + Ui.S(1), d, d);
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, x, r.Y + pad, d, d);
        }
    }

    // Текстове посилання (синє), за бажанням зі стрілкою «›» праворуч.
    class LinkBtn : UiControl
    {
        bool hover;
        public bool Chevron;
        public Func<Color> Tint;   // колір тексту, якщо не синій

        public LinkBtn() { Cursor = Cursors.Hand; }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            Color baseC = Tint != null ? Tint() : Ui.Blue;
            Color c = hover ? Ui.Mix(baseC, Back, 0.35f) : baseC;
            Ui.Text(g, Text, Font, ClientRectangle, c, Ui.Left);
            if (Chevron) Ui.Text(g, "›", Ui.Stat, new Rectangle(0, -Ui.S(2), Width, Height), Ui.Ink3, Ui.Right);
        }
    }

    // Кнопка-«пігулка».
    class PillBtn : UiControl
    {
        bool hover;
        public Func<Color> Fore = () => Ui.Blue;
        public Func<Color> FillColor;

        public PillBtn()
        {
            Cursor = Cursors.Hand;
            Font = Ui.BodySemi;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            Color c = FillColor != null
                ? (hover ? Ui.Mix(FillColor(), Color.Black, 0.12f) : FillColor())
                : (hover ? Ui.FillHover : Ui.Fill);
            Ui.FillRound(g, new RectangleF(0, 0, Width - 1, Height - 1), Height / 2f, c);
            Ui.Text(g, Text, Font, ClientRectangle, Fore(), Ui.Center);
        }
    }

    // Поле часу (гг:хв) з меню на кожні 30 хвилин і прокручуванням коліщатком.
    class TimeBox : UiControl
    {
        TimeSpan value;
        bool hover;
        TimePopup popup;
        DateTime closedAt = DateTime.MinValue;
        public event EventHandler Changed;

        public TimeBox()
        {
            Cursor = Cursors.Hand;
            Font = Ui.BodySemi;
        }

        public TimeSpan Value
        {
            get { return value; }
            set { SetValue(value, false); }
        }

        void SetValue(TimeSpan v, bool raise)
        {
            var nv = new TimeSpan((v.Hours % 24 + 24) % 24, v.Minutes, 0);
            bool changed = nv != value;
            value = nv;
            Invalidate();
            if (raise && changed && Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            // Клік по полю, поки віконце відкрите, просто закриває його (а не відкриває знову).
            if ((DateTime.UtcNow - closedAt).TotalMilliseconds < 250) return;
            popup = new TimePopup(value);
            popup.Picked += v => SetValue(v, true);
            popup.FormClosed += (s, ev) => { closedAt = DateTime.UtcNow; popup = null; Invalidate(); };
            var pt = PointToScreen(new Point(0, Height + Ui.S(4)));
            var scr = Screen.FromControl(this).WorkingArea;
            if (pt.Y + popup.Height > scr.Bottom) pt.Y = PointToScreen(Point.Empty).Y - popup.Height - Ui.S(4);
            if (pt.X + popup.Width > scr.Right) pt.X = scr.Right - popup.Width;
            popup.Location = pt;
            popup.Show(FindForm());
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            bool open = popup != null;
            Ui.FillRound(g, new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(8), open ? Ui.Mix(Ui.Fill, Ui.Blue, 0.25f) : hover ? Ui.FillHover : Ui.Fill);
            Ui.Text(g, value.ToString("hh\\:mm"), Font, ClientRectangle, open ? Ui.Blue : Ui.Ink, Ui.Center);
        }
    }

    // Віконце вибору часу в стилі програми: дві колонки — години й хвилини (крок 5 хв), прокрутка коліщатком.
    class TimePopup : Form
    {
        const int Rows = 7;
        int hour, minute, hourTop, minTop, hoverCol = -1, hoverRow = -1;
        public event Action<TimeSpan> Picked;

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public TimePopup(TimeSpan v)
        {
            hour = v.Hours;
            minute = v.Minutes / 5 * 5;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            Font = Ui.BodySemi;
            ClientSize = new Size(Ui.S(196), RowH * Rows + Ui.S(72));
            hourTop = Clamp(hour - Rows / 2, 24);
            minTop = Clamp(minute / 5 - Rows / 2, 12);
        }

        int RowH { get { return Ui.S(34); } }
        int Top0 { get { return Ui.S(40); } }
        int ColW { get { return (ClientSize.Width - Ui.S(24)) / 2; } }
        static int Clamp(int top, int count) { return Math.Max(0, Math.Min(count - Rows, top)); }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; }   // тінь
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }   // заокруглені кути Windows 11
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Close(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.KeyCode == Keys.Enter) { Pick(); Close(); }
        }

        void Pick() { if (Picked != null) Picked(new TimeSpan(hour, minute, 0)); }

        Rectangle Cell(int col, int row)
        {
            return new Rectangle(Ui.S(8) + col * (ColW + Ui.S(8)), Top0 + row * RowH, ColW, RowH - Ui.S(2));
        }

        bool Hit(Point p, out int col, out int row)
        {
            col = -1; row = -1;
            for (int c = 0; c < 2; c++)
                for (int r = 0; r < Rows; r++)
                    if (Cell(c, r).Contains(p)) { col = c; row = r; return true; }
            return false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int c, r;
            Hit(e.Location, out c, out r);
            if (c != hoverCol || r != hoverRow) { hoverCol = c; hoverRow = r; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverCol = hoverRow = -1; Invalidate(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int step = e.Delta > 0 ? -1 : 1;
            if (e.X < ClientSize.Width / 2) hourTop = Clamp(hourTop + step, 24);
            else minTop = Clamp(minTop + step, 12);
            OnMouseMove(e);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int c, r;
            if (!Hit(e.Location, out c, out r)) return;
            if (c == 0) { hour = hourTop + r; Pick(); Invalidate(); }
            else { minute = (minTop + r) * 5; Pick(); Close(); }   // години можна підібрати кількома кліками, хвилини — закривають віконце
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color bg = Ui.Glass ? Ui.Solid(Ui.Card) : Ui.Card;
            if (bg.A < 255) bg = Color.FromArgb(255, bg);
            g.Clear(bg);
            using (var pen = new Pen(Ui.Separator)) g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            var cap = new Rectangle(Ui.S(8), Ui.S(10), ColW, Ui.S(22));
            Ui.Text(g, "Години", Ui.Small, cap, Ui.Ink2, Ui.Center);
            cap.X += ColW + Ui.S(8);
            Ui.Text(g, "Хвилини", Ui.Small, cap, Ui.Ink2, Ui.Center);
            for (int c = 0; c < 2; c++)
                for (int r = 0; r < Rows; r++)
                {
                    int val = c == 0 ? hourTop + r : (minTop + r) * 5;
                    bool sel = c == 0 ? val == hour : val == minute;
                    var rc = Cell(c, r);
                    if (sel) Ui.FillRound(g, rc, Ui.S(8), Ui.Blue);
                    else if (c == hoverCol && r == hoverRow) Ui.FillRound(g, rc, Ui.S(8), Ui.FillHover);
                    Ui.Text(g, val.ToString("00"), Font, rc, sel ? Color.White : Ui.Ink, Ui.Center);
                }
            // Підказка, що колонки прокручуються.
            var hint = new Rectangle(0, Top0 + RowH * Rows, ClientSize.Width, ClientSize.Height - Top0 - RowH * Rows);
            Ui.Text(g, "коліщатком — більше", Ui.Small, hint, Ui.Ink3, Ui.Center);
        }
    }

    // Плитка показника: підпис, велике значення, рядок під ним (може бути посиланням).
    class StatTile : UiControl
    {
        string caption = "", value = "…", sub = "";
        Color valueColor;
        bool subLink, hoverSub, valueIsInk = true;
        public bool LeftLine;
        public event EventHandler SubClicked;

        public string Caption { set { caption = value; Invalidate(); } }

        public void Set(string v, Color? vc, string s, bool link)
        {
            bool ink = !vc.HasValue;
            Color c = vc.HasValue ? vc.GetValueOrDefault() : Color.Empty;
            if (v == value && ink == valueIsInk && c == valueColor && s == sub && link == subLink) return;
            value = v; valueIsInk = ink; valueColor = c; sub = s; subLink = link;
            Invalidate();
        }

        Rectangle SubRect { get { return new Rectangle(Ui.S(14), Ui.S(58), Width - Ui.S(20), Ui.S(18)); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            if (LeftLine)
                using (var pen = new Pen(Ui.Separator, Math.Max(1f, Ui.Scale)))
                    g.DrawLine(pen, 0, Height * 0.22f, 0, Height * 0.78f);
            Ui.Text(g, caption, Ui.Small, new Rectangle(Ui.S(14), Ui.S(8), Width - Ui.S(20), Ui.S(18)), Ui.Ink2, Ui.Left);
            Ui.Text(g, value, Ui.Stat, new Rectangle(Ui.S(14), Ui.S(26), Width - Ui.S(20), Ui.S(32)), valueIsInk ? Ui.Ink : valueColor, Ui.Left);
            Color sc = !subLink ? Ui.Ink3 : hoverSub ? Ui.Mix(Ui.Blue, Back, 0.35f) : Ui.Blue;
            Ui.Text(g, sub, Ui.Small, SubRect, sc, Ui.Left);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = subLink && SubRect.Contains(e.Location);
            if (h != hoverSub)
            {
                hoverSub = h;
                Cursor = h ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverSub = false;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (subLink && SubRect.Contains(e.Location) && SubClicked != null) SubClicked(this, EventArgs.Empty);
        }
    }

    // Графік температур за останні 10 хвилин.
    class TempChart : UiControl
    {
        public List<TempSample> Data = new List<TempSample>();
        public TimeSpan Window = TimeSpan.FromMinutes(10);
        Rectangle plot;
        double lo, hi;
        DateTime start;

        float X(DateTime t) { return plot.Left + (float)((t - start).TotalSeconds / Window.TotalSeconds) * plot.Width; }
        float Y(double v) { return plot.Bottom - (float)((v - lo) / (hi - lo)) * plot.Height; }

        static double Last(List<TempSample> pts, Func<TempSample, double> f)
        {
            for (int i = pts.Count - 1; i >= 0; i--)
                if (!double.IsNaN(f(pts[i]))) return f(pts[i]);
            return double.NaN;
        }

        int Legend(Graphics g, int x, Color c, string text)
        {
            int d = Ui.S(8), cy = Ui.S(14);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, x, cy - d / 2f, d, d);
            x += d + Ui.S(6);
            var size = TextRenderer.MeasureText(g, text, Ui.Small, Size.Empty, TextFormatFlags.NoPadding);
            Ui.Text(g, text, Ui.Small, new Rectangle(x, cy - Ui.S(10), size.Width + Ui.S(4), Ui.S(20)), Ui.Ink2, Ui.Left);
            return x + size.Width + Ui.S(18);
        }

        static string Deg(double t) { return double.IsNaN(t) ? "" : " " + Math.Round(t) + "°"; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            int left = Ui.S(40), right = Ui.S(14), top = Ui.S(34), bottom = Ui.S(24);
            plot = new Rectangle(left, top, Width - left - right, Height - top - bottom);
            start = DateTime.UtcNow - Window;
            var pts = Data.Where(d => d.T >= start).ToList();
            double cpu = Last(pts, p => p.Cpu), gpu = Last(pts, p => p.Gpu);
            int x = Legend(g, Ui.S(12), Ui.Blue, "Процесор" + Deg(cpu));
            Legend(g, x, Ui.Purple, "Відеокарта" + Deg(gpu));
            var all = pts.SelectMany(p => new[] { p.Cpu, p.Gpu }).Where(v => !double.IsNaN(v)).ToList();
            if (pts.Count < 2 || all.Count == 0)
            {
                Ui.Text(g, "Збираю дані…", Ui.Small, plot, Ui.Ink3, Ui.Center);
                return;
            }
            lo = Math.Floor((all.Min() - 3) / 10) * 10;
            hi = Math.Ceiling((all.Max() + 3) / 10) * 10;
            if (hi - lo < 30) { lo = Math.Floor(((hi + lo) / 2 - 15) / 10) * 10; hi = lo + 30; }
            if (lo < 0) { hi -= lo; lo = 0; }
            g.SmoothingMode = SmoothingMode.None;
            using (var pen = new Pen(Ui.Separator, Math.Max(1f, Ui.Scale)))
            {
                for (double v = lo; v <= hi + 0.1; v += 10)
                {
                    float y = Y(v);
                    g.DrawLine(pen, plot.Left, y, plot.Right, y);
                    Ui.Text(g, v.ToString("0") + "°", Ui.Caps, new Rectangle(0, (int)y - Ui.S(9), left - Ui.S(8), Ui.S(18)), Ui.Ink3, Ui.Right);
                }
            }
            var axis = new Rectangle(plot.Left, plot.Bottom + Ui.S(4), plot.Width, Ui.S(18));
            Ui.Text(g, "10 хв тому", Ui.Caps, axis, Ui.Ink3, Ui.Left);
            Ui.Text(g, "5 хв", Ui.Caps, axis, Ui.Ink3, Ui.Center);
            Ui.Text(g, "зараз", Ui.Caps, axis, Ui.Ink3, Ui.Right);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Series(g, pts, p => p.Gpu, Ui.Purple);
            Series(g, pts, p => p.Cpu, Ui.Blue);
        }

        // Лінія з заливкою; розрив, якщо даних немає понад 20 секунд.
        void Series(Graphics g, List<TempSample> pts, Func<TempSample, double> f, Color color)
        {
            var seg = new List<PointF>();
            DateTime last = DateTime.MinValue;
            Action flush = () =>
            {
                if (seg.Count >= 2)
                {
                    var poly = new List<PointF>(seg);
                    poly.Add(new PointF(seg[seg.Count - 1].X, plot.Bottom));
                    poly.Add(new PointF(seg[0].X, plot.Bottom));
                    using (var b = new SolidBrush(Color.FromArgb(Ui.Dark ? 40 : 28, color))) g.FillPolygon(b, poly.ToArray());
                    using (var pen = new Pen(color, Math.Max(1.5f, 2 * Ui.Scale)))
                    {
                        pen.LineJoin = LineJoin.Round;
                        g.DrawLines(pen, seg.ToArray());
                    }
                }
                else if (seg.Count == 1)
                {
                    using (var b = new SolidBrush(color))
                        g.FillEllipse(b, seg[0].X - Ui.S(2), seg[0].Y - Ui.S(2), Ui.S(4), Ui.S(4));
                }
                seg.Clear();
            };
            foreach (var p in pts)
            {
                double v = f(p);
                if (double.IsNaN(v) || (last != DateTime.MinValue && (p.T - last).TotalSeconds > 20)) flush();
                if (!double.IsNaN(v)) seg.Add(new PointF(X(p.T), Y(Math.Max(lo, Math.Min(hi, v)))));
                last = p.T;
            }
            flush();
        }
    }

    class ProcRow
    {
        public string Name;
        public double Cpu;
        public long Mem;
    }

    // Список запущених програм із навантаженням на процесор і пам'ять.
    class ProcList : UiControl
    {
        List<ProcRow> rows = new List<ProcRow>();
        public string SelectedName;
        int hover = -1;

        int RowH { get { return Ui.S(33); } }
        int HeadH { get { return Ui.S(26); } }

        public void SetRows(List<ProcRow> r) { rows = r; Invalidate(); }

        int HitTest(Point p)
        {
            if (p.Y < HeadH) return -1;
            int i = (p.Y - HeadH) / RowH;
            return i >= rows.Count ? -1 : i;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            int pad = Ui.S(12), cpuX = Width - Ui.S(200), memX = Width - Ui.S(96);
            Ui.Text(g, "ПРОГРАМА", Ui.Caps, new Rectangle(pad, 0, cpuX - pad, HeadH), Ui.Ink3, Ui.Left);
            Ui.Text(g, "ПРОЦЕСОР", Ui.Caps, new Rectangle(cpuX, 0, Ui.S(100), HeadH), Ui.Ink3, Ui.Left);
            Ui.Text(g, "ПАМ'ЯТЬ", Ui.Caps, new Rectangle(memX, 0, Width - memX - pad, HeadH), Ui.Ink3, Ui.Right);
            using (var pen = new Pen(Ui.Separator, Math.Max(1f, Ui.Scale)))
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    var r = rows[i];
                    int y = HeadH + i * RowH;
                    bool sel = r.Name == SelectedName;
                    var bg = new RectangleF(Ui.S(2), y + Ui.S(1), Width - Ui.S(4), RowH - Ui.S(2));
                    if (sel) Ui.FillRound(g, bg, Ui.S(8), Ui.RowSel);
                    else if (i == hover) Ui.FillRound(g, bg, Ui.S(8), Ui.RowHover);
                    Ui.Text(g, r.Name, sel ? Ui.BodySemi : Ui.Body, new Rectangle(pad, y, cpuX - pad - Ui.S(8), RowH), Ui.Ink, Ui.Left);
                    var bar = new RectangleF(cpuX, y + RowH / 2f - Ui.S(2), Ui.S(46), Ui.S(4));
                    Ui.FillRound(g, bar, Ui.S(2), sel ? Ui.Card : Ui.Separator);
                    float frac = (float)Math.Min(1, r.Cpu / 100);
                    if (r.Cpu >= 0.5)
                        Ui.FillRound(g, new RectangleF(bar.X, bar.Y, Math.Max(Ui.S(4), bar.Width * frac), bar.Height), Ui.S(2), r.Cpu < 50 ? Ui.Blue : Ui.Orange);
                    Ui.Text(g, r.Cpu.ToString("N0") + "%", Ui.Body, new Rectangle(cpuX + Ui.S(54), y, Ui.S(46), RowH), Ui.Ink2, Ui.Left);
                    Ui.Text(g, (r.Mem / 1048576.0).ToString("N0") + " МБ", Ui.Body, new Rectangle(memX, y, Width - memX - pad, RowH), Ui.Ink2, Ui.Right);
                    bool nextSel = i + 1 < rows.Count && rows[i + 1].Name == SelectedName;
                    if (i < rows.Count - 1 && !sel && !nextSel && i != hover && i + 1 != hover)
                        g.DrawLine(pen, pad, y + RowH, Width - pad, y + RowH);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != hover)
            {
                hover = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int i = HitTest(e.Location);
            if (i < 0) return;
            SelectedName = rows[i].Name;
            Invalidate();
        }
    }

    // Сторінка вкладки: малює білі картки, лінії-роздільники й підписи розділів.
    class Page : UiControl
    {
        public readonly List<Rectangle> Cards = new List<Rectangle>();
        public readonly List<Rectangle> Lines = new List<Rectangle>();
        public readonly Dictionary<string, KeyValuePair<Rectangle, string>> Captions = new Dictionary<string, KeyValuePair<Rectangle, string>>();

        public Page() { OnBg = true; }

        // Зсув підписів після перекомпонування на широкому екрані (X, Y — зсув, Width — розширення).
        public readonly Dictionary<string, Rectangle> CapMove = new Dictionary<string, Rectangle>();

        public void SetCaption(string id, Rectangle r, string text)
        {
            KeyValuePair<Rectangle, string> cur;
            Rectangle m;
            // Код передає координати зі звичайного макета — на широкому екрані їх треба зсунути так само, як і решту.
            bool same = Captions.TryGetValue(id, out cur) && cur.Key == r;
            if (!same && CapMove.TryGetValue(id, out m)) r = new Rectangle(r.X + m.X, r.Y + m.Y, r.Width + m.Width, r.Height);
            Captions[id] = new KeyValuePair<Rectangle, string>(r, text);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            foreach (var r in Cards)
            {
                Ui.CardShape(g, r, Ui.S(14));
            }
            g.SmoothingMode = SmoothingMode.None;
            using (var pen = new Pen(Ui.Separator, Math.Max(1f, Ui.Scale)))
                foreach (var r in Lines) g.DrawLine(pen, r.X, r.Y, r.Right, r.Y);
            // Заголовок розділу: «Назва» або «Назва|пояснення» (пояснення дрібніше й сірим).
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var c in Captions.Values)
            {
                var r = new Rectangle(c.Key.X - Ui.S(12), c.Key.Y - Ui.S(6), c.Key.Width + Ui.S(12), c.Key.Height + Ui.S(8));
                string text = c.Value, sub = null;
                int bar = text.IndexOf('|');
                if (bar >= 0) { sub = text.Substring(bar + 1); text = text.Substring(0, bar); }
                Ui.Text(g, text, Ui.Section, r, Ui.Ink, Ui.Left);
                if (sub != null)
                {
                    int w = TextRenderer.MeasureText(g, text, Ui.Section, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(8);
                    Ui.Text(g, sub, Ui.Small, new Rectangle(r.X + w, r.Y + Ui.S(1), r.Width - w, r.Height), Ui.Ink2, Ui.Left);
                }
            }
        }
    }

    // Рядок режимів (процесор або відеокарта).
    class Row
    {
        public string Id, Title, Current = "normal", Manual = "normal", Suppressed, Failed;
        public string[] Keys = Modes.Keys;   // які режими є в цьому рядку («ШІ» — лише для відеокарти)
        public string WantRaw;               // режим, який мав би діяти без захисту від перегріву
        public DateTime FailedAt;
        public bool Available = true;
        public string UnavailableText;
        public Func<string, bool> Apply;
        public Func<string, string> Desc;
        public Segmented Seg;
        public Label DescLabel;
        public bool Heat, HeatJustStarted;
        public DateTime HotSince, CoolSince;
        public double HeatTemp;
    }

    // Список із двома рядками в кожному пункті: назва, пояснення, значення праворуч і кольорова позначка.
    class InfoItem
    {
        public string Title = "", Sub = "", Right = "";
        public Color? RightColor, Dot;
        public bool? Check;   // галочка ліворуч (null — немає)
        public string IconPath;   // значок програми (якщо списку ввімкнено Icons)
        public string IconKey;    // або намальований значок на кольоровій плитці (колір — Dot)
        public string Badge;      // зелена мітка після назви
        public GameDef Cover;     // широка обкладинка гри замість значка
        public object Tag;
    }

    // Значки програм із їхніх .exe (кешуються) і кольорові плитки з літерою, коли файлу немає.
    static class AppIcons
    {
        static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        static readonly Color[] Tiles =
        {
            Color.FromArgb(0, 122, 255), Color.FromArgb(52, 199, 89), Color.FromArgb(255, 149, 0), Color.FromArgb(175, 82, 222),
            Color.FromArgb(255, 45, 85), Color.FromArgb(90, 200, 250), Color.FromArgb(88, 86, 214), Color.FromArgb(162, 132, 94),
        };

        public static Image Get(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            Image img;
            if (cache.TryGetValue(path, out img)) return img;
            img = null;
            try
            {
                if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                {
                    if (System.IO.File.Exists(path)) using (var src = Image.FromFile(path)) img = new Bitmap(src, new Size(64, 64));
                }
                else if (System.IO.File.Exists(path))
                    using (var ic = Icon.ExtractAssociatedIcon(path))
                        if (ic != null) img = new Icon(ic, 32, 32).ToBitmap();
            }
            catch { }
            if (cache.Count > 300) cache.Clear();
            cache[path] = img;
            return img;
        }

        public static Color TileColor(string name)
        {
            int h = 0;
            foreach (char ch in (name ?? "").ToLowerInvariant()) h = h * 31 + ch;
            return Tiles[(h & 0x7fffffff) % Tiles.Length];
        }

        public static void Draw(Graphics g, InfoItem it, RectangleF r)
        {
            if (it.IconKey != null)
            {
                var tc = it.Dot ?? Ui.Blue;
                using (var br = new LinearGradientBrush(r, Ui.Mix(tc, Color.White, 0.18f), tc, 90f))
                using (var p = Ui.Round(r, r.Width * 0.24f))
                    g.FillPath(br, p);
                float isz = r.Width * 0.56f;
                Icons.Draw(g, it.IconKey, new RectangleF(r.X + (r.Width - isz) / 2f, r.Y + (r.Height - isz) / 2f, isz, isz), Color.White);
                return;
            }
            var img = Get(it.IconPath);
            if (img != null)
            {
                var old = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(img, r);
                g.InterpolationMode = old;
                return;
            }
            string name = (it.Title ?? "?").Trim();
            int h = 0;
            foreach (char ch in name.ToLowerInvariant()) h = h * 31 + ch;
            var c = Tiles[(h & 0x7fffffff) % Tiles.Length];
            using (var br = new LinearGradientBrush(r, Ui.Mix(c, Color.White, 0.18f), c, 90f))
            using (var p = Ui.Round(r, r.Width * 0.24f))
                g.FillPath(br, p);
            string letter = name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "?";
            Ui.Text(g, letter, Ui.BodySemi, Rectangle.Round(r), Color.White, Ui.Center);
        }
    }

    class InfoList : UiControl
    {
        List<InfoItem> items = new List<InfoItem>();
        int hover = -1, scroll;
        public int Selected = -1;
        public string EmptyText = "";
        public bool Icons;       // значки програм ліворуч
        public bool EmptyGood;   // порожній список — це добре (зелена галочка)
        public string EmptyIcon;  // значок для порожнього списку (сірий)
        public event EventHandler SelectionChanged, CheckChanged;
        // Дії прямо в рядку: з'являються праворуч, коли на рядок навели мишу або вибрали його.
        public string[] Actions;
        public event Action<int> ActionClicked;
        public bool Hovered { get { return hover >= 0; } }
        int hoverAct = -1;

        Rectangle ActRect(int a, int i)
        {
            int right = Width - Ui.S(10);
            for (int k = Actions.Length - 1; k >= a; k--)
            {
                int w = TextRenderer.MeasureText(Actions[k], Ui.Small, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(24);
                if (k == a) return new Rectangle(right - w, (i - scroll) * RowH + (RowH - Ui.S(26)) / 2, w, Ui.S(26));
                right -= w + Ui.S(6);
            }
            return Rectangle.Empty;
        }
        int ActAt(Point p, int i)
        {
            if (Actions != null && i >= 0) for (int a = 0; a < Actions.Length; a++) if (ActRect(a, i).Contains(p)) return a;
            return -1;
        }

        int RowH { get { return Ui.S(46); } }
        int VisibleRows { get { return Math.Max(1, Height / RowH); } }
        public List<InfoItem> Items { get { return items; } }
        public InfoItem SelectedItem { get { return Selected >= 0 && Selected < items.Count ? items[Selected] : null; } }

        // Оновлює список, намагаючись зберегти вибраний пункт (за Tag або назвою).
        public void SetItems(List<InfoItem> list)
        {
            var old = SelectedItem;
            items = list ?? new List<InfoItem>();
            Selected = -1;
            if (old != null)
                for (int i = 0; i < items.Count; i++)
                    if ((old.Tag != null && Equals(old.Tag, items[i].Tag)) || (old.Tag == null && old.Title == items[i].Title)) { Selected = i; break; }
            scroll = Math.Max(0, Math.Min(scroll, items.Count - VisibleRows));
            Invalidate();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        int HitTest(Point p)
        {
            int i = p.Y / RowH + scroll;
            return i >= 0 && i < items.Count ? i : -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            if (items.Count == 0)
            {
                if (EmptyGood)
                {
                    float d = Ui.S(44);
                    var c = new RectangleF((Width - d) / 2f, Height / 2f - d - Ui.S(4), d, d);
                    using (var b = new SolidBrush(Color.FromArgb(Ui.Dark ? 50 : 34, Ui.Green))) g.FillEllipse(b, c);
                    using (var pen = new Pen(Ui.Green, Math.Max(2f, 2.4f * Ui.Scale)))
                    {
                        pen.StartCap = pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;
                        g.DrawLines(pen, new[] { new PointF(c.X + d * 0.3f, c.Y + d * 0.52f), new PointF(c.X + d * 0.45f, c.Y + d * 0.66f), new PointF(c.X + d * 0.71f, c.Y + d * 0.38f) });
                    }
                    Ui.Text(g, EmptyText, Ui.Body, new Rectangle(0, (int)(Height / 2f + Ui.S(8)), Width, Ui.S(24)), Ui.Ink2, Ui.Center);
                }
                else if (EmptyIcon != null)
                {
                    float d = Ui.S(52);
                    var c = new RectangleF((Width - d) / 2f, Height / 2f - d - Ui.S(4), d, d);
                    Ui.FillRound(g, c, Ui.S(16), Ui.Fill);
                    float isz = d * 0.5f;
                    TyhyiPK.Icons.Draw(g, EmptyIcon, new RectangleF(c.X + (d - isz) / 2f, c.Y + (d - isz) / 2f, isz, isz), Ui.Ink2);
                    TextRenderer.DrawText(g, EmptyText, Ui.Body, new Rectangle(Ui.S(30), (int)(Height / 2f + Ui.S(8)), Width - Ui.S(60), Ui.S(44)), Ui.Ink2,
                        TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                }
                else Ui.Text(g, EmptyText, Ui.Small, ClientRectangle, Ui.Ink3, Ui.Center);
                return;
            }
            int pad = Ui.S(10);
            using (var pen = new Pen(Ui.Separator, Math.Max(1f, Ui.Scale)))
            {
                for (int i = scroll; i < items.Count && (i - scroll) * RowH < Height; i++)
                {
                    var it = items[i];
                    int y = (i - scroll) * RowH;
                    bool sel = i == Selected;
                    var bg = new RectangleF(0, y + Ui.S(1), Width - 1, RowH - Ui.S(2));
                    if (sel) Ui.FillRound(g, bg, Ui.S(8), Ui.RowSel);
                    else if (i == hover) Ui.FillRound(g, bg, Ui.S(8), Ui.RowHover);
                    int x = pad;
                    if (it.Check.HasValue)
                    {
                        int d = Ui.S(20);
                        var box = new RectangleF(x, y + RowH / 2f - d / 2f, d, d);
                        if (it.Check.Value)
                        {
                            Ui.FillRound(g, box, Ui.S(6), Ui.Blue);
                            using (var ck = new Pen(Color.White, Math.Max(1.5f, 2 * Ui.Scale)))
                            {
                                ck.StartCap = ck.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                                g.DrawLines(ck, new[] { new PointF(box.X + d * 0.26f, box.Y + d * 0.52f), new PointF(box.X + d * 0.43f, box.Y + d * 0.69f), new PointF(box.X + d * 0.75f, box.Y + d * 0.33f) });
                            }
                        }
                        else
                        {
                            Ui.FillRound(g, box, Ui.S(6), Ui.Separator);
                            Ui.FillRound(g, RectangleF.Inflate(box, -Ui.S(1.5f), -Ui.S(1.5f)), Ui.S(5), Ui.Card);
                        }
                        x += d + Ui.S(10);
                    }
                    if (it.Cover != null)
                    {
                        int ch = Ui.S(34), cw = Ui.S(73);   // пропорції обкладинки Steam — 460×215
                        GameArt.Draw(g, it.Cover, new Rectangle(x, y + (RowH - ch) / 2, cw, ch), Ui.S(5), false);
                        x += cw + Ui.S(12);
                    }
                    else if (Icons)
                    {
                        float isz = Ui.S(30);
                        var ir = new RectangleF(x, y + (RowH - isz) / 2f, isz, isz);
                        AppIcons.Draw(g, it, ir);
                        if (it.Dot.HasValue && it.IconKey == null)
                        {
                            float d = Ui.S(11);
                            var dr = new RectangleF(ir.Right - d + Ui.S(3), ir.Bottom - d + Ui.S(3), d, d);
                            using (var b = new SolidBrush(sel ? Ui.RowSel : Ui.Card)) g.FillEllipse(b, RectangleF.Inflate(dr, Ui.S(2), Ui.S(2)));
                            using (var b = new SolidBrush(it.Dot.Value)) g.FillEllipse(b, dr);
                        }
                        x += (int)isz + Ui.S(12);
                    }
                    else if (it.Dot.HasValue)
                    {
                        int d = Ui.S(8);
                        using (var b = new SolidBrush(it.Dot.Value)) g.FillEllipse(b, x, y + RowH / 2f - d / 2f, d, d);
                        x += d + Ui.S(8);
                    }
                    bool acts = Actions != null && (i == hover || sel && hover < 0);
                    int rightW = acts ? Width - pad - ActRect(0, i).X : string.IsNullOrEmpty(it.Right) ? 0 : TextRenderer.MeasureText(g, it.Right, Ui.BodySemi, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(6);
                    int w = Width - x - pad - rightW - Ui.S(6);
                    int tw = w;
                    if (!string.IsNullOrEmpty(it.Badge))
                    {
                        int bw = TextRenderer.MeasureText(g, it.Badge, Ui.Small, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(16);
                        tw = Math.Min(TextRenderer.MeasureText(g, it.Title, Ui.BodySemi, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(4), w - bw - Ui.S(6));
                        var br = new Rectangle(x + tw + Ui.S(6), y + Ui.S(6), bw, Ui.S(18));
                        Ui.FillRound(g, br, br.Height / 2f, Color.FromArgb(Ui.Glass ? 70 : 40, Ui.Green));
                        Ui.Text(g, it.Badge, Ui.Small, br, Ui.Green, Ui.Center);
                    }
                    Ui.Text(g, it.Title, Ui.BodySemi, new Rectangle(x, y + Ui.S(5), tw, Ui.S(20)), Ui.Ink, Ui.Left);
                    Ui.Text(g, it.Sub, Ui.Small, new Rectangle(x, y + Ui.S(25), w, Ui.S(17)), Ui.Ink2, Ui.Left);
                    if (acts)
                        for (int a = 0; a < Actions.Length; a++)
                        {
                            var ar = ActRect(a, i);
                            bool last = a == Actions.Length - 1, hot = i == hover && a == hoverAct;
                            Ui.FillRound(g, ar, ar.Height / 2f, Color.FromArgb(Ui.Glass ? (hot ? 255 : 190) : hot ? 90 : 45, last ? Ui.Red : Ui.Blue));
                            Ui.Text(g, Actions[a], Ui.Small, ar, Ui.Glass ? Color.White : last ? Ui.Red : Ui.Blue, Ui.Center);
                        }
                    else if (rightW > 0)
                        Ui.Text(g, it.Right, Ui.BodySemi, new Rectangle(Width - pad - rightW, y, rightW, RowH), it.RightColor ?? Ui.Ink2, Ui.Right);
                    bool nextSel = i + 1 == Selected;
                    if (i < items.Count - 1 && !sel && !nextSel && i != hover && i + 1 != hover)
                        g.DrawLine(pen, pad, y + RowH, Width - pad, y + RowH);
                }
            }
            if (items.Count > VisibleRows)
            {
                float h = Height * (float)VisibleRows / items.Count;
                float top = Height * (float)scroll / items.Count;
                Ui.FillRound(g, new RectangleF(Width - Ui.S(4), top + 2, Ui.S(3), h - 4), Ui.S(1.5f), Ui.Separator);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int ns = Math.Max(0, Math.Min(items.Count - VisibleRows, scroll - Math.Sign(e.Delta)));
            if (ns != scroll)
            {
                scroll = ns;
                Invalidate();
                var h = e as HandledMouseEventArgs;
                if (h != null) h.Handled = true;   // інакше прокрутиться ще й сторінка
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Focus(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            int ha = ActAt(e.Location, h);
            if (h != hover || ha != hoverAct) { hover = h; hoverAct = ha; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int i = HitTest(e.Location);
            if (i < 0) return;
            Selected = i;
            if (items[i].Check.HasValue)
            {
                items[i].Check = !items[i].Check.Value;
                if (CheckChanged != null) CheckChanged(this, EventArgs.Empty);
            }
            Invalidate();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            int act = e.Button == MouseButtons.Left ? ActAt(e.Location, i) : -1;
            if (act >= 0 && ActionClicked != null) ActionClicked(act);
        }
    }

    // Рядки «назва — значення» (як у Налаштуваннях iPhone).
    class KeyValueList : UiControl
    {
        public readonly List<KeyValuePair<string, string>> Rows = new List<KeyValuePair<string, string>>();
        public readonly List<Color?> Colors = new List<Color?>();

        public void Set(int i, string key, string value, Color? color)
        {
            while (Rows.Count <= i) { Rows.Add(new KeyValuePair<string, string>("", "")); Colors.Add(null); }
            if (Rows[i].Key == key && Rows[i].Value == value && Colors[i] == color) return;
            Rows[i] = new KeyValuePair<string, string>(key, value);
            Colors[i] = color;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            int rh = Ui.S(44), pad = Ui.S(16);
            using (var pen = new Pen(Ui.Separator, Math.Max(1f, Ui.Scale)))
            {
                for (int i = 0; i < Rows.Count; i++)
                {
                    int y = i * rh;
                    Ui.Text(g, Rows[i].Key, Ui.Body, new Rectangle(pad, y, Width / 2 - pad, rh), Ui.Ink, Ui.Left);
                    Ui.Text(g, Rows[i].Value, Ui.BodySemi, new Rectangle(Width / 3, y, Width * 2 / 3 - pad, rh), Colors[i] ?? Ui.Ink2, Ui.Right);
                    if (i < Rows.Count - 1) g.DrawLine(pen, pad, y + rh, Width - pad, y + rh);
                }
            }
        }
    }

    // Поле для числа: колесо миші змінює на крок, можна ввести з клавіатури (кома або крапка).
    class NumBox : UiControl
    {
        readonly TextBox tb = new TextBox();
        double value;
        public double Min, Max = 1e9, Step = 1;
        public string Format = "0.##";
        public event EventHandler Changed;

        public NumBox()
        {
            tb.BorderStyle = BorderStyle.None;
            tb.TextAlign = HorizontalAlignment.Center;
            tb.Font = Ui.BodySemi;
            tb.Leave += (s, e) => Commit();
            tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(); } };
            tb.MouseWheel += (s, e) =>
            {
                if (!tb.Focused) return;   // колесо над полем без фокусу прокручує сторінку
                Wheel(e.Delta);
                var h = e as HandledMouseEventArgs;
                if (h != null) h.Handled = true;
            };
            Controls.Add(tb);
            Ui.Rethemers.Add(() => { tb.BackColor = Ui.SolidOnCard(Ui.Fill); tb.ForeColor = Ui.Ink; Invalidate(); });
            tb.BackColor = Ui.SolidOnCard(Ui.Fill);
            tb.ForeColor = Ui.Ink;
        }

        public double Value
        {
            get { return value; }
            set { this.value = Math.Max(Min, Math.Min(Max, value)); tb.Text = this.value.ToString(Format); }
        }

        void Commit()
        {
            double v;
            string t = tb.Text.Trim().Replace(',', '.');
            if (double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) Set(v);
            else Value = value;
        }

        void Set(double v)
        {
            double old = value;
            Value = v;
            if (value != old && Changed != null) Changed(this, EventArgs.Empty);
        }

        void Wheel(int delta) { Set(Math.Round((value + (delta > 0 ? Step : -Step)) / Step) * Step); }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); tb.Focus(); tb.SelectAll(); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int h = tb.PreferredHeight;
            tb.Bounds = new Rectangle(Ui.S(8), (Height - h) / 2, Width - Ui.S(16), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            // Поле вводу Windows не буває напівпрозорим, тому в «Склі» вся плашка того ж суцільного кольору, що й поле.
            Ui.FillRound(g, new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(8), Ui.Glass ? tb.BackColor : Ui.Fill);
        }
    }

    // Стовпчики за останні дні (кВт·год), підпис над стовпчиком — у гривнях.
    class BarChart : UiControl
    {
        public List<KeyValuePair<DateTime, double>> Days = new List<KeyValuePair<DateTime, double>>();
        public double Price;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            if (Days.Count == 0) return;
            int top = Ui.S(20), bottom = Ui.S(20);
            var plot = new Rectangle(Ui.S(8), top, Width - Ui.S(16), Height - top - bottom);
            double max = Math.Max(0.05, Days.Max(d => d.Value));
            float slot = plot.Width / (float)Days.Count;
            float bw = Math.Min(Ui.S(22), slot * 0.6f);
            for (int i = 0; i < Days.Count; i++)
            {
                var d = Days[i];
                bool today = d.Key.Date == DateTime.Today;
                float h = (float)(d.Value / max * plot.Height);
                float x = plot.X + slot * i + (slot - bw) / 2;
                var c = today ? Ui.Blue : Ui.Mix(Ui.Blue, Back, 0.55f);
                if (d.Value > 0) Ui.FillRound(g, new RectangleF(x, plot.Bottom - Math.Max(h, Ui.S(3)), bw, Math.Max(h, Ui.S(3))), Ui.S(3), c);
                else Ui.FillRound(g, new RectangleF(x, plot.Bottom - Ui.S(2), bw, Ui.S(2)), Ui.S(1), Ui.Separator);
                var lbl = new Rectangle((int)(plot.X + slot * i), plot.Bottom + Ui.S(3), (int)slot, Ui.S(16));
                Ui.Text(g, d.Key.Day.ToString(), Ui.Caps, lbl, today ? Ui.Ink : Ui.Ink3, Ui.Center);
                if (d.Value > 0)
                {
                    string money = Energy.Money(d.Value * Price, false);
                    var mr = new Rectangle((int)(plot.X + slot * i) - Ui.S(4), (int)(plot.Bottom - Math.Max(h, Ui.S(3))) - Ui.S(17), (int)slot + Ui.S(8), Ui.S(16));
                    Ui.Text(g, money, Ui.Caps, mr, Ui.Ink2, Ui.Center);
                }
            }
        }
    }
}

namespace TyhyiPK
{
    // Програми плитками, як у «Налаштування → Інстальовані програми»: значок, назва, розмір і дата, меню «…».
    class AppGrid : UiControl
    {
        List<InfoItem> items = new List<InfoItem>();
        int hover = -1, scroll;
        public int Selected = -1;
        public string EmptyText = "";
        public event Action<InfoItem, Point> Menu;

        int Gap { get { return Ui.S(6); } }
        int Cols { get { return Math.Max(1, (Width + Gap) / Ui.S(236)); } }
        int RowH { get { return Ui.S(66); } }
        int Rows { get { return (items.Count + Cols - 1) / Cols; } }
        int VisibleRows { get { return Math.Max(1, Height / RowH); } }
        int TileW { get { return (Width - Ui.S(8) - Gap * (Cols - 1)) / Cols; } }
        public InfoItem SelectedItem { get { return Selected >= 0 && Selected < items.Count ? items[Selected] : null; } }

        public void SetItems(List<InfoItem> list)
        {
            var old = SelectedItem;
            items = list;
            Selected = old == null ? -1 : items.FindIndex(i => i.Title == old.Title && i.Sub == old.Sub);
            scroll = Math.Max(0, Math.Min(scroll, Rows - VisibleRows));
            Invalidate();
        }

        Rectangle Tile(int i) { return new Rectangle(i % Cols * (TileW + Gap), (i / Cols - scroll) * RowH, TileW, RowH - Gap); }
        int HitTest(Point p)
        {
            for (int i = scroll * Cols; i < items.Count; i++) { var r = Tile(i); if (r.Contains(p)) return i; if (r.Y > Height) break; }
            return -1;
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); scroll = Math.Max(0, Math.Min(scroll, Rows - VisibleRows)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            if (items.Count == 0) { Ui.Text(g, EmptyText, Ui.Body, ClientRectangle, Ui.Ink2, Ui.Center); return; }
            for (int i = scroll * Cols; i < items.Count; i++)
            {
                var r = Tile(i);
                if (r.Y > Height) break;
                var it = items[i];
                Ui.FillRound(g, new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), Ui.S(10), i == Selected ? Ui.RowSel : i == hover ? Ui.FillHover : Ui.Fill);
                float s = Ui.S(32);
                AppIcons.Draw(g, it, new RectangleF(r.X + Ui.S(12), r.Y + (r.Height - s) / 2f, s, s));
                int x = r.X + Ui.S(54), w = r.Right - Ui.S(34) - x;
                Ui.Text(g, it.Title, Ui.BodySemi, new Rectangle(x, r.Y + Ui.S(10), w, Ui.S(20)), Ui.Ink, Ui.Left);
                Ui.Text(g, it.Sub, Ui.Small, new Rectangle(x, r.Y + Ui.S(31), w, Ui.S(17)), Ui.Ink2, Ui.Left);
                using (var b = new SolidBrush(Ui.Ink2))
                    for (int d = -1; d <= 1; d++) g.FillEllipse(b, r.Right - Ui.S(19) + d * Ui.S(5) - Ui.S(1.5f), r.Y + r.Height / 2f - Ui.S(1.5f), Ui.S(3), Ui.S(3));
            }
            if (Rows > VisibleRows)
                Ui.FillRound(g, new RectangleF(Width - Ui.S(4), Height * (float)scroll / Rows + 2, Ui.S(3), Height * (float)VisibleRows / Rows - 4), Ui.S(1.5f), Ui.Ink3);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int ns = Math.Max(0, Math.Min(Rows - VisibleRows, scroll - Math.Sign(e.Delta)));
            if (ns == scroll) return;
            scroll = ns; Invalidate();
            var h = e as HandledMouseEventArgs;
            if (h != null) h.Handled = true;
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Focus(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int i = HitTest(e.Location);
            if (i < 0) return;
            Selected = i; Invalidate();
            if (Menu != null) Menu(items[i], e.Location);
        }
    }
}
