// Тихий ПК — сторінка «Ігри → Графіка»: вибрана гра, чотири пресети, «Автоналаштування», «Повернути як було»
// і список із 15 ігор. Логіка запису файлів — у GameTune.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Management;
using System.Windows.Forms;

namespace TyhyiPK
{
    partial class MainForm
    {
        Page gfxSec, pageGfx;
        HeroCard heroGfx;
        InfoList lstGfx;
        CoverBox boxGfx;
        Label lblGfxName, lblGfxState, lblGfxNote;
        Segmented segGfx;
        PillBtn btnGfxApply, btnGfxAuto, btnGfxRestore, btnGfxAll;
        GameDef gfxGame;
        bool gfxHwLoaded;

        static readonly Func<Color>[] GfxColors = { () => Ui.Green, () => Ui.Blue, () => Ui.Purple, () => Ui.Orange };

        void BuildGameTune()
        {
            var p = gfxSec = Section(1154);

            // Вибрана гра: назва, стан, пресети й кнопки.
            p.Cards.Add(Ui.R(24, 0, 552, 366));
            boxGfx = new CoverBox { Bounds = Ui.R(40, 16, 214, 100) };
            p.Controls.Add(boxGfx);
            lblGfxName = Ui.MakeLabel(p, "", Ui.R(268, 16, 292, 30), Ui.Title, Ui.CInk, Ui.CCard);
            lblGfxState = Ui.MakeLabel(p, "", Ui.R(268, 48, 292, 68), Ui.Small, Ui.CInk2, Ui.CCard);
            segGfx = new Segmented();
            segGfx.Items = GameTune.Levels;
            segGfx.Accent = i => GfxColors[i]();
            segGfx.Bounds = Ui.R(40, 130, 520, 34);
            segGfx.ItemClicked += i => { segGfx.Selected = i; ShowGfxNote(); };
            p.Controls.Add(segGfx);
            btnGfxApply = SecBtn(p, "Застосувати", Ui.R(40, 176, 150, 36), (s, e) => GfxApply(segGfx.Selected), true);
            btnGfxAuto = SecBtn(p, "Автоналаштування", Ui.R(198, 176, 186, 36), (s, e) => GfxAuto(), false);
            btnGfxRestore = SecBtn(p, "Повернути як було", Ui.R(392, 176, 168, 36), (s, e) => GfxRestore(), false);
            // Кнопки стоять на картці, а не на тлі сторінки — інакше навколо них видно прямокутник іншого кольору.
            btnGfxApply.OnBg = btnGfxAuto.OnBg = btnGfxRestore.OnBg = false;
            lblGfxNote = Ui.MakeLabel(p, "", Ui.R(40, 222, 520, 136), Ui.Small, Ui.CInk2, Ui.CCard);

            p.SetCaption("cgfx", Ui.R(40, 384, 520, 18), "Ігри|натисни на гру, щоб налаштувати");
            lstGfx = SecList(p, Ui.R(24, 404, 552, 698), "Список ігор");
            GameArt.Loaded += () => { try { BeginInvoke(new MethodInvoker(() => { lstGfx.Invalidate(); boxGfx.Invalidate(); })); } catch { } };
            lstGfx.SelectionChanged += (s, e) =>
            {
                var it = lstGfx.SelectedItem;
                var g = it == null ? null : it.Tag as GameDef;
                if (g != null) SelectGfx(g);
            };
            btnGfxAll = SecBtn(p, "Автоналаштувати всі знайдені ігри", Ui.R(24, 1112, 300, 36), (s, e) => GfxAutoAll(), false);
        }

        // Залізо для автоналаштування читаємо один раз у фоні (WMI повільний).
        void LoadGfxHardware()
        {
            if (gfxHwLoaded) return;
            gfxHwLoaded = true;
            GameTune.ScreenW = Screen.PrimaryScreen.Bounds.Width;
            RunBg(() =>
            {
                string best = "";
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                        foreach (ManagementObject o in s.Get())
                            using (o)
                            {
                                string n = Convert.ToString(o["Name"]) ?? "";
                                // Дискретна карта важливіша за вбудовану.
                                bool discrete = n.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf(" RX ", StringComparison.OrdinalIgnoreCase) >= 0
                                    || n.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0;
                                if (best == "" || discrete) best = n;
                            }
                }
                catch { }
                double ram = double.NaN;
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"))
                        foreach (ManagementObject o in s.Get())
                            using (o) ram = Convert.ToDouble(o["TotalPhysicalMemory"]) / (1L << 30);
                }
                catch { }
                Ui_(() =>
                {
                    GameTune.GpuName = best.Trim();
                    GameTune.RamGb = ram;
                    ShowGfxList();
                });
            });
        }

        void OnGfxShown()
        {
            LoadGfxHardware();
            GameArt.Load(GameTune.All);
            ShowGfxList();
        }

        void ShowGfxList()
        {
            int tier = GameTune.GpuTier();
            heroGfx.Set("Графіка ігор під твій ПК.",
                "Автоналаштування підбирає пресет для найбільшої кількості кадрів. " + GameTune.Hardware() + ".", "game", Ui.Blue);
            var sel = gfxGame;
            lstGfx.SetItems(GameTune.All.Select(g =>
            {
                bool found = g.CanWrite && GameTune.FilesOf(g).Count > 0;
                int cur = GameTune.CurrentPreset(g);
                string sub = !g.CanWrite ? "лише поради — виставити в самій грі"
                    : found ? (cur >= 0 ? "зараз: " + GameTune.Levels[cur] : "можна налаштувати автоматично")
                    : "не знайдено на цьому ПК";
                return new InfoItem
                {
                    Title = g.Name,
                    Sub = sub,
                    Right = "радимо: " + GameTune.Levels[GameTune.Recommend(g)],
                    Cover = g,
                    Tag = g,
                };
            }).ToList());
            SelectGfx(sel ?? GameTune.All[0]);
        }

        void SelectGfx(GameDef g)
        {
            gfxGame = g;
            boxGfx.Game = g;
            lblGfxName.Text = g.Name;
            bool found = g.CanWrite && GameTune.FilesOf(g).Count > 0;
            int cur = GameTune.CurrentPreset(g);
            lblGfxState.Text = !g.CanWrite ? "Цю гру програма не змінює сама — нижче, що виставити в її меню."
                : !found ? "Гру не знайдено. Якщо вона встановлена, запусти її хоча б раз — тоді з'явиться файл налаштувань."
                : cur >= 0 ? "Зараз стоїть пресет «" + GameTune.Levels[cur] + "», виставлений «Тихим ПК»."
                : "Налаштування знайдено — можна застосувати пресет одним натиском.";
            segGfx.Selected = cur >= 0 ? cur : GameTune.Recommend(g);
            btnGfxApply.Text = g.CanWrite ? "Застосувати" : "Показати поради";
            ShowGfxNote();
        }

        void ShowGfxNote()
        {
            var g = gfxGame;
            if (g == null) return;
            int l = Math.Max(0, segGfx.Selected);
            if (!g.CanWrite)
            {
                lblGfxNote.Text = g.Why + "\n" + string.Join("\n", g.Advice.Select(a => "• " + a[0] + ": " + a[l + 1]));
                return;
            }
            string[] what =
            {
                "Найбільше кадрів: тіні, ефекти й деталі на мінімумі. Для слабких ПК і змагальної гри.",
                "Баланс: картинка без «мила», а кадрів помітно більше, ніж на високих.",
                "Гарна картинка з запасом кадрів — для потужних ПК.",
                "Максимум якості. Кадрів найменше, ПК гріється й шумить найбільше.",
            };
            int rec = GameTune.Recommend(g);
            lblGfxNote.Text = what[l] + (l == rec ? " Саме це радимо для твого ПК." : " Для твого ПК радимо «" + GameTune.Levels[rec] + "».") +
                "\nПрограма змінить лише файл налаштувань гри, коли гра закрита, і збереже копію — «Повернути як було» відновить твої старі налаштування." +
                (GameTune.LastChanges != "" && gfxGame == g ? "\nОстанні зміни: " + GameTune.LastChanges + "." : "");
        }

        void GfxApply(int level)
        {
            var g = gfxGame;
            if (g == null || level < 0) return;
            if (!g.CanWrite) { ShowGfxNote(); return; }
            string err = GameTune.ApplyPreset(g, level);
            if (err != null) { MessageBox.Show(this, err, "Тихий ПК", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            heroGfx.Set("«" + g.Name + "»: пресет «" + GameTune.Levels[level] + "» застосовано.", "Запусти гру — нові налаштування вже діють. Не сподобалось — «Повернути як було».", "game", Ui.Green);
            ShowGfxList();
        }

        void GfxAuto()
        {
            var g = gfxGame;
            if (g == null) return;
            int rec = GameTune.Recommend(g);
            segGfx.Selected = rec;
            if (g.CanWrite) GfxApply(rec);
            else ShowGfxNote();
        }

        void GfxRestore()
        {
            var g = gfxGame;
            if (g == null) return;
            string err = GameTune.Restore(g);
            if (err != null) { MessageBox.Show(this, err, "Тихий ПК", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            heroGfx.Set("«" + g.Name + "»: повернуто твої старі налаштування.", "Вони такі самі, як були до першої зміни в «Тихому ПК».", "game", Ui.Blue);
            GameTune.LastChanges = "";
            ShowGfxList();
        }

        void GfxAutoAll()
        {
            var done = new List<string>();
            var skipped = new List<string>();
            foreach (var g in GameTune.All.Where(x => x.CanWrite && GameTune.FilesOf(x).Count > 0))
            {
                int rec = GameTune.Recommend(g);
                string err = GameTune.ApplyPreset(g, rec);
                if (err == null) done.Add(g.Name + " — " + GameTune.Levels[rec]);
                else skipped.Add(g.Name + ": " + err);
            }
            GameTune.LastChanges = "";
            if (done.Count == 0 && skipped.Count == 0)
            {
                MessageBox.Show(this, "Не знайшов на цьому ПК ігор, які програма може налаштувати сама (CS2, Fortnite, PUBG, Apex, Minecraft, Roblox).",
                    "Тихий ПК", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            MessageBox.Show(this, (done.Count > 0 ? "Налаштовано:\n" + string.Join("\n", done) : "") +
                (skipped.Count > 0 ? "\n\nПропущено:\n" + string.Join("\n", skipped) : ""), "Тихий ПК", MessageBoxButtons.OK, MessageBoxIcon.Information);
            ShowGfxList();
        }
    }
}
