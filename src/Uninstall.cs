// Тихий ПК — видалення програм: штатний деінсталятор, а якщо він зламаний — примусово, разом із залишками.
// Папки й ярлики йдуть у Кошик, записи реєстру перед видаленням зберігаються у файл .reg.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TyhyiPK
{
    class Prog
    {
        public string Name = "", Publisher = "", Version = "", Location = "", Command = "", IconPath, SubKey = "";
        public RegistryHive Hive;
        public RegistryView View;
        public double Size;                 // байти, за даними самого інсталятора
        public DateTime Date;               // коли встановлено (MinValue — невідомо)
        public string Appx;                 // повна назва пакета, якщо програма з Microsoft Store
        public string Path { get { return "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\" + SubKey; } }
        public bool Driver { get { return Regex.IsMatch(Name, "driver|драйвер|chipset", RegexOptions.IgnoreCase) || Regex.IsMatch(Publisher, "^(NVIDIA|Advanced Micro|Intel|Realtek)", RegexOptions.IgnoreCase); } }
    }

    class Leftover
    {
        public string Kind, Path;            // Kind: folder, link, reg
        public string Note;
        public double Size;
        public RegistryHive Hive;
        public RegistryView View;
    }

    static class Uninstaller
    {
        const string Root = "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall";

        // Компоненти, без яких перестануть працювати інші програми, у списку не показуємо.
        static readonly Regex Shared = new Regex("Visual C\\+\\+|\\.NET|WebView2|Microsoft Edge|Windows SDK|DirectX|Microsoft Update|Windows App Runtime|PawnIO", RegexOptions.IgnoreCase);

        public static List<Prog> List()
        {
            var res = new List<Prog>();
            var roots = new[]
            {
                Tuple.Create(RegistryHive.LocalMachine, RegistryView.Registry64), Tuple.Create(RegistryHive.LocalMachine, RegistryView.Registry32),
                Tuple.Create(RegistryHive.CurrentUser, RegistryView.Default),
            };
            foreach (var r in roots)
                try
                {
                    using (var b = RegistryKey.OpenBaseKey(r.Item1, r.Item2))
                    using (var k = b.OpenSubKey(Root))
                        if (k != null)
                            foreach (string n in k.GetSubKeyNames())
                                try
                                {
                                    using (var a = k.OpenSubKey(n))
                                    {
                                        var p = a == null ? null : Read(a, n);
                                        if (p == null) continue;
                                        p.Hive = r.Item1; p.View = r.Item2;
                                        if (!res.Any(x => x.Name == p.Name && x.Version == p.Version)) res.Add(p);
                                    }
                                }
                                catch { }
                }
                catch { }
            try { res.AddRange(StoreApps.List()); } catch { }
            return res.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static Prog Read(RegistryKey a, string sub)
        {
            Func<string, string> s = v => (a.GetValue(v) as string ?? "").Trim();
            string name = s("DisplayName");
            if (name == "" || Convert.ToInt32(a.GetValue("SystemComponent", 0)) == 1 || s("ParentKeyName") != "" || s("ReleaseType") != "") return null;
            if (Shared.IsMatch(name) || name.StartsWith("Тихий ПК", StringComparison.OrdinalIgnoreCase)) return null;
            var p = new Prog { Name = name, Publisher = s("Publisher"), Version = s("DisplayVersion"), SubKey = sub, Command = s("UninstallString") };
            p.Location = Clean(s("InstallLocation"));
            string icon = Clean(Regex.Replace(s("DisplayIcon"), ",-?\\d+$", ""));
            if (File.Exists(icon)) p.IconPath = icon;
            // Багато інсталяторів не пишуть папку: беремо її з деінсталятора чи значка, якщо він лежить у власній папці програми.
            if (p.Location == "")
            {
                string exe, args;
                foreach (string f in new[] { Split(p.Command, out exe, out args) ? exe : "", icon })
                    try
                    {
                        string d = f == "" ? "" : Path.GetDirectoryName(f);
                        if (!string.IsNullOrEmpty(d) && Norm(Path.GetFileName(d)) == Norm(Plain(name))) { p.Location = d; break; }
                    }
                    catch { }
            }
            DateTime dt;
            if (DateTime.TryParseExact(s("InstallDate"), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out dt)) p.Date = dt;
            else try { if (p.Location != "" && Directory.Exists(p.Location)) p.Date = Directory.GetCreationTime(p.Location); } catch { }
            try { p.Size = Convert.ToDouble(a.GetValue("EstimatedSize", 0)) * 1024; } catch { }
            return p;
        }

        static string Clean(string s) { return Environment.ExpandEnvironmentVariables((s ?? "").Trim().Trim('"')).TrimEnd('\\', '/'); }

        // «C:\Program Files\X\unins.exe /S», «"…" /S», «MsiExec.exe /I{…}» → файл і параметри.
        public static bool Split(string cmd, out string exe, out string args)
        {
            exe = args = "";
            cmd = Environment.ExpandEnvironmentVariables((cmd ?? "").Trim());
            if (cmd == "") return false;
            var msi = Regex.Match(cmd, "msiexec(\\.exe)?\"?\\s+.*(\\{[0-9A-Fa-f-]{36}\\})", RegexOptions.IgnoreCase);
            if (msi.Success) { exe = "msiexec.exe"; args = "/X" + msi.Groups[2].Value; return true; }     // /I відкрив би «змінити», нам треба «видалити»
            if (cmd[0] == '"')
            {
                int q = cmd.IndexOf('"', 1);
                if (q < 0) return false;
                exe = cmd.Substring(1, q - 1); args = cmd.Substring(q + 1).Trim();
                return exe != "";
            }
            var m = Regex.Match(cmd, "^(.+?\\.(?:exe|bat|cmd))(?:\\s+(.*))?$", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            exe = m.Groups[1].Value; args = m.Groups[2].Value;
            return true;
        }

        public static bool Exists(Prog p)
        {
            if (p.Appx != null) return StoreApps.Exists(p.Appx);
            try { using (var b = RegistryKey.OpenBaseKey(p.Hive, p.View)) using (var k = b.OpenSubKey(p.Path)) return k != null; }
            catch { return true; }
        }

        // Запустити штатний деінсталятор і дочекатися, доки програма зникне зі списку. null — видалено, інакше пояснення.
        public static string RunOwn(Prog p, Func<bool> stop)
        {
            if (p.Appx != null) return StoreApps.Remove(p.Appx);
            string exe, args;
            if (!Split(p.Command, out exe, out args)) return "У цієї програми немає деінсталятора.";
            if (exe.IndexOf('\\') >= 0 && !File.Exists(exe)) return "Файл деінсталятора зник.";
            try
            {
                using (var pr = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true }))
                    while (pr != null && !pr.WaitForExit(1000)) if (stop()) return "Скасовано.";
            }
            catch (Exception ex) { return "Деінсталятор не запустився: " + ex.Message; }
            // Деякі деінсталятори копіюють себе в Temp і працюють далі звідти, тому ще трохи чекаємо.
            var end = DateTime.UtcNow.AddSeconds(25);
            while (Exists(p))
            {
                if (stop()) return "Скасовано.";
                if (Process.GetProcesses().Any(x => { try { return Regex.IsMatch(x.ProcessName, "^(Au_|Un_|_iu14D2N|_unins)", RegexOptions.IgnoreCase); } catch { return false; } })) end = DateTime.UtcNow.AddSeconds(8);
                if (DateTime.UtcNow > end) return "Деінсталятор закрився, але програма лишилась у списку.";
                System.Threading.Thread.Sleep(700);
            }
            return null;
        }

        // ── Пошук залишків ──
        // «Discord 1.0.9 (x64)» → «Discord»
        public static string Plain(string name)
        {
            string s = Regex.Replace(name ?? "", "\\s*\\((?:x64|x86|64-bit|32-bit|User|[a-z]{2}(?:-[A-Z]{2})?)[^)]*\\)", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, "\\s+(?:version\\s+|v)?\\d+(?:\\.\\d+)+.*$", "", RegexOptions.IgnoreCase);
            return s.Trim(' ', '-');
        }
        public static string Norm(string s) { return new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()); }

        static string Dir(Environment.SpecialFolder f) { return Environment.GetFolderPath(f).TrimEnd('\\', '/'); }

        static List<string> DataRoots()
        {
            string local = Dir(Environment.SpecialFolder.LocalApplicationData);
            return new[] { local, local == "" ? "" : Path.Combine(local, "Programs"), local == "" ? "" : Path.Combine(Path.GetDirectoryName(local), "LocalLow"), Dir(Environment.SpecialFolder.ApplicationData),
                           Dir(Environment.SpecialFolder.CommonApplicationData), Dir(Environment.SpecialFolder.ProgramFiles), Dir(Environment.SpecialFolder.ProgramFilesX86) }
                .Where(d => d != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // Запобіжник: чи можна прибрати цю папку. Системні й спільні папки, корені дисків, а також папки, де лежить ще щось установлене, — ніколи.
        public static bool Safe(string dir, string name, IEnumerable<string> otherLocations, IEnumerable<string> forbidden)
        {
            if (string.IsNullOrEmpty(dir)) return false;
            string d;
            try { d = Path.GetFullPath(dir).TrimEnd('\\', '/'); } catch { return false; }
            char sep = Path.DirectorySeparatorChar;
            if (d == "") return false;
            string root = (Path.GetPathRoot(d) ?? "").TrimEnd('\\', '/');
            if (d.Length <= root.Length + 1 || d.StartsWith("\\\\")) return false;
            int depth = d.Substring(root.Length).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries).Length;
            if (depth < 2 && Norm(Path.GetFileName(d)) != Norm(Plain(name))) return false;      // «D:\Ігри» — ні, «D:\Discord» для Discord — так
            foreach (string f in forbidden.Where(x => !string.IsNullOrEmpty(x)))
            {
                string b = f.TrimEnd('\\', '/');
                if (d.Equals(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(d + sep, StringComparison.OrdinalIgnoreCase)) return false;
            }
            string win = Dir(Environment.SpecialFolder.Windows);
            if (win != "" && (d + sep).StartsWith(win + sep, StringComparison.OrdinalIgnoreCase)) return false;
            foreach (string o in otherLocations.Where(x => !string.IsNullOrEmpty(x)))
                if ((o.TrimEnd('\\', '/') + sep).StartsWith(d + sep, StringComparison.OrdinalIgnoreCase)) return false;
            try { if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) return false; } catch { return false; }
            return true;
        }

        static List<string> Forbidden()
        {
            var l = DataRoots();
            string prof = Dir(Environment.SpecialFolder.UserProfile);
            l.AddRange(new[] { prof, Dir(Environment.SpecialFolder.Windows), Dir(Environment.SpecialFolder.System), Dir(Environment.SpecialFolder.Desktop), Dir(Environment.SpecialFolder.MyDocuments), Dir(Environment.SpecialFolder.MyPictures),
                Dir(Environment.SpecialFolder.MyMusic), Dir(Environment.SpecialFolder.MyVideos), prof == "" ? "" : Path.Combine(prof, "Downloads"), prof == "" ? "" : Path.Combine(prof, "OneDrive"),
                Dir(Environment.SpecialFolder.CommonProgramFiles), Dir(Environment.SpecialFolder.CommonProgramFilesX86), Dir(Environment.SpecialFolder.StartMenu), Dir(Environment.SpecialFolder.CommonStartMenu),
                Dir(Environment.SpecialFolder.Programs), Dir(Environment.SpecialFolder.CommonPrograms), Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) });
            foreach (string r in DataRoots()) { l.Add(Path.Combine(r, "Microsoft")); l.Add(Path.Combine(r, "Packages")); l.Add(Path.Combine(r, "Temp")); }
            return l;
        }

        public static List<Leftover> Find(Prog p, List<Prog> all) { return Find(p, all, DataRoots(), Forbidden()); }

        public static List<Leftover> Find(Prog p, List<Prog> all, List<string> roots, List<string> forbidden)
        {
            var res = new List<Leftover>();
            var others = all.Where(x => x != p && !(x.SubKey == p.SubKey && x.Hive == p.Hive)).ToList();
            var locs = others.Select(x => x.Location).ToList();
            string plain = Plain(p.Name), n = Norm(plain), pub = Norm(Regex.Replace(p.Publisher, "[,.]?\\s*(Inc|LLC|Ltd|GmbH|Corporation|Corp|Co|S\\.?A|Limited)\\.?$", "", RegexOptions.IgnoreCase));
            bool twin = n.Length < 3 || others.Any(x => Norm(Plain(x.Name)) == n);       // є друга така сама програма — за назвою не шукаємо
            Action<string, string> add = (d, note) =>
            {
                if (!Directory.Exists(d) || !Safe(d, p.Name, locs, forbidden)) return;
                if (res.Any(x => x.Kind == "folder" && (d + "\\").StartsWith(x.Path + "\\", StringComparison.OrdinalIgnoreCase))) return;
                res.Add(new Leftover { Kind = "folder", Path = d, Note = note, Size = SizeOf(d) });
            };
            if (p.Location != "") add(p.Location, "папка програми");
            if (!twin)
                foreach (string r in roots)
                    foreach (string d in Dirs(r))
                    {
                        string dn = Norm(Path.GetFileName(d));
                        if (dn == n) add(d, "дані програми");
                        else if (pub.Length >= 3 && dn == pub) foreach (string s in Dirs(d)) if (Norm(Path.GetFileName(s)) == n) add(s, "дані програми");
                    }
            if (!twin)
                foreach (string r in new[] { Dir(Environment.SpecialFolder.Programs), Dir(Environment.SpecialFolder.CommonPrograms), Dir(Environment.SpecialFolder.Desktop), Dir(Environment.SpecialFolder.CommonDesktopDirectory) }.Where(x => x != "").Distinct())
                    foreach (string f in Links(r)) if (Norm(Path.GetFileNameWithoutExtension(f)) == n) res.Add(new Leftover { Kind = "link", Path = f, Note = "ярлик" });
            if (Exists(p)) res.Add(new Leftover { Kind = "reg", Path = p.Path, Note = "запис у списку програм", Hive = p.Hive, View = p.View });
            if (!twin)
                foreach (var h in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
                    foreach (string sub in new[] { "Software\\" + plain, p.Publisher == "" ? null : "Software\\" + p.Publisher + "\\" + plain })
                        if (sub != null && RegSafe(sub) && HasKey(h, sub)) res.Add(new Leftover { Kind = "reg", Path = sub, Note = "налаштування в реєстрі", Hive = h, View = RegistryView.Default });
            return res;
        }

        // У реєстрі чіпаємо лише власний розділ програми: Software\Назва або Software\Видавець\Назва, і ніколи — розділи Windows.
        public static bool RegSafe(string sub)
        {
            var p = sub.Split('\\');
            if (p.Length < 2 || p.Length > 3 || p.Any(x => x.Trim() == "")) return false;
            return !new[] { "microsoft", "classes", "policies", "wow6432node", "clients", "windows", "registeredapplications" }.Contains(p[1].ToLowerInvariant());
        }

        static bool HasKey(RegistryHive h, string sub) { try { using (var b = RegistryKey.OpenBaseKey(h, RegistryView.Default)) using (var k = b.OpenSubKey(sub)) return k != null; } catch { return false; } }
        static IEnumerable<string> Dirs(string r) { try { return Directory.GetDirectories(r); } catch { return new string[0]; } }
        static IEnumerable<string> Links(string r)
        {
            var l = new List<string>();
            try { l.AddRange(Directory.GetFiles(r, "*.lnk")); } catch { }
            foreach (string d in Dirs(r)) try { l.AddRange(Directory.GetFiles(d, "*.lnk")); } catch { }
            return l;
        }
        public static double SizeOf(string d)
        {
            double s = 0;
            var q = new Stack<string>(); q.Push(d);
            while (q.Count > 0)
            {
                string c = q.Pop();
                try
                {
                    var i = new DirectoryInfo(c);
                    foreach (var f in i.GetFiles()) s += f.Length;
                    foreach (var x in i.GetDirectories()) if ((x.Attributes & FileAttributes.ReparsePoint) == 0) q.Push(x.FullName);
                }
                catch { }
            }
            return s;
        }

        // ── Прибирання ──
        public static void Close(IEnumerable<string> folders)
        {
            var l = folders.Select(f => f.TrimEnd('\\') + "\\").ToList();
            int me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses())
                try
                {
                    if (p.Id == me || p.Id < 5) continue;
                    string f = p.MainModule.FileName;
                    if (l.Any(x => f.StartsWith(x, StringComparison.OrdinalIgnoreCase))) { p.Kill(); p.WaitForExit(4000); }
                }
                catch { }
        }

        // Повертає те, що прибрати не вдалося.
        public static List<Leftover> Remove(Prog p, List<Leftover> l)
        {
            var bad = new List<Leftover>();
            Close(l.Where(x => x.Kind == "folder").Select(x => x.Path));
            foreach (var x in l.Where(x => x.Kind != "reg")) if (!AiModels.Recycle(x.Path)) bad.Add(x);
            // Якщо файли лишилися (зайняті), запис у списку програм не чіпаємо — інакше до програми вже не повернутись.
            foreach (var x in l.Where(x => x.Kind == "reg"))
            {
                bool entry = x.Path == p.Path;
                if (entry && bad.Any(b => b.Kind == "folder")) { bad.Add(x); continue; }
                if (!entry && !RegSafe(x.Path)) { bad.Add(x); continue; }
                if (!Backup(p, x) || !DeleteKey(x)) bad.Add(x);
            }
            return bad;
        }

        public static string BackupDir { get { return Path.Combine(Power.StateDir, "uninstall-backup"); } }

        static bool Backup(Prog p, Leftover x)
        {
            try
            {
                Directory.CreateDirectory(BackupDir);
                string f = Path.Combine(BackupDir, DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff") + " " + Norm(Plain(p.Name)) + ".reg");
                string key = (x.Hive == RegistryHive.LocalMachine ? "HKLM\\" : "HKCU\\") + x.Path;
                if (key.IndexOf('"') >= 0) return false;
                var si = new ProcessStartInfo("reg.exe", "export \"" + key + "\" \"" + f + "\" /y" + (x.View == RegistryView.Registry32 ? " /reg:32" : x.View == RegistryView.Registry64 ? " /reg:64" : "")) { UseShellExecute = false, CreateNoWindow = true };
                using (var pr = Process.Start(si)) return pr.WaitForExit(15000) && pr.ExitCode == 0 && File.Exists(f);
            }
            catch { return false; }
        }
        static bool DeleteKey(Leftover x)
        {
            try { using (var b = RegistryKey.OpenBaseKey(x.Hive, x.View)) b.DeleteSubKeyTree(x.Path, false); return true; }
            catch { return false; }
        }
    }
}

namespace TyhyiPK
{
    // Програми з Microsoft Store (ChatGPT, WhatsApp, Clipchamp…). Їх Windows видаляє повністю, без залишків.
    static class StoreApps
    {
        const string Repo = "Software\\Classes\\Local Settings\\Software\\Microsoft\\Windows\\CurrentVersion\\AppModel\\Repository\\Packages";
        // Без цих пакетів ламається сама Windows або магазин.
        static readonly Regex Keep = new Regex("^(Microsoft\\.(WindowsStore|StorePurchaseApp|DesktopAppInstaller|SecHealthUI|VCLibs|NET|UI\\.Xaml|WindowsAppRuntime|WinAppRuntime|Services\\.Store|LanguageExperiencePack|Windows\\.)|MicrosoftWindows\\.|windows\\.|NcsiUwpApp)", RegexOptions.IgnoreCase);
        public static readonly Regex Full = new Regex("^[A-Za-z0-9.\\-]+_[0-9.]+_[a-z0-9]+_[A-Za-z0-9.\\-~]*_[a-z0-9]+$", RegexOptions.IgnoreCase);
        static readonly Dictionary<string, double> sizes = new Dictionary<string, double>();

        [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SHLoadIndirectString(string src, StringBuilder dst, uint n, IntPtr zero);

        public static bool Exists(string full) { try { using (var k = Registry.CurrentUser.OpenSubKey(Repo + "\\" + full)) return k != null; } catch { return true; } }

        public static List<Prog> List()
        {
            var res = new List<Prog>();
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            using (var k = Registry.CurrentUser.OpenSubKey(Repo))
                if (k != null)
                    foreach (string full in k.GetSubKeyNames())
                        try
                        {
                            if (!Full.IsMatch(full) || Keep.IsMatch(full)) continue;
                            using (var a = k.OpenSubKey(full))
                            {
                                string root = a.GetValue("PackageRootFolder") as string ?? "";
                                if (root == "" || root.StartsWith(win, StringComparison.OrdinalIgnoreCase)) continue;
                                var p = Parse(File.ReadAllText(Path.Combine(root, "AppxManifest.xml")), full, root, a.GetValue("DisplayName") as string);
                                if (p == null) continue;
                                p.Date = Directory.GetCreationTime(root);
                                double sz; lock (sizes) if (sizes.TryGetValue(full, out sz)) p.Size = sz;
                                res.Add(p);
                            }
                        }
                        catch { }
            return res;
        }

        // null — це бібліотека чи ресурс, а не програма.
        public static Prog Parse(string manifest, string full, string root, string display)
        {
            var x = new System.Xml.XmlDocument { XmlResolver = null };
            x.LoadXml(manifest);
            Func<string, string> t = n => { var e = x.SelectSingleNode("/*[local-name()='Package']/*[local-name()='Properties']/*[local-name()='" + n + "']"); return e == null ? "" : e.InnerText.Trim(); };
            if (t("Framework").ToLowerInvariant() == "true" || t("ResourcePackage").ToLowerInvariant() == "true") return null;
            if (x.SelectSingleNode("//*[local-name()='Applications']/*[local-name()='Application']") == null) return null;
            string id = full.Split('_')[0];
            var p = new Prog { Appx = full, SubKey = full, Location = root, Version = full.Split('_')[1] };
            foreach (string c in new[] { display, t("DisplayName") }) { string r = Resolve(c, full, id); if (r != "") { p.Name = r; break; } }
            if (p.Name == "") p.Name = Regex.Replace(id.Substring(id.LastIndexOf('.') + 1), "(?<=[a-z])(?=[A-Z])", " ");
            string pub = t("PublisherDisplayName");
            p.Publisher = pub.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase) ? "Microsoft Store" : pub;
            var v = x.SelectSingleNode("//*[local-name()='VisualElements']/@Square44x44Logo");
            p.IconPath = Logo(root, v != null ? v.Value : t("Logo"));
            return p;
        }

        static string Resolve(string s, string full, string id)
        {
            s = (s ?? "").Trim();
            if (s == "") return "";
            if (!s.StartsWith("@") && !s.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase)) return s;
            var tries = new List<string>();
            if (s.StartsWith("@")) tries.Add(s);
            else
            {
                string key = s.Substring(12).TrimStart('/');
                tries.Add("@{" + full + "? ms-resource://" + id + "/" + key + "}");
                tries.Add("@{" + full + "? ms-resource://" + id + "/Resources/" + key + "}");
            }
            foreach (string q in tries)
                try { var b = new StringBuilder(512); if (SHLoadIndirectString(q, b, 512, IntPtr.Zero) == 0 && b.Length > 0 && b[0] != '@') return b.ToString(); } catch { }
            return "";
        }

        // «Assets\Logo.png» на диску лежить як Logo.scale-200.png чи Logo.targetsize-48.png: беремо найбільший до 256 точок.
        static string Logo(string root, string rel)
        {
            try
            {
                string f = Path.Combine(root, rel.Replace('\\', Path.DirectorySeparatorChar)), dir = Path.GetDirectoryName(f), b = Path.GetFileNameWithoutExtension(f);
                var l = Directory.GetFiles(dir, b + "*.png").Where(q => q.IndexOf("contrast", StringComparison.OrdinalIgnoreCase) < 0).ToList();
                Func<string, int> rank = q =>
                {
                    var m = Regex.Match(q, "targetsize-(\\d+)", RegexOptions.IgnoreCase);
                    if (m.Success) return int.Parse(m.Groups[1].Value);
                    m = Regex.Match(q, "scale-(\\d+)", RegexOptions.IgnoreCase);
                    return m.Success ? int.Parse(m.Groups[1].Value) * 44 / 100 : 44;
                };
                return l.Where(q => rank(q) <= 256).OrderByDescending(rank).ThenBy(q => q.Length).FirstOrDefault();
            }
            catch { return null; }
        }

        // Розміри рахуються довго, тому окремо й один раз на пакет.
        public static bool Measure(List<Prog> l, Func<bool> stop)
        {
            bool any = false;
            foreach (var p in l.Where(q => q.Appx != null && q.Size == 0))
            {
                if (stop()) return any;
                double s = Uninstaller.SizeOf(p.Location);
                lock (sizes) sizes[p.Appx] = s;
                p.Size = s; any = true;
            }
            return any;
        }

        public static string Remove(string full)
        {
            if (!Full.IsMatch(full)) return "Незвична назва пакета.";
            try
            {
                string ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell\\v1.0\\powershell.exe");
                using (var pr = Process.Start(new ProcessStartInfo(ps, "-NoProfile -NonInteractive -Command \"Remove-AppxPackage -Package '" + full + "' -ErrorAction Stop\"") { UseShellExecute = false, CreateNoWindow = true }))
                    if (!pr.WaitForExit(180000)) return "Windows не встигла видалити програму.";
            }
            catch (Exception ex) { return "Windows не видалила програму: " + ex.Message; }
            for (int i = 0; i < 15 && Exists(full); i++) System.Threading.Thread.Sleep(400);
            return Exists(full) ? "Windows не дозволила видалити цю програму." : null;
        }
    }
}
