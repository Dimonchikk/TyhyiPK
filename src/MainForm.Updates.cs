// Тихий ПК — оновлення й підсумок тижня.
// • Щогодини питає GitHub про нову версію. Якщо ввімкнено «Оновлювати самостійно» — завантажує інсталятор,
//   перевіряє SHA-256 і ставить нову версію: одразу, якщо програма щойно запустилася (після ввімкнення ПК),
//   а далі — коли ПК кілька хвилин ніхто не чіпає й не запущено гру.
//   Інакше — сповіщення, а синя кнопка внизу бокового меню стає «Оновити до …».
// • У неділю ввечері (або при першому запуску після неї) — сповіщення з підсумком тижня.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;

namespace TyhyiPK
{
    partial class MainForm
    {
        Toggle tgUpdates, tgWeekly, tgAutoUpd;
        string updReady;                 // перевірений інсталятор нової версії, чекає на зручний момент
        volatile bool updDownloading;
        readonly DateTime updStarted = DateTime.UtcNow;   // коли запустилася програма
        System.Windows.Forms.Timer updTimer;
        Action balloonAction;
        DateTime balloonAt;
        volatile bool updChecking;

        void SetupUpdates()
        {
            tgUpdates.Checked = Updates.Enabled;
            tgUpdates.Changed += (s, e) => { Updates.Enabled = tgUpdates.Checked; if (tgUpdates.Checked) CheckUpdates(false); };
            tgAutoUpd.Checked = Updates.Auto;
            tgAutoUpd.Changed += (s, e) => { Updates.Auto = tgAutoUpd.Checked; if (tgAutoUpd.Checked) CheckUpdates(false); };
            tgWeekly.Checked = Settings.GetBool("WeekSummary", true);
            tgWeekly.Changed += (s, e) => Settings.SetBool("WeekSummary", tgWeekly.Checked);
            nav.VersionClicked += () => CheckUpdates(true);
            nav.UpdateClicked += OfferUpdate;
            nav.TelegramClicked += () => OpenUrl(Updates.Telegram);
            tray.BalloonTipClicked += (s, e) =>
            {
                var a = balloonAction;
                balloonAction = null;
                if (a != null && (DateTime.UtcNow - balloonAt).TotalSeconds < 60) a();
            };
            ShowUpdateState();
            AfterUpdate();
            // Перша перевірка — одразу після запуску (за кілька секунд), далі щогодини.
            updTimer = new System.Windows.Forms.Timer { Interval = 5 * 1000 };
            bool first = true;
            updTimer.Tick += (s, e) =>
            {
                updTimer.Interval = 60 * 1000;
                if (Updates.Enabled && (first || Updates.Due)) CheckUpdates(false);
                TryInstallReady(false);
                first = false;
                CheckWeekly();
            };
            updTimer.Start();
        }

        void Balloon(string title, string text, ToolTipIcon icon, Action click)
        {
            balloonAction = click;
            balloonAt = DateTime.UtcNow;
            tray.ShowBalloonTip(8000, title, text, icon);
        }

        // Кнопка «Оновити до …» у меню та місце для підпису над нею.
        void ShowUpdateState()
        {
            nav.Update = Updates.Latest;
            lblStatus.Top = nav.FootTop - Ui.S(8) - lblStatus.Height;
            lblStatus.Visible = nav.ContentBottom < lblStatus.Top - Ui.S(8);
        }

        void CheckUpdates(bool manual)
        {
            if (updChecking) return;
            updChecking = true;
            if (manual) { nav.VersionNote = null; nav.Checking = true; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var t0 = DateTime.UtcNow;
                string v = Updates.CheckNow();
                // Щоб «Шукаю оновлення…» не блимнуло на мить.
                int left = 900 - (int)(DateTime.UtcNow - t0).TotalMilliseconds;
                if (manual && left > 0) Thread.Sleep(left);
                try
                {
                    BeginInvoke(new MethodInvoker(() =>
                    {
                        updChecking = false;
                        nav.Checking = false;
                        string latest = Updates.Latest;
                        ShowUpdateState();
                        if (manual)
                        {
                            nav.VersionNote = v == null ? "Немає зв'язку з GitHub" : latest == null ? "Версія " + AppVersion.Text + " — найновіша ✓" : null;
                            if (nav.VersionNote != null)
                            {
                                var t = new System.Windows.Forms.Timer { Interval = 5000 };
                                t.Tick += (a, b) => { t.Stop(); t.Dispose(); nav.VersionNote = null; };
                                t.Start();
                            }
                            if (latest != null) OfferUpdate();
                        }
                        else if (latest != null && Updates.Auto) AutoDownload(latest, false);
                        else if (latest != null && Settings.Get("UpdateNotified", "") != latest)
                        {
                            Settings.Set("UpdateNotified", latest);
                            Balloon("Тихий ПК: вийшла версія " + latest, "Натисни, щоб оновити. Налаштування й історія збережуться.", ToolTipIcon.Info, OfferUpdate);
                        }
                    }));
                }
                catch { updChecking = false; }
            });
        }

        void OfferUpdate()
        {
            string v = Updates.Latest;
            if (v == null) return;
            ShowWindow();
            var r = MessageBox.Show(this,
                "Вийшла нова версія «Тихого ПК» — " + v + " (у тебе " + AppVersion.Text + ").\n\n" +
                "Оновити зараз? Програма завантажить нову версію, перевірить файл і перезапуститься сама. " +
                "Налаштування й історія збережуться.\n\n«Ні» — подивитися, що нового.",
                "Оновлення «Тихого ПК»", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
            if (r == DialogResult.Yes) AutoDownload(v, true);
            else if (r == DialogResult.No) OpenUrl(Updates.ReleasesPage);
        }

        // Завантажити й перевірити нову версію у фоні. now — встановити одразу (користувач сам натиснув «Оновити»).
        void AutoDownload(string v, bool now)
        {
            if (updReady != null && updReady.Contains("\\" + v + "\\")) { TryInstallReady(now); return; }
            if (updDownloading) return;
            updDownloading = true;
            if (now) { nav.VersionNote = "Завантажую " + v + "…"; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err;
                string file = Updates.DownloadVerified(v, out err);
                try
                {
                    BeginInvoke(new MethodInvoker(() =>
                    {
                        updDownloading = false;
                        // Щойно після запуску (наприклад, після перезавантаження Windows) — ставимо одразу, не чекаючи простою.
                        if (file != null) { updReady = file; TryInstallReady(now || DateTime.UtcNow - updStarted < TimeSpan.FromMinutes(10)); return; }
                        if (now)
                        {
                            nav.VersionNote = null;
                            if (MessageBox.Show(this, "Не вдалося завантажити оновлення (" + err + ").\n\nВідкрити завантаження в браузері?",
                                    "Оновлення «Тихого ПК»", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) OpenUrl(Updates.Download);
                        }
                        else if (Settings.Get("UpdateNotified", "") != v)
                        {
                            // Самостійно не вийшло — хоча б підкажемо, що є нова версія.
                            Settings.Set("UpdateNotified", v);
                            Balloon("Тихий ПК: вийшла версія " + v, "Натисни, щоб оновити. Налаштування й історія збережуться.", ToolTipIcon.Info, OfferUpdate);
                        }
                    }));
                }
                catch { updDownloading = false; }
            });
        }

        // Поставити завантажену версію: одразу (now) або коли ПК 3+ хвилини ніхто не чіпає і не запущено гру.
        void TryInstallReady(bool now)
        {
            if (updReady == null || !System.IO.File.Exists(updReady)) { updReady = null; return; }
            if (!now)
            {
                if (!Updates.Auto || runningGame != null || perfTest) return;
                if (Native.IdleSeconds() < 180) return;
            }
            try
            {
                Settings.Set("UpdatedFrom", AppVersion.Text);
                var psi = new System.Diagnostics.ProcessStartInfo(updReady, "/install /silent" + (Visible ? "" : " /tray"));
                psi.UseShellExecute = true;
                psi.WorkingDirectory = System.IO.Path.GetDirectoryName(updReady);
                System.Diagnostics.Process.Start(psi);
                ExitApp();
            }
            catch
            {
                Settings.Set("UpdatedFrom", "");
                updReady = null;
            }
        }

        // Перший запуск після самооновлення: сказати, що нового, і прибрати завантажений файл.
        void AfterUpdate()
        {
            string from = Settings.Get("UpdatedFrom", "");
            string err = Settings.Get("UpdateError", "");
            if (err != "")
            {
                Settings.Set("UpdateError", "");
                Settings.Set("UpdatedFrom", "");
                Balloon("Тихий ПК: оновлення не вдалося", err, ToolTipIcon.Warning, OfferUpdate);
                return;
            }
            if (from == "" || from == AppVersion.Text) return;
            Settings.Set("UpdatedFrom", "");
            Updates.CleanDownloads();
            Balloon("Тихий ПК оновлено до " + AppVersion.Text, "Натисни, щоб подивитися, що нового.", ToolTipIcon.Info, () => OpenUrl(Updates.ReleasesPage));
        }

        // Підсумок тижня: показується один раз за тиждень — у неділю після 19:00 або при першому запуску після неї.
        void CheckWeekly()
        {
            if (!Settings.GetBool("WeekSummary", true)) return;
            var now = DateTime.Now;
            var mon = Energy.WeekStart(now);
            var target = now.DayOfWeek == DayOfWeek.Sunday && now.Hour >= 19 ? mon : mon.AddDays(-7);
            string key = target.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (string.CompareOrdinal(Settings.Get("WeekShown", ""), key) >= 0) return;
            Settings.Set("WeekShown", key);
            var w = Energy.Week(target);
            if (!w.HasData) return;
            var temps = new List<string>();
            if (w.MaxCpu > 0) temps.Add("процесор " + Deg(w.MaxCpu));
            if (w.MaxGpu > 0) temps.Add("відеокарта " + Deg(w.MaxGpu));
            string text = (w.Hours >= 0.25 ? "ПК працював " + Energy.Hours(w.Hours) + ". " : "") +
                (temps.Count > 0 ? "Найвищі температури: " + string.Join(", ", temps) + ". " : "") +
                "Електрика ≈ " + Energy.Money(w.Kwh * Energy.Tariff, false) + " (" + Energy.Kwh(w.Kwh) + ").";
            Balloon("Тихий ПК: підсумок тижня", text, ToolTipIcon.Info, () => { ShowWindow(); ShowView(SecEnergy, 0); });
        }
    }
}
