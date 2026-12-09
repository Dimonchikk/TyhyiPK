// Тихий ПК — додаткові пункти очищення: кеш шейдерів, мініатюр, програм, розробника, лаунчерів, журнали Windows,
// залишки драйверів, дампи пам'яті, а також велике з попередженням: стара Windows, сховище компонентів, файл глибокого сну,
// залишки оновлень, старі точки відновлення й старі інсталятори в «Завантаженнях». Плюс моделі Ollama (файли моделей на дисках — AiModels.cs).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace TyhyiPK
{
    static partial class Cleaner
    {
        static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        static string LocalLow { get { return Path.Combine(Path.GetDirectoryName(Local) ?? Local, "LocalLow"); } }
        static string SysRoot { get { return Storage.Root; } }

        static bool Matches(FileInfo f, string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return true;
            // Кілька масок через «|»: «*.exe|*.msi».
            if (pattern.IndexOf('|') >= 0) return pattern.Split('|').Any(x => Matches(f, x));
            // Маска виду «префікс*.розширення».
            int star = pattern.IndexOf('*');
            string pre = star >= 0 ? pattern.Substring(0, star) : pattern, post = star >= 0 ? pattern.Substring(star + 1) : "";
            string n = f.Name;
            return n.StartsWith(pre, StringComparison.OrdinalIgnoreCase) && n.EndsWith(post, StringComparison.OrdinalIgnoreCase);
        }

        static List<string> Existing(params string[] dirs) { return dirs.Where(Directory.Exists).ToList(); }

        static void AddMore(List<CleanTarget> list)
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            var sh = new CleanTarget { Key = "shaders", Title = "Кеш шейдерів відеокарти", Sub = "DirectX, NVIDIA, AMD · гра може трохи підлагувати на старті" };
            sh.Dirs.AddRange(Existing(Path.Combine(Local, "D3DSCache"), Path.Combine(Local, "NVIDIA\\DXCache"), Path.Combine(Local, "NVIDIA\\GLCache"),
                Path.Combine(LocalLow, "NVIDIA\\PerDriverVersion\\DXCache"), Path.Combine(Local, "AMD\\DxCache"), Path.Combine(Local, "AMD\\GLCache"),
                Path.Combine(Local, "AMD\\DxcCache"), Path.Combine(pd, "NVIDIA Corporation\\NV_Cache"), Path.Combine(SteamDir(), "steamapps\\shadercache")));
            list.Add(sh);

            list.Add(new CleanTarget { Key = "thumbs", Title = "Кеш мініатюр Провідника", Sub = "картинки-прев'ю файлів · Windows сама перебудує",
                Pattern = "thumbcache_*.db", Dirs = { Path.Combine(Local, "Microsoft\\Windows\\Explorer") } });

            list.Add(new CleanTarget { Key = "delivery", Title = "Оптимізація доставки", Sub = "копії оновлень Windows для роздачі іншим ПК",
                Dirs = { Path.Combine(win, "ServiceProfiles\\NetworkService\\AppData\\Local\\Microsoft\\Windows\\DeliveryOptimization\\Cache"),
                         Path.Combine(win, "SoftwareDistribution\\DeliveryOptimization") } });

            list.Add(new CleanTarget { Key = "logs", Title = "Журнали Windows", Sub = "старі звіти встановлення й оновлень (старші за тиждень)", MinAgeHours = 24 * 7,
                Dirs = { Path.Combine(win, "Logs\\CBS"), Path.Combine(win, "Logs\\DISM"), Path.Combine(win, "Logs\\MoSetup"), Path.Combine(win, "Panther") } });

            var apps = new CleanTarget { Key = "apps", Title = "Кеш програм", Sub = "Discord, Telegram, Spotify, Steam, Teams, VS Code" };
            foreach (string a in new[] { "discord", "discordptb", "Code", "Microsoft\\Teams", "Slack" })
                foreach (string c in new[] { "Cache", "Code Cache", "GPUCache", "CachedData", "Service Worker\\CacheStorage" })
                    apps.Dirs.Add(Path.Combine(Roaming, a, c));
            apps.Dirs.Add(Path.Combine(Roaming, "Telegram Desktop\\tdata\\user_data\\cache"));
            apps.Dirs.Add(Path.Combine(Roaming, "Telegram Desktop\\tdata\\user_data\\media_cache"));
            apps.Dirs.Add(Path.Combine(Local, "Spotify\\Data"));
            apps.Dirs.Add(Path.Combine(Local, "Steam\\htmlcache"));
            // Spotify з Microsoft Store тримає кеш пісень у папці пакета.
            try
            {
                string pk = Path.Combine(Local, "Packages");
                if (Directory.Exists(pk))
                    foreach (string sp in Directory.GetDirectories(pk, "SpotifyAB.SpotifyMusic_*"))
                        apps.Dirs.Add(Path.Combine(sp, "LocalCache\\Spotify\\Data"));
            }
            catch { }
            apps.Dirs = apps.Dirs.Where(Directory.Exists).ToList();
            list.Add(apps);

            var dev = new CleanTarget { Key = "dev", Title = "Кеш розробника", Sub = "npm, pip, NuGet, Gradle, Maven, Cargo, Go, Unreal, Unity · завантажаться знову" };
            dev.Dirs.AddRange(Existing(Path.Combine(Local, "npm-cache"), Path.Combine(Roaming, "npm-cache"), Path.Combine(Local, "pip\\cache"),
                Path.Combine(Local, "Yarn\\Cache"), Path.Combine(Local, "Yarn\\Berry\\cache"), Path.Combine(Local, "pnpm-cache"), Path.Combine(Local, "pnpm\\store"),
                Path.Combine(Local, "NuGet\\v3-cache"), Path.Combine(Local, "NuGet\\Cache"), Path.Combine(home, ".gradle\\caches"),
                Path.Combine(home, ".m2\\repository"), Path.Combine(home, ".cargo\\registry\\cache"), Path.Combine(Local, "go-build"),
                Path.Combine(Local, "Composer"), Path.Combine(home, ".bun\\install\\cache"), Path.Combine(home, ".nuget\\packages"),
                Path.Combine(Local, "UnrealEngine\\Common\\DerivedDataCache"), Path.Combine(Local, "Unity\\cache")));
            list.Add(dev);

            // Розпаковані інсталятори драйверів: драйвер уже встановлено, файли лишилися.
            list.Add(new CleanTarget { Key = "drivers", Title = "Залишки інсталяторів драйверів", Sub = "AMD, NVIDIA · розпаковані файли, драйвер уже встановлено",
                Dirs = Existing(Path.Combine(SysRoot, "AMD"), Path.Combine(SysRoot, "NVIDIA"), Path.Combine(pd, "NVIDIA Corporation\\Downloader")) });

            // Дампи пам'яті після синіх екранів (вкладка «Збої» читає журнал, а не ці файли).
            var dumps = new CleanTarget { Key = "dumps", Title = "Дампи пам'яті Windows", Sub = "знімки пам'яті після синіх екранів · можуть займати гігабайти",
                Dirs = Existing(Path.Combine(win, "Minidump"), Path.Combine(win, "LiveKernelReports")) };
            dumps.FilesToo.Add(Path.Combine(win, "MEMORY.DMP"));
            list.Add(dumps);

            // Лаунчери ігор: веб-кеш, журнали, звіти про збої. Ігри й збереження — в інших папках.
            var gl = new CleanTarget { Key = "launchers", Title = "Кеш ігрових лаунчерів", Sub = "Steam, Epic, Battle.net, GOG, EA · ігри й збереження не зачіпаються" };
            string steam = SteamDir();
            gl.Dirs.AddRange(new[] { Path.Combine(steam, "appcache\\httpcache"), Path.Combine(steam, "depotcache"), Path.Combine(steam, "logs"), Path.Combine(steam, "dumps") });
            string epic = Path.Combine(Local, "EpicGamesLauncher\\Saved");
            try { if (Directory.Exists(epic)) gl.Dirs.AddRange(Directory.GetDirectories(epic, "webcache*")); } catch { }
            gl.Dirs.Add(Path.Combine(epic, "Logs"));
            gl.Dirs.AddRange(new[] { Path.Combine(Local, "Battle.net\\Cache"), Path.Combine(Local, "Battle.net\\BrowserCache"),
                Path.Combine(pd, "GOG.com\\Galaxy\\webcache"), Path.Combine(pd, "Epic\\EpicGamesLauncher\\VaultCache"),
                Path.Combine(pd, "Battle.net\\Agent\\data\\cache"), Path.Combine(Local, "Electronic Arts\\EA Desktop\\CEF\\BrowserCache") });
            gl.Dirs = gl.Dirs.Where(Directory.Exists).ToList();
            list.Add(gl);

            // Кеш відеоредакторів: перераховується сам, коли знову відкриєш проєкт.
            var media = new CleanTarget { Key = "media", Title = "Кеш відеоредакторів", Sub = "Premiere, After Effects, CapCut · проєкти й відео не зачіпаються" };
            media.Dirs.AddRange(Existing(Path.Combine(Roaming, "Adobe\\Common\\Media Cache Files"), Path.Combine(Roaming, "Adobe\\Common\\Media Cache"),
                Path.Combine(Roaming, "Adobe\\Common\\Peak Files"), Path.Combine(Local, "Adobe\\Common\\Media Cache Files"),
                Path.Combine(Local, "CapCut\\User Data\\Cache"), Path.Combine(Local, "JianyingPro\\User Data\\Cache")));
            list.Add(media);

            // Інтернет-кеш Windows і тимчасові файли застосунків із Microsoft Store.
            var wc = new CleanTarget { Key = "wincache", Title = "Кеш Windows і застосунків Store", Sub = "інтернет-кеш Windows, тимчасові файли застосунків", MinAgeHours = 24 };
            wc.Dirs.Add(Path.Combine(Local, "Microsoft\\Windows\\INetCache"));
            try
            {
                string pk = Path.Combine(Local, "Packages");
                if (Directory.Exists(pk))
                    foreach (string app in Directory.GetDirectories(pk))
                    {
                        wc.Dirs.Add(Path.Combine(app, "AC\\INetCache"));
                        wc.Dirs.Add(Path.Combine(app, "AC\\Temp"));
                    }
            }
            catch { }
            wc.Dirs = wc.Dirs.Where(Directory.Exists).ToList();
            list.Add(wc);

            // ── Велике, з попередженням ──
            string old = Path.Combine(SysRoot, "Windows.old");
            list.Add(new CleanTarget
            {
                Key = "winold", Big = true, Checked = false, Title = "Стара Windows (Windows.old)", Sub = "після великого оновлення · відкотити Windows уже не вийде",
                Dirs = { old },
                Warn = "Після видалення Windows.old повернутися на попередню версію Windows уже не вийде.",
                Custom = () => RemoveProtected(old),
            });
            list.Add(new CleanTarget
            {
                Key = "winsxs", Big = true, Checked = false, UnknownSize = true, Title = "Сховище компонентів Windows (WinSxS)", Sub = "старі версії системних файлів · займе кілька хвилин",
                Warn = "Windows прибере старі версії оновлень. Це займе кілька хвилин, а встановлені оновлення після цього вже не можна буде видалити.",
                SizeOf = () => 0,
                Custom = () => FreedBy(() => RunHidden("dism.exe", "/Online /Cleanup-Image /StartComponentCleanup", 1800)),
            });
            string hib = Path.Combine(SysRoot, "hiberfil.sys");
            list.Add(new CleanTarget
            {
                Key = "hiber", Big = true, Checked = false, Title = "Файл глибокого сну (hiberfil.sys)", Sub = "вимкне гібернацію й «швидкий запуск»",
                Warn = "Вимкнуться гібернація й «швидкий запуск». Звичайний сон працюватиме. Повернути можна командою powercfg /h on.",
                SizeOf = () => { try { var f = new FileInfo(hib); return f.Exists ? f.Length : 0; } catch { return 0; } },
                Custom = () => FreedBy(() => RunHidden("powercfg.exe", "/h off", 60)),
            });

            // Тимчасові папки встановлення великих оновлень Windows і «Помічника оновлення».
            var up = Existing(Path.Combine(SysRoot, "$WINDOWS.~BT"), Path.Combine(SysRoot, "$Windows.~WS"), Path.Combine(SysRoot, "$GetCurrent"),
                Path.Combine(SysRoot, "ESD\\Windows"), Path.Combine(SysRoot, "Windows10Upgrade"));
            list.Add(new CleanTarget
            {
                Key = "upgrade", Big = true, Checked = false, Title = "Залишки встановлення оновлень Windows", Sub = "$WINDOWS.~BT, ESD, Windows10Upgrade · не чисти посеред оновлення",
                Dirs = up,
                Warn = "Видалю тимчасові папки встановлення великих оновлень Windows. Не роби цього, поки оновлення ще встановлюється або чекає перезавантаження.",
                Custom = () => up.Sum(d => RemoveProtected(d)),
            });

            list.Add(new CleanTarget
            {
                Key = "restore", Big = true, Checked = false, Title = "Старі точки відновлення", Sub = "залишу лише найновішу · місце, яке займають усі",
                Warn = "Усі точки відновлення, крім найновішої, буде видалено. Відкотити систему можна буде лише до останньої точки.",
                SizeOf = ShadowBytes,
                Custom = () => FreedBy(DeleteOldShadows),
            });

            // Кеш інсталятора Visual Studio: копії пакетів для «Виправити». Visual Studio завантажить їх знову, якщо знадобляться.
            list.Add(new CleanTarget
            {
                Key = "vspkg", Big = true, Checked = false, Title = "Кеш інсталятора Visual Studio", Sub = "копії пакетів VS · завантажаться знову, якщо треба",
                Dirs = Existing(Path.Combine(pd, "Microsoft\\VisualStudio\\Packages")),
                Warn = "Видалю копії пакетів Visual Studio. Сама Visual Studio працюватиме, а для «Змінити» чи «Виправити» інсталятор завантажить потрібне з інтернету.",
            });
            // Базові копії оновлень програм (Office тощо). Windows дістане їх з інсталятора, якщо знадобиться.
            list.Add(new CleanTarget
            {
                Key = "patchcache", Big = true, Checked = false, Title = "Кеш виправлень Windows Installer", Sub = "$PatchCache$ · копії файлів для видалення оновлень програм",
                Dirs = Existing(Path.Combine(win, "Installer\\$PatchCache$")),
                Warn = "Видалю резервні копії з $PatchCache$. Програми працюватимуть, але під час видалення їх оновлень Windows може попросити оригінальний інсталятор.",
            });
            // Зарезервоване сховище: Windows тримає ~7 ГБ під оновлення.
            list.Add(new CleanTarget
            {
                Key = "reserved", Big = true, Checked = false, UnknownSize = true, Title = "Зарезервоване сховище Windows", Sub = "місце, яке Windows тримає під оновлення · зазвичай ~7 ГБ",
                Warn = "Windows перестане тримати запас місця під оновлення. Якщо диск буде майже повний, велике оновлення може не встановитися. Повернути: DISM /Online /Set-ReservedStorageState /State:Enabled.",
                SizeOf = () => 0,
                Custom = () => FreedBy(() => RunHidden("dism.exe", "/Online /Set-ReservedStorageState /State:Disabled", 300)),
            });

            // Старі інсталятори в «Завантаженнях»: лише .exe і .msi у самій папці, старші за місяць.
            list.Add(new CleanTarget
            {
                Key = "downloads", Big = true, Checked = false, TopOnly = true, MinAgeHours = 24 * 30, Pattern = "*.exe|*.msi",
                Title = "Старі інсталятори в «Завантаженнях»", Sub = ".exe і .msi, старші за місяць · підпапки не зачіпаю",
                Dirs = Existing(Path.Combine(home, "Downloads")),
                Warn = "Видалю назавжди (не в Кошик) файли .exe і .msi із «Завантажень», старші за місяць. Якщо серед них є потрібні — спершу перенеси їх в інше місце.",
            });
        }

        // ── Найбільші папки даних програм (AppData, ProgramData, .cache): лише показати, видаляє користувач сам ──
        public class BigDir { public string Name, Path; public long Bytes; }
        static readonly string[] Containers = { "Microsoft", "Packages", "Google", "Mozilla", "Adobe", "JetBrains", "Apple", "Apple Computer", "NVIDIA Corporation", "Epic", "Programs" };

        public static List<BigDir> BigFolders()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            var roots = new[] { new[] { Local, "Local" }, new[] { Roaming, "Roaming" }, new[] { LocalLow, "LocalLow" },
                new[] { pd, "ProgramData" }, new[] { Path.Combine(home, ".cache"), ".cache" } };
            var res = new List<BigDir>();
            foreach (var r in roots)
            {
                if (!Directory.Exists(r[0])) continue;
                string[] subs;
                try { subs = Directory.GetDirectories(r[0]); } catch { continue; }
                foreach (string d in subs)
                {
                    string name = Path.GetFileName(d);
                    if (name.Equals("Temp", StringComparison.OrdinalIgnoreCase)) continue;   // це вже «Тимчасові файли»
                    // Папки-«контейнери» (Microsoft, Packages…) розкладаємо на рівень глибше, щоб було видно конкретну програму.
                    if (Containers.Contains(name, StringComparer.OrdinalIgnoreCase))
                    {
                        string[] inner;
                        try { inner = Directory.GetDirectories(d); } catch { continue; }
                        foreach (string i in inner) Add(res, i, r[1] + "\\" + name + "\\" + Pretty(Path.GetFileName(i)));
                    }
                    else Add(res, d, r[1] + "\\" + name);
                }
            }
            return res.Where(b => b.Bytes >= (200L << 20)).OrderByDescending(b => b.Bytes).Take(8).ToList();
        }

        static void Add(List<BigDir> res, string dir, string name)
        {
            try { if ((new DirectoryInfo(dir).Attributes & FileAttributes.ReparsePoint) != 0) return; } catch { return; }
            long sum = 0;
            foreach (var f in Files(dir)) { try { sum += f.Length; } catch { } }
            res.Add(new BigDir { Name = name, Path = dir, Bytes = sum });
        }

        // «Microsoft.WindowsTerminal_8wekyb3d8bbwe» → «Microsoft.WindowsTerminal».
        static string Pretty(string n)
        {
            int u = n.LastIndexOf('_');
            return u > 0 && n.Length - u == 14 ? n.Substring(0, u) : n;
        }

        static string SteamDir()
        {
            try
            {
                var v = Microsoft.Win32.Registry.GetValue("HKEY_CURRENT_USER\\Software\\Valve\\Steam", "SteamPath", null) as string;
                if (!string.IsNullOrEmpty(v)) return Path.GetFullPath(v.Replace('/', '\\'));
            }
            catch { }
            string pf = Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            return Path.Combine(pf, "Steam");
        }

        // ── Точки відновлення (тіньові копії) через WMI ──
        static long ShadowBytes()
        {
            long sum = 0;
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher("SELECT UsedSpace FROM Win32_ShadowStorage"))
                    foreach (System.Management.ManagementObject o in s.Get())
                        using (o) sum += Convert.ToInt64(o["UsedSpace"]);
            }
            catch { }
            return sum;
        }

        static void DeleteOldShadows()
        {
            try
            {
                var all = new List<System.Management.ManagementObject>();
                using (var s = new System.Management.ManagementObjectSearcher("SELECT ID, InstallDate FROM Win32_ShadowCopy"))
                    foreach (System.Management.ManagementObject o in s.Get()) all.Add(o);
                // Дата у форматі DMTF (ррррММддггххсс…) — сортується як рядок.
                var old = all.OrderByDescending(o => Convert.ToString(o["InstallDate"])).Skip(1).ToList();
                foreach (var o in old) { try { o.Delete(); } catch { } }
                foreach (var o in all) o.Dispose();
            }
            catch { }
        }

        static long FreeBytes() { try { return new DriveInfo(SysRoot).AvailableFreeSpace; } catch { return 0; } }

        static long FreedBy(Action a)
        {
            long before = FreeBytes();
            a();
            return Math.Max(0, FreeBytes() - before);
        }

        static void RunHidden(string exe, string args, int timeoutSec)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
                using (var p = Process.Start(psi)) p.WaitForExit(timeoutSec * 1000);
            }
            catch { }
        }

        // Windows.old належить системі: спершу забрати права адміністраторам, потім видалити.
        static long RemoveProtected(string dir)
        {
            if (!Directory.Exists(dir)) return 0;
            return FreedBy(() =>
            {
                RunHidden("takeown.exe", "/F \"" + dir + "\" /R /A /D Y", 1800);
                RunHidden("icacls.exe", "\"" + dir + "\" /grant *S-1-5-32-544:F /T /C /Q", 1800);
                RunHidden("cmd.exe", "/c rd /s /q \"" + dir + "\"", 1800);
            });
        }

        // ── Моделі Ollama: лише список із розмірами, видалення по одній ──
        public class OllamaModel { public string Name; public long Bytes; }

        public static List<OllamaModel> OllamaModels()
        {
            var res = new List<OllamaModel>();
            string root = Environment.GetEnvironmentVariable("OLLAMA_MODELS");
            if (string.IsNullOrEmpty(root)) root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ollama\\models");
            string man = Path.Combine(root, "manifests");
            string blobs = Path.Combine(root, "blobs");
            if (!Directory.Exists(man)) return res;
            try
            {
                foreach (string f in Directory.GetFiles(man, "*", SearchOption.AllDirectories))
                {
                    // manifests/registry.ollama.ai/library/<модель>/<тег>
                    var rel = f.Substring(man.Length).Trim('\\').Split('\\');
                    if (rel.Length < 2) continue;
                    string name = rel[rel.Length - 2] + ":" + rel[rel.Length - 1];
                    if (rel.Length >= 4 && rel[rel.Length - 3] != "library") name = rel[rel.Length - 3] + "/" + name;
                    long size = 0;
                    try
                    {
                        string json = File.ReadAllText(f);
                        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(json, "\"digest\"\\s*:\\s*\"sha256:([0-9a-f]+)\""))
                        {
                            var b = new FileInfo(Path.Combine(blobs, "sha256-" + m.Groups[1].Value));
                            if (b.Exists) size += b.Length;
                        }
                    }
                    catch { }
                    res.Add(new OllamaModel { Name = name, Bytes = size });
                }
            }
            catch { }
            return res.OrderByDescending(m => m.Bytes).ToList();
        }

        public static bool RemoveOllama(string name)
        {
            try
            {
                var psi = new ProcessStartInfo("ollama", "rm " + name) { UseShellExecute = false, CreateNoWindow = true };
                using (var p = Process.Start(psi)) { p.WaitForExit(60000); return p.ExitCode == 0; }
            }
            catch { return false; }
        }
    }
}
