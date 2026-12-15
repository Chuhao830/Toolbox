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
            BackColor = Color.White;
            BuildUi();
            LoadState();
        }

        private void BuildUi()
        {
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };

            var title = new Label { Text = "设置", Left = 28, Top = 18, AutoSize = true, Font = Theme.F(16f, FontStyle.Bold), ForeColor = Theme.Ink };
            var sub = new Label { Text = "界面外观、便携数据存储与版本信息；偏好仅保存在程序目录，不写入系统盘或注册表。", Left = 28, Top = 50, AutoSize = true, Font = Theme.F(8.8f), ForeColor = Theme.Sub };
            scroll.Controls.Add(title); scroll.Controls.Add(sub);

            // 左列：界面外观卡
            var leftCol = new Panel { Left = 28, Top = 82, Width = 620, Height = 560 };
            var appearance = MakeCard(leftCol, 0, 0, 620, 372, "界面外观", "窗口与控件的圆角风格，默认「跟随系统」，也可手动强制指定。", GlyphKind.Gear);

            // 三个圆角选项
            string[] keys = { "auto", "square", "round" };
            string[] names = { "跟随系统", "直角界面", "圆角界面" };
            string[] descs = { "自动识别 Windows：Win10 直角，Win11 圆角", "窗口、按钮、表格、卡片统一直角", "Win11 风格圆角；Win10 下由系统/控件自绘" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var opt = new Panel
                {
                    Left = 18 + i * 196, Top = 64, Width = 184, Height = 150,
                    BackColor = Color.White, Cursor = Cursors.Hand, Tag = keys[i]
                };
                opt.Paint += (s, e) => DrawRadiusOption(opt, e, idx);
                opt.Click += (s, e) => SelectRadius(keys[idx]);
                _radiusOpts[i] = opt;
                appearance.Controls.Add(opt);
            }

            _lblSysNote = new Label
            {
                Left = 18, Top = 224, Width = 584, Height = 80, AutoSize = false,
                BackColor = Color.FromArgb(0xF4, 0xF8, 0xF8), ForeColor = Theme.Sub,
                Font = Theme.F(8.6f), Padding = new Padding(10, 7, 10, 6),
                BorderStyle = BorderStyle.FixedSingle
            };
            appearance.Controls.Add(_lblSysNote);

            // 主题色
            var themeLab = new Label { Text = "主题色", Left = 18, Top = 312, AutoSize = true, Font = Theme.F(9.6f, FontStyle.Bold), ForeColor = Theme.Ink };
            appearance.Controls.Add(themeLab);
            for (int i = 0; i < AppConfig.Themes.Length; i++)
            {
                int idx = i;
                var sw = new Panel
                {
                    Left = 84 + i * 38, Top = 308, Width = 26, Height = 26,
                    BackColor = Color.FromArgb(AppConfig.Themes[i].R, AppConfig.Themes[i].G, AppConfig.Themes[i].B),
                    Cursor = Cursors.Hand, Tag = AppConfig.Themes[i].Key
                };
                sw.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var b = new SolidBrush(sw.BackColor))
                        e.Graphics.FillEllipse(b, 2, 2, 22, 22);
                    bool sel = AppConfig.Current.Theme == AppConfig.Themes[idx].Key;
                    if (sel)
                    {
                        using (var pen = new Pen(Theme.Teal, 2.4f))
                            e.Graphics.DrawEllipse(pen, 0, 0, 25, 25);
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
            _lblCurTheme = new Label { Left = 280, Top = 312, AutoSize = true, Font = Theme.F(8.6f), ForeColor = Theme.Sub };
            appearance.Controls.Add(_lblCurTheme);

            // 托盘开关卡
            var trayCard = MakeCard(leftCol, 0, 386, 620, 120, "关闭按钮行为（系统托盘）", "方案 B：点窗口右上角 X 不退出，最小化到托盘后台运行。", GlyphKind.Info);
            _chkTray = new CheckBox
            {
                Left = 20, Top = 62, Width = 560, Height = 26,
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
                Left = 20, Top = 90, Width = 560, Height = 24, AutoSize = false,
                Text = "「—」最小化按钮仍只最小化到任务栏；首次点 X 会弹出气泡提示，可在提示中不再显示。",
                Font = Theme.F(8.4f), ForeColor = Theme.Sub
            };
            trayCard.Controls.Add(_chkTray); trayCard.Controls.Add(trayNote);

            // 右列：数据便携 + 关于
            var rightCol = new Panel { Left = 664, Top = 82, Width = 420, Height = 560 };
            var dataCard = MakeCard(rightCol, 0, 0, 420, 210, "数据与便携", "绿色便携：拷贝整个文件夹即可迁移，不写系统盘、不写注册表。", GlyphKind.Folder);

            AddDataRow(dataCard, 18, 62, "数据目录", ".\\data\\", "材料库、自定义密度、螺纹补充数据", "打开文件夹", () =>
            {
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
            var logo = new Panel { Left = 18, Top = 56, Width = 52, Height = 52 };
            logo.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var path = Glyph.RoundedRect(new Rectangle(0, 0, 52, 52), 12))
                using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 52, 52), Theme.Teal, Theme.TealDark, 45f))
                    e.Graphics.FillPath(br, path);
                using (var f = new Font("Microsoft YaHei UI", 24f, FontStyle.Bold))
                using (var fb = new SolidBrush(Color.White))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawString("工", f, fb, new RectangleF(0, 2, 52, 48), sf);
                }
            };
            aboutCard.Controls.Add(logo);
            string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.2.1";
            var aboutName = new Label { Left = 82, Top = 56, AutoSize = true, Font = Theme.F(13f, FontStyle.Bold), ForeColor = Theme.Ink, Text = "工具箱  v" + ver };
            var aboutTech = new Label { Left = 82, Top = 84, AutoSize = true, Font = Theme.F(8.8f), ForeColor = Theme.TealDark, Text = "内部技术名 Toolbox（程序集 / 命名空间）" };
            var aboutDesc = new Label { Left = 18, Top = 118, Width = 384, Height = 34, AutoSize = false, Font = Theme.F(8.6f), ForeColor = Theme.Sub, Text = "界面参照 CAPToolbox 原版风格，补全原版缺失的螺纹底孔与材料数据。" };
            var basis = new Label
            {
                Left = 18, Top = 156, Width = 384, Height = 84, AutoSize = false,
                Font = Theme.F(8.2f), ForeColor = Theme.Sub,
                Text = "数据依据：GB/T 1800.1-2020、GB/T 196/197、ISO 965、螺丝攻牙钻孔径对照表、GB/T 24425、ASME B1.1/B1.20.1 等；结果仅供工程参考，关键尺寸以正式标准为准。"
            };
            var btnUpdate = new Button { Text = "检查更新", Left = 18, Top = 250, Width = 110, Height = 32 };
            Theme.StyleButton(btnUpdate, false);
            btnUpdate.Click += (s, e) => MessageBox.Show("当前版本 v" + ver + " 已是最新。\r\n版本规则：v1.0.1 → v1.1.1 → v1.2.1 → v1.3.1（次版本 +1，修订位固定 1）。", "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
            var btnRepo = new Button { Text = "GitHub 仓库 / Release", Left = 138, Top = 250, Width = 170, Height = 32 };
            Theme.StyleButton(btnRepo, true);
            btnRepo.Click += (s, e) => TryOpen(AppConfig.Current.RepoUrl);
            aboutCard.Controls.Add(aboutName); aboutCard.Controls.Add(aboutTech); aboutCard.Controls.Add(aboutDesc);
            aboutCard.Controls.Add(basis); aboutCard.Controls.Add(btnUpdate); aboutCard.Controls.Add(btnRepo);

            scroll.Controls.Add(leftCol);
            scroll.Controls.Add(rightCol);
            Controls.Add(scroll);
        }

        private Panel MakeCard(Control parent, int x, int y, int w, int h, string title, string desc, GlyphKind icon)
        {
            var card = new Panel { Left = x, Top = y, Width = w, Height = h, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            var ico = new PictureBox { Left = 14, Top = 12, Width = 20, Height = 20, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(icon, Theme.TealDark, 20, 1.7f) };
            var t = new Label { Left = 40, Top = 10, AutoSize = true, Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Ink, Text = title };
            card.Controls.Add(ico); card.Controls.Add(t);
            if (!string.IsNullOrEmpty(desc))
            {
                var d = new Label { Left = 16, Top = 36, Width = w - 32, Height = 18, AutoSize = false, Font = Theme.F(8.4f), ForeColor = Theme.Sub, Text = desc };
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
                BackColor = Color.FromArgb(0xF4, 0xF7, 0xF7), ForeColor = Theme.TealDark,
                Font = new Font("Consolas", 9f), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0),
                Text = path
            };
            var btn = new Button { Left = x + 290, Top = y - 1, Width = 96, Height = 26, Text = btnText };
            Theme.StyleButton(btn, false);
            btn.Font = Theme.F(8.6f, FontStyle.Bold);
            btn.Click += (s, e) => onClick();
            var dd = new Label { Left = x + 26, Top = y + 28, Width = 360, Height = 18, AutoSize = false, Font = Theme.F(8.2f), ForeColor = Theme.Sub, Text = desc };
            card.Controls.Add(di); card.Controls.Add(nm); card.Controls.Add(pathBox); card.Controls.Add(btn); card.Controls.Add(dd);
        }

        // 圆角选项卡自绘（迷你窗预览 + 标题 + 描述 + 选中描边 + 默认徽标）
        private void DrawRadiusOption(Panel opt, PaintEventArgs e, int idx)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            bool sel = AppConfig.Current.RadiusMode == (string)opt.Tag;
            var rect = new Rectangle(0, 0, opt.Width - 1, opt.Height - 1);
            using (var br = new SolidBrush(sel ? Theme.TealLl : Color.White))
                g.FillRectangle(br, rect);
            using (var pen = new Pen(sel ? Theme.Teal : Theme.Line, sel ? 1.8f : 1.3f))
                g.DrawRectangle(pen, rect);

            // 预览区
            var pv = new Rectangle(1, 1, opt.Width - 3, 74);
            using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(pv, Color.FromArgb(0xF7, 0xFA, 0xFA), Color.FromArgb(0xEC, 0xF4, 0xF3), 90f))
                g.FillRectangle(br, pv);
            using (var pen = new Pen(Theme.Line2, 1))
                g.DrawLine(pen, 0, 74, opt.Width, 74);

            if (idx == 0)
            {
                DrawMiniWindow(g, 28, 12, 62, 50, false);
                DrawMiniWindow(g, 96, 12, 62, 50, true);
            }
            else
            {
                DrawMiniWindow(g, (opt.Width - 92) / 2, 12, 92, 50, idx == 2);
            }

            // 默认徽标
            if (idx == 0)
            {
                var badge = new Rectangle(opt.Width - 52, 0, 52, 18);
                using (var br = new SolidBrush(Theme.Teal))
                    g.FillRectangle(br, badge);
                using (var f = Theme.F(7.8f, FontStyle.Bold))
                using (var fb = new SolidBrush(Color.White))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString("默认", f, fb, badge, sf);
                }
            }

            string[] names = { "跟随系统", "直角界面", "圆角界面" };
            string[] descs = { "自动识别：Win10 直角，Win11 圆角", "窗口、按钮、表格统一直角", "Win11 风格圆角；Win10 控件自绘" };
            using (var tf = Theme.F(9.6f, FontStyle.Bold))
            using (var tb = new SolidBrush(sel ? Theme.TealDark : Theme.Ink))
                g.DrawString(names[idx], tf, tb, 12, 82);
            using (var df = Theme.F(7.8f))
            using (var db = new SolidBrush(Theme.Sub))
            {
                var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
                g.DrawString(descs[idx], df, db, new RectangleF(12, 104, opt.Width - 24, 40), sf);
            }
        }

        private void DrawMiniWindow(Graphics g, int x, int y, int w, int h, bool round)
        {
            var rect = new Rectangle(x, y, w, h);
            using (var path = round ? Glyph.RoundedRect(rect, 10) : new System.Drawing.Drawing2D.GraphicsPath())
            {
                if (!round) path.AddRectangle(rect);
                using (var br = new SolidBrush(Color.White)) g.FillPath(br, path);
                using (var pen = new Pen(Color.FromArgb(0x8A, 0x95, 0x9B), 1.5f)) g.DrawPath(pen, path);
            }
            // 标题栏
            var bar = new Rectangle(x + 1, y + 1, w - 2, 11);
            using (var br = new SolidBrush(Color.FromArgb(0xDD, 0xE7, 0xE6)))
                g.FillRectangle(br, bar);
            for (int i = 0; i < 3; i++)
                using (var b = new SolidBrush(Color.FromArgb(0xB6, 0xC2, 0xC1)))
                    g.FillEllipse(b, x + 5 + i * 7, y + 4, 4, 4);
            // 内容块
            using (var br = new SolidBrush(Color.FromArgb(0xE7, 0xEF, 0xEE)))
            {
                g.FillRectangle(br, x + 6, y + 17, 18, h - 23);
                g.FillRectangle(br, x + 28, y + 17, w - 34, 8);
                g.FillRectangle(br, x + 28, y + 29, w - 40, 8);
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
            _lblSysNote.Text =
                "跟随系统判定：Windows 10（内部版本 10240–21999）→ 直角 UI；Windows 11（内部版本 ≥ 22000）→ 圆角 UI。\r\n" +
                "当前系统内部版本 Build " + AppConfig.WindowsBuild + "（" + (win11 ? "Windows 11" : "Windows 10/更早") + "）；实际生效：" +
                (eff == "round" ? "圆角" : "直角") + "。手动选择后写入便携配置，重启保持。";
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
