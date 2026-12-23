// Тихий ПК — «Помічник» (демо): відповідає на питання про ПК українською, дивлячись на живі дані програми.
// Працює повністю локально: без інтернету, без API й без нейромережі — лише правила й знання про ПК,
// тому нічого не важить. Розпізнає тему питання за ключовими словами й радить, що зробити, з кнопками-діями.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace TyhyiPK
{
    partial class MainForm
    {
        Page pageAgent;
        ChatView chat;
        ChatInput chatIn;
        List<ProcRow> lastProcs = new List<ProcRow>();
        DateTime lastProcsAt;
        int crashBlue = -1, crashApps = -1;
        string crashTop;

        static readonly string[] AgentChips =
        {
            "Що з моїм ПК?", "Чому шумить?", "Чому гріється?", "Чому гальмує?", "Як заощадити світло?", "Чи все безпечно?",
            "Скільки місця на диску?",
        };

        void BuildAgent()
        {
            pageAgent = NewPage();
            int h = AutoPageH - 8 - 80;
            pageAgent.Cards.Add(Ui.R(24, 8, 552, h));
            chat = new ChatView();
            chat.Bounds = Ui.R(30, 14, 540, h - 12);
            chat.Chips = AgentChips;
            chat.ChipClicked += Ask;
            pageAgent.Controls.Add(chat);
            chatIn = new ChatInput();
            chatIn.Bounds = Ui.R(24, 8 + h + 12, 552, 44);
            chatIn.Send += Ask;
            pageAgent.Controls.Add(chatIn);
            chat.Add(false, "Привіт! Я помічник «Тихого ПК». Дивлюся на датчики, диски, захист і програми — і кажу простими словами, що з комп'ютером і що з цим зробити.\n\n" +
                "Працюю лише на цьому ПК: без інтернету й без штучного інтелекту в хмарі. Це демо, тож я розумію не все — натисни питання нижче або напиши своє.");
        }

        void OnAgentShown()
        {
            // Щоб знати, хто вантажить процесор, потрібні два заміри підряд.
            if ((DateTime.UtcNow - lastProcsAt).TotalSeconds > 10) UpdateProcs();
            if (crashBlue < 0) LoadCrashes(false);
            chatIn.Box.Focus();
        }

        void Ask(string q)
        {
            chat.Add(true, q);
            var typing = chat.Add(false, "");
            typing.Typing = true;
            chat.Relayout(true);
            // Невелика пауза — щоб відповідь не «вистрибувала» миттєво й було видно, що помічник «думає».
            var t = new Timer { Interval = 450 };
            t.Tick += (s, e) =>
            {
                t.Stop(); t.Dispose();
                if ((DateTime.UtcNow - lastProcsAt).TotalSeconds > 5) UpdateProcs();
                chat.Remove(typing);
                ChatMsg m;
                try { m = Answer(q); }
                catch (Exception ex) { m = new ChatMsg { Text = "Щось пішло не так: " + ex.Message }; }
                m.Me = false;
                chat.Add(false, m.Text).Actions.AddRange(m.Actions);
                chat.Relayout(true);
            };
            t.Start();
        }

        // ── Розпізнавання теми питання ──
        static bool Has(string q, params string[] keys) { return keys.Any(k => q.Contains(k)); }

        ChatMsg Answer(string question)
        {
            string q = " " + question.ToLowerInvariant().Replace('’', '\'').Replace('ʼ', '\'').Replace('ё', 'е') + " ";
            if (Has(q, "привіт", "хай", "добрий", "здоров", "hello", "hi ", "прив")) return Hello();
            if (Has(q, "що вмієш", "допомог", "help", "що ти", "хто ти")) return Hello();
            if (Has(q, "шум", "гуч", "гуде", "вентил", "кулер", "вентиль")) return Noise();
            if (Has(q, "гріє", "грієт", "гаряч", "темпер", "перегр", "градус", "°")) return Heat();
            if (Has(q, "гальм", "повіл", "лаг", "тормоз", "тупит", "зависа", "швидш", "приско", "фриз")) return Slow();
            if (Has(q, "гра", "ігр", "fps", "кадр", "геймі", "game")) return GameTips();
            if (Has(q, "світл", "електр", "енерг", "гривн", "грн", "заощад", "економ", "ддж", "батаре", "дбж", "квт")) return EnergyTips();
            if (Has(q, "вірус", "безпеч", "захист", "майнер", "троян", "defender", "антивір", "хак")) return SafetyTips();
            if (Has(q, "диск", "місц", "ssd", "hdd", "накопич", "сміт", "очист")) return DiskTips();
            if (Has(q, "оператив", "ram", "пам'ят", "памят", "озп")) return MemTips();
            if (Has(q, "синій", "синiй", "екран смерт", "bsod", "вил", "збій", "збо", "краш", "падає", "вилітає", "перезаван")) return CrashTips();
            if (Has(q, "інтернет", "мереж", "wifi", "wi-fi", "пінг", "ping", "vpn", "швидкість інтер")) return NetTips();
            if (Has(q, "ші", " ai", "модел", "ollama", "нейро", "lm studio")) return AiTips();
            if (Has(q, "що з", "стан", "перевір", "діагност", "все добре", "все ок", "як ПК", "як пк", "здоров'я", "проблем", "звіт")) return Checkup();
            return Unknown();
        }

        // ── Короткі зведення з даних програми ──
        static string Deg0(double t) { return double.IsNaN(t) ? "—" : Math.Round(t) + "°"; }

        ProcRow TopCpu() { return lastProcs.OrderByDescending(p => p.Cpu).FirstOrDefault(); }
        ProcRow TopMem() { return lastProcs.OrderByDescending(p => p.Mem).FirstOrDefault(); }

        double FreeGb(out double totalGb)
        {
            totalGb = double.NaN;
            try
            {
                var d = new DriveInfo(SysDrive());
                totalGb = d.TotalSize / 1073741824.0;
                return d.AvailableFreeSpace / 1073741824.0;
            }
            catch { return double.NaN; }
        }

        ChatAction Go(string text, int sec, int sub) { return new ChatAction(text, () => ShowView(sec, sub)); }
        ChatAction SetModes(string text, string mode)
        {
            return new ChatAction(text, () =>
            {
                foreach (var r in rows) if (r.Available && Array.IndexOf(r.Keys, mode) >= 0) UserSelect(r, mode, false);
                EvaluateAuto();
                chat.Add(false, "Готово: увімкнено «" + Modes.Title(mode) + "».");
            });
        }

        ChatMsg Msg(string text, params ChatAction[] acts)
        {
            var m = new ChatMsg { Text = text };
            m.Actions.AddRange(acts.Where(a => a != null));
            return m;
        }

        ChatMsg Hello()
        {
            return Msg("Я можу:\n• перевірити ПК повністю — «Що з моїм ПК?»;\n• пояснити, чому він шумить, гріється чи гальмує;\n• підказати, як заощадити світло й що увімкнути для ігор чи ШІ;\n• глянути захист, диски, пам'ять, збої й інтернет.\n\nПиши звичайними словами, наприклад: «чому так гуде кулер?»",
                Go("Відкрити «Огляд»", SecHome, 0));
        }

        ChatMsg Checkup()
        {
            var s = last;
            var good = new List<string>();
            var bad = new List<string>();
            var acts = new List<ChatAction>();
            if (!double.IsNaN(s.CpuTemp))
            {
                if (s.CpuTemp >= 85) { bad.Add("процесор гарячий — " + Deg0(s.CpuTemp)); acts.Add(SetModes("Увімкнути «Тихий»", "quiet")); }
                else good.Add("процесор " + Deg0(s.CpuTemp));
            }
            if (!double.IsNaN(s.GpuTemp))
            {
                if (s.GpuTemp >= 83) bad.Add("відеокарта гаряча — " + Deg0(s.GpuTemp));
                else good.Add("відеокарта " + Deg0(s.GpuTemp));
            }
            if (!double.IsNaN(s.MemTotal) && s.MemTotal > 0)
            {
                int pct = (int)Math.Round(100 * s.MemUsed / s.MemTotal);
                if (pct >= 85) { bad.Add("пам'ять майже заповнена — " + pct + "%"); acts.Add(Go("Що займає пам'ять", SecApps, 0)); }
                else good.Add("пам'ять " + pct + "%");
            }
            double total, free = FreeGb(out total);
            if (!double.IsNaN(free))
            {
                if (free < Math.Max(15, total * 0.1)) { bad.Add("на диску " + SysDrive() + " лишилось лише " + Math.Round(free) + " ГБ"); acts.Add(Go("Очистити диск", SecCare, 0)); }
                else good.Add("вільно " + Math.Round(free) + " ГБ на " + SysDrive());
            }
            if (diskState == 2) { bad.Add("один з дисків у поганому стані — збережи важливі файли"); acts.Add(Go("Стан дисків", SecSens, sensDisks)); }
            else if (diskState == 1) { bad.Add("диск варто перевірити"); acts.Add(Go("Стан дисків", SecSens, sensDisks)); }
            else if (diskState == 0) good.Add("диски в нормі");
            bool defBad = lastDefender != null && (lastDefender.RealTime == false || lastDefender.Firewall == false);
            if (defBad || secAlert[0]) { bad.Add("захист Windows вимкнений або неповний"); acts.Add(Go("Відкрити «Захист»", SecProtect, 0)); }
            else if (lastDefender != null) good.Add("захист увімкнений");
            if (secAlert[1]) { bad.Add("щось підозріло вантажить ПК у простої (схоже на майнер)"); acts.Add(Go("Перевірити майнери", SecProtect, 1)); }
            if (crashBlue > 0) { bad.Add("сині екрани за місяць: " + crashBlue); acts.Add(Go("Відкрити «Збої»", SecCare, 2)); }
            var v = Thermal.Analyze();
            if (v.Level == 2) { bad.Add("охолодження гірше, ніж було, — схоже, час почистити від пилу"); acts.Add(Go("Пил і охолодження", SecSens, sensDust)); }
            else if (v.Level == 1) bad.Add("температури поволі ростуть — глянь «Охолодження»");

            var sb = new StringBuilder();
            if (bad.Count == 0) sb.Append("Усе гаразд 👍\n");
            else sb.Append("Знайшов, на що варто звернути увагу:\n" + string.Join("\n", bad.Select(b => "• " + b)) + "\n");
            if (good.Count > 0) sb.Append("\nУ нормі: " + string.Join(", ", good) + ".");
            sb.Append("\nРежими: процесор — «" + Modes.Title(cpu.Current) + "»" + (gpu.Available ? ", відеокарта — «" + Modes.Title(gpu.Current) + "»" : "") + ".");
            if (acts.Count == 0) acts.Add(Go("Зробити звіт про ПК", SecHome, 2));
            return Msg(sb.ToString(), acts.Take(4).ToArray());
        }

        ChatMsg Noise()
        {
            var s = last;
            var top = TopCpu();
            var sb = new StringBuilder();
            sb.Append("Вентилятори крутяться швидше, коли щось вантажить процесор чи відеокарту і вони гріються.\n");
            if (!double.IsNaN(s.Fan)) sb.Append("\nЗараз кулер — " + Math.Round(s.Fan) + " об/хв");
            if (s.CpuLoad >= 0) sb.Append(", процесор завантажений на " + s.CpuLoad + "%");
            if (!double.IsNaN(s.CpuTemp)) sb.Append(", " + Deg0(s.CpuTemp));
            sb.Append(".");
            if (top != null && top.Cpu >= 15) sb.Append("\nНайбільше вантажить: " + top.Name + " (" + Math.Round(top.Cpu) + "%).");
            sb.Append("\n\nЩо допоможе:\n• режим «Тихий» — процесор без турбо-бусту, гріється й шумить менше, а швидкість майже та сама;\n• закрити програму, яка вантажить без потреби;\n• якщо шумить навіть у простої — почистити від пилу.");
            return Msg(sb.ToString(), SetModes("Увімкнути «Тихий»", "quiet"), SetModes("«Дуже тихий»", "silent"), Go("Послухати ПК", SecCalm, SubNoise), Go("Що вантажить", SecApps, 0));
        }

        ChatMsg Heat()
        {
            var s = last;
            var sb = new StringBuilder();
            sb.Append("Процесор: " + Deg0(s.CpuTemp) + (s.CpuLoad >= 0 ? " при навантаженні " + s.CpuLoad + "%" : ""));
            if (!double.IsNaN(s.GpuTemp)) sb.Append(" · відеокарта: " + Deg0(s.GpuTemp));
            sb.Append(".\n");
            double t = s.CpuTemp;
            if (double.IsNaN(t)) sb.Append("Температуру процесора не видно — для неї потрібен драйвер PawnIO (див. «Датчики»).");
            else if (t < 60) sb.Append("Це спокійна температура, хвилюватися нема чого.");
            else if (t < 80) sb.Append("Нормально для роботи під навантаженням.");
            else if (t < 90) sb.Append("Гарячувато. Якщо так постійно — варто увімкнути «Тихий» і глянути охолодження.");
            else sb.Append("Дуже гаряче! Процесор може скидати частоти. Увімкни «Тихий» і перевір, чи не забиті пилом радіатори.");
            var v = Thermal.Analyze();
            if (v.Level >= 1) sb.Append("\n\nЗа моїми замірами охолодження стало гіршим: " + v.Short + ".");
            var top = TopCpu();
            if (top != null && top.Cpu >= 20) sb.Append("\nЗараз найбільше гріє: " + top.Name + " (" + Math.Round(top.Cpu) + "% процесора).");
            return Msg(sb.ToString(), SetModes("Увімкнути «Тихий»", "quiet"), Go("Пил і охолодження", SecSens, sensDust), Go("Графік температур", SecSens, 0));
        }

        ChatMsg Slow()
        {
            var s = last;
            var lines = new List<string>();
            var acts = new List<ChatAction>();
            var top = TopCpu();
            if (s.CpuLoad >= 80) { lines.Add("процесор завантажений на " + s.CpuLoad + "%" + (top != null ? " — найбільше " + top.Name : "")); acts.Add(Go("Запущені програми", SecApps, 0)); }
            if (!double.IsNaN(s.MemTotal) && s.MemTotal > 0 && s.MemUsed / s.MemTotal >= 0.85)
            {
                var tm = TopMem();
                lines.Add("пам'ять майже вся зайнята" + (tm != null ? " — найбільше " + tm.Name + " (" + (tm.Mem / 1073741824.0).ToString("0.0") + " ГБ)" : ""));
            }
            double total, free = FreeGb(out total);
            if (!double.IsNaN(free) && free < 15) { lines.Add("мало місця на " + SysDrive() + " (" + Math.Round(free) + " ГБ) — Windows через це гальмує"); acts.Add(Go("Очистити диск", SecCare, 0)); }
            if (cpu.Current == "silent" || cpu.Current == "eco") { lines.Add("увімкнено «" + Modes.Title(cpu.Current) + "» — він навмисно обмежує процесор"); acts.Add(SetModes("Увімкнути «Звичайний»", "normal")); }
            if (!double.IsNaN(s.CpuTemp) && s.CpuTemp >= 90) lines.Add("процесор перегрівається й скидає частоти");
            if (crashApps > 0 && crashTop != null) lines.Add("програма «" + crashTop + "» часто вилітає чи зависає");
            var sb = new StringBuilder();
            if (lines.Count == 0) sb.Append("Зараз явних причин не бачу: процесор, пам'ять і диск у нормі.\nЯкщо гальмує в іграх — спробуй «Прискорений». Також глянь, що стартує разом з Windows.");
            else sb.Append("Що може гальмувати:\n" + string.Join("\n", lines.Select(l => "• " + l)));
            acts.Add(Go("Автозапуск", SecApps, 1));
            if (cpu.Current != "boost") acts.Add(SetModes("«Прискорений»", "boost"));
            return Msg(sb.ToString(), acts.Take(4).ToArray());
        }

        ChatMsg GameTips()
        {
            var stats = GameStats.All();
            var sb = new StringBuilder("Для ігор раджу «Прискорений»: турбо-буст на повну, відгук швидший. А автоматика може вмикати його сама, коли запускається гра.");
            if (runningGame != null) sb.Append("\n\nЗараз запущено: " + runningGame + ".");
            if (stats.Count > 0)
            {
                var hot = stats.OrderByDescending(g => g.Hottest).First();
                sb.Append("\nНайбільше ПК гріє «" + hot.Name + "».");
            }
            return Msg(sb.ToString(), SetModes("Увімкнути «Прискорений»", "boost"), Go("Автоматика для ігор", SecAuto, 0), Go("Графіка ігор", SecGames, 0), Go("Мої ігри", SecGames, 1));
        }

        ChatMsg EnergyTips()
        {
            double today = Energy.Day(DateTime.Today);
            var sb = new StringBuilder();
            double w = TotalW(last);
            if (w > 0) sb.Append("Зараз процесор і відеокарта беруть ≈" + Math.Round(w) + " Вт.");
            if (!double.IsNaN(today) && today > 0) sb.Append(" Сьогодні вже " + today.ToString("0.00") + " кВт·год ≈ " + (today * Energy.Tariff).ToString("0.00") + " ₴.");
            sb.Append("\n\nКоли вимкнули світло і ПК працює від батареї чи ДБЖ — натисни «Еко» вгорі: процесор до 50%, відеокарта на мінімумі, екран тьмяніший. Так ПК протримається помітно довше.");
            sb.Append("\nЩоб платити менше щодня, вистачить «Тихого»: різниця у швидкості ледь помітна, а споживання нижче.");
            return Msg(sb.ToString(), new ChatAction(ecoActive ? "Вимкнути «Еко»" : "Увімкнути «Еко»", () => { ToggleEco(); chat.Add(false, ecoActive ? "«Еко» увімкнено." : "«Еко» вимкнено."); }),
                SetModes("«Тихий»", "quiet"), Go("Скільки коштує", SecEnergy, 0));
        }

        ChatMsg SafetyTips()
        {
            var d = lastDefender;
            var lines = new List<string>();
            if (d == null) lines.Add("стан антивіруса ще перевіряю — відкрий «Захист», там усе видно");
            else
            {
                lines.Add("антивірус: " + d.Antivirus + (d.RealTime == false ? " — захист у реальному часі ВИМКНЕНИЙ" : ", працює"));
                if (d.Firewall == false) lines.Add("брандмауер вимкнений");
                if (d.SigAgeDays > 7) lines.Add("бази антивіруса старі (" + d.SigAgeDays + " дн.)");
            }
            if (secAlert[1]) lines.Add("є підозра на майнер — щось вантажить ПК, коли ти ним не користуєшся");
            if (secAlert[2]) lines.Add("незнайома програма виходить в інтернет");
            if (secAlert[3]) lines.Add("в автозапуску є щось нове чи підозріле");
            bool ok = !secAlert.Take(4).Any(a => a) && d != null && d.RealTime != false && d.Firewall != false;
            string head = ok ? "Виглядає безпечно 👍" : "Ось що бачу:";
            return Msg(head + "\n" + string.Join("\n", lines.Select(l => "• " + l)),
                Go("Антивірус", SecProtect, 0), Go("Майнери", SecProtect, 1), Go("Мережа", SecProtect, 2));
        }

        ChatMsg DiskTips()
        {
            double total, free = FreeGb(out total);
            var sb = new StringBuilder();
            if (!double.IsNaN(free)) sb.Append("На " + SysDrive() + " вільно " + Math.Round(free) + " ГБ з " + Math.Round(total) + " ГБ (" + Math.Round(100 * free / Math.Max(1, total)) + "%).");
            sb.Append(diskState == 0 ? "\nСтан дисків — у нормі." : diskState == 1 ? "\nОдин з дисків варто перевірити." : diskState == 2 ? "\nОдин з дисків у поганому стані — збережи важливі файли!" : "\nСтан дисків ще перевіряю.");
            if (!double.IsNaN(free) && free < Math.Max(20, total * 0.15)) sb.Append("\n\nМісця малувато: Windows і програми гальмують, коли диск майже повний. «Очищення» прибере тимчасові файли й кеш.");
            return Msg(sb.ToString(), Go("Очистити диск", SecCare, 0), Go("Стан дисків", SecSens, sensDisks));
        }

        ChatMsg MemTips()
        {
            var s = last;
            if (double.IsNaN(s.MemTotal) || s.MemTotal <= 0) return Msg("Дані про пам'ять ще не готові — спробуй за кілька секунд.");
            int pct = (int)Math.Round(100 * s.MemUsed / s.MemTotal);
            var tm = lastProcs.OrderByDescending(p => p.Mem).Take(3).ToList();
            var sb = new StringBuilder("Зайнято " + (s.MemUsed / 1073741824.0).ToString("0.0") + " з " + (s.MemTotal / 1073741824.0).ToString("0") + " ГБ (" + pct + "%).");
            if (tm.Count > 0) sb.Append("\nНайбільше пам'яті: " + string.Join(", ", tm.Select(p => p.Name + " (" + (p.Mem / 1073741824.0).ToString("0.0") + " ГБ)")) + ".");
            sb.Append(pct >= 85 ? "\n\nПам'яті майже не лишилось — закрий зайві вкладки браузера чи програми." : "\n\nПам'яті вистачає.");
            return Msg(sb.ToString(), Go("Запущені програми", SecApps, 0));
        }

        ChatMsg CrashTips()
        {
            if (crashBlue < 0) { LoadCrashes(false); return Msg("Читаю журнали Windows… Спитай ще раз за кілька секунд або відкрий «Збої».", Go("Відкрити «Збої»", SecCare, 2)); }
            var sb = new StringBuilder();
            sb.Append(crashBlue == 0 ? "Синіх екранів за останній місяць не було." : "Синіх екранів за місяць: " + crashBlue + ". У «Збоях» для кожного є пояснення, що могло статися.");
            if (crashApps > 0) sb.Append("\nПрограми вилітали чи зависали " + crashApps + " раз(и)" + (crashTop != null ? ", найчастіше «" + crashTop + "»" : "") + ".");
            else sb.Append("\nПрограми не вилітали.");
            return Msg(sb.ToString(), Go("Відкрити «Збої»", SecCare, 2), Go("Перевірити Windows", SecCare, 1));
        }

        ChatMsg NetTips()
        {
            return Msg("Швидкість інтернету, пінг і чи працює VPN — перевіряє «Догляд → Інтернет» (≈35 секунд). Які програми зараз в інтернеті — «Захист → Мережа». Поточну швидкість видно в «Датчиках».",
                Go("Перевірити швидкість", SecCare, 3), Go("Хто в інтернеті", SecProtect, 2), Go("Датчики", SecSens, 0));
        }

        ChatMsg AiTips()
        {
            bool on = gpu.Current == "ai" || gpu.WantRaw == "ai";
            string s = "Для локальних моделей (Ollama, LM Studio) є режим «ШІ»: відеокарта на 90% — відповіді майже такі ж швидкі, — а вентилятори крутяться примусово, щоб нічого не перегрілося. Коли модель завантажена, автоматика вмикає його сама.";
            if (runningAi != null) s += "\n\nЗараз працює: " + runningAi + ".";
            return Msg(s, new ChatAction(on ? "Вимкнути «ШІ»" : "Увімкнути «ШІ»", () => { ToggleAi(); chat.Add(false, "Готово."); }), Go("Автоматика", SecAuto, 0));
        }

        ChatMsg Unknown()
        {
            return Msg("Поки що я демо й не все розумію 🙂 Я знаю про: шум, температуру, швидкість роботи, ігри, світло й електрику, безпеку, диски, пам'ять, збої та інтернет. Спробуй спитати інакше або натисни питання нижче.",
                new ChatAction("Перевірити все", () => Ask("Що з моїм ПК?")));
        }
    }
}
