// Тихий ПК — локальні ШІ-моделі: Ollama, а також файли моделей на всіх дисках (llama.cpp, LM Studio,
// koboldcpp, Jan, ComfyUI тощо). Показує розмір і чи модель зараз запущена; видаляє в Кошик.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace TyhyiPK
{
    class LocalModel
    {
        public string Name;          // що показати
        public string Kind;          // "Ollama" або «файл»
        public string Folder = "";   // де лежить (для файлів)
        public List<string> Files = new List<string>();  // усі частини (великі GGUF діляться на шматки)
        public long Bytes;
        public bool Running;         // зараз завантажена в llama-server / koboldcpp тощо
        public string RunningBy = "";
        public bool IsOllama { get { return Kind == "Ollama"; } }
    }

    static class AiModels
    {
        // Розширення файлів моделей. .bin і .pt не беремо: так називаються й тисячі звичайних файлів.
        static readonly string[] Exts = { ".gguf", ".ggml", ".safetensors", ".ckpt" };
        const long MinBytes = 50L << 20;   // менше 50 МБ — це не модель, а дрібниця (токенізатор, конфіг)

        // Що точно не треба обходити: система, кошик, кеші пакетів і ігор — там мільйони файлів.
        static readonly string[] SkipNames = { "windows", "$recycle.bin", "system volume information", "windowsapps", "winsxs",
            "node_modules", ".git", "__pycache__", "steamapps", "$windows.~bt", "$windows.~ws", "recovery", "config.msi", "msocache" };

        static List<LocalModel> cache;
        static DateTime cacheAt = DateTime.MinValue;
        static readonly object gate = new object();

        // Повний пошук: Ollama + файли на всіх локальних дисках. Результат кешується на 10 хвилин.
        public static List<LocalModel> Find(bool force)
        {
            lock (gate)
            {
                if (!force && cache != null && (DateTime.UtcNow - cacheAt).TotalMinutes < 10) return MarkRunning(cache);
                var res = new List<LocalModel>();
                foreach (var o in Cleaner.OllamaModels())
                    res.Add(new LocalModel { Name = o.Name, Kind = "Ollama", Bytes = o.Bytes });
                res.AddRange(ScanFiles());
                cache = res;
                cacheAt = DateTime.UtcNow;
                return MarkRunning(res);
            }
        }

        // ── Файли моделей на дисках ──
        static List<LocalModel> ScanFiles()
        {
            var files = new List<FileInfo>();
            string ollamaDir = (Environment.GetEnvironmentVariable("OLLAMA_MODELS") ?? "").TrimEnd('\\').ToLowerInvariant();
            foreach (var d in DriveInfo.GetDrives())
            {
                try { if (d.DriveType != DriveType.Fixed || !d.IsReady) continue; } catch { continue; }
                Walk(new DirectoryInfo(d.RootDirectory.FullName), files, ollamaDir, 0);
            }

            // Великі GGUF бувають розбиті: model-00001-of-00003.gguf — показуємо однією моделлю.
            var shard = new Regex(@"^(.*?)-\d{5}-of-\d{5}(\.\w+)$", RegexOptions.IgnoreCase);
            var groups = new Dictionary<string, LocalModel>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files)
            {
                string name = f.Name;
                var m = shard.Match(name);
                if (m.Success) name = m.Groups[1].Value + m.Groups[2].Value;
                string key = Path.Combine(f.DirectoryName, name);
                LocalModel lm;
                if (!groups.TryGetValue(key, out lm))
                {
                    lm = new LocalModel { Name = Path.GetFileNameWithoutExtension(name), Kind = KindOf(f), Folder = f.DirectoryName };
                    groups[key] = lm;
                }
                lm.Files.Add(f.FullName);
                lm.Bytes += f.Length;
            }
            return groups.Values.ToList();
        }

        static string KindOf(FileInfo f)
        {
            string p = f.FullName.ToLowerInvariant();
            if (p.Contains("\\.lmstudio\\") || p.Contains("\\lm studio\\") || p.Contains("\\lm-studio\\")) return "LM Studio";
            if (p.Contains("\\jan\\")) return "Jan";
            if (p.Contains("comfyui") || p.Contains("stable-diffusion") || p.Contains("\\forge")) return "Генерація зображень";
            if (f.Extension.Equals(".gguf", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".ggml", StringComparison.OrdinalIgnoreCase)) return "GGUF (llama.cpp)";
            return "Файл моделі";
        }

        static void Walk(DirectoryInfo dir, List<FileInfo> found, string ollamaDir, int depth)
        {
            if (depth > 14) return;
            try
            {
                foreach (var f in dir.EnumerateFiles())
                {
                    try
                    {
                        string ext = f.Extension.ToLowerInvariant();
                        if (Array.IndexOf(Exts, ext) >= 0 && f.Length >= MinBytes) found.Add(f);
                    }
                    catch { }
                }
                foreach (var sub in dir.EnumerateDirectories())
                {
                    try
                    {
                        // Посилання й точки з’єднання пропускаємо: інакше можна піти по колу.
                        if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        string low = sub.Name.ToLowerInvariant();
                        if (Array.IndexOf(SkipNames, low) >= 0) continue;
                        // Ollama вже порахована окремо (її файли — безіменні blobs).
                        if (low == "models" && sub.Parent != null && sub.Parent.Name.Equals(".ollama", StringComparison.OrdinalIgnoreCase)) continue;
                        if (ollamaDir.Length > 0 && sub.FullName.TrimEnd('\\').ToLowerInvariant() == ollamaDir) continue;
                        Walk(sub, found, ollamaDir, depth + 1);
                    }
                    catch { }
                }
            }
            catch { }   // немає доступу — просто йдемо далі
        }

        // ── Що запущено зараз: llama-server, llama-cli, koboldcpp, LM Studio тощо ──
        static readonly string[] Runners = { "koboldcpp", "lms", "lm studio", "ollama" };   // плюс усе, що починається з «llama»

        static List<LocalModel> MarkRunning(List<LocalModel> list)
        {
            var copy = list.Select(m => new LocalModel { Name = m.Name, Kind = m.Kind, Folder = m.Folder, Files = m.Files, Bytes = m.Bytes }).ToList();
            List<KeyValuePair<string, string>> procs;
            try { procs = RunningCommandLines(); } catch { return copy; }
            foreach (var p in procs)
            {
                string cmd = p.Value.ToLowerInvariant();
                bool hit = false;
                foreach (var m in copy)
                {
                    if (m.IsOllama) continue;
                    if (m.Files.Any(f => cmd.Contains(f.ToLowerInvariant()) || cmd.Contains(Path.GetFileName(f).ToLowerInvariant())))
                    {
                        m.Running = true; m.RunningBy = p.Key; hit = true;
                    }
                }
                // Модель запущена з місця, яке пошук не побачив (мережевий диск тощо) — все одно покажемо.
                if (!hit && !p.Key.ToLowerInvariant().StartsWith("ollama"))   // в Ollama свої безіменні файли
                {
                    var mm = Regex.Match(p.Value, "(?:-m|--model)\\s+(\"[^\"]+\"|\\S+)", RegexOptions.IgnoreCase);
                    if (mm.Success)
                    {
                        string path = mm.Groups[1].Value.Trim('"');
                        long size = 0;
                        try { size = new FileInfo(path).Length; } catch { }
                        copy.Add(new LocalModel { Name = Path.GetFileNameWithoutExtension(path), Kind = "GGUF (llama.cpp)", Folder = Path.GetDirectoryName(path) ?? "", Files = new List<string> { path }, Bytes = size, Running = true, RunningBy = p.Key });
                    }
                }
            }
            return copy.OrderByDescending(m => m.Running).ThenByDescending(m => m.Bytes).ToList();
        }

        // Назва процесу → командний рядок, лише для програм, що запускають моделі.
        static List<KeyValuePair<string, string>> RunningCommandLines()
        {
            var res = new List<KeyValuePair<string, string>>();
            using (var s = new ManagementObjectSearcher("SELECT Name, CommandLine FROM Win32_Process"))
            using (var all = s.Get())
            {
                foreach (ManagementObject o in all)
                {
                    try
                    {
                        string name = Path.GetFileNameWithoutExtension(Convert.ToString(o["Name"]) ?? "").ToLowerInvariant();
                        string cmd = Convert.ToString(o["CommandLine"]) ?? "";
                        if (cmd.Length == 0) continue;
                        bool runner = Runners.Any(r => name == r || name.StartsWith(r + "-") || name.StartsWith(r + "_") || name.StartsWith("llama"));
                        if (runner) res.Add(new KeyValuePair<string, string>(Path.GetFileNameWithoutExtension(Convert.ToString(o["Name"])), cmd));
                    }
                    catch { }
                    finally { o.Dispose(); }
                }
            }
            return res;
        }

        // ── Видалення файлів моделі в Кошик (можна відновити) ──
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

        public static bool ToRecycleBin(IEnumerable<string> files)
        {
            var list = files.Where(File.Exists).ToList();
            if (list.Count == 0) return false;
            var op = new SHFILEOPSTRUCT
            {
                wFunc = 3,                                 // FO_DELETE
                pFrom = string.Join("\0", list) + "\0\0",  // список, що закінчується двома нулями
                fFlags = 0x0040 | 0x0010 | 0x0400 | 0x0004, // у Кошик, без запитань, без повідомлень про помилки, тихо
            };
            int r = SHFileOperation(ref op);
            lock (gate) { cache = null; }
            return r == 0 && !op.fAnyOperationsAborted && !list.Any(File.Exists);
        }

        // Папка або файл — у Кошик. Якщо в Кошик не вміщається, Windows сама спитає, чи видаляти назавжди (0x4000).
        public static bool Recycle(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return true;
            var op = new SHFILEOPSTRUCT { wFunc = 3, pFrom = path + "\0\0", fFlags = 0x0040 | 0x0010 | 0x0400 | 0x4000 };
            int r = SHFileOperation(ref op);
            return r == 0 && !op.fAnyOperationsAborted && !File.Exists(path) && !Directory.Exists(path);
        }

        public static void Forget() { lock (gate) { cache = null; } }
    }
}
