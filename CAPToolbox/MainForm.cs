using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Toolbox
{
    public class MainForm : Form
    {
        private TabBar _tabStrip;
        private UserControl[] _pages;
        private NotifyIcon _tray;
        private bool _reallyExit;
        private readonly int _shotWidth;   // CI 截图钩子：>0 时强制窗口宽度；普通用户为 0，零影响
        private readonly int _shotHeight; // CI 截图钩子：>0 时强制窗口高度（超高窗口一屏截全设置页）；普通用户为 0

        private readonly bool _shotTip;
        private readonly string _shotProfiles;
        private readonly bool _shotShowAll;

        public MainForm(int shotWidth = 0, int shotHeight = 0, bool shotTip = false, string shotProfiles = null, bool shotShowAll = false)
        {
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
            MinimumSize = new Size(Math.Min(1120, wa0.Width), Math.Min(700, wa0.Height));
            if (_shotWidth > 0)
            {
                // CI 截图钩子：句柄创建前强制普通窗口 + 指定宽度，跳过小屏自动最大化。
                // 必须在构造函数（Handle 尚未创建）设置，避免“先 Maximized 再还原”的异步状态竞争覆盖尺寸。
                WindowState = FormWindowState.Normal;
                StartPosition = FormStartPosition.Manual;
                Location = new Point(0, 0);
                Width = _shotWidth;
                Height = _shotHeight > 0 ? _shotHeight : 820;
            }
            else if (wa0.Width < 1280 || wa0.Height < 840)
                WindowState = FormWindowState.Maximized;
            Font = Theme.F(9.5f);
            BackColor = Theme.PageBg;
            try { Icon = Glyph.MakeAppIcon(Theme.Teal); } catch { }

            BuildUi();
        }


        /// <summary>
        /// v1.5.15：整窗 UI 构建（构造函数与「主题色热切换」共用同一份代码，
        /// 保证重建后的控件树与启动时逐像素一致，不会出现只改了一半的颜色）。
        /// </summary>
        private void BuildUi()
        {
            // 顶部渐变头
            var header = new HeaderPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                Title = "工具箱",
                Sub = ""
            };

            _pages = new UserControl[]
            {
                new ToleranceTab { Dock = DockStyle.Fill },
                new ThreadTab { Dock = DockStyle.Fill },
                new InsertTab { Dock = DockStyle.Fill },    // v1.5.29：钢丝螺套独立主选项卡
                new BoltTab { Dock = DockStyle.Fill },      // v1.5.18：内六角螺栓规格表
                new MassTab { Dock = DockStyle.Fill },
                new UnitTab { Dock = DockStyle.Fill },      // v1.5.28：中英单位换算
                new SettingsTab { Dock = DockStyle.Fill }
            };
            ((SettingsTab)_pages[6]).AppearanceChanged += OnAppearanceChanged;
            ((SettingsTab)_pages[6]).ThemeChanged += ReloadForTheme;   // v1.5.15：主题色立即生效

            // 标签条（4 张独立 Arous 卡片式 Tab，UIA 可逐页切换）
            string[] names = { "公差查询", "螺纹查询", "钢丝螺套", "螺栓查询", "质量计算", "单位换算", "设置" };
            _tabStrip = new TabBar(names) { Dock = DockStyle.Top };
            _tabStrip.TabChanged += SelectTab;

            // 内容区（Fill）
            var content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };
            foreach (var p in _pages)
            {
                p.Dock = DockStyle.Fill;
                content.Controls.Add(p);
            }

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
            Controls.Add(content);
            Controls.Add(_tabStrip);
            Controls.Add(header);

            SelectTab(0);
        }

        /// <summary>
        /// 主题色热切换：拆掉整棵控件树、按新配色重建，保留当前标签页与窗口几何。
        /// 不做 Application.Restart（用户要求「改完立即生效，不用重启」）。
        /// </summary>
        public void ReloadForTheme()
        {
            int idx = _tabStrip != null ? _tabStrip.SelectedIndex : 0;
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
            BuildUi();
            if (idx > 0) SelectTab(idx);
            try { Theme.ApplyWindowCorner(this, AppConfig.Current.EffectiveRadius); } catch { }
            try { Theme.ApplyRadius(this); } catch { }
            ResumeLayout(true);
            Invalidate(true);
            Update();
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
                    MinimumSize = new Size(Math.Min(1120, wa.Width), Math.Min(700, wa.Height));
                    WindowState = FormWindowState.Maximized;
                }
            }
            catch { }
            try { RoundInputs.Apply(this); } catch { }   // 统一把输入控件包进圆角容器（仅一次，幂等）
            try { Theme.ApplyWindowCorner(this, AppConfig.Current.EffectiveRadius); } catch { }
            try { Theme.ApplyRadius(this); } catch { }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            DumpHwndProbe();
            if (!string.IsNullOrEmpty(_shotProfiles)) SaveProfileShots(_shotProfiles);
            if (_shotShowAll && _pages.Length > 0 && _pages[0] is ToleranceTab tol0) tol0.ShowAllForShot();
            if (_shotTip)
            {
                // CI 专用：把提示条打成常驻，任何一张截图都能核对它在标题右侧的位置
                var tt = new System.Windows.Forms.Timer { Interval = 800 };
                int shown = 0;
                tt.Tick += (s2, e2) =>
                {
                    // 只在前几秒常驻（开局截图能核对位置）；之后停掉，避免盖掉真实复制提示（v1.5.30）
                    if (++shown > 6) { tt.Stop(); tt.Dispose(); return; }
                    HeaderPanel.ShowTipGlobal("已复制：Φ100 H6：上偏差 +0.022，下偏差 0；最大 100.022 mm，最小 100.000 mm");
                };
                tt.Start();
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


        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point p);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private static extern int GetClassName(IntPtr h, System.Text.StringBuilder sb, int n);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private static extern int GetWindowText(IntPtr h, System.Text.StringBuilder sb, int n);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr wp, IntPtr lp);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetFocus();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetCaretPos(out Point p);

        /// <summary>临时取证：焦点框此刻在系统眼里是什么状态（追加写，保留最近若干行）。</summary>
        private void DumpHwndProbe()
        {
            string path = Environment.GetEnvironmentVariable("TOOLBOX_DUMP");
            if (string.IsNullOrEmpty(path)) return;
            var tt = new System.Windows.Forms.Timer { Interval = 500 };
            int n = 0;
            tt.Tick += (s2, e2) =>
            {
                if (++n > 4000) { tt.Stop(); tt.Dispose(); return; }
                try
                {
                    var lines = new System.Text.StringBuilder();
                    foreach (Control c in AllChildren(this))
                    {
                        var pb = c as PlainBox;
                        if (pb == null || !pb.IsHandleCreated) continue;
                        long raw = (long)SendMessage(pb.Handle, 0x00B0, IntPtr.Zero, IntPtr.Zero);
                        int bs = (int)(raw & 0xFFFF), be = (int)((raw >> 16) & 0xFFFF);
                        bool bad = be > bs;
                        if (!bad && !pb.Focused) continue;
                        Point cp; GetCaretPos(out cp);
                        lines.AppendFormat("{1} text=[{0}] sel={2}/{3} visible={4} focused={5} osFocus={6} caret=({7},{8})\r\n",
                            pb.Text, DateTime.Now.ToString("HH:mm:ss.fff"), bs, be, pb.Visible, pb.Focused,
                            pb.Handle == GetFocus(), cp.X, cp.Y);
                    }
                    if (lines.Length == 0) return;
                    System.IO.File.AppendAllText(path, lines.ToString());
                }
                catch { }
            };
            tt.Start();
        }

        private static System.Collections.Generic.IEnumerable<Control> AllChildren(Control root)
        {
            foreach (Control c in root.Controls)
            {
                yield return c;
                foreach (var g in AllChildren(c)) yield return g;
            }
        }

        /// <summary>
        /// CI 取证：把五种牙型（60°/55°/梯形/ACME/锯齿）各渲染一张 PNG。
        /// 图是同一套绘制代码离屏画出来的，用于逐张核对角度标注与文字有没有压线。
        /// </summary>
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
                        Size = new Size(920, 300), BackColor = Color.White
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

        private void SelectTab(int idx)
        {
            if (idx < 0 || idx >= _pages.Length) return;
            for (int i = 0; i < _pages.Length; i++)
                _pages[i].Visible = i == idx;
            _pages[idx].BringToFront();
            _tabStrip.Select(idx);
            try { RoundInputs.Apply(_pages[idx]); } catch { }   // 幂等兜底：动态/懒建输入控件切到该页时补圆角包裹
        }

        private void OnAppearanceChanged()
        {
            try { Theme.ApplyWindowCorner(this, AppConfig.Current.EffectiveRadius); } catch { }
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

        public TabBar(string[] names)
        {
            Height = 42;
            BackColor = Theme.PageBg;   // v1.5.5：与内容区同色，消除白底通栏分界（用户反馈底部横线太长、超过 R 角）
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _btns = new TabButton[names.Length];
            // v1.5.9 Arous 卡片化：4 个 Tab 为各自独立的白卡，卡间留 10px 灰底缝隙；
            // 不再重叠 1px、不再用最左遮罩（旧重叠是为消除连体胶囊的 HWND 接缝，独立卡片自带描边后无需）。
            const int gap = 10;
            const int cardH = 34;
            int x = 18;
            for (int i = 0; i < names.Length; i++)
            {
                var b = new TabButton(i + 1, names[i])
                {
                    Left = x,
                    Top = (Height - cardH) / 2,   // 卡片在 42 高 TabBar 内垂直居中（上下各 4px）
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
        }
    }

    /// <summary>标签按钮：数字圆点 + 文字 + 选中浅底（圆角跟随全局）；不画底部指示条（由 TabBar 统一绘制）。</summary>
    internal class TabButton : Button
    {
        // v1.5.8：未选中步骤标签专用深灰（在 243 页面底上对比约 7.5:1，明显优于 Theme.Sub 的偏淡观感）
        private static readonly Color TabInactiveText = Color.FromArgb(0x4A, 0x56, 0x5E);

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
                PreferredWidth = sz.Width + 32;
            }
        }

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
                fill = Color.FromArgb(0xF6, 0xFA, 0xF9);                                    // 未选中 hover：极浅青
                border = Theme.CardLineStrong;                                              // 描边加深
            }
            else
            {
                fill = Color.White;                                                         // 未选中：白卡
                border = Theme.CardLine;                                                    // Arous 1px 细边
            }

            using (var path = Glyph.RoundedRect(cardRect, cr))
            {
                using (var fb = new SolidBrush(fill)) g.FillPath(fb, path);
                using (var bp = new Pen(border, 1f)) g.DrawPath(bp, path);
            }

            // ===== 文字：选中＝白字粗体（压在深青实底上），未选中＝深灰常规（v1.5.13 去掉数字与圆点后水平居中） =====
            Color tc = Active ? Color.White : TabInactiveText;
            using (var tf = Theme.F(10.5f, Active ? FontStyle.Bold : FontStyle.Regular))
            using (var tb = new SolidBrush(tc))
            {
                // v1.5.39（用户：多处文字上下不居中）：墨迹居中
                TextInk.DrawCentered(g, Text, tf, new Rectangle(8, 0, Math.Max(10, Width - 16), Height), tc);
            }
        }
    }
}
