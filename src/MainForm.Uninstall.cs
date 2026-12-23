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
        InfoList lstUninst;
        SearchBox findUninst;
        PillBtn btnUnDo, btnUnForce, btnUnShow;
        Label lblUninst;
        List<Prog> progs = new List<Prog>();
        Prog unProg;                    // програма, залишки якої зараз показано (null — звичайний список)
        volatile bool unBusy, unStop;

        void BuildUninstall()
        {
            var p = uninstSec = Section(560);
            findUninst = new SearchBox("Знайти програму…") { Bounds = Ui.R(24, 0, 552, 38) };
            findUninst.Box.TextChanged += (s, e) => { if (unProg == null) FillPrograms(); };
            p.Controls.Add(findUninst);
            lstUninst = SecList(p, Ui.R(24, 48, 552, 392), "Читаю список програм…");
            lstUninst.Icons = true;
            lstUninst.EmptyIcon = "apps";
            btnUnDo = SecBtn(p, "Видалити", Ui.R(24, 452, 180, 36), (s, e) => { if (unProg == null) UninstallOwn(); else CleanLeftovers(); }, true);
            btnUnForce = SecBtn(p, "Примусово", Ui.R(212, 452, 150, 36), (s, e) => { if (unBusy) unStop = true; else if (unProg == null) UninstallForce(); else BackToPrograms(); }, false);
            btnUnForce.Fore = () => unProg == null && !unBusy ? Ui.Red : Ui.Blue;
            btnUnShow = SecBtn(p, "Показати папку", Ui.R(370, 452, 160, 36), (s, e) => ShowProgFolder(), false);
            lblUninst = Note(p, "", Ui.R(28, 496, 544, 56));
        }

        void OnUninstShown()
        {
            if (unBusy || unProg != null) return;
            RunBg(() => { var l = Uninstaller.List(); Ui_(() => { if (unBusy || unProg != null) return; progs = l; ShowPrograms(null, null); }); });
        }

        void ShowPrograms(string title, string sub)
        {
            unProg = null;
            findUninst.Enabled = true;
            btnUnDo.Text = "Видалити"; btnUnForce.Text = "Примусово"; btnUnShow.Visible = true;
            lblUninst.Text = "«Видалити» запускає деінсталятор самої програми, а потім шукає залишки. «Примусово» — для програм, які зависли або мають зламаний деінсталятор.";
            if (title == null) heroUninst.Set(progs.Count + " " + Plural(progs.Count, "програма", "програми", "програм") + " на цьому ПК.", "Вибери програму, щоб видалити її разом із залишками.", "apps", Ui.Blue);
            else heroUninst.Set(title, sub, "trash", Ui.Green);
            FillPrograms();
            RefreshUnButtons();
        }

        void FillPrograms()
        {
            string q = findUninst.Box.Text.Trim();
            lstUninst.Icons = true;
            lstUninst.EmptyText = q == "" ? "Програм не знайдено" : "Такої програми немає";
            lstUninst.SetItems(progs.Where(p => q == "" || p.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).Select(p => new InfoItem
            {
                Title = p.Name,
                IconPath = p.IconPath,
                Sub = string.Join(" · ", new[] { p.Publisher, p.Version == "" ? "" : "версія " + p.Version }.Where(s => s != "")),
                Right = p.Size > 0 ? Cleaner.Size((long)p.Size) : "",
                Tag = p,
            }).ToList());
        }

        void RefreshUnButtons() { btnUnDo.Enabled = !unBusy; btnUnShow.Enabled = !unBusy; btnUnDo.Invalidate(); btnUnForce.Invalidate(); btnUnShow.Invalidate(); }

        Prog SelectedProg()
        {
            var it = lstUninst.SelectedItem;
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
            unBusy = true; unStop = false;
            btnUnForce.Text = "Не чекати";
            heroUninst.Set("Видаляю «" + p.Name + "»…", "Відкрився деінсталятор самої програми. Пройди його до кінця.", "trash", Ui.Blue);
            RefreshUnButtons();
            RunBg(() =>
            {
                string err = Uninstaller.RunOwn(p, () => unStop || stop);
                var list = Uninstaller.List();
                var left = err == null ? Uninstaller.Find(p, list) : null;
                Ui_(() =>
                {
                    unBusy = false; progs = list;
                    if (err != null) { ShowPrograms(null, null); heroUninst.Set("«" + p.Name + "» не видалено.", err + " Можна видалити її примусово.", "warn", Ui.Orange); }
                    else if (left.Count == 0) ShowPrograms("«" + p.Name + "» видалено.", "Залишків не знайдено.");
                    else ShowLeftovers(p, left, "«" + p.Name + "» видалено, є залишки.");
                });
            });
        }

        void UninstallForce()
        {
            var p = SelectedProg();
            if (p == null || unBusy) return;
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
            findUninst.Enabled = false;
            btnUnDo.Text = "Прибрати вибране"; btnUnForce.Text = "Назад"; btnUnShow.Visible = false;
            lblUninst.Text = "Папки й ярлики підуть у Кошик. Записи реєстру перед видаленням зберігаються у файл. Зніми позначку, щоб щось залишити.";
            double size = left.Sum(x => x.Size);
            heroUninst.Set(title, left.Count + " " + Plural(left.Count, "пункт", "пункти", "пунктів") + (size > 0 ? ", " + Cleaner.Size((long)size) : "") + ". Перевір список перед видаленням.", "trash", Ui.Orange);
            lstUninst.Icons = false;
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
