// Тихий ПК — «Що займає місце» на системному диску: Windows, програми, ігри, фото й відео, документи,
// дані програм, ШІ-моделі, інше й вільне. Рахує у фоні й малює кольорову смужку з підписами.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TyhyiPK
{
    class StoragePart
    {
        public string Name;
        public long Bytes;
        public Func<Color> Color;
    }

    static class Storage
    {
        public static string Root
        {
            get
            {
                try
                {
                    string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    string r = string.IsNullOrEmpty(w) ? null : Path.GetPathRoot(w);
                    return string.IsNullOrEmpty(r) ? "C:\\" : r;
                }
                catch { return "C:\\"; }
            }
        }

        public static void Totals(out long total, out long free)
        {
            total = free = 0;
            try { var d = new DriveInfo(Root); total = d.TotalSize; free = d.AvailableFreeSpace; } catch { }
        }

        static bool OnRoot(string p) { return !string.IsNullOrEmpty(p) && p.StartsWith(Root, StringComparison.OrdinalIgnoreCase) && Directory.Exists(p); }

        // Розмір папки без переходу за посиланнями (щоб не рахувати двічі) і без папок зі списку skip.
        static long DirSize(string dir, ICollection<string> skip)
        {
            long sum = 0;
            var stack = new Stack<DirectoryInfo>();
            try { stack.Push(new DirectoryInfo(dir)); } catch { return 0; }
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                FileSystemInfo[] items;
                try { items = d.GetFileSystemInfos(); } catch { continue; }
                foreach (var i in items)
                {
                    try
                    {
                        if ((i.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        var sub = i as DirectoryInfo;
                        if (sub != null) { if (skip == null || !skip.Contains(sub.FullName.TrimEnd('\\'))) stack.Push(sub); }
                        else sum += ((FileInfo)i).Length;
                    }
                    catch { }
                }
            }
            return sum;
        }

        static long Sum(IEnumerable<string> dirs, ICollection<string> skip)
        {
            long s = 0;
            foreach (var d in dirs.Where(OnRoot).Distinct(StringComparer.OrdinalIgnoreCase)) s += DirSize(d, skip);
            return s;
        }

        public static List<StoragePart> Scan()
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pfx = Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? "";
            string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

            var games = new List<string>
            {
                Path.Combine(pfx, "Steam\\steamapps\\common"), Path.Combine(pf, "Steam\\steamapps\\common"),
                Path.Combine(pf, "Epic Games"), Path.Combine(Root, "Riot Games"), Path.Combine(pf, "EA Games"),
                Path.Combine(Root, "XboxGames"), Path.Combine(Root, "Games"),
            }.Where(OnRoot).ToList();
            var skip = new HashSet<string>(games.Select(g => g.TrimEnd('\\')), StringComparer.OrdinalIgnoreCase);

            string ollama = Environment.GetEnvironmentVariable("OLLAMA_MODELS");
            if (string.IsNullOrEmpty(ollama)) ollama = Path.Combine(home, ".ollama\\models");
            string appdata = Path.Combine(home, "AppData");
            skip.Add(ollama.TrimEnd('\\'));

            var media = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            };
            var docs = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Path.Combine(home, "Downloads"),
            };

            var parts = new List<StoragePart>
            {
                new StoragePart { Name = "Windows", Bytes = Sum(new[] { win }, null), Color = () => Ui.Blue },
                new StoragePart { Name = "Програми", Bytes = Sum(new[] { pf, pfx, pd }, skip), Color = () => Ui.Purple },
                new StoragePart { Name = "Ігри", Bytes = Sum(games, null), Color = () => Ui.Orange },
                new StoragePart { Name = "Фото, відео й музика", Bytes = Sum(media, skip), Color = () => Ui.Dark ? Color.FromArgb(255, 55, 95) : Color.FromArgb(255, 45, 85) },
                new StoragePart { Name = "Документи й завантаження", Bytes = Sum(docs, skip), Color = () => Ui.Dark ? Color.FromArgb(64, 200, 224) : Color.FromArgb(48, 176, 199) },
                new StoragePart { Name = "Дані програм", Bytes = Sum(new[] { appdata }, skip), Color = () => Ui.Dark ? Color.FromArgb(94, 92, 230) : Color.FromArgb(88, 86, 214) },
                new StoragePart { Name = "ШІ-моделі", Bytes = Sum(new[] { ollama }, null), Color = () => Ui.Green },
            };
            long total, free;
            Totals(out total, out free);
            long used = Math.Max(0, total - free);
            long known = parts.Sum(p => p.Bytes);
            // Деякі системні файли Windows пов'язані між собою й рахуються двічі — не даємо сумі перевищити зайняте.
            if (known > used && known > 0)
            {
                double k = (double)used / known;
                foreach (var p in parts) p.Bytes = (long)(p.Bytes * k);
                known = used;
            }
            parts.Add(new StoragePart { Name = "Інше", Bytes = Math.Max(0, used - known), Color = () => Ui.Ink3 });
            return parts.Where(p => p.Bytes > 0).ToList();
        }
    }

    // Смужка заповненості диска з кольоровими частинами й легендою.
    class DiskBar : UiControl
    {
        static string Sz(long b)
        {
            double gb = b / 1073741824.0;
            if (gb >= 100) return Math.Round(gb) + " ГБ";
            if (gb >= 1) return gb.ToString("0.#") + " ГБ";
            return Math.Round(b / 1048576.0) + " МБ";
        }

        public List<StoragePart> Parts;
        public bool Scanning;
        long total, free;

        public long FixedTotal, FixedFree;   // для знімків екрана
        public void Refresh2() { Storage.Totals(out total, out free); if (FixedTotal > 0) { total = FixedTotal; free = FixedFree; } Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            if (total == 0) Refresh2();
            long used = Math.Max(0, total - free);
            int pad = Ui.S(8);   // картка вже має відступ — контрол стоїть усередині, не перекриваючи заокруглених кутів
            int w = Width - 2 * pad;
            string root = Storage.Root.TrimEnd('\\');
            Ui.Text(g, "Диск " + root, Ui.BodySemi, new Rectangle(pad, Ui.S(7), w, Ui.S(22)), Ui.Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            string info = total > 0 ? "зайнято " + Sz(used) + " з " + Sz(total) + " · вільно " + Sz(free) : "";
            Color infoC = total > 0 && free < total / 10 ? Ui.Red : free < total / 5 ? Ui.Orange : Ui.Ink2;
            Ui.Text(g, info, Ui.Small, new Rectangle(pad, Ui.S(7), w, Ui.S(22)), infoC, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            // Смужка
            var bar = new Rectangle(pad, Ui.S(37), w, Ui.S(14));
            Ui.FillRound(g, bar, bar.Height / 2f, Ui.Fill);
            if (total > 0)
            {
                var old = g.Clip;
                using (var path = Ui.Round(bar, bar.Height / 2f)) g.SetClip(path);
                float x = bar.X;
                if (Parts != null && Parts.Count > 0)
                    foreach (var p in Parts)
                    {
                        float pw = (float)((double)p.Bytes / total * w);
                        using (var b = new SolidBrush(p.Color())) g.FillRectangle(b, x, bar.Y, pw + 0.5f, bar.Height);
                        x += pw;
                        using (var sep = new Pen(Ui.Glass ? Color.FromArgb(60, 0, 0, 0) : Ui.Card, Math.Max(1f, Ui.Scale))) g.DrawLine(sep, x, bar.Y, x, bar.Bottom);
                    }
                else
                {
                    float uw = (float)((double)used / total * w);
                    using (var b = new SolidBrush(Ui.Blue)) g.FillRectangle(b, x, bar.Y, uw, bar.Height);
                }
                g.Clip = old;
            }

            // Легенда
            int lx = pad, ly = Ui.S(63), lh = Ui.S(20), gap = Ui.S(16);
            if (Parts == null || Parts.Count == 0)
            {
                Ui.Text(g, Scanning ? "Рахую, що займає місце… (до хвилини)" : "", Ui.Small, new Rectangle(lx, ly, w, lh), Ui.Ink3, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                return;
            }
            var items = Parts.Select(p => new { p.Name, Text = p.Name + " " + Sz(p.Bytes), C = p.Color() }).ToList();
            items.Add(new { Name = "Вільно", Text = "Вільно " + Sz(free), C = Ui.Fill });
            foreach (var it in items)
            {
                int tw = TextRenderer.MeasureText(g, it.Text, Ui.Small, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(16);
                if (lx + tw > pad + w && lx > pad) { lx = pad; ly += lh + Ui.S(4); }
                using (var b = new SolidBrush(it.C)) g.FillEllipse(b, lx, ly + lh / 2f - Ui.S(4), Ui.S(8), Ui.S(8));
                Ui.Text(g, it.Text, Ui.Small, new Rectangle(lx + Ui.S(13), ly, tw, lh), Ui.Ink2, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                lx += tw + gap;
            }
        }
    }
}
