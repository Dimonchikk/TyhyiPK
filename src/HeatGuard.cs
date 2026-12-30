// Тихий ПК — межа температури в іграх: регулятор (чистий розрахунок) і «гальма» процесора та відеокарти.
// Програма не чіпає саму гру: вона потроху знижує найвищу частоту процесора й ліміт карти, доки не стане прохолодніше.
using System;
using System.Globalization;
using System.Linq;

namespace TyhyiPK
{
    // Регулятор: тримає температуру біля межі маленькими кроками. 0 — нічого не притримуємо.
    class HeatStep
    {
        public readonly int Max;
        public int Step;
        public double Temp = double.NaN;          // згладжена температура
        double sinceUp = 99, sinceDown = 99, blind;
        public HeatStep(int max) { Max = max; }

        public int Tick(double t, double limit, double dt)
        {
            if (double.IsNaN(t))
            {
                blind += dt;
                if (blind > 30) Reset();          // датчик зник — наосліп не гальмуємо
                return Step;
            }
            blind = 0;
            Temp = double.IsNaN(Temp) ? t : Temp + (t - Temp) * Math.Min(1, dt / 4);
            sinceUp += dt; sinceDown += dt;
            double over = Temp - limit;
            if (over > 0.5 && sinceUp >= 6 && Step < Max) { Step = Math.Min(Max, Step + (over > 6 ? 2 : 1)); sinceUp = 0; sinceDown = 0; }
            else if (over < -4 && Step > 0 && sinceDown >= 20) { Step--; sinceDown = 0; }
            return Step;
        }
        public void Reset() { Step = 0; Temp = double.NaN; sinceUp = sinceDown = 99; blind = 0; }

        // Перевірка на простій моделі: деталь гріється до 97°, кожен крок забирає частину тепла.
        public static string Test()
        {
            foreach (double limit in new[] { 75.0, 80, 85, 90 })
            {
                var h = new HeatStep(6);
                double t = 50, worst = 0;
                int changes = 0, prev = 0;
                for (int sec = 0; sec < 1800; sec += 2)
                {
                    h.Tick(t, limit, 2);
                    double goal = 30 + 67 * (1 - 0.075 * h.Step);
                    t += (goal - t) * 2 / 25.0;
                    if (sec > 300) { worst = Math.Max(worst, t); if (h.Step != prev) changes++; }
                    prev = h.Step;
                }
                if (worst > limit + 2.5) return "межа " + limit + ": було " + worst.ToString("0.0");
                if (h.Step == 0) return "межа " + limit + ": не спрацювало";
                if (changes > 80) return "межа " + limit + ": смикається " + changes;
                for (int sec = 0; sec < 300; sec += 2) h.Tick(45, limit, 2);
                if (h.Step != 0) return "межа " + limit + ": не відпустило";
            }
            var b = new HeatStep(6);
            for (int i = 0; i < 20; i++) b.Tick(99, 80, 2);
            for (int i = 0; i < 20; i++) b.Tick(double.NaN, 80, 2);
            return b.Step == 0 ? null : "без датчика не відпустило";
        }
    }

    // Гальма. Перед першим кроком запам'ятовує, що було, і завжди повертає саме це — навіть після аварійного вимкнення.
    static class HeatBrake
    {
        public static readonly int[] CpuMax = { 100, 99, 90, 82, 75, 68, 60 };     // 99 — без турбобуста, це дає найбільше
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly object Sync = new object();
        static int cpuStep, gpuStep;
        static Pair cpuBase, boostBase;
        static double gpuBase = double.NaN, clockMax = double.NaN;
        static bool clockLocked, closed;      // closed — програма виходить, більше нічого не гальмуємо
        static bool? canClock;

        public static int CpuPct(int step) { return CpuMax[Math.Max(0, Math.Min(CpuMax.Length - 1, step))]; }
        public static int GpuPct(int step) { return 100 - 7 * step; }
        public static int GpuHold(int step) { return (clockLocked ? 9 : 7) * step; }

        public static void Cpu(int step)
        {
            lock (Sync)
            {
                if (closed || step == cpuStep) return;
                if (step == 0) { ReleaseCpuCore(); return; }
                if (cpuBase == null)
                {
                    cpuBase = Power.Get("PROCTHROTTLEMAX");
                    boostBase = Power.Get("PERFBOOSTMODE");
                    if (cpuBase == null) return;
                    Settings.Set("GuardCpu", string.Join(";", new[] { cpuBase.AC, cpuBase.DC, boostBase == null ? -1 : boostBase.AC, boostBase == null ? -1 : boostBase.DC }));
                }
                int v = CpuPct(step);
                Power.Set("PROCTHROTTLEMAX", Math.Min(cpuBase.AC, v), Math.Min(cpuBase.DC, v));
                if (boostBase != null) Power.Set("PERFBOOSTMODE", 0, 0);
                Power.Commit();
                cpuStep = step;
            }
        }

        static void ReleaseCpuCore()
        {
            cpuStep = 0;
            if (cpuBase == null) return;
            Power.Set("PROCTHROTTLEMAX", cpuBase.AC, cpuBase.DC);
            if (boostBase != null) Power.Set("PERFBOOSTMODE", boostBase.AC, boostBase.DC);
            Power.Commit();
            cpuBase = boostBase = null;
            Settings.Set("GuardCpu", "");
        }
        public static void ReleaseCpu() { lock (Sync) ReleaseCpuCore(); }

        // Чи можна притримати карту: лімітом ватів або, якщо його не дають (ноутбуки), найвищою частотою.
        public static bool GpuCan { get { return Gpu.CanLimit || canClock == true || (Gpu.Smi != null && canClock == null); } }

        static bool Smi(string args)
        {
            string o;
            return Tool.Run(Gpu.Smi, "-i 0 " + args, out o, 8000) == 0 && o.IndexOf("not supported", StringComparison.OrdinalIgnoreCase) < 0 && o.IndexOf("permission", StringComparison.OrdinalIgnoreCase) < 0;
        }

        public static void GpuTo(int step)
        {
            lock (Sync)
            {
                if (closed || step == gpuStep || Gpu.Smi == null) return;
                if (step == 0) { ReleaseGpuCore(); return; }
                if (Gpu.CanLimit)
                {
                    if (double.IsNaN(gpuBase))
                    {
                        double[] v;
                        gpuBase = Gpu.Query(out v) && !double.IsNaN(v[3]) ? v[3] : Gpu.Default;
                        Settings.Set("GuardGpu", gpuBase.ToString("0", Inv));
                    }
                    double w = Math.Max(Gpu.Min, Math.Round(gpuBase * GpuPct(step) / 100));
                    if (Smi("-pl " + w.ToString("0", Inv))) { gpuStep = step; return; }
                }
                if (canClock == false) return;
                if (double.IsNaN(clockMax))
                {
                    string o;
                    double c;
                    if (Tool.Run(Gpu.Smi, "-i 0 --query-gpu=clocks.max.graphics --format=csv,noheader,nounits", out o, 8000) == 0
                        && double.TryParse(o.Trim().Split('\n')[0].Trim(), NumberStyles.Float, Inv, out c) && c > 300) clockMax = c;
                    else { canClock = false; return; }
                }
                Settings.Set("GuardClock", "1");
                canClock = Smi("-lgc 210," + Math.Round(clockMax * (100 - 9 * step) / 100).ToString("0", Inv));
                if (canClock == true) { clockLocked = true; gpuStep = step; }
                else Settings.Set("GuardClock", "");
            }
        }

        static void ReleaseGpuCore()
        {
            gpuStep = 0;
            if (!double.IsNaN(gpuBase)) { Smi("-pl " + gpuBase.ToString("0", Inv)); gpuBase = double.NaN; Settings.Set("GuardGpu", ""); }
            if (clockLocked) { Smi("-rgc"); clockLocked = false; Settings.Set("GuardClock", ""); }
        }
        public static void ReleaseGpu() { lock (Sync) ReleaseGpuCore(); }
        public static void ReleaseAll() { lock (Sync) { ReleaseCpuCore(); ReleaseGpuCore(); } }

        public static void Close() { lock (Sync) { closed = true; ReleaseAll(); } }

        // Після збою чи вимкнення світла посеред гри: повернути те, що було до гальм.
        public static void Recover()
        {
            try
            {
                lock (Sync)
                {
                    var p = Settings.Get("GuardCpu", "").Split(';').Select(x => { int v; return int.TryParse(x, out v) ? v : -1; }).ToArray();
                    if (p.Length == 4 && p[0] > 0 && p[0] <= 100 && p[1] > 0 && p[1] <= 100)
                    {
                        cpuBase = new Pair(p[0], p[1]);
                        boostBase = p[2] >= 0 && p[3] >= 0 ? new Pair(p[2], p[3]) : null;
                        ReleaseCpuCore();
                    }
                    double w;
                    if (double.TryParse(Settings.Get("GuardGpu", ""), NumberStyles.Float, Inv, out w) && Gpu.CanLimit && w >= Gpu.Min && w <= Gpu.Max)
                    {
                        gpuBase = w;
                        ReleaseGpuCore();
                        Gpu.StartLimit = w;
                    }
                    if (Settings.Get("GuardClock", "") == "1" && Gpu.Smi != null) { clockLocked = true; ReleaseGpuCore(); }
                }
            }
            catch { }
        }
    }
}
