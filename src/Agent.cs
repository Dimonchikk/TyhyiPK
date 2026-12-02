// Тихий ПК — «Помічник»: вікно чату з бульбашками, кнопками-діями та швидкими питаннями.
// Сам «розум» помічника — у MainForm.Agent.cs. Усе працює локально, без інтернету й без нейромереж.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TyhyiPK
{
    class ChatAction
    {
        public string Text;
        public Action Run;
        public ChatAction(string text, Action run) { Text = text; Run = run; }
    }

    class ChatMsg
    {
        public bool Me, Typing;
        public string Text;
        public List<ChatAction> Actions = new List<ChatAction>();
        // Розкладка (рахується під час малювання)
        public Rectangle Bubble;
        public List<Rectangle> ActionRects = new List<Rectangle>();
    }

    class ChatView : UiControl
    {
        readonly List<ChatMsg> msgs = new List<ChatMsg>();
        public string[] Chips = new string[0];
        public event Action<string> ChipClicked;
        readonly List<Rectangle> chipRects = new List<Rectangle>();
        int scroll, contentH, hoverChip = -1;
        ChatMsg hoverMsg; int hoverAct = -1;

        public ChatView() { Cursor = Cursors.Default; }

        int Pad { get { return Ui.S(16); } }
        int ChipsH { get { return Chips.Length == 0 ? 0 : Ui.S(84); } }

        public ChatMsg Add(bool me, string text)
        {
            var m = new ChatMsg { Me = me, Text = text };
            msgs.Add(m);
            Relayout(true);
            return m;
        }

        public void Remove(ChatMsg m) { msgs.Remove(m); Relayout(true); }

        public void Clear() { msgs.Clear(); Relayout(true); }

        public void Relayout(bool toBottom)
        {
            using (var g = CreateGraphics()) Layout(g);
            if (toBottom) scroll = Math.Max(0, contentH - ViewH);
            Invalidate();
        }

        int ViewH { get { return Height - ChipsH; } }

        void Layout(Graphics g)
        {
            int w = Width - 2 * Pad;
            int maxW = (int)(w * 0.8);
            int y = Pad;
            int av = Ui.S(26);
            foreach (var m in msgs)
            {
                string text = m.Typing ? "…" : m.Text;
                int textW = m.Me ? maxW : maxW - av - Ui.S(8);
                var sz = TextRenderer.MeasureText(g, text, Ui.Body, new Size(textW - Ui.S(24), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                int bw = Math.Max(Ui.S(48), sz.Width + Ui.S(24));
                int bh = sz.Height + Ui.S(18);
                m.ActionRects.Clear();
                if (m.Actions.Count > 0)
                {
                    // Кнопки-дії під текстом, переносяться в кілька рядків.
                    int ax = Ui.S(12), ay = bh - Ui.S(4), rowH = Ui.S(28), gap = Ui.S(6);
                    int lineW = Math.Max(bw, textW);
                    foreach (var a in m.Actions)
                    {
                        int aw = TextRenderer.MeasureText(g, a.Text, Ui.Small, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(22);
                        if (ax + aw > lineW - Ui.S(12) && ax > Ui.S(12)) { ax = Ui.S(12); ay += rowH + gap; }
                        m.ActionRects.Add(new Rectangle(ax, ay, aw, rowH));
                        ax += aw + gap;
                        bw = Math.Max(bw, Math.Min(lineW, ax + Ui.S(6)));
                    }
                    bh = ay + rowH + Ui.S(12);
                }
                int x = m.Me ? Pad + w - bw : Pad + av + Ui.S(8);
                m.Bubble = new Rectangle(x, y, bw, bh);
                y += bh + Ui.S(10);
            }
            contentH = y + Ui.S(4);
            scroll = Math.Max(0, Math.Min(scroll, Math.Max(0, contentH - ViewH)));
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (IsHandleCreated) Relayout(false); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            Layout(g);
            var clip = g.Clip;
            g.SetClip(new Rectangle(0, 0, Width, ViewH));
            int av = Ui.S(26);
            foreach (var m in msgs)
            {
                var b = m.Bubble; b.Offset(0, -scroll);
                if (b.Bottom < 0 || b.Top > ViewH) continue;
                if (!m.Me)
                {
                    // Значок помічника зліва від бульбашки.
                    var a = new RectangleF(Pad, b.Top + Ui.S(2), av, av);
                    using (var br = new SolidBrush(Color.FromArgb(Ui.Glass ? 170 : 255, Modes.Get("ai").Color))) g.FillEllipse(br, a);
                    Icons.Draw(g, "ai", RectangleF.Inflate(a, -Ui.S(5), -Ui.S(5)), Color.White);
                }
                Color fill = m.Me ? (Ui.Glass ? Color.FromArgb(200, Ui.Blue) : Ui.Blue) : Ui.Fill;
                Ui.FillRound(g, b, Ui.S(14), fill);
                Color fore = m.Me ? Color.White : Ui.Ink;
                string text = m.Typing ? "друкую…" : m.Text;
                var tr = new Rectangle(b.X + Ui.S(12), b.Y + Ui.S(9), b.Width - Ui.S(24), b.Height - Ui.S(18));
                TextRenderer.DrawText(g, text, m.Typing ? Ui.Small : Ui.Body, tr, m.Typing ? Ui.Ink3 : fore,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                for (int i = 0; i < m.ActionRects.Count; i++)
                {
                    var r = m.ActionRects[i]; r.Offset(b.X, b.Y);
                    bool hv = hoverMsg == m && hoverAct == i;
                    Color af = hv ? Ui.Mix(Ui.Blue, Color.White, 0.15f) : Ui.Blue;
                    Ui.FillRound(g, r, r.Height / 2f, Ui.Glass ? Color.FromArgb(215, af) : af);
                    Ui.Text(g, m.Actions[i].Text, Ui.Small, r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
            g.Clip = clip;

            // Швидкі питання внизу.
            chipRects.Clear();
            if (Chips.Length > 0)
            {
                int top = ViewH;
                using (var pen = new Pen(Ui.Separator)) g.DrawLine(pen, Pad, top, Width - Pad, top);
                int x = Pad, y = top + Ui.S(10), h = Ui.S(28), gap = Ui.S(8);
                for (int i = 0; i < Chips.Length; i++)
                {
                    int cw = TextRenderer.MeasureText(g, Chips[i], Ui.Small, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(24);
                    if (x + cw > Width - Pad && x > Pad) { x = Pad; y += h + gap; }
                    if (y + h > Height) break;
                    var r = new Rectangle(x, y, cw, h);
                    chipRects.Add(r);
                    Ui.FillRound(g, r, h / 2f, hoverChip == i ? Ui.FillHover : Ui.Fill);
                    Ui.Text(g, Chips[i], Ui.Small, r, Ui.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    x += cw + gap;
                }
            }

            // Смужка прокрутки.
            if (contentH > ViewH)
            {
                float k = (float)ViewH / contentH;
                float th = Math.Max(Ui.S(30), ViewH * k);
                float ty = (ViewH - th) * scroll / Math.Max(1f, contentH - ViewH);
                Ui.FillRound(g, new RectangleF(Width - Ui.S(6), ty + Ui.S(2), Ui.S(3), th - Ui.S(4)), Ui.S(2), Ui.Separator);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int max = Math.Max(0, contentH - ViewH);
            scroll = Math.Max(0, Math.Min(max, scroll - e.Delta / 2));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int chip = chipRects.FindIndex(r => r.Contains(e.Location));
            ChatMsg hm = null; int ha = -1;
            if (e.Y < ViewH)
                foreach (var m in msgs)
                    for (int i = 0; i < m.ActionRects.Count; i++)
                    {
                        var r = m.ActionRects[i]; r.Offset(m.Bubble.X, m.Bubble.Y - scroll);
                        if (r.Contains(e.Location)) { hm = m; ha = i; }
                    }
            if (chip != hoverChip || hm != hoverMsg || ha != hoverAct)
            {
                hoverChip = chip; hoverMsg = hm; hoverAct = ha;
                Cursor = chip >= 0 || ha >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e) { hoverChip = -1; hoverMsg = null; hoverAct = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (hoverChip >= 0 && hoverChip < Chips.Length && ChipClicked != null) { ChipClicked(Chips[hoverChip]); return; }
            if (hoverMsg != null && hoverAct >= 0 && hoverAct < hoverMsg.Actions.Count)
            {
                var a = hoverMsg.Actions[hoverAct];
                if (a.Run != null) a.Run();
            }
        }
    }

    // Поле вводу питання: заокруглена плашка з текстовим полем і кнопкою «Надіслати».
    class ChatInput : UiControl
    {
        public readonly TextBox Box = new TextBox();
        public event Action<string> Send;
        bool hoverSend;

        public ChatInput()
        {
            OnBg = true;
            Box.BorderStyle = BorderStyle.None;
            Box.Font = Ui.Body;
            Controls.Add(Box);
            Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Fire(); }
            };
            Ui.Rethemers.Add(Retheme);
            Retheme();
            Box.HandleCreated += (s, e) => { try { SendMessage(Box.Handle, 0x1501, (IntPtr)1, "Напиши питання, наприклад: чому гріється ПК?"); } catch { } };
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        void Retheme() { Box.BackColor = Ui.SolidOnCard(Ui.Fill); Box.ForeColor = Ui.Ink; Invalidate(); }

        void Fire()
        {
            string t = Box.Text.Trim();
            if (t.Length == 0) return;
            Box.Text = "";
            if (Send != null) Send(t);
        }

        Rectangle SendRect { get { return new Rectangle(Width - Height + Ui.S(4), Ui.S(4), Height - Ui.S(8), Height - Ui.S(8)); } }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int h = Box.PreferredHeight;
            Box.Bounds = new Rectangle(Ui.S(16), (Height - h) / 2, Math.Max(Ui.S(40), Width - Height - Ui.S(20)), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            Ui.FillRound(g, new RectangleF(0, 0, Width - 1, Height - 1), (Height - 1) / 2f, Ui.Glass ? Box.BackColor : Ui.SolidOnCard(Ui.Fill));
            var s = SendRect;
            using (var b = new SolidBrush(hoverSend ? Ui.Mix(Ui.Blue, Color.White, 0.15f) : Ui.Blue)) g.FillEllipse(b, s);
            // Стрілка вгору.
            using (var pen = new Pen(Color.White, Math.Max(1.5f, Ui.Scale * 1.8f)))
            {
                pen.StartCap = pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                float cx = s.X + s.Width / 2f, cy = s.Y + s.Height / 2f, r = s.Width * 0.22f;
                g.DrawLine(pen, cx, cy + r, cx, cy - r);
                g.DrawLine(pen, cx - r * 0.8f, cy - r * 0.2f, cx, cy - r);
                g.DrawLine(pen, cx + r * 0.8f, cy - r * 0.2f, cx, cy - r);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = SendRect.Contains(e.Location);
            if (h != hoverSend) { hoverSend = h; Cursor = h ? Cursors.Hand : Cursors.IBeam; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (SendRect.Contains(e.Location)) Fire(); else Box.Focus();
        }
    }
}
