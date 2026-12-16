using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Toolbox
{
    public class MainForm : Form
    {
        private readonly TabBar _tabStrip;
        private readonly UserControl[] _pages;
        private readonly NotifyIcon _tray;
        private bool _reallyExit;
        private readonly int _shotWidth;   // CI 截图钩子：>0 时强制窗口宽度；普通用户为 0，零影响
        private readonly int _shotHeight; // CI 截图钩子：>0 时强制窗口高度（超高窗口一屏截全设置页）；普通用户为 0

        public MainForm(int shotWidth = 0, int shotHeight = 0)
        {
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
                new MassTab { Dock = DockStyle.Fill },
                new SettingsTab { Dock = DockStyle.Fill }
            };
            ((SettingsTab)_pages[3]).AppearanceChanged += OnAppearanceChanged;

            // 标签条（单一自绘控件：底线贯穿、选中段覆盖，杜绝多按钮接缝/切换残留）
            string[] names = { "公差查询", "螺纹查询", "质量计算", "设置" };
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
                if (AppConfig.Current.ShowTrayHint)
                {
                    AppConfig.Current.ShowTrayHint = false;
                    AppConfig.Current.Save();
                    try
                    {
                        _tray.ShowBalloonTip(3500, "工具箱仍在后台运行",
                            "已最小化到系统托盘。双击托盘图标恢复窗口；右键托盘图标可「退出工具箱」。",
                            ToolTipIcon.Info);
                    }
                    catch { }
                }
                return;
            }
            try { if (_tray != null) _tray.Visible = false; } catch { }
            base.OnFormClosing(e);
        }
    }

    /// <summary>标签条容器：白底 + 一条贯穿底线 + 选中段青绿指示条；内部为真实 Button（UIA/键盘可访问，CI 可逐页点击）。
    /// 按钮无缝连续排列、高度不覆盖底部指示条，按钮自身不画底线，根治多按钮间隙接缝与切换残留。</summary>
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
            int x = 18;
            for (int i = 0; i < names.Length; i++)
            {
                var b = new TabButton(i + 1, names[i])
                {
                    Left = x,
                    Top = 1,
                    Height = 40   // v1.5.5：胶囊在 42 高 TabBar 内垂直居中（上下各留 1px）
                };
                b.Width = b.PreferredWidth;
                int idx = i;
                b.Click += (s, e) => Select(idx);
                _btns[i] = b;
                Controls.Add(b);
                // 相邻按钮重叠 1px（后加入者 z-order 更高、不透明底覆盖交界），彻底消除两个独立
                // HWND 接缝处系统绘制的 1px 灰竖线（hover/焦点后残留）；胶囊左右各内缩 2px，不会被切。
                x += b.Width - 1;
            }
            _btns[0].Active = true;

            // 最左缘遮罩：首个 TabButton 是独立 HWND，其最左列在焦点/hover 态可能露出系统 1px 灰边
            // （与相邻按钮接缝同源；中间接缝已用重叠 1px 消除，最左缘无相邻窗口覆盖）。用 2px 白色
            // 无边框 Panel 盖住该列；该区域在选中胶囊/圆点之外，不影响点击与视觉。
            var leftMask = new Panel
            {
                Location = new Point(_btns[0].Left, 0),
                Size = new Size(2, Height),
                BackColor = Theme.PageBg,
                BorderStyle = BorderStyle.None
            };
            Controls.Add(leftMask);
            leftMask.BringToFront();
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
                PreferredWidth = sz.Width + 46;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var rect = new Rectangle(0, 0, Width, Height);
            using (var br = new SolidBrush(Theme.PageBg))
                g.FillRectangle(br, rect);

            // 悬停浅底（未选中时极淡反馈；选中态由下方 TealLl 胶囊表达，不叠加）
            if (_hover && !Active)
            {
                int hcr = Theme.CornerRadius > 0 ? Math.Min(8, Theme.CornerRadius) : 0;
                using (var hp = Glyph.RoundedRect(new Rectangle(2, 1, Width - 4, Height - 2), hcr))
                using (var hb = new SolidBrush(Color.FromArgb(0xF4, 0xF8, 0xF8)))
                    g.FillPath(hb, hp);
            }

            // 选中胶囊（圆角跟随全局设置；直角模式为直角）。左右各内缩 2px：相邻按钮重叠 1px 时，
            // 后一个按钮的不透明底只会盖住本按钮最右 1px 外沿，切不到圆角胶囊。
            if (Active)
            {
                int cr = Theme.CornerRadius > 0 ? Math.Min(8, Theme.CornerRadius) : 0;
                var capRect = new Rectangle(2, 1, Width - 4, Height - 2);
                using (var path = Glyph.RoundedRect(capRect, cr))
                using (var br = new SolidBrush(Theme.TealLl))
                {
                    g.FillPath(br, path);
                    // v1.5.5：灰底上给胶囊一圈极淡青绿描边，保证选中态边缘清晰（直角态同样为直角）
                    using (var pen = new Pen(Color.FromArgb(0x45, Theme.Teal.R, Theme.Teal.G, Theme.Teal.B), 1f))
                        g.DrawPath(pen, path);
                }
            }

            int cy = Height / 2;
            int dot = 19;
            int dx = 16;
            var dotRect = new Rectangle(dx, cy - dot / 2, dot, dot);
            if (Active)
            {
                // 选中：青绿实底 + 白数字
                using (var db = new SolidBrush(Theme.Teal))
                    g.FillEllipse(db, dotRect);
                using (var nf = Theme.F(9f, FontStyle.Bold))
                using (var nb = new SolidBrush(Color.White))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(Num.ToString(), nf, nb, dotRect, sf);
                }
            }
            else
            {
                // v1.5.8：未选中改为「白底 + 灰青描边 + 深灰数字」。原浅灰底(215,222,225)+白数字
                // 与 243 背景对比仅约 1.3:1，数字 2/3/4 几乎隐形、整体像与背景重合。
                // 空心步骤点既保证数字清晰，又保持轻盈、不抢选中青绿胶囊的视觉焦点。
                using (var db = new SolidBrush(Color.White))
                    g.FillEllipse(db, dotRect);
                using (var dp = new Pen(Color.FromArgb(0xC2, 0xCE, 0xD2), 1.2f))
                    g.DrawEllipse(dp, dotRect);
                using (var nf = Theme.F(9f, FontStyle.Bold))
                using (var nb = new SolidBrush(TabInactiveText))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(Num.ToString(), nf, nb, dotRect, sf);
                }
            }

            // v1.5.8：未选中文字用比 Theme.Sub 更深的专用灰（约 7.5:1 对比），选中仍为青绿粗体
            Color tc = Active ? Theme.TealDark : TabInactiveText;
            using (var tf = Theme.F(10.5f, Active ? FontStyle.Bold : FontStyle.Regular))
            using (var tb = new SolidBrush(tc))
            {
                var tr = new RectangleF(dx + dot + 8, 0, Width - dx - dot - 12, Height);
                var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString(Text, tf, tb, tr, sf);
            }
        }
    }
}
