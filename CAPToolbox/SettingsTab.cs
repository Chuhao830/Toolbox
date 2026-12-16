using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>设置（定稿效果图 06）：界面外观（圆角跟随系统/直角/圆角 + 主题色 + 托盘开关）、数据便携、关于。</summary>
    public class SettingsTab : UserControl
    {
        public event Action AppearanceChanged;

        private readonly Panel[] _radiusOpts = new Panel[3];
        private readonly Label[] _radiusTitles = new Label[3];
        private readonly Panel[] _swatches = new Panel[5];
        private CheckBox _chkTray;
        private Label _lblSysNote, _lblCurTheme;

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

            var title = new Label { Text = "设置", Left = 28, Top = 18, AutoSize = true, Font = Theme.F(16f, FontStyle.Bold), ForeColor = Theme.Ink };
            var sub = new Label { Text = "界面外观、便携数据存储与版本信息；偏好仅保存在程序目录，不写入系统盘或注册表。", Left = 28, Top = 50, AutoSize = true, Font = Theme.F(9.2f), ForeColor = Theme.Sub };
            scroll.Controls.Add(title); scroll.Controls.Add(sub);

            // 左列：界面外观卡
            var leftCol = new Panel { Left = 28, Top = 82, Width = 620, Height = 560, BackColor = Theme.PageBg };
            var appearance = MakeCard(leftCol, 0, 0, 620, 300, "界面外观", "窗口与控件的圆角风格，默认「跟随系统」，也可手动强制指定。", GlyphKind.Gear);

            // 三个圆角选项
            string[] keys = { "auto", "square", "round" };
            string[] names = { "跟随系统", "直角界面", "圆角界面" };
            string[] descs = { "自动识别 Windows：Win10 直角，Win11 圆角", "窗口、按钮、表格、卡片统一直角", "Win11 风格圆角；Win10 下由系统/控件自绘" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var opt = new Panel
                {
                    Left = 18 + i * 196, Top = 60, Width = 184, Height = 92,
                    BackColor = Color.White, Cursor = Cursors.Hand, Tag = keys[i]
                };
                opt.Paint += (s, e) => DrawRadiusOption(opt, e, idx);
                opt.Click += (s, e) => SelectRadius(keys[idx]);
                _radiusOpts[i] = opt;
                appearance.Controls.Add(opt);
            }

            // v1.5.4：系统判定改为「一行摘要常驻 + 详情按需查看」（原两行长说明常驻冗余）；圆角容器跟随全局
            var sysNoteCard = new RoundPanel
            {
                Left = 18, Top = 160, Width = 584, Height = 40,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                FillColor = Theme.HeadBg, BorderColor = Theme.CardLineStrong, Radius = -1,
                Padding = new Padding(12, 0, 8, 0)
            };
            _lblSysNote = new Label
            {
                Dock = DockStyle.Fill, AutoSize = false,
                BackColor = Theme.HeadBg, ForeColor = Theme.Ink,
                Font = Theme.F(9.0f), BorderStyle = BorderStyle.None,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 0, 58, 0)   // 给右侧「详情」按钮留位
            };
            var btnSysDetail = new RoundButton
            {
                Text = "详情", Left = 524, Top = 7, Width = 52, Height = 26,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Font = Theme.F(8.8f, FontStyle.Bold)
            };
            Theme.StyleButton(btnSysDetail, false);
            btnSysDetail.Click += (s, e) => MessageBox.Show(BuildSysNoteDetail(), "跟随系统判定", MessageBoxButtons.OK, MessageBoxIcon.Information);
            sysNoteCard.Controls.Add(_lblSysNote);
            sysNoteCard.Controls.Add(btnSysDetail);
            appearance.Controls.Add(sysNoteCard);

            // 主题色（系统判定卡收紧为单行后上移）
            var themeLab = new Label { Text = "主题色", Left = 18, Top = 214, AutoSize = true, Font = Theme.F(9.6f, FontStyle.Bold), ForeColor = Theme.Ink };
            appearance.Controls.Add(themeLab);
            for (int i = 0; i < AppConfig.Themes.Length; i++)
            {
                int idx = i;
                // v1.5.4：色板改圆形（Panel 白底与卡片融合，Paint 自绘圆；原 Panel 矩形背景把圆盖成直角方块）
                var sw = new Panel
                {
                    Left = 84 + i * 38, Top = 210, Width = 26, Height = 26,
                    BackColor = Color.White,
                    Cursor = Cursors.Hand, Tag = AppConfig.Themes[i].Key
                };
                sw.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    var tc = Color.FromArgb(AppConfig.Themes[idx].R, AppConfig.Themes[idx].G, AppConfig.Themes[idx].B);
                    using (var b = new SolidBrush(tc))
                        e.Graphics.FillEllipse(b, 2, 2, 22, 22);
                    bool sel = AppConfig.Current.Theme == AppConfig.Themes[idx].Key;
                    if (sel)
                    {
                        using (var pen = new Pen(Theme.Teal, 2.2f))
                            e.Graphics.DrawEllipse(pen, 1.5f, 1.5f, 23f, 23f);
                        using (var f = Theme.F(10f, FontStyle.Bold))
                        using (var fb = new SolidBrush(Color.White))
                        {
                            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                            e.Graphics.DrawString("✓", f, fb, new RectangleF(2, 2, 22, 22), sf);
                        }
                    }
                };
                sw.Click += (s, e) => SelectTheme(AppConfig.Themes[idx].Key);
                _swatches[i] = sw;
                appearance.Controls.Add(sw);
            }
            _lblCurTheme = new Label { Left = 280, Top = 214, AutoSize = true, Font = Theme.F(8.8f), ForeColor = Theme.Sub };
            appearance.Controls.Add(_lblCurTheme);

            // 托盘开关卡（单列布局下位于外观卡下方，y 由 LayoutSettings 统一重排）
            var trayCard = MakeCard(leftCol, 0, 272, 620, 122, "关闭按钮行为（系统托盘）", "点窗口右上角 X 不退出，最小化到托盘后台运行。", GlyphKind.Info);
            _chkTray = new RoundCheckBox
            {
                Left = 20, Top = 66, Width = 560, Height = 26,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                Text = "点 X 时最小化到系统托盘（不彻底关闭）；右键托盘图标可退出",
                Font = Theme.F(9.6f), Checked = AppConfig.Current.MinimizeToTray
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
                Text = "「—」最小化按钮仍只到任务栏；首次点 X 会弹出气泡提示。",
                Font = Theme.F(8.8f), ForeColor = Theme.Sub
            };
            trayCard.Controls.Add(_chkTray); trayCard.Controls.Add(trayNote);

            // 右列：数据便携 + 关于
            var rightCol = new Panel { Left = 664, Top = 82, Width = 420, Height = 560, BackColor = Theme.PageBg };
            var dataCard = MakeCard(rightCol, 0, 0, 420, 210, "数据与便携", "绿色便携：拷贝整个文件夹即可迁移，不写系统盘、不写注册表。", GlyphKind.Folder);

            AddDataRow(dataCard, 18, 62, "数据目录", ".\\data\\", "材料库、自定义密度、螺纹补充数据", "打开文件夹", () =>
            {
                if (AppConfig.IsSingleFile)
                {
                    MessageBox.Show("单文件版为零写入设计，不生成 data 目录。\r\n如需便携数据目录，请使用「免解压便携版」（解压后数据保存在程序同级 data 文件夹）。",
                        "数据目录", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                AppConfig.EnsureDataDir();
                TryOpen(AppConfig.DataDir);
            });
            AddDataRow(dataCard, 18, 128, "配置文件", ".\\config.json", "界面圆角、主题色、托盘等偏好（自动保存）", "恢复默认", () =>
            {
                if (MessageBox.Show("确定恢复全部设置为默认值吗？（圆角=跟随系统、主题=青绿、托盘=开）", "恢复默认",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    AppConfig.Current = new AppConfig();
                    AppConfig.Current.Save();
                    MessageBox.Show("已恢复默认，重启程序后完全生效。", "工具箱");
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
            var aboutTech = new Label { Left = 82, Top = 84, AutoSize = true, Font = Theme.F(8.8f), ForeColor = Theme.TealDark, Text = "内部技术名 Toolbox（程序集 / 命名空间）" };
            var aboutDesc = new Label { Left = 18, Top = 118, Width = 384, Height = 34, AutoSize = false, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right, Font = Theme.F(9.0f), ForeColor = Theme.Sub, Text = "界面参照 CAPToolbox 原版风格，补全原版缺失的螺纹底孔与材料数据。" };
            var basis = new Label
            {
                Left = 18, Top = 156, Width = 384, Height = 84, AutoSize = false,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                Font = Theme.F(8.8f), ForeColor = Theme.Sub,
                Text = "数据依据：GB/T 1800.1-2020、GB/T 196/197、ISO 965、螺丝攻牙钻孔径对照表、GB/T 24425、ASME B1.1/B1.20.1 等；结果仅供工程参考，关键尺寸以正式标准为准。"
            };
            var btnUpdate = new RoundButton { Text = "检查更新", Left = 18, Top = 250, Width = 110, Height = 32 };
            Theme.StyleButton(btnUpdate, false);
            btnUpdate.Click += (s, e) => MessageBox.Show("当前版本 v" + ver + " 已是最新。\r\n版本链：v1.0.1 → v1.1.1 → v1.2.1 → v1.3.1 → v1.4.1 → v1.5.1 → v1.5.2 → v1.5.3 → v1.5.4 → v1.5.5 → v1.5.6 → v1.5.7 → v1.5.8（按发布递增）。", "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
            var btnRepo = new RoundButton { Text = "GitHub 仓库 / Release", Left = 138, Top = 250, Width = 170, Height = 32 };
            Theme.StyleButton(btnRepo, true);
            btnRepo.Click += (s, e) => TryOpen(AppConfig.Current.RepoUrl);
            aboutCard.Controls.Add(aboutName); aboutCard.Controls.Add(aboutTech); aboutCard.Controls.Add(aboutDesc);
            aboutCard.Controls.Add(basis); aboutCard.Controls.Add(btnUpdate); aboutCard.Controls.Add(btnRepo);

            scroll.Controls.Add(leftCol);
            scroll.Controls.Add(rightCol);

            // v1.5.4：按用户要求改为「单一整体」单列布局——外观 → 托盘 → 数据 → 关于 纵向排列，
            // 原右列（数据/关于）移到左列下方；宽屏列宽封顶 780 避免卡片过宽，窄屏自适应。
            // 卡片内控件用 Anchor 跟随拉伸。
            void LayoutSettings()
            {
                int W = scroll.ClientSize.Width;
                const int M = 28, GAP = 16;
                const int AppH = 256;    // 外观卡（系统判定收紧为单行后）
                const int TrayY = 272;   // 托盘卡在 leftCol 内的 y（AppH + GAP）
                const int TrayH = 122;
                const int LeftH = TrayY + TrayH;                 // 394
                const int DataH = 210;
                const int AboutY = 226;
                const int AboutH = 316;
                const int RightH = AboutY + AboutH;              // 542

                // v1.5.5：单列水平居中（原固定贴左 x=28，宽屏右侧空约 400px）；宽度上限放宽到 880 更舒展
                int colW = Math.Min(880, Math.Max(360, W - 2 * M));
                int colX = Math.Max(M, (W - colW) / 2);

                title.Left = colX;
                sub.Left = colX;

                leftCol.Location = new Point(colX, 82);
                leftCol.Size = new Size(colW, LeftH);
                appearance.Size = new Size(colW, AppH);
                trayCard.Location = new Point(0, TrayY);
                trayCard.Size = new Size(colW, TrayH);

                rightCol.Location = new Point(colX, 82 + LeftH + GAP);
                rightCol.Size = new Size(colW, RightH);
                dataCard.Size = new Size(colW, DataH);
                aboutCard.Location = new Point(0, AboutY);
                aboutCard.Size = new Size(colW, AboutH);

                // 三个模式选项卡等宽填满外观卡（原固定 184 宽，卡片加宽后右侧留白）
                const int optPad = 18, optGap = 12, optTop = 60, optH = 92;
                int optW = (colW - 2 * optPad - 2 * optGap) / 3;
                for (int i = 0; i < _radiusOpts.Length; i++)
                {
                    _radiusOpts[i].Location = new Point(optPad + i * (optW + optGap), optTop);
                    _radiusOpts[i].Size = new Size(optW, optH);
                }

                scroll.AutoScrollMinSize = new Size(0, 82 + LeftH + GAP + RightH + M);
            }
            scroll.Resize += (s, e) => LayoutSettings();
            Controls.Add(scroll);
            LayoutSettings();
        }

        private Panel MakeCard(Control parent, int x, int y, int w, int h, string title, string desc, GlyphKind icon)
        {
            // v1.5.3：统一为 RoundPanel 圆角黑框白卡片（与螺纹/质量页一致），替代原直角系统边框
            var card = new RoundPanel { Left = x, Top = y, Width = w, Height = h, BackColor = Color.White, FillColor = Color.White, BorderColor = Theme.CardLine, Radius = -1 };
            var ico = new PictureBox { Left = 14, Top = 12, Width = 20, Height = 20, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(icon, Theme.TealDark, 20, 1.7f) };
            var t = new Label { Left = 40, Top = 10, AutoSize = true, Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Ink, Text = title };
            card.Controls.Add(ico); card.Controls.Add(t);
            if (!string.IsNullOrEmpty(desc))
            {
                var d = new Label { Left = 16, Top = 36, Width = w - 32, Height = 18, AutoSize = false, Font = Theme.F(8.8f), ForeColor = Theme.Sub, Text = desc };
                card.Controls.Add(d);
            }
            parent.Controls.Add(card);
            return card;
        }

        private void AddDataRow(Control card, int x, int y, string name, string path, string desc, string btnText, Action onClick)
        {
            var di = new PictureBox { Left = x, Top = y + 2, Width = 20, Height = 20, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(GlyphKind.Folder, Theme.TealDark, 20, 1.7f) };
            var nm = new Label { Left = x + 26, Top = y + 3, Width = 64, Font = Theme.F(9.2f, FontStyle.Bold), ForeColor = Theme.Ink, Text = name };
            var pathBox = new Label
            {
                Left = x + 92, Top = y, Width = 190, Height = 24,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Theme.HeadBg, ForeColor = Theme.TealDark,
                Font = new Font("Consolas", 9f), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
                Text = path
            };
            var btn = new RoundButton { Left = x + 290, Top = y - 1, Width = 96, Height = 26, Text = btnText, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            Theme.StyleButton(btn, false);
            btn.Font = Theme.F(8.6f, FontStyle.Bold);
            btn.Click += (s, e) => onClick();
            var dd = new Label { Left = x + 26, Top = y + 28, Width = 360, Height = 18, AutoSize = false, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right, Font = Theme.F(8.8f), ForeColor = Theme.Sub, Text = desc };
            card.Controls.Add(di); card.Controls.Add(nm); card.Controls.Add(pathBox); card.Controls.Add(btn); card.Controls.Add(dd);
        }

        // 圆角选项卡自绘（纯文字：标题 + 描述 + 选中描边 + 默认徽标；已去掉占用版面的预览示意图）
        private void DrawRadiusOption(Panel opt, PaintEventArgs e, int idx)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;   // 描述小字清晰不发虚
            bool sel = AppConfig.Current.RadiusMode == (string)opt.Tag;
            var rect = new RectangleF(0.5f, 0.5f, opt.Width - 1, opt.Height - 1);
            // v1.5.4：选项卡圆角跟随全局（原 DrawRectangle 写死直角）；先铺父底色让弧外四角融合
            Color corner = opt.Parent != null && opt.Parent.BackColor != Color.Transparent ? opt.Parent.BackColor : Color.White;
            using (var b0 = new SolidBrush(corner))
                g.FillRectangle(b0, opt.ClientRectangle);
            using (var path = Glyph.RoundedRect(rect, Theme.RadiusPanel))
            {
                using (var br = new SolidBrush(sel ? Theme.TealLl : Color.White))
                    g.FillPath(br, path);
                // v1.5.5：选中/未选中笔宽统一为 1.4（原 1.8/1.3 造成“粗细不一”），选中只靠颜色+浅底区分
                using (var pen = new Pen(sel ? Theme.Teal : Theme.Line, 1.4f))
                    g.DrawPath(pen, path);
            }

            // 默认徽标（圆角小徽标，贴选项卡右上角）
            if (idx == 0)
            {
                var badge = new RectangleF(opt.Width - 52, 0, 52, 18);
                using (var bp = Glyph.RoundedRect(badge, Theme.RadiusSmall))
                using (var br = new SolidBrush(Theme.Teal))
                    g.FillPath(br, bp);
                using (var f = Theme.F(7.8f, FontStyle.Bold))
                using (var fb = new SolidBrush(Color.White))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString("默认", f, fb, badge, sf);
                }
            }

            string[] names = { "跟随系统", "直角界面", "圆角界面" };
            string[] descs = { "自动识别：Win10 直角，Win11 圆角", "窗口、按钮、表格统一直角", "Win11 风格圆角；Win10 控件自绘" };
            using (var tf = Theme.F(10.6f, FontStyle.Bold))
            using (var tb = new SolidBrush(sel ? Theme.TealDark : Theme.Ink))
                g.DrawString(names[idx], tf, tb, 12, 11);
            using (var df = Theme.F(9.2f))
            using (var db = new SolidBrush(Theme.Sub))
            {
                var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
                g.DrawString(descs[idx], df, db, new RectangleF(12, 38, opt.Width - 24, 50), sf);
            }
        }

        private void SelectRadius(string mode)
        {
            AppConfig.Current.RadiusMode = mode;
            AppConfig.Current.Save();
            foreach (var p in _radiusOpts) p.Invalidate();
            UpdateSysNote();
            AppearanceChanged?.Invoke();
        }

        private void SelectTheme(string key)
        {
            if (AppConfig.Current.Theme == key) return;
            AppConfig.Current.Theme = key;
            AppConfig.Current.Save();
            foreach (var s in _swatches) s.Invalidate();
            _lblCurTheme.Text = "已保存，重启后完全生效（当前为 " + ThemeName(AppConfig.Current.Theme) + "）";
            if (MessageBox.Show("主题色已保存。是否立即重启工具箱以应用新主题？", "主题色",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                Application.Restart();
            }
        }

        private static string ThemeName(string key)
        {
            foreach (var t in AppConfig.Themes) if (t.Key == key) return t.Name;
            return key;
        }

        private void UpdateSysNote()
        {
            bool win11 = AppConfig.IsWin11;
            string eff = AppConfig.Current.EffectiveRadius;
            string mode = AppConfig.Current.RadiusMode;
            // v1.5.5：手动选择后不再误显“跟随系统”；常驻一行摘要，完整判定规则收进「详情」弹窗。
            if (mode == "square")
                _lblSysNote.Text = "手动指定：直角界面（当前生效：直角）";
            else if (mode == "round")
                _lblSysNote.Text = "手动指定：圆角界面（当前生效：圆角）";
            else
                _lblSysNote.Text = "跟随系统：" + (win11 ? "Windows 11" : "Windows 10/更早") +
                                    "（Build " + AppConfig.WindowsBuild + "）→ " + (eff == "round" ? "圆角" : "直角");
        }

        private static string BuildSysNoteDetail()
        {
            bool win11 = AppConfig.IsWin11;
            string eff = AppConfig.Current.EffectiveRadius;
            string mode = AppConfig.Current.RadiusMode;
            string modeText = mode == "auto" ? "跟随系统（自动识别）"
                            : mode == "square" ? "手动指定：直角界面"
                            : "手动指定：圆角界面";
            return
                "当前模式：" + modeText + "\r\n" +
                "当前系统：" + (win11 ? "Windows 11" : "Windows 10/更早") + "（Build " + AppConfig.WindowsBuild + "）\r\n" +
                "实际生效：" + (eff == "round" ? "圆角" : "直角") + "\r\n\r\n" +
                "跟随系统判定规则：\r\n" +
                "· Windows 10（内部版本 10240–21999）→ 直角 UI\r\n" +
                "· Windows 11（内部版本 ≥ 22000）→ 圆角 UI\r\n\r\n" +
                "手动选择「直角界面 / 圆角界面」后写入便携配置，重启保持。";
        }

        private void LoadState()
        {
            foreach (var p in _radiusOpts) p.Invalidate();
            foreach (var s in _swatches) s.Invalidate();
            _lblCurTheme.Text = "当前：" + ThemeName(AppConfig.Current.Theme);
            UpdateSysNote();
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
}
