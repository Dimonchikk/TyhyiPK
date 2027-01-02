// Тихий ПК — сторінка «Параметри → Мова Windows».
using System;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace TyhyiPK
{
    partial class MainForm
    {
        const int SubLang = 1;            // підрозділ «Параметрів»
        Page langSec, langView;
        HeroCard heroLang;
        InfoList lstLang;
        SearchBox findLang;
        Label lblLangName, lblLangState;
        Toggle tgLangFmt;
        PillBtn btnLang, btnLangOut;
        LangDef lang;
        string langBusy, langStep, langErr;      // тег мови, яку зараз ставимо; крок; остання помилка
        DateTime langFrom;
        bool langDone;      // щойно поставили: потрібне перезавантаження, навіть якщо мова та сама
        System.Windows.Forms.Timer langTimer;
        MeterBar barLang;
        double langMb, langFrac;
        bool langOutRemoves;    // друга кнопка: прибрати мову чи перезавантажити
        DateTime langMbAt;      // коли востаннє щось довантажилося

        void BuildLang()
        {
            var p = langSec = Section(764);
            p.Cards.Add(Ui.R(24, 0, 552, 186));
            lblLangName = Ui.MakeLabel(p, "", Ui.R(40, 12, 520, 30), Ui.Title, Ui.CInk, Ui.CCard);
            lblLangState = Ui.MakeLabel(p, "", Ui.R(40, 42, 520, 36), Ui.Small, Ui.CInk2, Ui.CCard);
            p.Lines.Add(Ui.R(40, 84, 520, 0));
            RowLabel(p, "Дати, час і числа теж цією мовою", Ui.R(40, 93, 420, 26));
            tgLangFmt = NewToggle(p, 91);
            tgLangFmt.Checked = true;
            btnLang = SecBtn(p, "", Ui.R(40, 136, 250, 36), (s, e) => LangApply(), true);
            btnLangOut = SecBtn(p, "Перезавантажити ПК", Ui.R(300, 136, 260, 36), (s, e) => { if (langOutRemoves) LangRemove(); else LangSignOut(); }, false);
            btnLang.OnBg = btnLangOut.OnBg = false;
            barLang = new MeterBar { Bounds = Ui.R(40, 134, 520, 42), Visible = false };
            p.Controls.Add(barLang);

            p.SetCaption("lng", Ui.R(40, 202, 520, 18), "Мови|усі, на які Windows перекладено повністю");
            findLang = new SearchBox("Знайти мову…") { Bounds = Ui.R(24, 226, 552, 38) };
            findLang.Box.TextChanged += (s, e) => FillLangs();
            p.Controls.Add(findLang);
            lstLang = SecList(p, Ui.R(24, 274, 552, 468), "Такої мови в списку немає.");
            lstLang.SelectionChanged += (s, e) =>
            {
                var it = lstLang.SelectedItem;
                var l = it == null ? null : it.Tag as LangDef;
                if (l == null || l == lang) return;
                lang = l; langErr = null;
                ShowLang();
            };
            lang = WinLang.Get(WinLang.Current() == "uk-UA" ? "en-US" : "uk-UA");
            langTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            langTimer.Tick += (s, e) => { if (Visible && curPage == langView) ShowLangHero(); };
        }

        void OnLangShown() { FillLangs(); ShowLang(); }

        void FillLangs()
        {
            string q = findLang.Box.Text.Trim(), cur = WinLang.Current(), next = WinLang.Pending();
            var have = WinLang.Installed();
            lstLang.SetItems(WinLang.All
                .Where(l => q == "" || (l.Name + " " + l.Native + " " + l.Tag).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .OrderByDescending(l => l.Tag == cur).ThenByDescending(l => have.Contains(l.Tag) || WinLang.InList(l.Tag))
                .Select(l => new InfoItem
                {
                    Title = l.Name, Sub = l.Native, Tag = l,
                    Right = l.Tag == cur ? "зараз" : l.Tag == next ? "після перезавантаження" : have.Contains(l.Tag) ? "завантажена" : WinLang.InList(l.Tag) ? "лише розкладка" : "",
                    RightColor = l.Tag == cur ? Ui.Green : l.Tag == next ? Ui.Orange : (System.Drawing.Color?)null,
                }).ToList());
            if (lstLang.Selected < 0) { lstLang.Selected = lstLang.Items.FindIndex(i => i.Tag == lang); lstLang.Invalidate(); }
        }

        void ShowLang()
        {
            if (heroLang == null || lang == null) return;
            string cur = WinLang.Current(), next = WinLang.Pending();
            bool have = WinLang.Installed().Contains(lang.Tag), busy = langBusy != null, now = lang.Tag == cur && next == null, quick = LangQuick(lang.Tag, have);
            lblLangName.Text = lang.Name + (lang.Native != lang.Name ? " · " + lang.Native : "");
            lblLangState.Text = now ? (WinLang.CanDownload ? "Уже ввімкнена. Якщо частина вікон лишилася іншою мовою, натисни кнопку: програма довантажить решту." : "Ця мова вже ввімкнена.")
                : lang.Tag == next ? "Мова готова. Перезавантаж ПК, щоб на неї перейшло все."
                : quick ? "Уже завантажена, увімкнеться за кілька секунд."
                : WinLang.CanDownload ? "Програма завантажить її з серверів Microsoft. Це займе 5–25 хвилин, ПК можна користуватися."
                : "Ця Windows не дозволяє програмам завантажувати мови. Кнопка відкриє вікно Windows: натисни там «Додати мову», а потім повернись сюди.";
            btnLang.Text = busy ? "Зачекай…" : now && WinLang.CanDownload ? "Довантажити повністю" : quick ? "Увімкнути мову" : WinLang.CanDownload ? "Завантажити й увімкнути" : "Відкрити вікно Windows";
            btnLang.Enabled = !busy && (now ? WinLang.CanDownload : lang.Tag != next);
            btnLang.Visible = !busy;
            barLang.Visible = busy;
            bool restart = next != null || langDone;
            langOutRemoves = !restart && LangCanRemove(lang);
            btnLangOut.Text = langOutRemoves ? "Прибрати мову" : "Перезавантажити ПК";
            btnLangOut.Visible = (restart || langOutRemoves) && !busy;
            ShowLangHero();
        }

        void ShowLangHero()
        {
            string cur = WinLang.Current(), next = WinLang.Pending();
            if (langBusy != null)
            {
                int sec = (int)(DateTime.UtcNow - langFrom).TotalSeconds;
                bool apply = langStep == "apply", remove = langStep == "remove", loading = (DateTime.UtcNow - langMbAt).TotalSeconds < 20;
                langFrac = Math.Max(langFrac, WinLang.Progress(langMb, sec, apply));
                barLang.Set((remove ? "Прибираю" : apply ? "Вмикаю" : loading ? "Завантажую" : langMb > 0 ? "Встановлюю" : "Готую завантаження") + " · минуло " + sec / 60 + " хв " + (sec % 60).ToString("00") + " с",
                    (langMb > 0 ? Math.Round(langMb) + " МБ · " : "") + "≈ " + Math.Round(langFrac * 100) + "%", (float)langFrac, Ui.Blue);
                heroLang.Set(langStep == "remove" ? "Прибираю: " + WinLang.NameOf(langBusy) + "." : langStep == "apply" ? "Вмикаю мову…" : "Завантажую: " + WinLang.NameOf(langBusy) + ".",
                    "Вікно можна згорнути й користуватися ПК. Тільки не вимикай його.", "net", Ui.Blue);
            }
            else if (langErr != null) heroLang.Set("Мову не змінено.", langErr, "warn", Ui.Orange);
            else if (next != null) heroLang.Set("Майже все: " + WinLang.NameOf(next) + ".", "Лишилося перезавантажити ПК. Просто вийти з Windows замало.", "check", Ui.Green);
            else if (langDone) heroLang.Set("Готово: " + WinLang.NameOf(cur) + ".", "Перезавантаж ПК, щоб довантажене запрацювало всюди.", "check", Ui.Green);
            else if (WinLang.SingleLanguage) heroLang.Set("Ця Windows лише з однією мовою.", "У тебе видання «Single Language». Microsoft не дозволяє міняти в ньому мову.", "warn", Ui.Orange);
            else heroLang.Set("Мова Windows: " + WinLang.NameOf(cur) + ".", "Вибери мову, і меню, вікна та налаштування Windows перейдуть на неї.", "net", Ui.Blue);
        }

        // Швидко, без завантаження: лише повернення до рідної мови Windows (вона завжди повна) або Windows без команди завантаження.
        static bool LangQuick(string tag, bool have) { return have && (!WinLang.CanDownload || tag == Settings.Get("LangOld", "") && tag != WinLang.Current()); }

        void LangApply()
        {
            if (langBusy != null || lang == null) return;
            bool have = WinLang.Installed().Contains(lang.Tag);
            if (!have && !WinLang.CanDownload) { try { Process.Start("ms-settings:regionlanguage"); } catch { } return; }
            if (!Program.IsAdmin) { langErr = "Потрібні права адміністратора: закрий програму й запусти її від імені адміністратора."; ShowLang(); return; }
            string tag = lang.Tag, cur = WinLang.Current();
            WinLang.RememberSession();
            // Що було до першої зміни: коли людина повернеться до своєї мови, повернеться і її формат дат.
            if (Settings.Get("LangOld", "") == "" && tag != cur) { Settings.Set("LangOld", cur); Settings.Set("LangOldFmt", System.Globalization.CultureInfo.CurrentCulture.Name); }
            string fmt = !tgLangFmt.Checked ? null : tag == Settings.Get("LangOld", "") ? Settings.Get("LangOldFmt", tag) : tag;
            bool quick = LangQuick(tag, have);
            // Прибираємо мову, з якої йдемо, крім тієї, з якою Windows була від початку: нею може набиратися пароль.
            string from = WinLang.Pending() ?? cur, drop = from != tag && from != Settings.Get("LangOld", "") && !from.StartsWith("en") && WinLang.Get(from) != null && WinLang.Get(from).Tag == from ? from : null;
            langBusy = tag; langErr = null; langDone = false; langStep = quick ? "apply" : "install"; langFrom = DateTime.UtcNow;
            langMb = langFrac = 0; langMbAt = DateTime.MinValue;
            langTimer.Start();
            if (!quick) RunBg(() => WinLang.Watch(() => langBusy != null, v => Ui_(() => { if (v > langMb) { langMb = v; langMbAt = DateTime.UtcNow; } })));
            ShowLang();
            RunBg(() =>
            {
                string err = WinLang.Apply(tag, !quick, fmt, drop, st => langStep = st);
                Ui_(() =>
                {
                    langTimer.Stop();
                    langBusy = null;
                    langDone = err == null;
                    if (err == null) Settings.Set("LangDrop", drop ?? "");      // сам пакет приберемо після перезавантаження: зараз ним ще говорять вікна
                    langErr = err == null ? null : quick ? "Windows відповіла: " + err : "Перевір інтернет і чи працює Windows Update, тоді спробуй ще раз. Windows відповіла: " + err;
                    FillLangs(); ShowLang();
                    if (!Visible) tray.ShowBalloonTip(5000, "Тихий ПК", err == null ? "Мова готова. Перезавантаж ПК." : "Мову змінити не вдалося.", err == null ? ToolTipIcon.Info : ToolTipIcon.Warning);
                });
            });
        }

        // Після перезавантаження: прибрати пакет мови, з якої пішли.
        void LangCleanup()
        {
            string drop = Settings.Get("LangDrop", "");
            if (drop == "" || !Program.IsAdmin || drop == WinLang.Current() || WinLang.Pending() != null || langBusy != null) return;
            Settings.Set("LangDrop", "");
            RunBg(() => { WinLang.Remove(drop, st => { }); Ui_(() => { if (curPage == langView) OnLangShown(); }); });
        }

        bool LangCanRemove(LangDef l)
        {
            return l.Tag != WinLang.Current() && l.Tag != WinLang.Pending() && WinLang.Pending() == null && !langDone && (WinLang.Installed().Contains(l.Tag) || WinLang.InList(l.Tag));
        }

        void LangRemove()
        {
            if (langBusy != null || lang == null || !LangCanRemove(lang)) return;
            if (!Program.IsAdmin) { langErr = "Потрібні права адміністратора: закрий програму й запусти її від імені адміністратора."; ShowLang(); return; }
            if (MessageBox.Show(this, "Прибрати мову «" + lang.Name + "» разом із її розкладкою?" + (lang.Tag == Settings.Get("LangOld", "") ? "\n\nЦе мова, з якою Windows була від початку. Якщо пароль на вході набираєш цією розкладкою, краще лиши її." : ""),
                "Тихий ПК", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string tag = lang.Tag;
            langBusy = tag; langErr = null; langStep = "remove"; langFrom = DateTime.UtcNow; langMb = langFrac = 0;
            langTimer.Start();
            ShowLang();
            RunBg(() =>
            {
                string err = WinLang.Remove(tag, st => { });
                Ui_(() =>
                {
                    langTimer.Stop();
                    langBusy = null;
                    langErr = err == null ? null : "Windows відповіла: " + err;
                    FillLangs(); ShowLang();
                    if (err == null) heroLang.Set("Прибрано: " + WinLang.NameOf(tag) + ".", "Її розкладки в списку клавіатур більше немає.", "check", Ui.Green);
                });
            });
        }

        void LangSignOut()
        {
            if (MessageBox.Show(this, "ПК зараз перезавантажиться, усі програми закриються. Збережи свою роботу.\n\nЯкщо пароль на вході не набирається, перемкни розкладку: Win + пробіл.\n\nПерезавантажити?", "Тихий ПК", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 0") { UseShellExecute = false, CreateNoWindow = true }); } catch { }
        }
    }
}
