using System;
using System.Diagnostics;

namespace Toolbox
{
    /// <summary>
    /// 两套运行时（.NET 8 / .NET Framework 4.8）共用的薄兼容层。
    /// v1.6.8：为了让同一份源码既能编 net8.0-windows（现有发布线）又能编 net48（小体积零依赖线），
    /// 把少数几个「.NET Core 之后才进 BCL」的静态 API 收在这里，两边各自实现，调用点写法一致。
    /// 这些 API 在 net8 分支里就是原样转发，行为与改造前完全相同。
    /// </summary>
    internal static class AppEnv
    {
        /// <summary>当前 exe 的完整路径。net8 用 Environment.ProcessPath；4.8 没有这个属性，取主模块文件名。</summary>
        public static string ExePath
        {
            get
            {
#if NET48
                try
                {
                    var m = Process.GetCurrentProcess().MainModule;
                    if (m != null && !string.IsNullOrEmpty(m.FileName)) return m.FileName;
                }
                catch { }
                try
                {
                    var asm = System.Reflection.Assembly.GetEntryAssembly();
                    if (asm != null && !string.IsNullOrEmpty(asm.Location)) return asm.Location;
                }
                catch { }
                return "";
#else
                return Environment.ProcessPath ?? "";
#endif
            }
        }

        private static readonly Stopwatch Uptime = Stopwatch.StartNew();

        /// <summary>进程启动至今的毫秒数。net8 用 Environment.TickCount64；4.8 用 Stopwatch 自己数（TickCount 只有 32 位，49.7 天回绕）。</summary>
        public static long TickMs
        {
            get
            {
#if NET48
                return (long)Uptime.Elapsed.TotalMilliseconds;
#else
                return Environment.TickCount64;
#endif
            }
        }

        /// <summary>立方根（net48 没有 Math.Cbrt）。</summary>
        public static double Cbrt(double v)
        {
#if NET48
            if (v == 0 || double.IsNaN(v)) return v;
            double a = Math.Abs(v);
            double r = Math.Pow(a, 1.0 / 3.0);
            // Pow 有末位误差：r^3 偏大/偏小一点都拉回来，避免 125 变成 4.99999
            if (Math.Abs(r * r * r - a) > 1e-9 * Math.Max(1.0, a)) r = Refine(a, r);
            return v < 0 ? -r : r;
#else
            return Math.Cbrt(v);
#endif
        }

#if NET48
        private static double Refine(double a, double guess)
        {
            // 牛顿迭代两步足够把 1e-15 量级的误差压干净
            for (int i = 0; i < 2; i++) guess = (2 * guess + a / (guess * guess)) / 3.0;
            return guess;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        /// <summary>
        /// v1.6.8：.NET Framework 4.8 下显式声明 system DPI aware。
        /// 4.8 的 WinForms 不认 PerMonitorV2（没有 SetHighDpiMode），如果 manifest 声明了 PerMonitorV2，
        /// 系统就不会替它缩放窗口，而它自己仍按 96 逻辑像素排版——两者不一致时，
        /// 自绘文字（TextLayer 按 g.DpiY 取字号）会比框大 25%，被裁成「7 .85」「0」这种样子。
        /// 这里统一走 system aware：系统给出 DPI，WinForms 按同一个 DPI 缩放控件，字与框同比例。
        /// </summary>
        public static void SetSystemDpiAware()
        {
            try { SetProcessDPIAware(); } catch { }
        }
#endif

    }
}
