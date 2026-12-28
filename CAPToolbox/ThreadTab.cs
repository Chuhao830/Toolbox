using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>螺纹查询（定稿效果图 03 主界面 / 04 牙套）：左牙型图+尺寸表+推荐底孔面板，右强选中规格列表；另含钢丝螺套视图。</summary>
    public class ThreadTab : UserControl
    {
        private ComboBox cbCat;
        private PlainBox txtSearch;
        private SmoothList specList;
        private ThreadProfileBox profile;
        private TableLayoutPanel dimTlp;
        private Label[,] _dimCells;   // v1.5.2：尺寸表固定单元格缓存，切换规格只改 Text，避免 Clear/重建整块闪烁
        private Label lblNote, lblListFoot;
        private ToolTip _tipList;
        private TapBlock tapStd, tapMin, tapMax;
        private Panel tpRange, tpExtra;
        private Label lblTapInfo, lblTapFoot;
        private TipBar _tip;
        private Panel pnlMain;

        private List<ThreadSpec> _all = new List<ThreadSpec>();
        private List<ThreadSpec> _view = new List<ThreadSpec>();
        private ThreadSpec _cur;
        private int _lastCat = 0;
        private readonly List<string> _cats = new List<string>();   // 下拉里的类别（已剔除钢丝螺套）
        private Bitmap _boltGray, _boltWhite;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, string lp);
        private const int EM_SETCUEBANNER = 0x1501;
        private static void SetCue(Control tb, string cue) => PlainBox.SetCue(tb, cue);

        public ThreadTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.CardBg;
            _boltGray = Glyph.Make(GlyphKind.Bolt, Theme.Ink3, 22, 1.7f);
            _boltWhite = Glyph.Make(GlyphKind.Bolt, Color.White, 22, 1.7f);
            BuildUi();
            LoadCategory(0);
        }

        private void BuildUi()
        {
            BuildMain();
            Controls.Add(pnlMain);
        }

        // ================= 主查询视图 =================
        private void BuildMain()
        {
            pnlMain = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };

            // 底部温馨提示（Arous 风格独立圆角灰条，纳入 wrap 卡片流与内容左右对齐）
            _tip = new TipBar
            {
                CardStyle = true, Height = 40,
                Text = "温馨提示：螺纹数据资料来自公开标准（GB/T、ISO、ASME、IEC）与攻牙对照表，查询结果仅供参考；攻丝前请按实际材料与刀具复核底孔。"
            };
            _tip.Margin = new Padding(0, 14, 0, 0);

            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };

            // ---- 顶部标题行 ----
            var head = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.PageBg, Margin = new Padding(0, 0, 0, 8) };
            var ico = new PictureBox { Left = 0, Top = 6, Width = 28, Height = 28, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(GlyphKind.Bolt, Theme.TealDark, 28, 1.7f) };
            var title = new Label { Text = "螺纹底孔查询", Left = 38, Top = 5, AutoSize = true, Font = Theme.F(15.75f, FontStyle.Bold), ForeColor = Theme.Ink };

            var headRight = new Panel { Dock = DockStyle.Right, Width = 300, BackColor = Theme.PageBg };
            var catLabel = new Label { Text = "螺纹类别", Left = 0, Top = 0, Width = 76, Height = 40, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(10.5f), ForeColor = Theme.Sub };
            cbCat = new ComboBox
            {
                // v1.5.5：统一 30 高、Top=5 与 40 高标签行垂直居中（原 26 高被圆角内边距压到 22，文字偏上）
                Left = 78, Top = 5, Width = 218, Height = 30, DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Theme.F(10.5f), FlatStyle = FlatStyle.Flat, IntegralHeight = false
            };
            // v1.5.29：钢丝螺套（牙套）已独立成主选项卡，这里不再出现该类别
            _cats.Clear();
            foreach (var c in ThreadData.Categories)
            {
                if (c.Contains("钢丝螺套")) continue;
                _cats.Add(c);
                cbCat.Items.Add(ThreadData.ShortName(c));   // v1.5.34：下拉只显示精简名，数据仍按全名取
            }
            // v1.5.31 fix7：改用与其它下拉一致的列表自绘（走 RoundInputs.AttachField 的同一套绘制），
            // 不再单独撑高 ItemHeight，避免外壳底边被裁。
            cbCat.SelectedIndex = 0;
            cbCat.SelectedIndexChanged += (s, e) => LoadCategory(cbCat.SelectedIndex);
            headRight.Controls.Add(catLabel);
            headRight.Controls.Add(cbCat);
            head.Controls.Add(ico);
            head.Controls.Add(title);
            head.Controls.Add(headRight);

            // ---- 主体：左卡片 + 右列表 ----
            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };

            // 右：规格列表卡（300）
            var listCard = new RoundPanel
            {
                Dock = DockStyle.Right, Width = 252, Radius = -1,   // v1.6.3：右列裁短（左侧尺寸表列宽不动）
                FillColor = Theme.CardBg, BorderColor = Theme.CardLine,   // Arous 浅灰细边
                Margin = new Padding(16, 0, 0, 0),
                Padding = new Padding(10, 10, 4, 10)   // 子控件内缩到圆角弧以内；v1.6.2 右侧 10→4 让细条贴边
            };

            var searchBar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.CardBg, Padding = new Padding(0, 4, 0, 8) };
            txtSearch = new PlainBox { Dock = DockStyle.Fill, Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            PlainBox.SetCue(txtSearch, "搜索规格，如 M3 / G1/2 / E5");
            txtSearch.TextChanged += (s, e) => ApplyFilter();
            searchBar.Controls.Add(txtSearch);

            var listFoot = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Theme.ColHeadBg };
            lblListFoot = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(2, 0, 0, 0), Font = Theme.F(9f), ForeColor = Theme.Weak, Text = "" };
            // v1.6.8（用户：点这个图标没有任何反应）：它原来是纯装饰的 PictureBox，没绑任何事件。
            // 与质量计算页同一枚「外链」图标语义对齐——点一下复制当前类别的全部规格代号。
            var ext = new PictureBox
            {
                Dock = DockStyle.Right, Width = 30, Height = 34,
                SizeMode = PictureBoxSizeMode.CenterImage,
                Image = Glyph.Make(GlyphKind.External, Theme.Sub, 22, 1.7f),
                Cursor = Cursors.Hand
            };
            ext.Click += (s, e) => CopyAllSpecs();
            _tipList = new ToolTip();
            _tipList.SetToolTip(ext, "复制当前类别的全部规格代号");
            listFoot.Controls.Add(lblListFoot);
            listFoot.Controls.Add(ext);

            specList = new SmoothList
            {
                Dock = DockStyle.Fill,
                Font = Theme.F(11.5f), RowH = 45, BackColor = Theme.CardBg
            };
            specList.RowPaint = SpecRowPaint;
            specList.SelectedIndexChanged += (s, e) =>
            {
                EnsureVisible();
                if (specList.SelectedIndex >= 0 && specList.SelectedIndex < _view.Count)
                    ShowSpec(_view[specList.SelectedIndex]);
            };

            listCard.Controls.Add(specList);
            listCard.Controls.Add(listFoot);
            listCard.Controls.Add(searchBar);

            // 左：详情容器（v1.5.3：不再套外层白卡边框，避免“框中框”；改为与页面同色的透明容器，
            // 内部牙型图/尺寸表/推荐卡各自成卡，浮于浅灰底上，层次更清晰）
            var card = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(0)
            };

            // 底部说明（卡片内）
            lblNote = new Label
            {
                Dock = DockStyle.Bottom, Height = 28, Font = Theme.F(9f), ForeColor = Theme.Weak,
                BackColor = Theme.PageBg, Margin = new Padding(0, 8, 0, 0),
                Padding = new Padding(2, 4, 2, 0), Text = ""
            };

            // 尺寸表 + 推荐底孔（v1.5.2：加高到 240，给两行标签/大字数值留足行高，避免拥挤重叠）
            var dimRow = new Panel { Dock = DockStyle.Bottom, Height = 240, BackColor = Theme.PageBg };
            BuildDimTable(dimRow);
            BuildTapPanel(dimRow);

            // 牙型图（固定 228）
            var profileBox = new RoundPanel
            {
                Dock = DockStyle.Fill, Radius = -1,
                FillColor = Theme.DiagramBg, BorderColor = Theme.CardLine,   // Arous 浅灰细边
                Padding = new Padding(10),  // 内缩到圆角内，浅青底与牙型图同色
                Margin = new Padding(0, 0, 0, 16)   // v1.5.3：与下方尺寸表留 16px 白间距，板块明确分离不挤叠
            };
            profile = new ThreadProfileBox { Dock = DockStyle.Fill, BackColor = Theme.DiagramBg };
            profileBox.Controls.Add(profile);

            // Dock 布局：Fill 先加（最后填充剩余），Bottom 按从下到上顺序后加
            card.Controls.Add(profileBox);
            card.Controls.Add(dimRow);
            card.Controls.Add(lblNote);

            body.Controls.Add(card);
            body.Controls.Add(listCard);

            wrap.Controls.Add(body);
            wrap.Controls.Add(head);
            wrap.Controls.Add(_tip);
            pnlMain.Controls.Add(wrap);
        }

        private void EnsureVisible()
        {
            if (specList == null || specList.SelectedIndex < 0) return;
            specList.EnsureVisible(specList.SelectedIndex);
        }

        // 尺寸表（5 行 × 4 列，TableLayoutPanel）
        private void BuildDimTable(Panel host)
        {
            // v1.5.85（用户：格子全部单独细分，R角跟随设置变化）：不再是「黑底 TableLayoutPanel + 1px 缝」的连体网格，
            // 改成每格一块独立圆角小块——格间 3px 白缝，块自身的 1px 发丝边与圆角由 FaintCell 自绘，
            // 圆角实时读 Theme.RadiusSmall（直角 0 / 圆角 3），与钢丝螺套页同一套语言。
            var tableCard = new RoundPanel
            {
                Dock = DockStyle.Fill, Radius = -1,
                FillColor = Theme.CardBg, BorderColor = Theme.CardLine,
                Margin = new Padding(0, 0, 16, 0),
                Padding = new Padding(8)
            };
            dimTlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 5,
                BackColor = Theme.CardBg, CellBorderStyle = TableLayoutPanelCellBorderStyle.None,
                Margin = new Padding(0)
            };
            // 第一列加宽到 30%，容纳“公称尺寸 M×螺距 P / 最小底孔径（咬合率）”，其余三列等宽
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35f));
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 21f));
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            float[] rp = { 15f, 19f, 18f, 30f, 18f };
            foreach (var p in rp) dimTlp.RowStyles.Add(new RowStyle(SizeType.Percent, p));

            // 双缓冲，消除切换规格时整块擦除/闪烁
            try
            {
                typeof(TableLayoutPanel).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.SetValue(dimTlp, true);
            }
            catch { }

            // 一次性创建 20 个固定单元格并缓存；切换规格只改 Text，不再 Controls.Clear/重建（消除整块色块遮挡）
            var headBg = Theme.HeadBg;
            var subBg = Theme.ColHeadBg;
            var fHead = Theme.F(9.3f, FontStyle.Bold);   // v1.5.11：表头字号统一 9.3 粗体
            var fHead0 = Theme.F(9.3f, FontStyle.Bold);
            var fVal = Theme.F(10.6f, FontStyle.Bold);
            var fBig = Theme.F(12.5f, FontStyle.Bold);
            var fSub = Theme.F(9.0f);
            _dimCells = new Label[4, 5];

            for (int c = 0; c < 4; c++)
            {
                _dimCells[c, 0] = Cell("", c == 0 ? fHead0 : fHead, Theme.Sub, headBg);
                dimTlp.Controls.Add(_dimCells[c, 0], c, 0);
            }
            _dimCells[0, 1] = Cell("", fVal, Theme.Ink, Theme.AxisBg);
            _dimCells[1, 1] = Cell("", fVal, Theme.Ink, Theme.CardBg);
            _dimCells[2, 1] = Cell("", fVal, Theme.Ink, Theme.CardBg);
            _dimCells[3, 1] = Cell("", fVal, Theme.Ink, Theme.CardBg);
            for (int c = 0; c < 4; c++) dimTlp.Controls.Add(_dimCells[c, 1], c, 1);

            _dimCells[0, 2] = Cell("", fHead, Theme.Sub, subBg);
            var span = Cell("", fHead, Theme.Sub, subBg);
            _dimCells[1, 2] = _dimCells[2, 2] = _dimCells[3, 2] = span;
            dimTlp.Controls.Add(_dimCells[0, 2], 0, 2);
            dimTlp.Controls.Add(span, 1, 2);
            dimTlp.SetColumnSpan(span, 3);

            for (int c = 0; c < 4; c++)
            {
                _dimCells[c, 3] = Cell("", fBig, Theme.TealDark, Theme.CardBg);
                dimTlp.Controls.Add(_dimCells[c, 3], c, 3);
            }
            _dimCells[0, 4] = Cell("", fSub, Theme.Sub, subBg);
            _dimCells[1, 4] = Cell("", fHead, Theme.Sub, subBg);
            _dimCells[2, 4] = Cell("", fHead, Theme.Sub, subBg);
            _dimCells[3, 4] = Cell("", fHead, Theme.Sub, subBg);
            for (int c = 0; c < 4; c++) dimTlp.Controls.Add(_dimCells[c, 4], c, 4);

            tableCard.Controls.Add(dimTlp);
            host.Controls.Add(tableCard);
        }

        /// <summary>
        /// v1.5.57：带「淡色角标」的单元格。数值照常居中，编号右上角跟一个更小、更淡的标记（如 *），
        /// 用来自证「这个数字是行业通用值、不是标准原文值」，又不抢数值本身的视觉重量。
        /// </summary>
        private class FaintCell : Label
        {
            public string FaintMark = "";
            public Font MarkFont;
            public Color MarkColor = Theme.Weak;

            public FaintCell()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                DoubleBuffered = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;

                // v1.5.85：每格自绘成一块独立圆角小块（圆角实时读全局令牌），1px 发丝边，四边完整
                var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
                if (rect.Width > 2 && rect.Height > 2)
                {
                    using (var path = Glyph.RoundedRect(rect, Theme.RadiusSmall))
                    {
                        using (var b = new SolidBrush(BackColor)) g.FillPath(b, path);
                        using (var p = new Pen(Theme.CellLine, 1f)) g.DrawPath(p, path);
                    }
                }

                var body = new Rectangle(3, 2, Math.Max(1, Width - 6), Math.Max(1, Height - 4));
                const TextFormatFlags flBody = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                               TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
                if (string.IsNullOrEmpty(FaintMark) || MarkFont == null)
                {
                    TextRenderer.DrawText(g, Text, Font, body, ForeColor, flBody);
                    return;
                }
                const TextFormatFlags fl = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                                           TextFormatFlags.SingleLine | TextFormatFlags.NoClipping;
                var sv = TextRenderer.MeasureText(Text, Font, Size.Empty, fl);
                var sm = TextRenderer.MeasureText(FaintMark, MarkFont, Size.Empty, fl);
                int total = sv.Width + sm.Width - 1;
                int x = (Width - total) / 2;
                int yv = (Height - sv.Height) / 2;
                TextRenderer.DrawText(g, Text, Font, new Point(x, yv), ForeColor, fl);
                TextRenderer.DrawText(g, FaintMark, MarkFont, new Point(x + sv.Width - 1, yv - 1), MarkColor, fl);
            }
        }

        private Label Cell(string text, Font f, Color fg, Color bg, ContentAlignment align = ContentAlignment.MiddleCenter)
        {
            // v1.5.85：每格是独立圆角小块，块与块之间靠 Margin 形成 3px 白缝（右 2 + 左 1 / 下 2 + 上 1），
            // 边框由 FaintCell 自绘，不再依赖父容器的黑/灰底作线色。
            var lab = new FaintCell
            {
                Text = text, Font = f, ForeColor = fg, BackColor = bg,
                Dock = DockStyle.Fill, TextAlign = align,
                AutoSize = false,
                Margin = new Padding(1, 1, 2, 2)
            };
            return lab;
        }

        /// <summary>给单元格挂/摘淡色角标（null 或空串表示摘除）。</summary>
        private static void SetMark(Label cell, string mark, Font f)
        {
            var fc = cell as FaintCell;
            if (fc == null) return;
            fc.MarkFont = f;
            fc.FaintMark = mark ?? "";
            fc.Invalidate();
        }

        private void FillDimTable(ThreadSpec s)
        {            
            if (_dimCells == null) return;
            _dimCells[0, 0].Text = "公称尺寸 M×螺距 P";
            _dimCells[1, 0].Text = "大径 D=d";   // v1.6.3：960 宽下等号两侧空格会挤成第二行，去掉
            _dimCells[2, 0].Text = "中径 D2=d2";
            _dimCells[3, 0].Text = "小径 D1=d1";

            // v1.5.57（用户：E11 的两个数字后面加一个很淡的 *）：
            // E11 的螺距 1.0 与灯口小径 9.60 属行业通用值（GB/T 1406.1-2008 活页原文需付费），
            // 所以第一列把螺距显式带出来（原来只显示 "E11"，P 根本看不见），两位数字各带一个淡色角标。
            bool e11 = string.Equals(s.Designation, "E11", StringComparison.OrdinalIgnoreCase);
            _dimCells[0, 1].Text = e11 && s.Pitch.HasValue
                ? s.Designation + "×" + s.Pitch.Value.ToString("0.###", CultureInfo.InvariantCulture)
                : s.Designation;
            _dimCells[1, 1].Text = V(s.Major);
            _dimCells[2, 1].Text = V(s.PitchDia);
            _dimCells[3, 1].Text = V(s.Minor);

            var fMark = Theme.F(7.5f, FontStyle.Bold);
            SetMark(_dimCells[0, 1], e11 ? "*" : null, fMark);
            SetMark(_dimCells[3, 1], e11 ? "*" : null, fMark);

            _dimCells[0, 2].Text = "最小底孔径（咬合率）";
            _dimCells[1, 2].Text = "最大底孔径 ISO（咬合率）";   // 跨 3 列的同一控件

            string minD = s.Minor.HasValue ? Fmt(s.Minor.Value) : "–";
            _dimCells[0, 3].Text = minD + "\n(100%)";
            _dimCells[1, 3].Text = DrillCell(s.Drill4, s.Pct4);
            _dimCells[2, 3].Text = DrillCell(s.Drill5, s.Pct5);
            _dimCells[3, 3].Text = DrillCell(s.Drill6, s.Pct6);

            _dimCells[0, 4].Text = "公差等级";   // v1.6.8：原来这里是空格子，整行左边空一块（用户箭头指的正是它）
            _dimCells[1, 4].Text = "4H";
            _dimCells[2, 4].Text = "5H";
            _dimCells[3, 4].Text = "6H";
        }

        private static string DrillCell(string drill, string pct)
            => string.IsNullOrEmpty(drill) ? "–" : drill + (string.IsNullOrEmpty(pct) ? "" : "\n(" + pct + ")");

        // 推荐底孔面板（宽 214，紧凑布局，与底部参数表同高）
        private void BuildTapPanel(Panel host)
        {
            var panel = new RoundPanel
            {
                Dock = DockStyle.Right, Width = 214, Radius = -1,
                FillColor = Theme.CardBg, BorderColor = Theme.CardLine,   // Arous 浅灰细边
                Padding = new Padding(10)   // 子控件内缩到圆角内（RoundPanel 已无 Region 裁剪）
            };

            // v1.5.86（用户：边界缺失）：这四块原来都是「RoundPanel + 内部 Label」，Label 的矩形白底
            // 会把块的 1px 上下边整条盖掉（竖向内边距为 0 时尤其明显）。现在改成 TapBlock 自绘文字、
            // 块内不放任何子控件，四条边完整；颜色在 OnPaint 时现取 Theme，明暗切换不用重建。
            var headHost = new Panel { Dock = DockStyle.Top, Height = 33, BackColor = Theme.CardBg, Padding = new Padding(0, 0, 0, 3) };
            var headBlock = new TapBlock { Dock = DockStyle.Fill, Radius = -1, Style = TapBlock.Kind.Title, Big = "推荐底孔（攻牙钻孔）" };
            headHost.Controls.Add(headBlock);

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBg, Padding = new Padding(0, 3, 0, 0) };

            // 标准径块（浅青底 + 发丝边 + 圆角）
            var stdHost = new Panel { Dock = DockStyle.Top, Height = 51, BackColor = Theme.CardBg, Padding = new Padding(0, 0, 0, 3) };
            tapStd = new TapBlock
            {
                Dock = DockStyle.Fill, Radius = -1, Style = TapBlock.Kind.Std,
                Small = "标准径 · 推荐钻头", Big = "–"
            };
            stdHost.Controls.Add(tapStd);

            // 孔径范围：两块独立圆角块（最小 / 最大各一块，中间 3px 白缝），无范围时整体隐藏
            tpRange = new Panel { Dock = DockStyle.Top, Height = 71, BackColor = Theme.CardBg };

            var minHost = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Theme.CardBg, Padding = new Padding(0, 0, 0, 3) };
            tapMin = new TapBlock { Dock = DockStyle.Fill, Radius = -1, Style = TapBlock.Kind.Row, Left = "最小钻孔径", Right = "–" };
            minHost.Controls.Add(tapMin);

            var maxHost = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Theme.CardBg };
            tapMax = new TapBlock { Dock = DockStyle.Fill, Radius = -1, Style = TapBlock.Kind.Row, Left = "最大钻孔径", Right = "–" };
            maxHost.Controls.Add(tapMax);

            tpRange.Controls.Add(maxHost);
            tpRange.Controls.Add(minHost);

            // 补充说明（无范围时显示）
            // v1.5.37（用户：文字异常遮盖）：说明区改成 Fill——只吃剩下的空间，写多少都不会压到别的块上
            tpExtra = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBg, Visible = false };   // 不再参与显示（面板高度不够）
            lblTapInfo = new Label { Dock = DockStyle.Fill, Font = Theme.F(8.6f), ForeColor = Theme.Sub, Padding = new Padding(3, 3, 3, 1), Text = "" };
            tpExtra.Controls.Add(lblTapInfo);

            // 脚注（动态）
            lblTapFoot = new Label
            {
                Dock = DockStyle.Bottom, Height = 0, AutoSize = false, Visible = false,
                TextAlign = ContentAlignment.TopLeft, Font = Theme.F(7.8f), ForeColor = Theme.Weak,
                Padding = new Padding(2, 3, 2, 0), Text = ""
            };

            // Dock 顺序：Fill 必须最先加入（最后参与排布，才能拿到剩余空间）
            body.Controls.Add(tpExtra);
            body.Controls.Add(lblTapFoot);
            body.Controls.Add(tpRange);
            body.Controls.Add(stdHost);
            panel.Controls.Add(body);
            panel.Controls.Add(headHost);
            host.Controls.Add(panel);
        }

        private void FillTapPanel(ThreadSpec s)
        {
            double? std = s.DrillStd ?? s.TapDrill;
            tapStd.Big = std.HasValue ? Fmt(std.Value) + " mm" : "–";
            tapStd.Invalidate();

            // 锥管（PT/Rc、NPT）的 TapMin/TapMax 是「铰孔预钻 / 不铰孔标准钻」两种工艺径，
            // 并非普通攻牙表的 2 级牙孔径范围，标签必须区分，避免生产误用。
            bool taper = (s.TapGrade ?? "").Contains("NPT") || (s.TapGrade ?? "").Contains("PT")
                         || Regex.IsMatch(s.Designation ?? "", @"^(NPT|PT)\b", RegexOptions.IgnoreCase);
            tapMin.Left = taper ? "铰孔预钻" : "最小钻孔径";
            tapMax.Left = taper ? "标准攻牙钻" : "最大钻孔径";

            bool hasRange = s.TapMin.HasValue || s.TapMax.HasValue;
            tpRange.Visible = hasRange;
            if (hasRange)
            {
                tapMin.Right = s.TapMin.HasValue ? Fmt(s.TapMin.Value) + " mm" : "–";
                tapMax.Right = s.TapMax.HasValue ? Fmt(s.TapMax.Value) + " mm" : "–";
            }

            // 补充说明：只要有 TapExtra（锥管/管螺纹工艺与口径说明）就展示并按宽度自适应高度；
            // 普通螺纹无范围时才显示通用提示；普通 M 有范围且无说明时保持效果图原样（隐藏 extra）。
            // v1.5.37：面板总高仅 150，塞不下「标准径 + 范围 + 说明」三段；说明改为
            // ① 计算值规格 → 标准径标题就地替换为徽标；② 其余说明 → 页面底部「标准/说明」行。
            tpExtra.Visible = false;
            tapStd.Small = (s.TapExtra ?? "").Contains("计算值") ? "计算值 · 75% 咬合率" : "标准径 · 推荐钻头";
            tapMin.Invalidate(); tapMax.Invalidate();

            // 脚注按类别动态（修复普通 M 误显“锥管螺纹”）
            bool pipe = (s.Category ?? "").Contains("管") ||
                        Regex.IsMatch(s.Designation ?? "", @"^(G|R|NPT|PT|PS|PF|RP|RC)\b", RegexOptions.IgnoreCase);
            lblTapFoot.Text = pipe
                ? "管螺纹攻丝后须用锥度塞规检验；标准径为推荐麻花钻直径，数据来自攻牙对照表。"
                : "2 级牙钻孔径范围；标准径即推荐麻花钻直径，数据来自螺丝攻牙钻孔径对照表。";
        }

        // 列表自绘：螺栓图标 + 规格；选中青绿圆角块（抗锯齿）、悬停浅灰块，四角与卡片同规格
        private void SpecRowPaint(int index, Graphics g, Rectangle bounds, bool sel, bool hover)
        {
            if (index < 0 || index >= _view.Count) return;
            var sp = _view[index];
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;

            // 行块统一左右各内缩 4px（与卡片 6px 圆角、10px 内边距呼应，左右对称、四角一致）
            // v1.6.3：行内上下留白必须等齐（用户：选中框没有在淡灰色中间、上下间隙不一样）。
            // 行高 45、底边那条 1px 发丝线算在行内，所以块高取 RowH-5：上留 2px、下留 2px 到发丝线，左右同为 4px。
            var rr = new RectangleF(bounds.X + 4, bounds.Y + 2, bounds.Width - 8, bounds.Height - 5);
            int radius = Theme.RadiusControl;
            if (sel)
            {
                using (var path = Glyph.RoundedRect(rr, radius))
                using (var bg = new SolidBrush(Theme.Teal))
                    g.FillPath(bg, path);
            }
            else
            {
                using (var path = Glyph.RoundedRect(rr, radius))
                using (var bg = new SolidBrush(hover ? Theme.HoverFill : Theme.CardBg))
                    g.FillPath(bg, path);
            }
            // 发丝线每一行都画（含选中/悬停行）——网格连续，块才能被判成「居中在两条线之间」
            if (index < _view.Count - 1)
            {
                // 线必须落成整 1px：关掉抗锯齿/半像素偏移，否则会糊成 2px 把下留白吃掉 1px
                var sm = g.SmoothingMode; var po = g.PixelOffsetMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.None;
                using (var pen = new Pen(Theme.CellLine, 1))   // 浅灰分隔线（两端内缩，不顶到圆角）
                    g.DrawLine(pen, bounds.X + 14, bounds.Bottom - 1, bounds.Right - 14, bounds.Bottom - 1);
                g.SmoothingMode = sm; g.PixelOffsetMode = po;
            }
            Color fg = sel ? Color.White : Theme.DeepInk;
            var icon = sel ? _boltWhite : _boltGray;
            g.DrawImage(icon, bounds.X + 14, bounds.Y + (bounds.Height - 22) / 2, 22, 22);
            var f = Theme.F(11.5f, sel ? FontStyle.Bold : FontStyle.Regular);   // 共享字体，不 Dispose
            using (var b = new SolidBrush(fg))
            {
                TextInk.DrawCentered(g, sp.Designation, f,
                    new Rectangle(bounds.X + 47, bounds.Y, Math.Max(10, bounds.Width - 62), bounds.Height), fg, TextInk.Align.Left);
            }
        }

        /// <summary>
        /// v1.6.3：规格列表行块几何自检（CI 专用）。把列表控件渲染到位图，量「选中行实底块」
        /// 到上一条发丝线、到下一条发丝线的留白是否等齐，并确认每一行都有发丝线。
        /// 输出形如：spec.gap=2/2 box=40 rows=4 hair=OK gap=OK
        /// </summary>
        public string SpecRowSelfTest()
        {
            if (specList == null || !specList.IsHandleCreated) return "spec.nolist";
            int sel = specList.SelectedIndex;
            if (sel < 1) sel = 1;                      // 取中间行，上下都有发丝线可比
            if (specList.Count < 3) return "spec.toofew";
            try
            {
                if (sel >= specList.Count - 1) sel = specList.Count - 2;
                specList.SelectedIndex = sel;
                Application.DoEvents();
            }
            catch { }

            using (var bmp = new Bitmap(Math.Max(1, specList.Width), Math.Max(1, specList.Height)))
            {
                specList.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                int x = Math.Max(20, bmp.Width - 40);   // 块内、避开文字与右侧滚动条车道；又在发丝线左右内缩范围之内
                int teal = Theme.Teal.ToArgb();
                Color cl = Theme.CellLine;
                int top = -1, bot = -1;
                int lineEndAbove = -1, lineStartBelow = -1, hairs = 0;
                bool inLine = false;
                for (int y = 0; y < bmp.Height; y++)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (c.ToArgb() == teal) { if (top < 0) top = y; bot = y; }
                    bool isLine = Math.Abs(c.R - cl.R) <= 8 && Math.Abs(c.G - cl.G) <= 8 && Math.Abs(c.B - cl.B) <= 8;
                    if (isLine)
                    {
                        if (!inLine) { hairs++; if (top >= 0 && bot >= 0 && y > bot && lineStartBelow < 0) lineStartBelow = y; }
                        inLine = true;
                        if (top < 0) lineEndAbove = y;
                    }
                    else inLine = false;
                }
                if (top < 0) return "spec.nofill";
                if (lineEndAbove < 0 || lineStartBelow < 0) return "spec.nohair";
                int gapTop = top - lineEndAbove - 1;
                int gapBot = lineStartBelow - bot - 1;
                int box = bot - top + 1;
                bool gapOk = gapTop == gapBot && gapTop >= 1 && gapTop <= 3;
                bool hairOk = hairs >= 3;
                return "spec.gap=" + gapTop + "/" + gapBot + " box=" + box + " rows=" + hairs +
                       " hair=" + (hairOk ? "OK" : "NG") + " gap=" + (gapOk ? "OK" : "NG");
            }
        }

        // ================= 数据加载 =================
        private void LoadCategory(int idx)
        {
            if (idx < 0 || idx >= _cats.Count) return;
            _lastCat = idx;
            _all = ThreadData.Build(_cats[idx]);
            ApplyFilter();
        }

        /// <summary>v1.6.8：列表底部外链图标——复制当前筛选结果的全部规格代号（与质量页「复制全部」同语义）。</summary>
        private void CopyAllSpecs()
        {
            string cat = cbCat == null ? "" : (cbCat.SelectedItem as string ?? "");
            if (_view == null || _view.Count == 0)
            {
                _tip.Text = "温馨提示：当前筛选没有规格可复制。";
                _tip.Invalidate();
                return;
            }
            string body = string.Join("\r\n", _view.Select(x => x.Designation).ToArray());
            bool ok = Theme.CopyTextQuiet(body);
            _tip.Text = ok
                ? "温馨提示：已复制 " + cat + " 的全部 " + _view.Count + " 条规格代号，可直接粘贴到表格或图纸说明。"
                : "温馨提示：剪贴板被其它程序占用，复制失败，请稍后重试。";
            _tip.Invalidate();
        }

        private void ApplyFilter()
        {
            string q = txtSearch == null ? "" : txtSearch.Text.Trim().ToLowerInvariant();
            _view = string.IsNullOrEmpty(q)
                ? _all.ToList()
                : _all.Where(s => (s.Designation ?? "").ToLowerInvariant().Contains(q)
                                || (s.Group ?? "").ToLowerInvariant().Contains(q)
                                || (s.Note ?? "").ToLowerInvariant().Contains(q)).ToList();
            specList.BeginUpdate();
            specList.Items.Clear();
            foreach (var s in _view) specList.Items.Add(s.Designation);
            specList.EndUpdate();
            lblListFoot.Text = "共 " + _view.Count + " 条 · " + (cbCat.SelectedItem as string ?? "");
            if (_view.Count > 0)
            {
                specList.ScrollTop();
                specList.SelectedIndex = 0;
                ShowSpec(_view[0]);
            }
            else
            {
                _cur = null;
                profile.Spec = null; profile.Invalidate();
                // v1.5.2：不再 Clear 单元格（缓存复用），仅清空文本，避免下次选中时表格空白
                if (_dimCells != null)
                    foreach (var l in _dimCells) if (l != null) l.Text = "";
                tapStd.Big = "–"; tapStd.Invalidate(); lblTapInfo.Text = "无匹配规格。";
                lblNote.Text = "无匹配规格。";
            }
        }

        private void ShowSpec(ThreadSpec s)
        {
            _cur = s;
            profile.Spec = s;
            profile.Invalidate();
            FillDimTable(s);
            FillTapPanel(s);
            string note = "标准/说明：" + (s.Note ?? "");
            if ((s.Drill4 ?? "").Contains("*") || (s.Drill5 ?? "").Contains("*") || (s.Drill6 ?? "").Contains("*"))
                note += "　＊带 * 的底孔径为按公制 ISO 咬合率（83% / 77.5% / 73.5%）推算的参考值。";
            if ((s.TapExtra ?? "").Contains("计算值"))
                note += "　＊标准径为计算值（75% 咬合率）。";
            // v1.5.57：E11 的淡色角标说明
            if (string.Equals(s.Designation, "E11", StringComparison.OrdinalIgnoreCase))
                note += "　＊带 * 的螺距与小径为行业通用值，GB/T 1406.1-2008 活页原文需付费，未逐字核对。";
            lblNote.Text = note;
        }

        private static string V(double? v) => v.HasValue ? Fmt(v.Value) : "–";
        private static string Fmt(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// v1.5.86（用户：边界缺失）：推荐底孔卡里的独立圆角块——标题条 / 标准径 / 「说明 + 数值」一行。
    /// 文字全部自绘，块内不放任何子控件：之前用 Label 时，Label 的矩形底会把块的 1px 上下边整条盖掉。
    /// 颜色在 OnPaint 现取 Theme，明暗切换（Arous 式只换色）无需重建控件树。
    /// </summary>
    internal class TapBlock : RoundPanel
    {
        public enum Kind { Title, Std, Row }
        public Kind Style = Kind.Row;
        public string Small = "", Big = "", Left = "", Right = "";

        private Font _fSmall, _fBigTitle, _fStdTop, _fLeft, _fRight;

        public TapBlock()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Style == Kind.Title) { FillColor = Theme.Teal; BorderColor = Theme.Teal; }
            else if (Style == Kind.Std) { FillColor = Theme.TealLight; BorderColor = Theme.CardLine; }
            else { FillColor = Theme.CardBg; BorderColor = Theme.CardLine; }

            base.OnPaint(e);   // 圆角底 + 1px 发丝边（半径读全局令牌）

            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            if (_fSmall == null)
            {
                _fSmall = Theme.F(10.1f, FontStyle.Bold);   // 标题条
                _fBigTitle = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Point);
                _fStdTop = Theme.F(8.6f, FontStyle.Bold);
                _fLeft = Theme.F(9.2f);
                _fRight = Theme.F(10.8f, FontStyle.Bold);
            }

            const TextFormatFlags Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            const TextFormatFlags LeftF = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            const TextFormatFlags RightF = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;

            if (Style == Kind.Title)
            {
                TextRenderer.DrawText(g, Big ?? "", _fSmall, new Rectangle(8, 0, Width - 16, Height), Color.White, Center);
                return;
            }
            if (Style == Kind.Std)
            {
                TextRenderer.DrawText(g, Small ?? "", _fStdTop, new Rectangle(8, 3, Width - 16, 15), Theme.TealDark, Center);
                TextRenderer.DrawText(g, Big ?? "", _fBigTitle, new Rectangle(6, 17, Width - 12, Height - 19), Theme.TealDark, Center);
                return;
            }
            TextRenderer.DrawText(g, Left ?? "", _fLeft, new Rectangle(10, 0, 84, Height), Theme.Sub, LeftF);
            TextRenderer.DrawText(g, Right ?? "", _fRight, new Rectangle(90, 0, Width - 100, Height), Theme.Ink, RightF);
        }
    }
}
