using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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
            // v1.5.16：样式标记交给 RoundButton 自己按 Theme 现取颜色（原实现把 Teal 存进
            // FlatAppearance 就固定住了，主题换色后按钮描边/悬停色不跟随）。
            if (b is RoundButton rb0) rb0.StyleMode = primary ? 1 : 2;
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

        /// <summary>
        /// v1.5.30：表格表头统一自绘。DataGridView 在表头会用自己的系统状态色（Windows 强调色 #0078D4）
        /// 画「热区/排序」高亮，跟主题青撞色，是最典型的「两种填充色」——这里接管整行表头，
        /// 统一成 ColHeadBg 底 + Ink2 粗字 + 底部发丝线，和全站其它表格一致。
        /// </summary>
        public static void FlatHeaders(DataGridView g)
        {
            if (g == null) return;
            g.EnableHeadersVisualStyles = false;
            g.CellPainting += (s, e) =>
            {
                if (e.RowIndex != -1 || e.ColumnIndex < 0 || e.Graphics == null) return;
                var r = e.CellBounds;
                using (var bg = new SolidBrush(ColHeadBg)) e.Graphics.FillRectangle(bg, r);
                using (var ln = new Pen(CardLine))
                    e.Graphics.DrawLine(ln, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
                string txt = e.FormattedValue == null ? "" : e.FormattedValue.ToString();
                TextRenderer.DrawText(e.Graphics, txt, F(9.6f, FontStyle.Bold), r, Ink2,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                e.Handled = true;
            };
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
                // 剪贴板被别的进程占用时 SetText 会抛异常（CI 截图机、办公软件常见），
                // 重试几次再放弃，避免“点了没反应”（v1.5.30）
                for (int i = 0; ; i++)
                {
                    try { Clipboard.SetText(text); break; }
                    catch (System.Runtime.InteropServices.ExternalException)
                    {
                        if (i >= 4) throw;
                        System.Threading.Thread.Sleep(40);
                    }
                }
                // v1.5.13：优先在顶端标题右侧提示，不压内容区。v1.5.14：这里不再砍到 40 字——
                // 头条右侧有整条空白可用，砍字会让“…”出现在明明放得下的地方。
                // 粘贴内容保持完整；仅在“提示条”里去掉末尾的「（依据 GB/T …）」长串，尽量不出现省略号。
                string shown = System.Text.RegularExpressions.Regex.Replace(text, @"\s*（依据[^）]*）\s*$", "");
                if (HeaderPanel.ShowTipGlobal("已复制：" + shown)) return;
                string shortText = "已复制：" + (text.Length > 40 ? text.Substring(0, 40) + "…" : text);
                var tip = new ToolTip();
                tip.Show(shortText, owner, 0, 0, 1200);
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

        /// <summary>
        /// v1.5.9 D7/D15：窗口外框两态都交系统圆角（DWM），不做自绘 Region——
        /// 实测 SetWindowRgn 会让窗口退回经典(非 DWM)标题栏，破坏 Fluent 观感，故废弃自绘方案。
        /// square → DWMWCP_DONOTROUND（1）；round → DWMWCP_ROUND（2）。不再按系统判断。
        /// </summary>
        public static void ApplyWindowCorner(Form form, string radiusMode)
        {
            try
            {
                int pref = radiusMode == "round" ? 2 : 1;
                int hr = DwmSetWindowAttribute(form.Handle, 33 /*DWMWA_WINDOW_CORNER_PREFERENCE*/, ref pref, sizeof(int));
                DiagLog.Write("DWM 圆角偏好=" + pref + " hr=0x" + hr.ToString("X8"));
            }
            catch (Exception ex) { DiagLog.Write("DWM 圆角设置失败(忽略): " + ex.Message); }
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
                else if (c is ScrollThinBar sb) sb.RefreshRadius();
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

        // v1.5.13：全局“已复制”提示改到标题右侧的空白区（原来用 ToolTip 弹在内容区左上角，
        // 会压住第一张卡片的顶部）。提示单行、左侧固定距标题 18px、超长省略，3.5s 后 0.5s 淡出。
        private static HeaderPanel _inst;
        private string _tipText;
        private long _tipStartMs = long.MinValue;
        private const int TipHoldMs = 3500;
        private const int TipFadeMs = 500;
        private readonly System.Windows.Forms.Timer _tipTimer;

        /// <summary>把提示打到当前窗口的头条（没有头条时返回 false，由调用方回退）。</summary>
        public static bool ShowTipGlobal(string text)
        {
            var h = _inst;
            if (h == null || h.IsDisposed) return false;
            h.ShowTip(text);
            return true;
        }

        public void ShowTip(string text)
        {
            _tipText = text ?? "";
            _tipStartMs = Environment.TickCount64;
            _tipTimer.Stop();
            _tipTimer.Start();
            Invalidate();
        }

        private float TipAlpha()
        {
            if (string.IsNullOrEmpty(_tipText)) return 0f;
            long e = Environment.TickCount64 - _tipStartMs;
            if (e <= TipHoldMs) return 1f;
            if (e >= TipHoldMs + TipFadeMs) return 0f;
            return 1f - (e - TipHoldMs) / (float)TipFadeMs;
        }

        public HeaderPanel()
        {
            _inst = this;
            _tipTimer = new System.Windows.Forms.Timer { Interval = 60 };
            _tipTimer.Tick += (s, e) =>
            {
                float a = TipAlpha();
                if (a <= 0f)
                {
                    _tipTimer.Stop();
                    _tipText = null;
                }
                Invalidate();
            };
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

            // 标题右侧“已复制”提示：与标题同一基线、单行、超长省略
            float ta = TipAlpha();
            if (ta > 0.01f && !string.IsNullOrEmpty(_tipText))
            {
                int titleW;
                using (var ft = Theme.F(15f, FontStyle.Bold))
                    titleW = TextRenderer.MeasureText(Title ?? "", ft).Width;
                // v1.5.14：用户要求“改黑色字、右边还有大量空间就尽量多显示”——
                // 起点仍紧贴标题右侧 14px，右端一直放到窗口内边距 14px，正文用正文黑（Theme.Ink）而非主题青。
                float tx = 18 + titleW + 14;
                const int TipRightPad = 14;
                Color c = Theme.Ink;
                var blended = Color.FromArgb(
                    255,
                    (int)(Theme.PageBg.R + (c.R - Theme.PageBg.R) * ta),
                    (int)(Theme.PageBg.G + (c.G - Theme.PageBg.G) * ta),
                    (int)(Theme.PageBg.B + (c.B - Theme.PageBg.B) * ta));
                using (var f = Theme.F(10f))
                using (var b = new SolidBrush(blended))
                {
                    var sf = new StringFormat
                    {
                        LineAlignment = StringAlignment.Center,
                        Trimming = StringTrimming.EllipsisCharacter,
                        FormatFlags = StringFormatFlags.NoWrap
                    };
                    g.DrawString(_tipText, f, b, new RectangleF(tx, 0, Math.Max(20, Width - tx - TipRightPad), Height), sf);
                }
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
        public int EffectiveRadius => Radius < 0 ? (StyleMode == 2 ? Theme.RadiusPanel : Theme.RadiusControl) : Radius;
        /// <summary>0=自定义配色（沿用 BackColor/FlatAppearance）；1=主按钮；2=次要按钮（v1.5.16）。</summary>
        public int StyleMode = 0;
        private bool _hover;
        private bool _pressed;
        private Color _fg = Color.Empty;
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
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            int r = EffectiveRadius;
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            Color bg, bc; int bs;
            _fg = ForeColor;
            if (StyleMode == 1)
            {
                // 主按钮：实底主题色，悬停/按下加深
                bg = !Enabled ? Color.FromArgb(240, 241, 243) : (_hover || _pressed) ? Theme.TealDark : Theme.Teal;
                bc = bg; bs = 0;
                _fg = Enabled ? Color.White : Theme.Ink3;
            }
            else if (StyleMode == 2)
            {
                // 次要按钮（v1.5.26）：与卡片 / 未选中选项卡同一套「白底 + CardLine 发丝边 + Ink 深墨字」，
                // 悬停只是极浅青底 + 加深边（同 TabButton 悬停），不再用主题色描边
                // ——用户：设置页那几个按钮要跟卡片一个样式，整体格式统一。
                if (!Enabled) { bg = Color.FromArgb(240, 241, 243); bc = Theme.CardLineStrong; bs = 1; _fg = Theme.Ink3; }
                // 悬停/按下走同一套「主题色色块」：悬停浅青实底，按下主题色实底白字（与主选项卡选中同一配色）
                else if (_pressed) { bg = Theme.Teal; bc = Theme.TealDark; bs = 1; _fg = Color.White; }
                else if (_hover) { bg = Theme.TealLight; bc = Theme.TealDark; bs = 1; _fg = Theme.TealDark; }
                else { bg = Color.White; bc = Theme.CardLine; bs = 1; _fg = Theme.Ink; }
            }
            else
            {
                bg = BackColor;
                if (!Enabled) bg = Color.FromArgb(240, 241, 243);
                else if (_hover && FlatAppearance.MouseOverBackColor != Color.Empty) bg = FlatAppearance.MouseOverBackColor;
                bc = Enabled ? FlatAppearance.BorderColor : Theme.CardLineStrong;
                bs = FlatAppearance.BorderSize;
                if (!Enabled) _fg = Theme.Ink3;
            }
            Color corner = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : bg;
            using (var b0 = new SolidBrush(corner)) g.FillRectangle(b0, ClientRectangle);
            using (var path = Glyph.RoundedRect(rect, r))
            {
                using (var bb = new SolidBrush(bg))
                    g.FillPath(bb, path);
                if (bs > 0)
                {
                    using (var p = new Pen(bc, bs))
                        g.DrawPath(p, path);
                }
            }
            DrawContent(g);
        }
        private void DrawContent(Graphics g)
        {
            bool hasImg = Image != null;
            bool hasTxt = !string.IsNullOrEmpty(Text);
            Color fg = _fg != Color.Empty ? _fg : (Enabled ? ForeColor : Theme.Ink3);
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
                // v1.5.31（用户：这些字体和其他的不一样、发虚）：按钮文字从 GDI+ DrawString
                // 改成 TextRenderer（GDI+ClearType 网格对齐），与标签、表格文字同一套渲染，不再发虚
                TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>
    /// v1.5.31：单位换算的 ⇄ 双向切换按钮。原来是字体符号（Segoe UI Symbol 的 ⇄），
    /// 放大后笔画细、糊，且方框只能跟着字号走。改为矢量自绘：圆角方框 + 两支实心箭头，
    /// 任意尺寸都清晰，悬停走主题浅青。
    /// </summary>
    public class SwapButton : Control
    {
        private bool _hover, _pressed;
        public SwapButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Color.White;
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var b0 = new SolidBrush(Parent != null ? Parent.BackColor : Color.White)) g.FillRectangle(b0, ClientRectangle);

            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            using (var path = Glyph.RoundedRect(rect, Theme.RadiusControl))
            {
                Color bg = _pressed ? Theme.Teal : _hover ? Theme.TealLight : Color.White;
                Color bc = (_pressed || _hover) ? Theme.TealDark : Theme.CardLine;
                using (var bb = new SolidBrush(bg)) g.FillPath(bb, path);
                using (var pp = new Pen(bc, 1f)) g.DrawPath(pp, path);
            }

            Color fg = _pressed ? Color.White : (_hover ? Theme.TealDark : Theme.Teal);
            float pad = Math.Max(8f, Width * 0.16f);
            float x1 = pad, x2 = Width - pad;
            float midY = Height / 2f;
            float gap = Math.Min(11f, Height * 0.13f);
            float top = midY - gap, bot = midY + gap;
            const float headL = 9f, headW = 5.2f;
            using (var pen = new Pen(fg, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, x1, top, x2 - headL + 1.5f, top);   // 上行：→
                g.DrawLine(pen, x2, bot, x1 + headL - 1.5f, bot);   // 下行：←
            }
            using (var nb = new SolidBrush(fg))
            {
                g.FillPolygon(nb, new[] { new PointF(x2, top), new PointF(x2 - headL, top - headW), new PointF(x2 - headL, top + headW) });
                g.FillPolygon(nb, new[] { new PointF(x1, bot), new PointF(x1 + headL, bot - headW), new PointF(x1 + headL, bot + headW) });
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
                // v1.5.31 fix7（用户：这行字发虚）：DrawString 走 GDI+ 抗锯齿会发灰发虚，
                // 改用与正文一致的 TextRenderer（ClearType）绘制。
                var trc = new Rectangle((int)boxRect.Right + 7, 0,
                                        Math.Max(0, Width - (int)boxRect.Right - 9), Height);
                TextRenderer.DrawText(g, Text, Font, trc, ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }

    /// <summary>圆角描边容器：包裹 TextBox/ComboBox/NumericUpDown，提供跟随全局的圆角外框（内层 BorderStyle=None 填满）。</summary>

    /// <summary>
    /// v1.5.39（用户：搜索框提示字偏上，改了三轮还偏）：占位提示不再由输入框自己画。
    /// 输入框只有一行高（18px），壳体中线比它低 1~2px，框内画永远差这一点、还会和系统的提示叠成两行。
    /// 改成壳体级独立一层（与下拉外壳 ComboCap 同一思路）：按壳体高度画、按字形墨迹居中，
    /// 空值且没焦点时显示，点它就把焦点交给输入框。
    /// </summary>
    internal class CueCap : Control
    {
        private readonly PlainBox _box;
        public CueCap(PlainBox box)
        {
            _box = box;
            // 透明底：这一层只负责画字，框线和圆角仍由外壳自己画，不会被白色矩形盖成直角
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.IBeam;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        private bool NeedShow
        {
            get { return _box != null && !string.IsNullOrEmpty(_box.Cue) && _box.TextLength == 0 && !_box.Focused; }
        }

        public void Sync()
        {
            if (NeedShow != Visible) Visible = NeedShow;
            else if (Visible) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (!NeedShow) return;
            TextInk.DrawCentered(g, _box.Cue, _box.Font, ClientRectangle, Theme.Weak, TextInk.Align.Left, RoundFrame.TextInset);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_box == null) return;
            Visible = false;
            _box.Focus();
            _box.SelectionStart = _box.TextLength;
            _box.SelectionLength = 0;
        }
    }

    public class RoundFrame : Panel
    {
        public int Radius = -1;
        public Color BorderColor = Theme.CardLineStrong;
        public Color FillColor = Color.White;
        public int BorderSize = 1;
        public int EffectiveRadius => Radius < 0 ? Theme.RadiusControl : Radius;

        // v1.5.10：外壳统一负责子控件定位（文本左内边距 7、上下 1、右侧 2），
        // 下拉框右端伸到壳内右缘、由 ComboCap 盖住系统灰底箭头块并改画细箭头。
        public const int FieldH = 30;
        public const int CapW = 26;
        public const int TextInset = 8;
        private Control _field;
        private bool _isCombo;
        private ComboCap _cap;
        private CueCap _cue;

        /// <summary>输入框设置占位提示后调用：由壳体建一层提示，输入框自己不再画。</summary>
        internal void AttachCue(PlainBox box)
        {
            if (box == null) return;
            if (_cue == null)
            {
                _cue = new CueCap(box);
                Controls.Add(_cue);
                Controls.SetChildIndex(_cue, 0);
            }
            LayoutCue();
            _cue.Sync();
        }

        private void LayoutCue()
        {
            if (_cue == null) return;
            int innerH = Math.Max(1, Height - 2);
            _cue.SetBounds(1, 1, Math.Max(1, Width - 2), innerH);
        }

        public void AttachField(Control field, bool isCombo)
        {
            _field = field;
            _isCombo = isCombo;
            var pb0 = field as PlainBox;
            if (pb0 != null && !string.IsNullOrEmpty(pb0.Cue)) AttachCue(pb0);   // 先设提示、后挂外壳的情况
            if (isCombo)
            {
                var cb = (ComboBox)field;
                // v1.5.16：弹出列表的选中高亮是系统蓝（不跟主题）。改成自绘项目，
                // 选中项用 Theme.Teal 实底 + 白字，与标签选中态、按钮同一套语言。
                if (cb.DrawMode == DrawMode.Normal)
                {
                    cb.DrawMode = DrawMode.OwnerDrawFixed;
                    if (cb.ItemHeight < 20) cb.ItemHeight = 22;
                    cb.DrawItem += DrawComboItem;
                }
                _cap = new ComboCap(cb);
                Controls.Add(_cap);
                Controls.SetChildIndex(_cap, 0);   // 盖在原生控件之上
            }
            DoLayout();
        }

        /// <summary>自绘下拉项目：选中态跟随主题色（v1.5.16）。</summary>
        private static void DrawComboItem(object sender, DrawItemEventArgs e)
        {
            var cb = sender as ComboBox;
            if (cb == null) return;
            bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var bgB = new SolidBrush(sel ? Theme.Teal : Color.White))
                e.Graphics.FillRectangle(bgB, e.Bounds);
            string txt = e.Index >= 0 && e.Index < cb.Items.Count ? cb.GetItemText(cb.Items[e.Index]) : cb.Text;
            if (string.IsNullOrEmpty(txt)) return;
            var r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(4, e.Bounds.Width - 10), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, txt, cb.Font, r, sel ? Color.White : Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private void DoLayout()
        {
            if (_field == null) return;
            int innerH = Math.Max(1, Height - 2);
            int left = _isCombo ? 4 : TextInset;
            int w = Math.Max(1, Width - left - 2);
            if (_isCombo)
            {
                _field.SetBounds(left, 1, w, innerH);   // 右侧延伸到壳边缘，箭头块由 ComboCap 覆盖
            }
            else
            {
                // v1.5.12：输入框位置写死 —— 顶部内缩 FieldTextTop(4)、盒高 = 壳内高 - 3。
                // 单行 TextBox 的字是贴着客户区顶边画的（不随盒高垂直居中），所以“文字在壳里居中”
                // 只能靠固定控件顶边实现：字形顶部 = 控件顶 + 5px（11pt/96DPI 实测），
                // 顶边 4 → 字形墨迹中心正好落在壳中线上。
                // 原来用 _field.Height 算居中：该值受 BorderStyle/DPI/重排时机影响（可能是 20、22、30），
                // 同一版里有的行居中、有的行贴顶（用户截图 L/W/H 三行数字明显偏高就是这么来的）。
                // v1.5.36（用户：数字上下方向也没居中）：不再写死顶边 4px，
                // 按当前字号实测行高把输入框摆到壳里正中，15pt 大数字和 11pt 小数字都能居中（已实测 8/7px 均匀）。
                int th = TextRenderer.MeasureText("国0", _field.Font).Height;
                if (th <= 0) th = _field.Font.Height;
                if (th > innerH - 2) th = Math.Max(1, innerH - 2);
                int top = Math.Max(1, (innerH - th) / 2 - 2);
                _field.SetBounds(left, top, w, th);
            }
            if (_cap != null)
                _cap.SetBounds(1, 1, Math.Max(1, Width - 2), innerH);   // v1.5.13：整框覆盖，自绘文字+箭头
            LayoutCue();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            DoLayout();
        }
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
        public void RefreshRadius() { SyncPadding(); DoLayout(); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Color corner = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : FillColor;
            using (var b0 = new SolidBrush(corner)) g.FillRectangle(b0, ClientRectangle);
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            int r = EffectiveRadius;
            using (var b = new SolidBrush(FillColor))
            {
                if (r <= 0) g.FillRectangle(b, rect);
                else using (var fillPath = Glyph.RoundedRect(rect, r)) g.FillPath(b, fillPath);
            }
            PaintFieldBorder(g);
            base.OnPaint(e);
        }

        /// <summary>
        /// v1.5.11：单独暴露边框绘制。子控件（ComboCap、原生 ComboBox）会盖住本壳的右边框与右侧两个 R 角，
        /// 由它们在自绘完成后再调用本方法补画一遍边框，接缝处就不会"缺一块"。
        /// </summary>
        public void PaintFieldBorder(Graphics g)
        {
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            int r = EffectiveRadius;
            var oldSmooth = g.SmoothingMode; var oldPix = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var p = new Pen(BorderColor, BorderSize))
            {
                if (r <= 0) g.DrawRectangle(p, rect.X, rect.Y, rect.Width, rect.Height);
                else using (var path = Glyph.RoundedRect(rect, r)) g.DrawPath(p, path);
            }
            g.SmoothingMode = oldSmooth; g.PixelOffsetMode = oldPix;
        }
    }

    /// <summary>
    /// v1.5.30：自绘输入域统一用它——「无系统蓝选区」的单行输入框。
    /// WinForms 单行 TextBox 的选区底色取自系统 Highlight，程序无法更改（Win32 限制），
    /// 与「主题色是唯一高亮」的规范冲突：一旦拖选/双击选词，就出现主题色 + 系统蓝两种填充。
    /// 这里直接禁用原生选区（拖选 / 双击 / Ctrl+A / Shift+方向 均不产生选区），
    /// 由「进入输入域后首键覆盖」承担原来“全选再输入”的习惯，编辑态只保留主题色一种填充。
    /// </summary>
    /// <summary>
    /// v1.5.35（用户：确实需要「只复制中间几位」，但选中不能出现系统蓝）：
    /// 单行 TextBox 的原生选区色是系统 Highlight，改不了；所以原生选区一次都不产生，
    /// 选区改成「自己记 + 自己画」——鼠标拖选 / Shift+方向键 / Ctrl+A 更新的是 _selStart.._selEnd，
    /// 用 EM_SETSEL 只移动插入符（不选中任何字符），再用主题青+白字把选区画在上面。
    /// 复制：右键点一下（有选区复制选区，没有就复制整值），Ctrl+C 同理。
    /// </summary>
    internal class PlainBox : TextBox
    {
        private bool _fresh;
        private string _freshText;

        private int _anchor;          // Shift 选区锚点
        private int _selStart, _selEnd;
        private bool _dragging;
        private string _cue;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lp);
        [DllImport("user32.dll")]
        private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT ps);
        [DllImport("user32.dll")]
        private static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT ps);
        [StructLayout(LayoutKind.Sequential)]
        private struct PAINTSTRUCT
        {
            public IntPtr hdc; public bool fErase;
            public RECT rcPaint; public bool fRestore; public bool fIncUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgbReserved;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }
        private const int WM_PRINTCLIENT = 0x0318;
        private const int PRF_CLIENT = 0x04, PRF_ERASEBKGND = 0x08;
        private const int EM_CHARFROMPOS = 0x00D7;
        private const int EM_POSFROMCHAR = 0x00D6;
        private const int EM_SETSEL = 0x00B1;
        private const int EM_GETSEL = 0x00B0;
        private const int EM_SETCUEBANNER = 0x1501;

        public PlainBox()
        {
            BorderStyle = BorderStyle.None;   // 外框由 RoundFrame 统一提供
        }

        /// <summary>占位提示。父级被 RoundFrame 重挂后句柄会重建，故在 OnHandleCreated 里重设。</summary>
        public string Cue
        {
            get { return _cue; }
            set
            {
                _cue = value;
                ApplyCue();
                var rf = Parent as RoundFrame;
                if (rf != null) rf.AttachCue(this);
                Invalidate();
            }
            // v1.5.39：提示由壳体那一层画（见 CueCap），输入框内不再自绘，避免两层叠字
        }

        /// <summary>给任意文本框设占位提示；父级重挂导致句柄重建后会自动重设（v1.5.35 修「搜索框全空白」）。</summary>
        public static void SetCue(TextBox tb, string cue)
        {
            if (tb == null || string.IsNullOrEmpty(cue)) return;
            // v1.5.39（用户：搜索框提示字偏上一直没修好）：PlainBox 必须走自己的属性，
            // 走静态方法会把提示交给系统画（系统只贴行顶），和自绘那层打架/偏高。
            var pb = tb as PlainBox;
            if (pb != null) { pb.Cue = cue; return; }
            Action apply = () =>
            {
                if (!tb.IsHandleCreated) return;
                try { SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, cue); } catch { }
            };
            tb.HandleCreated += (s2, e2) => apply();
            apply();
        }

        private void SyncCue()
        {
            var rf = Parent as RoundFrame;
            if (rf != null) rf.AttachCue(this);
        }

        private void ApplyCue()
        {
            // v1.5.38/39：系统 cue banner 只贴行顶，一律不用；清掉可能被写进来的系统提示，全部自绘（DrawCue）。
            if (!IsHandleCreated) return;
            try { SendMessage(Handle, EM_SETCUEBANNER, (IntPtr)1, ""); } catch { }
        }

        /// <summary>
        /// 空值时自己画占位提示。垂直位置按「外壳中线」算，而不是按输入框客户区——
        /// 输入框本身只有一行高、被摆在外壳偏上，提示字贴在它的行顶就会整体偏高 3~4px。
        /// </summary>
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            var rf0 = Parent as RoundFrame;
            if (rf0 != null && !string.IsNullOrEmpty(_cue)) rf0.AttachCue(this);   // 被外壳重新挂载后补上提示层
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyCue();   // 句柄（重建后）一律先把系统提示清空，提示只由 DrawCue 画一层
        }

        private void DrawCue(Graphics g)
        {
            if (string.IsNullOrEmpty(_cue) || TextLength > 0) return;
            // v1.5.39：空值时整块底先抹一遍再画自己这一层——即便系统那边还残留一层提示，
            // 也只会剩我们这一层（用户看到的「两行字叠着」/「偏上」就此消失）。
            using (var b0 = new SolidBrush(BackColor)) g.FillRectangle(b0, ClientRectangle);
            int lineH = Math.Max(1, Font.Height);
            var ik = TextInk.Measure(_cue, Font, lineH);
            if (ik.Height <= 0) return;
            float center = ClientSize.Height / 2f;
            var rf = Parent as RoundFrame;
            if (rf != null && rf.Height > 0) center = rf.Height / 2f - Top;
            int ty = (int)Math.Round(center - ik.Height / 2.0 - ik.Top);
            ty = Math.Max(0, Math.Min(Math.Max(0, ClientSize.Height - lineH), ty));
            CueDbg(_cue, rf, center, ik.Top, ik.Height, ty, lineH, ClientSize.Height, Top);
            // 与测量同一高度（lineH）：再改高度会让墨迹偏移量变，居中就会差 1~2px
            TextRenderer.DrawText(g, _cue, Font,
                new Rectangle(0, ty, Math.Max(8, ClientSize.Width - 2), lineH),
                Theme.Weak, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }


        private static readonly System.Collections.Generic.HashSet<string> _cueDbgSeen =
            new System.Collections.Generic.HashSet<string>();

        /// <summary>诊断：仅当 NOM_DEBUG 指向文件时写入一次（CI 取证，正常运行零开销）。</summary>
        private static void CueDbg(string cue, Control rf, float center, int ikTop, int ikH, int ty, int lineH, int ctlH, int ctlTop)
        {
            try
            {
                string path = Environment.GetEnvironmentVariable("NOM_DEBUG");
                if (string.IsNullOrEmpty(path)) return;
                string key = cue + "|" + (rf == null ? -1 : rf.Height) + "|" + ikTop + "|" + ikH;
                if (!_cueDbgSeen.Add(key)) return;
                System.IO.File.AppendAllText(path, "CUEDBG cue=" + cue
                    + " rfH=" + (rf == null ? -1 : rf.Height)
                    + " rfClientH=" + (rf == null ? -1 : rf.ClientSize.Height)
                    + " ctlH=" + ctlH + " top=" + ctlTop
                    + " ikTop=" + ikTop + " ikH=" + ikH + " lineH=" + lineH
                    + " center=" + center.ToString("0.##") + " ty=" + ty + "\r\n");
            }
            catch { }
        }

        // ---------- 自管选区 ----------
        private int SelMin { get { return Math.Min(_selStart, _selEnd); } }
        private int SelMax { get { return Math.Max(_selStart, _selEnd); } }
        private bool HasSelection { get { return SelMax > SelMin; } }

        private void SetCaretOnly(int idx)
        {
            if (idx < 0) idx = 0;
            if (idx > TextLength) idx = TextLength;
            SendMessage(Handle, EM_SETSEL, (IntPtr)idx, (IntPtr)idx);
        }

        private int IndexAt(int x, int y)
        {
            int r = (int)SendMessage(Handle, EM_CHARFROMPOS, IntPtr.Zero, (IntPtr)((y << 16) | (x & 0xFFFF)));
            if (r < 0 || r > TextLength) r = TextLength;
            return r;
        }

        private int XOf(int idx)
        {
            if (idx <= 0) return 0;
            int i = Math.Min(idx, Math.Max(0, TextLength - 1));
            int r = (int)SendMessage(Handle, EM_POSFROMCHAR, (IntPtr)i, IntPtr.Zero);
            int x = r < 0 ? 0 : (r & 0xFFFF);
            if (idx > TextLength - 1 && TextLength > 0)
                x += TextRenderer.MeasureText(Text.Substring(TextLength - 1), Font,
                        new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            return x;
        }

        public void SelectRange(int start, int end)
        {
            _selStart = Math.Max(0, Math.Min(TextLength, start));
            _selEnd = Math.Max(0, Math.Min(TextLength, end));
            SetCaretOnly(_selEnd);
            Invalidate();
        }

        public new void SelectAll()
        {
            SelectRange(0, TextLength);
        }

        public void ClearSelection(int caret)
        {
            _selStart = _selEnd = _anchor = Math.Max(0, Math.Min(TextLength, caret));
            SetCaretOnly(_selStart);
            Invalidate();
        }

        private string CopyCandidate()
        {
            if (HasSelection) return Text.Substring(SelMin, SelMax - SelMin);
            return Text ?? "";
        }

        private void CopyToClipboard()
        {
            string v = CopyCandidate();
            if (string.IsNullOrEmpty(v)) return;
            Theme.CopyText(v, this);
        }

        // ---------- 绘制：只铺半透明主题青底，原生文字保留在上面 ----------
        private void DrawSelectionOn(Graphics g, Bitmap frame)
        {
            if (!HasSelection) return;
            int s0 = SelMin, e0 = SelMax;
            if (e0 > TextLength) e0 = TextLength;
            if (e0 <= s0) return;

            int x0 = XOf(s0), x1 = XOf(e0);
            if (x1 <= x0)
            {
                string sub0 = Text.Substring(s0, e0 - s0);
                x1 = x0 + TextRenderer.MeasureText(sub0, Font, new Size(int.MaxValue, int.MaxValue),
                        TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
            }
            if (x1 <= x0) return;

            // v1.5.39（用户：选区上端一直超出）：不再用「插入符 + 字体度量」推算文字位置——
            // 直接把刚由控件自己画好的这一帧（frame）当证据，在选中范围内扫出真实的字形上下沿，
            // 高亮块就贴在这条上下沿上（各让 1px）。字体、DPI、字号、边框全都不参与推算，必然对齐。
            int yTop = -1, yBot = -1;
            if (frame != null)
            {
                int xs = Math.Max(0, x0 - 1), xe = Math.Min(frame.Width - 1, x1 + 1);
                var rc = new Rectangle(xs, 0, Math.Max(1, xe - xs + 1), frame.Height);
                var data = frame.LockBits(rc, System.Drawing.Imaging.ImageLockMode.ReadOnly,
                                          System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try
                {
                    var buf = new byte[data.Stride * rc.Height];
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0, buf, 0, buf.Length);
                    for (int yy = 0; yy < rc.Height; yy++)
                    {
                        bool hit = false;
                        int off = yy * data.Stride;
                        for (int x = 0; x < rc.Width; x++)
                        {
                            byte bb = buf[off + x * 4], gg = buf[off + x * 4 + 1], rr = buf[off + x * 4 + 2];
                            if (rr < 150 && gg < 150 && bb < 150) { hit = true; break; }
                        }
                        if (hit) { if (yTop < 0) yTop = yy; yBot = yy; }
                    }
                }
                finally { frame.UnlockBits(data); }
            }

            int y, h;
            if (yTop >= 0)
            {
                y = Math.Max(0, yTop - 1);
                int bot = Math.Min(ClientSize.Height - 1, yBot + 1);
                h = Math.Max(4, bot - y + 1);
            }
            else
            {
                int lineH = Math.Max(1, Font.Height);
                y = Math.Max(0, CaretTop(lineH));
                h = Math.Min(ClientSize.Height - y, lineH);
            }

            using (var b = new SolidBrush(Color.FromArgb(64, Theme.Teal)))
                g.FillRectangle(b, new Rectangle(x0, y, x1 - x0, h));
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }
        [DllImport("user32.dll")]
        private static extern bool GetCaretPos(out POINT p);
        [DllImport("user32.dll")]
        private static extern bool HideCaret(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool ShowCaret(IntPtr hWnd);

        /// <summary>在刚打印出来的缓冲里找「系统高亮蓝」：范围大于十几个像素才算，避免误伤深色图标。</summary>
        private bool FindSystemHighlight(Bitmap bmp, out Rectangle rect)
        {
            rect = Rectangle.Empty;
            int w = bmp.Width, h = bmp.Height;
            if (w <= 0 || h <= 0) return false;
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, count = 0;
            try
            {
                int stride = data.Stride;
                var buf = new byte[Math.Abs(stride)];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * stride), buf, 0, buf.Length);
                    int run = 0;
                    for (int x = 0; x < w; x++)
                    {
                        int b = buf[x * 4], g = buf[x * 4 + 1], r = buf[x * 4 + 2];
                        // 只认「系统选中蓝」（#0078D7 一族）：蓝压过绿一大截，我们自己的青（g≥b）不算
                        bool hit = b > 180 && r < 90 && g > 80 && g < 175 && b - g > 40;
                        if (!hit) { run = 0; continue; }
                        run++;
                        // 关键（v1.5.45）：ClearType 的彩边是 1px 竖条，系统高亮是整块 —— 一行连续 20px 以上才算
                        if (run < 20) continue;
                        count++;
                        if (x < minX) minX = x; if (x > maxX) maxX = x;
                        if (y < minY) minY = y; if (y > maxY) maxY = y;
                    }
                }
            }
            finally { bmp.UnlockBits(data); }
            if (count < 40 || maxX < 0) return false;
            rect = Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
            return true;
        }

        /// <summary>
        /// 把一段（原生被画成系统蓝的）文字整行重画：底色 → 主题青条 → 原来的字色。
        /// 垂直方向以「原生自己那一行」为基准居中，重画后字不会跳位；水平方向按字符前缀宽度定位。
        /// </summary>
        private void RepaintRowOpaque(Graphics mg, Rectangle nativeRect)
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            int top = Math.Max(0, nativeRect.Top - 3);
            int bot = Math.Min(h, nativeRect.Bottom + 3);
            using (var b = new SolidBrush(BackColor))
                mg.FillRectangle(b, new Rectangle(0, top, w, Math.Max(1, bot - top)));

            var box = new Rectangle(1, Math.Max(0, nativeRect.Top), Math.Max(8, w - 2), Math.Max(1, nativeRect.Height));
            var ink = TextInk.Measure(Text, Font, box.Height);
            int bandTop = box.Y + Math.Max(0, (box.Height - ink.Height) / 2);
            int bandH = Math.Min(h - bandTop, Math.Max(1, ink.Height));
            int x0 = Math.Max(0, Math.Min(nativeRect.Left, nativeRect.Right));
            int x1 = Math.Min(w, Math.Max(nativeRect.Left, nativeRect.Right));
            if (x1 <= x0) { x0 = LeftOfIndex(Math.Max(0, SelMin)) + 1; x1 = LeftOfIndex(Math.Max(SelMin, SelMax)) + 1; }
            if (x1 <= x0) x1 = x0 + 4;
            using (var b = new SolidBrush(Color.FromArgb(64, Theme.Teal)))
                mg.FillRectangle(b, new Rectangle(x0, bandTop, Math.Max(1, x1 - x0), Math.Max(1, bandH)));
            TextInk.DrawCentered(mg, Text, Font, box, ForeColor, TextInk.Align.Left);

            // 诊断：为什么原生会画出系统蓝（EM_GETSEL 当时报的是什么）
            try
            {
                int raw = (int)SendMessage(Handle, EM_GETSEL, IntPtr.Zero, IntPtr.Zero);
                System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "toolbox_sel.log"),
                    string.Format("text=[{0}] nativeRect={1} EM_GETSEL={2}/{3} ourSel={4}/{5}\r\n",
                        Text, nativeRect, raw & 0xFFFF, (raw >> 16) & 0xFFFF, SelMin, SelMax));
            }
            catch { }
        }

        /// <summary>某个字符下标在控件里的左边界像素（按同字体同 flags 量前缀宽度）。</summary>
        private int LeftOfIndex(int index)
        {
            if (index <= 0 || string.IsNullOrEmpty(Text)) return 0;
            if (index > Text.Length) index = Text.Length;
            return TextRenderer.MeasureText(Text.Substring(0, index), Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
        }

        private void AbsorbNativeSelection()
        {
            try
            {
                int res = (int)SendMessage(Handle, EM_GETSEL, IntPtr.Zero, IntPtr.Zero);
                int ns = res & 0xFFFF, ne = (res >> 16) & 0xFFFF;
                if (ne > ns)
                {
                    _selStart = Math.Min(ns, TextLength);
                    _selEnd = Math.Min(ne, TextLength);
                    _anchor = _selStart;
                    SendMessage(Handle, EM_SETSEL, (IntPtr)_selEnd, (IntPtr)_selEnd);
                }
            }
            catch { }
        }

        private void RepaintNow()
        {
            Invalidate();
            Update();      // 立即出帧：拖动时不会出现「字先动、高亮后到」的一帧
        }

        /// <summary>这一行的行顶（客户区坐标）：有焦点时直接用插入符位置，否则按行高居中兜底。</summary>
        private int CaretTop(int lineH)
        {
            POINT p;
            if (Focused && GetCaretPos(out p) && p.Y >= 0 && p.Y + lineH <= ClientSize.Height + lineH)
                return p.Y;
            return Math.Max(0, (ClientSize.Height - lineH) / 2);
        }

        /// <summary>
        /// 自管 WM_PAINT：先让控件把整框画进内存位图（WM_PRINTCLIENT），补上主题青选区，
        /// 再一次性贴到屏幕。这样拖动选的时候不会出现「系统先画一遍、我再盖一层」的双重刷新。
        /// </summary>
        private void PaintBuffered()
        {
            PAINTSTRUCT ps;
            IntPtr hdc = BeginPaint(Handle, out ps);
            try
            {
                int w = ClientSize.Width, h = ClientSize.Height;
                if (w <= 0 || h <= 0) return;
                // v1.5.41（用户：点进数值框整串还是系统蓝）：原生选区的来源不止 EM_SETSEL（Tab 进框、
                // 内部 SetSel、双击选词都绕过消息），所以干脆在每次自绘前用 EM_GETSEL 把原生选区读出来、
                // 转成我们自己的状态，再把原生选区收成折叠插入符——系统那一层就再也没有蓝块可画，只剩我们这层青。
                AbsorbNativeSelection();
                // v1.5.39（用户：拖动选数值时还闪、提示字像重影）：位图必须是 32bppRgb（无 alpha）。
                // 用带 alpha 的位图时 GDI 画出来的字形像素 alpha=0，贴到屏幕上是「半透明叠加」，
                // 上一帧的旧像素会透出来→看着既像重影又像闪。改无 alpha 位图 + 先铺底色，贴图一律不透明。
                using (var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                {
                    using (var mg = Graphics.FromImage(bmp))
                    {
                        mg.Clear(BackColor);
                        IntPtr mdc = mg.GetHdc();
                        try
                        {
                            SendMessage(Handle, WM_PRINTCLIENT, mdc, (IntPtr)(PRF_CLIENT | PRF_ERASEBKGND));
                        }
                        finally { mg.ReleaseHdc(mdc); }
                        // v1.5.43（用户：文字是上下居中的，选中蓝色为什么不居中、为什么还是系统蓝）：
                        // 系统蓝根本不是「消息」造成的——它是 EDIT 在自己那一帧里画的（WM_SETTEXT 会顺手全选、
                        // 原生 SetSel、双击选词都算），EM_GETSEL/EM_SETSEL 那套只能事后补救，救不干净。
                        // 这里改成「看结果」：缓冲里如果出现了系统高亮色，就把那一整行按我们的规矩重画——
                        // 底、青条、自己的字一起上，蓝块和反白字一次全没。
                        Rectangle blueRect;
                        if (FindSystemHighlight(bmp, out blueRect))
                        {
                            try { SendMessage(Handle, EM_SETSEL, (IntPtr)TextLength, (IntPtr)TextLength); } catch { }
                            RepaintRowOpaque(mg, blueRect);
                        }
                        else DrawSelectionOn(mg, bmp);
                    }
                    using (var g = Graphics.FromHdc(hdc))
                        g.DrawImageUnscaled(bmp, 0, 0);
                }
            }
            catch { }
            finally { EndPaint(Handle, ref ps); }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            SyncCue();
            if (_selEnd > TextLength) _selEnd = TextLength;
            if (_selStart > TextLength) _selStart = TextLength;
            Invalidate();
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            SyncCue();
            _fresh = TextLength > 0;
            _freshText = Text;
            ClearSelection(TextLength);
        }

        protected override void OnLeave(EventArgs e)
        {
            _fresh = false;
            ClearSelection(TextLength);
            base.OnLeave(e);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (_fresh && e.KeyChar >= ' ')
            {
                _fresh = false;
                if (Text == _freshText) { Text = ""; }
            }
            if (e.KeyChar >= ' ' && HasSelection)
            {
                int s = SelMin, len = SelMax - SelMin;
                Text = Text.Remove(s, len);
                _selStart = _selEnd = _anchor = s;
                SetCaretOnly(s);
            }
            base.OnKeyPress(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (!Focused) Focus();
            int idx = IndexAt(e.X, e.Y);
            _dragging = true;
            _anchor = idx;
            _selStart = _selEnd = idx;
            SetCaretOnly(idx);
            HideCaret(Handle);   // 拖选期间藏掉原生插入符（它自己会闪，是「还在闪」的直接来源）
            RepaintNow();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;
            int idx = IndexAt(e.X, e.Y);
            if (idx == _selEnd) return;     // 位置没变就别重画（高频重画本身就会看着闪）
            _selStart = _anchor;
            _selEnd = idx;
            SetCaretOnly(idx);
            RepaintNow();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            ShowCaret(Handle);
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left) return;
            SelectRange(0, TextLength);   // 数值框：双击=全选（方便整体替换/复制）
        }

        /// <summary>处理「会牵动选区」的按键；返回 true 表示已接管（不要再交给原生）。</summary>
        private bool HandleSelectionKey(int key, bool shift, bool ctrl)
        {
            int caret = _selEnd;
            if (ctrl && key == 0x41) { SelectRange(0, TextLength); return true; }          // Ctrl+A
            if (ctrl && (key == 0x43 || key == 0x58)) { CopyToClipboard(); return true; }   // Ctrl+C / Ctrl+X

            int target = -1;
            if (key == 0x25) target = Math.Max(0, (HasSelection && !shift) ? SelMin : caret - 1);   // ←
            else if (key == 0x27) target = Math.Min(TextLength, (HasSelection && !shift) ? SelMax : caret + 1);  // →
            else if (key == 0x24) target = 0;                                                        // Home
            else if (key == 0x23) target = TextLength;                                               // End
            if (target >= 0)
            {
                if (shift)
                {
                    if (!HasSelection) _anchor = caret;
                    _selStart = _anchor;
                    _selEnd = target;
                }
                else
                {
                    _selStart = _selEnd = _anchor = target;
                }
                SetCaretOnly(target);
                Invalidate();
                return true;
            }

            if ((key == 0x08 || key == 0x2E) && HasSelection)   // Backspace / Delete
            {
                int st = SelMin, len = SelMax - SelMin;
                Text = Text.Remove(st, len);
                _selStart = _selEnd = _anchor = st;
                SetCaretOnly(st);
                Invalidate();
                return true;
            }
            return false;
        }

        /// <summary>
        /// v1.5.34 起：原生选区一次都不产生（单行 TextBox 的选区色是系统 Highlight，改不了）。
        /// 右键点一下 = 复制（有选区复制选区，没有就复制整值），不弹系统菜单。
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            const int WM_KEYDOWN = 0x0100, WM_MOUSEMOVE = 0x0200, WM_RBUTTONDOWN = 0x0204, WM_CONTEXTMENU = 0x007B,
                        WM_PAINT = 0x000F, WM_ERASEBKGND = 0x0014;
            const int WM_LBUTTONDBLCLK = 0x0203;

            if (m.Msg == WM_LBUTTONDBLCLK) { return; }   // 交给 OnMouseDoubleClick 自己处理

            // v1.5.41（用户：填入的数值整块是系统蓝、位置还错位）：代码里的 SelectAll / EM_SETSEL 会走原生选区，
            // 那是系统蓝而且高度按字体行盒算、和字形对不上。这里把 EM_SETSEL 拦下来转成自管选区，
            // 原生只留一个折叠插入符——于是任何来源的选中都统一是我们那层半透明主题青。
            if (m.Msg == EM_SETSEL)
            {
                long a1 = m.WParam.ToInt64(), b1 = m.LParam.ToInt64();
                if (a1 == 0 && b1 == -1)
                {
                    _anchor = 0; _selStart = 0; _selEnd = TextLength;
                    SetCaretOnly(TextLength);
                    RepaintNow();
                    return;
                }
                if (a1 >= 0 && b1 > a1)
                {
                    int s1 = (int)Math.Min(a1, TextLength), e1 = (int)Math.Min(b1, TextLength);
                    _anchor = s1; _selStart = s1; _selEnd = e1;
                    SetCaretOnly(e1);
                    RepaintNow();
                    return;
                }
                // 折叠/清除：只让原生定位插入符，别动我们自己的选区状态（拖选过程中会反复发折叠消息）
            }
            if (m.Msg == WM_ERASEBKGND) { m.Result = (IntPtr)1; return; }   // 自己整块重画，不让系统先擦白（拖动闪动的主因）
            if (m.Msg == WM_PAINT) { PaintBuffered(); return; }   // v1.5.36：内存位图一次成画，拖动选区不再闪
            if (m.Msg == WM_MOUSEMOVE && (ModifierKeys & Keys.LButton) != 0)
            {
                // 拖选自己算：交给原生就会拉出系统蓝的选区
                int lp0 = m.LParam.ToInt32();
                if (_dragging)
                {
                    int idx0 = IndexAt((short)(lp0 & 0xFFFF), (short)((lp0 >> 16) & 0xFFFF));
                    if (idx0 != _selEnd)
                    {
                        _selStart = _anchor;
                        _selEnd = idx0;
                        SetCaretOnly(idx0);
                        RepaintNow();
                    }
                }
                return;
            }
            if (m.Msg == WM_CONTEXTMENU) return;
            if (m.Msg == WM_RBUTTONDOWN)
            {
                if (!Focused) Focus();
                CopyToClipboard();
                return;
            }
            if (m.Msg == WM_KEYDOWN)
            {
                int key = m.WParam.ToInt32();
                // 先接管会牵动选区的键（否则原生一选就是系统蓝）
                if (HandleSelectionKey(key, (ModifierKeys & Keys.Shift) != 0, (ModifierKeys & Keys.Control) != 0))
                    return;
            }
            base.WndProc(ref m);
        }
    }

    /// <summary>
    /// v1.5.34（用户：整个软件所有下拉框都要能用鼠标滚轮切换）：
    /// WinForms 的 WM_MOUSEWHEEL 只发给有焦点的控件，滚到别的下拉框上没反应。
    /// 这里装一个全局消息过滤器：滚轮落在哪个下拉框上，就直接让它的选中项上一个/下一个，
    /// 并把消息吞掉（避免连带滚动外层滚动条）。展开着的下拉列表交给系统原生滚动。
    /// </summary>
    public class ComboWheelFilter : IMessageFilter
    {
        private static System.Collections.Generic.IEnumerable<Control> Walk(Control c)
        {
            foreach (Control ch in c.Controls)
            {
                yield return ch;
                foreach (var g in Walk(ch)) yield return g;
            }
        }

        // 按屏幕坐标在窗体内找最贴合的可见下拉框（比 WindowFromPoint 稳，缩放/自绘壳都不影响）
        private static ComboBox HitCombo(Point screen)
        {
            ComboBox best = null;
            int bestArea = int.MaxValue;
            foreach (Form f in Application.OpenForms)
            {
                if (f == null || !f.Visible) continue;
                foreach (var c in Walk(f))
                {
                    var cb = c as ComboBox;
                    if (cb == null || !cb.Visible || !cb.Enabled || cb.DroppedDown || cb.Items.Count <= 1) continue;
                    var r = cb.RectangleToScreen(cb.ClientRectangle);
                    if (!r.Contains(screen)) continue;
                    int area = r.Width * r.Height;
                    if (area < bestArea) { bestArea = area; best = cb; }
                }
            }
            return best;
        }

        public bool PreFilterMessage(ref Message m)
        {
            const int WM_MOUSEWHEEL = 0x020A;
            if (m.Msg != WM_MOUSEWHEEL) return false;
            try
            {
                // 滚轮消息的 lParam 自带「鼠标所在的屏幕坐标」，比 Cursor.Position 可靠
                int lp = m.LParam.ToInt32();
                var pt = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
                if (pt.X == 0 && pt.Y == 0) pt = Cursor.Position;
                var cb = HitCombo(pt);
                if (cb == null) return false;
                int delta = (short)((long)m.WParam >> 16);
                int idx = cb.SelectedIndex + (delta > 0 ? -1 : 1);   // 上滚=上一个，下滚=下一个
                if (idx < 0) idx = 0;
                if (idx > cb.Items.Count - 1) idx = cb.Items.Count - 1;
                if (idx != cb.SelectedIndex)
                {
                    cb.SelectedIndex = idx;
                    cb.Invalidate();
                }
                return true;
            }
            catch { return false; }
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
            if (c is ComboCap) return;
            if (c.GetType().Name == "NominalField") return;           // 公称尺寸自绘控件内部编辑框有精确基线，跳过
            if (c is TextBox || c is ComboBox || c is NumericUpDown) { list.Add(c); return; }
            foreach (Control ch in c.Controls) Collect(ch, list);
        }

        /// <summary>按给定矩形直接建壳（质量页等需要精确网格的行用它，避免"按中心补齐"造成 2px 漂移）。</summary>
        /// <summary>下拉框的系统最小高度（字号越大越高），壳高不足时按它抬壳，避免 HWND 压掉外框底边。</summary>
        private static int NeedH(Control c, int designH)
        {
            int h = Math.Max(designH, RoundFrame.FieldH);
            var cb = c as ComboBox;
            if (cb != null)
            {
                try { if (cb.PreferredHeight + 2 > h) h = cb.PreferredHeight + 2; } catch { }
            }
            return h;
        }

        public static RoundFrame WrapField(Control c, Rectangle rect)
        {
            var frame = new RoundFrame
            {
                Location = rect.Location,
                Size = new Size(rect.Width, NeedH(c, rect.Height))
            };
            Prepare(c);
            frame.Controls.Add(c);
            frame.AttachField(c, c is ComboBox);
            return frame;
        }

        private static void Prepare(Control c)
        {
            c.Dock = DockStyle.None;
            c.Margin = new Padding(0);
            if (c is TextBox tb) tb.BorderStyle = BorderStyle.None;
            else if (c is NumericUpDown nud) nud.BorderStyle = BorderStyle.None;
            var cb = c as ComboBox;
            if (cb != null)
            {
                cb.FlatStyle = FlatStyle.Flat;
                cb.IntegralHeight = false;      // 不解除则 Height 被 ItemHeight 压回 ~24
                // v1.5.31 fix7：撤销 FlatCombo（ItemHeight=24 会把 ComboBox 首选高度撑大，
                // 导致外壳 NeedH 变高、底边被裁，出现「下拉框底部分界缺失」）。
                // 列表项自绘仍由 AttachField → DrawComboItem 负责（选中项主题青，无系统蓝）。
            }
        }

        private static void Wrap(Control c)
        {
            try
            {
                if (c.Parent == null || c.Parent is RoundFrame) return;
                var parent = c.Parent;
                int idx = parent.Controls.GetChildIndex(c);
                // 先记录原停靠方式，再 Prepare（Prepare 会把 Dock 置 None，否则所有控件都会被当成绝对定位）
                var originalDock = c.Dock;
                var originalBounds = c.Bounds;
                Prepare(c);

                int stdH = RoundFrame.FieldH;
                bool absolute = originalDock == DockStyle.None;
                RoundFrame frame;
                if (absolute)
                {
                    // 绝对定位：保持设计 Top（控件高度可能被系统压到 23~28），壳高统一 30
                    frame = WrapField(c, new Rectangle(originalBounds.X, originalBounds.Y, originalBounds.Width, Math.Max(originalBounds.Height, stdH)));
                }
                else
                {
                    var dock = originalDock;
                    frame = new RoundFrame
                    {
                        Dock = dock,
                        Anchor = c.Anchor,
                        Margin = c.Margin,
                        Size = new Size(c.Width, NeedH(c, Math.Max(c.Height, stdH)))
                    };
                    frame.Controls.Add(c);
                    frame.AttachField(c, c is ComboBox);
                }

                parent.Controls.Remove(c);
                parent.Controls.Add(frame);
                parent.Controls.SetChildIndex(frame, idx);
            }
            catch { }
        }
    }

    /// <summary>
    /// 文字墨迹测量（v1.5.15）：GDI 的 TextRenderer 只能给出「行盒高度」（含上下行距），
    /// 拿它做居中对小写字（mm / cm）会天然偏低 1–2px，这就是「单位框的字一直没上下居中」的根因。
    /// 这里把字符串画进一张临时位图，扫描真实墨迹的上下边界并缓存，按墨迹几何居中——
    /// 每根字符串都在自己的盒子里像素级居中，不再受字体上下行距影响。
    /// </summary>
    internal static class TextInk
    {
        internal struct Box
        {
            public int Top;     // 墨迹相对「给定盒高矩形顶部」的偏移
            public int Height;  // 墨迹高度
        }

        private static readonly System.Collections.Generic.Dictionary<string, Box> _cache =
            new System.Collections.Generic.Dictionary<string, Box>();

        /// <summary>
        /// 在「与真实绘制完全相同的矩形高度 + 相同 flags」下量墨迹位置。
        /// 必须带 boxH：TextRenderer 往矩形里绘制时会插入自己的上下内边距，
        /// 只有同高矩形、同 flags 量出来的偏移才与真实绘制一致（否则会整体偏移几个像素、被底部裁掉）。
        /// </summary>
        /// <summary>
        /// v1.5.38（用户：多处文字上下方向没有居中）：TextRenderer 的 VerticalCenter 是按「行盒」居中，
        /// 行盒上下留白不等（CJK 与西文、数字各不同），落到像素上就整体偏 1~3px。
        /// 这里统一改成「按墨迹居中」：先量真实墨迹，再把绘制起点压到 (盒高 - 墨迹高)/2 上。
        /// </summary>
        public enum Align { Left, Center, Right }

        /// <summary>
        /// v1.5.39：在「带缩放/平移变换」的画布上按真实字形墨迹居中（TextRenderer 不吃变换，这里走字形路径）。
        /// 结果卡、矩阵这些父容器整体缩放的地方必须用这个，否则行盒居中永远差 1~3px。
        /// </summary>
        public static void DrawInkPath(Graphics g, string text, Font f, Color color, RectangleF rect,
                                       Align align = Align.Center, float leftPad = 0f)
        {
            if (string.IsNullOrEmpty(text) || rect.Width <= 0 || rect.Height <= 0) return;
            float px = f.Unit == GraphicsUnit.Pixel ? f.Size : f.SizeInPoints * 96f / 72f;
            float lineH = px * 1.22f;
            var lines = text.Split('\n');
            using (var path = new GraphicsPath())
            {
                for (int i = 0; i < lines.Length; i++)
                    path.AddString(lines[i], f.FontFamily, (int)f.Style, px,
                                   new PointF(0, i * lineH), StringFormat.GenericTypographic);
                var bb = path.GetBounds();
                float x = align == Align.Center ? rect.X + (rect.Width - bb.Width) / 2f - bb.X
                        : align == Align.Right ? rect.Right - bb.Right
                        : rect.X + leftPad - bb.X;
                float y = rect.Y + (rect.Height - bb.Height) / 2f - bb.Y;
                using (var m = new Matrix(1, 0, 0, 1, x, y))
                    path.Transform(m);
                using (var b = new SolidBrush(color))
                    g.FillPath(b, path);
            }
        }

        public static void DrawCentered(Graphics g, string text, Font f, Rectangle rect, Color color,
                                        Align align = Align.Center, int leftPad = 0, int rightPad = 0)
        {
            if (string.IsNullOrEmpty(text) || rect.Height <= 0) return;
            // v1.5.39 关键（用户：滚动后列表里的规格全没了）：TextRenderer 走的是 GDI，**不吃 Graphics 的变换**。
            // 滚动列表是 g.TranslateTransform(0,-scroll) 画的——图元（图标/线）跟着滚，文字却按未滚动坐标画到视野外，
            // 于是「有图标、没文字」。这里按当前变换把矩形换算过去：纯平移直接挪矩形（保持清晰），
            // 带缩放的交回字形路径（见 DrawInkPath）。
            var m = g.Transform;
            float sx = m.Elements[0], sy = m.Elements[3], shx = m.Elements[1], shy = m.Elements[2];
            bool pureShift = Math.Abs(sx - 1f) < 0.001f && Math.Abs(sy - 1f) < 0.001f &&
                             Math.Abs(shx) < 0.001f && Math.Abs(shy) < 0.001f;
            if (!pureShift)
            {
                DrawInkPath(g, text, f, color, new RectangleF(rect.X + leftPad, rect.Y,
                    Math.Max(8, rect.Width - leftPad - rightPad), rect.Height), align);
                return;
            }

            int dx = (int)Math.Round(m.Elements[4]), dy = (int)Math.Round(m.Elements[5]);
            var ik = Measure(text, f, rect.Height);
            int ty = rect.Y + (int)Math.Round((rect.Height - ik.Height) / 2.0) - ik.Top + dy;
            // 绘制矩形的「高度」必须和测量时用的高度一致，否则 TextRenderer 按新高度重排版，居中会恒定偏 1~2px
            var r = new Rectangle(rect.X + leftPad + dx, ty,
                                  Math.Max(8, rect.Width - leftPad - rightPad), rect.Height);
            TextRenderer.DrawText(g, text, f, r, color,
                (align == Align.Center ? TextFormatFlags.HorizontalCenter
                 : align == Align.Right ? TextFormatFlags.Right : TextFormatFlags.Left) |
                TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        public static Box Measure(string text, Font f, int boxH)
        {
            if (string.IsNullOrEmpty(text) || boxH <= 0) return new Box { Top = 0, Height = 0 };
            string key = text + "|" + f.FontFamily.Name + "|" + f.SizeInPoints.ToString("0.##") + "|" + (int)f.Style + "|" + boxH;
            Box b;
            if (_cache.TryGetValue(key, out b)) return b;

            int w = Math.Max(16, TextRenderer.MeasureText(text, f).Width + 20);
            using (var bmp = new Bitmap(w, boxH + 8))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    TextRenderer.DrawText(g, text, f, new Rectangle(0, 0, w, boxH), Color.Black,
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding |
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }
                int first = -1, last = -1;
                for (int y = 0; y < boxH; y++)
                {
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        var c = bmp.GetPixel(x, y);
                        if (c.R < 160 && c.G < 160 && c.B < 160)
                        {
                            if (first < 0) first = y;
                            last = y;
                            break;
                        }
                    }
                }
                if (first < 0) { first = 0; last = boxH - 1; }
                b = new Box { Top = first, Height = last - first + 1 };
            }
            _cache[key] = b;
            return b;
        }
    }

    /// <summary>
    /// 下拉框右侧箭头覆盖层：原生 ComboBox 的箭头块是系统绘制的浅灰方块（方角、无法设圆角），
    /// 这里用一层白底覆盖层把它盖住，改画与全站一致的细箭头；点击覆盖层直接展开下拉。
    /// </summary>
    public class ComboCap : Control
    {
        private readonly ComboBox _cb;
        private bool _hover;
        private bool _down;
        /// <summary>右侧留给箭头的宽度（文字区右缘 = Width - CapTextRight）。</summary>
        private const int CapTextRight = 26;

        public ComboCap(ComboBox cb)
        {
            _cb = cb;
            Cursor = Cursors.Hand;
            BackColor = Color.White;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            if (cb != null)
            {
                cb.EnabledChanged += (s, e) => Invalidate();
                cb.SelectedIndexChanged += (s, e) => Invalidate();   // 选中项变化→重画自绘文字
                cb.TextChanged += (s, e) => Invalidate();
                cb.DropDown += (s, e) => { _down = true; Invalidate(); };
                cb.DropDownClosed += (s, e) => { _down = false; Invalidate(); };
                // v1.5.38（用户：多处下拉框异常）：键盘 F4 / Alt+↓ 仍会把系统下拉拉出来（带系统蓝边、字发虚），
                // 这里把这几类按键吃掉，统一改弹自绘卡片。
                cb.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.F4 || (e.Alt && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)))
                    {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        CardDropDown.Toggle(cb, Parent != null ? Parent.Width : cb.Width);
                    }
                };
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            bool en = _cb != null && _cb.Enabled;
            using (var b = new SolidBrush(_hover && en ? Color.FromArgb(0xF4, 0xF7, 0xF7) : Color.White))
                g.FillRectangle(b, ClientRectangle);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            // v1.5.13：盖子改为覆盖整个下拉框（不再只盖箭头），选中项文字由这里自绘，
            // 从而能精确垂直居中——原生 ComboBox 的字是系统画的，固定偏上 1–3px，改布局无法纠正。
            string sel = _cb == null ? "" : (_cb.GetItemText(_cb.SelectedItem) ?? "");
            if (sel.Length == 0 && _cb != null) sel = _cb.Text;
            if (sel.Length > 0)
            {
                Color tf = en ? Theme.Ink : Theme.CardLineStrong;
                // v1.5.15：按「墨迹上下边界」居中（不是按行盒）。mm/cm 这类小写字若按行盒居中会偏低 1–2px，
                // 这正是用户反复反馈“单位文字没有上下居中”的根因；这里用实测墨迹把每条字符串钉在盒子正中。
                var ik = TextInk.Measure(sel, _cb.Font, Height);
                int ty = (Height - ik.Height) / 2 - ik.Top;
                // 矩形高度必须与测量时一致（TextRenderer 会按矩形高度加压、且会裁剪），
                // 否则实测偏移对不上、小写字的下伸部（g 的尾巴）会被切掉。
                var tr = new Rectangle(14, ty, Math.Max(6, Width - CapTextRight - 6), Height);
                TextRenderer.DrawText(g, sel, _cb.Font, tr, tf,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                    TextFormatFlags.EndEllipsis);
            }

            float cx = Width - 13f + 0.5f;
            float cy = Height / 2f + 0.5f;
            Color c = !en ? Theme.CardLineStrong : (_hover || _down ? Theme.TealDark : Theme.Ink3);
            using (var p = new Pen(c, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[]
                {
                    new PointF(cx - 3.5f, cy - 1.8f),
                    new PointF(cx, cy + 1.8f),
                    new PointF(cx + 3.5f, cy - 1.8f)
                });

            // v1.5.11：本控件压在圆角外壳右端，白底会把外壳右边框和右侧两个 R 角盖掉，
            // 这里用外壳的同一几何在本控件坐标系里补画一遍（不做变换，靠控件自身裁剪），
            // 右侧圆角就不会"断口、中间缺一块"。
            var rf = Parent as RoundFrame;
            if (rf != null && rf.Width > 0 && rf.Height > 0)
            {
                float fx = -Left, fy = -Top;
                var frect = new RectangleF(fx + 0.5f, fy + 0.5f,
                                           Math.Max(0, rf.Width - 1), Math.Max(0, rf.Height - 1));
                int fr = rf.EffectiveRadius;
                using (var pen = new Pen(rf.BorderColor, Math.Max(1, rf.BorderSize)))
                {
                    if (fr <= 0)
                    {
                        g.DrawLine(pen, fx + rf.Width - 0.5f, fy + 1, fx + rf.Width - 0.5f, fy + rf.Height - 1);
                    }
                    else
                    {
                        using (var path = Glyph.RoundedRect(frect, fr))
                            g.DrawPath(pen, path);
                    }
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_cb == null || !_cb.Enabled) return;
            _cb.Focus();
            // v1.5.36（用户：下拉要有卡片感、去掉系统蓝边）：改弹自绘卡片面板，不再用系统下拉窗
            CardDropDown.Toggle(_cb, Parent != null ? Parent.Width : Width);
        }
    }
}
