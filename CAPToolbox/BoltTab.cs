using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// 螺栓查询（主选项卡）：内六角圆柱头螺钉规格表，列与用户提供表格完全一致（7 列，不额外增列）。
    /// 数据：GB/T 70.1—2008（等同 ISO 4762）+ DIN 912（M18 / M22 / M27 仅 DIN 912 有）。
    /// 版式沿用全站语言：Teal 图标 + 粗体标题 + 白卡 + 1px 发丝边 + 底部温馨提示条；
    /// 表头为「中文名 / 代号」两行，每格独立成块（不做合并单元格）；表格外框圆角跟随全局直角 / 圆角开关。
    /// </summary>
    public class BoltTab : UserControl
    {
        private TipBar _tip;
        private BoltTableBox _table;

        public BoltTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            BuildUi();
        }

        /// <summary>一行规格：d1 / 头部直径 dk max 不滚花 / 滚花 / 头部厚度 k max / 内六角对边 s / 内六角深度 t min / 螺纹长度 b（参考）。</summary>
        internal sealed class Row
        {
            public string D, DkMax, DkKnurl, K, S, T, B;
            public Row(string d, string dkMax, string knurl, string k, string s, string t, string b)
            { D = d; DkMax = dkMax; DkKnurl = knurl; K = k; S = s; T = t; B = b; }
        }

        // 单位 mm；b 为「参考」螺纹长度（GB/T 70.1 表中给出值，随公称长度分档）。
        private static readonly Row[] Data =
        {
            new Row("M1.6", "3.00",  "3.14",  "1.6",  "1.5",  "0.7",  "15"),
            new Row("M2",   "3.80",  "3.98",  "2.0",  "1.5",  "1.0",  "16"),
            new Row("M2.5", "4.50",  "4.68",  "2.5",  "2.0",  "1.1",  "17"),
            new Row("M3",   "5.50",  "5.68",  "3.0",  "2.5",  "1.3",  "18"),
            new Row("M4",   "7.00",  "7.22",  "4.0",  "3.0",  "2.0",  "20"),
            new Row("M5",   "8.50",  "8.72",  "5.0",  "4.0",  "2.5",  "22"),
            new Row("M6",   "10.00", "10.22", "6.0",  "5.0",  "3.0",  "24"),
            new Row("M8",   "13.00", "13.27", "8.0",  "6.0",  "4.0",  "28"),
            new Row("M10",  "16.00", "16.27", "10.0", "8.0",  "5.0",  "32"),
            new Row("M12",  "18.00", "18.27", "12.0", "10.0", "6.0",  "36"),
            new Row("M14",  "21.00", "21.33", "14.0", "12.0", "7.0",  "40"),
            new Row("M16",  "24.00", "24.33", "16.0", "14.0", "8.0",  "44"),
            new Row("M18",  "27.00", "27.33", "18.0", "14.0", "9.0",  "48"),
            new Row("M20",  "30.00", "30.33", "20.0", "17.0", "10.0", "52"),
            new Row("M22",  "33.00", "33.39", "22.0", "17.0", "11.0", "56"),
            new Row("M24",  "36.00", "36.39", "24.0", "19.0", "12.0", "60"),
            new Row("M27",  "40.00", "40.39", "27.0", "19.0", "13.5", "66"),
            new Row("M30",  "45.00", "45.39", "30.0", "22.0", "15.5", "72"),
            new Row("M36",  "54.00", "54.46", "36.0", "27.0", "19.0", "84"),
        };

        private void BuildUi()
        {
            _tip = new TipBar
            {
                CardStyle = true, Height = 40,
                Text = "温馨提示：数据取自 GB/T 70.1—2008（内六角圆柱头螺钉，等同 ISO 4762）与 DIN 912，M18 / M22 / M27 为 DIN 912 规格。b 为参考螺纹长度，随公称长度分档；加工前请以现行标准与图纸复核。"
            };
            _tip.Margin = new Padding(0, 14, 0, 0);

            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };

            // ---- 顶部标题行 ----
            var head = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.PageBg, Margin = new Padding(0, 0, 0, 8) };
            var ico = new PictureBox
            {
                Left = 0, Top = 6, Width = 28, Height = 28, SizeMode = PictureBoxSizeMode.StretchImage,
                Image = Glyph.Make(GlyphKind.Bolt, Theme.TealDark, 28, 1.7f)
            };
            var title = new Label
            {
                Text = "内六角螺栓规格表", Left = 38, Top = 5, AutoSize = true,
                Font = Theme.F(15.75f, FontStyle.Bold), ForeColor = Theme.Ink
            };
            var sub = new Label
            {
                Text = "GB/T 70.1—2008 / DIN 912　·　单位 mm　·　共 19 种规格 M1.6 – M36",
                Left = 200, Top = 13, AutoSize = true, Font = Theme.F(10f), ForeColor = Theme.Sub
            };
            head.Controls.Add(ico); head.Controls.Add(title); head.Controls.Add(sub);
            // 副标题紧贴标题右缘（不写死 Left，避免不同 DPI / 字号下压字）
            head.Layout += (s2, e2) => { sub.Left = 38 + title.Width + 16; };

            // ---- 表格卡片 ----
            var card = new RoundPanel
            {
                Dock = DockStyle.Fill, FillColor = Color.White, BorderColor = Theme.CardLine, Radius = -1,
                Padding = new Padding(14, 12, 14, 12)
            };

            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
            var thinBar = new ScrollThinBar { Target = scroll };
            _table = new BoltTableBox(Data) { Left = 0, Top = 0 };
            scroll.Controls.Add(_table);
            card.Controls.Add(scroll);
            card.Controls.Add(thinBar);
            thinBar.BringToFront();
            card.Resize += (s, e) =>
            {
                _table.FitWidth(scroll.ClientSize.Width - 1);
                thinBar.Bounds = new Rectangle(Math.Max(0, card.ClientSize.Width - thinBar.Width - 6), 8, thinBar.Width, Math.Max(0, card.ClientSize.Height - 16));
                thinBar.BringToFront();
            };

            // 停靠顺序：Fill 先加，Top 后加
            wrap.Controls.Add(card);
            wrap.Controls.Add(head);
            Controls.Add(wrap);
            Controls.Add(_tip);
        }
    }

    /// <summary>
    /// 规格表：两行表头（中文名 / 代号），每格独立成块、全网格发丝线；斑马行 + 行悬停高亮。
    /// 外框圆角实时读取 Theme.CornerRadius（直角 0 / 圆角 6），与卡片、按钮同源。
    /// </summary>
    internal class BoltTableBox : Control
    {
        private readonly BoltTab.Row[] _rows;
        // 列宽权重（最小宽度）：d1 / dk max 不滚花 / dk max 滚花 / k max / s / t min / b
        private static readonly int[] WMin = { 108, 172, 158, 158, 148, 158, 178 };
        private int[] _w = (int[])WMin.Clone();

        private static readonly string[] HeadCn = { "规格", "头部直径", "头部直径", "头部厚度", "内六角对边", "内六角深度", "螺纹长度" };
        private static readonly string[] HeadEn = { "d1", "dk max　不滚花", "dk max　滚花", "k max", "s", "t min", "b（参考）" };

        private const int HeadCnH = 28, HeadEnH = 24, RowH = 27;
        private int _hover = -1;

        public BoltTableBox(BoltTab.Row[] rows)
        {
            _rows = rows;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Width = TotalW;
            Height = TotalH;
        }

        private int HeadH => HeadCnH + HeadEnH;
        private int TotalH => HeadH + _rows.Length * RowH + 1;

        private int TotalW
        {
            get { int w = 0; foreach (int x in _w) w += x; return w; }
        }

        private int ColX(int i)
        {
            int x = 0;
            for (int k = 0; k < i; k++) x += _w[k];
            return x;
        }

        /// <summary>设置页切直角 / 圆角后调用：半径在 OnPaint 实时读取，仅需重绘。</summary>
        public void RefreshRadius()
        {
            Invalidate();
        }

        /// <summary>按可用宽度铺满：不足最小宽时保持最小宽（外层出现横向滚动），富余按权重等比分配。</summary>
        public void FitWidth(int avail)
        {
            int sum = 0; foreach (int x in WMin) sum += x;
            int extra = Math.Max(0, avail - sum);
            for (int i = 0; i < WMin.Length; i++)
                _w[i] = WMin[i] + extra * WMin[i] / sum;
            Width = TotalW;
            Height = TotalH;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = RowAt(e.Y);
            if (i != _hover) { _hover = i; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }

        private int RowAt(int y)
        {
            if (y < HeadH) return -1;
            int i = (y - HeadH) / RowH;
            return i >= 0 && i < _rows.Length ? i : -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int W = TotalW, H = TotalH;
            g.Clear(Color.White);

            int r = Theme.CornerRadius;   // 直角 0 / 圆角 6，与卡片同源
            var frame = new RectangleF(0.5f, 0.5f, Math.Max(0, W - 1), Math.Max(0, H - 1));
            using (var outer = r > 0 ? BandMapBox.RoundRect(frame, r) : null)
            {
                // 内容裁剪进外框形状：圆角时表头底色 / 斑马行的四角被弧线裁掉，不会溢出
                var oldClip = g.Clip;
                if (outer != null) g.SetClip(outer, CombineMode.Intersect);

                using (var hb = new SolidBrush(Theme.ColHeadBg))
                    g.FillRectangle(hb, 0, 0, W, HeadH);

                for (int i = 0; i < _rows.Length; i++)
                {
                    var rr = new Rectangle(1, HeadH + i * RowH, W - 2, RowH);
                    if (i == _hover)
                    {
                        using (var b = new SolidBrush(Theme.TealLl)) g.FillRectangle(b, rr);
                    }
                    else if (i % 2 == 1)
                    {
                        using (var b = new SolidBrush(Color.FromArgb(0xFA, 0xFB, 0xFB))) g.FillRectangle(b, rr);
                    }
                }

                // ---- 全网格发丝线（表头每格独立成块） ----
                using (var p = new Pen(Theme.CellLine, 1f))
                {
                    g.DrawLine(p, 0, HeadCnH - 0.5f, W, HeadCnH - 0.5f);        // 表头两行之间
                    g.DrawLine(p, 0, HeadH - 0.5f, W, HeadH - 0.5f);            // 表头与表体之间
                    for (int i = 1; i < _rows.Length; i++)
                        g.DrawLine(p, 0, HeadH + i * RowH - 0.5f, W, HeadH + i * RowH - 0.5f);
                    for (int c = 1; c < _w.Length; c++)
                        g.DrawLine(p, ColX(c) - 0.5f, 0, ColX(c) - 0.5f, H);
                }

                // ---- 表头文字：上行中文名（粗）、下行代号 ----
                using (var fcn = Theme.F(9.9f, FontStyle.Bold))
                using (var fen = Theme.F(9.2f))
                using (var bcn = new SolidBrush(Theme.Ink))
                using (var ben = new SolidBrush(Theme.Sub))
                {
                    for (int c = 0; c < _w.Length; c++)
                    {
                        Center(g, HeadCn[c], fcn, bcn, new Rectangle(ColX(c), 0, _w[c], HeadCnH));
                        Center(g, HeadEn[c], fen, ben, new Rectangle(ColX(c), HeadCnH, _w[c], HeadEnH));
                    }
                }

                // ---- 数据行 ----
                using (var fb = Theme.F(10.2f, FontStyle.Bold))
                using (var fr = Theme.F(10.2f))
                using (var bb = new SolidBrush(Theme.Ink))
                using (var br = new SolidBrush(Theme.Ink2))
                {
                    for (int i = 0; i < _rows.Length; i++)
                    {
                        var row = _rows[i];
                        int y = HeadH + i * RowH;
                        string[] cells = { row.D, row.DkMax, row.DkKnurl, row.K, row.S, row.T, row.B };
                        for (int c = 0; c < cells.Length; c++)
                            Center(g, cells[c], c == 0 ? fb : fr, c == 0 ? bb : br, new Rectangle(ColX(c), y, _w[c], RowH));
                    }
                }

                g.Clip = oldClip;

                // ---- 外框：1px 发丝边，圆角跟随全局开关 ----
                using (var p = new Pen(Theme.CardLineStrong, 1f))
                {
                    if (outer != null) g.DrawPath(p, outer);
                    else g.DrawRectangle(p, frame.X, frame.Y, frame.Width, frame.Height);
                }
            }
        }

        private static void Center(Graphics g, string text, Font f, Brush b, Rectangle rect)
        {
            if (string.IsNullOrEmpty(text)) return;
            var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            };
            g.DrawString(text, f, b, rect, sf);
        }
    }
}
