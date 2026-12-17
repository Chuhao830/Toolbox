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
        public static Color CardLine = Color.FromArgb(0xEC, 0xEC, 0xEC);  // 卡片 1px 细边（v1.5.9 D4：由 E6E7EA 减淡到 Fluent 发丝边 ≈rgba(0,0,0,0.075)）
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

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);

        /// <summary>
        /// v1.5.9 D7/D15：两态都灭掉系统圆角（DONOTROUND），避免与 DWM 8px 叠成双圆角；
        /// 圆角态由程序自绘 6 裁剪 Region（与卡片统一），直角态清除 Region。不再按系统判断。
        /// </summary>
        public static void ApplyWindowCorner(Form form, string radiusMode)
        {
            try
            {
                int pref = 1; /* DWMWCP_DONOTROUND：两态都交给自绘 */
                int hr = DwmSetWindowAttribute(form.Handle, 33 /*DWMWA_WINDOW_CORNER_PREFERENCE*/, ref pref, sizeof(int));
                DiagLog.Write("DWM 圆角偏好=1(自绘) hr=0x" + hr.ToString("X8"));
            }
            catch (Exception ex) { DiagLog.Write("DWM 圆角设置失败(忽略): " + ex.Message); }
            ApplyWindowRegion(form, radiusMode == "round" ? 6 : 0);
        }

        /// <summary>窗口外框自绘圆角：radius&gt;0 时用圆角 Region 裁剪窗体（硬边，不做 layered window）。</summary>
        public static void ApplyWindowRegion(Form form, int radius)
        {
            try
            {
                if (form == null || form.Width <= 0 || form.Height <= 0) return;
                if (radius <= 0)
                {
                    if (form.Region != null) { form.Region.Dispose(); form.Region = null; }
                    return;
                }
                IntPtr hRgn = CreateRoundRectRgn(0, 0, form.Width + 1, form.Height + 1, radius * 2, radius * 2);
                if (hRgn == IntPtr.Zero) return;
                var rgn = Region.FromHrgn(hRgn);
                if (form.Region != null) form.Region.Dispose();
                form.Region = rgn;
            }
            catch (Exception ex) { DiagLog.Write("窗口圆角 Region 失败(忽略): " + ex.Message); }
        }

        /// <summary>窗体尺寸变化时按当前形态重算外框圆角（Region 不会自动跟随尺寸）。</summary>
        public static void RefreshWindowRegion(Form form)
        {
            try { ApplyWindowRegion(form, CornerRadius > 0 ? 6 : 0); } catch { }
        }

        /// <summary>
        /// 全局圆角基准半径（px）：单一令牌，v1.5.9 起只有两态——
        /// round（圆角界面）=6、square（直角界面）=0；所有控件半径只允许从本属性与下方 Radius* 派生，
        /// 禁止再写死 9f/10f/4f/6f，也禁止为直角另做一套分支（那正是历史遗漏的根源）。
        /// </summary>
        public static int CornerRadius
        {
            get
            {
                try { return AppConfig.Current != null && AppConfig.Current.EffectiveRadius == "round" ? 6 : 0; }
                catch { return 0; }
            }
        }

        // 语义化派生半径（D12–D17）：圆角态卡片 6 / 面板 5 / 控件 4 / 小件 3；直角态全部为 0（与全局基准联动）。
        public static int RadiusCard    => CornerRadius;                                   // 6 主卡片 / 表格外框（D12）/ 窗口内卡
        public static int RadiusPanel   => CornerRadius > 0 ? Math.Max(0, CornerRadius - 1) : 0; // 5 结果面板 / 选项卡
        public static int RadiusControl => CornerRadius > 0 ? Math.Max(0, CornerRadius - 2) : 0; // 4 按钮 / 输入框 / 下拉 / 分段 / 提示条（D13）/ 进度条（D14）
        public static int RadiusSmall   => CornerRadius > 0 ? Math.Max(0, CornerRadius - 3) : 0; // 3 色块 / 复选框 / 小图标钮 / 矩阵格

        /// <summary>设置切换后递归刷新整棵控件树：所有自绘控件按新半径重绘，实现直角/圆角实时生效。</summary>
        public static void ApplyRadius(Control root)
        {
            if (root == null) return;
            try { root.Invalidate(true); } catch { }   // 递归使整棵树失效，TipBar/结果面板/矩阵/选项卡等自绘控件一并重绘
            ApplyRadiusOne(root);
            foreach (Control c in root.Controls) ApplyRadius(c);
        }

        private static void ApplyRadiusOne(Control c)
        {
            try
            {
                if (c is RoundPanel rp) rp.RefreshRadius();
                else if (c is RoundFrame rf) rf.RefreshRadius();
                else if (c is RoundButton rb) rb.RefreshRadius();
                else if (c is RoundCheckBox rc) rc.RefreshRadius();
                else if (c is ThinScroll ts) ts.RefreshRadius();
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
            BackColor = Theme.PageBg;   // v1.5.5：与 TabBar/内容区同色，去掉通栏底线，顶部一体化
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.PageBg);

            // v1.5.5：移除原底部通栏 1px 分隔线（用户反馈“横线太长、超过 R 角”）；顶部与内容区同色，
            // 层次改由白色圆角卡片承担，不再用横贯全窗的硬线切分。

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
                using (var path = Glyph.RoundedRect(rect, Theme.RadiusControl))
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

    /// <summary>圆角按钮：抗锯齿自绘，半径跟随 Theme.CornerRadius（Radius=-1）。兼容 StyleButton 的颜色与 Image/Text。</summary>
    public class RoundButton : Button
    {
        public int Radius = -1;
        public int EffectiveRadius => Radius < 0 ? Theme.RadiusControl : Radius;
        private bool _hover;
        public RoundButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 1;
            Cursor = Cursors.Hand;
        }
        public void RefreshRadius() { Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            int r = EffectiveRadius;
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            Color bg = BackColor;
            if (!Enabled) bg = Color.FromArgb(240, 241, 243);
            else if (_hover && FlatAppearance.MouseOverBackColor != Color.Empty) bg = FlatAppearance.MouseOverBackColor;
            Color corner = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : bg;
            using (var b0 = new SolidBrush(corner)) g.FillRectangle(b0, ClientRectangle);
            using (var path = Glyph.RoundedRect(rect, r))
            {
                using (var bb = new SolidBrush(bg))
                    g.FillPath(bb, path);
                if (FlatAppearance.BorderSize > 0)
                {
                    Color bc = Enabled ? FlatAppearance.BorderColor : Theme.CardLineStrong;
                    using (var p = new Pen(bc, FlatAppearance.BorderSize))
                        g.DrawPath(p, path);
                }
            }
            DrawContent(g);
        }
        private void DrawContent(Graphics g)
        {
            bool hasImg = Image != null;
            bool hasTxt = !string.IsNullOrEmpty(Text);
            Color fg = Enabled ? ForeColor : Theme.Ink3;
            if (hasImg && hasTxt)
            {
                const int gap = 6;
                SizeF ts = g.MeasureString(Text, Font);
                float totalW = Image.Width + gap + ts.Width;
                float x = (Width - totalW) / 2f;
                float iy = (Height - Image.Height) / 2f;
                g.DrawImage(Image, x, iy);
                using (var b = new SolidBrush(fg))
                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(Text, Font, b, new RectangleF(x + Image.Width + gap, 0, ts.Width + 2, Height), sf);
            }
            else if (hasImg)
            {
                g.DrawImage(Image, (Width - Image.Width) / 2f, (Height - Image.Height) / 2f);
            }
            else if (hasTxt)
            {
                using (var b = new SolidBrush(fg))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(Text, Font, b, new RectangleF(0, 0, Width, Height), sf);
            }
        }
    }

    /// <summary>圆角复选框：自绘圆角方框 + 对勾，半径跟随全局。</summary>
    public class RoundCheckBox : CheckBox
    {
        public int Radius = -1;
        public int EffectiveRadius => Radius < 0 ? Theme.RadiusSmall : Radius;
        public RoundCheckBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
        }
        public void RefreshRadius() { Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Color parentBg = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : BackColor;
            using (var b0 = new SolidBrush(parentBg)) g.FillRectangle(b0, ClientRectangle);
            const int box = 16;
            float by = (Height - box) / 2f;
            var boxRect = new RectangleF(2, by, box, box);
            int r = EffectiveRadius;
            Color boxBg = Checked ? Theme.Teal : Color.White;
            using (var path = Glyph.RoundedRect(boxRect, r))
            {
                using (var bb = new SolidBrush(boxBg))
                    g.FillPath(bb, path);
                using (var p = new Pen(Checked ? Theme.Teal : Theme.CardLineStrong, 1.4f))
                    g.DrawPath(p, path);
            }
            if (Checked)
            {
                using (var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, new[] {
                        new PointF(boxRect.X + 3.4f, boxRect.Y + 8.6f),
                        new PointF(boxRect.X + 6.4f, boxRect.Y + 11.6f),
                        new PointF(boxRect.X + 12.6f, boxRect.Y + 4.4f) });
            }
            if (!string.IsNullOrEmpty(Text))
            {
                using (var b = new SolidBrush(ForeColor))
                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(Text, Font, b, new RectangleF(boxRect.Right + 7, 0, Math.Max(0, Width - boxRect.Right - 9), Height), sf);
            }
        }
    }

    /// <summary>圆角描边容器：包裹 TextBox/ComboBox/NumericUpDown，提供跟随全局的圆角外框（内层 BorderStyle=None 填满）。</summary>
    public class RoundFrame : Panel
    {
        public int Radius = -1;
        public Color BorderColor = Theme.CardLineStrong;
        public Color FillColor = Color.White;
        public int BorderSize = 1;
        public int EffectiveRadius => Radius < 0 ? Theme.RadiusControl : Radius;
        public RoundFrame()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            SyncPadding();
        }
        /// <summary>
        /// 圆角态左右内缩 2px，确保子控件矩形角落在圆角弧内不穿帮；上下仅内缩 1px。
        /// 原因：ComboBox 最小高度≈PreferredHeight（10.5pt 字体在 96DPI 下为 28），
        /// 若上下各缩 2，frame 高 30 时可用高度仅 26，ComboBox 被系统钳制回 28 并向下溢出，
        /// 其 HWND 白底会盖住 frame 底边（真机/CI 均见底边直线段缺失）。上下各 1 时可用 28=prefH，
        /// 且水平内缩 2 已让控件角点落在 r=4 圆角弧内，不会穿帮。直角态四边 1px 贴近原生。
        /// </summary>
        private void SyncPadding()
        {
            int r = EffectiveRadius;
            int px = r >= 3 ? 2 : 1;
            Padding = new Padding(px, 1, px, 1);
        }
        public void RefreshRadius() { SyncPadding(); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Color corner = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : FillColor;
            using (var b0 = new SolidBrush(corner)) g.FillRectangle(b0, ClientRectangle);
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            int r = EffectiveRadius;
            if (r <= 0)
            {
                using (var b = new SolidBrush(FillColor)) g.FillRectangle(b, rect);
                using (var p = new Pen(BorderColor, BorderSize)) g.DrawRectangle(p, rect.X, rect.Y, rect.Width, rect.Height);
            }
            else
            {
                using (var path = Glyph.RoundedRect(rect, r))
                {
                    using (var b = new SolidBrush(FillColor))
                        g.FillPath(b, path);
                    using (var p = new Pen(BorderColor, BorderSize))
                        g.DrawPath(p, path);
                }
            }
            base.OnPaint(e);
        }
    }

    /// <summary>递归把页面内所有 TextBox/ComboBox/NumericUpDown 就地包进圆角 RoundFrame（绝对定位与 Dock 均支持）。</summary>
    public static class RoundInputs
    {
        public static void Apply(Control root)
        {
            if (root == null) return;
            var list = new System.Collections.Generic.List<Control>();
            Collect(root, list);
            foreach (var c in list) Wrap(c);
        }
        private static void Collect(Control c, System.Collections.Generic.List<Control> list)
        {
            if (c == null) return;
            if (c is RoundFrame) return;                              // 已包裹，内部不再处理
            if (c.GetType().Name == "NominalField") return;           // 公称尺寸自绘控件内部编辑框有精确基线，跳过
            if (c is TextBox || c is ComboBox || c is NumericUpDown) { list.Add(c); return; }
            foreach (Control ch in c.Controls) Collect(ch, list);
        }
        private static void Wrap(Control c)
        {
            try
            {
                if (c.Parent == null || c.Parent is RoundFrame) return;
                var parent = c.Parent;
                int idx = parent.Controls.GetChildIndex(c);

                // v1.5.6：必须先解除 ComboBox 的 IntegralHeight 约束，再调整高度。默认 true 时
                // SetBoundsCore 会把显式 Height=30 按 ItemHeight 压回约 24（只改高度、Top 不变），
                // 若先补高再解除，补高会被立即压回，frame 复制到被污染的矮尺寸，下拉文字因此比标签偏高。
                ComboBox cb0 = c as ComboBox;
                if (cb0 != null)
                {
                    try { cb0.FlatStyle = FlatStyle.Flat; cb0.IntegralHeight = false; } catch { }
                }

                // 统一标准高度 30。绝对定位的矮控件补齐到 30：普通控件按原垂直中心补齐；
                // ComboBox 被系统压缩时 Top 仍是设计值（压缩只改高度），直接补高并保持 Top，
                // 避免按被污染的中心重算导致整框上移（v1.5.6 公差筛选行对齐修复）。
                const int StdH = 30;
                bool absolute = c.Dock == DockStyle.None;
                if (absolute && c.Height < StdH)
                {
                    if (cb0 != null)
                    {
                        c.Height = StdH;
                    }
                    else
                    {
                        int centerY = c.Top + c.Height / 2;
                        c.Height = StdH;
                        c.Top = centerY - StdH / 2;
                    }
                }
                if (c is TextBox tb) tb.BorderStyle = BorderStyle.None;
                else if (c is NumericUpDown nud) nud.BorderStyle = BorderStyle.None;

                // v1.5.7：绝对定位控件的外框高度强制标准 30。ComboBox 在句柄创建/字体时序下
                // 即使 IntegralHeight=false 也可能把 Height 压回 ItemHeight 高度（约 27~28），
                // frame 若直接复制 c.Size 会变矮；内部 ComboBox 作为 HWND 子控件又会溢出，
                // 盖住外框底边（真机/CI 像素均见底边直线段缺失，只剩左右竖边与圆角外缘）。
                int frameW = c.Width;
                int frameH = absolute ? Math.Max(c.Height, StdH) : c.Height;
                var frame = new RoundFrame
                {
                    Dock = c.Dock,
                    Anchor = c.Anchor,
                    Margin = c.Margin,
                    Location = c.Location,
                    Size = new Size(frameW, frameH)
                };

                if (absolute && cb0 != null)
                {
                    // 绝对定位下拉框：显式内缩到 frame 显示区（不用 Dock=Fill），保证 ComboBox 窗口
                    // 严格位于外框边框内侧。Padding 为非对称（左右 2 保圆角、上下 1 保底边），
                    // 故垂直可用高 = frameH-2 = 28，恰好等于 10.5pt 字体的 PreferredHeight(28)，
                    // 不会被系统钳制溢出；combo 底部止于 frame 内 y28，外框底边 y29 完整可见。
                    int pl = frame.Padding.Left, pt = frame.Padding.Top;
                    int pr = frame.Padding.Right, pb = frame.Padding.Bottom;
                    c.Dock = DockStyle.None;
                    c.Margin = new Padding(0);
                    int availH = Math.Max(1, frameH - pt - pb);
                    c.Size = new Size(Math.Max(1, frameW - pl - pr), availH);
                    int realH = c.Height;   // 系统可能把小于 PreferredHeight 的高度抬到 prefH
                    if (realH > availH)
                    {
                        // 高 DPI/大字体下 prefH 更大：加高 frame 容纳，并上移保持与原控件同中线
                        int extra = realH - availH;
                        frame.Height = frameH + extra;
                        frame.Top -= extra / 2;
                        availH = realH;
                    }
                    c.Location = new Point(pl, pt);
                    c.Size = new Size(Math.Max(1, frameW - pl - pr), availH);
                }
                else
                {
                    c.Dock = DockStyle.Fill;
                    c.Margin = new Padding(0);
                }
                parent.Controls.Remove(c);
                frame.Controls.Add(c);
                parent.Controls.Add(frame);
                parent.Controls.SetChildIndex(frame, idx);
            }
            catch { }
        }
    }
}
