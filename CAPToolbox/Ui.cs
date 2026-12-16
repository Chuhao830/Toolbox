using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Toolbox
{
    public static class Theme
    {
        // 动态主题色（启动时由 AppConfig 应用；切换后重启生效）
        public static Color Teal = Color.FromArgb(0x13, 0xA8, 0x9A);
        public static Color TealDark = Color.FromArgb(0x0C, 0x7C, 0x72);
        public static Color TealLight = Color.FromArgb(0xE4, 0xF5, 0xF2);
        public static Color TealLl = Color.FromArgb(0xF2, 0xFA, 0xF9);
        public static Color Green = Color.FromArgb(0x2E, 0xAE, 0x6B);
        public static Color GreenLight = Color.FromArgb(0xE1, 0xF4, 0xEA);
        public static Color Blue = Color.FromArgb(0x3B, 0x6F, 0xE0);
        public static Color BlueLight = Color.FromArgb(0xE4, 0xEC, 0xFD);
        public static Color Ink = Color.FromArgb(0x22, 0x28, 0x2E);
        public static Color Sub = Color.FromArgb(0x5F, 0x6A, 0x72);
        public static Color Weak = Color.FromArgb(0x98, 0xA2, 0xA9);
        public static Color Line = Color.FromArgb(0xDD, 0xE3, 0xE5);
        public static Color Line2 = Color.FromArgb(0xE9, 0xEE, 0xF0);
        // v1.5.3：Arous 风格卡片化 token——灰底 + 白卡 + 1px 中性细边 + 12px 圆角 + 充足留白
        public static Color PageBg = Color.FromArgb(0xF3, 0xF3, 0xF3);    // 窗口灰底（Arous window-bg）
        public static Color CardLine = Color.FromArgb(0xE6, 0xE7, 0xEA);  // 卡片 1px 细边
        public static Color CardLineStrong = Color.FromArgb(0xD4, 0xD6, 0xDB); // 分隔线 / 输入下划线
        public static Color Ink2 = Color.FromArgb(0x5B, 0x5F, 0x6D);       // 次级文字
        public static Color Ink3 = Color.FromArgb(0x8E, 0x92, 0xA0);      // 弱化文字 / 图标
        public static Color HeadBg = Color.FromArgb(0xF4, 0xF6, 0xF7);     // 矩阵角头 / 行头底
        public static Color ColHeadBg = Color.FromArgb(0xF7, 0xF8, 0xFA);  // 矩阵列头底
        public static Color AxisBg = Color.FromArgb(0xFA, 0xFB, 0xFC);     // 矩阵轴标题 / 分区行底
        public static Color CellLine = Color.FromArgb(0xE6, 0xE7, 0xEA);  // 矩阵格子细线
        public static Color ResultBg = Color.FromArgb(0xF8, 0xFA, 0xF9);  // 结果面板浅底
        public static Color ResultLine = Color.FromArgb(0xE6, 0xEB, 0xE9); // 结果面板细边
        public static Color TipBg = Color.FromArgb(0xEC, 0xEE, 0xF1);      // 底部提示条灰底
        public static Color TipLine = Color.FromArgb(0xE2, 0xE5, 0xE9);    // 底部提示条细边
        public static Color Panel = Color.FromArgb(0xF7, 0xFA, 0xFA);
        public static Color White = Color.White;
        public static Color Warn = Color.FromArgb(0xBE, 0x78, 0x14);
        public static Color Red = Color.FromArgb(0xC0, 0x39, 0x2B);
        public static Color UpBlue = Color.FromArgb(0x1F, 0x6F, 0xB2);

        public static void ApplyTheme(string key)
        {
            var (r, g, b) = AppConfig.ThemeRgb(key);
            Teal = Color.FromArgb(r, g, b);
            // 深色：向黑压 18%
            TealDark = Color.FromArgb((int)(r * 0.62), (int)(g * 0.62), (int)(b * 0.62));
            // 浅底：向白混 88%
            TealLight = Mix(Teal, Color.White, 0.88);
            TealLl = Mix(Teal, Color.White, 0.95);
        }

        private static Color Mix(Color a, Color b, double t)
        {
            int R = (int)(a.R + (b.R - a.R) * t);
            int G = (int)(a.G + (b.G - a.G) * t);
            int B = (int)(a.B + (b.B - a.B) * t);
            return Color.FromArgb(R, G, B);
        }

        public static Font F(float size = 9f, FontStyle style = FontStyle.Regular)
            => new Font("Microsoft YaHei UI", size, style, GraphicsUnit.Point);

        public static void StyleLabel(Label l, float size = 9f, Color? c = null, FontStyle st = FontStyle.Regular)
        {
            l.Font = F(size, st);
            l.ForeColor = c ?? Ink;
            l.BackColor = Color.Transparent;
        }

        public static void StyleCombo(ComboBox c)
        {
            c.FlatStyle = FlatStyle.Flat;
            c.Font = F(9.5f);
            c.BackColor = Color.White;
            c.ForeColor = Ink;
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Height = 30;
        }

        public static void StyleText(TextBox t)
        {
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Font = F(9.5f);
            t.BackColor = Color.White;
            t.ForeColor = Ink;
        }

        public static void StyleButton(Button b, bool primary = false)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.Font = F(9.5f, primary ? FontStyle.Bold : FontStyle.Regular);
            b.Cursor = Cursors.Hand;
            b.Height = 32;
            b.UseVisualStyleBackColor = false;
            if (primary)
            {
                b.BackColor = Teal;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = TealDark;
            }
            else
            {
                b.BackColor = Color.White;
                b.ForeColor = TealDark;
                b.FlatAppearance.BorderColor = Teal;
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.MouseOverBackColor = TealLight;
            }
        }

        public static Panel Card()
        {
            return new Panel
            {
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(10)
            };
        }

        public static void CopyText(string text, Control owner)
        {
            try
            {
                Clipboard.SetText(text);
                var tip = new ToolTip();
                tip.Show("已复制：" + (text.Length > 40 ? text.Substring(0, 40) + "…" : text), owner, 0, 0, 1200);
                var t = new Timer { Interval = 1200 };
                t.Tick += (s, e) => { tip.Hide(owner); t.Stop(); t.Dispose(); tip.Dispose(); };
                t.Start();
            }
            catch { }
        }

        public static string FmtMm(double v, int dec = 3)
        {
            if (Math.Abs(v) < 1e-9) v = 0;
            return v.ToString("F" + dec, System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string FmtDev(int um)
        {
            if (um == 0) return "0";
            return (um > 0 ? "+" : "") + um.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // ---------------- 圆角 / DWM ----------------
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        /// <summary>Win11 系统级窗口圆角；Win10 调用无效（忽略返回值）。mode: 0默认 1直角 2圆角。</summary>
        public static void ApplyWindowCorner(Form form, string radiusMode)
        {
            try
            {
                int pref = radiusMode == "square" ? 1 : radiusMode == "round" ? 2 : 0;
                int hr = DwmSetWindowAttribute(form.Handle, 33 /*DWMWA_WINDOW_CORNER_PREFERENCE*/, ref pref, sizeof(int));
                DiagLog.Write("DWM 圆角偏好=" + pref + " hr=0x" + hr.ToString("X8"));
            }
            catch (Exception ex) { DiagLog.Write("DWM 圆角设置失败(忽略): " + ex.Message); }
        }

        /// <summary>
        /// 全局卡片圆角半径（px），所有 RoundPanel 卡片统一引用（Arous 卡片 12px）。
        /// square=0（直角）；round=12；auto 由 AppConfig.EffectiveRadius 按系统判定（Win11=12，Win10=0）。
        /// 小控件（Tab 选中项、矩阵格子）在各自绘制处用 Math.Min 封顶，不受此值放大影响。
        /// </summary>
        public static int CornerRadius
        {
            get
            {
                try { return AppConfig.Current != null && AppConfig.Current.EffectiveRadius == "round" ? 12 : 0; }
                catch { return 0; }
            }
        }

        /// <summary>设置切换后递归刷新整棵控件树：RoundPanel 重设 Region 并重绘，实现直角/圆角实时生效。</summary>
        public static void ApplyRadius(Control root)
        {
            if (root == null) return;
            ApplyRadiusOne(root);
            foreach (Control c in root.Controls) ApplyRadius(c);
        }

        private static void ApplyRadiusOne(Control c)
        {
            try
            {
                if (c is RoundPanel rp) rp.RefreshRadius();
            }
            catch { }
        }

        /// <summary>给任意控件套圆角裁剪区域（卡片/面板）；radius&lt;=0 时清除裁剪（直角）。</summary>
        public static void RoundRegion(Control c, int radius)
        {
            try
            {
                if (c == null || c.Width <= 0 || c.Height <= 0) return;
                if (radius <= 0)
                {
                    if (c.Region != null) { c.Region.Dispose(); c.Region = null; }
                    return;
                }
                using (var path = Glyph.RoundedRect(new Rectangle(0, 0, c.Width, c.Height), radius))
                    c.Region = new Region(path);
            }
            catch { }
        }
    }

    /// <summary>应用顶部渐变头（标题 + 副标题）。</summary>
    public class HeaderPanel : Panel
    {
        public string Title { get; set; }
        public string Sub { get; set; }
        public HeaderPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.White;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);

            // v1.5.3：标题区精简——白底 + 底部 1px 浅灰分隔线（替代原 3px 青绿粗线与重渐变），更克制精准
            using (var pen = new Pen(Theme.Line, 1f))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

            if (!string.IsNullOrEmpty(Title))
            {
                using (var f = Theme.F(15f, FontStyle.Bold))
                using (var b = new SolidBrush(Theme.TealDark))
                {
                    var sf = new StringFormat { LineAlignment = StringAlignment.Center };
                    g.DrawString(Title, f, b, new RectangleF(18, 0, Width - 36, Height), sf);
                }
            }
            if (!string.IsNullOrEmpty(Sub))
            {
                using (var f = Theme.F(8.6f))
                using (var b = new SolidBrush(Theme.Sub))
                    g.DrawString(Sub, f, b, 20, 32);
            }
            base.OnPaint(e);
        }
    }

    /// <summary>底部提示条（灯泡图标 + 文字）。CardStyle=true 为 Arous 风格独立圆角灰条（配合页用）；false 为原通栏顶部细线样式（其他页）。</summary>
    public class TipBar : Panel
    {
        public string Text { get; set; }
        /// <summary>true=独立圆角灰底卡片条（圆角 9、细边、内缩）；false=原通栏顶部细线样式。</summary>
        public bool CardStyle;
        public TipBar()
        {
            Dock = DockStyle.Bottom;
            Height = 34;
            BackColor = Color.FromArgb(0xFB, 0xFD, 0xFD);
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            if (CardStyle)
            {
                // 圆角外四角用父容器灰底铺满，保证弧边平滑、不露矩形底色
                Color corner = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : Theme.TipBg;
                using (var b0 = new SolidBrush(corner))
                    g.FillRectangle(b0, ClientRectangle);
                var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
                using (var path = Glyph.RoundedRect(rect, 9f))
                using (var b = new SolidBrush(Theme.TipBg))
                using (var p = new Pen(Theme.TipLine, 1f))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }
                var ico = Glyph.Make(GlyphKind.Bulb, Theme.Ink2, 16, 1.7f);
                g.DrawImage(ico, 15, (Height - 16) / 2f);
                ico.Dispose();
                if (!string.IsNullOrEmpty(Text))
                {
                    using (var f = Theme.F(8.8f))
                    using (var b = new SolidBrush(Theme.Ink2))
                    {
                        var sf = new StringFormat
                        {
                            Trimming = StringTrimming.EllipsisCharacter,
                            LineAlignment = StringAlignment.Center,
                            FormatFlags = StringFormatFlags.NoWrap
                        };
                        g.DrawString(Text, f, b, new RectangleF(38, 0, Width - 52, Height), sf);
                    }
                }
                base.OnPaint(e);
                return;
            }

            using (var pen = new Pen(Theme.Line2, 1))
                g.DrawLine(pen, 0, 0, Width, 0);
            var icoOld = Glyph.Make(GlyphKind.Bulb, Theme.Sub, 18, 1.6f);
            g.DrawImage(icoOld, 16, 8);
            icoOld.Dispose();
            if (!string.IsNullOrEmpty(Text))
            {
                using (var f = Theme.F(8.8f))
                using (var b = new SolidBrush(Theme.Sub))
                {
                    var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
                    g.DrawString(Text, f, b, new RectangleF(40, 8, Width - 56, 22), sf);
                }
            }
            base.OnPaint(e);
        }
    }
}
