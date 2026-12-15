using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Toolbox
{
    public class MainForm : Form
    {
        private readonly Panel _tabBar;
        private readonly TabButton[] _tabBtns;
        private readonly UserControl[] _pages;
        private readonly NotifyIcon _tray;
        private bool _reallyExit;

        public MainForm()
        {
            string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.2.1";
            Text = "工具箱 v" + ver;
            Width = 1280;
            Height = 840;
            StartPosition = FormStartPosition.CenterScreen;
            // 小屏/笔记本（1366×768、CI 1024×768 等）工作区放不下设计尺寸时：
            // 同步下调最小尺寸并最大化，避免窗口底部伸入任务栏、右侧超出屏幕。
            var wa0 = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
            MinimumSize = new Size(Math.Min(1120, wa0.Width), Math.Min(700, wa0.Height));
            if (wa0.Width < 1280 || wa0.Height < 840)
                WindowState = FormWindowState.Maximized;
            Font = Theme.F(9.5f);
            BackColor = Color.White;
            try { Icon = Glyph.MakeAppIcon(Theme.Teal); } catch { }

            // 顶部渐变头
            var header = new HeaderPanel
            {
                Dock = DockStyle.Top,
                Height = 52,
                Title = "工具箱",
                Sub = ""
            };

            // 标签条
            _tabBar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Color.White };
            var tabLine = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Line };
            _tabBar.Controls.Add(tabLine);

            _pages = new UserControl[]
            {
                new ToleranceTab { Dock = DockStyle.Fill },
                new ThreadTab { Dock = DockStyle.Fill },
                new MassTab { Dock = DockStyle.Fill },
                new SettingsTab { Dock = DockStyle.Fill }
            };
            ((SettingsTab)_pages[3]).AppearanceChanged += OnAppearanceChanged;

            string[] names = { "公差查询", "螺纹查询", "质量计算", "设置" };
            _tabBtns = new TabButton[4];
            int x = 18;
            for (int i = 0; i < 4; i++)
            {
                var btn = new TabButton(i + 1, names[i])
                {
                    Left = x,
                    Top = 4,
                    Height = 42
                };
                btn.Width = btn.PreferredWidth;
                int idx = i;
                btn.Click += (s, e) => SelectTab(idx);
                _tabBtns[i] = btn;
                _tabBar.Controls.Add(btn);
                x += btn.Width + 4;
            }

            // 内容区（Fill）
            var content = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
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
            Controls.Add(_tabBar);
            Controls.Add(header);

            SelectTab(0);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // 多显示器/窗口所在屏与主屏不同时，按实际所在屏工作区再校正一次
            try
            {
                var wa = Screen.FromControl(this).WorkingArea;
                if (WindowState != FormWindowState.Maximized && (wa.Width < 1280 || wa.Height < 840))
                {
                    MinimumSize = new Size(Math.Min(1120, wa.Width), Math.Min(700, wa.Height));
                    WindowState = FormWindowState.Maximized;
                }
            }
            catch { }
            try { Theme.ApplyWindowCorner(this, AppConfig.Current.EffectiveRadius); } catch { }
            try { Theme.ApplyRadius(this); } catch { }
        }

        private void SelectTab(int idx)
        {
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visible = i == idx;
                _tabBtns[i].Active = i == idx;
                _tabBtns[i].Invalidate();
            }
            _pages[idx].BringToFront();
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

    /// <summary>自定义标签按钮：数字圆点 + 文字，选中浅青底青绿字 + 底部指示条。</summary>
    internal class TabButton : Button
    {
        public int Num { get; }
        public bool Active { get; set; }
        public int PreferredWidth { get; }

        public TabButton(int num, string text)
        {
            Num = num;
            Text = text;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.White;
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
            using (var br = new SolidBrush(Active ? Theme.TealLl : Color.White))
                g.FillRectangle(br, rect);

            int cy = Height / 2;
            int dot = 19;
            int dx = 16;
            var dotRect = new Rectangle(dx, cy - dot / 2, dot, dot);
            using (var db = new SolidBrush(Active ? Theme.Teal : Color.FromArgb(0xD7, 0xDE, 0xE1)))
                g.FillEllipse(db, dotRect);
            using (var nf = Theme.F(9f, FontStyle.Bold))
            using (var nb = new SolidBrush(Color.White))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(Num.ToString(), nf, nb, dotRect, sf);
            }

            Color tc = Active ? Theme.TealDark : Theme.Sub;
            using (var tf = Theme.F(10.5f, Active ? FontStyle.Bold : FontStyle.Regular))
            using (var tb = new SolidBrush(tc))
            {
                var tr = new RectangleF(dx + dot + 8, 0, Width - dx - dot - 12, Height);
                var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString(Text, tf, tb, tr, sf);
            }

            if (Active)
            {
                using (var pen = new Pen(Theme.Teal, 3))
                    g.DrawLine(pen, 0, Height - 2, Width, Height - 2);
            }
        }
    }
}
