// Тихий ПК — «Тихі звуки»: дощ, море, вітер, вогнище, ніч і рівний шум, що ховають гул вентиляторів.
// Записів немає: кожен звук рахується на льоту з випадкових чисел, тому ніколи не повторюється.
// Той самий розрахунок — у mac/Sources/Calm.swift.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace TyhyiPK
{
    class CalmSynth
    {
        public const int Rate = 48000, Count = 6;
        public static readonly string[] Names = { "Рівний шум", "Дощ", "Море", "Вітер", "Вогнище", "Ніч" };
        public static readonly string[] Keys = { "hum", "rain", "sea", "wind", "fire", "night" };
        public readonly double[] Target = new double[Count];      // гучність 0…1
        public double Master = 0.6;
        public volatile bool Fade;                                // плавно стишитися до нуля
        static readonly double[] Gain = { 0.85, 0.42, 0.45, 1.9, 1.0, 0.95 };     // щоб усі звуки були на слух однаково гучні
        readonly double[] level = new double[Count];
        double master, time;
        uint seed;
        readonly Side[] side = { new Side(), new Side() };

        class Drop { public double Ph, Step, Amp, Decay; }
        class Side
        {
            public double Brown, P0, P1, P2, RainLp, SeaLp, SeaB, WindLo, WindBand, FireB, FireHp, Spark, SparkDecay, SparkLp, NightB;
            public readonly Drop[] Drops = Enumerable.Range(0, 14).Select(i => new Drop()).ToArray();
        }

        public CalmSynth(uint seed) { this.seed = seed == 0 ? 1 : seed; }

        double Rnd() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed / 4294967296.0; }

        public bool Silent { get { return master < 1e-4 || level.All(l => l < 1e-4); } }

        // Заповнити buf парами «лівий, правий» (−1…1).
        public void Render(float[] buf, int frames)
        {
            const double dt = 1.0 / Rate;
            for (int i = 0; i < frames; i++)
            {
                time += dt;
                for (int k = 0; k < Count; k++) level[k] += ((Fade ? 0 : Target[k]) - level[k]) * 0.00006;     // плавно, десь за третину секунди
                master += (Master * Master - master) * 0.0002;
                for (int c = 0; c < 2; c++)
                {
                    var s = side[c];
                    double w = Rnd() * 2 - 1, v = 0;
                    if (level[0] > 1e-4)
                    {
                        s.Brown = (s.Brown + 0.02 * w) / 1.004;
                        v += Gain[0] * level[0] * s.Brown * 1.05;
                    }
                    if (level[1] > 1e-4)
                    {
                        s.P0 = 0.99765 * s.P0 + w * 0.0990460; s.P1 = 0.96300 * s.P1 + w * 0.2965164; s.P2 = 0.57000 * s.P2 + w * 1.0526913;
                        double pink = s.P0 + s.P1 + s.P2 + w * 0.1848;
                        s.RainLp += (pink - s.RainLp) * 0.045;
                        double x = (pink - s.RainLp) * 0.075;
                        if (Rnd() < 26 * dt)
                            foreach (var d in s.Drops)
                                if (d.Amp < 1e-4) { double q = Rnd(); d.Amp = 0.03 + 0.16 * q * q * q; d.Step = 2 * Math.PI * (1400 + 3600 * Rnd()) * dt; d.Ph = 0; d.Decay = Math.Exp(-dt / (0.003 + 0.007 * Rnd())); break; }
                        foreach (var d in s.Drops) if (d.Amp >= 1e-4) { x += d.Amp * Math.Sin(d.Ph); d.Ph += d.Step; d.Amp *= d.Decay; }
                        v += Gain[1] * level[1] * x;
                    }
                    if (level[2] > 1e-4)
                    {
                        double a = Wave(time / 9.7 + c * 0.06), b = Wave(time / 14.3 + 0.4 - c * 0.05), e = Math.Max(a, b * 0.8);
                        s.SeaLp += (w - s.SeaLp) * (0.03 + 0.30 * e);
                        s.SeaB = (s.SeaB + 0.02 * w) / 1.006;
                        v += Gain[2] * level[2] * (s.SeaLp * (0.035 + 0.42 * e) + s.SeaB * 0.35);
                    }
                    if (level[3] > 1e-4)
                    {
                        double g = 0.5 + 0.28 * Math.Sin(time * 0.37 + c * 0.5) + 0.22 * Math.Sin(time * 0.83 + 1.7);
                        double f = 2 * Math.Sin(Math.PI * (240 + 420 * g) * dt);
                        s.WindLo += f * s.WindBand;
                        s.WindBand += f * (w * 0.30 - s.WindLo - 0.22 * s.WindBand);
                        v += Gain[3] * level[3] * s.WindBand * (0.12 + 0.55 * g * g) * 0.62;
                    }
                    if (level[4] > 1e-4)
                    {
                        s.FireB = (s.FireB + 0.02 * w) / 1.01;
                        s.FireHp += (w - s.FireHp) * 0.25;
                        if (Rnd() < 7 * dt) { double q = Rnd(); s.Spark = 0.12 + 0.75 * q * q * q; s.SparkDecay = Math.Exp(-dt / (0.0012 + 0.006 * Rnd())); }
                        s.SparkLp += (w * s.Spark - s.SparkLp) * 0.45;
                        s.Spark *= s.SparkDecay;
                        v += Gain[4] * level[4] * (s.FireB * (0.85 + 0.15 * Math.Sin(time * 2.1 + c)) * 0.9 + (w - s.FireHp) * 0.006 + s.SparkLp * 0.8);
                    }
                    if (level[5] > 1e-4)
                    {
                        s.NightB = (s.NightB + 0.02 * w) / 1.01;
                        v += Gain[5] * level[5] * (s.NightB * 0.22 + Cricket(4150, 0.92, 0.0, c == 0 ? 0.11 : 0.05) + Cricket(4620, 1.31, 0.4, c == 0 ? 0.035 : 0.085));
                    }
                    buf[i * 2 + c] = (float)Math.Tanh(v * master * 1.6);
                }
            }
        }

        // Хвиля: повільно накочується, швидше відходить.
        static double Wave(double t)
        {
            t -= Math.Floor(t);
            double u = t < 0.62 ? t / 0.62 : (1 - t) / 0.38, s = u * u * (3 - 2 * u);
            return s * s;
        }

        // Цвіркун: чотири коротких «цвірк» поспіль, далі пауза.
        double Cricket(double f, double period, double shift, double amp)
        {
            double t = (time + shift) % period, n = Math.Floor(t / 0.045);
            if (n > 3) return 0;
            double u = (t - n * 0.045) / 0.030;
            return u >= 1 ? 0 : amp * Math.Sin(Math.PI * u) * Math.Sin(2 * Math.PI * f * time);
        }

        // Кожен звук: не хрипить, не мовчить і приблизно однаково гучний. null — усе гаразд.
        public static string Test(Action<string> log)
        {
            for (int k = 0; k < Count; k++)
            {
                var s = new CalmSynth(12345) { Master = 1 };
                s.Target[k] = 1;
                var b = new float[Rate * 2];
                double sum = 0, peak = 0;
                for (int sec = 0; sec < 32; sec++)
                {
                    s.Render(b, Rate);
                    if (sec < 2) continue;
                    foreach (float x in b) { if (float.IsNaN(x)) return Names[k] + ": NaN"; sum += x * x; peak = Math.Max(peak, Math.Abs(x)); }
                }
                double rms = Math.Sqrt(sum / (30.0 * Rate * 2));
                if (log != null) log(Names[k] + " rms " + rms.ToString("0.000") + " peak " + peak.ToString("0.00"));
                if (rms < 0.03 || rms > 0.2 || peak > 0.99) return Names[k] + ": rms " + rms + ", peak " + peak;
                s.Fade = true;
                for (int i = 0; i < 4; i++) s.Render(b, Rate);
                if (!s.Silent) return Names[k] + ": не стихає";
            }
            return null;
        }
    }

    // Програвач: чотири буфери по 0,1 с через стандартний звуковий вихід Windows.
    class CalmPlayer
    {
        [StructLayout(LayoutKind.Sequential)]
        struct WaveFormat { public short Tag, Channels; public int Rate, Bytes; public short Align, Bits, Extra; }
        [StructLayout(LayoutKind.Sequential)]
        struct WaveHdr { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int dev, ref WaveFormat f, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

        public readonly CalmSynth Synth = new CalmSynth((uint)Environment.TickCount | 1);
        public Action Failed;
        Thread th;
        volatile bool run;
        public bool Playing { get { return run; } }

        public void Play()
        {
            Synth.Fade = false;
            if (run) return;
            run = true;
            th = new Thread(Loop) { IsBackground = true, Name = "calm", Priority = ThreadPriority.AboveNormal };
            th.Start();
        }
        public void Stop() { Synth.Fade = true; }        // стихне й вимкнеться сам

        void Loop()
        {
            const int Frames = CalmSynth.Rate / 10, Bufs = 4;
            int size = Marshal.SizeOf(typeof(WaveHdr));
            IntPtr h;
            var f = new WaveFormat { Tag = 1, Channels = 2, Rate = CalmSynth.Rate, Bytes = CalmSynth.Rate * 4, Align = 4, Bits = 16 };
            bool ok = false;
            try { ok = waveOutOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0) == 0; } catch { h = IntPtr.Zero; }
            if (!ok) { run = false; if (Failed != null) Failed(); return; }
            var hdr = new IntPtr[Bufs];
            var data = new IntPtr[Bufs];
            var mix = new float[Frames * 2];
            var pcm = new short[Frames * 2];
            for (int i = 0; i < Bufs; i++)
            {
                data[i] = Marshal.AllocHGlobal(Frames * 4);
                hdr[i] = Marshal.AllocHGlobal(size);
                Marshal.StructureToPtr(new WaveHdr { Data = data[i], Length = Frames * 4 }, hdr[i], false);
                waveOutPrepareHeader(h, hdr[i], size);
            }
            int flagsAt = (int)Marshal.OffsetOf(typeof(WaveHdr), "Flags");
            bool lost = false;
            while (run)
            {
                bool any = false;
                for (int i = 0; i < Bufs; i++)
                {
                    if ((Marshal.ReadInt32(hdr[i], flagsAt) & 16) != 0) continue;       // ще грає
                    any = true;
                    Synth.Render(mix, Frames);
                    for (int k = 0; k < pcm.Length; k++) pcm[k] = (short)(mix[k] * 32000);
                    Marshal.Copy(pcm, 0, data[i], pcm.Length);
                    if (waveOutWrite(h, hdr[i], size) != 0) { lost = true; run = false; break; }
                }
                if (Synth.Fade && Synth.Silent) { Thread.Sleep(350); run = false; }
                if (!any) Thread.Sleep(20);
            }
            waveOutReset(h);
            for (int i = 0; i < Bufs; i++) { waveOutUnprepareHeader(h, hdr[i], size); Marshal.FreeHGlobal(hdr[i]); Marshal.FreeHGlobal(data[i]); }
            waveOutClose(h);
            if (lost && Failed != null) Failed();
        }
    }
}
