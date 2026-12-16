using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using static Toolbox.ToleranceTab;

namespace Toolbox
{
    /// <summary>公差查询（定稿效果图 01 极限偏差 + 02 配合公差）。
    /// 极限：左参数卡 + 错落分组公差带图（COLS 算法）+ 右下浮动结果卡；
    /// 配合：自绘分数矩阵（不存在格透明占位、三分区、优先绿块）+ 右侧大结果栏。</summary>
    public class ToleranceTab : UserControl
    {
        private Panel _lim, _fit;
        private ModeSwitch _swLim, _swFit;

        // 极限偏差
        private ComboBox _cbQType, _cbLetter, _cbGrade;
        private TextBox _txtSize;
        private BandMapBox _map;
        private Panel _float;
        private Label _lblNom, _lblLetter, _lblUp, _lblDn;
        private TipBar _tipLim;

        // 配合公差
        private OptBox _optHole, _optShaft;
        private TextBox _txtFitSize;
        private FitMatrixBox _matrix;
        private FitResultBox _fitResult;
        private TipBar _tipFit;

        private bool _ready;
        private bool _hole = true;   // v1.5.2：启动默认「孔偏差查询」（大写公差带）
        private string _letter = "H";
        private int _grade = 6;
        private double _nominal = 100;
        private int _fitRow = 1, _fitCol = 5; // 默认 H7/f6（f=index5）
        private bool _baseHole = true;

        // 效果图 01：错落公差带列定义 [字母, 起始等级, 结束等级, 列前额外间距]
        internal static readonly (string L, int G0, int G1, int Gap)[] Cols =
        {
            ("a",9,13,0),("b",9,13,0),("c",9,12,0),
            ("cd",5,10,26),("d",5,13,0),("e",5,10,0),("ef",3,10,0),("f",3,9,0),("fg",3,9,0),
            ("g",3,9,0),("h",2,14,0),("js",2,14,14),("j",5,10,0),
            ("k",3,13,26),("m",3,12,0),("n",3,10,0),("p",3,10,0),("r",3,10,0),("s",3,10,0),
            ("t",5,10,0),("u",5,10,0),("v",5,10,0),("x",5,10,0),("y",6,10,26),("z",6,10,0),
            ("za",7,11,0),("zb",7,11,0),("zc",7,12,0)
        };
        // 效果图 01 定制高亮集合（轴）
        internal static readonly HashSet<string> PrefAxis = new HashSet<string> {
            "h6","js6","k6","n6","p6","r6","s6","f7","h7","e8","d9","h9","h10","h11",
            "a11","b11","c11","a12","b12","c12" };
        internal static readonly HashSet<string> CommonAxis = new HashSet<string> {
            "h5","js5","k5","m5","n5","p5","r5","s5","t5","f6","m6","t6","u6","x6",
            "e7","js7","k7","m7","n7","p7","r7","s7","t7","u7","d8","f8","h8","e9","d10" };

        // 效果图 02：配合矩阵 19 列
        internal static readonly string[] FitLetters = { "a","b","c","d","e","f","g","h","js","k","m","n","p","r","s","t","u","v","x" };
        internal class FitRowDef
        {
            public string H; public int G; public string Start; public string[] Cells; public string[] Pref;
        }
        internal static readonly FitRowDef[] FitRows =
        {
            new FitRowDef{ H="H6", G=5, Start="f", Cells=new[]{"f","g","h","js","k","m","n","p","r","s","t"}, Pref=new string[0] },
            new FitRowDef{ H="H7", G=6, Start="f", Cells=new[]{"f","g","h","js","k","m","n","p","r","s","t","u","v","x"}, Pref=new[]{"g","h","k","n","p","s","u"} },
            new FitRowDef{ H="H8", G=7, Start="e", Cells=new[]{"e","f","g","h","js","k","m","n","p","r","s","t","u"}, Pref=new[]{"f","h"} },
            new FitRowDef{ H="H9", G=9, Start="c", Cells=new[]{"c","d","e","f","h"}, Pref=new[]{"d","h"} },
            new FitRowDef{ H="H10",G=10,Start="c", Cells=new[]{"c","d","e","f","h"}, Pref=new[]{"d"} },
            new FitRowDef{ H="H11",G=11,Start="a", Cells=new[]{"a","b","c","d","h"}, Pref=new[]{"c","h"} },
            new FitRowDef{ H="H12",G=12,Start="b", Cells=new[]{"b","c","d","e","f","g","h"}, Pref=new[]{"c","h"} },
        };

        public ToleranceTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            BuildLim();
            BuildFit();
            Controls.Add(_fit);
            Controls.Add(_lim);
            _ready = true;
            ShowMode(0);
            ComputeLimit();
            ComputeFit();
        }

        // ===================== 视图切换 =====================
        private void ShowMode(int mode)
        {
            _lim.Visible = mode == 0;
            _fit.Visible = mode == 1;
            _lim.BringToFront();
            _fit.BringToFront();
            if (mode == 0) _lim.BringToFront(); else _fit.BringToFront();
            if (_swLim != null) _swLim.Selected = mode;
            if (_swFit != null) _swFit.Selected = mode;
            if (_swLim != null) _swLim.Invalidate();
            if (_swFit != null) _swFit.Invalidate();
        }

        // ===================== 极限偏差视图 =====================
        private void BuildLim()
        {
            _lim = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };
            _tipLim = new TipBar();

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 10) };

            // v1.5.3：参数条 + 公差带图统一收进一张白卡片（黑框圆角）；卡片内顶部参数条、下方矩阵，中间浅灰分隔线
            var card = new RoundPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, FillColor = Color.White,
                BorderColor = Color.Black, Radius = -1, Padding = new Padding(14, 10, 14, 10)
            };

            // 顶部参数工具条（横向紧凑，替代原左侧 258 固定卡片，把横向空间让给公差带图）
            var topBar = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.White };
            BuildParams(topBar);

            _swLim = new ModeSwitch { Size = new Size(236, 30), Location = new Point(0, 4) };
            _swLim.Changed += m => ShowMode(m);
            var legend = new LegendBox { Size = new Size(340, 24), Location = new Point(0, 38) };
            topBar.Controls.Add(legend);
            topBar.Controls.Add(_swLim);
            topBar.Resize += (s, e) => LayoutTopBar(topBar);
            topBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Line });

            // 中间公差带图（Fill，占满 topBar 以下全部区域）
            var main = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            _map = new BandMapBox { Dock = DockStyle.Fill };
            _map.Picked += (l, g) => MapPicked(l, g);

            // 右下轻量结果（浮动、无框，贴近原版 CAP 极限页）：作为 _map 子控件保证显示在矩阵之上，
            // 并由 BandMapBox.OnPaint 回调按真实尺寸定位，规避浮动 Panel 在窗体首次布局前被定位到屏外的时序问题
            BuildFloat();
            _map.Controls.Add(_float);
            _map.OverlayLayout = PositionFloat;

            // Dock 顺序：Fill 先加，Top 后加（后加先停靠）
            main.Controls.Add(_map);
            card.Controls.Add(main);
            card.Controls.Add(topBar);

            body.Controls.Add(card);
            _lim.Controls.Add(body);
            _lim.Controls.Add(_tipLim);
        }

        // 顶部条右侧：切换器在第一行最右、图例在第二行最右（随宽度右对齐）
        private void LayoutTopBar(Panel topBar)
        {
            if (_swLim != null)
                _swLim.Location = new Point(topBar.ClientSize.Width - _swLim.Width - 2, 4);
            var legend = topBar.Controls.OfType<LegendBox>().FirstOrDefault();
            if (legend != null)
                legend.Location = new Point(topBar.ClientSize.Width - legend.Width - 2, 38);
        }

        private void BuildParams(Panel bar)
        {
            // 第一行（y=3, H=30）：查询类型 + 基本偏差 + 公差等级 + 公称尺寸。
            // v1.5.2：标签与控件同顶同高（垂直居中对齐）；组内间距 8、组间 26 并加 1px 竖分隔线，分组清晰。
            _cbQType = new ComboBox
            {
                Left = 0, Top = 3, Width = 150, Height = 30,
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                Font = Theme.F(11f, FontStyle.Bold), ForeColor = Theme.TealDark
            };
            _cbQType.Items.AddRange(new object[] { "轴偏差查询", "孔偏差查询" });
            _cbQType.SelectedIndex = 1;   // v1.5.2：默认孔偏差查询
            _cbQType.SelectedIndexChanged += (s, e) => QTypeChanged();
            bar.Controls.Add(_cbQType);

            AddGroupSep(bar, 162);
            AddBarLabel(bar, "基本偏差", 176);
            _cbLetter = new ComboBox { Left = 264, Top = 3, Width = 72, Height = 30, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = Theme.F(10.5f) };
            foreach (var l in Tol.HoleLetters) _cbLetter.Items.Add(l);
            _cbLetter.SelectedItem = "H";
            _cbLetter.SelectedIndexChanged += (s, e) => LetterChanged();
            bar.Controls.Add(_cbLetter);

            AddGroupSep(bar, 348);
            AddBarLabel(bar, "公差等级", 362);
            _cbGrade = new ComboBox { Left = 450, Top = 3, Width = 72, Height = 30, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = Theme.F(10.5f) };
            for (int g = 5; g <= 14; g++) _cbGrade.Items.Add("IT" + g);
            _cbGrade.SelectedItem = "IT6";
            _cbGrade.SelectedIndexChanged += (s, e) => GradeChanged();
            bar.Controls.Add(_cbGrade);

            AddGroupSep(bar, 534);
            AddBarLabel(bar, "公称尺寸", 548);
            _txtSize = new TextBox { Left = 636, Top = 3, Width = 72, Height = 30, Text = "100", Font = Theme.F(11f), BorderStyle = BorderStyle.FixedSingle };
            _txtSize.TextChanged += (s, e) => OnNominalChanged();
            bar.Controls.Add(_txtSize);
            // 单位紧跟输入框右侧（动态定位，避免写死坐标在高 DPI/宽字体下错位）；AutoSize 自适应文本宽度
            var unit = new Label { Text = "mm", Top = 7, AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(10f), ForeColor = Theme.Sub };
            unit.Left = _txtSize.Right + 8;
            bar.Controls.Add(unit);

            // 第二行（y=37）：显示全部代号
            var chkAll = new CheckBox
            {
                Left = 0, Top = 37, Width = 200, Height = 24,
                Text = "显示全部代号",
                Font = Theme.F(10f), ForeColor = Theme.Sub,
                Checked = false, Cursor = Cursors.Hand, BackColor = Color.Transparent
            };
            chkAll.CheckedChanged += (s, e) => _map.SetShowAll(chkAll.Checked);
            bar.Controls.Add(chkAll);
        }

        private static void AddBarLabel(Panel bar, string text, int x)
        {
            // 与 ComboBox/TextBox 同顶(Top=3)同高(30)、垂直居中；显式 AutoSize=false + 足够宽度，避免高 DPI/宽字体裁掉末字
            var l = new Label
            {
                Font = Theme.F(10.5f),
                AutoSize = false,
                Left = x, Top = 3, Width = 80, Height = 30,
                Text = text,
                ForeColor = Theme.Ink, TextAlign = ContentAlignment.MiddleLeft
            };
            bar.Controls.Add(l);
        }

        // 组间 1px 竖向分隔线（垂直居中于 30 高参数行），让“基本偏差 / 公差等级 / 公称尺寸”分组一目了然
        private static void AddGroupSep(Panel bar, int x)
        {
            var sep = new Panel
            {
                Left = x, Top = 7, Width = 1, Height = 22,
                BackColor = Color.FromArgb(0xC4, 0xCE, 0xD0)
            };
            bar.Controls.Add(sep);
        }

        private void BuildFloat()
        {
            // 右下浮动轻量结果（贴近原版 CAP u9）：白底无框、全黑字、放大字号；
            // 文字由 FloatPaint 自绘（精确基线对齐，规避多 Label 在高 DPI/缩放下的子像素错位与重叠伪影），作为 _map 子控件由 OnPaint 回调定位
            _float = new Panel
            {
                Size = new Size(372, 84),
                BackColor = Color.White
            };
            // 仅作数据载体（不加入控件树），Text 由 ComputeLimit 更新、FloatPaint 读取绘制
            _lblNom = new Label { Font = new Font("Segoe UI", 30f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Theme.Ink, Text = "100" };
            _lblLetter = new Label { Font = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Theme.Ink, Text = "H6" };
            _lblUp = new Label { Font = new Font("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Theme.Ink, Text = "+0" };
            _lblDn = new Label { Font = new Font("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Theme.Ink, Text = "−0.022" };
            var copyBtn = new Button
            {
                Size = new Size(32, 32), Location = new Point(332, 26), FlatStyle = FlatStyle.Flat,
                BackColor = Color.White, Cursor = Cursors.Hand, Text = "",
                Image = Glyph.Make(GlyphKind.Copy, Theme.Sub, 18, 1.7f), ImageAlign = ContentAlignment.MiddleCenter
            };
            copyBtn.FlatAppearance.BorderColor = Theme.Line;
            copyBtn.FlatAppearance.BorderSize = 1;
            copyBtn.Click += (s, e) => CopyLimit();
            _float.Controls.Add(copyBtn);
            _float.Paint += FloatPaint;
        }

        // 结果卡自绘：公称尺寸 + 代号（基线对齐）+ 上下偏差（左对齐），全黑轻量
        private void FloatPaint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);
            // v1.5.3：浮动结果加 1px 黑框，成为清晰的小结果卡（与全局卡片语言统一）
            using (var pen = new Pen(Color.Black, 1f))
                g.DrawRectangle(pen, 0.5f, 0.5f, _float.Width - 1, _float.Height - 1);
            using (var b = new SolidBrush(Theme.Ink))
            {
                var fNom = _lblNom.Font;
                var szNom = g.MeasureString(_lblNom.Text, fNom);

                var fLet = _lblLetter.Font;
                var szLet = g.MeasureString(_lblLetter.Text, fLet);

                var szUp = g.MeasureString(_lblUp.Text, _lblUp.Font);
                var szDn = g.MeasureString(_lblDn.Text, _lblDn.Font);
                float devW = Math.Max(szUp.Width, szDn.Width);

                // v1.5.2：结果整体右对齐到复制按钮左侧（原固定 nx=8 靠左，372 宽卡内右侧留白显偏左）
                float contentW = szNom.Width + 10 + szLet.Width + 30 + devW;
                float rightBound = 324f;   // 复制按钮位于 x=332，留 8px 间距
                float nx = Math.Max(8f, rightBound - contentW);
                float ny = 10;
                float baseY = ny + BaselineOffset(fNom);
                g.DrawString(_lblNom.Text, fNom, b, nx, ny);

                float lx = nx + szNom.Width + 10;
                float ly = baseY - BaselineOffset(fLet);   // 与公称尺寸同一基线
                g.DrawString(_lblLetter.Text, fLet, b, lx, ly);

                float dx = lx + szLet.Width + 30;
                g.DrawString(_lblUp.Text, _lblUp.Font, b, dx, 12);
                g.DrawString(_lblDn.Text, _lblDn.Font, b, dx, 40);
            }
        }

        private static float BaselineOffset(Font f)
        {
            var ff = f.FontFamily;
            return f.Size * ff.GetCellAscent(f.Style) / ff.GetEmHeight(f.Style);
        }

        // 浮动结果定位到矩阵右下角（错落矩阵在该区域天然留白）；幂等，避免移动子控件触发重绘循环
        private void PositionFloat()
        {
            if (_float == null || _float.Parent == null) return;
            var host = _float.Parent;
            if (host.ClientSize.Width <= 0 || host.ClientSize.Height <= 0) return;
            var loc = new Point(
                host.ClientSize.Width - _float.Width - 4,
                host.ClientSize.Height - _float.Height - 6);
            if (_float.Location != loc) _float.Location = loc;
        }

        // ===================== 配合公差视图 =====================
        private void BuildFit()
        {
            _fit = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };
            _tipFit = new TipBar();

            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 10) };

            // v1.5.3：参数条 + 配合矩阵/结果统一收进一张白卡片（黑框圆角）
            var card = new RoundPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, FillColor = Color.White,
                BorderColor = Color.Black, Radius = -1, Padding = new Padding(14, 10, 14, 10)
            };

            // 顶部条：左侧「基孔/基轴 + 公称尺寸」选项行（v1.5.2 第三轮：从右侧结果卡底部移到左上角，与极限偏差参数行同构），
            // 右侧为「极限偏差/配合公差」视图切换开关（固定 30 高、随宽度右对齐，复刻极限页 LayoutTopBar）。
            var top = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
            _swFit = new ModeSwitch { Size = new Size(250, 30), Location = new Point(0, 5) };
            _swFit.Changed += m => ShowMode(m);
            top.Controls.Add(_swFit);
            BuildFitOptions(top);
            top.Resize += (s, e) =>
            {
                _swFit.Location = new Point(top.ClientSize.Width - _swFit.Width - 2, 5);
            };
            top.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Line });

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var zone = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            _matrix = new FitMatrixBox { Dock = DockStyle.Fill };
            _matrix.Picked += (r, c) => MatrixPicked(r, c);
            zone.Controls.Add(_matrix);

            // v1.5.3：取消右侧独立结果卡（黑框），配合结果（图例+公式+复制）作为无边框覆盖层
            // 嵌入矩阵右下空白（FitMatrixBox.ResultRect），矩阵占满整行并放大铺满；位置随矩阵缩放动态计算。
            BuildFitOverlay();

            body.Controls.Add(zone);
            card.Controls.Add(body);
            card.Controls.Add(top);
            wrap.Controls.Add(card);
            _fit.Controls.Add(wrap);
            _fit.Controls.Add(_tipFit);
        }

        private void BuildFitOverlay()
        {
            // 结果覆盖层：白底、无边框，由 FitMatrixBox 定位到矩阵右下空白（ResultRect）。
            var overlay = new Panel
            {
                BackColor = Color.White,
                BorderStyle = BorderStyle.None,
                Padding = new Padding(12, 6, 10, 8)
            };

            // 2 行：图例(顶) / 大结果(填满)；基孔/基轴+公称尺寸选项行在顶部条 BuildFitOptions
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.White };
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // 0 图例
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // 1 大结果

            // 图例
            var legend = new Panel { Dock = DockStyle.Fill, Height = 28 };
            var gb = new Panel { Location = new Point(0, 3), Size = new Size(22, 22), BackColor = Theme.Green };
            var gl = new Label { Text = "优先选用配合", Font = Theme.F(11.25f), ForeColor = Theme.Sub, Location = new Point(30, 4), AutoSize = true };
            legend.Controls.Add(gb); legend.Controls.Add(gl);

            // 大结果
            var big = new Panel { Dock = DockStyle.Fill };
            _fitResult = new FitResultBox { Dock = DockStyle.Fill };
            var copyBtn = new Button
            {
                Size = new Size(38, 38), FlatStyle = FlatStyle.Flat, BackColor = Color.White,
                Cursor = Cursors.Hand, Text = "", Anchor = AnchorStyles.None,
                Image = Glyph.Make(GlyphKind.Copy, Theme.Sub, 21, 1.7f), ImageAlign = ContentAlignment.MiddleCenter
            };
            copyBtn.FlatAppearance.BorderSize = 0;
            copyBtn.Location = new Point(big.Width - 40, (big.Height - 38) / 2);
            copyBtn.Click += (s, e) => CopyFit();
            // 复制按钮垂直居中于结果区右侧，与结果块同一水平带（不再钉在顶部）
            big.Resize += (s, e) => copyBtn.Location = new Point(big.Width - 40, (big.Height - 38) / 2);
            big.Controls.Add(_fitResult);
            big.Controls.Add(copyBtn);
            copyBtn.BringToFront();   // 确保复制按钮位于 Dock=Fill 的自绘结果控件之上，不被遮挡

            tlp.Controls.Add(legend, 0, 0);
            tlp.Controls.Add(big, 0, 1);
            overlay.Controls.Add(tlp);
            _matrix.SetOverlay(overlay);
        }

        // 配合页顶部选项行（v1.5.2 第三轮：从右侧结果卡底部移到顶部条左侧，与极限偏差页参数行位置对齐）。
        // 坐标沿用原 opt 面板（高 40）内的布局，整体平移到 top（高 40），零坐标风险。
        private void BuildFitOptions(Panel host)
        {
            _optHole = new OptBox { Checked = true, Text = "基孔制配合", Width = 100, Height = 28, Location = new Point(0, 6) };
            _optShaft = new OptBox { Checked = false, Text = "基轴制配合", Width = 100, Height = 28, Location = new Point(104, 6) };
            _optHole.Changed += (s, e) => { if (_optHole.Checked) { _baseHole = true; _optShaft.Checked = false; SyncBase(); } };
            _optShaft.Changed += (s, e) => { if (_optShaft.Checked) { _baseHole = false; _optHole.Checked = false; SyncBase(); } };

            // 尺寸组（图标+标签+输入框+单位）。v1.5.3：输入框去黑框改下划线（与同一排纯文字协调），
            // 所有元素统一 28 高、Top=3（中心 y=17），mm 用固定高度 MiddleLeft，彻底消除与输入框的垂直错位；
            // 面板宽度按 mm 实际文本动态计算 + 右边距，杜绝高 DPI/宽字体下切掉第二个 m。
            var sizePanel = new Panel { Height = 34, Location = new Point(208, 3) };
            var pencil = new PictureBox { Image = Glyph.Make(GlyphKind.Pencil, Theme.Sub, 16, 1.7f), Location = new Point(0, 9), Size = new Size(16, 16) };
            var sizeLab = new Label { Text = "公称尺寸", Font = Theme.F(10.5f), ForeColor = Theme.Ink, AutoSize = false, Location = new Point(18, 3), Size = new Size(72, 28), TextAlign = ContentAlignment.MiddleLeft };
            _txtFitSize = new TextBox
            {
                Location = new Point(94, 3), Width = 44, Height = 28, Text = "100",
                Font = Theme.F(11f, FontStyle.Bold), TextAlign = HorizontalAlignment.Center,
                BorderStyle = BorderStyle.None
            };
            _txtFitSize.TextChanged += (s, e) => FitOnNominalChanged();
            // 下划线替代黑框：保留可编辑提示，视觉上与文字排协调
            var sizeUnderline = new Panel { Location = new Point(94, 30), Size = new Size(44, 1), BackColor = Theme.Line };
            var mm = new Label
            {
                Text = "mm", Font = Theme.F(10f), ForeColor = Theme.Sub, AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft, Location = new Point(_txtFitSize.Right + 8, 3), Size = new Size(34, 28)
            };
            sizePanel.Controls.Add(pencil); sizePanel.Controls.Add(sizeLab);
            sizePanel.Controls.Add(_txtFitSize); sizePanel.Controls.Add(sizeUnderline); sizePanel.Controls.Add(mm);
            int mmW = TextRenderer.MeasureText(mm.Text, mm.Font).Width;
            mm.Width = mmW + 6;
            sizePanel.Width = mm.Right + 12;

            host.Controls.Add(_optHole);
            host.Controls.Add(_optShaft);
            host.Controls.Add(sizePanel);
        }

        private void SyncBase()
        {
            if (_matrix == null) return;
            _matrix.BaseHole = _baseHole;
            _matrix.Invalidate();
            ComputeFit();
        }

        // ===================== 极限交互 =====================
        private void QTypeChanged()
        {
            if (!_ready || _cbQType == null) return;
            _hole = _cbQType.SelectedIndex == 1;
            string keep = _letter;
            _cbLetter.Items.Clear();
            var letters = _hole ? Tol.HoleLetters : Tol.ShaftLetters;
            foreach (var l in letters) _cbLetter.Items.Add(l);
            string target = letters.FirstOrDefault(l => string.Equals(l, keep, StringComparison.OrdinalIgnoreCase));
            if (target == null) target = _hole ? "H" : "h";
            _cbLetter.SelectedItem = target;
            _letter = target;
            if (_map != null) { _map.Hole = _hole; _map.Letter = _letter; _map.Grade = _grade; _map.Nominal = _nominal; _map.Invalidate(); }
            ComputeLimit();
        }

        private void LetterChanged()
        {
            if (!_ready || _cbLetter?.SelectedItem is not string l) return;
            _letter = l;
            if (_map != null) { _map.Letter = l; _map.Invalidate(); }
            ComputeLimit();
        }

        private void GradeChanged()
        {
            if (!_ready || _cbGrade?.SelectedItem is not string g) return;
            if (g.Length > 2 && int.TryParse(g.Substring(2), out int gr)) _grade = gr;
            if (_map != null) { _map.Grade = _grade; _map.Invalidate(); }
            ComputeLimit();
        }

        private void OnNominalChanged()
        {
            if (!_ready) return;
            _nominal = ParseNominal(_txtSize, 100);
            if (_map != null) { _map.Nominal = _nominal; _map.Invalidate(); }
            ComputeLimit();
        }

        private void MapPicked(string letter, int grade)
        {
            _letter = letter; _grade = grade;
            if (_cbLetter != null && _cbLetter.Items.Contains(letter)) _cbLetter.SelectedItem = letter;
            string gi = "IT" + grade;
            if (_cbGrade != null && _cbGrade.Items.Contains(gi)) _cbGrade.SelectedItem = gi;
            if (_map != null) { _map.Letter = letter; _map.Grade = grade; _map.Invalidate(); }
            ComputeLimit();
        }

        private void ComputeLimit()
        {
            if (_float == null || _map == null) return;
            _nominal = ParseNominal(_txtSize, 100);
            var b = Tol.CalcBand(_hole, _letter, _grade, _nominal);
            _map.Nominal = _nominal;
            _map.Hole = _hole;
            _map.Letter = _letter;
            _map.Grade = _grade;
            _map.Invalidate();

            _lblNom.Text = FmtNom(_nominal);
            _lblLetter.Text = b.Code;
            if (!b.Available)
            {
                _lblUp.Text = "—";
                _lblDn.Text = "未列";
                _tipLim.Text = $"Φ{FmtNom(_nominal)} {b.Code} 在当前公称尺寸段标准未列，请更换尺寸或代号。";
            }
            else
            {
                _lblUp.Text = FmtDevMm(b.Upper);
                _lblDn.Text = FmtDevMm(b.Lower);
                _tipLim.Text = $"通过计算 Φ{FmtNom(_nominal)} {b.Code} 得到{(_hole ? "孔" : "轴")}的上极限偏差：{FmtDevMm(b.Upper)}，下极限偏差：{FmtDevMm(b.Lower)}；最大尺寸：{Theme.FmtMm(b.Dmax)} mm，最小尺寸：{Theme.FmtMm(b.Dmin)} mm。点击网格中的公差带可联动结果。";
            }
            _tipLim.Invalidate();
            _float?.Invalidate();   // 结果卡改为自绘，文本更新后触发重绘
        }

        private void CopyLimit()
        {
            var b = Tol.CalcBand(_hole, _letter, _grade, _nominal);
            string s = b.Available
                ? $"Φ{FmtNom(_nominal)} {b.Code}：上偏差 {FmtDevMm(b.Upper)}，下偏差 {FmtDevMm(b.Lower)}；最大 {Theme.FmtMm(b.Dmax)} mm，最小 {Theme.FmtMm(b.Dmin)} mm（依据 GB/T 1800.1-2020 / ISO 286-1）"
                : $"Φ{FmtNom(_nominal)} {b.Code} 在该尺寸段标准未列。";
            Theme.CopyText(s, this);
        }

        // ===================== 配合交互 =====================
        private void MatrixPicked(int row, int col)
        {
            _fitRow = row; _fitCol = col;
            if (_matrix != null) { _matrix.SelRow = row; _matrix.SelCol = col; _matrix.Invalidate(); }
            ComputeFit();
        }

        private void FitOnNominalChanged()
        {
            if (!_ready) return;
            ComputeFit();
        }

        private void ComputeFit()
        {
            if (_fitResult == null || _matrix == null) return;
            double nom = ParseNominal(_txtFitSize, 100);
            var row = FitRows[_fitRow];
            int hGrade = int.Parse(row.H.Substring(1), CultureInfo.InvariantCulture);
            string hLetter, sLetter, holeCode, shaftCode;
            if (_baseHole)
            {
                hLetter = "H"; sLetter = FitLetters[_fitCol];
                holeCode = row.H; shaftCode = sLetter + row.G;
            }
            else
            {
                hLetter = FitLetters[_fitCol].ToUpperInvariant(); sLetter = "h";
                holeCode = hLetter + hGrade; shaftCode = "h" + row.G;
            }
            var fr = Tol.CalcFit(hLetter, hGrade, sLetter, row.G, nom);

            _matrix.Nominal = nom;
            _matrix.BaseHole = _baseHole;
            _matrix.SelRow = _fitRow;
            _matrix.SelCol = _fitCol;
            _matrix.Invalidate();

            _fitResult.Nominal = nom;
            _fitResult.HoleCode = holeCode;
            _fitResult.ShaftCode = shaftCode;
            _fitResult.HoleUp = fr.Hole.Upper;
            _fitResult.HoleLo = fr.Hole.Lower;
            _fitResult.ShaftUp = fr.Shaft.Upper;
            _fitResult.ShaftLo = fr.Shaft.Lower;
            if (fr.Kind == "间隙配合") { _fitResult.Clear1 = fr.MaxClear; _fitResult.Clear2 = fr.MinClear; }
            else if (fr.Kind == "过盈配合") { _fitResult.Clear1 = -fr.MaxInterf; _fitResult.Clear2 = -fr.MinInterf; }
            else { _fitResult.Clear1 = fr.MaxClear; _fitResult.Clear2 = -fr.MinInterf; }
            _fitResult.Kind = fr.Kind;
            _fitResult.Invalidate();

            string tip;
            if (fr.Kind == "间隙配合")
                tip = $"温馨提示：公称尺寸 Φ{FmtNom(nom)} {holeCode}/{shaftCode} 的配合公差为间隙配合，最大间隙 {Mm(fr.MaxClear)} mm，最小间隙 {Mm(fr.MinClear)} mm。点击矩阵中的配合代号可联动结果。";
            else if (fr.Kind == "过盈配合")
                tip = $"温馨提示：公称尺寸 Φ{FmtNom(nom)} {holeCode}/{shaftCode} 的配合公差为过盈配合，最大过盈 {Mm(fr.MaxInterf)} mm，最小过盈 {Mm(fr.MinInterf)} mm。点击矩阵中的配合代号可联动结果。";
            else
                tip = $"温馨提示：公称尺寸 Φ{FmtNom(nom)} {holeCode}/{shaftCode} 的配合公差为过渡配合，最大间隙 {Mm(fr.MaxClear)} mm，最大过盈 {Mm(fr.MinInterf)} mm。点击矩阵中的配合代号可联动结果。";
            _tipFit.Text = tip;
            _tipFit.Invalidate();
        }

        private void CopyFit()
        {
            double nom = ParseNominal(_txtFitSize, 100);
            var row = FitRows[_fitRow];
            int hGrade = int.Parse(row.H.Substring(1), CultureInfo.InvariantCulture);
            string hLetter, sLetter, holeCode, shaftCode;
            if (_baseHole) { hLetter = "H"; sLetter = FitLetters[_fitCol]; holeCode = row.H; shaftCode = sLetter + row.G; }
            else { hLetter = FitLetters[_fitCol].ToUpperInvariant(); sLetter = "h"; holeCode = hLetter + hGrade; shaftCode = "h" + row.G; }
            var fr = Tol.CalcFit(hLetter, hGrade, sLetter, row.G, nom);
            string s = $"Φ{FmtNom(nom)} {holeCode}/{shaftCode}（{fr.Kind}）：" +
                $"孔 {holeCode} {FmtDevMm(fr.Hole.Upper)}/{FmtDevMm(fr.Hole.Lower)}，" +
                $"轴 {shaftCode} {FmtDevMm(fr.Shaft.Upper)}/{FmtDevMm(fr.Shaft.Lower)}；" +
                (fr.Kind == "间隙配合" ? $"最大间隙 {Mm(fr.MaxClear)}，最小间隙 {Mm(fr.MinClear)} mm"
                : fr.Kind == "过盈配合" ? $"最大过盈 {Mm(fr.MaxInterf)}，最小过盈 {Mm(fr.MinInterf)} mm"
                : $"最大间隙 {Mm(fr.MaxClear)}，最大过盈 {Mm(fr.MinInterf)} mm") +
                "（依据 GB/T 1800.1-2020 / ISO 286-1）";
            Theme.CopyText(s, this);
        }

        // ===================== 工具 =====================
        internal static double ParseNominal(TextBox tb, double fallback)
        {
            if (tb != null && double.TryParse(tb.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double v) && v > 0)
                return v;
            return fallback;
        }
        internal static string FmtNom(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        internal static string Mm(int um) => (Math.Abs(um) / 1000.0).ToString("0.000", CultureInfo.InvariantCulture);
        internal static string FmtDevMm(int um)
        {
            if (um == 0) return "0";
            string sign = um > 0 ? "+" : "−";
            return sign + (Math.Abs(um) / 1000.0).ToString("0.000", CultureInfo.InvariantCulture);
        }
    }

    // ===================== 右上角文字切换 =====================
    /// <summary>极限/配合切换：容器自绘分隔符与选中下划线，内部为真实 Button（UIA 可点击，CI 可逐子页截图）。</summary>
    internal class ModeSwitch : Panel
    {
        private int _selected;
        /// <summary>当前选中项；赋值即同步内部按钮高亮并重绘（不触发 Changed，事件仅由用户点击触发）。</summary>
        public int Selected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                if (_btns != null)
                    for (int i = 0; i < _btns.Length; i++) _btns[i].Active = i == value;
                Invalidate();
            }
        }
        public event Action<int> Changed;
        private readonly ModeBtn[] _btns;
        private readonly string[] _items = { "极限偏差", "配合公差" };
        private int _sepX = -1;

        public ModeSwitch()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            _btns = new ModeBtn[2];
            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                var b = new ModeBtn(_items[i]) { Cursor = Cursors.Hand };
                b.Click += (s, e) => Select(idx);
                _btns[i] = b;
                Controls.Add(b);
            }
            _btns[0].Active = true;
        }

        public void Select(int idx)
        {
            if (idx < 0 || idx >= 2 || idx == Selected) return;
            Selected = idx; // 走属性 setter：同步按钮高亮 + 重绘
            Changed?.Invoke(idx);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutButtons();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutButtons();
        }

        private void LayoutButtons()
        {
            if (_btns == null || Width <= 0 || Height <= 0) return;
            using (var g = CreateGraphics())
            {
                var fOn = Theme.F(12.75f, FontStyle.Bold);
                var fOff = Theme.F(12f, FontStyle.Regular);
                int w0 = TextRenderer.MeasureText(g, _items[0], fOn).Width + 12;
                int w1 = TextRenderer.MeasureText(g, _items[1], fOff).Width + 12;
                const int gap = 14, sepW = 12;
                int totalW = w0 + gap + sepW + gap + w1;
                int x = Width - totalW;
                _btns[0].Bounds = new Rectangle(x, 0, w0, Height);
                x += w0 + gap;
                _sepX = x + sepW / 2;
                x += sepW + gap;
                _btns[1].Bounds = new Rectangle(x, 0, w1, Height);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            if (_sepX > 0)
            {
                using (var penSep = new Pen(Color.FromArgb(0xC4, 0xCC, 0xD0), 1f))
                    g.DrawLine(penSep, _sepX, 6, _sepX, Height - 9);
            }
            if (Selected >= 0 && Selected < 2)
            {
                var b = _btns[Selected];
                using (var br = new SolidBrush(Theme.Teal))
                    g.FillRectangle(br, b.Left + 5, Height - 4, b.Width - 10, 3);
            }
        }

        private class ModeBtn : Button
        {
            public bool Active;
            public ModeBtn(string text)
            {
                Text = text;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                FlatAppearance.MouseOverBackColor = Color.White;
                FlatAppearance.MouseDownBackColor = Color.White;
                BackColor = Color.White;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                g.Clear(BackColor);
                using (var f = Theme.F(12.75f, Active ? FontStyle.Bold : FontStyle.Regular))
                using (var b = new SolidBrush(Active ? Theme.Ink : Theme.Weak))
                {
                    var sf = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center,
                        FormatFlags = StringFormatFlags.NoWrap
                    };
                    g.DrawString(Text, f, b, new RectangleF(0, 0, Width, Height - 3), sf);
                }
            }
        }
    }

    // ===================== 图例 =====================
    internal class LegendBox : Control
    {
        public LegendBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            using (var f = Theme.F(9.75f))
            using (var b = new SolidBrush(Theme.Sub))
            using (var bb = new SolidBrush(Theme.Blue))
            using (var bg = new SolidBrush(Theme.Green))
            {
                var s1 = "常用公差带"; var s2 = "优先选用公差带";
                var w1 = g.MeasureString(s1, f).Width;
                var w2 = g.MeasureString(s2, f).Width;
                float gap = 18, box = 15, ib = 6;
                float total = box + ib + w1 + gap + box + ib + w2;
                float x = Width - total;
                float y = (Height - box) / 2;
                g.FillRectangle(bb, x, y, box, box);
                g.DrawString(s1, f, b, x + box + ib, y - 1);
                x += box + ib + w1 + gap;
                g.FillRectangle(bg, x, y, box, box);
                g.DrawString(s2, f, b, x + box + ib, y - 1);
            }
        }
    }

    // ===================== 错落公差带图 =====================
    internal class BandMapBox : Control
    {
        public bool Hole;
        public string Letter = "h";
        public int Grade = 6;
        public double Nominal = 100;
        public event Action<string, int> Picked;
        /// <summary>每次矩阵绘制后回调：用于按当前真实尺寸定位浮动结果卡（OnPaint 时尺寸必为最终值，规避窗体首次布局前的定位时序问题）。</summary>
        public Action OverlayLayout;

        private const float CW = 40, CH = 28, GX = 6, GY = 6;
        private float _totalW, _totalH;
        public bool ShowAllColumns;
        private readonly List<RectangleF> _hit = new List<RectangleF>();
        private readonly List<string> _hitCode = new List<string>();

        public BandMapBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            RecalcSize();
        }

        private IEnumerable<(string L, int G0, int G1, int Gap)> ActiveCols()
        {
            if (ShowAllColumns) return ToleranceTab.Cols;
            var list = new List<(string L, int G0, int G1, int Gap)>();
            foreach (var c in ToleranceTab.Cols)
            {
                if (c.L == "y") break;
                list.Add(c);
            }
            return list;
        }

        private void RecalcSize()
        {
            int x = 0, maxG = 14;
            foreach (var c in ActiveCols()) { x += c.Gap; x += (int)(CW + GX); }
            _totalW = x - GX;
            _totalH = (maxG - 1) * (CH + GY) + CH;
        }

        public void SetShowAll(bool v)
        {
            ShowAllColumns = v;
            RecalcSize();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            _hit.Clear(); _hitCode.Clear();

            // 矩阵用满 topBar 以下区域：宽度受限时左对齐铺满，高度方向顶部对齐（右下留白给浮动结果）
            float scale = Math.Min((Width - 16) / _totalW, (Height - 16) / _totalH);
            if (scale <= 0.5f) scale = 0.5f;
            if (scale > 1.2f) scale = 1.2f;
            float ox = (_totalW * scale >= Width - 20) ? 8f : (Width - _totalW * scale) / 2f;
            if (ox < 6) ox = 6;
            float oy = 6f;

            g.TranslateTransform(ox, oy);
            g.ScaleTransform(scale, scale);

            using (var f = new Font("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var penBorder = new Pen(Color.FromArgb(0xC7, 0xD0, 0xD4), 1f / scale))
            using (var penSel = new Pen(Theme.TealDark, 2.5f / scale))
            using (var bWhite = new SolidBrush(Color.White))
            using (var bBlue = new SolidBrush(Theme.Blue))
            using (var bGreen = new SolidBrush(Theme.Green))
            using (var bInk = new SolidBrush(Color.FromArgb(0x3A, 0x44, 0x4B)))
            using (var bWhiteTxt = new SolidBrush(Color.White))
            {
                // 格子圆角跟随全局设置：直角模式=0，圆角模式取较小半径（不写死 R 角）
                float cellR = Theme.CornerRadius > 0 ? Math.Min(4f, Theme.CornerRadius * 0.5f) : 0f;
                int x = 0;
                foreach (var c in ActiveCols())
                {
                    x += c.Gap;
                    for (int gr = c.G0; gr <= c.G1; gr++)
                    {
                        int top = (gr - 1) * (int)(CH + GY);
                        string letter = Hole ? c.L.ToUpperInvariant() : c.L;
                        string code = letter + gr.ToString(CultureInfo.InvariantCulture);
                        var rect = new Rectangle(x, top, (int)CW, (int)CH);

                        bool pref = Hole ? Tol.PrefHole.Contains(code) : ToleranceTab.PrefAxis.Contains(code);
                        bool common = Hole ? Tol.CommonHole.Contains(code) : ToleranceTab.CommonAxis.Contains(code);
                        Brush bg = pref ? bGreen : common ? bBlue : bWhite;
                        Brush fg = (pref || common) ? bWhiteTxt : bInk;

                        var path = RoundRect(rect, cellR);
                        g.FillPath(bg, path);
                        g.DrawPath(penBorder, path);
                        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                        g.DrawString(code, f, fg, rect, sf);

                        if (code == Letter + Grade.ToString(CultureInfo.InvariantCulture))
                        {
                            var sel = new RectangleF(rect.X + 1.2f, rect.Y + 1.2f, rect.Width - 2.4f, rect.Height - 2.4f);
                            g.DrawPath(penSel, RoundRect(sel, cellR));
                        }

                        _hit.Add(new RectangleF(ox + rect.X * scale, oy + rect.Y * scale, rect.Width * scale, rect.Height * scale));
                        _hitCode.Add(code);
                    }
                    x += (int)(CW + GX);
                }
            }

            // 矩阵绘制完成后，按当前真实尺寸校正浮动结果卡位置（_float 是本子控件，层级在矩阵之上）
            OverlayLayout?.Invoke();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            for (int i = 0; i < _hit.Count; i++)
            {
                if (_hit[i].Contains(e.Location))
                {
                    var m = Regex.Match(_hitCode[i], @"^([A-Za-z]+)(\d+)$");
                    if (m.Success)
                    {
                        Picked?.Invoke(m.Groups[1].Value, int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
                    }
                    return;
                }
            }
        }

        internal static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            if (r.Width <= 0 || r.Height <= 0)
            {
                p.AddRectangle(new RectangleF(r.X, r.Y, Math.Max(0, r.Width), Math.Max(0, r.Height)));
                return p;
            }
            float d = Math.Max(0f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            if (d <= 0.01f)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // ===================== 分数配合矩阵 =====================
    internal class FitMatrixBox : Control
    {
        public bool BaseHole = true;
        public int SelRow = 1, SelCol = 5;
        public double Nominal = 100;
        public event Action<int, int> Picked;

        private const float RH = 42, CW = 32, AH = 22, CH = 24, ZH = 24, DH = 56;
        private const float TW = RH + 19 * CW;   // 650
        private const float TH = AH + CH + ZH + 7 * DH; // 462（v1.5.2 改高瘦格子，贴近 u10，矩阵更高更饱满）

        // v1.5.3：右下结果覆盖层的逻辑矩形（矩阵未缩放坐标系）。经 FitRows 逐行核对：
        // x≥300（js 列 index8 左缘 298 以右）、y≥240（H9 行顶 238 起）的区域，H9–H12 四行均无数据格子，
        // 可安全放置「优先选用配合 + 结果公式 + 复制」覆盖层，不遮挡任何配合代号。
        private static readonly RectangleF ResultRect = new RectangleF(300, 240, 346, 220);
        private Control _overlay;
        private float _scale = 1f, _ox = 6f, _oy = 8f;

        public void SetOverlay(Control overlay)
        {
            _overlay = overlay;
            if (overlay == null) return;
            if (!Controls.Contains(overlay)) Controls.Add(overlay);
            overlay.Visible = false;   // 首次 OnPaint 算出真实缩放后再显示，避免在 (0,0) 闪现
            PositionOverlay();
        }

        // 按矩阵当前缩放/偏移，把覆盖层精确放到右下空白（控件坐标）；Bounds 不变不重复赋值，避免布局循环。
        private void PositionOverlay()
        {
            if (_overlay == null) return;
            var b = Rectangle.Round(new RectangleF(
                _ox + ResultRect.X * _scale,
                _oy + ResultRect.Y * _scale,
                ResultRect.Width * _scale,
                ResultRect.Height * _scale));
            if (_overlay.Bounds != b) _overlay.Bounds = b;
            if (!_overlay.Visible) _overlay.Visible = true;
        }

        private readonly List<RectangleF> _hit = new List<RectangleF>();
        private readonly List<int> _hitRow = new List<int>();
        private readonly List<int> _hitCol = new List<int>();

        public FitMatrixBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            _hit.Clear(); _hitRow.Clear(); _hitCol.Clear();

            float scale = Math.Min((Width - 12) / TW, (Height - 12) / TH);
            if (scale <= 0) scale = 0.5f;
            if (scale > 1.8f) scale = 1.8f;   // v1.5.3：移除右侧结果卡后矩阵占满整行，放宽上限让大屏更饱满
            float ox = (TW * scale >= Width - 16) ? 6f : (Width - TW * scale) / 2f;
            if (ox < 6) ox = 6;
            float oy = 8f;   // 顶部对齐，留白集中到底部（贴近 u10 原版）
            _scale = scale; _ox = ox; _oy = oy;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(scale, scale);

            using (var fNum = new Font("Segoe UI", 12.5f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var fNumB = new Font("Segoe UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fCn = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var fCnB = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fRow = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fZone = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bHead = new SolidBrush(Color.FromArgb(0xF2, 0xF6, 0xF6)))
            using (var bCol = new SolidBrush(Color.FromArgb(0xF7, 0xFA, 0xFA)))
            using (var bZone = new SolidBrush(Color.FromArgb(0xFB, 0xFD, 0xFD)))
            using (var bWhite = new SolidBrush(Color.White))
            using (var bGreen = new SolidBrush(Theme.Green))
            using (var bInk = new SolidBrush(Color.FromArgb(0x2B, 0x33, 0x38)))
            using (var bSub = new SolidBrush(Theme.Sub))
            using (var bWhiteTxt = new SolidBrush(Color.White))
            using (var penCell = new Pen(Color.FromArgb(0xC9, 0xD2, 0xD6), 1f / scale))
            using (var penZone = new Pen(Color.FromArgb(0xC9, 0xD2, 0xD6), 1.5f / scale))
            using (var penSel = new Pen(Theme.TealDark, 2.5f / scale))
            using (var penBar = new Pen(Color.FromArgb(0x9A, 0xA4, 0xAB), 1f / scale))
            using (var penBarW = new Pen(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF), 1f / scale))
            {
                var sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

                // 角头（跨 axis+col 两行）
                var corner = new RectangleF(0, 0, RH, AH + CH);
                g.FillRectangle(bHead, corner);
                g.DrawRectangle(penCell, corner.X, corner.Y, corner.Width, corner.Height);
                string cornerTxt = BaseHole ? "基准\n孔" : "基准\n轴";
                g.DrawString(cornerTxt, fCn, bSub, corner, sfC);

                // axis 行
                var axis = new RectangleF(RH, 0, 19 * CW, AH);
                g.FillRectangle(bHead, axis);
                g.DrawRectangle(penCell, axis.X, axis.Y, axis.Width, axis.Height);
                g.DrawString(BaseHole ? "轴" : "孔", fCnB, bSub, axis, sfC);

                // 列头
                for (int ci = 0; ci < 19; ci++)
                {
                    var r = new RectangleF(RH + ci * CW, AH, CW, CH);
                    g.FillRectangle(bCol, r);
                    g.DrawRectangle(penCell, r.X, r.Y, r.Width, r.Height);
                    string lab = BaseHole ? FitLetters[ci] : FitLetters[ci].ToUpperInvariant();
                    g.DrawString(lab, fNumB, bInk, r, sfC);
                }

                // 分区行
                var zoneY = AH + CH;
                g.FillRectangle(bZone, 0, zoneY, RH, ZH);
                var zones = new[] {
                    new { Name = "间 隙 配 合", Start = 0, Span = 8 },
                    new { Name = "过 渡 配 合", Start = 8, Span = 4 },
                    new { Name = "过 盈 配 合", Start = 12, Span = 7 }
                };
                foreach (var z in zones)
                {
                    var r = new RectangleF(RH + z.Start * CW, zoneY, z.Span * CW, ZH);
                    g.FillRectangle(bZone, r);
                    g.DrawLine(penZone, r.X, r.Bottom, r.Right, r.Bottom);
                    g.DrawString(z.Name, fZone, bSub, r, sfC);
                }

                // 数据行
                for (int ri = 0; ri < FitRows.Length; ri++)
                {
                    var row = FitRows[ri];
                    float ry = AH + CH + ZH + ri * DH;
                    // 行头
                    var rh = new RectangleF(0, ry, RH, DH);
                    g.FillRectangle(bHead, rh);
                    g.DrawRectangle(penCell, rh.X, rh.Y, rh.Width, rh.Height);
                    string rowHead = BaseHole ? row.H : "h" + row.G.ToString(CultureInfo.InvariantCulture);
                    g.DrawString(rowHead, fRow, bInk, rh, sfC);

                    int startIdx = Array.IndexOf(FitLetters, row.Start);
                    int hGrade = int.Parse(row.H.Substring(1), CultureInfo.InvariantCulture);

                    for (int ci = 0; ci < 19; ci++)
                    {
                        string letter = FitLetters[ci];
                        bool exists = ci >= startIdx && Array.IndexOf(row.Cells, letter) >= 0;
                        if (!exists) continue;

                        var cell = new RectangleF(RH + ci * CW, ry, CW, DH);
                        bool pref = Array.IndexOf(row.Pref, letter) >= 0;
                        g.FillRectangle(pref ? bGreen : bWhite, cell);
                        g.DrawRectangle(pref ? penZone : penCell, cell.X, cell.Y, cell.Width, cell.Height);

                        string topCode, botCode;
                        if (BaseHole) { topCode = row.H; botCode = letter + row.G.ToString(CultureInfo.InvariantCulture); }
                        else { topCode = letter.ToUpperInvariant() + hGrade.ToString(CultureInfo.InvariantCulture); botCode = "h" + row.G.ToString(CultureInfo.InvariantCulture); }

                        var txtBrush = pref ? bWhiteTxt : bInk;
                        // 上代号
                        g.DrawString(topCode, fNumB, txtBrush, new RectangleF(cell.X, cell.Y + 2, cell.Width, 16), sfC);
                        // 横线（78%）
                        float barX1 = cell.X + cell.Width * 0.11f, barX2 = cell.Right - cell.Width * 0.11f;
                        float barY = cell.Y + DH / 2f;
                        g.DrawLine(pref ? penBarW : penBar, barX1, barY, barX2, barY);
                        // 下代号
                        g.DrawString(botCode, fNum, txtBrush, new RectangleF(cell.X, cell.Y + DH - 18, cell.Width, 16), sfC);

                        if (ri == SelRow && ci == SelCol)
                        {
                            var sel = new RectangleF(cell.X + 1.2f, cell.Y + 1.2f, cell.Width - 2.4f, cell.Height - 2.4f);
                            g.DrawRectangle(penSel, sel.X, sel.Y, sel.Width, sel.Height);
                        }

                        _hit.Add(new RectangleF(ox + cell.X * scale, oy + cell.Y * scale, cell.Width * scale, cell.Height * scale));
                        _hitRow.Add(ri); _hitCol.Add(ci);
                    }
                }
            }
            PositionOverlay();   // 矩阵绘制完成后，按最新缩放定位右下结果覆盖层
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            for (int i = 0; i < _hit.Count; i++)
            {
                if (_hit[i].Contains(e.Location))
                {
                    Picked?.Invoke(_hitRow[i], _hitCol[i]);
                    return;
                }
            }
        }
    }

    // ===================== 右侧大结果（自绘，防重叠） =====================
    internal class FitResultBox : Control
    {
        public double Nominal;
        public string HoleCode = "H7", ShaftCode = "f6", Kind = "间隙配合";
        public int HoleUp, HoleLo, ShaftUp, ShaftLo, Clear1, Clear2;

        public FitResultBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            using (var fNom = new Font("Segoe UI", 33f, FontStyle.Bold, GraphicsUnit.Point))
            using (var fFrac = new Font("Georgia", 27f, FontStyle.Italic, GraphicsUnit.Point))
            using (var fDev = new Font("Segoe UI", 16.5f, FontStyle.Bold, GraphicsUnit.Point))
            using (var fClear = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Point))
            using (var bInk = new SolidBrush(Color.FromArgb(0x2B, 0x33, 0x38)))
            using (var penBar = new Pen(Color.FromArgb(0x2B, 0x33, 0x38), 2.5f))
            using (var penBar2 = new Pen(Color.FromArgb(0x2B, 0x33, 0x38), 2f))
            {
                string nom = ToleranceTab.FmtNom(Nominal);
                string hu = ToleranceTab.FmtDevMm(HoleUp), hl = ToleranceTab.FmtDevMm(HoleLo);
                string su = ToleranceTab.FmtDevMm(ShaftUp), sl = ToleranceTab.FmtDevMm(ShaftLo);
                string c1 = ToleranceTab.FmtDevMm(Clear1), c2 = ToleranceTab.FmtDevMm(Clear2);

                var szNom = g.MeasureString(nom, fNom);
                var szFracT = g.MeasureString(HoleCode, fFrac);
                var szFracB = g.MeasureString(ShaftCode, fFrac);
                float fracW = Math.Max(szFracT.Width, szFracB.Width);
                float fracH = szFracT.Height + 3 + 2.5f + 3 + szFracB.Height;
                var devLines = new[] { hu, hl, su, sl };
                float devW = 0, devH = 0;
                foreach (var s in devLines) { var z = g.MeasureString(s, fDev); devW = Math.Max(devW, z.Width); devH += z.Height; }
                devH += 3 + 2 + 3;
                var szC1 = g.MeasureString(c1, fClear);
                var szC2 = g.MeasureString(c2, fClear);
                float clearW = Math.Max(szC1.Width, szC2.Width);
                float clearH = szC1.Height + 4 + szC2.Height;

                float gap = 12;
                float totalW = szNom.Width + gap + fracW + gap + devW + gap + clearW;
                float availW = Width - 48; // 右侧留给垂直居中的复制按钮（38）+ 间距
                float scale = Math.Min(1.32f, availW / totalW);   // v1.5.2：宽度富余时放大结果，消除“信息偏小”
                if (scale <= 0) scale = 0.5f;

                float contentH = Math.Max(szNom.Height, Math.Max(fracH, Math.Max(devH, clearH)));
                // v1.5.2：结果贴右对齐到复制按钮左侧（用户要求“往右移动一些”），不再居中/靠左
                float contentW = totalW * scale;
                float tx = Math.Max(2f, Width - 48 - contentW);
                float ty = (Height - contentH * scale) / 2f;
                g.TranslateTransform(tx, ty);
                g.ScaleTransform(scale, scale);

                float x = 0;
                // 公称尺寸（垂直居中）
                g.DrawString(nom, fNom, bInk, x, (contentH - szNom.Height) / 2f);
                x += szNom.Width + gap;

                // 分数
                float fy = (contentH - fracH) / 2f;
                g.DrawString(HoleCode, fFrac, bInk, x + (fracW - szFracT.Width) / 2f, fy);
                g.DrawLine(penBar, x, fy + szFracT.Height + 3, x + fracW, fy + szFracT.Height + 3);
                g.DrawString(ShaftCode, fFrac, bInk, x + (fracW - szFracB.Width) / 2f, fy + szFracT.Height + 3 + 2.5f + 3);
                x += fracW + gap;

                // 偏差列（孔上/下 + 分隔线 + 轴上/下）
                float dy = (contentH - devH) / 2f;
                float lineY = dy;
                g.DrawString(hu, fDev, bInk, x, lineY); lineY += g.MeasureString(hu, fDev).Height;
                g.DrawString(hl, fDev, bInk, x, lineY); lineY += g.MeasureString(hl, fDev).Height + 3;
                g.DrawLine(penBar2, x, lineY, x + devW, lineY); lineY += 2 + 3;
                g.DrawString(su, fDev, bInk, x, lineY); lineY += g.MeasureString(su, fDev).Height;
                g.DrawString(sl, fDev, bInk, x, lineY);
                x += devW + gap;

                // 间隙/过盈列
                float cy = (contentH - clearH) / 2f;
                g.DrawString(c1, fClear, bInk, x, cy);
                g.DrawString(c2, fClear, bInk, x, cy + szC1.Height + 4);
            }
        }
    }

    // ===================== 基孔/基轴 方框单选 =====================
    internal class OptBox : Control
    {
        private bool _checked;
        // v1.5.2：改为属性，setter 自动重绘——修复互斥时把对方 Checked 置 false 后旧勾残留（两项同时选中）
        public bool Checked
        {
            get => _checked;
            set { if (_checked != value) { _checked = value; Invalidate(); } }
        }
        public event EventHandler Changed;
        public OptBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            var box = new Rectangle(0, (Height - 16) / 2, 16, 16);
            if (Checked)
            {
                using (var b = new SolidBrush(Theme.Ink)) g.FillRectangle(b, box);
                using (var p = new Pen(Color.White, 2f))
                {
                    g.DrawLine(p, box.X + 3.5f, box.Y + 8.5f, box.X + 6.5f, box.Y + 11.5f);
                    g.DrawLine(p, box.X + 6.5f, box.Y + 11.5f, box.X + 12.5f, box.Y + 4.5f);
                }
            }
            else
            {
                using (var p = new Pen(Color.FromArgb(0x8A, 0x95, 0x9B), 2f))
                    g.DrawRectangle(p, box.X + 1, box.Y + 1, box.Width - 2, box.Height - 2);
            }
            using (var f = Theme.F(10.9f))
            using (var b = new SolidBrush(Theme.Ink))
                g.DrawString(Text, f, b, 22, (Height - 20) / 2f);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Checked = true;
            Invalidate();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    // ===================== 圆角卡片 =====================
    internal class RoundPanel : Panel
    {
        // -1 = 跟随全局 Theme.CornerRadius（设置页直角/圆角实时生效）；>=0 = 显式半径
        public int Radius = -1;
        public Color FillColor = Color.White;
        public Color BorderColor = Theme.Line;

        public int EffectiveRadius => Radius < 0 ? Theme.CornerRadius : Radius;

        public RoundPanel()
        {
            // v1.5.2：不再用 Region 硬裁剪——Region 边缘是 1-bit 像素掩码、无抗锯齿，是 Win11 下 R 角锯齿根源。
            // 改为 OnPaint 抗锯齿自绘；子控件由使用方通过 Padding 内缩到圆角弧以内，避免溢出。
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            Invalidate();
        }

        /// <summary>设置页切换圆角/直角后调用：半径在 OnPaint 实时读取，仅需重绘。</summary>
        public void RefreshRadius()
        {
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            try
            {
                // 圆角外四角用父容器底色铺满（本页父容器均为不透明白底），保证弧边平滑、不露透明/黑边
                Color corner = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : FillColor;
                using (var b0 = new SolidBrush(corner))
                    g.FillRectangle(b0, ClientRectangle);

                int r = EffectiveRadius;
                var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
                if (r <= 0)
                {
                    using (var b = new SolidBrush(FillColor))
                    using (var p = new Pen(BorderColor, 1f))
                    {
                        g.FillRectangle(b, rect);
                        g.DrawRectangle(p, rect.X, rect.Y, rect.Width, rect.Height);
                    }
                }
                else
                {
                    using (var path = BandMapBox.RoundRect(rect, r))
                    using (var b = new SolidBrush(FillColor))
                    using (var p = new Pen(BorderColor, 1f))
                    {
                        g.FillPath(b, path);
                        g.DrawPath(p, path);
                    }
                }
            }
            catch { }
            base.OnPaint(e);
        }
    }
}
