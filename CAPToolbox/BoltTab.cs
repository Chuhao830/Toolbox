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

        private static void Dbg(string msg) => BoltDbg.Log("[bolt] " + msg);

        private void BuildUi()
        {
            _tip = new TipBar
            {
                CardStyle = true, Height = 40,
                Text = "温馨提示：数据取自 GB/T 70.1—2008 / DIN 912，M18 / M22 / M27 为 DIN 912 规格；b 为参考螺纹长度，加工前请以现行标准与图纸复核。"
            };
            _tip.Margin = new Padding(0, 14, 0, 0);

            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };

            // ---- 顶部标题行 ----
            var head = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Theme.PageBg, Margin = new Padding(0, 0, 0, 8) };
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
                Text = "单位 mm　·　共 19 种规格",
                Left = 200, Top = 13, AutoSize = true, Font = Theme.F(10f), ForeColor = Theme.Sub
            };
            head.Controls.Add(ico); head.Controls.Add(title); head.Controls.Add(sub);
            // 副标题紧贴标题右缘（不写死 Left，避免不同 DPI / 字号下压字）
            head.Layout += (s2, e2) => { sub.Left = 38 + title.Width + 16; };

            // ---- 表格卡片 ----
            var card = new RoundPanel
            {
                Dock = DockStyle.Fill, FillColor = Theme.CardBg, BorderColor = Theme.CardLine, Radius = -1,
                Padding = new Padding(14, 12, 4, 12)   // v1.6.2：右内边距 14→4，细条贴边（右留白 18→8）
            };

            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.CardBg };
            var thinBar = new ScrollThinBar { Target = scroll, BackColor = Theme.CardBg };   // 底色跟卡片同白，避免露出一条灰带
            // v1.6.4（留白不一样宽）：细条从 16 收到 10（滑块 6 + 右留 4），
            // 这样「卡片右内边距 4 + 细条 10」正好等于左边的 14，表格左右留白等宽。
            thinBar.Width = 10;
            _table = new BoltTableBox(Data) { Left = 0, Top = 0 };
            scroll.Controls.Add(_table);
            card.Controls.Add(scroll);
            card.Controls.Add(thinBar);
            thinBar.BringToFront();
            // 表格宽度只认卡片的内宽（card.ClientSize - 左右内边距），不再依赖 scroll 的 ClientSize：
            // scroll 在 Dock 布局早期宽度还是旧值，且垂直滚动条出现时 ClientSize 会缩，都会让表格右缘空一条。
            Action fit = () =>
            {
                int innerW = Math.Max(0, card.ClientSize.Width - card.Padding.Horizontal);
                int innerH = Math.Max(0, card.ClientSize.Height - card.Padding.Vertical);
                // 细滚动条是覆盖层，常驻会把表格最后一列盖掉 8px（用户截图「右边缺失了」的真因）：
                // 只有表格确实放不下（行高已压到最小仍超高）时才出现，并从表格宽度里让出一条槽位。
                // v1.6.4（用户：留白不一样宽）：原来让 20px、细条只占 10px，右留白就成了 4+20=24 而左边是 14。
                // 现在永远只让出细条本身的宽度 —— 左右留白都是 14，箭头两边一样宽。
                bool needBar = _table.FitSize(innerW, innerH);
                int fitW = Math.Max(1, innerW - thinBar.Width);
                _table.FitSize(fitW, innerH);
                // v1.6.4：FitSize 只把列宽撑到「各列上限」就停手（Width = TotalW），剩下的宽度没人吃，
                // 表格右缘就停在离卡片 18px 的地方。这里显式把控件宽给到留白线，
                // 绘制时多出来的宽度由最后一列吸收 —— 左右留白才真正都是 14。
                if (_table.Width != fitW) _table.Width = fitW;
                thinBar.Visible = needBar;
                thinBar.Bounds = new Rectangle(Math.Max(0, card.ClientSize.Width - card.Padding.Right - thinBar.Width),
                                               card.Padding.Top, thinBar.Width,
                                               Math.Max(0, card.ClientSize.Height - card.Padding.Vertical));
                if (needBar) thinBar.BringToFront();
                // v1.6.4：左右留白实测（箭头两边应一样宽）。表格是 scroll 的子控件，
                // 必须把 scroll 的位置算进去，否则 _table.Left 永远是 0（会把左留白读成 0）。
                int gapL = scroll.Left + _table.Left;
                int gapR = Math.Max(0, card.ClientSize.Width - (scroll.Left + _table.Left + _table.Width));
                Dbg("fit innerW=" + innerW + " innerH=" + innerH + " tableW=" + _table.Width + " tableH=" + _table.Height +
                    " gapL=" + gapL + " gapR=" + gapR + " barW=" + thinBar.Width +
                    " needBar=" + needBar + " cardClient=" + card.ClientSize.Width + " scrollClient=" + scroll.ClientSize.Width);
            };
            card.Layout += (s, e) => fit();
            card.ClientSizeChanged += (s, e) => fit();
            scroll.ClientSizeChanged += (s, e) => fit();
            Resize += (s, e) => fit();
            card.Resize += (s, e) => fit();

            // 停靠顺序：Fill 先加，Top 后加
            wrap.Controls.Add(card);
            wrap.Controls.Add(head);
            Controls.Add(wrap);
            Controls.Add(_tip);
        }
    }

    /// <summary>
    /// 规格表：每个单元格都是独立小块（表头一块带「中文名 / 代号」两行，数据一格一块），
    /// 块与块之间留 3px 间隙、各自 1px 发丝边，不再有整表外框 / 通栏行；
    /// 小块的圆角实时读取 Theme.RadiusControl（直角 0 / 圆角 4），与卡片、按钮同源。
    /// </summary>
    internal static class BoltDbg
    {
        private static readonly object Gate = new object();
        /// <summary>仅当环境变量 BOLT_DEBUG 指向文件时写诊断日志（真机 CI 用，正常使用零开销）。</summary>
        public static void Log(string msg)
        {
            try
            {
                string path = Environment.GetEnvironmentVariable("BOLT_DEBUG");
                if (string.IsNullOrEmpty(path)) return;
                lock (Gate) System.IO.File.AppendAllText(path, msg + Environment.NewLine);
            }
            catch { }
        }
    }

    internal class BoltTableBox : Control
    {
        private readonly BoltTab.Row[] _rows;
        // 列宽权重（最小宽度）：d1 / dk max 不滚花 / dk max 滚花 / k max / s / t min / b
        private static readonly int[] WMin = { 80, 124, 118, 112, 124, 118, 132 };   // v1.6.3：列宽按内容收紧
        private int[] _w = (int[])WMin.Clone();

        private static readonly string[] HeadCn = { "规格", "头部直径", "头部直径·滚花", "头部厚度", "内六角对边", "内六角深度", "螺纹长度" };

        private const int Gap = 2;            // v1.6.3：960x600 下 19 行不滚动，缝 5→2
        // v1.6.4：行高/表头高不再写死，改成在最小~最大之间按可用高度实时分配（FitSize），
        // 窗口拉高时整表跟着长，而不是永远 391px 高、下面留一大片白。
        private const int HeadCellMinH = 30;  // 表头块最小高（v1.6.3：34→30）
        private const int RowCellMinH = 17;   // 数据块最小高（v1.6.3：22→17）
        private const int RowCellMaxH = 30;   // 数据块最大高（再高就太空，宁可留白）
        private int _headH = HeadCellMinH;
        private int _rowH = RowCellMinH;
        private static Color TabHoverFill => Theme.HoverFill;   // 与未选中 Tab 的悬停底色同一色值
        private int _dbgPaint;
        private int _hoverRow = -1, _hoverCol = -1;   // 悬停：只加深该格描边
        private int _selRow = -1, _selCol = -1;       // 选中：单格，配色与主选项卡选中态一致

        public BoltTableBox(BoltTab.Row[] rows)
        {
            _rows = rows;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            Width = TotalW;
            Height = TotalH;
        }

        private int TotalH => _headH + Gap + _rows.Length * _rowH + (_rows.Length - 1) * Gap;

        private int TotalW
        {
            get { int w = Gap * (_w.Length - 1); foreach (int x in _w) w += x; return w; }
        }

        private int ColX(int i)
        {
            int x = 0;
            for (int k = 0; k < i; k++) x += _w[k] + Gap;
            return x;
        }

        private int RowY(int i) => _headH + Gap + i * (_rowH + Gap);

        /// <summary>设置页切直角 / 圆角后调用：半径在 OnPaint 实时读取，仅需重绘。</summary>
        public void RefreshRadius()
        {
            Invalidate();
        }

        /// <summary>
        /// v1.6.4（用户：表格写死了，不能随拖动放大缩小）：宽度和高度都按可用区域实时分配。
        /// 宽度：富余按列权重分，单列最多再涨 60%，其余留白（960 下几乎就是原样，只是不再右边空一块）；
        /// 高度：行高在 17~30 之间按可用高度算（表头固定 30），窗口拉高整表就跟着长；
        /// 返回值 true 表示按最小行高也放不下，外层要出细滚动条。
        /// </summary>
        public bool FitSize(int availW, int availH)
        {
            int sum = 0; foreach (int x in WMin) sum += x;
            int need = sum + Gap * (WMin.Length - 1);
            int extra = Math.Max(0, availW - need);
            for (int i = 0; i < WMin.Length; i++)
            {
                int add = extra * WMin[i] / sum;
                int capAdd = WMin[i] * 3 / 5;
                _w[i] = WMin[i] + Math.Min(add, capAdd);
            }

            _headH = HeadCellMinH;
            int rows = _rows.Length;
            int rowH = rows > 0 ? (availH - _headH - Gap * rows) / rows : RowCellMinH;
            if (rowH < RowCellMinH) rowH = RowCellMinH;
            if (rowH > RowCellMaxH) rowH = RowCellMaxH;
            _rowH = rowH;

            Width = TotalW;
            Height = TotalH;
            Invalidate();
            return TotalH > availH;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int r, c;
            Hit(e.X, e.Y, out r, out c);
            if (r != _hoverRow || c != _hoverCol)
            {
                _hoverRow = r; _hoverCol = c;
                Cursor = r >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverRow != -1 || _hoverCol != -1) { _hoverRow = -1; _hoverCol = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int r, c;
            Hit(e.X, e.Y, out r, out c);
            if (r < 0) return;
            // 单格选中：再点一下同一格取消选中（同一时刻只有一格是选中态）
            if (r == _selRow && c == _selCol) { _selRow = -1; _selCol = -1; }
            else { _selRow = r; _selCol = c; }
            Invalidate();
        }

        /// <summary>把屏幕点换算成（行, 列）；表头区域返回 -1。</summary>
        private void Hit(int x, int y, out int row, out int col)
        {
            row = -1; col = -1;
            if (y < _headH + Gap) return;
            int r = (y - _headH - Gap) / (_rowH + Gap);
            if (r < 0 || r >= _rows.Length) return;
            int within = (y - _headH - Gap) % (_rowH + Gap);
            if (within >= _rowH) return;            // 落在行间缝里
            for (int c = 0; c < _w.Length; c++)
            {
                if (x >= ColX(c) && x < ColX(c) + _w[c]) { row = r; col = c; return; }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.CardBg);

            int rad = Theme.RadiusControl;   // 直角 0 / 圆角 4
            int stretch = Width - TotalW;    // 控件若被外层改窄/改宽，差值补到最后一列，右缘永远贴控件右边
            if (_dbgPaint++ < 30)
                BoltDbg.Log("[paint] w=" + Width + " total=" + TotalW + " parent=" + (Parent == null ? -1 : Parent.ClientSize.Width) +
                            " me=" + Bounds.X + "," + Bounds.Y + "," + Bounds.Width + "," + Bounds.Height + " parentBounds=" +
                            (Parent == null ? "" : Parent.Bounds.ToString()));

            // ---- 表头块：每列一块，块内只有中文单行（v1.5.53：去掉英文代号副行，文字一律不换行） ----
            var fcn = Theme.F(10.2f, FontStyle.Bold);   // 共享字体，不 Dispose
            using (var bcn = new SolidBrush(Theme.Ink))
            {
                for (int c = 0; c < _w.Length; c++)
                {
                    int cw = c == _w.Length - 1 ? _w[c] + stretch : _w[c];
                    var r = new Rectangle(ColX(c), 0, cw, _headH);
                    Block(g, r, Theme.ColHeadBg, Theme.CardLine, rad);
                    Center(g, HeadCn[c], fcn, bcn, r);
                }
            }

            // ---- 数据块：一格一块；悬停整行一起上浅青底 ----
            var fb = Theme.F(10.2f, FontStyle.Bold);   // 共享字体，不 Dispose
            var fr = Theme.F(10.2f);   // 共享字体，不 Dispose
            using (var bb = new SolidBrush(Theme.Ink))
            using (var br = new SolidBrush(Theme.Ink2))
            {
                var fsel = Theme.F(10.2f, FontStyle.Bold);   // 共享字体，不 Dispose
                using (var bsel = new SolidBrush(Theme.CardBg))
                {
                    for (int i = 0; i < _rows.Length; i++)
                    {
                        var row = _rows[i];
                        string[] cells = { row.D, row.DkMax, row.DkKnurl, row.K, row.S, row.T, row.B };
                        for (int c = 0; c < cells.Length; c++)
                        {
                            int cw = c == cells.Length - 1 ? _w[c] + stretch : _w[c];
                            var rr = new Rectangle(ColX(c), RowY(i), cw, _rowH);
                            bool selected = i == _selRow && c == _selCol;
                            bool hover = i == _hoverRow && c == _hoverCol;

                            if (selected)
                            {
                                // 与主选项卡选中态同源：主题色实底 + 深色描边 + 白字粗体
                                Block(g, rr, Theme.Teal, Theme.TealDark, rad);
                                Center(g, cells[c], fsel, bsel, rr);
                            }
                            else
                            {
                                Block(g, rr, hover ? TabHoverFill : Theme.CardBg, hover ? Theme.CardLineStrong : Theme.CardLine, rad);   // 悬停 = 与 TabButton 同源的极浅底 + 加深描边
                                Center(g, cells[c], c == 0 ? fb : fr, c == 0 ? bb : br, rr);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>一个独立小块：发丝边 + 纯色底，圆角随全局开关（直角时退化为 1px 方框）。</summary>
        private static void Block(Graphics g, Rectangle r, Color fill, Color line, int radius)
        {
            var rect = new RectangleF(r.X + 0.5f, r.Y + 0.5f, Math.Max(0, r.Width - 1), Math.Max(0, r.Height - 1));
            if (radius > 0)
            {
                using (var path = BandMapBox.RoundRect(rect, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f)))
                using (var b = new SolidBrush(fill))
                using (var p = new Pen(line, 1f))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }
            }
            else
            {
                using (var b = new SolidBrush(fill))
                using (var p = new Pen(line, 1f))
                {
                    g.FillRectangle(b, rect);
                    g.DrawRectangle(p, rect.X, rect.Y, rect.Width, rect.Height);
                }
            }
        }

        // v1.5.39（用户：多处文字上下不居中）：统一按字形墨迹居中，不再用行盒居中（行盒含行距会整体偏上）
        private static void Center(Graphics g, string text, Font f, Brush b, Rectangle rect)
        {
            if (string.IsNullOrEmpty(text)) return;
            var sc = b as SolidBrush;
            TextInk.DrawCentered(g, text, f, rect, sc != null ? sc.Color : Theme.Ink);
        }
    }
}
