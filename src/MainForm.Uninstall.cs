// Тихий ПК — сторінка «Програми → Видалення». Уся логіка — в Uninstall.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TyhyiPK
{
    partial class MainForm
    {
        Page uninstSec, uninstView;
        HeroCard heroUninst;
        InfoList lstUninst;             // залишки з галочками
        AppGrid gridUninst;             // програми плитками
        Segmented segUninst;
        SearchBox findUninst;
        PillBtn btnUnDo, btnUnForce, btnUnShow;
        Label lblUninst;
        List<Prog> progs = new List<Prog>();
        Prog unProg;                    // програма, залишки якої зараз показано (null — звичайний список)
        volatile bool unBusy, unStop;

        void BuildUninstall()
        {
            var p = uninstSec = Section(620);
            findUninst = new SearchBox("Знайти програму…") { Bounds = Ui.R(24, 0, 300, 36) };
            findUninst.Box.TextChanged += (s, e) => { if (unProg == null) FillPrograms(); };
            p.Controls.Add(findUninst);
            segUninst = new Segmented { Items = new[] { "Нові", "А–Я", "Розмір" }, Bounds = Ui.R(332, 1, 244, 34), OnBg = true, Selected = 0 };
            segUninst.ItemClicked += i => { segUninst.Selected = i; if (unProg == null) FillPrograms(); };
            p.Controls.Add(segUninst);
            lstUninst = SecList(p, Ui.R(24, 48, 552, 452), "Читаю список програм…");
            lstUninst.EmptyIcon = "trash";
            lstUninst.Visible = false;
            gridUninst = new AppGrid { Bounds = Ui.R(34, 58, 532, 432), EmptyText = "Читаю список програм…" };
            gridUninst.Menu += ProgMenu;
            p.Controls.Add(gridUninst);
            btnUnDo = SecBtn(p, "Видалити", Ui.R(24, 512, 180, 36), (s, e) => { if (unProg == null) UninstallOwn(); else CleanLeftovers(); }, true);
            btnUnForce = SecBtn(p, "Примусово", Ui.R(212, 512, 150, 36), (s, e) => { if (unBusy) unStop = true; else if (unProg == null) UninstallForce(); else BackToPrograms(); }, false);
            btnUnForce.Fore = () => unProg == null && !unBusy ? Ui.Red : Ui.Blue;
            btnUnShow = SecBtn(p, "Показати папку", Ui.R(370, 512, 160, 36), (s, e) => ShowProgFolder(), false);
            lblUninst = Note(p, "", Ui.R(28, 556, 544, 56));
        }

        // На високому екрані список програм займає всю висоту вікна.
        void GrowUninst(int hostH)
        {
            int up = Math.Max(0, hostH - uninstSec.Top - Ui.S(644));
            var card = uninstSec.Cards[0];
            card.Height = Ui.S(452) + up; uninstSec.Cards[0] = card;
            gridUninst.Height = Ui.S(432) + up;
            lstUninst.Height = Ui.S(444) + up;
            foreach (Control b in new Control[] { btnUnDo, btnUnForce, btnUnShow }) b.Top = Ui.S(512) + up;
            lblUninst.Top = Ui.S(556) + up;
            uninstSec.Height = Ui.S(620) + up;
            uninstSec.Invalidate();
        }

        void OnUninstShown()
        {
            if (unBusy || unProg != null) return;
            RunBg(() => { var l = Uninstaller.List(); Ui_(() => { if (unBusy || unProg != null) return; progs = l; ShowPrograms(null, null); });
                if (StoreApps.Measure(l, () => stop)) Ui_(() => { if (unProg == null && !unBusy && progs == l) FillPrograms(); }); });
        }

        void ShowPrograms(string title, string sub)
        {
            unProg = null;
            findUninst.Enabled = true; segUninst.Enabled = true;
            btnUnDo.Text = "Видалити"; btnUnForce.Text = "Примусово"; btnUnShow.Visible = true;
            lblUninst.Text = "Натисни програму, щоб відкрити меню. «Видалити» запускає її деінсталятор, а потім шукає залишки. «Примусово» — для програм, які зависли або мають зламаний деінсталятор.";
            if (title == null) heroUninst.Set(progs.Count + " " + Plural(progs.Count, "програма", "програми", "програм") + " на цьому ПК.", "Вибери програму, щоб видалити її разом із залишками.", "apps", Ui.Blue);
            else heroUninst.Set(title, sub, "trash", Ui.Green);
            FillPrograms();
            RefreshUnButtons();
        }

        void FillPrograms()
        {
            string q = findUninst.Box.Text.Trim();
            lstUninst.Visible = false; gridUninst.Visible = true;
            gridUninst.EmptyText = q == "" ? "Програм не знайдено" : "Такої програми немає";
            var l = progs.Where(p => q == "" || p.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0);
            if (segUninst.Selected == 0) l = l.OrderByDescending(p => p.Date.Date);
            else if (segUninst.Selected == 2) l = l.OrderByDescending(p => p.Size);
            gridUninst.SetItems(l.Select(p => new InfoItem
            {
                Title = p.Name,
                IconPath = p.IconPath,
                Sub = string.Join("  |  ", new[] { p.Size > 0 ? Cleaner.Size((long)p.Size) : "", p.Date.Year > 2000 ? p.Date.ToString("dd.MM.yyyy") : "" }.Where(s => s != "").DefaultIfEmpty(p.Publisher)),
                Tag = p,
            }).ToList());
        }

        void ProgMenu(InfoItem it, Point at)
        {
            var p = (Prog)it.Tag;
            if (unBusy) return;
            var m = new ContextMenuStrip();
            m.Items.Add(new ToolStripMenuItem(p.Name + (p.Version == "" ? "" : ", версія " + p.Version)) { Enabled = false });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Видалити", null, (s, e) => UninstallOwn());
            if (p.Appx == null) m.Items.Add("Видалити примусово…", null, (s, e) => UninstallForce());
            if (p.Location != "") m.Items.Add("Показати папку", null, (s, e) => ShowProgFolder());
            m.Closed += (s, e) => BeginInvoke(new MethodInvoker(m.Dispose));
            m.Show(gridUninst, at);
        }

        void RefreshUnButtons() { btnUnDo.Enabled = !unBusy; btnUnShow.Enabled = !unBusy; btnUnDo.Invalidate(); btnUnForce.Invalidate(); btnUnShow.Invalidate(); }

        Prog SelectedProg()
        {
            var it = gridUninst.SelectedItem;
            var p = it == null ? null : it.Tag as Prog;
            if (p == null) MessageBox.Show(this, "Спочатку вибери програму в списку.", "Тихий ПК");
            return p;
        }

        void ShowProgFolder()
        {
            var p = SelectedProg();
            if (p == null) return;
            if (p.Location != "" && Directory.Exists(p.Location)) System.Diagnostics.Process.Start("explorer.exe", "\"" + p.Location + "\"");
            else MessageBox.Show(this, "Програма не каже, де вона встановлена.", "Тихий ПК");
        }

        void UninstallOwn()
        {
            var p = SelectedProg();
            if (p == null || unBusy) return;
            if (p.Appx != null && MessageBox.Show(this, "Видалити «" + p.Name + "»?\n\nЦя програма з Microsoft Store. Windows прибере її разом із даними, у Кошик вона не потрапить. Встановити знову можна з магазину.",
                    "Тихий ПК", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            unBusy = true; unStop = false;
            btnUnForce.Text = "Не чекати";
            heroUninst.Set("Видаляю «" + p.Name + "»…", p.Appx != null ? "Це зробить сама Windows, зачекай хвилину." : "Відкрився деінсталятор самої програми. Пройди його до кінця.", "trash", Ui.Blue);
            RefreshUnButtons();
            RunBg(() =>
            {
                string err = Uninstaller.RunOwn(p, () => unStop || stop);
                var list = Uninstaller.List();
                var left = err != null ? null : p.Appx != null ? new List<Leftover>() : Uninstaller.Find(p, list);
                Ui_(() =>
                {
                    unBusy = false; progs = list;
                    if (err != null) { ShowPrograms(null, null); heroUninst.Set("«" + p.Name + "» не видалено.", err + (p.Appx != null ? "" : " Можна видалити її примусово."), "warn", Ui.Orange); }
                    else if (left.Count == 0) ShowPrograms("«" + p.Name + "» видалено.", "Залишків не знайдено.");
                    else ShowLeftovers(p, left, "«" + p.Name + "» видалено, є залишки.");
                });
            });
        }

        void UninstallForce()
        {
            var p = SelectedProg();
            if (p == null || unBusy) return;
            if (p.Appx != null) { UninstallOwn(); return; }
            if (p.Driver)
            {
                MessageBox.Show(this, "«" + p.Name + "» схожа на драйвер. Примусово драйвери не видаляю: після цього може зникнути зображення, звук чи інтернет. Скористайся звичайним «Видалити».", "Тихий ПК", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            unBusy = true;
            heroUninst.Set("Шукаю файли «" + p.Name + "»…", "Ще нічого не видалено.", "trash", Ui.Blue);
            RefreshUnButtons();
            RunBg(() =>
            {
                var left = Uninstaller.Find(p, progs);
                Ui_(() => { unBusy = false; ShowLeftovers(p, left, "Що буде видалено разом із «" + p.Name + "»."); });
            });
        }

        void ShowLeftovers(Prog p, List<Leftover> left, string title)
        {
            unProg = p;
            findUninst.Enabled = false; segUninst.Enabled = false;
            gridUninst.Visible = false; lstUninst.Visible = true;
            btnUnDo.Text = "Прибрати вибране"; btnUnForce.Text = "Назад"; btnUnShow.Visible = false;
            lblUninst.Text = "Папки й ярлики підуть у Кошик. Записи реєстру перед видаленням зберігаються у файл. Зніми позначку, щоб щось залишити.";
            double size = left.Sum(x => x.Size);
            heroUninst.Set(title, left.Count + " " + Plural(left.Count, "пункт", "пункти", "пунктів") + (size > 0 ? ", " + Cleaner.Size((long)size) : "") + ". Перевір список перед видаленням.", "trash", Ui.Orange);
            lstUninst.EmptyText = "Нічого не знайдено";
            lstUninst.SetItems(left.Select(x => new InfoItem
            {
                Title = x.Kind == "reg" ? (x.Hive == Microsoft.Win32.RegistryHive.LocalMachine ? "HKLM\\" : "HKCU\\") + x.Path : x.Path,
                Sub = x.Note, Right = x.Size > 0 ? Cleaner.Size((long)x.Size) : "", Check = true, Tag = x,
            }).ToList());
            RefreshUnButtons();
        }

        void BackToPrograms() { ShowPrograms(null, null); OnUninstShown(); }

        void CleanLeftovers()
        {
            var p = unProg;
            var l = lstUninst.Items.Where(i => i.Check == true).Select(i => (Leftover)i.Tag).ToList();
            if (p == null || unBusy) return;
            if (l.Count == 0) { MessageBox.Show(this, "Познач, що прибрати.", "Тихий ПК"); return; }
            if (MessageBox.Show(this, "Прибрати вибране (" + l.Count + ")?\n\nПрограма «" + p.Name + "» закриється, якщо працює, і незбережене в ній зникне. Папки підуть у Кошик. Якщо папка завелика для Кошика, Windows окремо спитає, чи видаляти її назавжди.",
                    "Тихий ПК", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            unBusy = true;
            heroUninst.Set("Прибираю «" + p.Name + "»…", "Це може тривати кілька хвилин.", "trash", Ui.Blue);
            RefreshUnButtons();
            RunBg(() =>
            {
                var bad = Uninstaller.Remove(p, l);
                var list = Uninstaller.List();
                Ui_(() =>
                {
                    unBusy = false; progs = list;
                    if (bad.Count == 0) ShowPrograms("«" + p.Name + "» прибрано.", "Місце звільниться, коли очистиш Кошик.");
                    else ShowLeftovers(p, bad, "Дещо не вдалося прибрати.");
                    if (bad.Count > 0) heroUninst.Set("Дещо не вдалося прибрати.", "Файли зайняті. Перезавантаж ПК і спробуй ще раз.", "warn", Ui.Orange);
                });
            });
        }
    }
}
