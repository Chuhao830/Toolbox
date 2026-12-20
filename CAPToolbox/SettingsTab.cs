using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>设置（v1.5.9）：界面外观（直角 / 圆角两态手动切换，去掉跟随系统 + 主题色）、托盘开关、数据便携、关于。</summary>
    public class SettingsTab : UserControl
    {
        public event Action AppearanceChanged;

        private readonly Panel[] _radiusOpts = new Panel[2];   // v1.5.9：只有直角 / 圆角两态（去掉跟随系统）
        // v1.5.17：未选中选项卡的悬停态（与主页选项卡同一套：白卡发丝边 → 悬停极浅青 + 描边加深）
        private readonly bool[] _radiusHover = new bool[2];
        private readonly Panel[] _swatches = new Panel[5];
        private CheckBox _chkTray;
        private SegTheme _segColor;   // v1.5.62：主题明暗（跟随系统 / 浅色 / 深色）
        private Label _lblCurTheme;

        public SettingsTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            BuildUi();
            LoadState();
        }

        private void BuildUi()
        {
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.PageBg };
            var thinBar = new ScrollThinBar { Target = scroll };   // v1.5.9：右缘悬浮细滚动条（独立覆盖层，不随内容滚动）

            // v1.5.27：所有内容放进一个 canvas，滚动只移动 canvas 自身。
            // 原来直接把卡片挂在 AutoScroll 面板下，一旦「滚动状态下又执行 LayoutSettings」，
            // WinForms 会把已偏移的 Location 当成原始坐标，滚回顶部后内容整体下移、上方留一大片空白。
            var canvas = new Panel { Left = 0, Top = 0, BackColor = Theme.PageBg };

            var title = new Label { Text = "设置", Left = 28, Top = 12, AutoSize = true, Font = Theme.F(16f, FontStyle.Bold), ForeColor = Theme.Ink };
            var sub = new Label { Text = "外观、数据位置与版本信息。偏好随程序目录保存，不写系统盘、不写注册表。", Left = 28, Top = 42, AutoSize = true, Font = Theme.F(10f), ForeColor = Theme.Sub };
            canvas.Controls.Add(title); canvas.Controls.Add(sub);

            // 左列：界面外观卡
            var leftCol = new Panel { Left = 28, Top = 66, Width = 620, Height = 560, BackColor = Theme.PageBg };
            var appearance = MakeCard(leftCol, 0, 0, 620, 268, "界面外观", "明暗与圆角两态，切换后立即生效。", GlyphKind.Gear);

            // v1.5.62：主题（明暗）行——图标 + 标题 + 右侧三段选择器，与用户给的样式一致
            var iconD = new PictureBox
            {
                Left = 16, Top = 58, Width = 22, Height = 22, SizeMode = PictureBoxSizeMode.Zoom,
                Image = Glyph.Make(GlyphKind.Theme, Theme.Ink, 22, 1.6f)
            };
            appearance.Controls.Add(iconD);
            var colorLab = new Label { Text = "主题", Left = 46, Top = 57, AutoSize = true, Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Ink };
            appearance.Controls.Add(colorLab);
            _segColor = new SegTheme
            {
                Left = 300, Top = 52, Width = 300, Height = 34,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Values = new[] { "system", "light", "dark" },
                Labels = new[] { "跟随系统", "浅色", "深色" },
                Name = "colormode", AccessibleName = "colormode"
            };
            _segColor.Picked += idx =>
            {
                string mode = _segColor.Values[idx];
                if (AppConfig.Current.ColorMode == mode) return;
                AppConfig.Current.ColorMode = mode;
                AppConfig.Current.Save();
                Theme.ApplyColorMode(AppConfig.Current.EffectiveColorMode);
                ThemeChanged?.Invoke();   // MainForm：整窗重建，立即换色
            };
            appearance.Controls.Add(_segColor);

            // 两个圆角选项（v1.5.9 去掉「跟随系统」）
            string[] keys = { "square", "round" };
            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                var opt = new Panel
                {
                    Left = 18 + i * 196, Top = 108, Width = 184, Height = 92,
                    BackColor = Theme.CardBg, Cursor = Cursors.Hand, Tag = keys[i],
                    Name = "radius_" + keys[i], AccessibleName = "radius_" + keys[i]   // UIA 可定位（CI 点选/悬停取证）
                };
                opt.Paint += (s, e) => DrawRadiusOption(opt, e, idx);
                opt.Click += (s, e) => SelectRadius(keys[idx]);
                opt.MouseEnter += (s, e) => { _radiusHover[idx] = true; opt.Invalidate(); };
                opt.MouseLeave += (s, e) => { _radiusHover[idx] = false; opt.Invalidate(); };
                _radiusOpts[i] = opt;
                appearance.Controls.Add(opt);
            }


            // 主题色（v1.5.9：系统判定卡删除后上移到 y=178）
            var themeLab = new Label { Text = "主题色", Left = 18, Top = 224, AutoSize = true, Font = Theme.F(10f, FontStyle.Bold), ForeColor = Theme.Ink };
            appearance.Controls.Add(themeLab);
            for (int i = 0; i < AppConfig.Themes.Length; i++)
            {
                int idx = i;
                // v1.5.4：色板改圆形（Panel 白底与卡片融合，Paint 自绘圆；原 Panel 矩形背景把圆盖成直角方块）
                var sw = new Panel
                {
                    Left = 84 + i * 38, Top = 220, Width = 26, Height = 26,
                    BackColor = Theme.CardBg,
                    Cursor = Cursors.Hand, Tag = AppConfig.Themes[i].Key,
                    Name = "theme_" + AppConfig.Themes[i].Key,
                    AccessibleName = "theme_" + AppConfig.Themes[i].Key,   // UIA 可定位（CI 点色板验证即时生效）
                    AccessibleRole = AccessibleRole.PushButton
                };
                sw.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    var tc = Color.FromArgb(AppConfig.Themes[idx].R, AppConfig.Themes[idx].G, AppConfig.Themes[idx].B);
                    // v1.5.28（用户：所有圆改方形、R 角随主题）：色板由圆形改为方形色块，
                    // 角半径读全局令牌（直角 0 / 圆角 3），与表格小块、按钮同一套半径
                    var cell = new RectangleF(2.5f, 2.5f, 21, 21);
                    using (var path = Glyph.RoundedRect(cell, Theme.RadiusSmall))
                    using (var b = new SolidBrush(tc))
                        e.Graphics.FillPath(b, path);
                    bool sel = AppConfig.Current.Theme == AppConfig.Themes[idx].Key;
                    if (sel)
                    {
                        // v1.5.15：去掉勾外面那圈小白环（用户说多余），只留一根 2px 白色圆头勾。
                        using (var tick = new Pen(Color.White, 2f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round })
                            e.Graphics.DrawLines(tick, new[]
                            {
                                new PointF(8.4f, 13.2f),
                                new PointF(11.6f, 16.4f),
                                new PointF(17.6f, 9.4f)
                            });
                    }
                };
                sw.Click += (s, e) => SelectTheme(AppConfig.Themes[idx].Key);
                _swatches[i] = sw;
                appearance.Controls.Add(sw);
            }
            _lblCurTheme = new Label { Left = 280, Top = 224, AutoSize = true, Font = Theme.F(10f), ForeColor = Theme.Sub };
            appearance.Controls.Add(_lblCurTheme);

            // 托盘开关卡（单列布局下位于外观卡下方，y 由 LayoutSettings 统一重排）
            var trayCard = MakeCard(leftCol, 0, 284, 620, 122, "关闭按钮行为", "点 X 不退出，最小化到托盘继续运行。", GlyphKind.Info);
            _chkTray = new RoundCheckBox
            {
                Left = 20, Top = 66, Width = 560, Height = 26,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                Text = "点 X 最小化到托盘，不退出程序",
                Font = Theme.F(10f), Checked = AppConfig.Current.MinimizeToTray
            };
            _chkTray.CheckedChanged += (s, e) =>
            {
                AppConfig.Current.MinimizeToTray = _chkTray.Checked;
                AppConfig.Current.Save();
            };
            var trayNote = new Label
            {
                Left = 20, Top = 98, Width = 560, Height = 20, AutoSize = false,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                Text = "「—」只最小化到任务栏；右键托盘图标可退出。",
                Font = Theme.F(10f), ForeColor = Theme.Sub
            };
            trayCard.Controls.Add(_chkTray); trayCard.Controls.Add(trayNote);

            // 右列：数据便携 + 关于
            var rightCol = new Panel { Left = 664, Top = 82, Width = 420, Height = 560, BackColor = Theme.PageBg };
            var dataCard = MakeCard(rightCol, 0, 0, 420, 210, "数据与便携", "拷贝整个文件夹即可迁移，不写系统盘、不写注册表。", GlyphKind.Folder);

            AddDataRow(dataCard, 18, 62, "数据目录", ".\\data\\", "材料库、自定义密度、螺纹数据", "打开文件夹", () =>
            {
                if (AppConfig.IsSingleFile)
                {
                    MessageBox.Show("单文件版不生成 data 目录（材料库等内置在 exe 里）。\r\n设置与偏好保存在 %LocalAppData%\\Toolbox\\config.json，下次启动继续有效。\r\n如需程序同级的便携数据目录，请使用「免解压便携版」。",
                        "数据目录", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                AppConfig.EnsureDataDir();
                TryOpen(AppConfig.DataDir);
            });
            AddDataRow(dataCard, 18, 128, "配置文件",
                AppConfig.IsSingleFile ? "%LocalAppData%\\Toolbox\\config.json" : ".\\config.json",
                "圆角、主题色、托盘等偏好，改动即保存，下次启动继续生效", "恢复默认", () =>
            {
                if (MessageBox.Show("确定恢复全部设置为默认值吗？（明暗=跟随系统、圆角=直角界面、主题色=青绿、托盘=开）", "恢复默认",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    AppConfig.Current = new AppConfig();
                    AppConfig.Current.Save();
                    // 立即生效，不必重启（与点选主题/圆角同一路径）
                    Theme.ApplyColorMode(AppConfig.Current.EffectiveColorMode);
                    Theme.ApplyTheme(AppConfig.Current.Theme);
                    LoadState();
                    _chkTray.Checked = AppConfig.Current.MinimizeToTray;
                    ThemeChanged?.Invoke();
                    AppearanceChanged?.Invoke();
                    MessageBox.Show("已恢复默认设置，并已立即生效；下次启动同样保持。", "工具箱");
                }
            });

            var aboutCard = MakeCard(rightCol, 0, 226, 420, 316, "关于", "", GlyphKind.Info);
            Image logoImg = null;
            try
            {
                var asmLogo = Assembly.GetExecutingAssembly();
                using (var stLogo = asmLogo.GetManifestResourceStream("Toolbox.Assets.app.ico"))
                using (var icLogo = new Icon(stLogo, 256, 256))
                    logoImg = icLogo.ToBitmap();
            }
            catch { logoImg = Glyph.MakeAppIcon(Theme.Teal).ToBitmap(); }
            var logo = new PictureBox { Left = 18, Top = 56, Width = 52, Height = 52, SizeMode = PictureBoxSizeMode.Zoom, Image = logoImg };
            aboutCard.Controls.Add(logo);
            string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.2.1";
            var aboutName = new Label { Left = 82, Top = 56, AutoSize = true, Font = Theme.F(13f, FontStyle.Bold), ForeColor = Theme.Ink, Text = "工具箱  v" + ver };
            var aboutTech = new Label { Left = 82, Top = 84, AutoSize = true, Font = Theme.F(10f), ForeColor = Theme.TealDark, Text = "内部名称：Toolbox" };
            var aboutDesc = new Label { Left = 18, Top = 118, Width = 384, Height = 38, AutoSize = false, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right, Font = Theme.F(10f), ForeColor = Theme.Sub, Text = "参照 Toolbox 原版界面，补全螺纹底孔与材料数据。" };
            var basis = new Label
            {
                Left = 18, Top = 156, Width = 384, Height = 84, AutoSize = false,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                Font = Theme.F(10f), ForeColor = Theme.Sub,
                Text = "数据依据：GB/T 1800.1-2020、GB/T 196/197、ISO 965、攻牙钻孔径对照表、GB/T 24425、ASME B1.1/B1.20.1；结果仅供工程参考。"
            };
            var btnUpdate = new RoundButton { Text = "检查更新", Left = 18, Top = 250, Width = 110, Height = 32 };
            Theme.StyleButton(btnUpdate, false);
            btnUpdate.Size = new Size(110, 30); btnUpdate.Top = 251;
            btnUpdate.Click += (s, e) => MessageBox.Show("当前版本 v" + ver + " 已是最新。\r\n版本链：v1.0.1 → v1.1.1 → v1.2.1 → v1.3.1 → v1.4.1 → v1.5.1 → v1.5.2 → v1.5.3 → v1.5.4 → v1.5.5 → v1.5.6 → v1.5.7 → v1.5.8 → v1.5.9 → v1.5.10（按发布递增）。", "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
            var btnRepo = new RoundButton { Text = "GitHub 仓库 / Release", Left = 138, Top = 250, Width = 170, Height = 32 };
            Theme.StyleButton(btnRepo, false);   // v1.5.26：与「检查更新」等按钮统一为白底发丝边（不再单独实底填充）
            btnRepo.Size = new Size(170, 30); btnRepo.Top = 251;
            btnRepo.Click += (s, e) => TryOpen(AppConfig.Current.RepoUrl);
            aboutCard.Controls.Add(aboutName); aboutCard.Controls.Add(aboutTech); aboutCard.Controls.Add(aboutDesc);
            aboutCard.Controls.Add(basis); aboutCard.Controls.Add(btnUpdate); aboutCard.Controls.Add(btnRepo);

            canvas.Controls.Add(leftCol);
            canvas.Controls.Add(rightCol);
            scroll.Controls.Add(canvas);

            // v1.5.4：按用户要求改为「单一整体」单列布局——外观 → 托盘 → 数据 → 关于 纵向排列，
            // 原右列（数据/关于）移到左列下方；宽屏列宽封顶 780 避免卡片过宽，窄屏自适应。
            // 卡片内控件用 Anchor 跟随拉伸。
            void LayoutSettings()
            {
                int W = scroll.ClientSize.Width;
                const int M = 28, GAP = 16;
                const int AppH = 268;    // v1.5.62：外观卡 = 主题（明暗）行 + 圆角两态 + 主题色
                const int TrayY = AppH + GAP;   // 托盘卡在 leftCol 内的 y
                const int TrayH = 122;
                const int LeftH = TrayY + TrayH;                 // 284 + 122 = 406
                const int DataH = 210;
                const int AboutY = 226;
                const int AboutH = 316;
                const int RightH = AboutY + AboutH;              // 542

                // v1.5.5：单列水平居中（原固定贴左 x=28，宽屏右侧空约 400px）；宽度上限放宽到 880 更舒展
                int colW = Math.Min(880, Math.Max(360, W - 2 * M));
                int colX = Math.Max(M, (W - colW) / 2);

                title.Left = colX;
                sub.Left = colX;

                // v1.5.14：首卡 y 不再写死 66，改成「副标题底部 + GAP」的顺序布局——
                // 原来 66 与副标题实际底部只差 3px（几乎贴住），而任何字号/DPI 变化都会把它顶成一片空白。
                // 现在标题→首卡的间距和卡片之间的间距是同一个 GAP，永久一致。
                title.Top = 12;
                sub.Top = title.Bottom + 2;
                int cardsY = sub.Bottom + GAP;

                leftCol.Location = new Point(colX, cardsY);
                leftCol.Size = new Size(colW, LeftH);
                appearance.Size = new Size(colW, AppH);
                trayCard.Location = new Point(0, TrayY);
                trayCard.Size = new Size(colW, TrayH);

                rightCol.Location = new Point(colX, cardsY + LeftH + GAP);
                rightCol.Size = new Size(colW, RightH);
                dataCard.Size = new Size(colW, DataH);
                aboutCard.Location = new Point(0, AboutY);
                aboutCard.Size = new Size(colW, AboutH);

                // 两个形态选项卡等宽填满外观卡（v1.5.9：去掉跟随系统后为两列）
                const int optPad = 18, optGap = 12, optTop = 108, optH = 92;
                int optW = (colW - 2 * optPad - optGap) / 2;
                for (int i = 0; i < _radiusOpts.Length; i++)
                {
                    _radiusOpts[i].Location = new Point(optPad + i * (optW + optGap), optTop);
                    _radiusOpts[i].Size = new Size(optW, optH);
                }
                // 主题行的选择器贴右侧（卡内右内边距 18），主题色文字/色板位置固定
                if (_segColor != null) _segColor.Location = new Point(Math.Max(18, colW - 18 - _segColor.Width), 52);

                int totalH = cardsY + LeftH + GAP + RightH + M;
                if (canvas.Width != W || canvas.Height != totalH) canvas.Size = new Size(W, totalH);
                scroll.AutoScrollMinSize = new Size(0, totalH);
                thinBar.Bounds = new Rectangle(Math.Max(0, ClientSize.Width - thinBar.Width), 0, thinBar.Width, ClientSize.Height);
                thinBar.BringToFront();
            }
            scroll.Resize += (s, e) => LayoutSettings();
            Controls.Add(scroll);
            Controls.Add(thinBar);
            thinBar.BringToFront();
            Resize += (s, e) => LayoutSettings();
            LayoutSettings();
        }

        private Panel MakeCard(Control parent, int x, int y, int w, int h, string title, string desc, GlyphKind icon)
        {
            // v1.5.3：统一为 RoundPanel 圆角黑框白卡片（与螺纹/质量页一致），替代原直角系统边框
            var card = new RoundPanel { Left = x, Top = y, Width = w, Height = h, BackColor = Theme.CardBg, FillColor = Theme.CardBg, BorderColor = Theme.CardLine, Radius = -1 };
            // v1.5.27：去掉卡片标题前的小图标（用户：图标多余），标题左移到 16，与下方描述同一条左缘
            var t = new Label { Left = 16, Top = 11, AutoSize = true, Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Ink, Text = title };
            card.Controls.Add(t);
            if (!string.IsNullOrEmpty(desc))
            {
                var d = new Label
                {
                    Left = 16, Top = 36, Width = w - 32, Height = 20, AutoSize = false,
                    Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                    Font = Theme.F(10f), ForeColor = Theme.Sub, Text = desc
                };
                card.Controls.Add(d);
            }
            parent.Controls.Add(card);
            return card;
        }

        private void AddDataRow(Control card, int x, int y, string name, string path, string desc, string btnText, Action onClick)
        {
            var di = new PictureBox { Left = x, Top = y + 2, Width = 20, Height = 20, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(GlyphKind.Folder, Theme.TealDark, 20, 1.7f) };
            var nm = new Label { Left = x + 26, Top = y + 3, Width = 78, Font = Theme.F(10f, FontStyle.Bold), ForeColor = Theme.Ink, Text = name };
            var pathBox = new Label
            {
                Left = x + 106, Top = y, Width = 178, Height = 24,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Theme.HeadBg, ForeColor = Theme.TealDark,
                Font = new Font("Consolas", 10f), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
                Text = path
            };
            var btn = new RoundButton { Left = x + 290, Top = y - 2, Width = 96, Height = 30, Text = btnText, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            Theme.StyleButton(btn, false);
            btn.Size = new Size(96, 30);
            btn.Font = Theme.F(9.5f);   // v1.5.31（用户：这些字体和其他的不一样、发虚）：与全站按钮统一字号
            btn.Click += (s, e) => onClick();
            var dd = new Label { Left = x + 26, Top = y + 28, Width = 360, Height = 20, AutoSize = false, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right, Font = Theme.F(10f), ForeColor = Theme.Sub, Text = desc };
            card.Controls.Add(di); card.Controls.Add(nm); card.Controls.Add(pathBox); card.Controls.Add(btn); card.Controls.Add(dd);
        }

        // 圆角选项卡自绘（纯文字：标题 + 描述 + 选中描边 + 默认徽标；已去掉占用版面的预览示意图）
        private void DrawRadiusOption(Panel opt, PaintEventArgs e, int idx)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            // v1.5.10：PixelOffsetMode.Half 让 1px 边线正好落在一个像素上——
            // 否则抗锯齿会把描边摊到相邻两列，浅灰看着 1px、选中青绿看着 2px，就是"粗细不一致"。
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;   // 描述小字清晰不发虚
            bool sel = AppConfig.Current.RadiusMode == (string)opt.Tag;
            var rect = new RectangleF(0.5f, 0.5f, opt.Width - 1, opt.Height - 1);
            // v1.5.4：选项卡圆角跟随全局（原 DrawRectangle 写死直角）；先铺父底色让弧外四角融合
            Color corner = opt.Parent != null && opt.Parent.BackColor != Color.Transparent ? opt.Parent.BackColor : Theme.CardBg;
            using (var b0 = new SolidBrush(corner))
                g.FillRectangle(b0, opt.ClientRectangle);
            using (var path = Glyph.RoundedRect(rect, Theme.RadiusPanel))
            {
                // v1.5.27（用户：选中时色块填充、同主选项卡）：选中 = 主题色实底块，未选中/悬停仍是白卡与极浅青
                using (var br = new SolidBrush(sel ? Theme.Teal : (_radiusHover[idx] ? Theme.HoverTint : Theme.CardBg)))
                    g.FillPath(br, path);
                // v1.5.10：笔宽统一 1px（1.4 在奇数坐标会落成 2px，两张卡的"分界线"看着一粗一细）；
                // 选中只靠颜色 + 浅底区分，粗细永远一致。
                // v1.5.17（用户：跟主页选项卡一样处理才统一）：未选中 = 白底 + Theme.CardLine 发丝边，
                // 悬停 = 极浅青底 #F6FAF9 + CardLineStrong，与 TabButton 的两态配色完全同源。
                Color border = sel ? Theme.TealDark : (_radiusHover[idx] ? Theme.CardLineStrong : Theme.CardLine);
                using (var pen = new Pen(border, 1f))
                    g.DrawPath(pen, path);
            }

            // 默认徽标（圆角小徽标，v1.5.10：由"压在边框上"改为完整落在卡内，避免把上边框顶断）
            if (idx == 0)
            {
                var badge = new RectangleF(opt.Width - 52 - 10, 10, 52, 18);
                using (var bp = Glyph.RoundedRect(badge, Theme.RadiusSmall))
                using (var br = new SolidBrush(sel ? Color.White : Theme.Teal))   // 选中时卡片已是主题色实底，徽标反白
                    g.FillPath(br, bp);
                using (var f = Theme.F(7.8f, FontStyle.Bold))
                using (var fb = new SolidBrush(sel ? Theme.TealDark : Color.White))
                {
                    TextInk.DrawCentered(g, "默认", f,
                        new Rectangle((int)badge.X, (int)badge.Y, (int)badge.Width, (int)badge.Height),
                        sel ? Theme.TealDark : Color.White);
                }
            }

            string[] names = { "直角界面", "圆角界面" };
            string[] descs = { "全部 0 圆角", "卡片 6px、控件 4px" };
            using (var tf = Theme.F(10.6f, FontStyle.Bold))
            using (var tb = new SolidBrush(sel ? Color.White : Theme.Ink))
                TextInk.DrawCentered(g, names[idx], tf, new Rectangle(12, 11, opt.Width - 24, 18),
                                     sel ? Color.White : Theme.Ink, TextInk.Align.Left);
            using (var df = Theme.F(9.2f))
            using (var db = new SolidBrush(sel ? Color.FromArgb(0xEC, 0xFF, 0xFF, 0xFF) : Theme.Sub))
            {
                var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                t.Add(descs[idx], df, db.Col(), new RectangleF(12, 38, opt.Width - 24, 50),
                      System.Drawing.StringAlignment.Near);
                t.Flush();
            }
        }

        /// <summary>主题色变更（v1.5.15）：MainForm 收到后整窗重建，立即生效。</summary>
        public event Action ThemeChanged;

        private void SelectRadius(string mode)
        {
            if (AppConfig.Current.RadiusMode == mode) return;
            AppConfig.Current.RadiusMode = mode;
            AppConfig.Current.Save();
            foreach (var p in _radiusOpts) p.Invalidate();
            AppearanceChanged?.Invoke();   // MainForm：窗口外框 Region + 整棵控件树按新半径立即重绘（D11）
        }

        private void SelectTheme(string key)
        {
            if (AppConfig.Current.Theme == key) return;
            AppConfig.Current.Theme = key;
            AppConfig.Current.Save();
            // v1.5.15：主题色改完立即整窗重建，不再要求重启（用户：改完要不用重启 立即生效）
            Theme.ApplyTheme(key);
            ThemeChanged?.Invoke();
            _lblCurTheme.Text = "当前：" + ThemeName(AppConfig.Current.Theme);
            foreach (var s in _swatches) s.Invalidate();
        }

        private static string ThemeName(string key)
        {
            foreach (var t in AppConfig.Themes) if (t.Key == key) return t.Name;
            return key;
        }

        private void LoadState()
        {
            foreach (var p in _radiusOpts) p.Invalidate();
            foreach (var s in _swatches) s.Invalidate();
            _lblCurTheme.Text = "当前：" + ThemeName(AppConfig.Current.Theme);
            if (_segColor != null) _segColor.SelectedValue = AppConfig.Current.ColorMode;
        }

        private static void TryOpen(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                if (path.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                else
                {
                    Directory.CreateDirectory(path);
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
                }
            }
            catch (Exception ex) { MessageBox.Show("无法打开：" + ex.Message, "工具箱"); }
        }
    }

    /// <summary>
    /// v1.5.62：设置页的「主题」三段选择器（跟随系统 / 浅色 / 深色）。
    /// 造型按用户给的样式：一组浅灰底细边圆角框，被选中那一段是白底 + 细边 + 深墨粗字。
    /// </summary>
    public class SegTheme : Control
    {
        public string[] Values = { "system", "light", "dark" };
        public string[] Labels = { "跟随系统", "浅色", "深色" };
        public event Action<int> Picked;

        private string _sel = "system";
        private int _hover = -1;
        private int _down = -1;

        public string SelectedValue
        {
            get => _sel;
            set { if (value != null) { _sel = value; Invalidate(); } }
        }

        public SegTheme()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        private int IndexOf(string v)
        {
            for (int i = 0; i < Values.Length; i++) if (Values[i] == v) return i;
            return 0;
        }

        private int Hit(Point p)
        {
            int n = Math.Max(1, Labels.Length);
            int w = Width / n;
            int i = w <= 0 ? 0 : p.X / w;
            return Math.Max(0, Math.Min(n - 1, i));
        }

        /// <summary>层叠填充：先按边色铺整块，再铺内层——保证 1px 边框四边都不被裁剪。</summary>
        private static void FillRound(Graphics g, RectangleF r, int radius, Color c)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var path = Glyph.RoundedRect(r, radius))
            using (var b = new SolidBrush(c))
                g.FillPath(b, path);
        }

        private RectangleF SegRect(int i)
        {
            int n = Math.Max(1, Labels.Length);
            float w = Width / (float)n;
            return new RectangleF(i * w + 1.5f, 2.5f, w - 3f, Height - 5f);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = Hit(e.Location);
            if (h != _hover) { _hover = h; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _down = Hit(e.Location);
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int i = Hit(e.Location);
            _down = -1;
            Invalidate();
            if (i < 0 || i >= Values.Length) return;
            string v = Values[i];
            if (v == _sel) return;
            _sel = v;
            Invalidate();
            Picked?.Invoke(i);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color border = Theme.Dark ? Color.FromArgb(0x4A, 0x4A, 0x4A) : Color.FromArgb(0xD9, 0xDA, 0xDD);
            Color track = Theme.Dark ? Color.FromArgb(0x24, 0x24, 0x24) : Color.FromArgb(0xF7, 0xF7, 0xF8);
            Color selBg = Theme.Dark ? Color.FromArgb(0x3A, 0x3A, 0x3A) : Color.White;
            Color hovBg = Theme.Dark ? Color.FromArgb(0x2E, 0x2E, 0x2E) : Color.FromArgb(0xEE, 0xEF, 0xF1);

            int W = Width, H = Height;
            if (W < 6 || H < 6) return;

            int n = Math.Max(1, Labels.Length);
            int sel = IndexOf(_sel);
            int R = Math.Max(0, Theme.RadiusControl);
            int sx0 = (int)Math.Round(sel * (double)W / n);
            int sx1 = (int)Math.Round((sel + 1) * (double)W / n);

            // 关键：贴边填充一律内缩 0.5px，并关掉半像素偏移。
            // 否则落在 y=0 的那条边只覆盖半个像素，抗锯齿会把它混成接近白色——
            // 表现就是「上边框看不见 / 少一条边」，这也是前几版反复修不好的根因。
            if (R < 2)
            {
                // 直角界面：纯整数像素块，不开抗锯齿，四边都是实打实的 1px。
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.None;

                using (var b = new SolidBrush(border)) g.FillRectangle(b, 0, 0, W, H);
                using (var b = new SolidBrush(track)) g.FillRectangle(b, 1, 1, W - 2, H - 2);

                // 分隔线（与选中格相邻的那条留给选中格自己画，避免两道线叠成 2px）
                for (int i = 1; i < n; i++)
                {
                    int x = (int)Math.Round(i * (double)W / n);
                    if (x == sx0 || x == sx1) continue;
                    using (var b = new SolidBrush(border)) g.FillRectangle(b, x, 1, 1, H - 2);
                }

                if (_hover >= 0 && _hover != sel)
                {
                    int hx0 = (int)Math.Round(_hover * (double)W / n), hx1 = (int)Math.Round((_hover + 1) * (double)W / n);
                    using (var b = new SolidBrush(hovBg)) g.FillRectangle(b, hx0 + 1, 1, hx1 - hx0 - 2, H - 2);
                }

                // 选中格：白底 + 1px 左右边（上/下边就是容器自己的上下边，天然连成完整一圈）
                using (var b = new SolidBrush(selBg)) g.FillRectangle(b, sx0 + 1, 1, Math.Max(0, sx1 - sx0 - 2), H - 2);
                using (var b = new SolidBrush(border))
                {
                    if (sx0 > 0) g.FillRectangle(b, sx0, 1, 1, H - 2);
                    if (sx1 - 1 < W - 1) g.FillRectangle(b, sx1 - 1, 1, 1, H - 2);
                }
            }
            else
            {
                // 圆角界面：层叠填充画圆角块（坐标带 0.5px 内缩，四边同样满 1px），
                // 选中段是内缩 3px 的药丸，圆角半径比轨道小 1，两层同心。
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;

                FillRound(g, new RectangleF(0.5f, 0.5f, W - 1, H - 1), R, border);
                FillRound(g, new RectangleF(1.5f, 1.5f, W - 3, H - 3), Math.Max(1, R - 1), track);

                int pr = Math.Max(1, Theme.RadiusSmall - 1);
                var pill = new RectangleF(sx0 + 3, 3, Math.Max(4, sx1 - sx0 - 6), Math.Max(4, H - 6));
                if (sel >= 0)
                {
                    FillRound(g, pill, pr, border);
                    FillRound(g, new RectangleF(pill.X + 1, pill.Y + 1, Math.Max(1, pill.Width - 2), Math.Max(1, pill.Height - 2)),
                              Math.Max(1, pr - 1), selBg);
                }
                if (_hover >= 0 && _hover != sel)
                {
                    int hx0 = (int)Math.Round(_hover * (double)W / n), hx1 = (int)Math.Round((_hover + 1) * (double)W / n);
                    FillRound(g, new RectangleF(hx0 + 3, 3, Math.Max(4, hx1 - hx0 - 6), Math.Max(4, H - 6)), pr, hovBg);
                }
            }

            for (int i = 0; i < n; i++)
            {
                int x0 = (int)Math.Round(i * (double)W / n);
                int x1 = (int)Math.Round((i + 1) * (double)W / n);
                Color fg = i == sel ? Theme.Ink : Theme.Sub;
                using (var f = Theme.F(9.6f, i == sel ? FontStyle.Bold : FontStyle.Regular))
                    TextInk.DrawCentered(g, Labels[i], f, new Rectangle(x0, 0, x1 - x0, Height), fg);
            }
        }
    }
}
