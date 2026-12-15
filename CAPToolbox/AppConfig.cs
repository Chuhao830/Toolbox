using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Toolbox
{
    /// <summary>
    /// 便携配置：config.json 与 data\ 均放在 exe 同目录，不写系统盘 / 注册表。
    /// 字段：圆角模式、主题色、关闭按钮最小化到托盘、首次托盘提示、仓库地址。
    /// </summary>
    public class AppConfig
    {
        public string RadiusMode { get; set; } = "auto";   // auto / square / round
        public string Theme { get; set; } = "teal";        // teal / blue / green / orange / gray
        public bool MinimizeToTray { get; set; } = true;   // 方案 B：X 最小化到托盘
        public bool ShowTrayHint { get; set; } = true;      // 首次点 X 弹气泡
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

        public static string ConfigPath => Path.Combine(ExeDir, "config.json");
        public static string DataDir => Path.Combine(ExeDir, "data");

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
            if (IsSingleFile) return;   // 单文件版零写入：偏好仅本次运行生效，不写 config.json
            try
            {
                Directory.CreateDirectory(ExeDir);
                File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, JsonOpt));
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

        /// <summary>实际生效的圆角：auto 时 Win11 圆角、Win10 直角；square/round 强制。</summary>
        public string EffectiveRadius
        {
            get
            {
                if (RadiusMode == "square") return "square";
                if (RadiusMode == "round") return "round";
                return IsWin11 ? "round" : "square";
            }
        }

        // 主题色板（与效果图一致）
        public static readonly (string Key, string Name, int R, int G, int B)[] Themes =
        {
            ("teal",   "CAP 青绿（默认，参照原版）", 0x13, 0xA8, 0x9A),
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
