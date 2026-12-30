// Тихий ПК — сторінка «Ігри → Температура»: межа градусів для гри, вентилятори на 100% і нижча якість наступного разу.
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TyhyiPK
{
    partial class MainForm
    {
        const int SubHeat = 2;            // підрозділ «Ігор»
        static readonly int[] GuardCpuLimits = { 75, 80, 85, 90 }, GuardGpuLimits = { 70, 75, 80, 85 };
        Page guardSec, guardView;
        HeroCard heroGuard;
        Toggle tgGuard, tgGuardGfx;
        Segmented segGuardCpu, segGuardGpu, segGuardFan;
        StatTile guCpu, guGpu, guHold, guFan;
        Label lblGuardFan, lblGuardLast;
        PillBtn btnFanTest;

        // Налаштування, які читає потік датчиків.
        volatile bool guardOn;
        volatile int guardCpuMax = 85, guardGpuMax = 80, guardFan = 1;
        volatile string guardGame;        // назва запущеної гри або null
        long fanTestTill;                 // до якого часу (Ticks) крутити вентилятори для перевірки
        readonly HeatStep hsCpu = new HeatStep(6), hsGpu = new HeatStep(6);
        DateTime guardT = DateTime.MinValue;
        volatile bool guardFansNow;
        // Поточна гра: скільки тривала, скільки часу довелося притримувати, найвища температура.
        string gsName;
        double gsSec, gsHeld, gsHard, gsTop;

        void BuildHeatGuard()
        {
            var p = guardSec = Section(640);
            p.SetCaption("gu", Ui.R(40, 0, 520, 18), "Межа температури|діє лише тоді, коли запущено гру");
            p.Cards.Add(Ui.R(24, 20, 552, 166));
            RowLabel(p, "Не давати грі перегріти ПК", Ui.R(40, 26, 420, 26));
            Ui.MakeLabel(p, "Біля межі програма потроху притримує процесор і карту, а потім відпускає.", Ui.R(40, 51, 460, 22), Ui.Small, Ui.CInk2, Ui.CCard);
            tgGuard = NewToggle(p, 36);
            p.Lines.Add(Ui.R(40, 82, 520, 0));
            RowLabel(p, "Процесор, не гарячіше", Ui.R(40, 93, 200, 26));
            segGuardCpu = new Segmented { Items = GuardCpuLimits.Select(v => v + "°").ToArray(), Bounds = Ui.R(250, 90, 310, 32) };
            p.Controls.Add(segGuardCpu);
            p.Lines.Add(Ui.R(40, 132, 520, 0));
            RowLabel(p, "Відеокарта, не гарячіше", Ui.R(40, 143, 200, 26));
            segGuardGpu = new Segmented { Items = GuardGpuLimits.Select(v => v + "°").ToArray(), Bounds = Ui.R(250, 140, 310, 32) };
            p.Controls.Add(segGuardGpu);

            p.SetCaption("gf", Ui.R(40, 198, 520, 18), "Вентилятори на 100%");
            p.Cards.Add(Ui.R(24, 218, 552, 132));
            segGuardFan = new Segmented { Items = new[] { "ні", "коли гаряче", "завжди в грі" }, Bounds = Ui.R(40, 230, 520, 32) };
            p.Controls.Add(segGuardFan);
            lblGuardFan = Ui.MakeLabel(p, "", Ui.R(40, 272, 340, 66), Ui.Small, Ui.CInk2, Ui.CCard);
            btnFanTest = SecBtn(p, "Перевірити", Ui.R(400, 284, 160, 36), (s, e) => TestFans(), false);
            btnFanTest.OnBg = false;

            p.SetCaption("gn", Ui.R(40, 362, 520, 18), "Зараз");
            p.Cards.Add(Ui.R(24, 382, 552, 88));
            guCpu = Tile(p, 0, 386, 80, "Процесор");
            guGpu = Tile(p, 1, 386, 80, "Відеокарта");
            guHold = Tile(p, 2, 386, 80, "Притримано");
            guFan = Tile(p, 3, 386, 80, "Вентилятори");

            p.SetCaption("gq", Ui.R(40, 482, 520, 18), "Якість графіки");
            p.Cards.Add(Ui.R(24, 502, 552, 122));
            RowLabel(p, "Знизити якість, якщо гра була загаряча", Ui.R(40, 508, 440, 26));
            Ui.MakeLabel(p, "Після виходу ставить пресет на крок нижче (для ігор із «Графіки»).", Ui.R(40, 533, 460, 22), Ui.Small, Ui.CInk2, Ui.CCard);
            tgGuardGfx = NewToggle(p, 518);
            p.Lines.Add(Ui.R(40, 564, 520, 0));
            lblGuardLast = Ui.MakeLabel(p, "", Ui.R(40, 572, 520, 44), Ui.Small, Ui.CInk2, Ui.CCard);

            tgGuard.Checked = Settings.GetBool("Guard", false);
            tgGuardGfx.Checked = Settings.GetBool("GuardGfx", false);
            segGuardCpu.Selected = Math.Max(0, Array.IndexOf(GuardCpuLimits, ParseInt(Settings.Get("GuardCpuMax", "85"), 85)));
            segGuardGpu.Selected = Math.Max(0, Array.IndexOf(GuardGpuLimits, ParseInt(Settings.Get("GuardGpuMax", "80"), 80)));
            segGuardFan.Selected = Math.Max(0, Math.Min(2, ParseInt(Settings.Get("GuardFan", "1"), 1)));
            tgGuard.Changed += (s, e) => SaveGuard();
            tgGuardGfx.Changed += (s, e) => SaveGuard();
            foreach (var seg in new[] { segGuardCpu, segGuardGpu, segGuardFan }) { var q = seg; q.ItemClicked += i => { q.Selected = i; SaveGuard(); }; }
            ReadGuard();
        }

        void ReadGuard()
        {
            guardOn = tgGuard.Checked;
            guardCpuMax = GuardCpuLimits[Math.Max(0, segGuardCpu.Selected)];
            guardGpuMax = GuardGpuLimits[Math.Max(0, segGuardGpu.Selected)];
            guardFan = segGuardFan.Selected;
        }

        void SaveGuard()
        {
            ReadGuard();
            Settings.SetBool("Guard", guardOn);
            Settings.SetBool("GuardGfx", tgGuardGfx.Checked);
            Settings.Set("GuardCpuMax", guardCpuMax.ToString());
            Settings.Set("GuardGpuMax", guardGpuMax.ToString());
            Settings.Set("GuardFan", guardFan.ToString());
            ShowGuard();
        }

        // ── Потік датчиків ──
        void DriveGuard(Snapshot s, int tick)
        {
            var now = DateTime.UtcNow;
            double dt = guardT == DateTime.MinValue ? 2 : Math.Max(0.5, Math.Min(10, (now - guardT).TotalSeconds));
            guardT = now;
            bool test = now.Ticks < System.Threading.Interlocked.Read(ref fanTestTill);
            bool act = guardOn && guardGame != null && !perfTest && !stop;
            double ct = s.CpuTempFromBoard ? double.NaN : s.CpuTemp;
            if (act)
            {
                // Перегрівання видно ще до межі: спершу розганяємо вентилятори, гальма — лише коли цього замало.
                int c = hsCpu.Tick(ct, guardCpuMax, dt), g = hsGpu.Tick(s.GpuTemp, guardGpuMax, dt);
                bool near = c > 0 || g > 0 || hsCpu.Temp > guardCpuMax - 5 || hsGpu.Temp > guardGpuMax - 5;
                bool cool = !(hsCpu.Temp > guardCpuMax - 10) && !(hsGpu.Temp > guardGpuMax - 10) && c == 0 && g == 0;
                guardFansNow = guardFan == 2 || (guardFan == 1 && (near || (guardFansNow && !cool)));
                try { HeatBrake.Cpu(c); HeatBrake.GpuTo(g); } catch { }
            }
            else
            {
                if (hsCpu.Step > 0 || hsGpu.Step > 0) try { HeatBrake.ReleaseAll(); } catch { }
                hsCpu.Reset(); hsGpu.Reset();
                guardFansNow = false;
            }
            if (guardFansNow || test) Lhm.BoardFansFull(tick % 30 == 0);
            else Lhm.ResetBoardFans();
            s.GuardCpu = hsCpu.Step;
            s.GuardGpu = hsGpu.Step;
            s.GuardFans = guardFansNow || test;
        }

        void TestFans()
        {
            System.Threading.Interlocked.Exchange(ref fanTestTill, DateTime.UtcNow.AddSeconds(12).Ticks);
            btnFanTest.Enabled = false;
            btnFanTest.Text = "Слухай…";
            var t = new System.Windows.Forms.Timer { Interval = 12500 };
            t.Tick += (s, e) => { t.Dispose(); btnFanTest.Enabled = true; btnFanTest.Text = "Перевірити"; ShowGuard(); };
            t.Start();
        }

        // ── Вікно ──
        // Викликається з OnSnapshot: рахує час гри й показує стан.
        void GuardSnapshot(Snapshot s, double dt)
        {
            string game = runningGame;
            guardGame = game;
            if (game != null)
            {
                if (gsName != game) { gsName = game; gsSec = gsHeld = gsHard = gsTop = 0; }
                gsSec += dt;
                if (s.GuardCpu > 0 || s.GuardGpu > 0) gsHeld += dt;
                if (s.GuardCpu >= 3 || s.GuardGpu >= 3) gsHard += dt;
                foreach (double t in new[] { s.CpuTempFromBoard ? double.NaN : s.CpuTemp, s.GpuTemp }) if (t > gsTop) gsTop = t;
            }
            else if (gsName != null) { string n = gsName; gsName = null; GuardGameEnd(n); }
            if (Visible && curPage == guardView) ShowGuard();
        }

        void GuardGameEnd(string game)
        {
            if (!guardOn || gsSec < 300) return;
            int held = (int)Math.Round(100 * gsHeld / gsSec);
            string dur = gsSec >= 3600 ? (gsSec / 3600).ToString("0.#", Uk) + " год" : Math.Round(gsSec / 60) + " хв";
            string text = game + ", " + dur + ": найбільше " + Math.Round(gsTop) + "°, " + (held == 0 ? "притримувати не довелося." : "довелося притримувати " + held + "% часу.");
            // «Загаряча» — гальма понад чверть гри стояли щонайменше на третьому кроці.
            if (gsHard > gsSec * 0.25)
            {
                var g = GameTune.All.FirstOrDefault(x => x.Procs.Any(q => string.Equals(q, game, StringComparison.OrdinalIgnoreCase)));
                int cur = g == null ? -1 : GameTune.CurrentPreset(g);
                if (cur > 0 && tgGuardGfx.Checked)
                {
                    string err = GameTune.ApplyPreset(g, cur - 1);
                    string res = err == null ? "Наступного разу якість буде «" + GameTune.Levels[cur - 1] + "»." : "Якість знизити не вийшло: " + err;
                    text += " " + res;
                    tray.ShowBalloonTip(5000, g.Name + " гріла ПК", res + (err == null ? " Повернути можна в «Ігри → Графіка»." : ""), ToolTipIcon.Info);
                }
                else text += cur == 0 ? " Якість уже найнижча: спробуй обмежити кадри в меню гри." : " Знизь якість у меню гри або в «Графіці».";
            }
            Settings.Set("GuardLast", text);
            if (curPage == guardView) ShowGuard();
        }

        static string FansNote()
        {
            bool? g = Lhm.GpuFansControllable, b = Lhm.BoardFansControllable;
            if (g == null || b == null) return "Шукаю вентилятори, якими можна керувати…";
            if (g == true && b == true) return "Програма керує вентиляторами корпуса, процесора й відеокарти. Натисни «Перевірити»: за кілька секунд вони мають зашуміти.";
            if (g == true) return "Програма керує вентиляторами відеокарти. Кулером процесора плата керувати не дозволяє.";
            if (b == true) return "Програма керує вентиляторами на материнській платі. Карта керувати своїми не дозволяє.";
            return "Цей ПК не дозволяє програмам керувати вентиляторами (так у більшості ноутбуків). Межа температури працює й без цього.";
        }

        void ShowGuard()
        {
            if (heroGuard == null) return;
            var s = last;
            bool act = guardOn && guardGame != null;
            int hold = Math.Max(s.GuardCpu > 1 ? 100 - HeatBrake.CpuPct(s.GuardCpu) : 0, HeatBrake.GpuHold(s.GuardGpu));
            bool turbo = hold == 0 && s.GuardCpu == 1;       // перший крок процесора — лише вимкнений турбобуст
            if (!guardOn) heroGuard.Set("Межу вимкнено.", "Увімкни її, щоб гра не перегрівала ПК.", "thermo", Ui.Ink3);
            else if (!Program.IsAdmin) heroGuard.Set("Потрібні права адміністратора.", "Без них Windows не дозволяє притримати процесор і карту.", "warn", Ui.Orange);
            else if (!act) heroGuard.Set("Чекаю на гру.", "Триматиму процесор до " + guardCpuMax + "°, а відеокарту до " + guardGpuMax + "°.", "thermo", Ui.Blue);
            else if (s.GuardCpu > 0 || s.GuardGpu > 0)
                heroGuard.Set("Охолоджую ПК.", "Притримую " + (s.GuardCpu > 0 && s.GuardGpu > 0 ? "процесор і карту" : s.GuardCpu > 0 ? "процесор" : "карту") + ", поки не стане прохолодніше.", "thermo", Ui.Orange);
            else heroGuard.Set("Температура в нормі.", "Гра «" + guardGame + "» працює на повній швидкості.", "thermo", Ui.Green);

            double ct = s.CpuTempFromBoard ? double.NaN : s.CpuTemp;
            if (double.IsNaN(ct)) guCpu.Set("—", Ui.Ink3, "датчика не видно", false); else guCpu.Set(Math.Round(ct) + "°", ct > guardCpuMax ? Ui.Red : ct > guardCpuMax - 5 ? Ui.Orange : (Color?)null, "межа " + guardCpuMax + "°", false);
            if (double.IsNaN(s.GpuTemp)) guGpu.Set("—", Ui.Ink3, "датчика не видно", false); else guGpu.Set(Math.Round(s.GpuTemp) + "°", s.GpuTemp > guardGpuMax ? Ui.Red : s.GpuTemp > guardGpuMax - 5 ? Ui.Orange : (Color?)null, HeatBrake.GpuCan ? "межа " + guardGpuMax + "°" : "лише вентилятори", false);
            if (!act) guHold.Set("—", Ui.Ink3, "гри немає", false);
            else if (turbo) guHold.Set("трохи", Ui.Orange, "вимкнено турбобуст", false);
            else guHold.Set(hold == 0 ? "ні" : "на " + hold + "%", hold == 0 ? Ui.Green : Ui.Orange, hold == 0 ? "повна швидкість" : "від повної", false);
            guFan.Set(s.GuardFans ? "100%" : "авто", s.GuardFans ? Ui.Orange : (Color?)null, s.GuardFans ? "охолоджую" : "як вирішить ПК", false);
            lblGuardFan.Text = FansNote();
            btnFanTest.Visible = Lhm.GpuFansControllable == true || Lhm.BoardFansControllable == true;
            string l = Settings.Get("GuardLast", "");
            lblGuardLast.Text = l == "" ? "Після першої гри тут буде видно, чи доводилося її притримувати." : "Остання гра: " + l;
        }

        void GuardExit() { guardOn = false; try { HeatBrake.Close(); } catch { } try { Lhm.ResetBoardFans(); } catch { } }
    }
}
