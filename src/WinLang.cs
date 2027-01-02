// Тихий ПК — мова всієї Windows: завантажити мовний пакет засобами самої Windows і зробити його мовою меню та вікон.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace TyhyiPK
{
    class LangDef { public string Tag, Name, Native; }

    static class WinLang
    {
        // Лише мови з повним пакетом: решту Windows перекладає частково й не дає ставити командою.
        public static readonly LangDef[] All = Parse(
            "uk-UA|Українська|Українська;en-US|Англійська (США)|English (United States);en-GB|Англійська (Британія)|English (United Kingdom);" +
            "pl-PL|Польська|Polski;de-DE|Німецька|Deutsch;fr-FR|Французька|Français;es-ES|Іспанська|Español;it-IT|Італійська|Italiano;" +
            "pt-PT|Португальська|Português;pt-BR|Португальська (Бразилія)|Português (Brasil);es-MX|Іспанська (Мексика)|Español (México);fr-CA|Французька (Канада)|Français (Canada);" +
            "cs-CZ|Чеська|Čeština;sk-SK|Словацька|Slovenčina;ro-RO|Румунська|Română;hu-HU|Угорська|Magyar;bg-BG|Болгарська|Български;" +
            "lt-LT|Литовська|Lietuvių;lv-LV|Латиська|Latviešu;et-EE|Естонська|Eesti;fi-FI|Фінська|Suomi;sv-SE|Шведська|Svenska;nb-NO|Норвезька|Norsk bokmål;da-DK|Данська|Dansk;" +
            "nl-NL|Нідерландська|Nederlands;el-GR|Грецька|Ελληνικά;tr-TR|Турецька|Türkçe;hr-HR|Хорватська|Hrvatski;sr-Latn-RS|Сербська|Srpski;sl-SI|Словенська|Slovenščina;" +
            "ca-ES|Каталонська|Català;eu-ES|Баскська|Euskara;gl-ES|Галісійська|Galego;he-IL|Іврит|עברית;ar-SA|Арабська|العربية;" +
            "ja-JP|Японська|日本語;ko-KR|Корейська|한국어;zh-CN|Китайська (спрощена)|中文(简体);zh-TW|Китайська (традиційна)|中文(繁體);" +
            "th-TH|Тайська|ไทย;vi-VN|В'єтнамська|Tiếng Việt;id-ID|Індонезійська|Indonesia;ru-RU|Російська|Русский");

        static LangDef[] Parse(string s) { return s.Split(';').Select(x => x.Split('|')).Select(p => new LangDef { Tag = p[0], Name = p[1], Native = p[2] }).ToArray(); }

        public static LangDef Get(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            return All.FirstOrDefault(l => string.Equals(l.Tag, tag, StringComparison.OrdinalIgnoreCase))
                ?? All.FirstOrDefault(l => l.Tag.StartsWith(tag.Split('-')[0] + "-", StringComparison.OrdinalIgnoreCase));
        }
        public static string NameOf(string tag) { var l = Get(tag); return l != null ? char.ToLower(l.Name[0]) + l.Name.Substring(1) : tag; }

        [DllImport("kernel32.dll")]
        static extern ushort GetUserDefaultUILanguage();

        // Мова, якою Windows говорить у цьому сеансі.
        // Після зміни Windows одразу називає нову мову, хоча вікна до наступного входу ще старі, тож запам'ятовуємо її на старті.
        static string session;
        public static string Current() { return session ?? (session = ReadSession()); }

        static string Reg(RegistryKey root, string path, string name)
        {
            try { using (var k = root.OpenSubKey(path)) { var v = k == null ? null : k.GetValue(name) as string[]; return v != null && v.Length > 0 && v[0] != "" ? v[0] : null; } }
            catch { return null; }
        }

        static long Boot() { return DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond - (uint)Environment.TickCount / 1000; }
        public static void RememberSession() { Settings.Set("LangWas", Current() + "|" + Boot()); }

        static string ReadSession()
        {
            const string D = @"Control Panel\Desktop";
            if (Reg(Registry.CurrentUser, D, "PreferredUILanguagesPending") != null)
            {
                // Мову вже змінили, але ще не виходили з Windows.
                // Після перезапуску програми в тому самому сеансі пам'ятаємо, якою мовою Windows стартувала.
                var was = Settings.Get("LangWas", "").Split('|');
                long boot;
                if (was.Length == 2 && Get(was[0]) != null && long.TryParse(was[1], out boot) && Math.Abs(boot - Boot()) < 300) return was[0];
                var l = Get(Reg(Registry.CurrentUser, D, "PreferredUILanguages") ?? Reg(Registry.CurrentUser, D + "\\MuiCached", "MachinePreferredUILanguages"));
                if (l != null) return l.Tag;
            }
            try { return new CultureInfo(GetUserDefaultUILanguage()).Name; }
            catch { return CultureInfo.InstalledUICulture.Name; }
        }

        // Мова, яка ввімкнеться після наступного входу (null — без змін).
        public static string Pending()
        {
            string v = Reg(Registry.CurrentUser, @"Control Panel\Desktop", "PreferredUILanguagesPending");
            return v != null && !string.Equals(v, Current(), StringComparison.OrdinalIgnoreCase) ? v : null;
        }

        public static HashSet<string> Installed()
        {
            var h = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Current() };
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\MUI\UILanguages"))
                    if (k != null) foreach (string n in k.GetSubKeyNames()) h.Add(n);
            }
            catch { }
            return h;
        }

        // «Single Language» — видання Windows, яке Microsoft продає рівно з однією мовою.
        public static bool SingleLanguage
        {
            get
            {
                try { return ((Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID", "") as string) ?? "").StartsWith("CoreSingleLanguage", StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
            }
        }

        static bool IsArm
        {
            get
            {
                try { return (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment", "PROCESSOR_ARCHITECTURE", "") as string) == "ARM64"; }
                catch { return false; }
            }
        }

        static string PsDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell\\v1.0"); } }

        // Команда завантаження мов є у Windows 11; у Windows 10 її зазвичай немає.
        public static bool CanDownload { get { return Directory.Exists(Path.Combine(PsDir, "Modules\\LanguagePackManagement")); } }

        static string Script(string tag, bool install, string culture, string drop)
        {
            return string.Join("\n", new[]
            {
                "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';$t='" + tag + "'",
                "function S($x){try{[Console]::Out.WriteLine($x);[Console]::Out.Flush()}catch{}}",
                "try{",
                // Клавіатури запам'ятовуємо до встановлення: розкладка за замовчуванням має лишитися, інакше пароль при вході не набереться.
                "$old=Get-WinUserLanguageList;$kb=$null;if($old.Count -and $old[0].InputMethodTips.Count){$kb=$old[0].InputMethodTips[0]};$ov=Get-WinDefaultInputMethodOverride;if($ov){$kb=$ov.InputMethodTip}",
                // Ставимо навіть тоді, коли мова вже є: так Windows довантажує те, чого бракує, і не лишає суміші двох мов.
                install ? "S 'STEP install';try{Install-Language $t -CopyToSettings|Out-Null}catch{Install-Language $t -ExcludeFeatures -CopyToSettings|Out-Null}" : "",
                install ? "$p=Get-InstalledLanguage $t;if(-not $p -or \"$($p.LanguagePacks)\" -match '^(None)?$'){throw 'Language pack is not installed'}" : "",
                "S 'STEP apply'",
                "$n=New-WinUserLanguageList $t;$tag=$n[0].LanguageTag",
                "$h=@($old|?{$_.LanguageTag -eq $tag});if($h.Count){$n.Clear();$n.Add($h[0])}",
                // Друга мова — англійська: нею говоритимуть програми, які не знають вибраної.
                "if($tag -notlike 'en*'){$e=@($old|?{$_.LanguageTag -like 'en*'});if($e.Count){$n.Add($e[0])}else{$e=New-WinUserLanguageList en-US;$n.Add($e[0])}}",
                "foreach($l in $old){if(@($n|%{$_.LanguageTag}) -notcontains $l.LanguageTag){$n.Add($l)}}",
                // Попередню мову, яку теж поставила програма, прибираємо разом із розкладкою.
                drop != null ? "$x=" + Tags(drop) + ";$r=@($n|?{$x -notcontains $_.LanguageTag});$n.Clear();foreach($l in $r){$n.Add($l)}" : "",
                "$tips=@($n|%{$_.InputMethodTips});if($kb -and $tips -notcontains $kb){$kb=@($n|?{$_.LanguageTag -like 'en*'})[0].InputMethodTips[0]}",
                "Set-WinUserLanguageList $n -Force",
                "if($kb){try{Set-WinDefaultInputMethodOverride -InputTip $kb}catch{}}",
                "Set-WinUILanguageOverride $t",
                culture != null ? "try{Set-Culture '" + culture + "'}catch{}" : "",
                "try{Set-SystemPreferredUILanguage $t|Out-Null}catch{}",
                // Екран входу, системні записи й нові користувачі.
                "try{Copy-UserInternationalSettingsToSystem -WelcomeScreen $true -NewUser $true}catch{}",
                // Оновлення Windows і програми з Магазину теж мають довантажити свої переклади.
                "try{(New-Object -ComObject Microsoft.Update.AutoUpdate).DetectNow()}catch{}",
                "try{Get-CimInstance -Namespace root\\cimv2\\mdm\\dmmap -ClassName MDM_EnterpriseModernAppManagement_AppManagement01|Invoke-CimMethod -MethodName UpdateScanMethod|Out-Null}catch{}",
                "S 'STEP done'",
                "}catch{S('ERR '+[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($_.Exception.Message)));exit 1}",
            }.Where(x => x != ""));
        }

        static ProcessStartInfo PsInfo(string script)
        {
            string exe = Path.Combine(PsDir, "powershell.exe"),
                args = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            // На ПК з ARM ця програма працює через емуляцію, а модуль мов вантажиться лише в «рідний» PowerShell.
            if (IsArm) { args = "/d /c start \"\" /b /wait /machine arm64 \"" + exe + "\" " + args; exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"); }
            return new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        }

        // Скільки мегабайтів Windows уже завантажила. Відсотків вона не повідомляє, тож питаємо службу доставки оновлень.
        // Спостерігач сам зупиняється, коли running стає false або коли закрилася програма.
        public static void Watch(Func<bool> running, Action<double> mb)
        {
            string script = string.Join("\n", new[]
            {
                "$ErrorActionPreference='SilentlyContinue';$b=@{};$m=@{};$first=$true;$me=" + Process.GetCurrentProcess().Id,
                "while(Get-Process -Id $me){",
                "foreach($d in @(Get-DeliveryOptimizationStatus)){$k=[string]$d.FileId;$v=[double]$d.TotalBytesDownloaded;if($k){if(-not $b.ContainsKey($k)){$b[$k]=$(if($first){$v}else{0});$m[$k]=$v};if($v -gt $m[$k]){$m[$k]=$v}}}",
                "$first=$false;$s=0;foreach($k in $m.Keys){$s+=$m[$k]-$b[$k]}",
                "[Console]::Out.WriteLine('MB '+[string][long]($s/1MB));[Console]::Out.Flush();Start-Sleep 3}",
            });
            try
            {
                using (var p = Process.Start(PsInfo(script)))
                {
                    string line;
                    while (running() && (line = p.StandardOutput.ReadLine()) != null)
                    {
                        long v;
                        if (line.StartsWith("MB ") && long.TryParse(line.Substring(3), out v)) mb(v);
                    }
                    try { if (!p.HasExited) Tool.Run(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "taskkill.exe"), "/t /f /pid " + p.Id, out line, 5000); } catch { }
                }
            }
            catch { }
        }

        // Приблизна частка: половина — за завантаженим (повний пакет близько 650 МБ), половина — за часом. До кінця не доходить, доки Windows не скаже «готово».
        public static double Progress(double mb, double sec, bool apply)
        {
            if (apply) return 0.97;
            double time = 1 - Math.Exp(-sec / 480), load = mb > 0 ? Math.Min(1, mb / 650) : time;
            return Math.Min(0.95, 0.5 * load + 0.5 * time);
        }

        // Виконується у фоні. step: install → apply. Повертає null або текст помилки.
        public static string Apply(string tag, bool install, string culture, string drop, Action<string> step)
        {
            if (!Known(tag) || drop != null && !Known(drop)) return "Невідома мова.";
            return RunSteps(Script(tag, install, culture, drop), step);
        }

        // Прибрати мову: розкладку, запис у списку мов і сам пакет.
        public static string Remove(string tag, Action<string> step)
        {
            if (!Known(tag)) return "Невідома мова.";
            return RunSteps(string.Join("\n", new[]
            {
                "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';$t='" + tag + "'",
                "function S($x){try{[Console]::Out.WriteLine($x);[Console]::Out.Flush()}catch{}}",
                "try{",
                "$o=Get-WinUserLanguageList;$x=" + Tags(tag) + ";$n=@($o|?{$x -notcontains $_.LanguageTag})",
                "if($n.Count -and $n.Count -lt $o.Count){$k=New-WinUserLanguageList en-US;$k.Clear();foreach($l in $n){$k.Add($l)}",
                "$d=Get-WinDefaultInputMethodOverride;$tips=@($n|%{$_.InputMethodTips});Set-WinUserLanguageList $k -Force",
                "if($d -and $tips -notcontains $d.InputMethodTip -and $tips.Count){Set-WinDefaultInputMethodOverride -InputTip $tips[0]}",
                "try{Copy-UserInternationalSettingsToSystem -WelcomeScreen $true -NewUser $true}catch{}}",
                "if((Get-Command Uninstall-Language -ErrorAction SilentlyContinue) -and (Get-InstalledLanguage $t)){Uninstall-Language $t|Out-Null}",
                "S 'STEP done'",
                "}catch{S('ERR '+[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($_.Exception.Message)));exit 1}",
            }), step);
        }

        static bool Known(string tag) { return Get(tag) != null && Get(tag).Tag == tag; }

        // Windows записує ту саму мову по-різному: ru-RU чи ru, zh-CN чи zh-Hans-CN.
        static string[] Variants(string tag)
        {
            return tag == "zh-CN" ? new[] { tag, "zh-Hans-CN", "zh-Hans" } : tag == "zh-TW" ? new[] { tag, "zh-Hant-TW", "zh-Hant" }
                : tag == "en-US" || tag == "en-GB" || tag == "pt-BR" || tag == "es-MX" || tag == "fr-CA" ? new[] { tag } : new[] { tag, tag.Split('-')[0] };
        }
        static string Tags(string tag) { return "@('" + string.Join("','", Variants(tag)) + "')"; }

        // Чи є мова серед розкладок користувача.
        public static bool InList(string tag)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\International\User Profile"))
                {
                    var v = k == null ? null : k.GetValue("Languages") as string[];
                    return v != null && v.Any(x => Variants(tag).Contains(x, StringComparer.OrdinalIgnoreCase));
                }
            }
            catch { return false; }
        }

        static string RunSteps(string script, Action<string> step)
        {
            string err = null;
            bool done = false;
            try
            {
                using (var p = Process.Start(PsInfo(script)))
                {
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        if (line == "STEP done") done = true;
                        else if (line.StartsWith("STEP ")) step(line.Substring(5));
                        else if (line.StartsWith("ERR ")) try { err = Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(4))); } catch { err = "невідома помилка"; }
                    }
                    p.WaitForExit();
                }
            }
            catch (Exception ex) { return ex.Message; }
            return done ? null : err ?? "Windows не закінчила зміну мови.";
        }

        public static string Test()
        {
            if (All.Length != 43 || All.Select(l => l.Tag).Distinct().Count() != 43) return "мов " + All.Length;
            foreach (var l in All) if (string.IsNullOrEmpty(l.Name) || string.IsNullOrEmpty(l.Native) || Get(l.Tag) != l) return l.Tag;
            if (Convert.ToBase64String(Encoding.Unicode.GetBytes(Script("sr-Latn-RS", true, "sr-Latn-RS", "zh-CN"))).Length > 7800) return "задовга команда";
            if (Progress(0, 0, false) != 0 || Progress(5000, 99999, false) > 0.951 || Progress(300, 300, false) <= Progress(200, 200, false)) return "хід завантаження";
            return Get("de-AT").Tag == "de-DE" ? null : "de-AT";
        }
    }
}
