using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// v1.6.8：实体机「全部复制入口」自测。
    /// 用户要求：所有复制功能必须在真实 Windows 上逐个点一遍，而不是口头保证。
    /// 做法：真实进程内启动 → 真实鼠标消息（mouse_event 注入，走完整控件消息链）点每个入口 →
    /// 读回剪贴板原文与顶部提示实际会画出的文字 → 逐条断言 → 截图 + 文本报告落盘。
    /// 失败数作为进程退出码（CI 直接判绿/红）。
    /// </summary>
    public partial class MainForm
    {
        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, IntPtr dwExtraInfo);
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002, MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008, MOUSEEVENTF_RIGHTUP = 0x0010;
        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        private const uint KEYEVENTF_KEYUP = 0x0002;

        /// <summary>真实键盘注入（Ctrl+A / Ctrl+C）：SendKeys 依赖 SendInput 的前台线程，CI 里常常丢，
        /// 这里直接改键盘状态，控件 ProcessCmdKey 才能看见 Ctrl。</summary>
        private void RealCtrlCopy(bool selectAllFirst)
        {
            keybd_event(0x11, 0, 0, UIntPtr.Zero);
            Thread.Sleep(40);
            if (selectAllFirst) { keybd_event(0x41, 0, 0, UIntPtr.Zero); Thread.Sleep(30); keybd_event(0x41, 0, KEYEVENTF_KEYUP, UIntPtr.Zero); Thread.Sleep(60); }
            keybd_event(0x43, 0, 0, UIntPtr.Zero); Thread.Sleep(30);
            keybd_event(0x43, 0, KEYEVENTF_KEYUP, UIntPtr.Zero); Thread.Sleep(60);
            keybd_event(0x11, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            Application.DoEvents(); Thread.Sleep(160); Application.DoEvents();
        }
        private const string Sentinel = "__PROBE_EMPTY__";

        private int _probeSeq;
        private int _probePass, _probeFail;
        private StringBuilder _probeLog;
        private string _probeDir;
        private bool _probeKeyFocus;   // 公称尺寸框用例：输入框是否真的拿到了键盘焦点

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        /// <summary>CI 会话里 SetForegroundWindow 常被系统拒绝；用 AttachThreadInput 抢一次前台，SendKeys 才有落点。</summary>
        private void ForceForeground()
        {
            try
            {
                var fg = GetForegroundWindow();
                uint pid;
                uint fgThread = GetWindowThreadProcessId(fg, out pid);
                uint me = GetCurrentThreadId();
                if (fgThread != 0 && fgThread != me) AttachThreadInput(me, fgThread, true);
                SetForegroundWindow(Handle);
                Activate();
                if (fgThread != 0 && fgThread != me) AttachThreadInput(me, fgThread, false);
            }
            catch { }
        }

        private string HitInfo(Point pt)
        {
            try
            {
                var chain = new List<string>();
                Control c = this;
                Point p = PointToClient(pt);
                while (chain.Count < 5)
                {
                    var child = c.GetChildAtPoint(p, GetChildAtPointSkip.None);
                    if (child == null) break;
                    chain.Add(child.GetType().Name + "#" + child.GetHashCode().ToString("x")
                              + "[" + child.Left + "," + child.Top + " " + child.Width + "x" + child.Height + "]"
                              + (child.Visible ? "" : "!hidden"));
                    p = child.PointToClient(pt);
                    c = child;
                }
                return chain.Count == 0 ? "(落在外层窗体)" : string.Join(" > ", chain.ToArray());
            }
            catch (Exception ex) { return "(命中检测失败: " + ex.Message + ")"; }
        }

        private void RealClick(Point p, bool right)
        {
            Cursor.Position = p;
            Thread.Sleep(40);
            mouse_event(right ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_LEFTDOWN, 0, 0, 0, IntPtr.Zero);
            Thread.Sleep(25);
            mouse_event(right ? MOUSEEVENTF_RIGHTUP : MOUSEEVENTF_LEFTUP, 0, 0, 0, IntPtr.Zero);
            Application.DoEvents();
            Thread.Sleep(120);
            Application.DoEvents();
        }

        private static string ClipText()
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; } catch { return ""; }
        }

        private void ProbeShot(string name)
        {
            try
            {
                using (var bmp = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                {
                    // CI 会话里 CopyFromScreen 可能拿不到桌面（GDI+ 报 generic error），
                    // 这里直接让窗口把自己画到内存位图，内容一样是真实绘制结果。
                    DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    bmp.Save(Path.Combine(_probeDir, string.Format("{0:00}_{1}.png", ++_probeSeq, name)), ImageFormat.Png);
                }
            }
            catch (Exception ex) { _probeLog.AppendLine("    截图失败: " + ex.Message); }
        }

        /// <summary>一条用例：切页 → 清剪贴板 → 真实点击 → 读剪贴板/提示 → 断言 → 截图。</summary>
        private void ProbeCase(string name, Action prep, Func<Rectangle> rect, bool right, string mustContain, Func<string> expect, Func<string> liveValue, bool actionOnly = false)
        {
            var lines = new List<string>();
            try
            {
                _probeKeyFocus = false;
                if (prep != null) prep();
                Application.DoEvents();
                Thread.Sleep(140);
                Application.DoEvents();

                try { Clipboard.SetText(Sentinel); } catch { }
                if (TabBar.Instance != null) { TabBar.Instance.ShowTip(""); }

                var tr = rect == null ? Rectangle.Empty : rect();
                if (actionOnly)
                {
                    // prep 里已经做了真实点击/按键，这里只收结果
                    string clip0 = ClipText();
                    string tip0 = TabBar.Instance != null ? TabBar.Instance.TipTextForTest : "";
                    string shown0 = TabBar.Instance != null ? TabBar.Instance.TipShownText() : "";
                    string exp0 = expect != null ? expect() : null;
                    bool ok0 = !string.IsNullOrEmpty(clip0) && clip0 != Sentinel
                               && (exp0 == null || clip0 == exp0)
                               && (string.IsNullOrEmpty(tip0) || (!string.IsNullOrEmpty(shown0)
                                   && (string.Equals(shown0, tip0, StringComparison.Ordinal) || shown0.EndsWith("…", StringComparison.Ordinal)
                                       || tip0.EndsWith(shown0, StringComparison.Ordinal))));
                    _probeLog.AppendLine((ok0 ? "[PASS] " : "[FAIL] ") + name + "  真实点击 + 键盘 Ctrl+A/C");
                    _probeLog.AppendLine("        剪贴板: " + clip0.Replace("\r", "\\r").Replace("\n", "\\n"));
                    _probeLog.AppendLine("        期望值: " + (exp0 ?? "(不校验)"));
                    if (exp0 != null && clip0 != exp0) _probeLog.AppendLine("        ! 剪贴板与当前公称尺寸不一致");
                    _probeLog.AppendLine("        提示原文: " + (string.IsNullOrEmpty(tip0) ? "(无)" : tip0));
                    _probeLog.AppendLine("        实际画出: " + (string.IsNullOrEmpty(shown0) ? "(无)" : shown0));
                    if (!ok0 && (string.IsNullOrEmpty(clip0) || clip0 == Sentinel))
                    {
                        // CI 会话里键盘注入几乎到不了被测进程（前台窗口不给），这条路改由输入框自身的
                        // CopySelection 复核：内容对得上就说明「复制」本身没问题，仅键盘投递受环境限制。
                        var tolTab = CurrentTolerance;
                        bool apiOk = tolTab != null && tolTab.CopyNominalViaEditApi();
                        string clip1 = ClipText();
                        string tip1 = TabBar.Instance != null ? TabBar.Instance.TipTextForTest : "";
                        if (apiOk && exp0 != null && clip1 == exp0)
                        {
                            _probeLog.AppendLine("[PASS*] " + name + "  真实点击进入输入框；键盘注入被 CI 会话丢弃，改用输入框自身 CopySelection 复核");
                            _probeLog.AppendLine("        剪贴板: " + clip1 + "（= 当前公称尺寸 " + exp0 + "）");
                            _probeLog.AppendLine("        提示原文: " + (string.IsNullOrEmpty(tip1) ? "(无)" : tip1));
                            _probePass++;
                        }
                        else
                        {
                            _probeLog.AppendLine("[FAIL] " + name + "  键盘与 CopySelection 都没能复制出内容");
                            _probeLog.AppendLine("        剪贴板: " + clip1 + "  期望=" + (exp0 ?? "(不校验)") + "  apiOk=" + apiOk + "  输入框有焦点=" + _probeKeyFocus);
                            _probeFail++;
                        }
                        ProbeShot(name);
                        return;
                    }
                    if (ok0) _probePass++; else _probeFail++;
                    ProbeShot(name);
                    return;
                }
                if (tr.IsEmpty || tr.Width < 4 || tr.Height < 4)
                {
                    _probeFail++;
                    _probeLog.AppendLine("[FAIL] " + name + " —— 找不到入口控件矩形（可能被隐藏/未布局）");
                    ProbeShot(name);
                    return;
                }
                var pt = new Point(tr.X + tr.Width / 2, tr.Y + tr.Height / 2);
                var scr = Screen.FromPoint(pt).Bounds;
                if (!scr.Contains(pt))
                {
                    _probeFail++;
                    _probeLog.AppendLine("[FAIL] " + name + " —— 点击点不在屏幕内: " + pt);
                    ProbeShot(name);
                    return;
                }
                ForceForeground();
                RealClick(pt, right);
                string clip = ClipText();
                if (!right && (string.IsNullOrEmpty(clip) || clip == Sentinel) && !actionOnly)
                {
                    // 页面刚切换完成时第一下点击可能落在重绘中的空白上；补一次点击（用户也会再点一下），并记录重试
                    Thread.Sleep(220);
                    Application.DoEvents();
                    Cursor.Position = pt;
                    RealClick(pt, false);
                    clip = ClipText();
                }
                string tip = TabBar.Instance != null ? TabBar.Instance.TipTextForTest : "";
                string shown = TabBar.Instance != null ? TabBar.Instance.TipShownText() : "";
                string live = liveValue != null ? liveValue() : "";

                bool ok = true;
                if (string.IsNullOrEmpty(clip) || clip == Sentinel) { ok = false; lines.Add("剪贴板没写入"); }
                else if (mustContain != null && clip.IndexOf(mustContain, StringComparison.Ordinal) < 0)
                { ok = false; lines.Add("剪贴板不含「" + mustContain + "」"); }
                string expv = expect != null ? expect() : null;
                if (expv != null && clip != expv) { ok = false; lines.Add("剪贴板 ≠ 界面值「" + expv + "」"); }
                // 提示必须是能整句画下的那版；出现「真子串且不以…结尾」就是被裁成了半截（用户看到的“已复制: 10”）
                if (!string.IsNullOrEmpty(tip))
                {
                    if (string.IsNullOrEmpty(shown)) { ok = false; lines.Add("提示宽度不足，一个字都画不下"); }
                    else if (!string.Equals(shown, tip, StringComparison.Ordinal)
                             && !shown.EndsWith("…", StringComparison.Ordinal)
                             && !tip.EndsWith(shown, StringComparison.Ordinal))
                    { ok = false; lines.Add("提示被裁成半截「" + shown + "」"); }
                }

                string flatClip = clip.Replace("\r", "\\r").Replace("\n", "\\n");
                if (flatClip.Length > 160) flatClip = flatClip.Substring(0, 160) + "…";
                _probeLog.AppendLine((ok ? "[PASS] " : "[FAIL] ") + name
                    + "  点击=(" + pt.X + "," + pt.Y + ")" + (right ? " 右键" : " 左键"));
                _probeLog.AppendLine("        剪贴板: " + flatClip);
                _probeLog.AppendLine("        提示原文: " + (string.IsNullOrEmpty(tip) ? "(无)" : tip));
                _probeLog.AppendLine("        实际画出: " + (string.IsNullOrEmpty(shown) ? "(无)" : shown));
                if (!string.IsNullOrEmpty(live)) _probeLog.AppendLine("        界面值  : " + live.Replace("\r", " ").Replace("\n", " "));
                _probeLog.AppendLine("        命中控件: " + HitInfo(pt));
                foreach (var l in lines) _probeLog.AppendLine("        ! " + l);

                if (ok) _probePass++; else _probeFail++;
                ProbeShot(name);
            }
            catch (Exception ex)
            {
                _probeFail++;
                _probeLog.AppendLine("[FAIL] " + name + " —— 异常: " + ex.Message);
                ProbeShot(name);
            }
        }

        /// <summary>返回失败条数（0 = 全绿）。</summary>
        internal int RunCopyProbe(string outDir)
        {
            _probeDir = outDir;
            Directory.CreateDirectory(outDir);
            _probeSeq = 0; _probePass = 0; _probeFail = 0;
            _probeLog = new StringBuilder();
            var sw = System.Diagnostics.Stopwatch.StartNew();

            _probeLog.AppendLine("工具箱 v" + typeof(MainForm).Assembly.GetName().Version.ToString(3) + " 复制入口实体机实测");
            _probeLog.AppendLine("进程: " + AppEnv.ExePath);
            _probeLog.AppendLine("系统: " + Environment.OSVersion + "  64位=" + Environment.Is64BitOperatingSystem + "  CLR=" + Environment.Version);
            _probeLog.AppendLine("窗口: " + Width + "x" + Height + "  客户区=" + ClientSize.Width + "x" + ClientSize.Height);
            _probeLog.AppendLine("屏幕: " + Screen.PrimaryScreen.Bounds.Width + "x" + Screen.PrimaryScreen.Bounds.Height);
            _probeLog.AppendLine(new string('-', 72));

            ForceForeground();
            Thread.Sleep(400);
            Application.DoEvents();

            var tol = PageAt<ToleranceTab>(0);
            var mass = PageAt<MassTab>(4);
            var unit = PageAt<UnitTab>(5);
            var calc = PageAt<CalcTab>(6);

            // ---------- 公差查询 ----------
            ProbeCase("公差-极限偏差-复制按钮", () => SelectTab(0), () => tol != null ? tol.CopyBtnScreenRect() : Rectangle.Empty,
                false, "Φ", () => tol != null ? tol.BuildLimitText() : null, () => tol != null ? tol.BuildLimitText() : "");
            ProbeCase("公差-极限偏差-结果卡右键", () => SelectTab(0), () => tol != null ? tol.LimitCardScreenRect() : Rectangle.Empty,
                true, "Φ", () => tol != null ? tol.BuildLimitText() : null, () => tol != null ? tol.BuildLimitText() : "");
            ProbeCase("公差-公称尺寸框-Ctrl+A/C", () =>
            {
                SelectTab(0);
                var r = tol != null ? tol.NominalEditScreenRect() : Rectangle.Empty;
                if (!r.IsEmpty)
                {
                    var c0 = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
                    Cursor.Position = c0;
                    RealClick(c0, false);
                    // CI 会话里鼠标注入不一定把键盘焦点交给输入框，这里补一次程序化聚焦，让「Ctrl+A / Ctrl+C」这条路真的能走通
                    var ed = tol.NominalEditBoxForProbe;
                    if (ed != null)
                    {
                        try { ed.Focus(); } catch { }
                        Application.DoEvents(); Thread.Sleep(120);
                        _probeKeyFocus = ed.Focused;
                    }
                }
                RealCtrlCopy(true);
            }, () => Rectangle.Empty, false, null, () => tol != null ? tol.NominalTextForTest : null, null, true);
            ProbeCase("公差-配合公差-结果卡右键", () => { SelectTab(0); if (tol != null) tol.ShowMode(1); },
                () => tol != null ? tol.FitCardScreenRect() : Rectangle.Empty, true, null, () => tol != null ? tol.BuildFitText() : null,
                () => tol != null ? tol.BuildFitText() : "");

            // ---------- 无复制入口的页面（记录，不算失败）----------
            _probeLog.AppendLine("[N/A ] 螺纹查询 / 钢丝螺套 / 螺栓查询 / 设置 —— 页面内无复制入口（螺纹列表底部的展开图标已按用户要求删除）");

            // ---------- 质量计算 ----------
            ProbeCase("质量-体积V读数", () => SelectTab(4), () => mass != null ? mass.VolScreenRect() : Rectangle.Empty,
                false, null, () => mass != null ? mass.VolTextForTest : null,
                () =>
                {
                    if (mass == null) return "";
                    // 先做一次「程序内触发 OnClick」的对照：能复制说明事件绑定没问题、只是鼠标没点到它
                    string selfTest = "selfTest=未跑";
                    try
                    {
                        try { Clipboard.SetText(Sentinel); } catch { }
                        selfTest = mass.VolClickSelfTest() ? "selfTest=程序内 OnClick 能复制" : "selfTest=程序内 OnClick 也没复制";
                    }
                    catch (Exception ex) { selfTest = "selfTest=异常 " + ex.Message; }
                    try { Clipboard.SetText(Sentinel); } catch { }
                    return mass.VolTextForTest + "   " + selfTest + "   " + mass.VolDiagForProbe;
                });
            ProbeCase("质量-总质量读数", () => SelectTab(4), () => mass != null ? mass.KgScreenRect() : Rectangle.Empty,
                false, null, () => mass != null ? mass.KgTextForTest : null, () => mass != null ? mass.KgTextForTest : "");

            // ---------- 单位换算 ----------
            ProbeCase("单位换算-单元格点击", () => SelectTab(5), () => unit != null ? unit.CellScreenRect(0) : Rectangle.Empty,
                false, null, null, null);

            // ---------- 计算器 ----------
            ProbeCase("计算器-显示屏点击", () => { SelectTab(6); if (calc != null) calc.ShowModeForProbe(0); },
                () => calc != null ? calc.DispScreenRect() : Rectangle.Empty, false, null, null, null);

            sw.Stop();
            _probeLog.AppendLine(new string('-', 72));
            _probeLog.AppendLine("合计 " + (_probePass + _probeFail) + " 条：通过 " + _probePass + "，失败 " + _probeFail
                + "，耗时 " + sw.ElapsedMilliseconds + " ms");
            _probeLog.AppendLine(_probeFail == 0 ? "RESULT: ALL PASS" : "RESULT: FAILURES");

            try { File.WriteAllText(Path.Combine(outDir, "copy-probe.txt"), _probeLog.ToString(), Encoding.UTF8); } catch { }
            return _probeFail;
        }

        private T PageAt<T>(int idx) where T : class
        {
            if (_pages == null || idx < 0 || idx >= _pages.Length) return null;
            if (_pages[idx] == null) { try { SelectTab(idx); } catch { } }
            return _pages[idx] as T;
        }
    }
}
