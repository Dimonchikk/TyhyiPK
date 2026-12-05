// Тихий ПК — додаткові пункти очищення: кеш шейдерів, мініатюр, програм, розробника, журнали Windows,
// а також велике з попередженням: стара Windows, сховище компонентів і файл глибокого сну. Плюс моделі Ollama (файли моделей на дисках — AiModels.cs).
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
                Path.Combine(Local, "AMD\\DxcCache"), Path.Combine(pd, "NVIDIA Corporation\\NV_Cache")));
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
            apps.Dirs = apps.Dirs.Where(Directory.Exists).ToList();
            list.Add(apps);

            var dev = new CleanTarget { Key = "dev", Title = "Кеш розробника", Sub = "npm, pip, yarn, NuGet · завантажаться знову за потреби" };
            dev.Dirs.AddRange(Existing(Path.Combine(Local, "npm-cache"), Path.Combine(Roaming, "npm-cache"), Path.Combine(Local, "pip\\cache"),
                Path.Combine(Local, "Yarn\\Cache"), Path.Combine(Local, "NuGet\\v3-cache"), Path.Combine(Local, "NuGet\\Cache")));
            list.Add(dev);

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
