using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// 螺栓查询（v1.5.18 新增主选项卡）：内六角圆柱头螺钉规格表。
    /// 数据取自 GB/T 70.1—2008（等同 ISO 4762）与 DIN 912；M18 / M22 / M27 为 DIN 912 规格
    /// （ISO 4762 无这三个规格）。用户提供的表只到 M36 且缺螺距、dk min、e min 三列，本表按标准补齐。
    /// 版式沿用全站语言：Teal 图标 + 粗体标题 + 白卡 + 1px 发丝边 + 底部温馨提示条。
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

        /// <summary>一行规格：规格 / 螺距 / dk max 不滚花 / dk max 滚花 / dk min / k max / s / e min / t min / b 参考。</summary>
        internal sealed class Row
        {
            public string D, P, DkMax, DkKnurl, DkMin, K, S, E, T, B;
            public Row(string d, string p, string dkMax, string knurl, string dkMin, string k, string s, string e, string t, string b)
            { D = d; P = p; DkMax = dkMax; DkKnurl = knurl; DkMin = dkMin; K = k; S = s; E = e; T = t; B = b; }
        }

        // 单位 mm。b 为「参考」螺纹长度（GB/T 70.1 表中给出值，随公称长度分档）。
        private static readonly Row[] Data =
        {
            new Row("M1.6", "0.35", "3.00",  "3.14",  "2.86",  "1.6",  "1.5",  "1.733",  "0.7",  "15"),
            new Row("M2",   "0.4",  "3.80",  "3.98",  "3.62",  "2.0",  "1.5",  "1.733",  "1.0",  "16"),
            new Row("M2.5", "0.45", "4.50",  "4.68",  "4.32",  "2.5",  "2.0",  "2.303",  "1.1",  "17"),
            new Row("M3",   "0.5",  "5.50",  "5.68",  "5.32",  "3.0",  "2.5",  "2.873",  "1.3",  "18"),
            new Row("M4",   "0.7",  "7.00",  "7.22",  "6.78",  "4.0",  "3.0",  "3.443",  "2.0",  "20"),
            new Row("M5",   "0.8",  "8.50",  "8.72",  "8.28",  "5.0",  "4.0",  "4.583",  "2.5",  "22"),
            new Row("M6",   "1.0",  "10.00", "10.22", "9.78",  "6.0",  "5.0",  "5.723",  "3.0",  "24"),
            new Row("M8",   "1.25", "13.00", "13.27", "12.73", "8.0",  "6.0",  "6.683",  "4.0",  "28"),
            new Row("M10",  "1.5",  "16.00", "16.27", "15.73", "10.0", "8.0",  "9.149",  "5.0",  "32"),
            new Row("M12",  "1.75", "18.00", "18.27", "17.73", "12.0", "10.0", "11.429", "6.0",  "36"),
            new Row("M14",  "2.0",  "21.00", "21.33", "20.67", "14.0", "12.0", "13.716", "7.0",  "40"),
            new Row("M16",  "2.0",  "24.00", "24.33", "23.67", "16.0", "14.0", "15.996", "8.0",  "44"),
            new Row("M18",  "2.5",  "27.00", "27.33", "26.67", "18.0", "14.0", "16.000", "9.0",  "48"),
            new Row("M20",  "2.5",  "30.00", "30.33", "29.67", "20.0", "17.0", "19.437", "10.0", "52"),
            new Row("M22",  "2.5",  "33.00", "33.39", "32.61", "22.0", "17.0", "19.440", "11.0", "56"),
            new Row("M24",  "3.0",  "36.00", "36.39", "35.61", "24.0", "19.0", "21.734", "12.0", "60"),
            new Row("M27",  "3.0",  "40.00", "40.39", "39.61", "27.0", "19.0", "21.730", "13.5", "66"),
            new Row("M30",  "3.5",  "45.00", "45.39", "44.61", "30.0", "22.0", "25.150", "15.5", "72"),
            new Row("M36",  "4.0",  "54.00", "54.46", "53.54", "36.0", "27.0", "30.850", "19.0", "84"),
        };

        private void BuildUi()
        {
            _tip = new TipBar
            {
                CardStyle = true, Height = 40,
                Text = "温馨提示：数据取自 GB/T 70.1—2008（内六角圆柱头螺钉，等同 ISO 4762）与 DIN 912；M18 / M22 / M27 为 DIN 912 规格。b 为参考螺纹长度，随公称长度分档；加工前请以现行标准与图纸复核。"
            };
            _tip.Margin = new Padding(0, 14, 0, 0);

            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };

            // ---- 顶部标题行（与螺纹页同一套：图标 28 + 15.75 粗体标题） ----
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
    /// 规格表：两层表头（头部直径 dk 分「不滚花 / 滚花 / min」三列合并标题），斑马行 + 悬停整行高亮，
    /// 1px 发丝分隔线，半径从 Theme 派生 → 切直角/圆角自动跟随。
    /// </summary>
    internal class BoltTableBox : Control
    {
        private readonly BoltTab.Row[] _rows;
        // 列宽权重（最小宽度）：规格 / 螺距 / dk max 不滚花 / dk max 滚花 / dk min / k max / s / e min / t min / b
        private static readonly int[] WMin = { 92, 76, 104, 96, 88, 108, 100, 104, 112, 132 };
        private int[] _w = (int[])WMin.Clone();
        private static readonly string[] Head1 = { "规格 d", "螺距 P", "头部直径 dk max", "", "dk min", "头部厚度 k max", "内六角对边 s", "六角对角 e min", "内六角深度 t min", "螺纹长度 b（参考）" };
        private static readonly string[] Head2 = { "", "", "不滚花", "滚花", "", "", "", "", "", "" };

        private const int HeadTop = 30, HeadBot = 26, RowH = 27;
        private int _hover = -1;

        public BoltTableBox(BoltTab.Row[] rows)
        {
            _rows = rows;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Width = TotalW;
            Height = HeadTop + HeadBot + _rows.Length * RowH + 1;
        }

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

        /// <summary>按可用宽度铺满：不足最小宽时保持最小宽（外层出现横向滚动），富余按权重等比分配。</summary>
        public void FitWidth(int avail)
        {
            int sum = 0; foreach (int x in WMin) sum += x;
            int extra = Math.Max(0, avail - sum);
            for (int i = 0; i < WMin.Length; i++)
                _w[i] = WMin[i] + extra * WMin[i] / sum;
            int total = 0; foreach (int x in _w) total += x;
            Width = total;
            Height = HeadTop + HeadBot + _rows.Length * RowH + 1;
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
            int top = HeadTop + HeadBot;
            if (y < top) return -1;
            int i = (y - top) / RowH;
            return i >= 0 && i < _rows.Length ? i : -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);

            int rowsTop = HeadTop + HeadBot;
            int bodyH = _rows.Length * RowH;

            // ---- 表头底 ----
            using (var b = new SolidBrush(Theme.ColHeadBg))
                g.FillRectangle(b, new Rectangle(0, 0, TotalW, rowsTop));

            // 两层表头之间、表头与表体之间的发丝线
            using (var p = new Pen(Theme.CellLine, 1f))
            {
                g.DrawLine(p, 0, HeadTop - 0.5f, TotalW, HeadTop - 0.5f);
                g.DrawLine(p, 0, rowsTop - 0.5f, TotalW, rowsTop - 0.5f);
            }

            // ---- 表体：斑马行 + 悬停整行 ----
            for (int i = 0; i < _rows.Length; i++)
            {
                var rr = new Rectangle(1, rowsTop + i * RowH, TotalW - 2, RowH);
                if (i == _hover)
                {
                    using (var b = new SolidBrush(Theme.TealLl)) g.FillRectangle(b, rr);
                }
                else if (i % 2 == 1)
                {
                    using (var b = new SolidBrush(Color.FromArgb(0xFA, 0xFB, 0xFB))) g.FillRectangle(b, rr);
                }
            }

            // ---- 横 / 竖向发丝分隔线（规格表全网格感） ----
            using (var p = new Pen(Theme.CellLine, 1f))
            {
                for (int i = 1; i < _rows.Length; i++)
                    g.DrawLine(p, 1, rowsTop + i * RowH - 0.5f, TotalW - 1, rowsTop + i * RowH - 0.5f);
                for (int c = 1; c < _w.Length; c++)
                {
                    float x = ColX(c) - 0.5f;
                    g.DrawLine(p, x, 0, x, rowsTop + bodyH);
                }
            }

            // ---- 表头文字 ----
            using (var fh = Theme.F(9.6f, FontStyle.Bold))
            using (var fh2 = Theme.F(9.2f))
            using (var bh = new SolidBrush(Theme.Ink))
            using (var bh2 = new SolidBrush(Theme.Sub))
            {
                // 第一行：col2..4 合并为「头部直径 dk max」，其余列纵向跨两行
                var merge = new Rectangle(ColX(2), 0, _w[2] + _w[3], HeadTop);
                Center(g, Head1[2], fh, bh, merge);
                for (int c = 0; c < _w.Length; c++)
                {
                    if (c >= 2 && c <= 3) continue;
                    var rect = new Rectangle(ColX(c), 0, _w[c], rowsTop);
                    if (c == 4) rect = new Rectangle(ColX(c), 0, _w[c], rowsTop);
                    Center(g, Head1[c], fh, bh, rect);
                }
                // 第二行：不滚花 / 滚花
                Center(g, Head2[2], fh2, bh2, new Rectangle(ColX(2), HeadTop, _w[2], HeadBot));
                Center(g, Head2[3], fh2, bh2, new Rectangle(ColX(3), HeadTop, _w[3], HeadBot));
                // dk min 在第一行已居中跨两行，第二行留空
            }

            // ---- 数据行 ----
            using (var fb = Theme.F(10.2f, FontStyle.Bold))
            using (var fr = Theme.F(10.2f))
            using (var bb = new SolidBrush(Theme.Ink))
            using (var br = new SolidBrush(Theme.Ink2))
            {
                for (int i = 0; i < _rows.Length; i++)
                {
                    var r = _rows[i];
                    int y = rowsTop + i * RowH;
                    string[] cells = { r.D, r.P, r.DkMax, r.DkKnurl, r.DkMin, r.K, r.S, r.E, r.T, r.B };
                    for (int c = 0; c < cells.Length; c++)
                    {
                        var rect = new Rectangle(ColX(c), y, _w[c], RowH);
                        Center(g, cells[c], c == 0 ? fb : fr, c == 0 ? bb : br, rect);
                    }
                }
            }

            // ---- 外框 ----
            using (var p = new Pen(Theme.CardLine, 1f))
                g.DrawRectangle(p, 0.5f, 0.5f, TotalW - 1, rowsTop + bodyH - 1);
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
