// Тихий ПК — як зношується батарея: історія максимальної ємності з дня встановлення Windows.
// Джерела: звіт Windows про батарею (powercfg /batteryreport — там щоденна історія ємності)
// плюс власні заміри програми раз на день. Малює графік і рахує, скільки відсотків губиться за рік.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;

namespace TyhyiPK
{
    class BatteryPoint
    {
        public DateTime Day;
        public double Full, Design;
        public double Pct { get { return Design > 0 ? Math.Min(110, Full / Design * 100) : double.NaN; } }
    }

    static class BatteryHistory
    {
        static string OwnFile { get { return Path.Combine(Power.StateDir, "battery-history.txt"); } }
        static string ReportFile { get { return Path.Combine(Path.GetTempPath(), "tyhyipk-battery.xml"); } }

        // Записати сьогоднішній замір (один на день).
        public static void Record(BatteryInfo b)
        {
            if (b == null || !b.Present || !(b.FullMWh > 0) || !(b.DesignMWh > 0)) return;
            try
            {
                string day = DateTime.Today.ToString("yyyy-MM-dd");
                var lines = File.Exists(OwnFile) ? File.ReadAllLines(OwnFile).ToList() : new List<string>();
                // Сьогоднішній замір переписуємо: батарею могли замінити посеред дня.
                lines.RemoveAll(l => l.StartsWith(day));
                lines.Add(day + ";" + Math.Round(b.FullMWh) + ";" + Math.Round(b.DesignMWh));
                Directory.CreateDirectory(Path.GetDirectoryName(OwnFile));
                File.WriteAllLines(OwnFile, lines);
            }
            catch { }
        }

        // Дата, коли батарею, схоже, замінили (ємність різко зросла), або null.
        public static DateTime? ReplacedOn;

        // Уся історія: звіт Windows + власні заміри + поточний замір, по одній точці на тиждень (щоб графік був рівний).
        // Якщо батарею замінили, лишається лише історія нової батареї.
        public static List<BatteryPoint> Load(BatteryInfo cur)
        {
            var pts = new List<BatteryPoint>();
            pts.AddRange(FromReport());
            try
            {
                if (File.Exists(OwnFile))
                    foreach (string l in File.ReadAllLines(OwnFile))
                    {
                        var p = l.Split(';');
                        DateTime d;
                        if (p.Length >= 3 && DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                            pts.Add(new BatteryPoint { Day = d, Full = double.Parse(p[1], CultureInfo.InvariantCulture), Design = double.Parse(p[2], CultureInfo.InvariantCulture) });
                    }
            }
            catch { }
            if (cur != null && cur.Present && cur.FullMWh > 0 && cur.DesignMWh > 0)
                pts.Add(new BatteryPoint { Day = DateTime.Today, Full = cur.FullMWh, Design = cur.DesignMWh });

            // По одній точці на день: останній замір дня (поточний — найсвіжіший).
            var days = pts.Where(p => !double.IsNaN(p.Pct) && p.Pct > 5)
                .GroupBy(p => p.Day.Date).Select(g => g.Last()).OrderBy(p => p.Day).ToList();

            // Заміна батареї: ємність стрибнула вгору на 20+ пунктів або змінилась заводська ємність.
            ReplacedOn = null;
            for (int i = days.Count - 1; i > 0; i--)
            {
                var a = days[i - 1]; var b = days[i];
                if (b.Pct - a.Pct >= 20 || Math.Abs(b.Design - a.Design) > a.Design * 0.05)
                {
                    ReplacedOn = b.Day;
                    days = days.Skip(i).ToList();
                    break;
                }
            }

            DateTime start = days.Count > 0 ? days[0].Day : DateTime.Today;
            var weeks = days.GroupBy(p => { var w = p.Day.AddDays(-(int)p.Day.DayOfWeek); return w < start ? start : w; })
                .Select(g => new BatteryPoint { Day = g.Key, Full = g.Average(x => x.Full), Design = g.Average(x => x.Design) })
                .OrderBy(p => p.Day).ToList();
            // Остання точка — найсвіжіший замір, а не середнє за тиждень: графік закінчується тим, що зараз.
            if (days.Count > 0 && weeks.Count > 0)
            {
                var lastDay = days[days.Count - 1];
                var w = weeks[weeks.Count - 1];
                if (w.Day == lastDay.Day) weeks[weeks.Count - 1] = lastDay;
                else weeks.Add(lastDay);
                if (weeks.Count >= 2 && weeks[weeks.Count - 1].Day == weeks[weeks.Count - 2].Day) weeks.RemoveAt(weeks.Count - 2);
            }
            return weeks;
        }

        static List<BatteryPoint> FromReport()
        {
            var res = new List<BatteryPoint>();
            try
            {
                // Звіт оновлюємо не частіше, ніж раз на день: powercfg працює кілька секунд.
                var fi = new FileInfo(ReportFile);
                if (!fi.Exists || (DateTime.Now - fi.LastWriteTime).TotalHours > 20)
                {
                    var psi = new ProcessStartInfo("powercfg.exe", "/batteryreport /xml /output \"" + ReportFile + "\"")
                    { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
                    using (var p = Process.Start(psi)) p.WaitForExit(30000);
                }
                if (!File.Exists(ReportFile)) return res;
                var doc = new XmlDocument();
                doc.Load(ReportFile);
                foreach (XmlElement e in doc.GetElementsByTagName("HistoryEntry"))
                {
                    double full, design;
                    DateTime d;
                    string ds = e.GetAttribute("LocalStartDate");
                    if (string.IsNullOrEmpty(ds)) ds = e.GetAttribute("StartDate");
                    if (!DateTime.TryParse(ds, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) continue;
                    if (!double.TryParse(e.GetAttribute("FullChargeCapacity"), NumberStyles.Any, CultureInfo.InvariantCulture, out full)) continue;
                    if (!double.TryParse(e.GetAttribute("DesignCapacity"), NumberStyles.Any, CultureInfo.InvariantCulture, out design)) continue;
                    if (full > 0 && design > 0) res.Add(new BatteryPoint { Day = d.Date, Full = full, Design = design });
                }
            }
            catch { }
            return res;
        }

        // Скільки відсотків ємності губиться за рік (за останні до 12 місяців), або NaN, якщо даних замало.
        public static double LossPerYear(List<BatteryPoint> pts)
        {
            if (pts.Count < 3) return double.NaN;
            var last = pts[pts.Count - 1].Day;
            var use = pts.Where(p => (last - p.Day).TotalDays <= 365).ToList();
            if (use.Count < 3 || (use[use.Count - 1].Day - use[0].Day).TotalDays < 30) return double.NaN;
            double n = use.Count, mx = use.Average(p => (p.Day - last).TotalDays), my = use.Average(p => p.Pct);
            double num = use.Sum(p => ((p.Day - last).TotalDays - mx) * (p.Pct - my));
            double den = use.Sum(p => Math.Pow((p.Day - last).TotalDays - mx, 2));
            if (den <= 0) return double.NaN;
            return -num / den * 365;   // додатне — втрата за рік
        }
    }

    // Графік максимальної ємності батареї з часом.
    class HealthChart : UiControl
    {
        public List<BatteryPoint> Points = new List<BatteryPoint>();
        public string Empty = "Збираю історію…";

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var pts = Points;
            int padL = Ui.S(40), padR = Ui.S(12), padT = Ui.S(12), padB = Ui.S(24);
            var plot = new Rectangle(padL, padT, Width - padL - padR, Height - padT - padB);
            if (pts == null || pts.Count < 2)
            {
                Ui.Text(g, pts == null || pts.Count == 0 ? Empty : BatteryHistory.ReplacedOn.HasValue ? "Нова батарея: " + Math.Min(100, Math.Round(pts[0].Pct)) + "%. Графік з'явиться за кілька днів." : "Поки є лише один замір — графік з'явиться за кілька днів.", Ui.Small,
                    new Rectangle(0, 0, Width, Height), Ui.Ink3, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            double min = pts.Min(p => p.Pct), max = pts.Max(p => p.Pct);
            double lo = Math.Floor(Math.Min(min, 80) / 10) * 10 - 0, hi = Math.Max(100, Math.Ceiling(max / 5) * 5);
            if (hi - lo < 20) lo = hi - 20;
            DateTime t0 = pts[0].Day, t1 = pts[pts.Count - 1].Day;
            double span = Math.Max(1, (t1 - t0).TotalDays);
            Func<DateTime, float> X = t => plot.Left + (float)((t - t0).TotalDays / span) * plot.Width;
            Func<double, float> Y = v => plot.Bottom - (float)((v - lo) / (hi - lo)) * plot.Height;

            // Сітка й підписи відсотків
            using (var pen = new Pen(Ui.Separator, Math.Max(1f, Ui.Scale)))
                for (double v = lo; v <= hi + 0.1; v += 10)
                {
                    float y = Y(v);
                    g.DrawLine(pen, plot.Left, y, plot.Right, y);
                    Ui.Text(g, v + "%", Ui.Small, new Rectangle(0, (int)y - Ui.S(9), padL - Ui.S(6), Ui.S(18)), Ui.Ink3, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                }
            // Межа 80% — після неї батарею зазвичай радять міняти
            if (lo < 80)
                using (var pen = new Pen(Color.FromArgb(150, Ui.Orange), Math.Max(1f, Ui.Scale)) { DashStyle = DashStyle.Dash })
                    g.DrawLine(pen, plot.Left, Y(80), plot.Right, Y(80));

            // Підписи дат: початок, середина, кінець
            var ci = new CultureInfo("uk-UA");
            Func<DateTime, string> fmt = d => span > 400 ? d.ToString("MMM yyyy", ci) : d.ToString("d MMM", ci);
            Ui.Text(g, fmt(t0), Ui.Small, new Rectangle(plot.Left, plot.Bottom + Ui.S(4), Ui.S(120), Ui.S(18)), Ui.Ink3, Ui.Left);
            Ui.Text(g, fmt(t0.AddDays(span / 2)), Ui.Small, new Rectangle(plot.Left + plot.Width / 2 - Ui.S(60), plot.Bottom + Ui.S(4), Ui.S(120), Ui.S(18)), Ui.Ink3, TextFormatFlags.HorizontalCenter);
            Ui.Text(g, fmt(t1), Ui.Small, new Rectangle(plot.Right - Ui.S(120), plot.Bottom + Ui.S(4), Ui.S(120), Ui.S(18)), Ui.Ink3, TextFormatFlags.Right);

            // Лінія й заливка під нею
            var line = pts.Select(p => new PointF(X(p.Day), Y(p.Pct))).ToArray();
            double lastPct = pts[pts.Count - 1].Pct;
            Color c = lastPct < 60 ? Ui.Red : lastPct < 80 ? Ui.Orange : Ui.Green;
            using (var path = new GraphicsPath())
            {
                path.AddLines(line);
                path.AddLine(line[line.Length - 1].X, plot.Bottom, line[0].X, plot.Bottom);
                using (var br = new LinearGradientBrush(plot, Color.FromArgb(90, c), Color.FromArgb(0, c), 90f)) g.FillPath(br, path);
            }
            using (var pen = new Pen(c, Math.Max(2f, Ui.Scale * 2)) { LineJoin = LineJoin.Round })
                g.DrawLines(pen, line);
            var lp = line[line.Length - 1];
            float r = Ui.S(4);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, lp.X - r, lp.Y - r, 2 * r, 2 * r);
        }
    }
}
