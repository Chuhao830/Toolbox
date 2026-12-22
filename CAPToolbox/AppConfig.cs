using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Toolbox
{
    /// <summary>
    /// 便携配置。便携文件夹版把 config.json 与 data\ 放在 exe 同目录（绿色便携，不写系统盘 / 注册表）；
    /// 单文件版不往 exe 目录写东西，配置文件放 %LocalAppData%\Toolbox\config.json，设置同样跨次启动保留。
    /// 字段：圆角模式、主题色、关闭按钮最小化到托盘、首次托盘提示、仓库地址。
    /// </summary>
    public class AppConfig
    {
        public string RadiusMode { get; set; } = "square";   // v1.5.9 起两态手动互换：square（直角）/ round（圆角），不再有 auto
        public string Theme { get; set; } = "teal";        // teal / blue / green / orange / gray
        public string ColorMode { get; set; } = "system";   // v1.5.62：system（跟随系统）/ light（浅色）/ dark（深色）
        public bool MinimizeToTray { get; set; } = true;   // 方案 B：X 最小化到托盘
        public bool ShowTrayHint { get; set; } = false;     // v1.5.15 起不再弹气泡（字段保留兼容旧配置）
        public string RepoUrl { get; set; } = "https://github.com/Chuhao830/Toolbox";

        private static readonly JsonSerializerOptions JsonOpt = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static string ExeDir
        {
            get
            {
                try
                {
                    string p = Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(p)) return Path.GetDirectoryName(p);
                }
                catch { }
                return AppContext.BaseDirectory;
            }
        }

        /// <summary>
        /// 是否为单文件自包含发布（单个 工具箱_v1.5.2.exe）：其同目录没有 Toolbox.dll。
        /// 单文件版零写入（不建 data/config/日志，桌面不留文件，偏好仅本次运行内存生效）；
        /// 便携文件夹版（免解压 zip，含 Toolbox.dll）保持程序同级 data/config/日志的绿色便携存储。
        /// </summary>
        public static bool IsSingleFile
        {
            get
            {
                try
                {
                    string exeDir = Path.GetDirectoryName(Environment.ProcessPath);
                    if (string.IsNullOrEmpty(exeDir)) return false;
                    return !File.Exists(Path.Combine(exeDir, "Toolbox.dll"));
                }
                catch { return false; }
            }
        }

        /// <summary>
        /// 配置文件位置：
        /// 便携文件夹版（免解压 zip，含 Toolbox.dll）写程序同级的 config.json（绿色便携）；
        /// 单文件版不往桌面/exe 目录写东西，改写到 %LocalAppData%\Toolbox\config.json，
        /// 这样换版本、挪位置后主题/圆角/托盘等设置依然保留（下次启动继续生效）。
        /// </summary>
        public static string ConfigPath
        {
            get
            {
                if (IsSingleFile)
                {
                    try
                    {
                        string dir = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Toolbox");
                        return Path.Combine(dir, "config.json");
                    }
                    catch { return Path.Combine(ExeDir, "config.json"); }
                }
                return Path.Combine(ExeDir, "config.json");
            }
        }
        /// <summary>便携版的数据目录（exe 同级 data）；单文件版不允许使用，只能走 StoreDir。</summary>
        public static string DataDir => Path.Combine(ExeDir, "data");

        /// <summary>
        /// v1.6.1（用户：单文件 exe 同目录冒出了以前没有的 data 文件夹）：
        /// 运行时持久化（计算器历史、汇率缓存）统一走这里 ——
        /// 便携版 = exe 同级 data（绿色便携）；
        /// 单文件版 = %LocalAppData%\Toolbox（与 config.json 同处，绝不写 exe 目录）。
        /// </summary>
        public static string StoreDir
        {
            get
            {
                if (!IsSingleFile) return DataDir;
                try
                {
                    return Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Toolbox");
                }
                catch { return Path.Combine(Path.GetTempPath(), "Toolbox"); }
            }
        }

        /// <summary>建好持久化目录（单文件版建在 %LocalAppData%\Toolbox，不碰 exe 目录）。</summary>
        public static void EnsureStoreDir()
        {
            try { Directory.CreateDirectory(StoreDir); } catch { }
        }

        /// <summary>
        /// v1.6.1：把 v1.6.0 误建在 exe 同级 data 里的运行时文件搬到 %LocalAppData%\Toolbox，
        /// 搬空后删掉空目录，恢复单文件版“exe 目录零写入”的约定。便携版不动。
        /// </summary>
        public static void MigrateLegacyDataDir()
        {
            if (!IsSingleFile) return;
            try
            {
                string legacy = DataDir;
                if (!Directory.Exists(legacy)) return;
                string store = StoreDir;
                Directory.CreateDirectory(store);
                string[] names = { "calc_history.txt", "rates.json" };
                foreach (var n in names)
                {
                    try
                    {
                        string src = Path.Combine(legacy, n);
                        if (!File.Exists(src)) continue;
                        string dst = Path.Combine(store, n);
                        if (File.Exists(dst)) { File.Delete(src); continue; }   // 新位置已有：删旧留新
                        File.Move(src, dst);
                    }
                    catch { }
                }
                // 只剩空目录（或已无文件）时删除；用户自己放进去的东西一律不碰
                try
                {
                    if (Directory.GetFileSystemEntries(legacy).Length == 0) Directory.Delete(legacy);
                }
                catch { }
            }
            catch { }
        }

        public static AppConfig Current { get; set; } = new AppConfig();

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var txt = File.ReadAllText(ConfigPath);
                    var cfg = JsonSerializer.Deserialize<AppConfig>(txt);
                    if (cfg != null)
                    {
                        Current = cfg;
                        return cfg;
                    }
                }
            }
            catch (Exception ex) { DiagLog.Write("读取 config.json 失败(用默认): " + ex.Message); }
            Current = new AppConfig();
            return Current;
        }

        public void Save()
        {
            // v1.5.58 起：单文件版也持久化设置（写到 %LocalAppData%\Toolbox\config.json），
            // 保证主题色、圆角、关闭按钮最小化到托盘等选项下次启动继续有效。
            try
            {
                string path = ConfigPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOpt));
                Current = this;
            }
            catch (Exception ex) { DiagLog.Write("保存 config.json 失败: " + ex.Message); }
        }

        public static void EnsureDataDir()
        {
            if (IsSingleFile) return;   // 单文件版不创建 data 目录
            try { Directory.CreateDirectory(DataDir); } catch { }
        }

        /// <summary>Windows 内部版本号（注册表 CurrentBuild 最可靠，不受 manifest 兼容声明影响）。</summary>
        public static int WindowsBuild
        {
            get
            {
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    {
                        if (k != null && int.TryParse(k.GetValue("CurrentBuild") as string, out int b)) return b;
                    }
                }
                catch { }
                return 0;
            }
        }

        public static bool IsWin11 => WindowsBuild >= 22000;

        /// <summary>系统当前是否为「深色应用模式」（Win10 1809+ 设置 → 个性化 → 颜色 → 默认应用模式）。</summary>
        public static bool SystemPrefersDark
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(
                        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    {
                        var v = k == null ? null : k.GetValue("AppsUseLightTheme");
                        if (v is int i) return i == 0;
                    }
                }
                catch { }
                return false;
            }
        }

        /// <summary>实际生效的明暗：system 时读系统设置，否则按用户所选（v1.5.62）。</summary>
        public string EffectiveColorMode
        {
            get
            {
                if (ColorMode == "dark") return "dark";
                if (ColorMode == "light") return "light";
                return SystemPrefersDark ? "dark" : "light";
            }
        }

        /// <summary>实际生效的圆角：v1.5.9 起只有两态手动切换，square=直角、round=圆角（旧配置里的 auto 一律按直角处理）。</summary>
        public string EffectiveRadius
        {
            get { return RadiusMode == "round" ? "round" : "square"; }
        }

        // 主题色板（与效果图一致）
        public static readonly (string Key, string Name, int R, int G, int B)[] Themes =
        {
            ("teal",   "青绿（默认）", 0x13, 0xA8, 0x9A),
            ("blue",   "工程蓝",                     0x3B, 0x6F, 0xE0),
            ("green",  "安全绿",                     0x2E, 0xAE, 0x6B),
            ("orange", "警示橙",                     0xE0, 0x8A, 0x1E),
            ("gray",   "深灰",                       0x4A, 0x55, 0x5C)
        };

        public static (int R, int G, int B) ThemeRgb(string key)
        {
            foreach (var t in Themes) if (t.Key == key) return (t.R, t.G, t.B);
            return (0x13, 0xA8, 0x9A);
        }
    }
}
