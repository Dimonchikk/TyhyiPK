// Тихий ПК — розділ «Ігри → Графіка»: готові пресети графіки для 50 популярних ігор і автоналаштування під ПК.
// Для ігор, що зберігають налаштування у звичайних файлах (CS2, Fortnite, PUBG, Apex, Minecraft, Roblox), програма
// сама записує пресет у файл, поки гра закрита, — змінює лише значення, що вже є у файлі, нічого не додає.
// Перед першою зміною робить копію файлу, тож «Повернути як було» відновлює налаштування до втручання програми.
// Решта ігор тримає налаштування на сервері чи в закритому форматі — для них програма показує, що виставити вручну.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TyhyiPK
{
    class GameDef
    {
        public string Key, Name;
        public string[] Procs = new string[0];      // назви процесів гри (без .exe)
        public bool Esport;                          // змагальна гра: важливіші кадри, ніж краса
        public Func<List<string>> Files;             // файли налаштувань (null — лише поради)
        public Func<string, int, string> Apply;      // (вміст файлу, рівень) → новий вміст
        public string[][] Advice;                    // рядки «налаштування|низькі|середні|трохи високі|високі»
        public string Why;                           // чому лише поради
        public int SteamId;                          // номер гри в Steam — для обкладинки (GameArt.cs)
        public string StoreId;                       // номер у Microsoft Store — для обкладинки ігор, яких немає в Steam
        public string ArtUrl;                        // запасна пряма адреса обкладинки, якщо каталог не відповів
        public string ArtKey { get { return SteamId > 0 ? SteamId.ToString() : StoreId; } }
        public string[] SteamExe;                    // шлях до .exe у steamapps\common — для значка
        public string Epic;                          // частина назви в Epic Games Launcher — для значка
        public int Weight;                           // 1 — дуже вимоглива гра, -1 — легка
        public Func<string> OtherExe;                // інші місця встановлення
        public bool CanWrite { get { return Files != null; } }
    }

    static class GameTune
    {
        public static readonly string[] Levels = { "Низькі", "Середні", "Трохи високі", "Високі" };
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        static string BackupRoot { get { return Path.Combine(Power.StateDir, "game-backups"); } }

        public static string LastChanges = "";   // що змінилось під час останнього застосування

        // Загальні поради для ігор без власної таблиці (мають стояти вище за список ігор: він на них посилається).
        const string MenuOnly = "Файлів цієї гри програма не чіпає — вибери пресет у її меню графіки. Назви пунктів можуть трохи відрізнятися.";
        const string NoFile = "Файлу налаштувань не знайдено, тому виставити можна в меню графіки самої гри. Назви пунктів можуть трохи відрізнятися.";
        static readonly string[][] Modern =
        {
            new[] { "Загальний пресет", "Низький", "Середній", "Високий", "Найвищий" },
            new[] { "Текстури", "Середні", "Середні", "Високі", "Високі" },
            new[] { "Тіні", "Низькі", "Середні", "Середні", "Високі" },
            new[] { "Ефекти, туман, відбиття", "Низькі", "Низькі", "Середні", "Високі" },
            new[] { "DLSS / FSR / XeSS (якщо є)", "Продуктивність", "Збалансований", "Якість", "Якість" },
            new[] { "Розмиття в русі", "Вимк.", "Вимк.", "Вимк.", "Вимк." },
        };
        static readonly string[][] Classic =
        {
            new[] { "Загальний пресет", "Низький", "Середній", "Високий", "Найвищий" },
            new[] { "Текстури", "Середні", "Середні", "Високі", "Високі" },
            new[] { "Тіні", "Низькі", "Середні", "Середні", "Високі" },
            new[] { "Згладжування", "Вимк.", "Найлегше", "Середнє", "Високе" },
            new[] { "Дальність промальовування", "Мала", "Середня", "Велика", "Найбільша" },
            new[] { "Розмиття в русі (якщо є)", "Вимк.", "Вимк.", "Вимк.", "Вимк." },
        };

        // ── Список ігор ──
        public static readonly List<GameDef> All = new List<GameDef>
        {
            new GameDef
            {
                Key = "cs2", Name = "Counter-Strike 2", Procs = new[] { "cs2" }, Esport = true,
                SteamId = 730, SteamExe = new[] { "Counter-Strike Global Offensive\\game\\bin\\win64\\cs2.exe" },
                Files = () => SteamUserFiles("730\\local\\cfg\\cs2_video.txt"),
                Apply = (t, l) => Kv(t, new Dictionary<string, int[]>
                {
                    { "setting.msaa_samples", new[] { 0, 2, 4, 4 } },
                    { "setting.videocfg_shadow_quality", new[] { 0, 1, 2, 2 } },
                    { "setting.videocfg_texture_detail", new[] { 0, 1, 2, 2 } },
                    { "setting.r_texturefilteringquality", new[] { 1, 3, 4, 5 } },
                    { "setting.shaderquality", new[] { 0, 0, 1, 1 } },
                    { "setting.videocfg_particle_detail", new[] { 0, 1, 2, 2 } },
                    { "setting.videocfg_ao_detail", new[] { 0, 0, 1, 2 } },
                }, l),
            },
            new GameDef
            {
                Key = "fortnite", Name = "Fortnite", Procs = new[] { "FortniteClient-Win64-Shipping", "FortniteLauncher" }, Esport = true,
                StoreId = "BT5P2X999VH2",
                Epic = "Fortnite",
                Files = () => Existing(Path.Combine(Local, "FortniteGame\\Saved\\Config\\WindowsClient\\GameUserSettings.ini")),
                Apply = Unreal,
            },
            new GameDef
            {
                Key = "pubg", Name = "PUBG: Battlegrounds", Procs = new[] { "TslGame" }, Esport = true,
                SteamId = 578080, SteamExe = new[] { "PUBG\\TslGame\\Binaries\\Win64\\TslGame.exe" },
                Files = () => Existing(Path.Combine(Local, "TslGame\\Saved\\Config\\WindowsNoEditor\\GameUserSettings.ini")),
                Apply = Unreal,
            },
            new GameDef
            {
                Key = "apex", Name = "Apex Legends", Procs = new[] { "r5apex", "r5apex_dx12" }, Esport = true,
                SteamId = 1172470, SteamExe = new[] { "Apex Legends\\r5apex.exe" }, Epic = "Apex",
                Files = () => Existing(Path.Combine(Home, "Saved Games\\Respawn\\Apex\\local\\videoconfig.txt")),
                Apply = (t, l) => Kv(t, new Dictionary<string, int[]>
                {
                    { "setting.mat_antialias_mode", new[] { 0, 12, 12, 12 } },
                    { "setting.csm_enabled", new[] { 0, 1, 1, 1 } },
                    { "setting.ssao_enabled", new[] { 0, 0, 1, 1 } },
                    { "setting.volumetric_lighting", new[] { 0, 0, 1, 1 } },
                    { "setting.particle_cpu_level", new[] { 0, 1, 2, 3 } },
                }, l),
            },
            new GameDef
            {
                Key = "minecraft", Name = "Minecraft", Procs = new[] { "javaw" },
                StoreId = "9NBLGGH2JHXJ",
                ArtUrl = "https://store-images.s-microsoft.com/image/apps.415.13510798885735219.53a3b855-fde7-4304-925c-9db1cd1c34a8.b07e27c9-cdb1-4433-982b-7df0888f871c",
                Files = () => Existing(Path.Combine(Roaming, ".minecraft\\options.txt")),
                Apply = (t, l) => Colon(t, new Dictionary<string, string[]>
                {
                    { "renderDistance", new[] { "6", "10", "14", "20" } },
                    { "simulationDistance", new[] { "5", "8", "10", "12" } },
                    { "graphicsMode", new[] { "0", "1", "1", "1" } },
                    { "ao", new[] { "false", "true", "true", "true" } },
                    { "entityShadows", new[] { "false", "true", "true", "true" } },
                    { "particles", new[] { "2", "1", "0", "0" } },
                    { "biomeBlendRadius", new[] { "0", "1", "2", "2" } },
                }, l),
            },
            new GameDef
            {
                Key = "roblox", Name = "Roblox", Procs = new[] { "RobloxPlayerBeta" },
                StoreId = "9NBLGGGZM6WM",
                OtherExe = () => LatestIn(Path.Combine(Local, "Roblox\\Versions"), "RobloxPlayerBeta.exe"),
                Files = () => Glob(Path.Combine(Local, "Roblox"), "GlobalBasicSettings_*.xml"),
                Apply = (t, l) =>
                {
                    int q = new[] { 2, 4, 7, 10 }[l];
                    t = Xml(t, "int", "GraphicsQualityLevel", q.ToString());
                    return Xml(t, "token", "SavedQualityLevel", q.ToString());
                },
            },
            new GameDef
            {
                Key = "valorant", Name = "Valorant", Procs = new[] { "VALORANT-Win64-Shipping" }, Esport = true,
                StoreId = "9NKCCHCFTHV2",
                OtherExe = () => FirstExisting("C:\\Riot Games\\VALORANT\\live\\VALORANT.exe", "D:\\Riot Games\\VALORANT\\live\\VALORANT.exe"),
                Why = "Valorant зберігає налаштування на серверах Riot і перезаписує файли — виставити треба в самій грі.",
                Advice = new[]
                {
                    new[] { "Якість матеріалів", "Низька", "Середня", "Висока", "Висока" },
                    new[] { "Якість текстур", "Низька", "Середня", "Висока", "Висока" },
                    new[] { "Якість деталей", "Низька", "Низька", "Середня", "Висока" },
                    new[] { "Згладжування", "Немає", "MSAA 2x", "MSAA 4x", "MSAA 4x" },
                    new[] { "Анізотропна фільтрація", "1x", "4x", "8x", "16x" },
                    new[] { "Віньєтка, блум, спотворення", "Вимк.", "Вимк.", "Вимк.", "Увімк." },
                },
            },
            new GameDef
            {
                Key = "dota2", Name = "Dota 2", Procs = new[] { "dota2" }, Esport = true,
                SteamId = 570, SteamExe = new[] { "dota 2 beta\\game\\bin\\win64\\dota2.exe" },
                Why = "Dota 2 перевіряє свої файли налаштувань — надійніше виставити в меню гри (Налаштування → Відео).",
                Advice = new[]
                {
                    new[] { "Загальна якість (повзунок)", "Найшвидше", "Швидко", "Збалансовано", "Найкраще" },
                    new[] { "Тіні", "Вимк.", "Низькі", "Середні", "Високі" },
                    new[] { "Текстури", "Низькі", "Середні", "Високі", "Високі" },
                    new[] { "Ефекти", "Низькі", "Середні", "Високі", "Високі" },
                    new[] { "Трава й деревця на воді", "Вимк.", "Вимк.", "Увімк.", "Увімк." },
                },
            },
            new GameDef
            {
                Key = "lol", Name = "League of Legends", Procs = new[] { "League of Legends" }, Esport = true,
                StoreId = "9PB301R051CQ",
                OtherExe = () => FirstExisting("C:\\Riot Games\\League of Legends\\LeagueClient.exe", "D:\\Riot Games\\League of Legends\\LeagueClient.exe"),
                Why = "League of Legends синхронізує налаштування з акаунтом Riot — виставити треба в самій грі (Esc → Відео).",
                Advice = new[]
                {
                    new[] { "Персонажі", "Дуже низька", "Середня", "Висока", "Дуже висока" },
                    new[] { "Довкілля", "Дуже низька", "Середня", "Висока", "Дуже висока" },
                    new[] { "Ефекти", "Дуже низька", "Середня", "Висока", "Дуже висока" },
                    new[] { "Тіні", "Без тіней", "Низька", "Середня", "Висока" },
                    new[] { "Ліміт кадрів", "Без обмеження", "Без обмеження", "144", "144" },
                },
            },
            new GameDef
            {
                Key = "gta5", Name = "GTA V", Procs = new[] { "GTA5", "GTA5_Enhanced" },
                SteamId = 271590, SteamExe = new[] { "Grand Theft Auto V\\GTA5.exe", "Grand Theft Auto V Enhanced\\GTA5_Enhanced.exe" }, Epic = "Grand Theft Auto V",
                Why = "GTA V перевіряє налаштування під час запуску й може скинути змінений файл — виставити треба в меню гри (Налаштування → Графіка).",
                Advice = new[]
                {
                    new[] { "Якість текстур", "Нормальна", "Висока", "Висока", "Дуже висока" },
                    new[] { "Якість тіней", "Нормальна", "Висока", "Висока", "Дуже висока" },
                    new[] { "Якість трави", "Нормальна", "Нормальна", "Висока", "Дуже висока" },
                    new[] { "MSAA", "Вимк.", "Вимк.", "2x", "4x" },
                    new[] { "Ефекти пост-обробки", "Нормальні", "Високі", "Дуже високі", "Ультра" },
                    new[] { "Масштаб дальності", "0%", "30%", "60%", "100%" },
                },
            },
            new GameDef
            {
                Key = "cyberpunk", Name = "Cyberpunk 2077", Procs = new[] { "Cyberpunk2077" },
                SteamId = 1091500, SteamExe = new[] { "Cyberpunk 2077\\bin\\x64\\Cyberpunk2077.exe" }, Epic = "Cyberpunk",
                Why = "Cyberpunk 2077 має складний файл налаштувань, тому надійніше вибрати пресет у меню гри (Налаштування → Графіка).",
                Advice = new[]
                {
                    new[] { "Швидкий пресет", "Низький", "Середній", "Високий", "Ультра" },
                    new[] { "DLSS / FSR", "Продуктивність", "Збалансований", "Якість", "Якість" },
                    new[] { "Трасування променів", "Вимк.", "Вимк.", "Вимк.", "Середнє" },
                    new[] { "Якість натовпу", "Низька", "Середня", "Висока", "Висока" },
                },
            },
            new GameDef
            {
                Key = "warzone", Name = "Call of Duty: Warzone", Procs = new[] { "cod", "ModernWarfare" }, Esport = true,
                SteamId = 1962663, SteamExe = new[] { "Call of Duty HQ\\cod.exe" },
                Why = "Warzone зберігає налаштування в закритому форматі — виставити треба в самій грі (Налаштування → Графіка).",
                Advice = new[]
                {
                    new[] { "Роздільна здатність текстур", "Дуже низька", "Низька", "Нормальна", "Висока" },
                    new[] { "Якість тіней", "Дуже низька", "Низька", "Нормальна", "Висока" },
                    new[] { "Масштабування (DLSS / FSR)", "Продуктивність", "Збалансований", "Якість", "Якість" },
                    new[] { "Розмиття в русі", "Вимк.", "Вимк.", "Вимк.", "Вимк." },
                    new[] { "Глибина різкості", "Вимк.", "Вимк.", "Вимк.", "Увімк." },
                },
            },
            new GameDef
            {
                Key = "rust", Name = "Rust", Procs = new[] { "RustClient" },
                SteamId = 252490, SteamExe = new[] { "Rust\\RustClient.exe" },
                Why = "Rust перезаписує свій файл під час виходу з гри — виставити треба в меню гри (Options → Graphics).",
                Advice = new[]
                {
                    new[] { "Graphics quality", "0", "2", "4", "5" },
                    new[] { "Shadow quality", "0", "1", "2", "2" },
                    new[] { "Draw distance", "1500", "2000", "2500", "3000" },
                    new[] { "Grass displacement", "Вимк.", "Вимк.", "Увімк.", "Увімк." },
                },
            },
            new GameDef
            {
                Key = "rocket", Name = "Rocket League", Procs = new[] { "RocketLeague" }, Esport = true,
                SteamId = 252950, SteamExe = new[] { "rocketleague\\Binaries\\Win64\\RocketLeague.exe" }, Epic = "Rocket League",
                Why = "Rocket League тримає частину налаштувань в акаунті Epic — виставити треба в самій грі (Settings → Video).",
                Advice = new[]
                {
                    new[] { "Quality preset", "Performance", "Quality", "High Quality", "High Quality" },
                    new[] { "Render quality", "High Performance", "High Quality", "High Quality", "High Quality" },
                    new[] { "World detail", "Performance", "Quality", "High Quality", "High Quality" },
                    new[] { "Dynamic shadows, Ambient occlusion", "Вимк.", "Вимк.", "Увімк.", "Увімк." },
                },
            },
            new GameDef
            {
                Key = "wot", Name = "World of Tanks / Мир танков", Procs = new[] { "WorldOfTanks", "Tanki" },
                SteamId = 1407200, OtherExe = () => FirstExisting("C:\\Games\\World_of_Tanks_EU\\WorldOfTanks.exe", "C:\\Games\\World_of_Tanks\\WorldOfTanks.exe", "C:\\Games\\Tanki\\Tanki.exe"),
                Why = "World of Tanks має складний файл налаштувань — виставити треба в самій грі (Налаштування → Графіка).",
                Advice = new[]
                {
                    new[] { "Якість графіки", "Мінімальна", "Середня", "Висока", "Максимальна" },
                    new[] { "Рендер", "Стандартний", "Покращений", "Покращений", "Покращений" },
                    new[] { "Якість тіней", "Вимк.", "Середня", "Висока", "Максимальна" },
                    new[] { "Дальність промальовування", "Мала", "Середня", "Висока", "Максимальна" },
                },
            },

            // ── Ігри на Unreal Engine зі звичайним GameUserSettings.ini, далі — ігри, для яких лише поради ──
            new GameDef { Key = "rivals", Name = "Marvel Rivals", SteamId = 2767030, Esport = true, Procs = new[] { "Marvel-Win64-Shipping" },
                Files = () => UnrealFiles("Marvel"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "finals", Name = "THE FINALS", SteamId = 2073850, Esport = true, Procs = new[] { "Discovery", "Discovery-d" },
                Files = () => UnrealFiles("Discovery"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "arcraiders", Name = "ARC Raiders", SteamId = 1808500, Procs = new[] { "PioneerGame" },
                Files = () => UnrealFiles("PioneerGame"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "dbd", Name = "Dead by Daylight", SteamId = 381210, Procs = new[] { "DeadByDaylight-Win64-Shipping", "DeadByDaylight-EGS-Shipping" },
                Files = () => UnrealFiles("DeadByDaylight"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "palworld", Name = "Palworld", SteamId = 1623730, Procs = new[] { "Palworld-Win64-Shipping" },
                Files = () => UnrealFiles("Pal"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "satisfactory", Name = "Satisfactory", SteamId = 526870, Procs = new[] { "FactoryGameSteam-Win64-Shipping", "FactoryGameEGS-Win64-Shipping" },
                Files = () => UnrealFiles("FactoryGame"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "hogwarts", Name = "Hogwarts Legacy", SteamId = 990080, Weight = 1, Procs = new[] { "HogwartsLegacy" },
                Files = () => UnrealFiles("Hogwarts Legacy"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "readyornot", Name = "Ready or Not", SteamId = 1144200, Procs = new[] { "ReadyOrNotSteam-Win64-Shipping", "ReadyOrNot-Win64-Shipping" },
                Files = () => UnrealFiles("ReadyOrNot"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "expedition33", Name = "Clair Obscur: Expedition 33", SteamId = 1903340, Weight = 1, Procs = new[] { "SandFall-Win64-Shipping" },
                Files = () => UnrealFiles("Sandfall"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "squad", Name = "Squad", SteamId = 393380, Procs = new[] { "SquadGame" },
                Files = () => UnrealFiles("SquadGame"), Apply = Unreal, Advice = Modern, Why = NoFile },
            new GameDef { Key = "stalker2", Name = "S.T.A.L.K.E.R. 2: Серце Чорнобиля", SteamId = 1643320, Weight = 1, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "bf6", Name = "Battlefield 6", SteamId = 2807960, Esport = true, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "r6", Name = "Rainbow Six Siege", SteamId = 359550, Esport = true, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "overwatch", Name = "Overwatch", SteamId = 2357570, Esport = true, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "deadlock", Name = "Deadlock", SteamId = 1422450, Esport = true, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "fc26", Name = "EA SPORTS FC 26", SteamId = 3405690, Advice = Classic, Why = MenuOnly },
            new GameDef { Key = "warthunder", Name = "War Thunder", SteamId = 236390, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "tarkov", Name = "Escape from Tarkov", SteamId = 3932890, Weight = 1, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "dayz", Name = "DayZ", SteamId = 221100, Advice = Classic, Why = MenuOnly },
            new GameDef { Key = "helldivers", Name = "Helldivers 2", SteamId = 553850, Weight = 1, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "rdr2", Name = "Red Dead Redemption 2", SteamId = 1174180, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "witcher3", Name = "The Witcher 3: Wild Hunt", SteamId = 292030, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "eldenring", Name = "Elden Ring", SteamId = 1245620, Advice = Classic, Why = MenuOnly },
            new GameDef { Key = "bg3", Name = "Baldur's Gate 3", SteamId = 1086940, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "wukong", Name = "Black Myth: Wukong", SteamId = 2358720, Weight = 1, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "ark", Name = "ARK: Survival Ascended", SteamId = 2399830, Weight = 1, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "forza5", Name = "Forza Horizon 5", SteamId = 1551360, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "ets2", Name = "Euro Truck Simulator 2", SteamId = 227300, Weight = -1, Advice = Classic, Why = MenuOnly },
            new GameDef { Key = "beamng", Name = "BeamNG.drive", SteamId = 284160, Advice = Classic, Why = MenuOnly },
            new GameDef { Key = "seaofthieves", Name = "Sea of Thieves", SteamId = 1172620, Advice = Classic, Why = MenuOnly },
            new GameDef { Key = "warframe", Name = "Warframe", SteamId = 230410, Weight = -1, Advice = Modern, Why = MenuOnly },
            new GameDef { Key = "tf2", Name = "Team Fortress 2", SteamId = 440, Esport = true, Weight = -1, Advice = Classic, Why = MenuOnly },
            new GameDef { Key = "sims4", Name = "The Sims 4", SteamId = 1222670, Weight = -1, Advice = Classic, Why = MenuOnly },
            new GameDef { Key = "phasmophobia", Name = "Phasmophobia", SteamId = 739630, Advice = Classic, Why = MenuOnly },
            new GameDef { Key = "valheim", Name = "Valheim", SteamId = 892970, Advice = Classic, Why = MenuOnly },
        };

        public static GameDef Find(string key) { return All.FirstOrDefault(g => g.Key == key); }

        // ── Чи встановлена гра й де її файли ──
        public static List<string> FilesOf(GameDef g)
        {
            if (!g.CanWrite) return new List<string>();
            try { return g.Files(); } catch { return new List<string>(); }
        }

        public static bool Running(GameDef g)
        {
            foreach (string n in g.Procs)
            {
                Process[] ps;
                try { ps = Process.GetProcessesByName(n); } catch { continue; }
                bool hit = false;
                foreach (var p in ps)
                    using (p)
                    {
                        // Minecraft працює в javaw — рахуємо лише вікно з «Minecraft» у назві.
                        if (n == "javaw") { try { if (p.MainWindowTitle.IndexOf("Minecraft", StringComparison.OrdinalIgnoreCase) >= 0) hit = true; } catch { } }
                        else hit = true;
                    }
                if (hit) return true;
            }
            return false;
        }

        // ── Пресети: застосувати, повернути ──
        // Повертає null при успіху або текст помилки для людини.
        public static string ApplyPreset(GameDef g, int level)
        {
            LastChanges = "";
            if (!g.CanWrite) return g.Why;
            if (Running(g)) return "Спершу закрий " + g.Name + " — гра перезапише налаштування, коли вийдеш із неї.";
            var files = FilesOf(g);
            if (files.Count == 0) return "Не знайшов файлу налаштувань " + g.Name + ". Запусти гру хоча б раз, щоб вона його створила.";
            int changed = 0, total = 0;
            foreach (string f in files)
            {
                try
                {
                    Encoding enc;
                    string text = Read(f, out enc);
                    string fresh = g.Apply(text, level);
                    total++;
                    if (fresh == text) continue;
                    Backup(g, f);
                    Write(f, fresh, enc);
                    changed++;
                }
                catch (Exception ex) { return "Не вдалося змінити файл: " + ex.Message; }
            }
            if (changed == 0 && LastChanges == "") return "У файлі " + g.Name + " не знайшлося знайомих налаштувань — нічого не змінено.";
            Settings.Set("GamePreset_" + g.Key, level.ToString());
            return null;
        }

        public static bool HasBackup(GameDef g)
        {
            return File.Exists(Path.Combine(BackupRoot, g.Key, "files.txt"));
        }

        public static string Restore(GameDef g)
        {
            if (!g.CanWrite) return "Цю гру програма не змінює, тож і повертати нічого — налаштування стоять ті, що ти виставив у грі.";
            if (Running(g)) return "Спершу закрий " + g.Name + ".";
            string dir = Path.Combine(BackupRoot, g.Key), map = Path.Combine(dir, "files.txt");
            if (!File.Exists(map)) return "Немає збереженої копії — програма ще не змінювала налаштувань " + g.Name + ".";
            try
            {
                foreach (string line in File.ReadAllLines(map))
                {
                    var p = line.Split('|');
                    if (p.Length != 2) continue;
                    string src = Path.Combine(dir, p[0]);
                    if (!File.Exists(src)) continue;
                    var attr = File.Exists(p[1]) ? File.GetAttributes(p[1]) : FileAttributes.Normal;
                    if (File.Exists(p[1]) && (attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(p[1], attr & ~FileAttributes.ReadOnly);
                    File.Copy(src, p[1], true);
                    if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(p[1], attr);
                }
                Directory.Delete(dir, true);
                Settings.Set("GamePreset_" + g.Key, "");
                return null;
            }
            catch (Exception ex) { return "Не вдалося повернути: " + ex.Message; }
        }

        public static int CurrentPreset(GameDef g)
        {
            int v;
            return int.TryParse(Settings.Get("GamePreset_" + g.Key, ""), out v) && v >= 0 && v < 4 ? v : -1;
        }

        // Копію робимо лише перед першою зміною: «Повернути як було» — це стан до втручання програми.
        static void Backup(GameDef g, string file)
        {
            string dir = Path.Combine(BackupRoot, g.Key), map = Path.Combine(dir, "files.txt");
            Directory.CreateDirectory(dir);
            var lines = File.Exists(map) ? File.ReadAllLines(map).ToList() : new List<string>();
            if (lines.Any(l => l.EndsWith("|" + file, StringComparison.OrdinalIgnoreCase))) return;
            string name = lines.Count + "_" + Path.GetFileName(file);
            File.Copy(file, Path.Combine(dir, name), true);
            lines.Add(name + "|" + file);
            File.WriteAllLines(map, lines);
        }

        static string Read(string f, out Encoding enc)
        {
            using (var r = new StreamReader(f, new UTF8Encoding(false), true))
            {
                string t = r.ReadToEnd();
                enc = r.CurrentEncoding;
                return t;
            }
        }

        static void Write(string f, string text, Encoding enc)
        {
            // Зберігаємо як було: той самий BOM (або без нього) і атрибут «лише читання».
            byte[] head = new byte[4];
            int n;
            using (var s = File.OpenRead(f)) n = s.Read(head, 0, 4);
            bool bom = n >= 3 && head[0] == 0xEF && head[1] == 0xBB && head[2] == 0xBF;
            if (enc is UTF8Encoding) enc = new UTF8Encoding(bom);
            var attr = File.GetAttributes(f);
            if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr & ~FileAttributes.ReadOnly);
            File.WriteAllText(f, text, enc);
            if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr);
        }

        // ── Формати файлів: змінюємо лише ключі, що вже є ──
        static void Note(string key, string val)
        {
            LastChanges += (LastChanges == "" ? "" : ", ") + key + " = " + val;
        }

        // Source 2 / Respawn: "setting.ключ"   "значення"
        static string Kv(string t, Dictionary<string, int[]> map, int l)
        {
            foreach (var kv in map)
            {
                string val = kv.Value[l].ToString();
                var re = new Regex("(\"" + Regex.Escape(kv.Key) + "\"\\s+\")([^\"]*)(\")", RegexOptions.IgnoreCase);
                if (re.IsMatch(t)) { t = re.Replace(t, m => m.Groups[1].Value + val + m.Groups[3].Value); Note(kv.Key.Replace("setting.", ""), val); }
            }
            return t;
        }

        // Unreal Engine: sg.XxxQuality=0..3 у [ScalabilityGroups]; роздільну здатність (ResolutionQuality) не чіпаємо.
        static string Unreal(string t, int l)
        {
            var re = new Regex(@"^(\s*sg\.(?!ResolutionQuality)\w+Quality\s*=\s*)(\d+)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            bool any = false;
            t = re.Replace(t, m => { any = true; return m.Groups[1].Value + l; });
            if (any) Note("усі групи якості (sg.*Quality)", l.ToString());
            return t;
        }

        // Minecraft: ключ:значення
        static string Colon(string t, Dictionary<string, string[]> map, int l)
        {
            foreach (var kv in map)
            {
                string val = kv.Value[l];
                var re = new Regex("^(" + Regex.Escape(kv.Key) + ":)(.*)$", RegexOptions.Multiline);
                if (re.IsMatch(t)) { t = re.Replace(t, m => m.Groups[1].Value + val + (m.Groups[2].Value.EndsWith("\r") ? "\r" : "")); Note(kv.Key, val); }
            }
            return t;
        }

        // Roblox: <int name="Ключ">значення</int>
        static string Xml(string t, string tag, string name, string val)
        {
            var re = new Regex("(<" + tag + " name=\"" + Regex.Escape(name) + "\">)([^<]*)(</" + tag + ">)");
            if (re.IsMatch(t)) { t = re.Replace(t, m => m.Groups[1].Value + val + m.Groups[3].Value); Note(name, val); }
            return t;
        }

        // ── Пошук файлів ──
        static List<string> Existing(params string[] paths) { return paths.Where(File.Exists).ToList(); }

        // Unreal Engine: %LOCALAPPDATA%\<гра>\Saved\Config\<Windows | WindowsClient | WindowsNoEditor>\GameUserSettings.ini
        static List<string> UnrealFiles(string folder)
        {
            string dir = Path.Combine(Local, folder, "Saved", "Config");
            return Existing(new[] { "Windows", "WindowsClient", "WindowsNoEditor" }.Select(p => Path.Combine(dir, p, "GameUserSettings.ini")).ToArray());
        }

        // Чи встановлена гра на цьому ПК: запис у бібліотеці Steam, .exe, Epic або список встановлених програм Windows.
        // Самого файлу налаштувань замало: він лишається й після видалення гри (виняток — Minecraft, у нього різні лаунчери).
        static readonly Dictionary<string, bool> here = new Dictionary<string, bool>();
        public static bool Installed(GameDef g)
        {
            bool v;
            if (here.TryGetValue(g.Key, out v)) return v;
            v = ExeOf(g) != null || g.Key == "minecraft" && FilesOf(g).Count > 0;
            if (!v && g.SteamId > 0)
                foreach (string lib in SteamLibraries())
                    try { if (File.Exists(Path.Combine(lib, "steamapps", "appmanifest_" + g.SteamId + ".acf"))) v = true; } catch { }
            if (!v) v = Programs().Any(p => SameGame(p, g.Name));
            return here[g.Key] = v;
        }

        // Перечитати, що встановлено (щоразу, коли відкривають сторінку: гру могли щойно поставити або видалити).
        public static void Rescan() { here.Clear(); exeCache.Clear(); steamLibs = null; epicGames = null; programs = null; }

        static List<string> programs;
        static List<string> Programs()
        {
            if (programs != null) return programs;
            var res = new List<string>();
            var roots = new[]
            {
                new { Hive = Microsoft.Win32.RegistryHive.LocalMachine, View = Microsoft.Win32.RegistryView.Registry64 },
                new { Hive = Microsoft.Win32.RegistryHive.LocalMachine, View = Microsoft.Win32.RegistryView.Registry32 },
                new { Hive = Microsoft.Win32.RegistryHive.CurrentUser, View = Microsoft.Win32.RegistryView.Default },
            };
            foreach (var r in roots)
                try
                {
                    using (var b = Microsoft.Win32.RegistryKey.OpenBaseKey(r.Hive, r.View))
                    using (var k = b.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall"))
                        if (k != null)
                            foreach (string n in k.GetSubKeyNames())
                            {
                                if (n.StartsWith("Steam App", StringComparison.OrdinalIgnoreCase)) continue;   // Steam перевіряємо за його бібліотекою
                                using (var a = k.OpenSubKey(n))
                                {
                                    string d = a == null ? null : a.GetValue("DisplayName") as string;
                                    if (!string.IsNullOrEmpty(d)) res.Add(d);
                                }
                            }
                }
                catch { }
            return programs = res;
        }

        // «Battlefield™ 6» і «Battlefield 6» — та сама гра. Коротку назву порівнюємо лише повністю, щоб «Rust» не збігся з чужою програмою.
        public static bool SameGame(string program, string game)
        {
            Func<string, string> norm = t => new string(t.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            string p = norm(program), g = norm(game.Split('/')[0]);
            return p == g || g.Length >= 8 && p.StartsWith(g) || g.Length >= 12 && p.Contains(g);
        }

        static List<string> Glob(string dir, string pattern)
        {
            try { return Directory.Exists(dir) ? Directory.GetFiles(dir, pattern).ToList() : new List<string>(); }
            catch { return new List<string>(); }
        }

        // Файл у теці кожного акаунта Steam: userdata\<id>\…
        static List<string> SteamUserFiles(string rel)
        {
            var res = new List<string>();
            string ud = Path.Combine(Cleaner.SteamPath(), "userdata");
            try
            {
                if (Directory.Exists(ud))
                    foreach (string acc in Directory.GetDirectories(ud))
                    {
                        string f = Path.Combine(acc, rel);
                        if (File.Exists(f)) res.Add(f);
                    }
            }
            catch { }
            return res;
        }

        // ── Де встановлена гра (для значка) і чи є її обкладинка в кеші Steam на цьому ПК ──
        static List<string> steamLibs;
        static List<string> SteamLibraries()
        {
            if (steamLibs != null) return steamLibs;
            var res = new List<string>();
            string steam = Cleaner.SteamPath();
            res.Add(steam);
            try
            {
                string vdf = Path.Combine(steam, "steamapps\\libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        res.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            }
            catch { }
            return steamLibs = res.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        static List<Tuple<string, string>> epicGames;
        static List<Tuple<string, string>> EpicInstalled()
        {
            if (epicGames != null) return epicGames;
            var res = new List<Tuple<string, string>>();
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic\\EpicGamesLauncher\\Data\\Manifests");
                if (Directory.Exists(dir))
                    foreach (string f in Directory.GetFiles(dir, "*.item"))
                    {
                        string t = File.ReadAllText(f);
                        var name = Regex.Match(t, "\"DisplayName\"\\s*:\\s*\"([^\"]*)\"");
                        var loc = Regex.Match(t, "\"InstallLocation\"\\s*:\\s*\"([^\"]*)\"");
                        var exe = Regex.Match(t, "\"LaunchExecutable\"\\s*:\\s*\"([^\"]*)\"");
                        if (name.Success && loc.Success && exe.Success)
                            res.Add(Tuple.Create(name.Groups[1].Value, Path.Combine(Regex.Unescape(loc.Groups[1].Value), Regex.Unescape(exe.Groups[1].Value))));
                    }
            }
            catch { }
            return epicGames = res;
        }

        static readonly Dictionary<string, string> exeCache = new Dictionary<string, string>();

        // Шлях до .exe встановленої гри (для значка в списку) або null.
        public static string ExeOf(GameDef g)
        {
            string hit;
            if (exeCache.TryGetValue(g.Key, out hit)) return hit;
            hit = null;
            try
            {
                if (g.SteamExe != null)
                    foreach (string lib in SteamLibraries())
                        foreach (string rel in g.SteamExe)
                        {
                            string f = Path.Combine(lib, "steamapps\\common", rel);
                            if (hit == null && File.Exists(f)) hit = f;
                        }
                if (hit == null)
                {
                    var e = EpicInstalled().FirstOrDefault(x => (g.Epic != null ? x.Item1.IndexOf(g.Epic, StringComparison.OrdinalIgnoreCase) >= 0 : SameGame(x.Item1, g.Name)) && File.Exists(x.Item2));
                    if (e != null) hit = e.Item2;
                }
                if (hit == null && g.OtherExe != null) hit = g.OtherExe();
            }
            catch { }
            exeCache[g.Key] = hit;
            return hit;
        }

        // Обкладинка з кешу Steam на цьому ПК (Steam сам зберігає її для своєї бібліотеки) або null.
        public static string CoverOf(GameDef g)
        {
            if (g.SteamId == 0) return null;
            try
            {
                string lc = Path.Combine(Cleaner.SteamPath(), "appcache\\librarycache");
                string old = Path.Combine(lc, g.SteamId + "_header.jpg");
                if (File.Exists(old)) return old;
                string dir = Path.Combine(lc, g.SteamId.ToString());
                if (Directory.Exists(dir))
                {
                    var f = Directory.GetFiles(dir, "header.jpg", SearchOption.AllDirectories).FirstOrDefault()
                        ?? Directory.GetFiles(dir, "library_header.jpg", SearchOption.AllDirectories).FirstOrDefault();
                    if (f != null) return f;
                }
            }
            catch { }
            return null;
        }

        static string FirstExisting(params string[] paths) { return paths.FirstOrDefault(File.Exists); }

        static string LatestIn(string dir, string exe)
        {
            try
            {
                if (!Directory.Exists(dir)) return null;
                return Directory.GetDirectories(dir).Select(d => Path.Combine(d, exe)).Where(File.Exists)
                    .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            }
            catch { return null; }
        }

        // ── Автоналаштування: рівень за відеокартою, пам'яттю й екраном ──
        public static string GpuName = "";
        public static double RamGb = double.NaN;
        public static int ScreenW;

        // 0..3: наскільки потужна відеокарта (приблизно, за назвою).
        public static int GpuTier()
        {
            string n = (GpuName ?? "").ToUpperInvariant();
            int t = 0;
            Match m;
            if ((m = Regex.Match(n, @"RTX\s*(\d{2})(\d{2})")).Success)
            {
                int gen = int.Parse(m.Groups[1].Value), cls = int.Parse(m.Groups[2].Value);
                if (gen >= 40) t = cls >= 70 ? 3 : 2;
                else if (gen == 30) t = cls >= 80 ? 3 : cls >= 60 ? 2 : 1;
                else t = cls >= 70 ? 2 : 1;   // RTX 20
            }
            else if ((m = Regex.Match(n, @"GTX\s*(\d{3,4})")).Success)
            {
                int v = int.Parse(m.Groups[1].Value);
                t = v >= 1060 ? 1 : 0;   // GTX 1060 і новіші (зокрема 1650/1660) — середній рівень
            }
            else if ((m = Regex.Match(n, @"RX\s*(\d{4})")).Success)
            {
                int v = int.Parse(m.Groups[1].Value);
                if (v >= 9000) t = 3;
                else if (v >= 7000) t = v >= 7800 ? 3 : 2;
                else if (v >= 6000) t = v >= 6600 ? 2 : 1;
                else if (v >= 5000) t = v >= 5600 ? 1 : 0;
                else t = 0;
            }
            else if ((m = Regex.Match(n, @"RX\s*(\d{3})\b")).Success) t = int.Parse(m.Groups[1].Value) >= 570 ? 1 : 0;   // RX 570/580/590
            else if (Regex.IsMatch(n, @"ARC\s*(A7|B5|B7)")) t = 2;
            else if (Regex.IsMatch(n, @"ARC\s*A")) t = 1;
            if (n.Contains("LAPTOP") && t >= 2) t--;   // ноутбучна версія слабша за настільну
            return t;
        }

        public static int Recommend(GameDef g)
        {
            int t = GpuTier();
            if (ScreenW >= 3800) t--;                              // 4K — у 2,25 раза більше пікселів
            if (!double.IsNaN(RamGb) && RamGb < 12) t = Math.Min(t, 1);
            t -= g.Weight;
            if (g.Esport) t--;                                     // у змагальних іграх кадри важливіші
            return Math.Max(0, Math.Min(3, t));
        }

        public static string Hardware()
        {
            string gpu = string.IsNullOrEmpty(GpuName) ? "відеокарту не визначено" : GpuName;
            string ram = double.IsNaN(RamGb) ? "" : " · " + Math.Round(RamGb) + " ГБ пам'яті";
            string scr = ScreenW > 0 ? " · екран " + ScreenW + " пікс. завширшки" : "";
            return gpu + ram + scr;
        }
    }
}
