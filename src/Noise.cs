// Тихий ПК — «Шумомір»: слухає мікрофоном, наскільки гучно працює комп'ютер.
// Звук живе лише в пам'яті частку секунди: з нього рахується гучність і спектр, нічого не записується й не надсилається.
// Розрахунок (Ear) такий самий, як у версії для Mac (mac/Sources/Noise.swift), щоб числа обох програм означали одне й те саме.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace TyhyiPK
{
    // Гучність (дБ за кривою A, як чує людина), спектр і окремий тон.
    class Ear
    {
        public const int N = 4096, BandCount = 28;
        const double FLo = 60, FHi = 12000;
        public class Frame { public double Db; public double[] Bands; }   // дБ відносно найгучнішого, що може передати мікрофон

        readonly double rate, wsum;
        readonly double[] win = new double[N], weight = new double[N / 2 + 1], buf = new double[N];
        readonly int[] band = new int[N / 2 + 1];
        double[] avg;                                                     // згладжений спектр потужності
        int fill;

        public Ear(double rate)
        {
            this.rate = rate;
            for (int i = 0; i < N; i++) { win[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N); wsum += win[i] * win[i]; }
            for (int k = 0; k <= N / 2; k++)
            {
                double f = k * rate / N;
                weight[k] = f < 40 ? 0 : Math.Pow(10, AWeight(f) / 10);
                band[k] = f < FLo || f >= FHi ? -1 : Math.Min(BandCount - 1, (int)(Math.Log(f / FLo) / Math.Log(FHi / FLo) * BandCount));
            }
        }

        static double AWeight(double f)
        {
            double f2 = f * f;
            double r = 12194.0 * 12194.0 * f2 * f2 / ((f2 + 20.6 * 20.6) * Math.Sqrt((f2 + 107.7 * 107.7) * (f2 + 737.9 * 737.9)) * (f2 + 12194.0 * 12194.0));
            return 20 * Math.Log10(r) + 2.0;
        }

        public List<Frame> Feed(float[] x, int count)
        {
            var res = new List<Frame>();
            for (int i = 0; i < count; i++)
            {
                buf[fill++] = x[i];
                if (fill == N) { res.Add(Make()); fill = 0; }
            }
            return res;
        }

        Frame Make()
        {
            double mean = buf.Average();
            var re = new double[N];
            var im = new double[N];
            for (int i = 0; i < N; i++) re[i] = (buf[i] - mean) * win[i];
            Fft(re, im);
            double total = 0;
            var b = new double[BandCount];
            var p = new double[N / 2 + 1];
            for (int k = 1; k < N / 2; k++)
            {
                p[k] = 2 * (re[k] * re[k] + im[k] * im[k]) / (N * wsum);
                double a = p[k] * weight[k];
                total += a;
                if (band[k] >= 0) b[band[k]] += a;
            }
            if (avg == null) avg = p;
            else for (int k = 0; k < p.Length; k++) avg[k] += (p[k] - avg[k]) * 0.05;
            return new Frame { Db = DB(total), Bands = b.Select(DB).ToArray() };
        }

        static double DB(double p) { return p > 1e-14 ? 10 * Math.Log10(p) : -140; }

        // Окремий тон (писк або гул), якщо він помітно вирізняється з рівного шуму. Повертає частоту або NaN.
        public double Tone()
        {
            if (avg == null) return double.NaN;
            double df = rate / N, total = 0, bestP = 0;
            for (int k = 0; k < avg.Length; k++) total += avg[k] * weight[k];
            int best = 0;
            var near = new List<double>();
            for (int k = Math.Max(4, (int)(90 / df)); k < Math.Min(avg.Length - 40, (int)(9000 / df)); k++)
            {
                if (!(avg[k] > avg[k - 1] && avg[k] >= avg[k + 1])) continue;
                double a = (avg[k - 1] + avg[k] + avg[k + 1]) * weight[k];
                if (a <= total * 0.05 || a <= bestP) continue;
                int w = Math.Max(10, k / 12);
                near.Clear();
                for (int j = Math.Max(2, k - w); j <= Math.Min(avg.Length - 2, k + w); j++) if (Math.Abs(j - k) > 3) near.Add(avg[j]);
                near.Sort();
                if (avg[k] > near[near.Count / 2] * 20) { best = k; bestP = a; }
            }
            if (best == 0) return double.NaN;
            double m = avg[best - 1] + avg[best] + avg[best + 1];
            return df * ((best - 1) * avg[best - 1] + best * avg[best] + (best + 1) * avg[best + 1]) / m;
        }

        static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double a = -2 * Math.PI / len;
                int h = len / 2;
                for (int k = 0; k < h; k++)
                {
                    double wr = Math.Cos(a * k), wi = Math.Sin(a * k);
                    for (int i = k; i < n; i += len)
                    {
                        double xr = re[i + h] * wr - im[i + h] * wi, xi = re[i + h] * wi + im[i + h] * wr;
                        re[i + h] = re[i] - xr; im[i + h] = im[i] - xi;
                        re[i] += xr; im[i] += xi;
                    }
                }
            }
        }

        // Рівний шум під випадковими звуками: нижня чверть замірів. Кашель чи двері його не псують.
        public static double Steady(List<double> v, out bool clean)
        {
            clean = false;
            if (v.Count < 20) return double.NaN;
            var s = v.OrderBy(d => d).ToList();
            clean = s[s.Count * 3 / 4] - s[s.Count / 10] <= 6;
            return s[s.Count / 4];
        }

        public static string Word(double d) { return d < 30 ? "Майже тиша" : d < 37 ? "Дуже тихо" : d < 44 ? "Тихо" : d < 52 ? "Помітно" : d < 60 ? "Гучно" : "Дуже гучно"; }
        public static string Like(double d) { return d < 30 ? "як уночі в спальні" : d < 37 ? "як у бібліотеці" : d < 44 ? "як у тихій кімнаті" : d < 52 ? "як холодильник поруч" : d < 60 ? "як спокійна розмова" : "як пилосос у сусідній кімнаті"; }
        public static string ToneWord(double f) { return f < 300 ? "низький гул" : f < 2000 ? "гудіння" : "тонкий писк"; }
        public static Color Tint(double d) { return d < 44 ? Ui.Green : d < 52 ? Ui.Orange : Ui.Red; }

        // Перевірка на відомих звуках (ключ /noisetest): повертає null або що не так.
        public static string Test()
        {
            Func<double, double, int, float[]> sine = (f, a, n) => Enumerable.Range(0, n).Select(i => (float)(a * Math.Sin(2 * Math.PI * f * i / 48000))).ToArray();
            var rnd = new Random(7);
            var x = sine(1000, 0.1, 48000);
            var e1 = new Ear(48000);
            double l1 = e1.Feed(x, x.Length).Last().Db;
            if (Math.Abs(l1 + 23) > 0.2 || Math.Abs(e1.Tone() - 1000) > 12) return "1 кГц: " + l1 + " / " + e1.Tone();
            x = sine(100, 0.1, 48000);
            double l2 = new Ear(48000).Feed(x, x.Length).Last().Db;
            if (Math.Abs(l2 + 42.1) > 0.6) return "крива A: " + l2;
            var e3 = new Ear(48000);
            x = Enumerable.Range(0, 192000).Select(i => (float)(0.01 * (rnd.NextDouble() * 2 - 1))).ToArray();
            e3.Feed(x, x.Length);
            if (!double.IsNaN(e3.Tone())) return "тон у рівному шумі: " + e3.Tone();
            var s = sine(2500, 0.004, 192000);
            for (int i = 0; i < s.Length; i++) s[i] += x[i];
            var e4 = new Ear(48000);
            e4.Feed(s, s.Length);
            if (!(Math.Abs(e4.Tone() - 2500) < 15)) return "писк у шумі: " + e4.Tone();
            bool clean;
            double st = Steady(Enumerable.Range(0, 100).Select(i => i % 10 == 0 ? 60.0 : 35.0).ToList(), out clean);
            if (st != 35 || !clean) return "випадкові звуки: " + st;
            return null;
        }
    }

    // Мікрофон через WASAPI. Просимо «сирий» звук: інакше шумозаглушення Windows прибрало б саме той рівний шум, який ми міряємо.
    class MicStream
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ClientProps { public uint Size; public int Offload; public int Category; public int Options; }

        [ComImport, Guid("726778CD-F60A-4EDA-82DE-E47610CD78AA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioClient2
        {
            [PreserveSig] int Initialize(int share, uint flags, long duration, long period, IntPtr format, IntPtr session);
            [PreserveSig] int GetBufferSize(out uint frames);
            [PreserveSig] int GetStreamLatency(out long latency);
            [PreserveSig] int GetCurrentPadding(out uint padding);
            [PreserveSig] int IsFormatSupported(int share, IntPtr format, IntPtr closest);
            [PreserveSig] int GetMixFormat(out IntPtr format);
            [PreserveSig] int GetDevicePeriod(out long def, out long min);
            [PreserveSig] int Start();
            [PreserveSig] int Stop();
            [PreserveSig] int Reset();
            [PreserveSig] int SetEventHandle(IntPtr handle);
            [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            [PreserveSig] int IsOffloadCapable(int category, out int capable);
            [PreserveSig] int SetClientProperties(ref ClientProps props);
        }

        [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioCaptureClient
        {
            [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, IntPtr devicePos, IntPtr qpc);
            [PreserveSig] int ReleaseBuffer(uint frames);
            [PreserveSig] int GetNextPacketSize(out uint frames);
        }

        public const int NoDevice = unchecked((int)0x80070490), Denied = unchecked((int)0x80070005);
        public Action<Ear.Frame, double> OnFrame;      // кадр і тон (NaN — немає)
        public Action<int> OnFail;                     // код помилки Windows
        public volatile bool Raw;                      // чи вдалося отримати звук без обробки
        volatile bool run;

        public void Start()
        {
            run = true;
            var t = new Thread(Loop) { IsBackground = true, Name = "mic", Priority = ThreadPriority.AboveNormal };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
        }
        public void Stop() { run = false; }

        void Loop()
        {
            IAudioClient2 c = null;
            object dev = null, cap = null;
            int hr = 0;
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                IMMDevice d;
                hr = en.GetDefaultAudioEndpoint(1, 0, out d);
                Marshal.ReleaseComObject(en);
                if (hr < 0) return;
                dev = d;
                IntPtr fmt = IntPtr.Zero;
                int ch = 0, bits = 0, rate = 0;
                bool isFloat = false;
                foreach (bool raw in new[] { true, false })
                {
                    var iid = typeof(IAudioClient2).GUID;
                    object o;
                    hr = d.Activate(ref iid, 23, IntPtr.Zero, out o);
                    if (hr < 0) return;
                    c = (IAudioClient2)o;
                    if (raw)
                    {
                        var pr = new ClientProps { Size = 16, Options = 1 };
                        if (c.SetClientProperties(ref pr) < 0) { Marshal.ReleaseComObject(c); c = null; continue; }
                    }
                    hr = c.GetMixFormat(out fmt);
                    if (hr >= 0)
                    {
                        int tag = (ushort)Marshal.ReadInt16(fmt, 0);
                        ch = Marshal.ReadInt16(fmt, 2); rate = Marshal.ReadInt32(fmt, 4); bits = Marshal.ReadInt16(fmt, 14);
                        if (tag == 0xFFFE) tag = Marshal.ReadInt32(fmt, 24);   // WAVEFORMATEXTENSIBLE: перші байти SubFormat
                        isFloat = tag == 3;
                        hr = c.Initialize(0, 0, 5000000, 0, fmt, IntPtr.Zero);   // спільний режим, буфер 0,5 с
                        Marshal.FreeCoTaskMem(fmt);
                    }
                    if (hr >= 0) { Raw = raw; break; }
                    Marshal.ReleaseComObject(c); c = null;
                }
                if (c == null) return;
                var cid = typeof(IAudioCaptureClient).GUID;
                hr = c.GetService(ref cid, out cap);
                if (hr < 0) return;
                var cc = (IAudioCaptureClient)cap;
                hr = c.Start();
                if (hr < 0) return;
                var ear = new Ear(rate);
                int size = bits / 8 * ch;
                while (run)
                {
                    Thread.Sleep(15);
                    uint next;
                    while (run && (hr = cc.GetNextPacketSize(out next)) >= 0 && next > 0)
                    {
                        IntPtr data; uint frames, flags;
                        hr = cc.GetBuffer(out data, out frames, out flags, IntPtr.Zero, IntPtr.Zero);
                        if (hr < 0) return;
                        var x = new float[frames];
                        if ((flags & 2) == 0)   // 2 — тиша
                        {
                            var raw = new byte[frames * size];
                            Marshal.Copy(data, raw, 0, raw.Length);
                            for (int i = 0; i < frames; i++)
                            {
                                double sum = 0;
                                for (int k = 0; k < ch; k++) sum += Sample(raw, i * size + k * bits / 8, bits, isFloat);
                                x[i] = (float)(sum / ch);
                            }
                        }
                        cc.ReleaseBuffer(frames);
                        foreach (var f in ear.Feed(x, x.Length)) if (run && OnFrame != null) OnFrame(f, ear.Tone());
                    }
                    if (hr < 0) return;                 // мікрофон від'єднали
                }
                c.Stop();
                hr = 0;
            }
            catch (Exception ex) { hr = ex.HResultOr(-1); }
            finally
            {
                if (cap != null) Marshal.ReleaseComObject(cap);
                if (c != null) Marshal.ReleaseComObject(c);
                if (dev != null) Marshal.ReleaseComObject(dev);
                if (run && hr < 0 && OnFail != null) OnFail(hr);
                run = false;
            }
        }

        static double Sample(byte[] b, int i, int bits, bool isFloat)
        {
            if (isFloat) return bits == 32 ? BitConverter.ToSingle(b, i) : BitConverter.ToDouble(b, i);
            if (bits == 16) return BitConverter.ToInt16(b, i) / 32768.0;
            if (bits == 24) return ((b[i] << 8 | b[i + 1] << 16 | b[i + 2] << 24) >> 8) / 8388608.0;
            return BitConverter.ToInt32(b, i) / 2147483648.0;
        }

        // Ключ /noisetest: перевірити розрахунок і, якщо є мікрофон, послухати кілька секунд. Пише результат у файл.
        public static string SelfTest(int seconds)
        {
            string bad = Ear.Test() ?? CalmSynth.Test(null) ?? SilenceScore.Test() ?? CmdSearch.Test() ?? HeatStep.Test() ?? WinLang.Test() ?? NetNames.Test();
            if (bad != null) return "ПОМИЛКА " + bad;
            var inv = CultureInfo.InvariantCulture;
            var lv = new List<double>();
            double tone = double.NaN;
            int fail = 0;
            var m = new MicStream();
            m.OnFrame = (f, t) => { lock (lv) lv.Add(f.Db); tone = t; };
            m.OnFail = h => fail = h;
            m.Start();
            for (int i = 0; i < seconds * 10 && fail == 0; i++) Thread.Sleep(100);
            m.Stop();
            Thread.Sleep(200);
            bool clean;
            lock (lv) return "розрахунок ok; мікрофон: " + (fail != 0 ? "код 0x" + fail.ToString("X8") : "кадрів " + lv.Count + ", рівень " + Ear.Steady(lv, out clean).ToString("0.0", inv) + ", тон " + tone.ToString("0", inv) + ", сирий " + m.Raw);
        }
    }

    static class ExHelp
    {
        public static int HResultOr(this Exception ex, int def) { int h = Marshal.GetHRForException(ex); return h < 0 ? h : def; }
    }

    // Результат порівняння режимів (зберігається в налаштуваннях, дБ без поправки).
    class NoiseResult
    {
        public DateTime Time; public double Idle, Normal, Quiet; public bool Clean;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static List<NoiseResult> Load()
        {
            var l = new List<NoiseResult>();
            foreach (string s in Settings.Get("NoiseTests", "").Split('|'))
            {
                var p = s.Split(';');
                long t; double a, b, c;
                if (p.Length == 5 && long.TryParse(p[0], out t) && double.TryParse(p[1], NumberStyles.Float, Inv, out a) && double.TryParse(p[2], NumberStyles.Float, Inv, out b) && double.TryParse(p[3], NumberStyles.Float, Inv, out c)
                    && t > 0 && t < DateTime.MaxValue.Ticks)
                    l.Add(new NoiseResult { Time = new DateTime(t), Idle = a, Normal = b, Quiet = c, Clean = p[4] == "1" });
            }
            return l;
        }
        public static void Save(List<NoiseResult> l)
        {
            Settings.Set("NoiseTests", string.Join("|", l.Skip(Math.Max(0, l.Count - 30)).Select(r => string.Format(Inv, "{0};{1:0.0};{2:0.0};{3:0.0};{4}", r.Time.Ticks, r.Idle, r.Normal, r.Quiet, r.Clean ? 1 : 0))));
        }
        public void Verdict(out string title, out string sub)
        {
            double d = Normal - Quiet;
            if (Normal - Idle < 2 && Quiet - Idle < 2) { title = "ПК не чути навіть під навантаженням."; sub = "Обидва режими не голосніші за саму кімнату."; }
            else if (d >= 1.5) { title = "«Тихий» тихіший на " + Math.Round(d) + " дБ."; sub = "На слух це приблизно " + Math.Pow(2, d / 10).ToString("0.0", new CultureInfo("uk-UA")) + " раза тихіше."; }
            else if (d <= -1.5) { title = "«Тихий» цього разу не тихіший."; sub = "Найімовірніше, завадив звук у кімнаті або вентилятори ще не сповільнилися. Повтори порівняння."; }
            else { title = "Різниці майже не чутно."; sub = "Під цим навантаженням вентилятори шумлять однаково в обох режимах."; }
        }
    }

    // Велике число гучності й спектр: від низьких звуків зліва до високих справа.
    class NoiseLive : UiControl
    {
        public bool On;
        public double Db = double.NaN;
        public readonly double[] Bands = new double[Ear.BandCount];
        static Font big;

        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
        {
            var g = Prep(e);
            if (big == null) big = new Font("Segoe UI Semibold", 38f);
            string t = On ? double.IsNaN(Db) ? "…" : Math.Round(Db).ToString() : "—";
            var c = On && !double.IsNaN(Db) ? Ear.Tint(Db) : Ui.Ink3;
            int w = System.Windows.Forms.TextRenderer.MeasureText(g, t, big, Size.Empty, System.Windows.Forms.TextFormatFlags.NoPadding).Width;
            Ui.Text(g, t, big, new Rectangle(Ui.S(8), 0, w + Ui.S(6), Ui.S(72)), c, Ui.Left);
            Ui.Text(g, "дБ", Ui.Brand, new Rectangle(Ui.S(14) + w, Ui.S(28), Ui.S(40), Ui.S(30)), Ui.Ink2, Ui.Left);
            int x0 = Ui.S(170), x1 = Width - Ui.S(10), bottom = Height - Ui.S(24), n = Bands.Length;
            float step = (x1 - x0) / (float)n, bw = Math.Max(2, step - Ui.S(4));
            for (int i = 0; i < n; i++)
            {
                float h = Math.Max(Ui.S(5), (float)((bottom - Ui.S(8)) * (On ? Bands[i] : 0.05)));
                var r = new RectangleF(x0 + i * step, bottom - h, bw, h);
                if (!On) { Ui.FillRound(g, r, bw / 2, Ui.Fill); continue; }
                double q = i / (double)(n - 1);
                var col = Color.FromArgb((int)(26 + 115 * q), (int)(133 - 51 * q), (int)(255 - 10 * q));
                using (var p = Ui.Round(r, bw / 2))
                using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), col, Color.FromArgb(140, col), 90f))
                    g.FillPath(b, p);
            }
            var cap = new Rectangle(x0, bottom + Ui.S(4), x1 - x0, Ui.S(18));
            Ui.Text(g, "низькі звуки", Ui.Caps, cap, Ui.Ink3, Ui.Left);
            Ui.Text(g, "високі звуки", Ui.Caps, cap, Ui.Ink3, Ui.Right);
        }
    }

    // Гучність за останні дві хвилини.
    class NoiseChart : UiControl
    {
        public readonly List<KeyValuePair<DateTime, double>> Data = new List<KeyValuePair<DateTime, double>>();
        public bool On;

        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
        {
            var g = Prep(e);
            var plot = new Rectangle(Ui.S(40), Ui.S(14), Width - Ui.S(56), Height - Ui.S(38));
            if (Data.Count < 2)
            {
                System.Windows.Forms.TextRenderer.DrawText(g, "Натисни «Слухати», і тут з'явиться лінія гучності. Увімкни «Тихий» режим або закрий важку програму й дивись, як вона опускається.",
                    Ui.Small, new Rectangle(Ui.S(40), 0, Width - Ui.S(80), Height), Ui.Ink2, System.Windows.Forms.TextFormatFlags.HorizontalCenter | System.Windows.Forms.TextFormatFlags.VerticalCenter | System.Windows.Forms.TextFormatFlags.WordBreak);
                return;
            }
            double lo = Math.Max(0, Math.Floor((Data.Min(p => p.Value) - 3) / 10) * 10), hi = Math.Max(lo + 30, Math.Ceiling((Data.Max(p => p.Value) + 3) / 10) * 10);
            using (var pen = new Pen(Ui.Separator, Math.Max(1f, Ui.Scale)))
                for (double v = lo; v <= hi + 0.1; v += 10)
                {
                    int y = (int)(plot.Bottom - (v - lo) / (hi - lo) * plot.Height);
                    g.DrawLine(pen, plot.Left, y, plot.Right, y);
                    Ui.Text(g, v.ToString("0"), Ui.Caps, new Rectangle(0, y - Ui.S(9), Ui.S(32), Ui.S(18)), Ui.Ink3, Ui.Right);
                }
            var axis = new Rectangle(plot.Left, plot.Bottom + Ui.S(4), plot.Width, Ui.S(18));
            Ui.Text(g, "2 хв тому", Ui.Caps, axis, Ui.Ink3, Ui.Left);
            Ui.Text(g, "1 хв", Ui.Caps, axis, Ui.Ink3, Ui.Center);
            Ui.Text(g, "зараз", Ui.Caps, axis, Ui.Ink3, Ui.Right);
            var now = On ? DateTime.UtcNow : Data[Data.Count - 1].Key;
            var pts = Data.Select(p => new PointF(plot.Left + (float)Math.Max(0, 1 - (now - p.Key).TotalSeconds / 120) * plot.Width, plot.Bottom - (float)((p.Value - lo) / (hi - lo)) * plot.Height)).ToArray();
            var poly = pts.Concat(new[] { new PointF(pts[pts.Length - 1].X, plot.Bottom), new PointF(pts[0].X, plot.Bottom) }).ToArray();
            using (var b = new SolidBrush(Color.FromArgb(Ui.Dark ? 40 : 28, Ui.Blue))) g.FillPolygon(b, poly);
            using (var pen = new Pen(Ui.Blue, Math.Max(1.5f, 2 * Ui.Scale))) { pen.LineJoin = LineJoin.Round; g.DrawLines(pen, pts); }
            var last = pts[pts.Length - 1];
            using (var b = new SolidBrush(Ui.Blue)) g.FillEllipse(b, last.X - Ui.S(4), last.Y - Ui.S(4), Ui.S(8), Ui.S(8));
        }
    }

    // Порівняння: висновок і три смужки.
    class NoiseBars : UiControl
    {
        public NoiseResult R;
        public double Cal;
        public string Step, Past = "";      // Step — хід заміру
        public double Progress;

        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
        {
            var g = Prep(e);
            var wrap = System.Windows.Forms.TextFormatFlags.WordBreak | System.Windows.Forms.TextFormatFlags.NoPrefix | System.Windows.Forms.TextFormatFlags.NoPadding;
            int w = Width;
            if (Step != null)
            {
                System.Windows.Forms.TextRenderer.DrawText(g, Step, Ui.Section, new Rectangle(0, Ui.S(4), w, Ui.S(48)), Ui.Ink, wrap);
                Line(g, Ui.S(62), Progress, Ui.Blue);
                System.Windows.Forms.TextRenderer.DrawText(g, "Не розмовляй і не вмикай музики, поки програма слухає. Режим потім повернеться сам.", Ui.Small, new Rectangle(0, Ui.S(80), w, Ui.S(40)), Ui.Ink2, wrap);
                return;
            }
            if (R == null)
            {
                System.Windows.Forms.TextRenderer.DrawText(g, "Програма дві хвилини вантажить процесор, перемикає «Звичайний» і «Тихий» та слухає, наскільки гучні вентилятори. Режим потім повернеться сам.\n\nПоклади телефон, вимкни музику й дай комп'ютеру пошуміти.",
                    Ui.Body, new Rectangle(0, Ui.S(4), w, Height), Ui.Ink2, wrap);
                return;
            }
            string t, s;
            R.Verdict(out t, out s);
            Ui.Text(g, t, Ui.Section, new Rectangle(0, 0, w, Ui.S(26)), Ui.Ink, Ui.Left);
            System.Windows.Forms.TextRenderer.DrawText(g, s, Ui.Small, new Rectangle(0, Ui.S(26), w, Ui.S(34)), Ui.Ink2, wrap);
            double top = Math.Max(R.Idle, Math.Max(R.Normal, R.Quiet)) + Cal;
            var rows = new[] { new { N = "Кімната без навантаження", V = R.Idle, C = Ui.Ink3 }, new { N = "«Звичайний»", V = R.Normal, C = Ui.Orange }, new { N = "«Тихий»", V = R.Quiet, C = Ui.Green } };
            int y = Ui.S(64);
            foreach (var r in rows)
            {
                Ui.Text(g, r.N, Ui.Body, new Rectangle(0, y, w, Ui.S(20)), Ui.Ink, Ui.Left);
                Ui.Text(g, Math.Round(r.V + Cal) + " дБ", Ui.BodySemi, new Rectangle(0, y, w - Ui.S(2), Ui.S(20)), Ui.Ink, Ui.Right);
                Line(g, y + Ui.S(23), Math.Max(0.03, (r.V + Cal - 15) / Math.Max(10, top - 15)), r.C);
                y += Ui.S(40);
            }
            Ui.Text(g, R.Clean ? Past : "Було чути сторонні звуки, числа можуть бути неточними.", Ui.Small, new Rectangle(0, y, w, Ui.S(20)), R.Clean ? Ui.Ink2 : Ui.Orange, Ui.Left);
        }

        void Line(Graphics g, int y, double part, Color c)
        {
            float h = Ui.S(7);
            Ui.FillRound(g, new RectangleF(0, y, Width - 1, h), h / 2, Ui.Fill);
            Ui.FillRound(g, new RectangleF(0, y, Math.Max(h, (float)((Width - 1) * Math.Min(1, part))), h), h / 2, c);
        }
    }
}
