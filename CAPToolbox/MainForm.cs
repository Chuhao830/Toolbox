using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Toolbox
{
    public partial class MainForm : Form
    {
        private TabBar _tabStrip;
        private UserControl[] _pages;
        // v1.5.63：各标签页改为「首次进入才创建」，切明暗时只重建当前页——
        // 原来一次性重建 7 个页（含公差矩阵、螺纹 432 行），深色切换会卡顿并出现明显闪烁。
        private Func<UserControl>[] _pageFactory;
        private Panel _content;
        private NotifyIcon _tray;
        private bool _reallyExit;
        private readonly int _shotWidth;   // CI 截图钩子：>0 时强制窗口宽度；普通用户为 0，零影响
        private readonly int _shotHeight; // CI 截图钩子：>0 时强制窗口高度（超高窗口一屏截全设置页）；普通用户为 0

        private readonly bool _shotTip;
        private readonly string _shotProfiles;
        private readonly bool _shotShowAll;
        private readonly bool _shotFit;
        private readonly string _copyProbeDir;   // v1.6.8 CI：非空则显示后跑“全部复制入口”实测并退出
        private readonly string _shotCalc;     // v1.6.0：--shot-calc=<dir> 把计算器四种模式各截一张 PNG 后退出
        private int _startTab;                 // v1.5.63：重建时先建这一页，其余按需创建

        public MainForm(int shotWidth = 0, int shotHeight = 0, bool shotTip = false, string shotProfiles = null, bool shotShowAll = false, string shotCalc = null, bool shotFit = false, string copyProbeDir = null)
        {
            _shotFit = shotFit;
            _copyProbeDir = copyProbeDir;
#if NET48
            // v1.6.8（用户对比 1.6.3 与 1.6.8 同页截图：1.6.8 的「配合公差」左半边被公称尺寸输入框盖住）：
            // 根因不是摆位——1.6.3 是 .NET 8 版，走 PerMonitorV2 会连界面一起等比缩放；
            // 1.6.8 是 .NET Framework 4.8 版，默认 AutoScaleMode.Font 且没有设计器基准，DPI 125% 下
            // 只把字体放大、不缩放布局，于是「公称尺寸 □ mm」这段实际占宽变大，压到右边的切换器。
            // 这里让 WinForms 4.8 按 DPI 等比缩放，与 1.6.3 观感一致；96dpi 下缩放因子 1.0，布局零变化。
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
#endif
            _shotCalc = shotCalc;
            _shotTip = shotTip;
            _shotProfiles = shotProfiles;
            _shotShowAll = shotShowAll;
            _shotWidth = shotWidth;
            _shotHeight = shotHeight;
            string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.2.1";
            Text = "工具箱 v" + ver;
            Width = 1280;
            Height = 840;
            StartPosition = FormStartPosition.CenterScreen;
            // 小屏/笔记本（1366×768、CI 1024×768 等）工作区放不下设计尺寸时：
            // 同步下调最小尺寸并最大化，避免窗口底部伸入任务栏、右侧超出屏幕。
            var wa0 = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
            // v1.6.3（用户：确保所有布局正常的情况下最小尺寸再小一些）：标题条去掉省了 46px，
            // 下限从 1120×700 收到 1024×620；CI 在 1024×620 与 960×600 两档逐页截图核对后才定这个值。
            MinimumSize = new Size(Math.Min(960, wa0.Width), Math.Min(600, wa0.Height));
            if (_shotWidth > 0)
            {
                // CI 截图钩子：句柄创建前强制普通窗口 + 指定宽度，跳过小屏自动最大化。
                // 必须在构造函数（Handle 尚未创建）设置，避免“先 Maximized 再还原”的异步状态竞争覆盖尺寸。
                WindowState = FormWindowState.Normal;
                StartPosition = FormStartPosition.Manual;
                Location = new Point(0, 0);
                // v1.6.3：取证要能测到 MinimumSize 以下的尺寸（比如 960×600），否则会被下限夹回去
                MinimumSize = new Size(640, 480);
                Width = _shotWidth;
                Height = _shotHeight > 0 ? _shotHeight : 820;
            }
            else if (wa0.Width < 1280 || wa0.Height < 840)
                WindowState = FormWindowState.Maximized;
            Font = Theme.F(9.5f);
            BackColor = Theme.PageBg;
            DoubleBuffered = true;   // v1.5.63：切主题/切页不闪
            try { Icon = Glyph.MakeAppIcon(Theme.Teal); } catch { }

            BuildUi();
        }


        /// <summary>
        /// v1.5.15：整窗 UI 构建（构造函数与「主题色热切换」共用同一份代码，
        /// 保证重建后的控件树与启动时逐像素一致，不会出现只改了一半的颜色）。
        /// </summary>
        private void BuildUi()
        {
            // v1.6.3（用户：这排包括「工具箱」三个字去掉、节省空间）：删掉 46px 高的标题条，
            // 「已复制」提示随之改画到标签条「设置」按钮右侧（见 TabBar.ShowTipGlobal）。

            _pages = new UserControl[8];
            _pageFactory = new Func<UserControl>[]
            {
                () => new ToleranceTab(),
                () => new ThreadTab(),
                () => new InsertTab(),    // v1.5.29：钢丝螺套独立主选项卡
                () => new BoltTab(),      // v1.5.18：内六角螺栓规格表
                () => new MassTab(),
                () => new UnitTab(),      // v1.5.28：中英单位换算
                () => new CalcTab(),      // v1.5.87：计算器（Win10 标准模式）
                () => new SettingsTab()
            };

            // 标签条（4 张独立 Arous 卡片式 Tab，UIA 可逐页切换）
            string[] names = { "公差查询", "螺纹查询", "钢丝螺套", "螺栓查询", "质量计算", "单位换算", "计算器", "设置" };
            _tabStrip = new TabBar(names) { Dock = DockStyle.Top };
            _tabStrip.TabChanged += SelectTab;

            // 内容区（Fill）。双缓冲面板：切页/切主题不再逐帧擦白
            _content = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };

            // 托盘
            _tray = new NotifyIcon
            {
                Icon = Icon ?? Glyph.MakeAppIcon(Theme.Teal),
                Text = "工具箱 Toolbox",
                Visible = true
            };
            var menu = new ContextMenuStrip();
            menu.Items.Add("显示主窗口", null, (s, e) => ShowWindow());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出工具箱", null, (s, e) => ExitApp());
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (s, e) => ShowWindow();

            // 停靠顺序：Fill 先加，Top 后加
            Controls.Add(_content);
            Controls.Add(_tabStrip);

            SelectTab(_startTab);
            StartPrewarm();
        }

        /// <summary>
        /// v1.6.5（用户：主选项卡切换时卡顿明显）：CI 实测该页第一次被建出来要 130~400ms，
        /// 已建好的热切换只要 30~70ms——用户感觉到的卡就是「第一次点过去」那一下。
        /// 这里在窗口起来之后，每隔 200ms 悄悄把还没建过的页建好（不可见、不抢焦点），
        /// 用户真正点过去时基本都是热的。建设过程中整窗冻结重绘，避免白闪。
        /// </summary>
        private void StartPrewarm()
        {
            var t = new System.Windows.Forms.Timer { Interval = 200 };
            int i = 0;
            t.Tick += (s, e) =>
            {
                try
                {
                    while (i < _pages.Length && (_pages[i] != null || i == (_tabStrip != null ? _tabStrip.SelectedIndex : 0))) i++;
                    if (i >= _pages.Length) { t.Stop(); t.Dispose(); return; }
                    bool locked = false;
                    try { locked = LockWindowUpdate(Handle); } catch { }
                    try { PrewarmOne(i); }
                    finally { if (locked) { try { LockWindowUpdate(IntPtr.Zero); } catch { } } }
                }
                catch { t.Stop(); t.Dispose(); }
            };
            t.Start();
        }

        /// <summary>
        /// 把第 i 页建好、排好版、并把子控件句柄逼出来（句柄只在可见链通了才建，
        /// 所以借「已经冻结重绘」的时机把页翻成可见再翻回去，画面一帧都不上屏）。
        /// </summary>
        private void PrewarmOne(int i)
        {
            if (i < 0 || i >= _pages.Length) return;
            var pg = EnsurePage(i);
            if (pg == null) return;
            pg.CreateControl();
            pg.PerformLayout();
            bool was = pg.Visible;
            pg.Visible = true;
            pg.Visible = was;
        }

        /// <summary>CI 用：一次性把还没建的页全预热掉并返回总耗时（ms）。真实运行时是上面那个定时器一页一页来。</summary>
        public long PrewarmAll()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool locked = false;
            try { locked = LockWindowUpdate(Handle); } catch { }
            try { for (int i = 0; i < _pages.Length; i++) if (_pages[i] == null) PrewarmOne(i); }
            finally { if (locked) { try { LockWindowUpdate(IntPtr.Zero); } catch { } } }
            sw.Stop();
            return sw.ElapsedMilliseconds;
        }

        /// <summary>
        /// 主题色热切换：拆掉整棵控件树、按新配色重建，保留当前标签页与窗口几何。
        /// 不做 Application.Restart（用户要求「改完立即生效，不用重启」）。
        /// </summary>
        public void ReloadForTheme()
        {
            int idx = _tabStrip != null ? _tabStrip.SelectedIndex : 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            // v1.5.77：两条一起用，缺一不可。
            //  · WM_SETREDRAW(0)：压住「本窗口」的重绘；
            //  · LockWindowUpdate ：压住「所有子窗口」的重绘——新建的子控件一创建就会自己
            //    WM_PAINT 到屏幕上，只关父窗口重绘是挡不住的（这就是重建期间画面被逐块改色、
            //    看起来像「渐变/闪烁」的真正原因）。
            // 解锁之后再由 WS_EX_COMPOSITED（见 CreateParams）把整个客户区一次性合成上屏。
            _paintCount = 0;
            bool lockOk = false, redrawOff = false;
            try { lockOk = LockWindowUpdate(Handle); } catch { }
            try { SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero); redrawOff = true; } catch { }
            SuspendLayout();
            var olds = new System.Collections.Generic.List<Control>();
            foreach (Control c in Controls) olds.Add(c);
            Controls.Clear();
            if (_tray != null)
            {
                try { _tray.Visible = false; _tray.Dispose(); } catch { }
                _tray = null;
            }
            foreach (var c in olds) { try { c.Dispose(); } catch { } }
            _startTab = idx;
            BuildUi();
            _rounded.Clear();       // 页面已全部重建，圆角包裹记录一并作废
            if (idx > 0) SelectTab(idx);
            StartPrewarm();         // 重建后其余页仍需按需建，重新排队预热
            try { Theme.ApplyRadius(this); } catch { }
            ResumeLayout(false);
            try { if (redrawOff) SendMessage(Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero); } catch { }
            try { if (lockOk) LockWindowUpdate(IntPtr.Zero); } catch { }
            PerformLayout();
            // v1.5.73：窗口属性必须放在 LockWindowUpdate 解除之后——锁着重绘时设完属性，
            // 标题栏的重绘请求会被丢掉，就成了「点一下窗口才变色」。
            try { Theme.ApplyWindowCorner(this, AppConfig.Current.EffectiveRadius); } catch { }
            try { Theme.ApplyWindowDark(this); } catch { }   // v1.5.62：标题栏跟随明暗
            Invalidate(true);
            Update();   // 整窗只画这一遍
            // v1.5.76：标题栏刷新只做一次（70ms，等 DWM 把属性落定），并且只刷边框不刷客户区。
            // v1.5.75 的 0ms/60ms/220ms 三遍连刷是「多次闪烁」的直接来源。
            ScheduleFrameRepair(70);
            SchedulePaintProbe(600);
            // v1.5.63：CI/自测用耗时日志（只在设置了 TOOLBOX_PERF 时写，正常使用零影响）
            try
            {
                string perf = Environment.GetEnvironmentVariable("TOOLBOX_PERF");
                if (!string.IsNullOrEmpty(perf))
                    System.IO.File.AppendAllText(perf, "theme-apply " + sw.ElapsedMilliseconds + " ms (tab " + idx + ")\r\n");
                _perfFile = perf;
            } catch { }
        }


        /// <summary>
        /// v1.5.78 Arous 式换肤：不销毁、不重建、不重排任何控件，只把「旧 token 色 → 新 token 色」
        /// 翻译到整棵控件树上，再整窗画一次。切换耗时是个位数毫秒，没有中间态。
        /// </summary>
        public void SwitchColorMode()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                bool toDark = AppConfig.Current.EffectiveColorMode == "dark";
                if (toDark == Theme.Dark) return;
                var map = Theme.BuildModeMap(toDark);
                Theme.ApplyColorMode(toDark ? "dark" : "light");
                int n = Theme.RecolorTree(this, map);
                try { Theme.ApplyWindowCorner(this, AppConfig.Current.EffectiveRadius); } catch { }
                try { Theme.ApplyWindowDark(this); } catch { }
                try { Theme.RefreshWindowFrame(this); } catch { }
                Invalidate(true);
                Update();
                sw.Stop();
                try
                {
                    if (DiagLog.Path != null)
                        DiagLog.Write("换色完成 " + sw.ElapsedMilliseconds + " ms，改写属性 " + n + " 处（未重建控件树）");
                    string perf = Environment.GetEnvironmentVariable("TOOLBOX_PERF");
                    if (!string.IsNullOrEmpty(perf))
                        System.IO.File.AppendAllText(perf, "colormode-recolor " + sw.ElapsedMilliseconds + " ms (attrs " + n + ", 未重建)\r\n");
                }
                catch { }
            }
            catch (Exception ex) { try { DiagLog.Write("换色失败: " + ex); } catch { } }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool LockWindowUpdate(IntPtr hWndLock);

        private const int WM_SETREDRAW = 0x000B;

        private int _paintCount;
        private string _perfFile;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x000F) _paintCount++;   // WM_PAINT：量切换期间到底画了几次
            base.WndProc(ref m);
        }

        /// <summary>v1.5.77：自测用——切换后统计客户区被绘制了几次（只有 TOOLBOX_PERF 时写）。</summary>
        private void SchedulePaintProbe(int ms)
        {
            if (string.IsNullOrEmpty(_perfFile)) return;
            var t = new System.Windows.Forms.Timer { Interval = ms };
            t.Tick += (s2, e2) =>
            {
                t.Stop(); t.Dispose();
                try { System.IO.File.AppendAllText(_perfFile, "paints-after-switch " + _paintCount + "\r\n"); } catch { }
            };
            t.Start();
        }

        /// <summary>v1.5.75：延迟补刷标题栏 + 像素自检（失败只记诊断日志）。</summary>
        private void ScheduleFrameRepair(int ms)
        {
            var t = new System.Windows.Forms.Timer { Interval = ms };
            t.Tick += (s2, e2) =>
            {
                t.Stop(); t.Dispose();
                try { Theme.RefreshWindowFrame(this); } catch { }
                try { Theme.LogCaptionState(this); } catch { }
            };
            t.Start();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // 多显示器/窗口所在屏与主屏不同时，按实际所在屏工作区再校正一次
            // （CI 截图钩子 _shotWidth>0 时跳过：需固定宽窗口验证宽屏布局，不能被小屏重新最大化）
            try
            {
                var wa = Screen.FromControl(this).WorkingArea;
                if (_shotWidth == 0 && WindowState != FormWindowState.Maximized && (wa.Width < 1280 || wa.Height < 840))
                {
                    MinimumSize = new Size(Math.Min(960, wa.Width), Math.Min(600, wa.Height));
                    WindowState = FormWindowState.Maximized;
                }
            }
            catch { }
            try { RoundInputs.Apply(this); } catch { }   // 统一把输入控件包进圆角容器（仅一次，幂等）
            try { Theme.ApplyWindowCorner(this, AppConfig.Current.EffectiveRadius); } catch { }
            try { Theme.ApplyWindowDark(this); } catch { }   // v1.5.62：标题栏跟随明暗
            try { Theme.RefreshWindowFrame(this); } catch { } // v1.5.76：只刷一次边框
            try { Theme.ApplyRadius(this); } catch { }
        }

        /// <summary>
        /// CI 自测钩子（环境变量 TOOLBOX_FIELD_TEST=输出文件路径）：向自绘输入框直接投递 WM_CHAR/WM_KEYDOWN，
        /// 核对「打字、光标左移后插入、退格删除、Text 同步」四条链路，把结果写文件。
        /// 普通运行不设该变量，零开销、零影响。
        /// </summary>
        private void RunFieldSelfTest()
        {
            string outPath = Environment.GetEnvironmentVariable("TOOLBOX_FIELD_TEST");
            if (string.IsNullOrEmpty(outPath)) return;
            BeginInvoke((Action)(() =>
            {
                var sb = new System.Text.StringBuilder();
                try
                {
                    var box = FindPlainBox(this, "SpecBox");
                    if (box == null) { sb.AppendLine("FAIL: 未找到 SpecBox"); }
                    else
                    {
                        string keep = box.Text;   // 自测不动真实内容，截完还原
                        box.Text = "";
                        box.Focus();
                        foreach (char c in "123") SendMessage(box.Handle, 0x0102, (IntPtr)c, IntPtr.Zero);
                        sb.AppendLine("type123=" + box.Text);                    // 期望 123
                        SendMessage(box.Handle, 0x0100, (IntPtr)0x25, IntPtr.Zero); // VK_LEFT
                        SendMessage(box.Handle, 0x0102, (IntPtr)'9', IntPtr.Zero);
                        sb.AppendLine("left+9=" + box.Text);                      // 期望 1293
                        SendMessage(box.Handle, 0x0100, (IntPtr)0x08, IntPtr.Zero); // VK_BACK
                        sb.AppendLine("back=" + box.Text);                        // 期望 193
                        sb.AppendLine("caret=" + box.SelectionStart + "/" + box.SelectionLength);
                        sb.AppendLine("h=" + box.Height + " w=" + box.Width);
                        box.Text = keep;
                        box.Select(0, 0);
                    }
                }
                catch (Exception ex) { sb.AppendLine("EX " + ex.Message); }
                try { System.IO.File.WriteAllText(outPath, sb.ToString()); } catch { }
            }));
        }

        /// <summary>v1.5.90：右键复制链路自检（CI 专用，真鼠标右键点结果卡→读剪贴板→写文件→退出）。</summary>
        private void RunRClickSelfTest()
        {
            string outPath = Environment.GetEnvironmentVariable("TOOLBOX_RCLICK_TEST");
            if (string.IsNullOrEmpty(outPath)) return;
            var tt = new System.Windows.Forms.Timer { Interval = 1800 };
            tt.Tick += (s, e) =>
            {
                tt.Stop(); tt.Dispose();
                string txt;
                try
                {
                    var page = _pages != null && _pages.Length > 0 ? _pages[0] as ToleranceTab : null;
                    txt = page == null ? "NO_TOLERANCE_TAB" : page.RClickSelfTest();
                }
                catch (Exception ex) { txt = "EX " + ex; }
                // v1.6.3：计算器右键复制自测（大写页整卡命中，一次点击就复制）
                try
                {
                    SelectTab(6);
                    var ct = _pages != null && _pages.Length > 6 ? _pages[6] as CalcTab : null;
                    txt += "\r\n" + (ct == null ? "NO_CALC_TAB" : ct.RClickSelfTest());
                    txt += "\r\n-- trace --\r\n" + CalcTab.RClickTrace.ToString().Trim();
                }
                catch (Exception ex) { txt += "\r\nEX calc " + ex.Message; }
                // v1.6.3：悬停色一致性自检（顶部导航 vs 计算器模式条，真鼠标移过去取屏幕像素）
                try { txt += "\r\n" + HoverSelfTest(); }
                catch (Exception ex) { txt += "\r\nEX hover " + ex.Message; }
                // v1.6.3：螺纹页规格列表行块几何自检（选中块上下留白是否等齐、每行是否都有发丝线）
                try
                {
                    SelectTab(1);
                    var th = _pages != null && _pages.Length > 1 ? _pages[1] as ThreadTab : null;
                    txt += "\r\n" + (th == null ? "spec.notab" : th.SpecRowSelfTest());
                    SelectTab(0);
                }
                catch (Exception ex) { txt += "\r\nEX spec " + ex.Message; }
                // v1.6.4：质量页联动自检（改密度/数量/单价/尺寸/单位/形状，每次都必须引起结果变化）
                try
                {
                    SelectTab(4);
                    var mt = _pages != null && _pages.Length > 4 ? _pages[4] as MassTab : null;
                    txt += "\r\n" + (mt == null ? "link.notab" : mt.LinkSelfTest());
                    SelectTab(0);
                }
                catch (Exception ex) { txt += "\r\nEX link " + ex.Message; }
                try { System.IO.File.WriteAllText(outPath, txt); } catch { }
                try { Application.Exit(); } catch { }
            };
            tt.Start();
        }

        /// <summary>
        /// v1.6.3（用户：预选填充色你用了两种数值，全站统一）：CI 里把鼠标真移到「顶部导航某个未选中 Tab」
        /// 和「计算器模式条某个未选中模式」上，各取一次屏幕像素，两者必须相等且等于 Theme.HoverFill。
        /// 取色点放在左侧内边距处，避开居中文字。
        /// </summary>
        private string HoverSelfTest()
        {
            var nav = _tabStrip != null ? _tabStrip.ButtonControl(0) : null;
            var calc = _pages != null && _pages.Length > 6 ? _pages[6] as CalcTab : null;
            var mode = calc != null ? calc.ModeButtonControl(1) : null;
            Color cNav = HoverSample(nav);
            Color cMode = HoverSample(mode);
            Color exp = Theme.HoverFill;
            bool same = !cNav.IsEmpty && !cMode.IsEmpty
                        && cNav.ToArgb() == cMode.ToArgb() && cNav.ToArgb() == exp.ToArgb();
            string txt = "hover.nav=" + HexOf(cNav) + " hover.mode=" + HexOf(cMode) +
                         " exp=" + HexOf(exp) + " same=" + (same ? "OK" : "NG");
            // 收尾：把悬停态撤掉，别影响后面截图
            try
            {
                if (nav != null && nav.IsHandleCreated) SendMessage(nav.Handle, WM_MOUSELEAVE, IntPtr.Zero, IntPtr.Zero);
                if (mode != null && mode.IsHandleCreated) SendMessage(mode.Handle, WM_MOUSELEAVE, IntPtr.Zero, IntPtr.Zero);
                SetCursorPos(4, 4);
                PumpMs(120);
            }
            catch { }
            return txt;
        }

        private static string HexOf(Color c)
        {
            if (c.IsEmpty) return "-";
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        private static Color HoverSample(Control c)
        {
            if (c == null || !c.IsHandleCreated) return Color.Empty;
            // CI 的桌面是隐藏会话，CopyFromScreen 取不到窗口像素；改为把控件悬停态直接渲染到位图上取色，
            // 走的是同一条 OnPaint 路径，测的就是「悬停时到底填哪个 token」。
            try
            {
                var rb = c as RoundButton;
                var tb = c as TabButton;
                try
                {
                    if (rb != null) rb.DebugHover(true);
                    if (tb != null) tb.DebugHover(true);
                    System.Windows.Forms.Application.DoEvents();
                    using (var bmp = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height)))
                    {
                        c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height));
                        return bmp.GetPixel(8, Math.Max(1, c.Height / 2));
                    }
                }
                finally
                {
                    if (rb != null) rb.DebugHover(false);
                    if (tb != null) tb.DebugHover(false);
                    System.Windows.Forms.Application.DoEvents();
                }
            }
            catch { return Color.Empty; }
        }

        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_MOUSELEAVE = 0x02A3;

        private static void PumpMs(int ms)
        {
            var end = Environment.TickCount + ms;
            while (Environment.TickCount < end)
            {
                System.Windows.Forms.Application.DoEvents();
                System.Threading.Thread.Sleep(15);
            }
        }

        private const uint MOUSEEVENTF_MOVE = 0x0001;
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

        internal sealed class ToleranceRightClickFilter : IMessageFilter
        {
            private readonly MainForm _form;
            public ToleranceRightClickFilter(MainForm f) { _form = f; }
            public bool PreFilterMessage(ref Message m)
            {
                const int WM_RBUTTONDOWN = 0x0204;
                const int WM_RBUTTONUP = 0x0205;
                const int WM_LBUTTONUP = 0x0202;
                // v1.6.8：质量页「体积 V」行的单击复制兜底（真机实测：鼠标点在读数上收不到 click）
                if (m.Msg == WM_LBUTTONUP)
                {
                    var massTab = _form.CurrentMass;
                    if (massTab != null)
                    {
                        Point p1;
                        try { p1 = Cursor.Position; } catch { return false; }
                        if (massTab.HandleLeftClickAt(p1)) return true;
                    }
                    return false;
                }
                if (m.Msg != WM_RBUTTONUP && m.Msg != WM_RBUTTONDOWN) return false;
                Point pt;
                try { pt = Cursor.Position; } catch { return false; }
                var tab = _form.CurrentTolerance;
                if (tab != null && m.Msg == WM_RBUTTONUP)
                {
                    ToleranceTab.RClickLog("[filter] RBUTTONUP at " + pt.X + "," + pt.Y +
                        "  limit=" + tab.LimitCardScreenRect() + "  fit=" + tab.FitCardScreenRect());
                    if (tab.HandleRightClickAt(pt)) return true;
                }
                // v1.6.3：计算器结果区右键直接复制，不弹菜单。
                // 按下（DOWN）只吞掉、不复制：让输入框这类控件根本收不到这次按下，不会留下捕获态；
                // 复制统一在抬起（UP）时做一次 —— 与公差页同一条时序，一次点击一份复制。
                var calc = _form.CurrentCalc;
                if (calc == null) return false;
                bool hit = calc.HitCopyZone(pt);
                CalcTab.RClickTrace.AppendLine("[filter] msg=0x" + m.Msg.ToString("X") + " pt=" + pt.X + "," + pt.Y +
                    " hit=" + hit + " card=" + calc.UpperCardScreenRect());
                if (m.Msg == WM_RBUTTONDOWN) return hit;
                return calc.CopyAt(pt);
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private static PlainBox FindPlainBox(Control root, string name)
        {
            foreach (Control c in root.Controls)
            {
                if (c is PlainBox pb && pb.Name == name) return pb;
                var r = FindPlainBox(c, name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>当前显示的计算器页（结果区右键消息过滤器用），非计算器页返回 null。</summary>
        internal CalcTab CurrentCalc
        {
            get
            {
                var t = _pages != null && _pages.Length > 6 ? _pages[6] as CalcTab : null;
                return t != null && t.Visible ? t : null;
            }
        }

        /// <summary>当前显示的质量页（体积行单击复制兜底用），非质量页返回 null。</summary>
        internal MassTab CurrentMass
        {
            get
            {
                var t = _pages != null && _pages.Length > 4 ? _pages[4] as MassTab : null;
                return t != null && t.Visible ? t : null;
            }
        }

        /// <summary>当前显示的公差页（结果卡右键消息过滤器用），非公差页返回 null。</summary>
        internal ToleranceTab CurrentTolerance
        {
            get
            {
                var t = _pages != null && _pages.Length > 0 ? _pages[0] as ToleranceTab : null;
                return t != null && t.Visible ? t : null;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Application.AddMessageFilter(new ToleranceRightClickFilter(this));   // v1.5.91：结果卡右键兜底
            // v1.6.8：CI 钩子 TOOLBOX_SHOT_TAB=<0..7> 启动即切到指定页再截图。
            // net48 下自绘选项卡在 UIA 里只暴露为 Pane、没有 InvokePattern，脚本点不动，
            // 所以改成进程内切页，跑完即退回首页，普通运行零影响。
            try
            {
                string st = Environment.GetEnvironmentVariable("TOOLBOX_SHOT_TAB");
                if (!string.IsNullOrEmpty(st) && int.TryParse(st, out int stIdx) && stIdx >= 0)
                    SelectTab(stIdx);
                // v1.6.8：同一钩子族里的子模式。TOOLBOX_SHOT_SUB=<n>：
                // 计算器页 → 切第 n 个模式（0 标准 / 1 科学 / 2 程序员 / 3 日期 / 4 大写）；
                // 单位换算页 → 切第 n 个类别（0 长度 … 11 货币 …）；
                // 钢丝螺套页 → n=1 把结果表滚到底（看全部 66 条）。
                string sub = Environment.GetEnvironmentVariable("TOOLBOX_SHOT_SUB");
                if (!string.IsNullOrEmpty(sub) && int.TryParse(sub, out int subIdx))
                {
                    int curIdx = _tabStrip != null ? _tabStrip.SelectedIndex : 0;
                    var cur = _pages != null && curIdx >= 0 && curIdx < _pages.Length ? _pages[curIdx] : null;
                    var calc = cur as CalcTab;
                    if (calc != null) calc.DebugSetMode(subIdx);
                    var unit = cur as UnitTab;
                    if (unit != null && subIdx >= 0 && subIdx < UnitTab.DebugGroupCount)
                        unit.DebugSelectGroup(UnitTab.DebugGroupName(subIdx));
                }
            }
            catch { }
            try
            {
                string sp = Environment.GetEnvironmentVariable("TOOLBOX_SHOT_PAGES");
                if (!string.IsNullOrEmpty(sp)) SavePageShots(sp);
            }
            catch { }
            if (!string.IsNullOrEmpty(_shotProfiles)) SaveProfileShots(_shotProfiles);
            if (!string.IsNullOrEmpty(_shotCalc)) SaveCalcShots(_shotCalc);
            RunFieldSelfTest();
            RunRClickSelfTest();
            // v1.6.3：CI 性能探针（只有设了 TOOLBOX_PERF 才跑，普通运行零影响）
            try
            {
                string perf = Environment.GetEnvironmentVariable("TOOLBOX_PERF");
                if (!string.IsNullOrEmpty(perf))
                {
                    var pt = new System.Windows.Forms.Timer { Interval = 600 };
                    pt.Tick += (s2, e2) => { pt.Stop(); pt.Dispose(); RunPerf(perf); };
                    pt.Start();
                }
            }
            catch { }
            var tol0 = _pages != null && _pages.Length > 0 ? _pages[0] as ToleranceTab : null;
            if (_shotShowAll && tol0 != null) tol0.ShowAllForShot();
            // v1.6.8 CI 钩子：--shot-fit 让公差页直接进「配合公差」视图，核对切换器两页位置是否一致
            if (_shotFit && tol0 != null) tol0.ShowFitForShot();
            if (_shotTip)
            {
                // CI 专用：把提示条打成常驻，任何一张截图都能核对它在标题右侧的位置
                var tt = new System.Windows.Forms.Timer { Interval = 800 };
                int shown = 0;
                tt.Tick += (s2, e2) =>
                {
                    // 只在前几秒常驻（开局截图能核对位置）；之后停掉，避免盖掉真实复制提示（v1.5.30）
                    if (++shown > 6) { tt.Stop(); tt.Dispose(); return; }
                    TabBar.ShowTipGlobal("已复制：Φ100 H6：上偏差 +0.022，下偏差 0；最大 100.022 mm，最小 100.000 mm");
                };
                tt.Start();
            }
            // v1.6.8：复制入口实测（真实鼠标点击跑遍全部复制入口，报告落盘后退出）
            if (!string.IsNullOrEmpty(_copyProbeDir))
            {
                var dir = _copyProbeDir;
                if (_shotWidth > 0 && _shotHeight > 0) { Width = _shotWidth; Height = _shotHeight; }
                Activate(); BringToFront();
                BeginInvoke((Action)(() =>
                {
                    int fails = 1;
                    try { fails = RunCopyProbe(dir); }
                    catch (Exception ex) { try { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "copy-probe-error.txt"), ex.ToString()); } catch { } fails = 1; }
                    Environment.ExitCode = fails == 0 ? 0 : 1;
                    Application.Exit();   // 托盘模式下 Close() 只是隐藏，必须 Exit 才真的结束进程
                }));
                return;
            }
            if (_shotWidth <= 0) return;
            // 窗口首次显示后再强制一次，覆盖显示过程中可能的最大化/尺寸重置（仅 CI 截图模式，普通用户不进入）
            try
            {
                WindowState = FormWindowState.Normal;
                StartPosition = FormStartPosition.Manual;
                Location = new Point(0, 0);
                Size = new Size(_shotWidth, _shotHeight > 0 ? _shotHeight : 820);
                BeginInvoke((Action)(() =>
                {
                    try
                    {
                        WindowState = FormWindowState.Normal;
                        Location = new Point(0, 0);
                        Size = new Size(_shotWidth, _shotHeight > 0 ? _shotHeight : 820);
                    }
                    catch { }
                }));
            }
            catch { }
        }


        /// <summary>
        /// CI 取证：把五种牙型（60°/55°/梯形/ACME/锯齿）各渲染一张 PNG。
        /// 图是同一套绘制代码离屏画出来的，用于逐张核对角度标注与文字有没有压线。
        /// </summary>
        /// <summary>
        /// v1.6.3（CI 钩子）：环境变量 TOOLBOX_SHOT_PAGES=&lt;dir&gt; 时，把 8 个主页面在小窗口尺寸下
        /// 逐页渲染成 PNG（离屏 DrawToBitmap，隐藏桌面也能取到），用来核对缩小后的布局是否还完整。
        /// </summary>
        private void SavePageShots(string dir)
        {
            try
            {
                System.IO.Directory.CreateDirectory(dir);
                // v1.6.5（用户：主选项卡切换时卡顿明显）：先量一遍每次切换到底耗在哪——
                // 冷切换（该页第一次建）和热切换（已建好、只换可见）分开记，再加一次整轮循环看有无累积。
                var tb = new System.Text.StringBuilder();
                // 先把预热跑完（真实运行时这段时间花在启动后 1.5 秒里），再量切换，两者别互相干扰
                tb.AppendLine("PREWARM ms=" + PrewarmAll());
                for (int round = 0; round < 2; round++)
                    for (int i = 0; i < _pages.Length; i++)
                    {
                        bool cold = _pages[i] == null;
                        var sw0 = System.Diagnostics.Stopwatch.StartNew();
                        SelectTab(i);
                        PumpMs(1);
                        sw0.Stop();
                        tb.AppendLine(string.Format("SWT {0} r{1} idx={2} ms={3} cold={4} wrap={5}",
                            cold ? "cold" : "warm", round, i, sw0.ElapsedMilliseconds, cold ? 1 : 0, LastApplyMs));
                    }
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "tabswitch.txt"), tb.ToString()); } catch { }
                for (int i = 0; i < _pages.Length; i++)
                {
                    SelectTab(i);
                    PumpMs(350);
                    var page = _pages[i];
                    var sb = new System.Text.StringBuilder();
                    if (page != null)
                    {
                        sb.AppendLine("page=" + i + " size=" + page.Width + "x" + page.Height +
                                      " client=" + page.ClientSize.Width + "x" + page.ClientSize.Height);
                        DumpOverflow(page, sb, 0);
                        DumpTips(page, sb, page);
                        DumpTree(page, sb, page, 0);
                        var ct0 = page as CalcTab;
                        if (ct0 != null) sb.AppendLine("FIT " + ct0.DumpFit());
                        sb.AppendLine("== before shot ==");
                    }
                    using (var bmp = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                    {
                        DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                        bmp.Save(System.IO.Path.Combine(dir, "page_" + i + ".png"),
                                 System.Drawing.Imaging.ImageFormat.Png);
                    }
                    // 截完再 dump 一次：DrawToBitmap 会强制重排，两段对比就能看出「取图那一刻」有没有被挤出去
                    if (page != null)
                    {
                        sb.AppendLine("== after shot ==");
                        DumpTree(page, sb, page, 0);
                        var ct1 = page as CalcTab;
                        if (ct1 != null) sb.AppendLine("FIT " + ct1.DumpFit());
                    }
                    System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "page_" + i + ".txt"), sb.ToString());

                    // v1.6.4 专项取证：计算器历史栏展开时的上下对齐（dTop / dBot 必须都是 0）
                    var ctH = page as CalcTab;
                    if (ctH != null)
                    {
                        ctH.DebugSeedHistory();
                        // v1.6.4（用户逐张批注了科学 / 程序员 / 大写三条带的留白）：这四张也各出一张图，
                        // 免得只靠 txt 数字自证 —— 交付时用户能直接看到每种模式的实际画面。
                        for (int mi = 1; mi <= 4; mi++)
                        {
                            ctH.DebugSetMode(mi);
                            // 用户批注的两张都是「历史栏展开」的画面，这里也开着历史栏拍
                            if (mi != 3) ctH.DebugToggleHistory(true);
                            PumpMs(200);
                            try
                            {
                                using (var bM2 = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                                {
                                    DrawToBitmap(bM2, new Rectangle(0, 0, bM2.Width, bM2.Height));
                                    bM2.Save(System.IO.Path.Combine(dir, "calc_mode" + mi + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                                }
                            }
                            catch { }
                            if (mi != 3) ctH.DebugToggleHistory(false);
                        }
                        ctH.DebugSetMode(0);
                        PumpMs(150);
                        ctH.DebugToggleHistory(true);
                        PumpMs(220);
                        try
                        {
                            using (var bH = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                            {
                                DrawToBitmap(bH, new Rectangle(0, 0, bH.Width, bH.Height));
                                bH.Save(System.IO.Path.Combine(dir, "calc_hist.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "calc_hist.txt"),
                                ctH.DumpHistAlign() + Environment.NewLine + ctH.DumpStdAlign() + Environment.NewLine
                                + ctH.DumpGaps() + Environment.NewLine + ctH.DebugDumpAllAlign()
                                + "FIT " + ctH.DumpFit() + Environment.NewLine);
                        }
                        catch { }
                        ctH.DebugToggleHistory(false);
                        PumpMs(120);
                    }

                    // v1.6.3 专项取证：质量页切「元/克」（单价 99）后的 7 位数金额，字号必须缩到不裁尾
                    var mtG = page as MassTab;
                    if (mtG != null)
                    {
                        string dropInfo = mtG.DebugDropProbe();   // v1.6.4 取证：形状下拉滑动时行是否跳闪
                        string gramInfo = mtG.DebugPriceGram();
                        PumpMs(220);
                        try
                        {
                            using (var bM = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                            {
                                DrawToBitmap(bM, new Rectangle(0, 0, bM.Width, bM.Height));
                                bM.Save(System.IO.Path.Combine(dir, "mass_gram.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "mass_gram.txt"),
                                dropInfo + gramInfo + Environment.NewLine + mtG.DumpMassFit() + Environment.NewLine);
                        }
                        catch { }
                        mtG.DebugResetPriceUnit();
                        PumpMs(120);
                        // v1.6.4：球体（只有 1 个尺寸行）——切形状时上面几行不能再动，底部留白也要看着正常
                        mtG.DebugShowShape(3);
                        PumpMs(220);
                        try
                        {
                            using (var bS = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                            {
                                DrawToBitmap(bS, new Rectangle(0, 0, bS.Width, bS.Height));
                                bS.Save(System.IO.Path.Combine(dir, "mass_sphere.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                        }
                        catch { }
                        mtG.DebugShowShape(0);
                        PumpMs(150);
                    }

                    // v1.6.4 专项取证：单位换算货币页（刷新汇率改成小格子后，13 类仍要一行）
                    var utC = page as UnitTab;
                    if (utC != null)
                    {
                        utC.DebugSelectGroup("货币");
                        PumpMs(220);
                        try
                        {
                            using (var bU = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                            {
                                DrawToBitmap(bU, new Rectangle(0, 0, bU.Width, bU.Height));
                                bU.Save(System.IO.Path.Combine(dir, "unit_currency.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                        }
                        catch { }
                        utC.DebugSelectGroup("长度");
                        PumpMs(120);
                    }
                }
                SelectTab(0);
                PumpMs(200);
            }
            catch (Exception ex)
            {
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "pages_err.txt"), ex.ToString()); } catch { }
            }
        }

        /// <summary>列出越出父容器可视区的子控件（小窗口布局取证用）。</summary>
        private static void DumpOverflow(Control parent, System.Text.StringBuilder sb, int depth)
        {
            var pc = parent.ClientSize;
            foreach (Control c in parent.Controls)
            {
                if (!c.Visible) continue;
                if (c.Right > pc.Width + 1 || c.Bottom > pc.Height + 1)
                    sb.AppendLine("  " + new string(' ', depth * 2) + c.GetType().Name +
                                  " [" + (c.Text ?? "") + "] bounds=" + c.Bounds +
                                  " parent=" + parent.GetType().Name + " " + pc);
                DumpOverflow(c, sb, depth + 1);
            }
        }

        /// <summary>把页面控件树的矩形（换算成页面坐标）写出来，定位「卡片比可视区高」这类问题。</summary>
        private static void DumpTree(Control parent, System.Text.StringBuilder sb, Control pageRoot, int depth)
        {
            if (depth > 6) return;
            foreach (Control c in parent.Controls)
            {
                if (!c.Visible) continue;
                var r = RelRect(c, pageRoot);
                if (r.Width > 60 && r.Height > 24)
                    sb.AppendLine("  TREE" + new string(' ', depth * 2) + " " + c.GetType().Name + " " + r);
                DumpTree(c, sb, pageRoot, depth + 1);
            }
        }

        /// <summary>控件相对页面左上角的矩形（不依赖屏幕坐标，隐藏窗口下也准）。</summary>
        private static Rectangle RelRect(Control c, Control stopAt)
        {
            int x = 0, y = 0;
            var p = c;
            while (p != null && p != stopAt) { x += p.Left; y += p.Top; p = p.Parent; }
            return new Rectangle(x, y, c.Width, c.Height);
        }

        /// <summary>把页面里所有提示条的绝对矩形换成页面坐标写出来（小窗口取证用）。</summary>
        private static void DumpTips(Control parent, System.Text.StringBuilder sb, Control pageRoot)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is TipBar)
                {
                    var r = pageRoot.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
                    sb.AppendLine("  TIPBAR " + r + " pageClient=" + pageRoot.ClientSize);
                }
                DumpTips(c, sb, pageRoot);
            }
        }

        private void SaveProfileShots(string dir)
        {
            try
            {
                System.IO.Directory.CreateDirectory(dir);
                var picks = new List<KeyValuePair<string, ThreadSpec>>();
                var m = ThreadData.Build(ThreadData.Categories[0]);
                if (m.Count > 0) picks.Add(new KeyValuePair<string, ThreadSpec>("p0_60", m[0]));
                var wh = ThreadData.Build(ThreadData.Categories[2]);
                if (wh.Count > 0) picks.Add(new KeyValuePair<string, ThreadSpec>("p1_55", wh[0]));
                foreach (var sp in ThreadData.Build(ThreadData.Categories[4]))
                {
                    string tag = sp.Profile == 2 ? "p2_tr" : sp.Profile == 3 ? "p3_acme" : sp.Profile == 4 ? "p4_saw" : null;
                    if (tag == null) continue;
                    bool has = false;
                    foreach (var kv in picks) if (kv.Key == tag) has = true;
                    if (!has) picks.Add(new KeyValuePair<string, ThreadSpec>(tag, sp));
                }
                foreach (var kv in picks)
                {
                    var box = new ThreadProfileBox { Spec = kv.Value, Size = new Size(920, 300) };
                    using (var host = new Form
                    {
                        FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
                        StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000),
                        Size = new Size(920, 300), BackColor = Theme.CardBg
                    })
                    {
                        host.Controls.Add(box);
                        host.Show();
                        Application.DoEvents();
                        using (var bmp = new Bitmap(920, 300))
                        {
                            box.DrawToBitmap(bmp, new Rectangle(0, 0, 920, 300));
                            bmp.Save(System.IO.Path.Combine(dir, kv.Key + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        host.Hide();
                        host.Controls.Remove(box);
                    }
                    box.Dispose();
                }
            }
            catch (Exception ex) { DiagLog.Write("牙型取证图失败: " + ex.Message); }
        }

        /// <summary>
        /// v1.6.0 CI 取证：切到「计算器」页，依次截取 标准/科学/程序员/日期计算 四种模式。
        /// 只由 --shot-calc= 钩子调用，普通启动不进入。
        /// </summary>
        private void SaveCalcShots(string dir)
        {
            try
            {
                System.IO.Directory.CreateDirectory(dir);
                SelectTab(6);
                Application.DoEvents();
                var ct = _pages != null && _pages.Length > 6 ? _pages[6] as CalcTab : null;
                if (ct == null) { DiagLog.Write("calc 截图：计算器页未创建"); return; }
                for (int m = 0; m < 4; m++)
                {
                    ct.DebugSetMode(m);
                    Application.DoEvents();
                    Invalidate(true);
                    Update();
                    Application.DoEvents();
                    using (var bmp = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                        bmp.Save(System.IO.Path.Combine(dir, "calc_" + m + "_" +
                            (m == 0 ? "std" : m == 1 ? "sci" : m == 2 ? "prog" : "date") + ".png"),
                            System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                // 追加一张：标准模式 + 历史记录栏展开
                ct.DebugSetMode(0);
                ct.DebugSeedHistory();
                ct.DebugToggleHistory(true);
                Application.DoEvents();
                Update();
                Application.DoEvents();
                using (var bmpH = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bmpH, new Rectangle(0, 0, Width, Height));
                    bmpH.Save(System.IO.Path.Combine(dir, "calc_hist.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                // v1.6.4：历史栏上下边对齐的像素取证（dTop / dBot 都应为 0）
                try
                {
                    System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "calc_hist.txt"),
                        ct.DumpHistAlign() + Environment.NewLine + ct.DumpStdAlign() + Environment.NewLine
                        + ct.DumpGaps() + Environment.NewLine + ct.DebugDumpAllAlign()
                        + "FIT " + ct.DumpFit() + Environment.NewLine);
                }
                catch { }
                ct.DebugToggleHistory(false);

                // 再补两张：单位换算 → 货币（对汇率时间与刷新按钮）；滚到最后一屏（核对 30 项能下拉 + 细条显形）
                SelectTab(5);
                Application.DoEvents();
                var ut = _pages != null && _pages.Length > 5 ? _pages[5] as UnitTab : null;
                if (ut != null)
                {
                    ut.DebugSelectGroup("货币");
                    Application.DoEvents();
                    Update();
                    Application.DoEvents();
                    using (var bmpU = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(bmpU, new Rectangle(0, 0, Width, Height));
                        bmpU.Save(System.IO.Path.Combine(dir, "unit_currency.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    ut.DebugScrollToEnd();
                    Application.DoEvents();
                    Update();
                    Application.DoEvents();
                    using (var bmpE = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(bmpE, new Rectangle(0, 0, Width, Height));
                        bmpE.Save(System.IO.Path.Combine(dir, "unit_currency_end.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                DiagLog.Write("calc 截图：7 张已保存到 " + dir);
            }
            catch (Exception ex) { DiagLog.Write("calc 截图失败: " + ex.Message); }
        }

        /// <summary>
        /// v1.6.4：标签条（Dock.Top）高度在首帧之后还会被字体/DPI 再调一次，
        /// 内容区（Dock.Fill）可能仍停在「按旧条高」算出的高度上 —— 每个页面就比可见区高 40px 左右，
        /// 页面里贴底的东西（质量页/单位换算的提示条）会被窗口底边切掉半行。
        /// 这里每次布局都按标签条「当前实高」重摆内容区；本来就对的时候是空操作。
        /// </summary>
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            SyncContentBounds();
        }

        private bool _syncingContent;

        private void SyncContentBounds()
        {
            if (_syncingContent || _content == null || _tabStrip == null) return;
            try
            {
                _syncingContent = true;
                int top = _tabStrip.Height;
                var r = new Rectangle(0, top, ClientSize.Width, Math.Max(0, ClientSize.Height - top));
                if (_content.Dock != DockStyle.None || _content.Bounds != r)
                {
                    _content.Dock = DockStyle.None;
                    _content.Bounds = r;
                }
            }
            catch { }
            finally { _syncingContent = false; }
        }

        private void SelectTab(int idx)
        {
            if (idx < 0 || _pages == null || idx >= _pages.Length) return;
            // v1.6.5（用户：主选项卡切换时卡顿明显）：整段冻结重绘，只在最后上屏一次。
            bool locked = false;
            try { locked = LockWindowUpdate(Handle); } catch { }
            UserControl page = null;
            try
            {
                // 只改真正需要变化的那两页——原来每次都把 8 页的 Visible 全赋一遍，白白触发一轮重绘
                for (int i = 0; i < _pages.Length; i++)
                {
                    var pg = _pages[i];
                    if (pg == null) continue;
                    bool want = i == idx;
                    if (pg.Visible != want) pg.Visible = want;
                }
                page = EnsurePage(idx);
                if (page != null)
                {
                    if (!page.Visible) page.Visible = true;
                    page.BringToFront();
                }
                _tabStrip.Select(idx);
            }
            finally { if (locked) { try { LockWindowUpdate(IntPtr.Zero); } catch { } } }
            // 圆角包裹是幂等的，但整树走一遍要几十毫秒；每页包一次就够了（页面建好之后控件集合不变）
            if (page != null && _rounded.Add(idx))
            {
                var swA = System.Diagnostics.Stopwatch.StartNew();
                try { RoundInputs.Apply(page); } catch { }
                swA.Stop();
                LastApplyMs = swA.ElapsedMilliseconds;
            }
        }

        private readonly System.Collections.Generic.HashSet<int> _rounded = new System.Collections.Generic.HashSet<int>();
        /// <summary>取证用：上一次切页里「圆角包裹整树」花了多少毫秒。</summary>
        public long LastApplyMs;

        /// <summary>v1.5.63：按需创建标签页（首帧只建当前页，切明暗只重建当前页）。</summary>
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetGuiResources(IntPtr hProcess, int flags);

        /// <summary>v1.6.3：CI 内存取证——专用工作集 / 工作集 / GC 堆 / GDI 与 USER 句柄。</summary>
        private static string MemTag()
        {
            try
            {
                using (var pr = System.Diagnostics.Process.GetCurrentProcess())
                {
                    pr.Refresh();
                    long mb = 1024 * 1024;
                    long priv = pr.PrivateMemorySize64 / mb;
                    long ws = pr.WorkingSet64 / mb;
                    long gc = GC.GetTotalMemory(false) / mb;
                    int gdi = 0, usr = 0;
                    try { gdi = GetGuiResources(pr.Handle, 0); usr = GetGuiResources(pr.Handle, 1); } catch { }
                    return "priv=" + priv + "MB ws=" + ws + "MB gc=" + gc + "MB gdi=" + gdi + " usr=" + usr;
                }
            }
            catch { return "mem ?"; }
        }

        /// <summary>
        /// v1.6.3：CI 性能探针（TOOLBOX_PERF=输出路径）。测四件事：
        /// 启动到首帧、每页冷建、公差矩阵单帧重绘、质量页单次联动、计算器切模式。
        /// 只在 CI 里跑，跑完直接退出，不参与发布行为。
        /// </summary>
        private void RunPerf(string path)
        {
            var sb = new System.Text.StringBuilder();
            var swAll = System.Diagnostics.Stopwatch.StartNew();
            sb.AppendLine("BOOT ms=" + Program.Boot.ElapsedMilliseconds + " (进程启动 → 首帧+自检)");
            sb.AppendLine("MEM 起始 " + MemTag());
            // ① 每页冷建（先把已建的页都拆掉，逐页计时）
            for (int i = 0; i < _pages.Length; i++)
            {
                if (_pages[i] != null) { try { _content.Controls.Remove(_pages[i]); _pages[i].Dispose(); } catch { } _pages[i] = null; }
            }
            var cold = new List<string>();
            long coldSum = 0;
            for (int i = 0; i < _pages.Length; i++)
            {
                var t = System.Diagnostics.Stopwatch.StartNew();
                var pg = EnsurePage(i);
                try { if (pg != null) { pg.CreateControl(); pg.PerformLayout(); } } catch { }
                t.Stop(); coldSum += t.ElapsedMilliseconds;
                cold.Add(i + ":" + t.ElapsedMilliseconds);
                sb.AppendLine("  MEM page" + i + " " + MemTag());
            }
            sb.AppendLine("COLD pages=[" + string.Join(" ", cold) + "] sum=" + coldSum + " ms");
            // ② 公差矩阵单帧重绘（极限偏差视图）
            try
            {
                SelectTab(0);
                Application.DoEvents();
                var tol = _pages[0] as ToleranceTab;
                if (tol != null) sb.AppendLine("TOL " + tol.MeasurePaint(8));
            }
            catch (Exception ex) { sb.AppendLine("TOL EX " + ex.Message); }
            // ③ 质量页单次联动（改密度 → 三个读数重算 + 重排）
            try
            {
                SelectTab(4);
                Application.DoEvents();
                var mass = _pages[4] as MassTab;
                if (mass != null) sb.AppendLine("MASS " + mass.MeasureRecalc(12));
            }
            catch (Exception ex) { sb.AppendLine("MASS EX " + ex.Message); }
            // ④ 计算器切模式
            try
            {
                SelectTab(6);
                Application.DoEvents();
                var calc = _pages[6] as CalcTab;
                if (calc != null) sb.AppendLine("CALC " + calc.MeasureModes());
            }
            catch (Exception ex) { sb.AppendLine("CALC EX " + ex.Message); }
            sb.AppendLine("PERF total=" + swAll.ElapsedMilliseconds + " ms");
            try { System.IO.File.WriteAllText(path, sb.ToString()); } catch { }
            Application.Exit();
        }

        private UserControl EnsurePage(int idx)
        {
            if (idx < 0 || _pages == null || idx >= _pages.Length || _pageFactory == null) return null;
            if (_pages[idx] != null) return _pages[idx];
            try
            {
                var page = _pageFactory[idx]();
                page.Dock = DockStyle.Fill;
                page.Visible = false;
                if (_content != null) _content.Controls.Add(page);
                _pages[idx] = page;
                var st = page as SettingsTab;
                if (st != null)
                {
                    st.AppearanceChanged += OnAppearanceChanged;
                    st.ThemeChanged += ReloadForTheme;   // v1.5.15：主题色立即生效
                    st.ColorModeChanged += SwitchColorMode;   // v1.5.78：明暗切换只换色不重建
                }
                return page;
            }
            catch (Exception ex) { DiagLog.Write("建页失败 idx=" + idx + " : " + ex); return null; }
        }

        private void OnAppearanceChanged()
        {
            try { Theme.ApplyWindowCorner(this, AppConfig.Current.EffectiveRadius); } catch { }
            try { Theme.ApplyWindowDark(this); } catch { }   // v1.5.62：标题栏跟随明暗
            try { Theme.RefreshWindowFrame(this); } catch { } // v1.5.76：只刷一次边框
            try { Theme.ApplyRadius(this); } catch { }
        }

        private void ShowWindow()
        {
            Show();
            try
            {
                var wa = Screen.FromControl(this).WorkingArea;
                WindowState = (wa.Width < 1280 || wa.Height < 840) ? FormWindowState.Maximized : FormWindowState.Normal;
            }
            catch { WindowState = FormWindowState.Normal; }
            Activate();
        }

        private void ExitApp()
        {
            _reallyExit = true;
            try { _tray.Visible = false; _tray.Dispose(); } catch { }
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // 方案 B：点 X 不退出，最小化到系统托盘；仅托盘菜单「退出」真正结束
            if (!_reallyExit && AppConfig.Current.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                // v1.5.15：用户要求「首次点 × 后不要在任务栏弹窗提示」——直接静默最小化到托盘
                return;
            }
            try { if (_tray != null) _tray.Visible = false; } catch { }
            base.OnFormClosing(e);
        }
    }

    /// <summary>标签条容器：灰底上排列 4 张独立 Arous 卡片式 Tab（真实 Button，UIA/键盘可访问，CI 可逐页点击）。
    /// 卡片间留缝、各自描边，选中卡浅青底 + 青绿边；切换由 TabButton.Active 重绘，无接缝残留。</summary>
    internal class TabBar : Panel
    {
        private readonly TabButton[] _btns;
        private int _selected;
        public event Action<int> TabChanged;

        // v1.6.3（用户：去掉顶部「工具箱」标题条、节省空间；复制的提示放到设置按钮后面）：
        // 全局「已复制：…」提示改画在标签条最右侧——即「设置」按钮之后的空白区，单行、超长省略、3.5s 后淡出。
        internal static TabBar Instance;
        private string _tipText;
        private string[] _tipCands;
        private const float TipFontPt = 9.6f;
        private long _tipStartMs = long.MinValue;
        private readonly int TipHoldMs = 3500;
        private readonly int TipFadeMs = 500;
        private readonly System.Windows.Forms.Timer _tipTimer;

        /// <summary>把「已复制」提示打到标签条右侧（没有标签条时返回 false，由调用方回退到旧 ToolTip）。</summary>
        internal static bool ShowTipGlobal(string text)
        {
            var b = Instance;
            if (b == null || b.IsDisposed) return false;
            b.ShowTip(text);
            return true;
        }

        internal void ShowTip(string text)
        {
            _tipText = text ?? "";
            _tipCands = BuildTipCands(_tipText);
            _tipStartMs = AppEnv.TickMs;
            _tipTimer.Stop();
            _tipTimer.Start();
            Invalidate();
        }

        /// <summary>
        /// v1.6.8（用户：点了公称尺寸后提示只写「已复制: 10」，以为复制错了）：
        /// 提示原来用 EllipsisCharacter 硬裁到可用宽度里，852 之类窄窗会把「已复制：100」切成半截数字，
        /// 看上去像复制了「10」。现在改成「分级候选 + 完整落笔」：从全文开始，依次退到分句、短语、
        /// 「已复制：代号」、「已复制」，只画那个真能整句放下的，绝不再出现半截数字。
        /// </summary>
        private static string[] BuildTipCands(string text)
        {
            if (string.IsNullOrEmpty(text)) return new string[0];
            var list = new List<string>();
            string flat = text.Replace("\r", " ").Replace("\n", " ").Trim();
            list.Add(flat);
            foreach (char sep in new[] { '；', '。', '！', '？', '，', ',' })
            {
                int cut = flat.IndexOf(sep);
                if (cut > 3) list.Add(flat.Substring(0, cut));
            }
            // 「已复制：Φ100 H6：上偏差 +0.022」这类，再退到第一个冒号后的主体前缀
            string prefix = "已复制：";
            string body = flat.StartsWith(prefix) ? flat.Substring(prefix.Length) : flat;
            int c2 = body.IndexOfAny(new[] { '：', '，', '；', ' ', '；' });
            if (c2 > 0 && c2 < body.Length) list.Add(prefix + body.Substring(0, c2));
            if (body.Length > 12) list.Add(prefix + body.Substring(0, 12) + "…");
            list.Add(prefix.TrimEnd('：'));
            return list.ToArray();
        }

        /// <summary>CI 取证：按当前宽度真正会画出来的那句提示（不裁字）。</summary>
        internal string TipShownText()
        {
            var cands = _tipCands ?? new string[0];
            var tr = TipRect();
            if (tr.Width <= 8) return "";
            using (var g = CreateGraphics())
            {
                foreach (var c in cands)
                {
                    if (string.IsNullOrEmpty(c)) continue;
                    var sz = TextRenderer.MeasureText(g, c, Theme.F(TipFontPt), new Size(int.MaxValue, int.MaxValue),
                        TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    if (sz.Width <= tr.Width - 4) return c;
                }
            }
            return "";
        }

        private float TipAlpha()
        {
            if (string.IsNullOrEmpty(_tipText)) return 0f;
            long e = AppEnv.TickMs - _tipStartMs;
            if (e <= TipHoldMs) return 1f;
            if (e >= TipHoldMs + TipFadeMs) return 0f;
            return 1f - (e - TipHoldMs) / (float)TipFadeMs;
        }

        /// <summary>CI 取证：当前提示文字与透明度（0 表示已淡出）。</summary>
        internal string TipTextForTest { get { return _tipText; } }
        internal float TipAlphaForTest { get { return TipAlpha(); } }

        /// <summary>CI 取证：提示区左边界（「设置」按钮右缘 + 16px）与可用宽度。</summary>
        internal Rectangle TipRect()
        {
            if (_btns == null || _btns.Length == 0) return Rectangle.Empty;
            int x = _btns[_btns.Length - 1].Right + 16;
            return new Rectangle(x, 0, Math.Max(0, Width - x - 10), Height);
        }

        /// <summary>CI 取证：第 i 个主 Tab 的屏幕矩形。</summary>
        public Rectangle ButtonRect(int i)
        {
            if (_btns == null || i < 0 || i >= _btns.Length) return Rectangle.Empty;
            var b = _btns[i];
            return b.IsHandleCreated ? b.RectangleToScreen(b.ClientRectangle) : Rectangle.Empty;
        }

        /// <summary>CI 取证：第 i 个主 Tab 控件本身（要往里发 WM_MOUSEMOVE 触发悬停）。</summary>
        public Control ButtonControl(int i)
        {
            if (_btns == null || i < 0 || i >= _btns.Length) return null;
            return _btns[i];
        }

        public TabBar(string[] names)
        {
            // v1.6.3：标题条去掉后，卡片在「标题栏底 → 页面首行」之间上下等距居中：
            // 上方留 12px，下方由各页 wrap 的 14px 顶内边距承接（用户：上下空位不一样、没居中）。
            Height = 46;
            Instance = this;
            _tipTimer = new System.Windows.Forms.Timer { Interval = 60 };
            _tipTimer.Tick += (s, e) =>
            {
                float a = TipAlpha();
                if (a <= 0f) { _tipTimer.Stop(); _tipText = null; }
                Invalidate(TipRect());
            };
            BackColor = Theme.PageBg;   // v1.5.5：与内容区同色，消除白底通栏分界（用户反馈底部横线太长、超过 R 角）
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _btns = new TabButton[names.Length];
            // v1.5.9 Arous 卡片化：4 个 Tab 为各自独立的白卡，卡间留 10px 灰底缝隙；
            // 不再重叠 1px、不再用最左遮罩（旧重叠是为消除连体胶囊的 HWND 接缝，独立卡片自带描边后无需）。
            const int gap = 7;
            const int cardH = 34;
            int x = 18;
            for (int i = 0; i < names.Length; i++)
            {
                var b = new TabButton(i + 1, names[i])
                {
                    Left = x,
                    Top = 12,                      // 上留白 12，与页面顶部 14px 内边距视觉等距
                    Height = cardH
                };
                b.Width = b.PreferredWidth;
                int idx = i;
                b.Click += (s, e) => Select(idx);
                _btns[i] = b;
                Controls.Add(b);
                x += b.Width + gap;
            }
            _btns[0].Active = true;
        }

        public int SelectedIndex => _selected;

        public void Select(int idx)
        {
            if (idx < 0 || idx >= _btns.Length || idx == _selected) return;
            _selected = idx;
            for (int i = 0; i < _btns.Length; i++) _btns[i].Active = i == idx;
            Invalidate();
            TabChanged?.Invoke(idx);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            // v1.5.5：去掉横贯所有 Tab 的长轨道线与底部 3px 指示条（用户反馈“横线太长、超过 R 角”）。
            // 选中态完全由 TabButton 的圆角胶囊 + 青绿圆点 + 加粗文字表达；TabBar 与内容区同为 PageBg，
            // 顶部不再有任何通栏分界线，圆角/直角随全局设置。

            // v1.6.3：全局「已复制」提示画在「设置」按钮右侧的空白区（原来在已删除的标题条里）
            float ta = TipAlpha();
            var tr = TipRect();
            if (ta > 0.01f && !string.IsNullOrEmpty(_tipText) && tr.Width > 40)
            {
                Color ink = Theme.Ink, bg = BackColor;
                var blended = Color.FromArgb(255,
                    (int)(bg.R + (ink.R - bg.R) * ta),
                    (int)(bg.G + (ink.G - bg.G) * ta),
                    (int)(bg.B + (ink.B - bg.B) * ta));
                var f = Theme.F(TipFontPt);   // 共享字体，不 Dispose
                string show = TipShownText();
                if (!string.IsNullOrEmpty(show))
                {
                    var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
                              | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter
                              | TextFormatFlags.Left;
                    TextRenderer.DrawText(g, show, f, new Rectangle(tr.X, tr.Y, tr.Width - 2, tr.Height), blended, flags);
                }
            }
        }
    }

    /// <summary>标签按钮：数字圆点 + 文字 + 选中浅底（圆角跟随全局）；不画底部指示条（由 TabBar 统一绘制）。</summary>
    internal class TabButton : Button
    {
        // v1.5.8：未选中步骤标签专用深灰（在 243 页面底上对比约 7.5:1，明显优于 Theme.Sub 的偏淡观感）
        private static Color TabInactiveText => Theme.Sub;

        public int Num { get; }
        private bool _active;
        private bool _hover;
        /// <summary>选中态；赋值即重绘，避免切换 Tab 后旧按钮残留选中底色、出现多项同时选中（v1.5.2 第三轮修复）。</summary>
        public bool Active
        {
            get => _active;
            set
            {
                if (_active == value) return;
                _active = value;
                Invalidate();
            }
        }

        // v1.5.4：真实鼠标 hover/焦点/离开时，按钮自身与父 TabBar 都强制全量重绘。
        // 相邻 Button 是独立 HWND，系统在 hover/焦点态可能在交界画 1px 灰竖线，鼠标移开后若不
        // 主动重绘会残留；这里在状态变化的第一时间清掉按钮与父栏的失效区，杜绝“移开后残留”。
        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
            Parent?.Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
            Parent?.Invalidate();
        }
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
            Parent?.Invalidate();
        }
        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
            Parent?.Invalidate();
        }

        // v1.5.3：自绘 Tab 不使用系统焦点虚线框——其上下边被 TabBar 边缘/选中指示条遮挡，
        // 只剩左右两条灰竖线显脏；选中态已由浅青底 + 青绿圆点 + 粗体字清晰表达。
        protected override bool ShowFocusCues => false;

        // v1.5.3：彻底去掉 Button 窗口的系统 3D/主题边框。相邻按钮无缝排列时，右侧按钮左缘会露出
        // 1px 灰色 3DLIGHT 竖线（#E0E0E0，贯穿按钮全高），FlatAppearance.BorderColor 无法控制它。
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style &= ~0x00800000;          // WS_BORDER
                cp.ExStyle &= ~0x00000200;         // WS_EX_CLIENTEDGE
                cp.ExStyle &= ~0x00020000;         // WS_EX_STATICEDGE
                cp.ExStyle &= ~0x00000100;         // WS_EX_WINDOWEDGE
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCPAINT = 0x0085;
            const int WM_NCACTIVATE = 0x0086;
            if (m.Msg == WM_NCPAINT) { m.Result = IntPtr.Zero; return; }    // 不绘制非客户区边框
            if (m.Msg == WM_NCACTIVATE) { m.Result = (IntPtr)1; return; } // 激活/失活均不重绘边框
            base.WndProc(ref m);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // 不调用 base：Button 基类背景/主题绘制可能在边缘留下灰线；OnPaint 已整体填充白色。
        }
        public int PreferredWidth { get; }

        public TabButton(int num, string text)
        {
            Num = num;
            Text = text;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            FlatAppearance.BorderColor = Theme.PageBg;   // v1.5.5：与 TabBar 灰底同色，杜绝边缘灰线/白块
            FlatAppearance.MouseOverBackColor = Theme.PageBg;
            FlatAppearance.MouseDownBackColor = Theme.PageBg;
            BackColor = Theme.PageBg;
            ForeColor = Theme.Sub;
            Font = Theme.F(10.5f);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            using (var g = CreateGraphics())
            {
                var sz = TextRenderer.MeasureText(g, text, Font);
                // v1.5.13 用户要求去掉 1/2/3/4 数字与圆点：左右对称 16px 内边距，文字居中
                PreferredWidth = sz.Width + 22;   // v1.6.3：8 个标签整体收窄（用户：宽度调小一些）
            }
        }

        /// <summary>CI 取证：直接置悬停态（不依赖真实鼠标）。</summary>
        public void DebugHover(bool on) { _hover = on; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // 按钮 HWND 底与 TabBar 同色（卡片占满按钮，此填充仅兜底边缘）
            using (var br = new SolidBrush(Theme.PageBg))
                g.FillRectangle(br, new Rectangle(0, 0, Width, Height));

            // ===== v1.5.9 Arous 卡片化：每个 Tab 是一张独立卡片，灰底(243)上白卡 + 1px 细边，与背景明确区分 =====
            int cr = Theme.CornerRadius > 0 ? Math.Min(8, Theme.CornerRadius) : 0;
            var cardRect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);

            Color fill, border;
            if (Active)
            {
                // v1.5.14（用户选 A 方案）：选中态整块填充主题深青、白字，与未选中白卡形成块面级差异
                fill = Theme.Teal;
                border = Theme.TealDark;
            }
            else if (_hover)
            {
                fill = Theme.HoverFill;                                    // 未选中 hover：主色浅底（全站唯一悬停色）
                border = Theme.CardLineStrong;                                              // 描边加深
            }
            else
            {
                fill = Theme.CardBg;                                                         // 未选中：白卡
                border = Theme.CardLine;                                                    // Arous 1px 细边
            }

            using (var path = Glyph.RoundedRect(cardRect, cr))
            {
                using (var fb = new SolidBrush(fill)) g.FillPath(fb, path);
                using (var bp = new Pen(border, 1f)) g.DrawPath(bp, path);
            }

            // ===== 文字：选中＝白字粗体（压在深青实底上），未选中＝深灰常规（v1.5.13 去掉数字与圆点后水平居中） =====
            Color tc = Active ? Color.White : TabInactiveText;
            var tf = Theme.F(10.5f, Active ? FontStyle.Bold : FontStyle.Regular);   // 共享字体，不 Dispose
            using (var tb = new SolidBrush(tc))
            {
                // v1.5.39（用户：多处文字上下不居中）：墨迹居中
                TextInk.DrawCentered(g, Text, tf, new Rectangle(8, 0, Math.Max(10, Width - 16), Height), tc);
            }
        }
    }

    /// <summary>v1.5.63：双缓冲内容面板（切页、切明暗时不出现逐帧擦白）。</summary>
    internal sealed class BufferedPanel : Panel
    {
        public BufferedPanel() { DoubleBuffered = true; }
    }
}
