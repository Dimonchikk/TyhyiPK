// Тихий ПК — розділ «Тиша»: оцінка, тихі звуки, тиха година та швидкий пошук. (Шумомір — у MainForm.Noise.cs.)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TyhyiPK
{
    partial class MainForm
    {
        Page scoreSec, soundSec, calmSec, scoreView, soundView, calmView;
        HeroCard heroScore, heroSound, heroCalm;
        RingView scoreRing, calmRing;
        ScoreList scoreList;
        Label lblStep, lblStepSub, lblVol, lblSleep2, lblCalmNote;
        PillBtn btnStep, btnSoundStop, btnCalm;
        SoundTiles tiles;
        SliderBar vol;
        Segmented segSleep, segCalm;
        Toggle tgCalmSound, tgHotkey;
        StatTile clToday, clWeek, clTotal, clTemp;
        readonly CalmPlayer player = new CalmPlayer();
        System.Windows.Forms.Timer calmTimer;
        DateTime sleepAt = DateTime.MaxValue, calmFrom, calmTill = DateTime.MinValue;
        int calmMin;
        double avgLoad = -1, avgTemp = double.NaN, calmTemp0 = double.NaN;
        string stepKey;
        static readonly int[] CalmMins = { 25, 50, 90, 120 }, SleepMins = { 0, 30, 60, 120 };

        bool CalmOn { get { return calmTill > DateTime.UtcNow; } }

        void BuildSilence()
        {
            // ── Оцінка ──
            var p = scoreSec = Section(610);
            p.SetCaption("score", Ui.R(40, 0, 520, 18), "Оцінка тиші|зі 100 можливих");
            p.Cards.Add(Ui.R(24, 20, 552, 200));
            scoreRing = new RingView { Bounds = Ui.R(38, 30, 180, 180), Big = "…" };
            p.Controls.Add(scoreRing);
            lblStep = Ui.MakeLabel(p, "", Ui.R(240, 54, 320, 28), Ui.Section, Ui.CInk, Ui.CCard);
            lblStepSub = Ui.MakeLabel(p, "", Ui.R(240, 84, 320, 62), Ui.Body, Ui.CInk2, Ui.CCard);
            btnStep = SecBtn(p, "", Ui.R(240, 152, 200, 36), (s, e) => ScoreAct(stepKey), true);
            btnStep.OnBg = false;
            p.SetCaption("parts", Ui.R(40, 232, 520, 18), "З чого складається");
            p.Cards.Add(Ui.R(24, 252, 552, 340));
            scoreList = new ScoreList { Bounds = Ui.R(40, 260, 520, 6 * ScoreList.RowH) };
            scoreList.Clicked += ScoreAct;
            p.Controls.Add(scoreList);

            // ── Тихі звуки ──
            p = soundSec = Section(520);
            p.SetCaption("tiles", Ui.R(40, 0, 520, 18), "Звуки|можна змішувати кілька");
            p.Cards.Add(Ui.R(24, 20, 552, 262));
            tiles = new SoundTiles { Bounds = Ui.R(38, 34, 524, 236) };
            p.Controls.Add(tiles);
            p.SetCaption("vol", Ui.R(40, 294, 520, 18), "Гучність і таймер");
            p.Cards.Add(Ui.R(24, 314, 552, 170));
            Ui.MakeLabel(p, "Загальна гучність", Ui.R(40, 326, 160, 32), Ui.Body, Ui.CInk, Ui.CCard).TextAlign = ContentAlignment.MiddleLeft;
            vol = new SliderBar { Bounds = Ui.R(210, 326, 290, 32) };
            p.Controls.Add(vol);
            lblVol = Ui.MakeLabel(p, "", Ui.R(508, 326, 54, 32), Ui.BodySemi, Ui.CInk2, Ui.CCard);
            lblVol.TextAlign = ContentAlignment.MiddleRight;
            p.Lines.Add(Ui.R(40, 368, 520, 0));
            Ui.MakeLabel(p, "Стихнути самому", Ui.R(40, 378, 160, 32), Ui.Body, Ui.CInk, Ui.CCard).TextAlign = ContentAlignment.MiddleLeft;
            segSleep = new Segmented { Items = new[] { "ніколи", "30 хв", "1 год", "2 год" }, Bounds = Ui.R(210, 378, 350, 32) };
            p.Controls.Add(segSleep);
            p.Lines.Add(Ui.R(40, 420, 520, 0));
            btnSoundStop = SecBtn(p, "Вимкнути все", Ui.R(40, 434, 150, 36), (s, e) => StopSounds(), false);
            btnSoundStop.OnBg = false;
            lblSleep2 = Ui.MakeLabel(p, "", Ui.R(204, 434, 356, 36), Ui.Small, Ui.CInk2, Ui.CCard);
            lblSleep2.TextAlign = ContentAlignment.MiddleLeft;

            // ── Тиха година ──
            p = calmSec = Section(560);
            p.SetCaption("calm", Ui.R(40, 0, 520, 18), "Тиха година");
            p.Cards.Add(Ui.R(24, 20, 552, 216));
            calmRing = new RingView { Bounds = Ui.R(38, 36, 184, 184) };
            p.Controls.Add(calmRing);
            lblCalmNote = Ui.MakeLabel(p, "", Ui.R(240, 44, 320, 72), Ui.Body, Ui.CInk2, Ui.CCard);
            segCalm = new Segmented { Items = CalmMins.Select(m => m + " хв").ToArray(), Bounds = Ui.R(240, 124, 316, 32) };
            p.Controls.Add(segCalm);
            btnCalm = SecBtn(p, "Почати", Ui.R(240, 172, 200, 38), (s, e) => ToggleCalm(), true);
            btnCalm.OnBg = false;
            p.SetCaption("cset", Ui.R(40, 248, 520, 18), "Як це працює");
            p.Cards.Add(Ui.R(24, 268, 552, 114));
            RowLabel(p, "Разом із тихими звуками", Ui.R(40, 272, 420, 26));
            Ui.MakeLabel(p, "Увімкне те, що вибрано в «Звуках», або рівний шум.", Ui.R(40, 297, 460, 22), Ui.Small, Ui.CInk2, Ui.CCard);
            tgCalmSound = NewToggle(p, 282);
            p.Lines.Add(Ui.R(40, 325, 520, 0));
            RowLabel(p, "Гаряча клавіша Ctrl + Alt + T", Ui.R(40, 329, 420, 26));
            Ui.MakeLabel(p, "Починає і завершує тиху годину з будь-якої програми.", Ui.R(40, 354, 460, 22), Ui.Small, Ui.CInk2, Ui.CCard);
            tgHotkey = NewToggle(p, 339);
            p.SetCaption("clog", Ui.R(40, 394, 520, 18), "Скільки було тиші");
            p.Cards.Add(Ui.R(24, 414, 552, 88));
            clToday = Tile(p, 0, 418, 80, "Сьогодні");
            clWeek = Tile(p, 1, 418, 80, "За 7 днів");
            clTotal = Tile(p, 2, 418, 80, "Усього");
            clTemp = Tile(p, 3, 418, 80, "Охолов");

            // ── Збережене ──
            var inv = CultureInfo.InvariantCulture;
            var saved = Settings.Get("CalmLevels", "").Split(';');
            for (int i = 0; i < CalmSynth.Count && i < saved.Length; i++) { double v; if (double.TryParse(saved[i], NumberStyles.Float, inv, out v) && v >= 0.05 && v <= 1) tiles.Saved[i] = v; }
            double mv; if (double.TryParse(Settings.Get("CalmVolume", ""), NumberStyles.Float, inv, out mv)) vol.Value = mv;
            player.Synth.Master = vol.Value;
            segCalm.Selected = Math.Max(0, Array.IndexOf(CalmMins, ParseInt(Settings.Get("CalmMinutes", "50"), 50)));
            tgCalmSound.Checked = Settings.GetBool("CalmSound", false);
            tgHotkey.Checked = Settings.GetBool("CalmHotkey", true);
            segSleep.Selected = 0;

            tiles.Changed += () => { SoundsChanged(); SaveSounds(); };
            vol.Changed += () => { player.Synth.Master = vol.Value; Settings.Set("CalmVolume", vol.Value.ToString("0.00", inv)); lblVol.Text = Math.Round(vol.Value * 100) + "%"; };
            segSleep.ItemClicked += i => { segSleep.Selected = i; sleepAt = SleepMins[i] == 0 ? DateTime.MaxValue : DateTime.UtcNow.AddMinutes(SleepMins[i]); ShowSounds(); };
            segCalm.ItemClicked += i => { if (CalmOn) return; segCalm.Selected = i; Settings.Set("CalmMinutes", CalmMins[i].ToString()); ShowCalm(); };
            tgCalmSound.Changed += (s, e) => Settings.SetBool("CalmSound", tgCalmSound.Checked);
            tgHotkey.Changed += (s, e) => { Settings.SetBool("CalmHotkey", tgHotkey.Checked); HookKey(tgHotkey.Checked, true); };
            player.Failed = () => Ui_(() => { StopSounds(); heroSound.Set("Звуку немає.", "Windows не знайшла, куди грати. Під'єднай навушники чи колонки й спробуй ще раз.", "sea", Ui.Orange); });
            lblVol.Text = Math.Round(vol.Value * 100) + "%";

            calmTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            calmTimer.Tick += (s, e) => CalmTick();
            calmTimer.Start();
        }

        void InitSilenceViews()
        {
            heroScore = AddHero(scoreView, "Збираю дані…", "Перша оцінка буде за кілька секунд.", "gauge");
            heroSound = AddHero(soundView, "Тихі звуки.", "", "sea");
            heroCalm = AddHero(calmView, "Тиха година.", "", "moon");
            ShowSounds();
            ShowCalm();
        }

        int calmTicks;
        void CalmTick()
        {
            calmTicks++;
            var s = last;
            if (s.CpuLoad >= 0) avgLoad = avgLoad < 0 ? s.CpuLoad : avgLoad + (s.CpuLoad - avgLoad) * 0.05;
            if (!double.IsNaN(s.CpuTemp)) avgTemp = double.IsNaN(avgTemp) ? s.CpuTemp : avgTemp + (s.CpuTemp - avgTemp) * 0.1;
            if (calmMin > 0 && !CalmOn) EndCalm(true);
            if (player.Playing && DateTime.UtcNow >= sleepAt) { StopSounds(); heroSound.Set("Звуки стихли за таймером.", "Клікни плитку, щоб увімкнути знову.", "sea", Ui.Blue); }
            if (!uiVisible) return;
            if (curPage == scoreView && calmTicks % 3 == 0) ShowScore();
            if (curPage == calmView && CalmOn) ShowCalm();
            if (curPage == soundView && sleepAt != DateTime.MaxValue) ShowSounds();
        }

        void OnSilenceShown(Page v)
        {
            if (v == scoreView) { ShowScore(); if (autoItems.Count == 0) RunBg(() => { var a = Autoruns.Read(); Ui_(() => { ShowAutoruns(a); ShowScore(); }); }); }
            if (v == calmView) ShowCalm();
            if (v == soundView) ShowSounds();
        }

        // ── Оцінка ──
        void ShowScore()
        {
            if (dust == null) { dust = Thermal.Analyze(); dustAt = DateTime.UtcNow; }
            var l = SilenceScore.Parts(avgTemp, last.Fan, avgLoad, cpu.Available ? cpu.Current : null, dust.Level, autoItems.Count == 0 ? -1 : autoItems.Count(a => !a.Disabled));
            int t = SilenceScore.Total(l);
            var c = t < 0 ? Ui.Ink3 : t >= 75 ? Ui.Green : t >= 55 ? Ui.Orange : Ui.Red;
            scoreList.Items = l;
            scoreList.Invalidate();
            scoreRing.Part = Math.Max(0, t) / 100.0;
            scoreRing.Big = t < 0 ? "…" : t.ToString();
            scoreRing.Small = "зі 100";
            scoreRing.Tint = c;
            scoreRing.Invalidate();
            var best = l.Where(p => p.Known && p.Act != null).OrderByDescending(p => p.Max - p.Got).FirstOrDefault();
            int max = l.Where(p => p.Known).Sum(p => p.Max);
            stepKey = best == null ? null : best.Key;
            btnStep.Visible = true;
            if (best == null)
            {
                lblStep.Text = "Тихіше вже нікуди";
                lblStepSub.Text = "Усе, від чого залежить шум, у нормі. Можеш увімкнути тиху годину й зосередитися.";
                btnStep.Text = "Тиха година";
            }
            else
            {
                lblStep.Text = "Найбільше допоможе: " + best.Name.ToLower();
                lblStepSub.Text = best.Note + " Це до +" + Math.Max(1, (int)Math.Round(100.0 * (best.Max - best.Got) / Math.Max(1, max))) + " до оцінки.";
                btnStep.Text = best.Act;
            }
            heroScore.Set(SilenceScore.Title(t), t < 0 ? "Перша оцінка буде за кілька секунд." : best == null ? "Комп'ютер працює так тихо, як може." : "Є " + l.Count(p => p.Act != null && p.Known) + " " + Plural(l.Count(p => p.Act != null && p.Known), "спосіб", "способи", "способів") + " зробити ще тихіше.", "gauge", c);
        }

        void ScoreAct(string key)
        {
            switch (key)
            {
                case "temp": case "load": ShowView(SecApps, 0); break;
                case "fan": ShowView(SecCalm, SubNoise); break;
                case "dust": ShowView(SecSens, sensDust); break;
                case "autorun": ShowView(SecApps, 1); break;
                case "mode": foreach (var r in rows) if (r.Available) UserSelect(r, "quiet", false); EvaluateAuto(); ShowScore(); break;
                default: ShowView(SecCalm, 3); break;
            }
        }

        // ── Тихі звуки ──
        void SoundsChanged()
        {
            if (noTest) { Array.Clear(tiles.Level, 0, tiles.Level.Length); tiles.Invalidate(); heroSound.Set("Зачекай трохи.", "Шумомір зараз слухає вентилятори.", "sea", Ui.Orange); return; }
            for (int i = 0; i < CalmSynth.Count; i++) player.Synth.Target[i] = tiles.Level[i];
            if (tiles.Level.Any(v => v > 0)) player.Play(); else player.Stop();
            ShowSounds();
        }
        void SaveSounds()
        {
            Settings.Set("CalmLevels", string.Join(";", tiles.Saved.Select(v => v.ToString("0.00", CultureInfo.InvariantCulture))));
            var on = Enumerable.Range(0, CalmSynth.Count).Where(i => tiles.Level[i] > 0).ToList();
            if (on.Count > 0) Settings.Set("CalmLast", string.Join(";", on));
        }
        void StopSounds()
        {
            Array.Clear(tiles.Level, 0, tiles.Level.Length);
            tiles.Invalidate();
            player.Stop();
            sleepAt = DateTime.MaxValue;
            segSleep.Selected = 0;
            ShowSounds();
        }
        // Те, що грало минулого разу, або рівний шум.
        void PlayLast()
        {
            foreach (string s in Settings.Get("CalmLast", "0").Split(';')) { int i; if (int.TryParse(s, out i) && i >= 0 && i < CalmSynth.Count) tiles.Level[i] = tiles.Saved[i]; }
            tiles.Invalidate();
            SoundsChanged();
        }
        void ShowSounds()
        {
            if (heroSound == null) return;
            var on = Enumerable.Range(0, CalmSynth.Count).Where(i => tiles.Level[i] > 0).Select(i => CalmSynth.Names[i].ToLower()).ToList();
            btnSoundStop.Enabled = on.Count > 0;
            if (on.Count == 0) heroSound.Set("Сховай шум за приємним звуком.", "Рівний звук ховає гул вентиляторів і розмови за стіною. Клікни плитку, щоб увімкнути.", "sea", Ui.Blue);
            else { string t = string.Join(", ", on); heroSound.Set("Грає: " + t + ".", "Гучність кожного звуку — смужка на його плитці. Можна закрити вікно, звук лишиться.", "sea", Ui.Green); }
            lblSleep2.Text = sleepAt == DateTime.MaxValue ? "Звуки створює сама програма, інтернет не потрібен." : "Стихне за " + Left(sleepAt) + ".";
        }
        static string Left(DateTime till)
        {
            var t = till - DateTime.UtcNow;
            return t.TotalMinutes >= 60 ? (int)t.TotalHours + " год " + t.Minutes + " хв" : t.TotalSeconds < 60 ? Math.Max(0, (int)t.TotalSeconds) + " с" : Math.Ceiling(t.TotalMinutes) + " хв";
        }

        // ── Тиха година ──
        public void ToggleCalm() { if (CalmOn) EndCalm(false); else StartCalm(CalmMins[Math.Max(0, segCalm.Selected)]); }

        void StartCalm(int min)
        {
            calmMin = min;
            calmFrom = DateTime.UtcNow;
            calmTill = calmFrom.AddMinutes(min);
            calmTemp0 = avgTemp;
            foreach (var r in rows) r.Suppressed = null;
            if (tgCalmSound.Checked && !player.Playing) PlayLast();
            EvaluateAuto();
            ShowCalm();
            if (!Visible) tray.ShowBalloonTip(3000, "Тиха година почалася", "Комп'ютер працюватиме тихо до " + calmTill.ToLocalTime().ToString("HH:mm") + ".", ToolTipIcon.Info);
        }

        void EndCalm(bool done)
        {
            if (calmMin == 0) return;
            int was = (int)Math.Round(((done ? calmTill : DateTime.UtcNow) - calmFrom).TotalMinutes);
            calmMin = 0;
            calmTill = DateTime.MinValue;
            if (was > 0) { var log = CalmLog(); string d = DateTime.Today.ToString("yyyy-MM-dd"); int v; log.TryGetValue(d, out v); log[d] = v + was; SaveCalmLog(log); }
            double cooled = calmTemp0 - avgTemp;
            if (was >= 5 && !double.IsNaN(cooled)) Settings.Set("CalmCooled", Math.Round(cooled).ToString(CultureInfo.InvariantCulture));
            if (tgCalmSound.Checked && player.Playing) StopSounds();
            EvaluateAuto();
            ShowCalm();
            if (done || !Visible) tray.ShowBalloonTip(5000, "Тиха година завершилася", "Було " + was + " " + Plural(was, "хвилина", "хвилини", "хвилин") + " тиші. Режим повернувся до звичного.", ToolTipIcon.Info);
        }

        static Dictionary<string, int> CalmLog()
        {
            var d = new Dictionary<string, int>();
            foreach (string s in Settings.Get("CalmLog", "").Split('|')) { var p = s.Split('='); int v; if (p.Length == 2 && int.TryParse(p[1], out v)) d[p[0]] = v; }
            return d;
        }
        static void SaveCalmLog(Dictionary<string, int> d)
        {
            // Старші за три місяці дні складаємо в один рядок, щоб файл не ріс.
            string edge = DateTime.Today.AddDays(-90).ToString("yyyy-MM-dd");
            int old = d.Where(k => string.CompareOrdinal(k.Key, edge) < 0).Sum(k => k.Value);
            var keep = d.Where(k => string.CompareOrdinal(k.Key, edge) >= 0).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value).ToList();
            if (old > 0) keep.Insert(0, "0000=" + old);
            Settings.Set("CalmLog", string.Join("|", keep));
        }
        static string Mins(int m) { return m >= 60 ? m / 60 + " год" + (m % 60 > 0 && m < 600 ? " " + m % 60 : "") : m + " хв"; }

        void ShowCalm()
        {
            if (heroCalm == null) return;
            bool on = CalmOn;
            int min = on ? calmMin : CalmMins[Math.Max(0, segCalm.Selected)];
            var left = on ? calmTill - DateTime.UtcNow : TimeSpan.FromMinutes(min);
            calmRing.Part = on ? left.TotalSeconds / (min * 60.0) : 1;
            calmRing.Big = on ? (int)left.TotalMinutes + ":" + left.Seconds.ToString("00") : min.ToString();
            calmRing.Small = on ? "лишилося" : "хвилин";
            calmRing.Tint = on ? Ui.Green : Ui.Blue;
            calmRing.Invalidate();
            segCalm.Enabled = !on;
            btnCalm.Text = on ? "Завершити" : "Почати";
            lblCalmNote.Text = on ? "Процесор і відеокарта тримаються в «Тихому», ігри й автоматика режим не змінюють. Після цього все повернеться саме."
                : "Одним натиском стишує комп'ютер на вибраний час, а потім сам повертає звичний режим. Для навчання, запису голосу, фільму чи сну.";
            heroCalm.Set(on ? "Тиша до " + calmTill.ToLocalTime().ToString("HH:mm") + "." : "Тиха година.", on ? "Нічого більше робити не треба." : "Вибери, скільки часу має бути тихо.", "moon", on ? Ui.Green : Ui.Blue);
            var log = CalmLog();
            int today; log.TryGetValue(DateTime.Today.ToString("yyyy-MM-dd"), out today);
            string week = DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd");
            clToday.Set(Mins(today), null, "", false);
            clWeek.Set(Mins(log.Where(k => string.CompareOrdinal(k.Key, week) >= 0).Sum(k => k.Value)), null, "", false);
            clTotal.Set(Mins(log.Values.Sum()), null, "", false);
            string cool = Settings.Get("CalmCooled", "");
            int cd;
            if (int.TryParse(cool, out cd) && cd > 0) clTemp.Set("на " + cd + "°", Ui.Green, "минулого разу", false); else clTemp.Set("—", Ui.Ink3, "", false);
        }

        // ── Гаряча клавіша Ctrl+Alt+T ──
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        void HookKey(bool on, bool tell)
        {
            try
            {
                UnregisterHotKey(Handle, 77);
                if (!on) return;
                if (!RegisterHotKey(Handle, 77, 0x4000 | 2 | 1, (uint)Keys.T) && tell)
                {
                    tgHotkey.Checked = false;
                    Settings.SetBool("CalmHotkey", false);
                    MessageBox.Show("Ctrl + Alt + T уже зайняла інша програма.", "Тихий ПК", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch { }
        }

        // ── Пошук ──
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == (Keys.Control | Keys.K) || k == (Keys.Control | Keys.F)) { OpenSearch(); return true; }
            return base.ProcessCmdKey(ref m, k);
        }

        void OpenSearch() { var f = new SearchForm(Commands(), this); f.Show(this); }

        List<Cmd> Commands()
        {
            var l = new List<Cmd>();
            Action<string, string, string, Action> act = (t, w, icon, run) => l.Add(new Cmd { Title = t, Hint = "дія", Words = w, Icon = icon, Run = run });
            Action<string, string> mode = (key, w) => act("Режим «" + Modes.Title(key) + "»", w, "gauge", () => { foreach (var r in rows) if (r.Available && Array.IndexOf(r.Keys, key) >= 0) UserSelect(r, key, false); EvaluateAuto(); });
            act(CalmOn ? "Завершити тиху годину" : "Почати тиху годину", "фокус таймер помодоро зосередитися навчання тиша", "moon", ToggleCalm);
            mode("quiet", "тихо шум вентилятор холодніше");
            act(player.Playing && !player.Synth.Fade ? "Вимкнути тихі звуки" : "Увімкнути тихі звуки", "дощ море вітер вогнище ніч шум музика сон", "sea", () => { if (player.Playing && !player.Synth.Fade) StopSounds(); else PlayLast(); });
            // Сторінки: слова, за якими їх шукають.
            var words = new Dictionary<string, string> {
                { "Зведення", "головна стан режими огляд" }, { "Тест режимів", "порівняти температура швидкість бенчмарк" }, { "Звіт про ПК", "картинка характеристики поділитися майстер скриншот" },
                { "Оцінка", "бали рейтинг тиша поради" }, { "Шумомір", "гучність децибели мікрофон шумить вентилятор" }, { "Звуки", "дощ море вітер вогнище ніч білий шум сон" }, { "Тиха година", "фокус таймер помодоро" },
                { "Показники", "температура градуси вати кулер пам'ять графік" }, { "Батарея", "заряд знос ємність цикли" }, { "Диски", "ssd hdd здоров'я ресурс" }, { "Охолодження", "пил чистка термопаста гріється" },
                { "Запущені", "процеси закрити диспетчер вантажить" }, { "Автозапуск", "старт запуск разом вимкнути повільно" }, { "Видалення", "програми деінсталяція прибрати примусово store" },
                { "Графіка", "ігри fps налаштування пресет steam" }, { "Статистика", "ігри години температура" }, { "Температура", "ігри межа перегрів градуси вентилятори на повну охолодити" }, { "Антивірус", "defender вірус захист брандмауер" }, { "Майнери", "вірус криптовалюта підозрілий" }, { "Мережа", "інтернет з'єднання програми" },
                { "Загальні", "параметри налаштування оновлення автозапуск значок тема" }, { "Мова Windows", "українська англійська польська німецька переклад language sprache język" },
                { "Очищення", "очистити чистка сміття місце диск кеш звільнити temp ollama" }, { "Windows", "помилки цілісність sfc dism системні файли" }, { "Збої", "синій екран bsod вилетів" }, { "Інтернет", "швидкість пінг vpn wifi" } };
            var top = new Dictionary<int, string> { { SecAgent, "чат запитати ші допомога" }, { SecAuto, "правила гра ніч батарея перегрів" }, { SecEnergy, "електрика гроші гривні кіловат тариф" }, { SecSettings, "налаштування оновлення автозапуск значок тема" } };
            foreach (int i in NavOrder)
                if (nav.Subs[i] == null) { string w; top.TryGetValue(i, out w); int n = i; l.Add(new Cmd { Title = NavTitles[i], Hint = "розділ", Words = w ?? "", Icon = NavIcons[i], Run = () => ShowView(n, 0) }); }
                else for (int k = 0; k < nav.Subs[i].Length; k++) { string w; words.TryGetValue(nav.Subs[i][k], out w); int n = i, u = k; l.Add(new Cmd { Title = nav.Subs[i][k], Hint = NavTitles[i], Words = w ?? "", Icon = NavIcons[i], Run = () => ShowView(n, u) }); }
            foreach (string key in new[] { "silent", "normal", "boost", "super" }) mode(key, "процесор швидкість потужність");
            act("Режим «Еко»", "немає світла економія батарея дбж", "leaf", ToggleEco);
            act("Режим «ШІ»", "ollama модель відеокарта", "ai", ToggleAi);
            act("Світла тема", "вигляд колір день", "sun", () => SetLook(0));
            act("Темна тема", "вигляд колір ніч чорна", "moon", () => SetLook(1));
            act("Тема «Скло»", "вигляд прозора", "glass", () => SetLook(2));
            act("Перевірити оновлення", "нова версія", "gear", () => CheckUpdates(true));
            return l;
        }
        void SetLook(int i) { themeSeg.Selected = i; Settings.Set("Theme", ThemeKeys[i]); ApplyThemeNow(); }

        void SilenceExit() { try { player.Stop(); UnregisterHotKey(Handle, 77); } catch { } }
    }
}
