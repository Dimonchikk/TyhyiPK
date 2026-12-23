// Тихий ПК — сторінка «Тиша → Шумомір». Вимірювання — в Noise.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace TyhyiPK
{
    partial class MainForm
    {
        const int SubNoise = 1;            // підрозділ «Тиші»
        const double NoiseCal0 = 95;       // звичайний мікрофон ноутбука: 0 дБ цифрових ≈ 95 дБ звуку
        Page noiseSec, noiseView;
        HeroCard heroNoise;
        NoiseLive noLive;
        NoiseChart noChart;
        NoiseBars noBars;
        StatTile noMin, noMax, noWhat, noFan;
        PillBtn btnListen, btnCompare, btnMicSet;
        System.Windows.Forms.Label lblCal;
        MicStream mic;
        readonly List<double> noLevels = new List<double>();   // для порівняння режимів
        double noShown = -140, noCal = NoiseCal0;
        int noSilent;
        DateTime noLast, noBegan;
        volatile bool noTest, noCancel;
        volatile string noBefore;          // режим, який треба повернути після порівняння

        void BuildNoise()
        {
            var p = noiseSec = Section(1086);
            double c;
            if (double.TryParse(Settings.Get("NoiseCal", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out c) && c >= 60 && c <= 130) noCal = c;

            p.SetCaption("now", Ui.R(40, 0, 520, 18), "Зараз");
            p.Cards.Add(Ui.R(24, 20, 552, 240));
            noLive = new NoiseLive { Bounds = Ui.R(32, 32, 536, 132) };
            btnListen = SecBtn(p, "Слухати", Ui.R(40, 110, 130, 36), (s, e) => { if (mic == null) StartMic(); else StopMic(); }, true);
            p.Controls.Add(noLive);
            btnListen.BringToFront();
            btnListen.OnBg = false;
            p.Lines.Add(Ui.R(40, 170, 520, 0));
            noMin = Tile(p, 0, 174, 80, "Найтихіше");
            noMax = Tile(p, 1, 174, 80, "Найгучніше");
            noWhat = Tile(p, 2, 174, 80, "Що чути");
            noFan = Tile(p, 3, 174, 80, "Кулер");

            p.SetCaption("line", Ui.R(40, 272, 520, 18), "Гучність|останні дві хвилини");
            p.Cards.Add(Ui.R(24, 292, 552, 184));
            noChart = new NoiseChart { Bounds = Ui.R(32, 296, 536, 176) };
            p.Controls.Add(noChart);

            p.SetCaption("cmp", Ui.R(40, 488, 520, 18), "Режими на слух");
            p.Cards.Add(Ui.R(24, 508, 552, 264));
            noBars = new NoiseBars { Bounds = Ui.R(40, 520, 520, 206) };
            p.Controls.Add(noBars);
            btnCompare = SecBtn(p, "Порівняти режими", Ui.R(40, 728, 200, 34), (s, e) => { if (noTest) noCancel = true; else StartCompare(); }, true);
            btnCompare.OnBg = false;

            p.SetCaption("about", Ui.R(40, 784, 520, 18), "Точність і приватність");
            p.Cards.Add(Ui.R(24, 804, 552, 264));
            Ui.MakeLabel(p, "Різницю між режимами шумомір показує точно, а самі децибели приблизно: кожен мікрофон чує трохи по-своєму. Маєш справжній шумомір? Підправ число, щоб збігалося.",
                Ui.R(40, 816, 520, 62), Ui.Body, Ui.CInk2, Ui.CCard);
            var a = SecBtn(p, "−1 дБ", Ui.R(40, 884, 80, 32), (s, e) => Calibrate(-1), false);
            var b = SecBtn(p, "+1 дБ", Ui.R(128, 884, 80, 32), (s, e) => Calibrate(1), false);
            a.OnBg = b.OnBg = false;
            lblCal = Ui.MakeLabel(p, "", Ui.R(220, 890, 300, 22), Ui.Body, Ui.CInk2, Ui.CCard);
            Ui.MakeLabel(p, "Мікрофон працює лише тоді, коли ти натиснув «Слухати» або порівнюєш режими, і вимикається, щойно відкриєш інший розділ. Звук одразу перетворюється на числа, нічого не записується й нікуди не надсилається.",
                Ui.R(40, 930, 520, 82), Ui.Body, Ui.CInk2, Ui.CCard);
            btnMicSet = SecBtn(p, "Налаштування мікрофона", Ui.R(40, 1022, 220, 34), (s, e) => { try { Process.Start("ms-settings:privacy-microphone"); } catch { } }, false);
            btnMicSet.OnBg = false;
            ShowNoiseIdle();
            ShowCompare();
        }

        void NoiseHero(string t, string s, Color c) { if (heroNoise != null) heroNoise.Set(t, s, "ear", c); }

        void ShowNoiseIdle()
        {
            NoiseHero("Послухай, як працює твій ПК.", "Мікрофон вимірює гучність. Звук не записується й нікуди не надсилається.", Ui.Blue);
            noLive.On = noChart.On = false;
            Array.Clear(noLive.Bands, 0, noLive.Bands.Length);
            noLive.Invalidate(); noChart.Invalidate();
            btnListen.Text = "Слухати";
            ShowNoiseTiles(double.NaN);
        }

        void ShowNoiseTiles(double tone)
        {
            var d = noChart.Data;
            noMin.Set(d.Count == 0 ? "—" : Math.Round(d.Min(p => p.Value)) + " дБ", null, "за дві хвилини", false);
            noMax.Set(d.Count == 0 ? "—" : Math.Round(d.Max(p => p.Value)) + " дБ", null, "за дві хвилини", false);
            if (mic == null) noWhat.Set("—", Ui.Ink3, "", false);
            else if (double.IsNaN(tone)) noWhat.Set("Шум", null, "рівний, без тону", false);
            else noWhat.Set(Math.Round(tone / 10) * 10 + " Гц", null, Ear.ToneWord(tone), false);
            double f = last.Fan;
            if (double.IsNaN(f)) noFan.Set("—", Ui.Ink3, "датчика не видно", false);
            else noFan.Set(f < 1 ? "стоїть" : Math.Round(f).ToString(), null, f < 1 ? "" : "об/хв", false);
        }

        void StartMic()
        {
            if (mic != null) return;
            var m = new MicStream();
            m.OnFrame = (f, t) => { lock (noLevels) noLevels.Add(f.Db); Ui_(() => { if (mic == m) ShowFrame(m, f, t); }); };
            m.OnFail = h => Ui_(() =>
            {
                if (mic != m) return;
                StopMic();
                NoiseHero("Не чую.", h == MicStream.NoDevice ? "Мікрофона не знайдено. Під'єднай його й спробуй ще раз."
                    : h == MicStream.Denied ? "Windows не дає програмам слухати мікрофон. Дозволь це в «Налаштуваннях мікрофона» внизу сторінки."
                    : "Мікрофон не відповідає. Можливо, його зайняла інша програма.", Ui.Orange);
            });
            mic = m;
            noShown = -140; noSilent = 0; noBegan = DateTime.UtcNow; noLast = DateTime.MinValue;
            lock (noLevels) noLevels.Clear();
            noChart.Data.Clear();
            noLive.On = noChart.On = true; noLive.Db = double.NaN;
            btnListen.Text = "Зупинити";
            NoiseHero("Слухаю…", "Зачекай секунду.", Ui.Blue);
            m.Start();
        }

        void StopMic()
        {
            noCancel = true;
            var m = mic;
            if (m == null) return;
            mic = null;
            m.Stop();
            ShowNoiseIdle();
        }

        void ShowFrame(MicStream m, Ear.Frame f, double tone)
        {
            noSilent = f.Db < -130 ? noSilent + 1 : 0;
            noShown = noShown < -139 ? f.Db : noShown + (f.Db - noShown) * 0.25;
            double db = noShown + noCal;
            noLive.Db = db;
            for (int i = 0; i < noLive.Bands.Length; i++)
            {
                double v = Math.Max(0, Math.Min(1, (f.Bands[i] + noCal - 5) / 50)), o = noLive.Bands[i];
                noLive.Bands[i] = o + (v - o) * (v > o ? 0.6 : 0.2);
            }
            noLive.Invalidate();
            var now = DateTime.UtcNow;
            if ((now - noLast).TotalSeconds < 0.5) return;
            noLast = now;
            noChart.Data.Add(new KeyValuePair<DateTime, double>(now, db));
            noChart.Data.RemoveAll(p => (now - p.Key).TotalSeconds > 120);
            noChart.Invalidate();
            ShowNoiseTiles(tone);
            if (noSilent >= 25) NoiseHero("Не чую.", "Мікрофон мовчить: схоже, його вимкнено кнопкою або в налаштуваннях звуку.", Ui.Orange);
            else NoiseHero(Ear.Word(db) + ".", "Приблизно " + Math.Round(db) + " дБ, " + Ear.Like(db) + "." + (m.Raw ? "" : " Windows обробляє звук мікрофона, тому рівний шум може здаватися тихішим."), Ear.Tint(db));
            if (!noTest && (now - noBegan).TotalMinutes > 15) StopMic();      // забуту сторінку мікрофон не слухає
        }

        void Calibrate(double d)
        {
            noCal = Math.Max(60, Math.Min(130, noCal + d));
            Settings.Set("NoiseCal", noCal.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < noChart.Data.Count; i++) noChart.Data[i] = new KeyValuePair<DateTime, double>(noChart.Data[i].Key, noChart.Data[i].Value + d);
            noChart.Invalidate();
            ShowCompare();
        }

        // ── Режими на слух ──
        void ShowCompare()
        {
            var l = NoiseResult.Load();
            var uk = new CultureInfo("uk-UA");
            noBars.R = l.LastOrDefault();
            noBars.Cal = noCal;
            noBars.Past = l.Count == 0 ? "" : l.Count == 1 ? "Заміряно " + l[0].Time.ToString("d MMMM, HH:mm", uk) + "."
                : "Різниця раніше: " + string.Join(", ", l.Take(l.Count - 1).Reverse().Take(3).Select(r => r.Time.ToString("d MMM", uk) + " " + Math.Round(r.Normal - r.Quiet) + " дБ")) + ".";
            noBars.Invalidate();
            btnCompare.Text = noTest ? "Зупинити" : l.Count == 0 ? "Порівняти режими" : "Порівняти ще раз";
            lblCal.Text = noCal == NoiseCal0 ? "без поправки" : "поправка " + (noCal > NoiseCal0 ? "+" : "−") + Math.Abs(noCal - NoiseCal0) + " дБ";
        }

        void StartCompare()
        {
            if (noTest) return;
            if (perfTest) { NoiseHero("Зачекай трохи.", "Зараз триває «Тест режимів».", Ui.Orange); return; }
            if (!cpu.Available) { NoiseHero("Порівняти не вийде.", "Режими процесора зараз недоступні.", Ui.Orange); return; }
            if (player.Playing) StopSounds();      // тихі звуки завадили б слухати
            StartMic();
            noTest = perfTest = true;      // автоматика й самооновлення чекають
            noCancel = false;
            btnTest.Enabled = false;
            btnListen.Enabled = false;
            string before = noBefore = cpu.Current;
            ShowCompare();
            var th = new Thread(() => CompareRun(before)) { IsBackground = true };
            th.Start();
        }

        void CompareRun(string before)
        {
            const double Total = 122;
            double gone = 0;
            string abort = null;
            Action<int, string> wait = (sec, text) =>
            {
                for (int i = 0; i < sec && !noCancel && !stop && abort == null; i++)
                {
                    string t = text + " · ще " + (int)(Total - gone) + " с";
                    double part = gone / Total;
                    Ui_(() => { noBars.Step = t; noBars.Progress = part; noBars.Invalidate(); });
                    Thread.Sleep(1000);
                    gone++;
                    var s = last;
                    if (!double.IsNaN(s.CpuTemp) && !s.CpuTempFromBoard && s.CpuTemp >= 97) abort = "Процесор нагрівся до " + Math.Round(s.CpuTemp) + "°, тому порівняння зупинено.";
                }
            };
            var clean = new bool[3];
            Func<int, string, double> listen = (i, text) =>
            {
                lock (noLevels) noLevels.Clear();
                wait(12, text);
                lock (noLevels) return Ear.Steady(noLevels, out clean[i]);
            };
            Func<string, bool> mode = m =>
            {
                bool ok = false;
                Invoke(new System.Windows.Forms.MethodInvoker(() => { ok = Power.Apply(m); if (ok) { cpu.Current = m; RefreshRow(cpu); } }));
                if (!ok && abort == null) abort = "Не вдалося перемкнути режим: потрібні права адміністратора.";
                return ok;
            };
            double idle = double.NaN, nor = double.NaN, qui = double.NaN;
            var burn = new CpuBurner();
            try
            {
                idle = listen(0, "Слухаю кімнату, помовч трохи");
                if (!noCancel && abort == null)
                {
                    burn.Start();
                    if (mode("normal")) { wait(37, "«Звичайний»: вентилятори розкручуються"); nor = listen(1, "«Звичайний»: слухаю, помовч трохи"); }
                    if (!noCancel && abort == null && mode("quiet")) { wait(49, "«Тихий»: чекаю, доки вентилятори сповільняться"); qui = listen(2, "«Тихий»: слухаю, помовч трохи"); }
                }
            }
            catch (Exception ex) { abort = ex.Message; }
            burn.Stop();
            Ui_(() =>
            {
                bool cancelled = noCancel;
                if (noBefore != null && Power.Apply(before)) cpu.Current = before;
                noBefore = null;
                RefreshRow(cpu);
                noTest = perfTest = false;
                btnTest.Enabled = btnListen.Enabled = true;
                noBars.Step = null;
                bool ok = abort == null && !cancelled && !double.IsNaN(idle) && !double.IsNaN(nor) && !double.IsNaN(qui) && nor > -130;
                if (ok)
                {
                    var l = NoiseResult.Load();
                    l.Add(new NoiseResult { Time = DateTime.Now, Idle = idle, Normal = nor, Quiet = qui, Clean = clean.All(b => b) });
                    NoiseResult.Save(l);
                }
                bool had = mic != null;
                StopMic();
                ShowCompare();
                if (abort != null) NoiseHero("Порівняння зупинено.", abort, Ui.Orange);
                else if (!ok && !cancelled && had) NoiseHero("Порівняти не вийшло.", "Мікрофон не передав звуку.", Ui.Orange);
                EvaluateAuto();
            });
        }

        // Програму закривають посеред порівняння — повернути режим.
        void NoiseExit()
        {
            noCancel = true;
            if (mic != null) mic.Stop();
            string b = noBefore;
            noBefore = null;
            if (b != null) try { Power.Apply(b); } catch { }
        }
    }
}
