using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Toolbox
{
    internal static class Program
    {
        /// <summary>v1.6.3：进程启动时刻（CI 性能探针用；正常运行零开销）。</summary>
        internal static readonly System.Diagnostics.Stopwatch Boot = System.Diagnostics.Stopwatch.StartNew();

        [STAThread]
        static void Main(string[] args)
        {
            Boot.Restart();   // 静态字段首次被触碰才初始化，这里显式起表，BOOT 才是真的「进程起来到现在」
            // 诊断模式判定提前到日志初始化之前（单文件正常运行时零写入，仅诊断模式写 %TEMP%）
            bool diag =
                (args != null && Array.Exists(args, a => a != null && a.IndexOf("--diag", StringComparison.OrdinalIgnoreCase) >= 0)) ||
                (Safe(() => AppEnv.ExePath) ?? "").IndexOf("诊断", StringComparison.Ordinal) >= 0 ||
                (Safe(() => AppEnv.ExePath) ?? "").ToLowerInvariant().Contains("diag");

            DiagLog.Init(diag);
            try
            {
                AppConfig.Load();
                AppConfig.EnsureDataDir();
                AppConfig.EnsureStoreDir();   // v1.6.1：单文件版落到 %LocalAppData%\Toolbox，exe 目录保持干净
                AppConfig.MigrateLegacyDataDir();
                // v1.5.62：先定明暗（system 时读系统设置），再算主题色——深色下主题色要往亮派生
                if ((Safe(() => Environment.GetEnvironmentVariable("TOOLBOX_SHOT_DARK")) ?? "") == "1")
                    AppConfig.Current.ColorMode = "dark";   // CI 截图钩子：强制深色取证
                Theme.ApplyColorMode(AppConfig.Current.EffectiveColorMode);
                Theme.ApplyTheme(AppConfig.Current.Theme);
                DiagLog.Write("配置已加载: " + AppConfig.ConfigPath + "  圆角=" + AppConfig.Current.EffectiveRadius + "  主题=" + AppConfig.Current.Theme + "  明暗=" + AppConfig.Current.EffectiveColorMode + "  托盘=" + AppConfig.Current.MinimizeToTray);
            }
            catch (Exception ex) { DiagLog.Write("配置/主题初始化失败(继续默认): " + ex.Message); }
            DiagLog.Write("================ 工具箱 启动 ================");
            DiagLog.Write("进程路径 ProcessPath : " + Safe(() => AppEnv.ExePath));
            DiagLog.Write("程序目录 BaseDirectory: " + AppContext.BaseDirectory);
            DiagLog.Write("当前目录 CurrentDir  : " + Safe(() => Environment.CurrentDirectory));
            DiagLog.Write("操作系统 OSVersion   : " + Environment.OSVersion);
            DiagLog.Write("64位系统/进程        : " + Environment.Is64BitOperatingSystem + " / " + Environment.Is64BitProcess);
            DiagLog.Write("CLR 版本             : " + Environment.Version);
            DiagLog.Write("命令行参数           : " + (args == null || args.Length == 0 ? "(无)" : string.Join(" ", args)));
            TryLogWindowsVersion();

            // 全局异常钩子：任何未捕获异常都写日志并弹窗，避免“双击无任何提示”
            Application.ThreadException += (s, e) =>
            {
                ShowFatal(e.Exception, "UI 线程异常");
                try { Application.Exit(); } catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                ShowFatal(e.ExceptionObject as Exception, "未处理异常(致命)");
            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                DiagLog.Write("后台任务异常: " + e.Exception);
                e.SetObserved();
            };

            try
            {
#if NET48
                // v1.6.8 修：.NET Framework 4.8 没有 SetHighDpiMode，且它默认不走 PerMonitorV2——
                // 一旦 manifest 声明 PerMonitorV2（系统不帮它缩窗口），WinForms 却按 96 逻辑尺寸排版，
                // 结果 g.DpiY=120 而控件矩形仍按 96 算：字被放大 25% 塞进没放大的框里，
                // 表现为数字被截断/中间开缝（用户截图里的 "7 .85"、体积只显示 "0"）。
                // 改为 system-aware：系统给出 DPI，WinForms 按同一 DPI 缩放控件，字与框同比例。
                AppEnv.SetSystemDpiAware();
#else
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
#endif
                Application.EnableVisualStyles();
                Application.AddMessageFilter(new ComboWheelFilter());   // v1.5.34：下拉框支持鼠标滚轮切换
                Application.SetCompatibleTextRenderingDefault(false);
            }
            catch (Exception ex)
            {
                DiagLog.Write("WinForms 初始化异常(继续): " + ex);
            }

            if (diag)
            {
                RunDiagnostic();
                return;
            }

            // CI 截图钩子：--shot-w=1366 强制主窗口宽度、--shot-h=1400 强制高度（仅自动化截图用，普通用户不传，零影响）
            int shotW = 0, shotH = 0;
            bool shotTip = false;   // CI 钩子：--shot-tip 让“已复制”提示常驻，便于截图核对位置
            string shotProfiles = null;   // CI 钩子：--shot-profiles=<dir> 把各牙型示意图离屏渲染成 PNG（核对标注用）
            bool shotShowAll = false;
            bool shotFit = false;   // v1.6.8 CI 钩子：--shot-fit 直接进配合公差视图     // CI 钩子：--shot-showall 公差页启动即勾选“显示全部代号”（核对 28 列观感）
            string shotShapes = null;     // CI 钩子：--shot-shapes=<dir> 把质量页 6 个示意图离屏渲染成 PNG 后退出
            string shotCalc = null;       // CI 钩子：--shot-calc=<dir> 计算器四种模式各截一张（v1.6.0）
            string copyProbe = null;      // v1.6.8 CI 钩子：--copy-probe=<dir> 真实点击跑遍全部复制入口并出报告
            if (args != null)
            {
                foreach (var a in args)
                {
                    if (a == null) continue;
                    if (a.StartsWith("--shot-w=", StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(a.Substring("--shot-w=".Length), out int w) && w >= 880 && w <= 2560)
                        shotW = w;
                    else if (a.StartsWith("--shot-h=", StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(a.Substring("--shot-h=".Length), out int h) && h >= 560 && h <= 2400)
                        shotH = h;
                    else if (a.Equals("--shot-tip", StringComparison.OrdinalIgnoreCase))
                        shotTip = true;
                    else if (a.StartsWith("--shot-profiles=", StringComparison.OrdinalIgnoreCase))
                        shotProfiles = a.Substring("--shot-profiles=".Length).Trim('"');
                    else if (a.Equals("--shot-showall", StringComparison.OrdinalIgnoreCase))
                        shotShowAll = true;
                    else if (a.Equals("--shot-fit", StringComparison.OrdinalIgnoreCase))
                        shotFit = true;
                    else if (a.StartsWith("--shot-shapes=", StringComparison.OrdinalIgnoreCase))
                        shotShapes = a.Substring("--shot-shapes=".Length).Trim('"');
                    else if (a.StartsWith("--shot-calc=", StringComparison.OrdinalIgnoreCase))
                        shotCalc = a.Substring("--shot-calc=".Length).Trim('"');
                    else if (a.StartsWith("--copy-probe=", StringComparison.OrdinalIgnoreCase))
                        copyProbe = a.Substring("--copy-probe=".Length).Trim('"');
                }
            }

            // v1.5.57：离线渲染质量页 6 个示意图后直接退出（CI 取证用，无窗口交互）
            if (!string.IsNullOrEmpty(shotShapes))
            {
                try { ShapeShots.SaveAll(shotShapes, 640, 470); }
                catch (Exception ex) { DiagLog.Write("示意图取证失败: " + ex.Message); }
                return;
            }

            try
            {
                DiagLog.Write("正在创建主窗口 MainForm ...");
                using (var form = new MainForm(shotW, shotH, shotTip, shotProfiles, shotShowAll, shotCalc, shotFit, copyProbe))
                {
                    DiagLog.Write("MainForm 创建成功，进入消息循环。");
                    Application.Run(form);
                }
                DiagLog.Write("程序正常退出。");
                // v1.6.8：复制入口实测模式要把失败条数作为进程退出码交给 CI
                if (!string.IsNullOrEmpty(copyProbe))
                {
                    int code = Environment.ExitCode;
                    DiagLog.Write("copy-probe 退出码 = " + code);
                    Environment.Exit(code);
                }
            }
            catch (Exception ex)
            {
                ShowFatal(ex, "启动 Main");
            }
        }

        private static string Safe(Func<string> f)
        {
            try { return f(); } catch { return "(读取失败)"; }
        }

        private static void TryLogWindowsVersion()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (k != null)
                    {
                        DiagLog.Write("Windows 产品名       : " + k.GetValue("ProductName"));
                        DiagLog.Write("内部版本 Build      : " + k.GetValue("CurrentBuild") + "  版本号 DisplayVersion: " + k.GetValue("DisplayVersion"));
                    }
                }
            }
            catch (Exception ex) { DiagLog.Write("读取系统版本失败: " + ex.Message); }
        }

        // ---------------- 诊断模式（控制台自检，窗口停留） ----------------
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool SetConsoleOutputCP(uint cp);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool SetConsoleCP(uint cp);

        private static void RunDiagnostic()
        {
            try
            {
                try { SetConsoleOutputCP(65001); SetConsoleCP(65001); Console.OutputEncoding = Encoding.UTF8; } catch { }
                DiagLog.Write("---------------- 诊断模式开始 ----------------");

                // 系统版本门槛检查：.NET 8 自包含需 Win10 1607 (Build 14393) 及以上
                try
                {
                    using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    {
                        if (k != null && int.TryParse(k.GetValue("CurrentBuild") as string, out int build))
                        {
                            if (build < 14393)
                                DiagLog.Write("[严重] 当前 Windows Build=" + build + "，低于 14393。.NET 8 程序仅支持 Windows 10 1607(Build 14393) 及以上；Win7/8/8.1 无法运行，请升级系统或改用旧版 .NET 框架版本。");
                            else
                                DiagLog.Write("[OK] Windows Build=" + build + "，满足 .NET 8 最低要求(>=14393)。");
                        }
                    }
                }
                catch (Exception ex) { DiagLog.Write("系统版本检查失败: " + ex.Message); }

                string baseDir = AppContext.BaseDirectory;
                string[] must =
                {
                    "Toolbox.dll", "coreclr.dll", "hostfxr.dll", "hostpolicy.dll",
                    "System.Windows.Forms.dll", "System.Drawing.Common.dll", "System.Private.CoreLib.dll"
                };
                DiagLog.Write("[1] 关键文件检查（目录: " + baseDir + "）");
                foreach (var f in must)
                {
                    string p = Path.Combine(baseDir, f);
                    if (File.Exists(p))
                        DiagLog.Write("    [OK]   " + f + "  (" + new FileInfo(p).Length + " bytes)");
                    else
                        DiagLog.Write("    [缺失] " + f);
                }

                DiagLog.Write("[2] 加载主程序集");
                try
                {
                    var asm = Assembly.LoadFrom(Path.Combine(baseDir, "Toolbox.dll"));
                    DiagLog.Write("    [OK] Toolbox.dll 版本 " + asm.GetName().Version);
                }
                catch (Exception ex) { DiagLog.Write("    [失败] 加载程序集: " + ex); }

                DiagLog.Write("[3] 引擎数据自检（不依赖界面）");
                try
                {
                    var h6 = Tol.CalcBand(false, "h", 6, 100);
                    DiagLog.Write("    公差 Φ100 h6 = " + h6.Upper + "/" + h6.Lower + "  (期望 0/-22)");
                    var m = ThreadData.Build(ThreadData.Categories[0]);
                    DiagLog.Write("    公制 M 规格数 = " + m.Count);
                    DiagLog.Write("    牙套行数 = " + ThreadData.Inserts().Count);
                    DiagLog.Write("    材料数 = " + MaterialData.All.Count);
                    DiagLog.Write("    [OK] 引擎数据正常。");
                }
                catch (Exception ex) { DiagLog.Write("    [失败] 引擎自检: " + ex); }

                DiagLog.Write("[4] 界面构造自检（创建 MainForm 并强制创建全部控件句柄，不显示窗口）");
                try
                {
                    using (var form = new MainForm())
                    {
                        DiagLog.Write("    MainForm 构造成功，递归创建控件句柄 ...");
                        ForceHandles(form);
                        DiagLog.Write("    [OK] 全部控件构造与句柄创建成功，界面代码无异常。");
                    }
                }
                catch (Exception ex)
                {
                    DiagLog.Write("    [失败] 界面构造抛出异常:");
                    DiagLog.Write(ex.ToString());
                }

                DiagLog.Write("---------------- 诊断结束 ----------------");
                DiagLog.Write("日志文件: " + (DiagLog.Path ?? "(无)"));
                DiagLog.Write("若上方有 [失败] 行，请把本窗口全部内容或日志文件发给开发者。");
            }
            catch (Exception ex)
            {
                DiagLog.Write("诊断流程自身异常: " + ex);
            }
            finally
            {
                try
                {
                    Console.WriteLine();
                    Console.WriteLine("==================================================");
                    Console.WriteLine("诊断完成。请把本窗口内容截图/复制，或把日志文件发给开发者。");
                    Console.WriteLine("按回车键关闭本窗口 ...");
                    Console.ReadLine();
                }
                catch { }
            }
        }

        private static void ForceHandles(Control c)
        {
            try { var _ = c.Handle; }
            catch (Exception ex)
            {
                DiagLog.Write("    [句柄失败] " + c.GetType().Name + " 名称='" + c.Name + "' : " +
                              ex.GetType().Name + ": " + ex.Message);
            }
            foreach (Control child in c.Controls)
                ForceHandles(child);
        }

        // ---------------- 致命错误弹窗 + 日志 ----------------
        private static void ShowFatal(Exception ex, string where)
        {
            try { DiagLog.Write("致命错误 @" + where + " : " + ex); } catch { }
            string detail;
            try
            {
                detail =
                    "工具箱启动失败（" + where + "）\r\n\r\n" +
                    "异常类型：" + (ex == null ? "(未知)" : ex.GetType().FullName) + "\r\n" +
                    "异常信息：" + (ex == null ? "" : ex.Message) + "\r\n\r\n" +
                    "堆栈：\r\n" + (ex == null ? "" : ex.StackTrace) + "\r\n\r\n" +
                    "日志文件：\r\n" + (DiagLog.Path ?? "（单文件版正常运行不写日志；如需日志请用诊断版或便携版）") + "\r\n\r\n" +
                    "请把本窗口截图，或把上面的日志文件发给开发者。";
            }
            catch { detail = "工具箱启动失败，且无法生成详细信息。\r\n日志：" + (DiagLog.Path ?? "（单文件版不写日志）"); }

            try
            {
                MessageBox.Show(detail, "工具箱 - 启动错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
                try { Console.WriteLine(detail); } catch { }
            }
        }
    }

    /// <summary>
    /// 轻量启动日志：便携文件夹版优先写 exe 同目录、不可写则写 %TEMP%；
    /// 单文件 exe 正常运行时零写入（不生成日志文件），仅诊断模式写 %TEMP%。
    /// </summary>
    internal static class DiagLog
    {
        public static string Path { get; private set; }
        private static readonly object _lock = new object();
        private static bool _fileEnabled = true;

        public static void Init(bool diag = false)
        {
            // 单文件 exe：正常运行不写任何日志文件（桌面/exe 目录保持干净）；诊断模式写 %TEMP%
            if (AppConfig.IsSingleFile)
            {
                if (!diag)
                {
                    _fileEnabled = false;
                    Path = null;
                    return;
                }
                _fileEnabled = true;
                Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Toolbox_日志.txt");
                try
                {
                    File.WriteAllText(Path, "工具箱 启动日志（单文件诊断模式）\r\n生成时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n\r\n", Encoding.UTF8);
                }
                catch { }
                return;
            }

            // 便携文件夹版：优先 exe 同目录，不可写则 BaseDirectory，再退 %TEMP%
            _fileEnabled = true;
            string exeDir = null;
            try { exeDir = System.IO.Path.GetDirectoryName(AppEnv.ExePath); } catch { }
            string[] candidates =
            {
                exeDir != null ? System.IO.Path.Combine(exeDir, "Toolbox_日志.txt") : null,
                System.IO.Path.Combine(AppContext.BaseDirectory, "Toolbox_日志.txt"),
                System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Toolbox_日志.txt")
            };
            foreach (var c in candidates)
            {
                if (string.IsNullOrEmpty(c)) continue;
                try
                {
                    File.WriteAllText(c, "工具箱 启动日志\r\n生成时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n\r\n", Encoding.UTF8);
                    Path = c;
                    return;
                }
                catch { }
            }
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Toolbox_日志.txt");
        }

        public static void Write(string msg)
        {
            string line = "[" + DateTime.Now.ToString("HH:mm:ss.fff") + "] " + msg;
            if (_fileEnabled && !string.IsNullOrEmpty(Path))
            {
                try { lock (_lock) { File.AppendAllText(Path, line + Environment.NewLine, Encoding.UTF8); } } catch { }
            }
            try { Console.WriteLine(line); } catch { }
        }
    }
}
