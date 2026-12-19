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
    /// 配合：自绘分数矩阵（不存在格透明占位、三分区、优先绿块）+ 右下空白内嵌结果区。</summary>
    public class ToleranceTab : UserControl
    {
        private Panel _lim, _fit;
        private ModeSwitch _swLim, _swFit;

        // 极限偏差
        private ComboBox _cbQType, _cbLetter, _cbGrade;
        private NominalField _nominalFieldLim;
        private BandMapBox _map;
        private Panel _float;
        private RoundButton _copyBtn;
        private Label _lblNom, _lblLetter, _lblUp, _lblDn;
        private TipBar _tipLim;

        // 配合公差
        private OptBox _optHole, _optShaft;
        private NominalField _nominalField;
        private FitMatrixBox _matrix;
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
            _tipLim = new TipBar { CardStyle = true, Height = 40 };

            // Arous 风格：选项卡 / 主卡 / 提示条三块分离，块间 14px，与配合页同一套卡片语言
            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };

            // 主卡：公差带图 + 右下浅底圆角结果面板（_float 作为 _map 子控件，由 OnPaint 回调按真实尺寸定位）
            var mainCard = new RoundPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, FillColor = Color.White,
                BorderColor = Theme.CardLine, Radius = -1, Padding = new Padding(12, 10, 12, 10)
            };
            _map = new BandMapBox { Dock = DockStyle.Fill };
            _map.Picked += (l, g) => MapPicked(l, g);
            BuildFloat();
            _map.Controls.Add(_float);
            _map.OverlayLayout = PositionFloat;
            mainCard.Controls.Add(_map);

            // 选项卡：两行参数（查询类型/基本偏差/公差等级/公称尺寸 + 显示全部代号），右侧视图切换与图例
            var optCard = new RoundPanel
            {
                Dock = DockStyle.Top, Height = 80, BackColor = Color.White, FillColor = Color.White,
                BorderColor = Theme.CardLine, Radius = -1, Padding = new Padding(14, 8, 14, 8)
            };
            var topBar = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            BuildParams(topBar);

            _swLim = new ModeSwitch { Size = new Size(236, 30), Location = new Point(0, 3) };
            _swLim.Changed += m => ShowMode(m);
            var legend = new LegendBox { Size = new Size(340, 24), Location = new Point(0, 38) };
            topBar.Controls.Add(legend);
            topBar.Controls.Add(_swLim);
            topBar.Resize += (s, e) => LayoutTopBar(topBar);
            optCard.Controls.Add(topBar);

            // v1.5.5：WinForms 对 Dock 控件忽略 Margin（官方文档明确），原 Margin 14 灰缝从未生效，
            // 导致筛选卡与公差带图卡紧贴、用户反馈“底部没有区分边界”。改用显式灰色间隔条。
            // v1.5.6：卡间灰缝加宽到 18 并略加深（232 vs 页面底 243），让筛选卡与主卡分层清晰可辨
            var gapTop = new Panel { Dock = DockStyle.Top, Height = 18, BackColor = Color.FromArgb(0xE8, 0xEA, 0xEE) };
            var gapBottom = new Panel { Dock = DockStyle.Bottom, Height = 18, BackColor = Color.FromArgb(0xE8, 0xEA, 0xEE) };

            // Dock 顺序（后加先停靠）：tip 占底 → opt 占顶 → 上/下间隔条 → main 填中间
            wrap.Controls.Add(mainCard);
            wrap.Controls.Add(gapTop);
            wrap.Controls.Add(gapBottom);
            wrap.Controls.Add(optCard);
            wrap.Controls.Add(_tipLim);
            _lim.Controls.Add(wrap);
        }

        // 顶部条右侧：切换器在第一行最右、图例在第二行最右（随宽度右对齐）
        private void LayoutTopBar(Panel topBar)
        {
            // v1.5.15：右端不再贴死容器边缘。-2 时右对齐内容恰好压在控件边界上，
            // GDI 会把最后一个字的右笔画裁掉（用户截图“右边显示不全 被遮挡了”），改为留 10px 右缝。
            if (_swLim != null)
                _swLim.Location = new Point(topBar.ClientSize.Width - _swLim.Width - 10, 3);
            var legend = topBar.Controls.OfType<LegendBox>().FirstOrDefault();
            if (legend != null)
                legend.Location = new Point(topBar.ClientSize.Width - legend.Width - 10, 38);
        }

        private void BuildParams(Panel bar)
        {
            // 第一行（y=3, H=30）：查询类型 + 基本偏差 + 公差等级 + 公称尺寸。
            // v1.5.2：标签与控件同顶同高（垂直居中对齐）；组内间距 8、组间 26 并加 1px 竖分隔线，分组清晰。
            _cbQType = new ComboBox
            {
                Left = 0, Top = 3, Width = 150, Height = 30,
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                IntegralHeight = false,   // v1.5.6：禁止系统按 ItemHeight 压缩 30 高，保证与标签同中线
                Font = Theme.F(10.5f), ForeColor = Theme.Ink   // v1.5.10：字号/字重与其他筛选控件统一（原 11pt 粗体明显偏大）
            };
            _cbQType.Items.AddRange(new object[] { "轴偏差查询", "孔偏差查询" });
            _cbQType.SelectedIndex = 1;   // v1.5.2：默认孔偏差查询
            _cbQType.SelectedIndexChanged += (s, e) => QTypeChanged();
            bar.Controls.Add(_cbQType);

            AddGroupSep(bar, 162);
            AddBarLabel(bar, "基本偏差", 176);
            _cbLetter = new ComboBox { Left = 264, Top = 3, Width = 72, Height = 30, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, IntegralHeight = false, Font = Theme.F(10.5f) };
            foreach (var l in Tol.HoleLetters) _cbLetter.Items.Add(l);
            _cbLetter.SelectedItem = "H";
            _cbLetter.SelectedIndexChanged += (s, e) => LetterChanged();
            bar.Controls.Add(_cbLetter);

            AddGroupSep(bar, 348);
            AddBarLabel(bar, "公差等级", 362);
            _cbGrade = new ComboBox { Left = 450, Top = 3, Width = 72, Height = 30, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, IntegralHeight = false, Font = Theme.F(10.5f) };
            for (int g = 5; g <= 14; g++) _cbGrade.Items.Add("IT" + g);
            _cbGrade.SelectedItem = "IT6";
            _cbGrade.SelectedIndexChanged += (s, e) => GradeChanged();
            bar.Controls.Add(_cbGrade);

            AddGroupSep(bar, 534);
            // 公称尺寸：铅笔+标签+数值(粗体下划线)+mm 同一基线自绘（复用配合页 NominalField，彻底解决 100/mm 错位）
            _nominalFieldLim = new NominalField { Location = new Point(548, 3) };
            _nominalFieldLim.Changed += (s, e) => OnNominalChanged();
            bar.Controls.Add(_nominalFieldLim);

            // 第二行（y=37）：显示全部代号
            _chkAll = new RoundCheckBox
            {
                Left = 0, Top = 37, Width = 200, Height = 24,
                Text = "显示全部代号",
                Font = Theme.F(10f), ForeColor = Theme.Sub,
                Checked = false, Cursor = Cursors.Hand, BackColor = Color.Transparent
            };
            _chkAll.CheckedChanged += (s, e) => _map.SetShowAll(_chkAll.Checked);
            bar.Controls.Add(_chkAll);
        }

        private RoundCheckBox _chkAll;

        // CI 钩子：--shot-showall 时直接置为全开状态（避免依赖鼠标点击）
        public void ShowAllForShot()
        {
            if (_chkAll == null) return;
            _chkAll.Checked = true;
            _map.SetShowAll(true);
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
            var copyBtn = _copyBtn = new RoundButton
            {
                Size = new Size(30, 30), Location = new Point(334, 27), FlatStyle = FlatStyle.Flat,
                BackColor = Color.White, Cursor = Cursors.Hand, Text = "",
                Image = Glyph.Make(GlyphKind.Copy, Theme.Ink2, 16, 1.7f), ImageAlign = ContentAlignment.MiddleCenter
            };
            copyBtn.FlatAppearance.BorderColor = Theme.CardLineStrong;
            copyBtn.FlatAppearance.BorderSize = 1;
            copyBtn.Click += (s, e) => CopyLimit();
            _float.Controls.Add(copyBtn);
            _float.Paint += FloatPaint;
            if (_map != null) _map.ReserveBottom = _float.Height + 12;   // 矩阵让出右下结果卡的位置，不再压住字母格
        }

        // 结果卡自绘：公称尺寸 + 代号（基线对齐）+ 上下偏差（左对齐），全黑轻量
        private void FloatPaint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            // 四角铺白（与 BandMapBox 白底一致），再画 Arous 浅底圆角结果面板（替代旧黑框）
            g.Clear(Color.White);
            var panelRect = new RectangleF(0.5f, 0.5f, _float.Width - 1, _float.Height - 1);
            using (var path = BandMapBox.RoundRect(panelRect, Theme.RadiusPanel))
            using (var bPanel = new SolidBrush(Theme.ResultBg))
            using (var penPanel = new Pen(Theme.ResultLine, 1f))
            {
                g.FillPath(bPanel, path);
                g.DrawPath(penPanel, path);
            }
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
                float rightBound = _float.Width - 48f;   // 复制按钮贴右缘（x = Width-38），留 8px 间距
                float nx = Math.Max(8f, rightBound - contentW);
                float ny = 10;
                float baseY = ny + BaselineOffset(fNom);
                g.DrawString(_lblNom.Text, fNom, b, nx, ny);

                float lx = nx + szNom.Width + 10;
                float ly = baseY - BaselineOffset(fLet);   // 与公称尺寸同一基线
                g.DrawString(_lblLetter.Text, fLet, b, lx, ly);

                float dx = lx + szLet.Width + 30;
                // v1.5.9：上/下偏差在 devW 列内右对齐（原两行都左对齐，"+0.022" 与 "0" 右缘参差）
                g.DrawString(_lblUp.Text, _lblUp.Font, b, dx + (devW - szUp.Width), 12);
                g.DrawString(_lblDn.Text, _lblDn.Font, b, dx + (devW - szDn.Width), 40);
            }
        }

        private static float BaselineOffset(Font f)
        {
            var ff = f.FontFamily;
            return f.Size * ff.GetCellAscent(f.Style) / ff.GetEmHeight(f.Style);
        }

        // 浮动结果定位到矩阵右下角（错落矩阵在该区域天然留白）；幂等，避免移动子控件触发重绘循环
        /// <summary>按当前文本量出结果卡需要的宽度（9 位公称尺寸 + 代号 + 上下偏差 + 复制按钮），不小于 372。</summary>
        private int MeasureFloatWidth()
        {
            if (_float == null) return 372;
            using (var g = _float.CreateGraphics())
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                float nomW = g.MeasureString(_lblNom.Text, _lblNom.Font).Width;
                float letW = g.MeasureString(_lblLetter.Text, _lblLetter.Font).Width;
                float devW = Math.Max(g.MeasureString(_lblUp.Text, _lblUp.Font).Width,
                                      g.MeasureString(_lblDn.Text, _lblDn.Font).Width);
                float contentW = nomW + 10 + letW + 30 + devW;
                int need = (int)Math.Ceiling(contentW) + 8 + 8 + 30 + 10;   // 左 8 + 内容 + 8 缝 + 按钮 30 + 右 10
                return Math.Max(372, need);
            }
        }

        private void PositionFloat()
        {
            if (_float == null || _float.Parent == null) return;
            var host = _float.Parent;
            if (host.ClientSize.Width <= 0 || host.ClientSize.Height <= 0) return;
            // v1.5.26：宽度随内容自适应（9 位公称尺寸会把偏差挤到卡片外面、压在复制按钮下）；
            // 卡片变宽后整体向左让位，永远留在矩阵内、不贴窗口右缘。
            int need = MeasureFloatWidth();
            int maxW = Math.Max(372, host.ClientSize.Width - 24);
            if (need > maxW) need = maxW;
            var old = _float.Bounds;                       // v1.5.30：记下旧位置，搬走后让矩阵把那块重画
            bool moved = false;
            if (_float.Width != need) { _float.Width = need; moved = true; }
            if (_copyBtn != null)
            {
                int cx = _float.Width - _copyBtn.Width - 8;
                if (_copyBtn.Left != cx) _copyBtn.Left = cx;
            }
            var loc = new Point(
                Math.Max(8, host.ClientSize.Width - _float.Width - 4),
                host.ClientSize.Height - _float.Height - 6);
            if (_float.Location != loc) { _float.Location = loc; moved = true; }
            // 结果卡是矩阵的子控件：搬动/改宽后必须把它的旧矩形交还给父级重绘，
            // 否则首次布局那一次留下的白块会一直挂在那儿（用户：新开时有残影）。
            if (moved) host.Invalidate(old, false);
        }

        // ===================== 配合公差视图 =====================
        private void BuildFit()
        {
            _fit = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };
            _tipFit = new TipBar { CardStyle = true, Height = 40 };

            // Arous 风格：灰底留白 + 选项卡 / 主卡 / 提示条三块分离，块间 14px 间距，不再挤在一张黑框大卡里
            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };

            // 主卡：配合矩阵 + 右下空白内自绘结果面板
            var mainCard = new RoundPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, FillColor = Color.White,
                BorderColor = Theme.CardLine, Radius = -1, Padding = new Padding(16, 14, 16, 14)
            };
            _matrix = new FitMatrixBox { Dock = DockStyle.Fill };
            _matrix.Picked += (r, c) => MatrixPicked(r, c);
            _matrix.CopyRequested += CopyFit;
            mainCard.Controls.Add(_matrix);

            // 选项卡：左侧「基孔/基轴 + 公称尺寸」，右侧「极限偏差/配合公差」视图切换
            var optCard = new RoundPanel
            {
                Dock = DockStyle.Top, Height = 54, BackColor = Color.White, FillColor = Color.White,
                BorderColor = Theme.CardLine, Radius = -1
            };
            _swFit = new ModeSwitch { Size = new Size(250, 30), Location = new Point(0, 12) };
            _swFit.Changed += m => ShowMode(m);
            optCard.Controls.Add(_swFit);
            BuildFitOptions(optCard);
            optCard.Resize += (s, e) =>
            {
                _swFit.Location = new Point(optCard.ClientSize.Width - _swFit.Width - 20, 12);
            };

            // v1.5.5：Dock 控件 Margin 无效，用显式间隔条制造 14px 灰缝（同极限偏差视图）
            // v1.5.6：卡间灰缝加宽到 18 并略加深（232 vs 页面底 243），让筛选卡与主卡分层清晰可辨
            var gapTop = new Panel { Dock = DockStyle.Top, Height = 18, BackColor = Color.FromArgb(0xE8, 0xEA, 0xEE) };
            var gapBottom = new Panel { Dock = DockStyle.Bottom, Height = 18, BackColor = Color.FromArgb(0xE8, 0xEA, 0xEE) };

            // Dock 顺序（后加先停靠）：tip 占底 → opt 占顶 → 上/下间隔条 → main 填中间
            wrap.Controls.Add(mainCard);
            wrap.Controls.Add(gapTop);
            wrap.Controls.Add(gapBottom);
            wrap.Controls.Add(optCard);
            wrap.Controls.Add(_tipFit);
            _fit.Controls.Add(wrap);
        }

        // 配合页选项卡内容（Arous 风格）：基孔/基轴 + 竖分隔线 + 公称尺寸字段（自绘基线对齐，彻底解决 100/mm 错位）。
        // host 为高 54 的选项卡，控件垂直居中（28 高 → Top=13；30 高字段 → Top=12），左边距 20。
        private void BuildFitOptions(Panel host)
        {
            _optHole = new OptBox { Checked = true, Text = "基孔制配合", Width = 104, Height = 28, Location = new Point(20, 13) };
            _optShaft = new OptBox { Checked = false, Text = "基轴制配合", Width = 104, Height = 28, Location = new Point(132, 13) };
            _optHole.Changed += (s, e) => { if (_optHole.Checked) { _baseHole = true; _optShaft.Checked = false; SyncBase(); } };
            _optShaft.Changed += (s, e) => { if (_optShaft.Checked) { _baseHole = false; _optHole.Checked = false; SyncBase(); } };

            // 竖分隔线（预览稿 .vline：1px × 22，中性灰）
            var vline = new Panel { Location = new Point(252, 16), Size = new Size(1, 22), BackColor = Theme.CardLineStrong };

            // 公称尺寸：铅笔 + 标签 + 数值(粗体下划线) + mm，全部按同一基线自绘；点击数值就地编辑
            _nominalField = new NominalField { Location = new Point(268, 12) };
            _nominalField.Changed += (s, e) => FitOnNominalChanged();

            host.Controls.Add(_optHole);
            host.Controls.Add(_optShaft);
            host.Controls.Add(vline);
            host.Controls.Add(_nominalField);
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
            _nominal = _nominalFieldLim.Value;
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
            _nominal = _nominalFieldLim.Value;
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
            PositionFloat();        // v1.5.26：文本变了先按新宽度重新定位，再重绘（否则长尺寸会溢出卡片）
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
            if (_matrix == null) return;
            double nom = _nominalField.Value;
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
            _matrix.HoleCode = holeCode;
            _matrix.ShaftCode = shaftCode;
            _matrix.HoleUp = fr.Hole.Upper;
            _matrix.HoleLo = fr.Hole.Lower;
            _matrix.ShaftUp = fr.Shaft.Upper;
            _matrix.ShaftLo = fr.Shaft.Lower;
            if (fr.Kind == "间隙配合") { _matrix.Clear1 = fr.MaxClear; _matrix.Clear2 = fr.MinClear; }
            else if (fr.Kind == "过盈配合") { _matrix.Clear1 = -fr.MaxInterf; _matrix.Clear2 = -fr.MinInterf; }
            else { _matrix.Clear1 = fr.MaxClear; _matrix.Clear2 = -fr.MinInterf; }
            _matrix.Kind = fr.Kind;
            _matrix.Caption = fr.Kind == "间隙配合"
                ? $"间隙配合 · 最大间隙 {Mm(fr.MaxClear)} mm ／ 最小间隙 {Mm(fr.MinClear)} mm"
                : fr.Kind == "过盈配合"
                    ? $"过盈配合 · 最大过盈 {Mm(fr.MaxInterf)} mm ／ 最小过盈 {Mm(fr.MinInterf)} mm"
                    : $"过渡配合 · 最大间隙 {Mm(fr.MaxClear)} mm ／ 最大过盈 {Mm(fr.MinInterf)} mm";
            _matrix.Invalidate();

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
            double nom = _nominalField.Value;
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
        internal static double ParseNominal(PlainBox tb, double fallback)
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
                int x = Width - totalW - 2;   // v1.5.15：右侧留 2px，末字不被控件边界裁边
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
            // v1.5.16：原来是默认 SmoothingMode.None，15px 圆角方块在非整数坐标上画出来
            // 右上/左下抗锯齿不对称（用户看成像被别的块遮住）。改为抗锯齿 + 半像素对齐 + 整数落点。
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            using (var f = Theme.F(9.75f))
            using (var b = new SolidBrush(Theme.Sub))
            using (var bb = new SolidBrush(Theme.Blue))
            using (var bg = new SolidBrush(Theme.Green))
            {
                var s1 = "常用公差带"; var s2 = "优先选用公差带";
                // v1.5.15：按墨迹宽 + 4px 余量算，右端再留 4px，保证最后一个字（“带”）完整不被裁边
                var w1 = (float)TextRenderer.MeasureText(g, s1, f, Size.Empty, TextFormatFlags.NoPadding).Width;
                var w2 = (float)TextRenderer.MeasureText(g, s2, f, Size.Empty, TextFormatFlags.NoPadding).Width;
                const float gap = 18, box = 14, ib = 6, rightPad = 4;
                float total = box + ib + w1 + gap + box + ib + w2 + rightPad;
                float x = (float)Math.Floor(Width - total);
                // 整数落点 + 正方形（14×14）+ 半径 3：四边对称，不再一角色深一角发虚
                float y = (float)Math.Floor((Height - box) / 2f);
                // v1.5.17：半径不再写死 3，派生自 Theme.RadiusSmall（直角态 0 / 圆角态 3），
                // 与其余控件同一套令牌，切直角界面时不会再残留一个圆角色块。
                using (var lp = Glyph.RoundedRect(new RectangleF(x, y, box, box), Theme.RadiusSmall))
                    g.FillPath(bb, lp);
                g.DrawString(s1, f, b, x + box + ib, y - 1);
                x = (float)Math.Floor(x + box + ib + w1 + gap);
                using (var lp2 = Glyph.RoundedRect(new RectangleF(x, y, box, box), Theme.RadiusSmall))
                    g.FillPath(bg, lp2);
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

        // v1.5.31（用户：整体上移并扩大一点，现在整体偏小看不清）：格子收窄间距、略收宽度，
        // 相同可用面积下换算出的缩放更大，28 列全开时也能看清
        private const float CW = 38, CH = 30, GX = 3, GY = 3;
        private float _totalW, _totalH;
        public bool ShowAllColumns;
        /// <summary>右下浮动结果卡占用的固定高度：矩阵按它预留底边（与卡片宽度无关，v1.5.30 起）。</summary>
        public int ReserveBottom;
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

            // v1.5.30（用户：框起位整体往上移、就有空间整体扩大一点、不要随着结果页变化）：
            // 矩阵大小只由自身可用区域决定，不再逐格避让右下结果卡——
            // 结果卡宽度随公称尺寸长短变化，避让会让整块矩阵时大时小，很乱。
            // 现在按「固定预留底边（结果卡高度）」+「顶部 2px 起排」计算，矩阵整体上移、宽度吃满、尺寸恒定。
            // v1.5.31 fix7（用户：勾选与否两个页面都要铺满、文字也要跟着放大）：
            // 横纵分别铺满——x 铺到卡片右内边（留 8px），y 铺到右下结果卡上沿（availH 已扣掉结果卡高度）。
            // 不再取「宽高较小值」，所以 23 组/28 组两种状态都吃满可用区域，格子与文字同比例放大。
            // v1.5.32 fix3（用户：所有小格加高一点、尽量铺满）：
            // 先量出这批代号真正占的外接框（首列左边到末列右边、首个有格子的行到末行），
            // 再把这个外接框拉满可用区域——这样矩阵顶部那两行空白不再白占地，格子能实打实变高。
            float availW = Math.Max(120, Width - 16);
            float availH = Math.Max(120, Height - 10 - ReserveBottom);

            int minG = int.MaxValue, maxG = 0, xa = int.MaxValue, xb = 0, xx = 0;
            foreach (var c in ActiveCols())
            {
                xx += c.Gap;
                xa = Math.Min(xa, xx);
                xb = Math.Max(xb, xx + (int)CW);
                minG = Math.Min(minG, c.G0);
                maxG = Math.Max(maxG, c.G1);
                xx += (int)(CW + GX);
            }
            if (minG == int.MaxValue) { minG = 1; maxG = 14; }
            if (xa == int.MaxValue) { xa = 0; xb = (int)CW; }

            float usedW = Math.Max(1, xb - xa);
            float usedH = Math.Max(1, (maxG - minG) * (CH + GY) + CH);

            float sx = availW / usedW;
            float sy = availH / usedH;
            if (sx > 2.4f) sx = 2.4f; else if (sx < 0.55f) sx = 0.55f;
            if (sy > 2.4f) sy = 2.4f; else if (sy < 0.55f) sy = 0.55f;
            float scale = Math.Min(sx, sy);          // 仅用于描边粗细换算
            float ox = 8f - xa * sx;
            float oy = 2f - (minG - 1) * (CH + GY) * sy;

            g.TranslateTransform(ox, oy);
            g.ScaleTransform(sx, sy);

            using (var f = new Font("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var sfCell = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var penBorder = new Pen(Color.FromArgb(0xC7, 0xD0, 0xD4), 1f / scale))
            using (var penSel = new Pen(Theme.TealDark, 2.5f / scale))
            using (var bWhite = new SolidBrush(Color.White))
            using (var bBlue = new SolidBrush(Theme.Blue))
            using (var bGreen = new SolidBrush(Theme.Green))
            using (var bInk = new SolidBrush(Color.FromArgb(0x3A, 0x44, 0x4B)))
            using (var bWhiteTxt = new SolidBrush(Color.White))
            {
                // 格子圆角跟随全局设置：直角模式=0，圆角模式取较小半径（不写死 R 角）
                float cellR = Theme.RadiusSmall;   // 极限页错落矩阵格子：跟随全局（圆角态 3 / 直角态 0）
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
                        // v1.5.36（用户：格子里字居中放大，还有空间）：按实测字高精确垂直居中
                        var szCode = g.MeasureString(code, f);
                        float cy2 = rect.Y + (rect.Height - szCode.Height) / 2f;
                        g.DrawString(code, f, fg, new RectangleF(rect.X, cy2, rect.Width, szCode.Height), sfCell);

                        if (code == Letter + Grade.ToString(CultureInfo.InvariantCulture))
                        {
                            var sel = new RectangleF(rect.X + 1.2f, rect.Y + 1.2f, rect.Width - 2.4f, rect.Height - 2.4f);
                            g.DrawPath(penSel, RoundRect(sel, cellR));
                        }

                        _hit.Add(new RectangleF(ox + rect.X * sx, oy + rect.Y * sy, rect.Width * sx, rect.Height * sy));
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
        // v1.5.3：右下结果区数据（原 FitResultBox 字段，改为矩阵内自绘，与格子同一坐标系）
        public string HoleCode = "H7", ShaftCode = "f6", Kind = "间隙配合";
        public string Caption = "";   // 结果面板底部精简说明（ComputeFit 按配合类型生成）
        public int HoleUp, HoleLo, ShaftUp, ShaftLo, Clear1, Clear2;
        public event Action CopyRequested;
        private RectangleF _copyHit;

        // v1.5.9：CW 改为按容器宽度动态均分（见 OnPaint）。旧固定 CW=32 使矩阵宽高比偏瘦、被高度锁在
        // scale≈1，宽屏两侧各空 170~240px；动态列宽让矩阵在任意窗口宽度下都填满主卡，左右留白对齐极限页。
        private const float RH = 42, AH = 22, CH = 24, ZH = 24, DH = 56;
        private const float MinCW = 30f, MaxCW = 74f;
        private float _cw = 32f;
        private float TW => RH + 19 * _cw;
        private const float TH = AH + CH + ZH + 7 * DH; // 462（行高固定，格子内上下代号/横线布局不变）

        // 右下结果区逻辑矩形（矩阵未缩放坐标系），OnPaint 按当前 _cw 动态定位：js 列 index8 左缘以右、
        // H9 行顶（238）以下，H9–H12 四行均无数据格子（经 FitRows 逐行核对），不遮挡任何配合代号。
        private RectangleF _resultRect = new RectangleF(312, 246, 330, 208);
        private float _scale = 1f, _ox = 6f, _oy = 8f;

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

            // 缩放策略（v1.5.9 动态列宽）：行高 DH 固定，先按高度定最大 scale（7 行不溢出、文字随窗口缩放），
            // 再让 19 列均分剩余宽度填满主卡；列宽限制在 [MinCW,MaxCW]：超宽屏达到 MaxCW 后居中留白，
            // 极窄屏降到 MinCW 后改由宽度定 scale（高度留白），任何尺寸都不溢出、左右边距对齐极限页。
            float scaleH = (Height - 12) / TH;
            if (scaleH <= 0) scaleH = 0.5f;
            if (scaleH > 1.8f) scaleH = 1.8f;
            float cwFill = ((Width - 12) / scaleH - RH) / 19f;
            float cw, scale;
            if (cwFill >= MinCW)
            {
                cw = Math.Min(cwFill, MaxCW);
                scale = scaleH;
            }
            else
            {
                cw = MinCW;
                scale = (Width - 12) / (RH + 19 * cw);
                if (scale <= 0) scale = 0.5f;
            }
            _cw = cw;
            float tw = TW;
            float ox = (tw * scale >= Width - 16) ? 6f : (Width - tw * scale) / 2f;
            if (ox < 6) ox = 6;
            float oy = 8f;   // 顶部对齐，留白集中到底部（贴近 u10 原版）
            _scale = scale; _ox = ox; _oy = oy;
            // v1.5.10e：结果面板整体右移让开 js 整列格子，四边统一留 10 个逻辑像素的白缝，
            // 上端不再贴着上面那排格子（之前上边缘正好压在 H9 行线上、把上面的格子压住）。
            float rowTop = AH + CH + ZH + 3 * DH;       // 238：H9 行顶线
            const float FitGap = 10f;
            float cardLeft = Math.Min(RH + 9 * _cw + FitGap, tw - 200f);
            float cardTop = Math.Min(rowTop + FitGap, TH - 120f);
            _resultRect = new RectangleF(cardLeft, cardTop,
                                         tw - FitGap - cardLeft, TH - FitGap - cardTop);
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(scale, scale);

            // v1.5.4：紧凑配合矩阵整体外框圆角（内部网格线保持锐利），用圆角路径裁剪全部矩阵绘制
            var matrixRect = new RectangleF(0, 0, TW, TH);
            var matrixState = g.Save();
            using (var matrixClip = Glyph.RoundedRect(matrixRect, Theme.RadiusPanel))
                g.SetClip(matrixClip);

            using (var fNum = new Font("Segoe UI", 14f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var fNumB = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fCn = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var fCnB = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fRow = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fZone = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var bHead = new SolidBrush(Theme.HeadBg))
            using (var bCol = new SolidBrush(Theme.ColHeadBg))
            using (var bAxis = new SolidBrush(Theme.AxisBg))
            using (var bZone = new SolidBrush(Theme.AxisBg))
            using (var bWhite = new SolidBrush(Color.White))
            using (var bGreen = new SolidBrush(Theme.Green))
            using (var bInk = new SolidBrush(Theme.Ink))
            using (var bSub = new SolidBrush(Theme.Ink2))
            using (var bWhiteTxt = new SolidBrush(Color.White))
            using (var penCell = new Pen(Theme.CellLine, 1f / scale))
            using (var penZone = new Pen(Theme.CardLineStrong, 1.2f / scale))
            using (var penPref = new Pen(Theme.Green, 1f / scale))
            using (var penSel = new Pen(Theme.TealDark, 2.5f / scale))
            using (var penBar = new Pen(Theme.Ink3, 1f / scale))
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
                var axis = new RectangleF(RH, 0, 19 * _cw, AH);
                g.FillRectangle(bAxis, axis);
                g.DrawRectangle(penCell, axis.X, axis.Y, axis.Width, axis.Height);
                g.DrawString(BaseHole ? "轴" : "孔", fCnB, bSub, axis, sfC);

                // 列头
                for (int ci = 0; ci < 19; ci++)
                {
                    var r = new RectangleF(RH + ci * _cw, AH, _cw, CH);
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
                    var r = new RectangleF(RH + z.Start * _cw, zoneY, z.Span * _cw, ZH);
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

                        // v1.5.11：每个格子卡片化——在格位内内缩 2.5px 画一张独立小卡（1px 细边 + R 角），
                        // R 角取 Theme.RadiusSmall，直角态自动变 0，跟随设置切换。
                        var slot = new RectangleF(RH + ci * _cw, ry, _cw, DH);
                        const float CellGap = 2.5f;
                        var cell = new RectangleF(slot.X + CellGap, slot.Y + CellGap,
                                                  slot.Width - CellGap * 2, slot.Height - CellGap * 2);
                        bool pref = Array.IndexOf(row.Pref, letter) >= 0;
                        using (var cellPath = Glyph.RoundedRect(cell, Theme.RadiusSmall))
                        {
                            g.FillPath(pref ? bGreen : bWhite, cellPath);
                            g.DrawPath(pref ? penPref : penCell, cellPath);
                        }

                        string topCode, botCode;
                        if (BaseHole) { topCode = row.H; botCode = letter + row.G.ToString(CultureInfo.InvariantCulture); }
                        else { topCode = letter.ToUpperInvariant() + hGrade.ToString(CultureInfo.InvariantCulture); botCode = "h" + row.G.ToString(CultureInfo.InvariantCulture); }

                        var txtBrush = pref ? bWhiteTxt : bInk;
                        var loBrush = pref ? bWhiteTxt : bSub;
                        // 上代号（粗体，主色）——v1.5.36（用户：上下两行往中线靠、字放大）：
                        // 按实测文字高度把两行整体居中摆放，不再一贴顶一贴底。
                        var szTop = g.MeasureString(topCode, fNumB);
                        var szBot = g.MeasureString(botCode, fNum);
                        float midY = cell.Y + cell.Height / 2f;
                        float topY = midY - 1.5f - szTop.Height;
                        g.DrawString(topCode, fNumB, txtBrush, new RectangleF(cell.X, topY, cell.Width, szTop.Height), sfC);
                        // 横线：v1.5.14 修「线条大小不一」——原来按 cell 宽 78% + 小数 y 用 Pen 画，
                        // 每个格子落在不同亚像素相位，有的 1px 实、有的 2px 虚，绿格里 0xCC 白更“胖”。
                        // 改为：长度固定左右各内缩 9px，粗细锁死 1 个设备像素（先对齐像素栅格再 FillRectangle），
                        // 颜色统一（绿格纯白、灰格 Ink3），所有格子完全一致。
                        float barX1 = cell.X + 9f, barX2 = cell.Right - 9f;
                        float barDevY = (float)Math.Round((cell.Y + cell.Height / 2f) * scale) / scale;
                        using (var barBrush = new SolidBrush(pref ? Color.White : Theme.Ink3))
                            g.FillRectangle(barBrush, barX1, barDevY, barX2 - barX1, 1f / scale);
                        // 下代号（常规，次级灰；优先格仍为白）
                        g.DrawString(botCode, fNum, loBrush, new RectangleF(cell.X, midY + 1.5f, cell.Width, szBot.Height), sfC);

                        if (ri == SelRow && ci == SelCol)
                        {
                            var sel = cell;
                            using (var selPath = Glyph.RoundedRect(sel, Theme.RadiusSmall))
                                g.DrawPath(penSel, selPath);
                        }

                        _hit.Add(new RectangleF(ox + slot.X * scale, oy + slot.Y * scale, slot.Width * scale, slot.Height * scale));
                        _hitRow.Add(ri); _hitCol.Add(ci);
                    }
                }
            }
            DrawFitResult(g);   // 矩阵格子绘制完后，在右下空白自绘配合结果（同一坐标系，随矩阵缩放）

            // 恢复裁剪并绘制圆角外框（描边宽度按缩放还原为物理 1px）
            g.Restore(matrixState);
            using (var framePath = Glyph.RoundedRect(matrixRect, Theme.RadiusPanel))
            using (var framePen = new Pen(Theme.CardLine, 1f / scale))
                g.DrawPath(framePen, framePath);
        }

        // 右下结果区：浅底圆角面板（图例 + 公式 + 复制按钮 + 底部说明），全部在矩阵同一逻辑坐标系内随缩放联动。
        private void DrawFitResult(Graphics g)
        {
            var rc = _resultRect;

            // —— 面板背景：浅底 + 1px 细边 + 圆角（逻辑半径 10，随矩阵缩放）——
            // v1.5.10：左侧两角做直角——接缝处（矩阵 js 列左边界）必须是一条从上贯到下的笔直竖线，
            // 圆角会在接缝上下各留一个 6px 的缺口，看起来就像"错位"。
            var seamState = g.PixelOffsetMode;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;   // 描边压在单像素列上，不做双向模糊
            using (var panelPath = Glyph.RoundedRect(new RectangleF(rc.X, rc.Y, rc.Width, rc.Height), Theme.RadiusPanel))
            using (var bPanel = new SolidBrush(Theme.ResultBg))
            using (var pPanel = new Pen(Theme.ResultLine, 1f))
            {
                g.FillPath(bPanel, panelPath);
                g.DrawPath(pPanel, panelPath);
            }
            g.PixelOffsetMode = seamState;

            // —— 复制按钮（右上角，白底圆角小方块，命中区同步扩大）——
            float btnS = 26f;
            var btnLogical = new RectangleF(rc.Right - btnS - 12, rc.Top + 10, btnS, btnS);
            _copyHit = new RectangleF(_ox + btnLogical.X * _scale, _oy + btnLogical.Y * _scale,
                                     btnLogical.Width * _scale, btnLogical.Height * _scale);
            using (var btnPath = Glyph.RoundedRect(btnLogical, Theme.RadiusControl))
            using (var bBtn = new SolidBrush(Color.White))
            using (var pBtn = new Pen(Theme.CardLine, 1f))
            {
                g.FillPath(bBtn, btnPath);
                g.DrawPath(pBtn, btnPath);
            }
            using (var icon = Glyph.Make(GlyphKind.Copy, Theme.Ink3, 14, 1.6f))
                g.DrawImage(icon, btnLogical.X + 6, btnLogical.Y + 6, 14, 14);

            using (var fLegend = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var fNom = new Font("Segoe UI", 23f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fFrac = new Font("Georgia", 19f, FontStyle.Italic, GraphicsUnit.Pixel))
            using (var fDev = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fClear = new Font("Segoe UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fCap = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var bInk = new SolidBrush(Theme.Ink))
            using (var bSub = new SolidBrush(Theme.Ink2))
            using (var bGreen = new SolidBrush(Theme.Green))
            using (var bClear = new SolidBrush(Theme.TealDark))
            using (var bCap = new SolidBrush(Theme.Ink3))
            {
                // 图例：圆角绿块 + 文字（与复制按钮同一行，垂直居中）
                var legendRow = new RectangleF(rc.X + 14, rc.Top + 10, rc.Width - 14 - btnS - 24, 26);
                var gb = new RectangleF(legendRow.X, legendRow.Y + (legendRow.Height - 15) / 2f, 15, 15);
                using (var gp = Glyph.RoundedRect(gb, Theme.RadiusSmall))
                    g.FillPath(bGreen, gp);
                using (var sfLeg = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString("优先选用配合", fLegend, bSub,
                        new RectangleF(legendRow.X + 21, legendRow.Y, legendRow.Width - 21, legendRow.Height), sfLeg);

                string nom = ToleranceTab.FmtNom(Nominal);
                string hu = ToleranceTab.FmtDevMm(HoleUp), hl = ToleranceTab.FmtDevMm(HoleLo);
                string su = ToleranceTab.FmtDevMm(ShaftUp), sl = ToleranceTab.FmtDevMm(ShaftLo);
                string c1 = ToleranceTab.FmtDevMm(Clear1), c2 = ToleranceTab.FmtDevMm(Clear2);

                // 基准尺寸测量：临时重置世界变换，避免矩阵 scale 污染 MeasureString 导致 fit 失准
                SizeF szNom, szFracT, szFracB, szC1, szC2;
                float fracW, fracH, devW, devH, devLineH, clearW, clearH;
                var ms = g.Save();
                g.ResetTransform();
                {
                    szNom = g.MeasureString(nom, fNom);
                    szFracT = g.MeasureString(HoleCode, fFrac);
                    szFracB = g.MeasureString(ShaftCode, fFrac);
                    fracW = Math.Max(szFracT.Width, szFracB.Width);
                    fracH = szFracT.Height + 2 + 1.8f + 2 + szFracB.Height;
                    var devLines = new[] { hu, hl, su, sl };
                    devW = 0; devH = 0; devLineH = 0;
                    foreach (var s in devLines)
                    {
                        var z = g.MeasureString(s, fDev);
                        devW = Math.Max(devW, z.Width);
                        devH += z.Height;
                        devLineH = z.Height;
                    }
                    devH += 2 + 1.5f + 2;
                    szC1 = g.MeasureString(c1, fClear);
                    szC2 = g.MeasureString(c2, fClear);
                    clearW = Math.Max(szC1.Width, szC2.Width);
                    clearH = szC1.Height + 3 + szC2.Height;
                }
                g.Restore(ms);

                float gap = 9;
                float totalW = szNom.Width + gap + fracW + gap + devW + gap + clearW;
                float contentH = Math.Max(szNom.Height, Math.Max(fracH, Math.Max(devH, clearH)));

                // 公式可用区：图例下方、底部说明上方
                float areaX = rc.X + 12, areaY = rc.Top + 36;
                float areaW = rc.Width - 24, areaH = rc.Height - 36 - 24;
                float fit = Math.Min(areaW / totalW, areaH / contentH);
                if (fit > 1.12f) fit = 1.12f;   // 克制放大，避免与格子比例失调
                if (fit <= 0) fit = 0.6f;

                float contentW = totalW * fit;
                float tx = areaX + (areaW - contentW) / 2f;   // 水平居中于结果区
                float ty = areaY + (areaH - contentH * fit) / 2f;
                var state = g.Save();
                g.TranslateTransform(tx, ty);
                g.ScaleTransform(fit, fit);

                float x = 0;
                // v1.5.36（用户：两条线粗细不一、左边模糊）：分数横线与偏差分隔线先只记逻辑位置，
                // 等退出缩放变换后统一按物理 1px、像素栅格对齐画一遍，全部一样粗、一样实。
                var crispLines = new List<float[]>();
                g.DrawString(nom, fNom, bInk, x, (contentH - szNom.Height) / 2f);
                x += szNom.Width + gap;

                float fy = (contentH - fracH) / 2f;
                g.DrawString(HoleCode, fFrac, bInk, x + (fracW - szFracT.Width) / 2f, fy);
                crispLines.Add(new[] { x, fy + szFracT.Height + 2, x + fracW });
                g.DrawString(ShaftCode, fFrac, bInk, x + (fracW - szFracB.Width) / 2f, fy + szFracT.Height + 2 + 1.8f + 2);
                x += fracW + gap;

                float dy = (contentH - devH) / 2f;
                float lineY = dy;
                // v1.5.9：偏差列一律右对齐（原左对齐导致 "+0.022" 与 "0" 右缘不齐，视觉发虚）
                Action<string, float> devLine = (txt, y) =>
                {
                    if (string.IsNullOrEmpty(txt)) return;
                    float tw = g.MeasureString(txt, fDev).Width;
                    g.DrawString(txt, fDev, bInk, x + Math.Max(0, devW - tw), y);
                };
                devLine(hu, lineY); lineY += devLineH;
                devLine(hl, lineY); lineY += devLineH + 2;
                crispLines.Add(new[] { x, lineY, x + devW }); lineY += 1.5f + 2;
                devLine(su, lineY); lineY += devLineH;
                devLine(sl, lineY);
                x += devW + gap;

                float cy = (contentH - clearH) / 2f;
                g.DrawString(c1, fClear, bClear, x, cy);
                g.DrawString(c2, fClear, bClear, x, cy + szC1.Height + 3);

                g.Restore(state);

                // 物理 1px、像素对齐：同一条线在所有缩放比例下都等粗、不发虚
                var oldSm = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                // 此处世界变换还带着矩阵的平移+缩放，先把「设备像素」算准再换回逻辑坐标，
                // 这样任何窗口尺寸下两条线都是同一个物理像素粗细、都压在像素栅格上。
                var wm = g.Transform;
                float wsx = wm.Elements[0] <= 0 ? 1f : wm.Elements[0];
                float wsy = wm.Elements[3] <= 0 ? 1f : wm.Elements[3];
                float wox = wm.Elements[4], woy = wm.Elements[5];
                using (var penCrisp = new Pen(Theme.Ink, 1f / wsy))
                {
                    foreach (var ln in crispLines)
                    {
                        float devY = (ty + ln[1] * fit) * wsy + woy;
                        float sy2 = ((float)Math.Round(devY) + 0.5f - woy) / wsy;
                        float devX0 = (tx + ln[0] * fit) * wsx + wox;
                        float devX1 = (tx + ln[2] * fit) * wsx + wox;
                        float sx0 = ((float)Math.Round(devX0) - wox) / wsx;
                        float sx1 = ((float)Math.Round(devX1) - wox) / wsx;
                        g.DrawLine(penCrisp, sx0, sy2, sx1, sy2);
                    }
                }
                g.SmoothingMode = oldSm;

                // 底部说明（居中、弱化灰，超长省略）
                if (!string.IsNullOrEmpty(Caption))
                {
                    var capRect = new RectangleF(rc.X + 10, rc.Bottom - 20, rc.Width - 20, 16);
                    using (var sfCap = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center,
                        Trimming = StringTrimming.EllipsisCharacter,
                        FormatFlags = StringFormatFlags.NoWrap
                    })
                        g.DrawString(Caption, fCap, bCap, capRect, sfCap);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_copyHit.Contains(e.Location)) { CopyRequested?.Invoke(); return; }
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
            Color parentBg = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : BackColor;
            using (var b0 = new SolidBrush(parentBg)) g.FillRectangle(b0, ClientRectangle);
            var box = new RectangleF(0, (Height - 16) / 2f, 16, 16);
            // v1.5.4：选项框圆角跟随全局，选中态统一为 Toolbox 青绿（原深色直角方块）
            using (var path = Glyph.RoundedRect(box, Theme.RadiusSmall))
            {
                if (Checked)
                {
                    using (var b = new SolidBrush(Theme.Teal)) g.FillPath(b, path);
                    using (var p = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLines(p, new[] {
                            new PointF(box.X + 3.4f, box.Y + 8.6f),
                            new PointF(box.X + 6.4f, box.Y + 11.6f),
                            new PointF(box.X + 12.6f, box.Y + 4.4f) });
                }
                else
                {
                    using (var p = new Pen(Color.FromArgb(0x8A, 0x95, 0x9B), 1.4f))
                        g.DrawPath(p, path);
                }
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

    // ===================== 公称尺寸字段（标签+数值+单位 同一基线自绘，点击数值就地编辑） =====================
    /// <summary>
    /// 配合页「公称尺寸」字段：铅笔 + 标签 + 粗体数值(下划线) + mm 全部按同一文字基线绘制，
    /// 彻底规避 TextBox 顶部对齐与 Label 居中机制不同导致的 100/mm 错位。点击数值区弹出无边框 TextBox 就地编辑，
    /// 回车/失焦提交、Esc 还原；内部 EditBox 保留为数据载体，外部可用 Value 读取（与 ParseNominal 同口径）。
    /// </summary>
    internal class NominalField : Control
    {
        private readonly PlainBox _edit;
        private bool _editing;
        private string _beginText = "100";
        private RectangleF _valueRect;
        // 数值墨迹几何（OnPaint 测量缓存）：编辑框据此与自绘数值严格重合，杜绝选中/未选中跳位。
        private float _valX, _valW;

        public event EventHandler Changed;

        /// <summary>内部编辑框（数据载体，隐藏时 Text 仍可读）。</summary>
        public PlainBox EditBox => _edit;

        /// <summary>解析后的公称尺寸；非法/非正回退 100（与 ParseNominal 同口径）。</summary>
        public double Value => ToleranceTab.ParseNominal(_edit, 100.0);

        private const TextFormatFlags NoPad =
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.Left | TextFormatFlags.NoPrefix;

        // 编辑框相对自绘墨迹的像素补偿（CI 真机校准：零边距+左对齐后理论为 0）。
        // EditHeight 与 OnPaint 的 rowH=30 一致；实际 Top 由 SyncEditBounds 按系统钳制后的真实
        // 控件高度动态居中——单行 TextBox 高度会被字体首选高度钳制，固定 Top=0 会贴顶、数字上跳。
        private const int EditDx = 0;
        private const int EditHeight = 30;
        // v1.5.16：编辑框相对数值墨迹的固定外扩 + 数值右缘到 mm 的固定缝。
        // 之前用「max(墨迹右缘, 输入框右缘)」动态取位，但控件宽度是按墨迹算的，
        // 编辑态 mm 被推到控件右缘之外 → 又被裁掉半个字（配合公差页 100 mm 实测）。
        // 现在两态用同一套常量布局，宽度计算把它们全部算进去，编辑/空闲位置完全一致。
        private const int EditOverhang = 4;
        private const int UnitGap = 12;
        // v1.5.17：单行输入框在「文字刚超过客户区」那一刻会横向滚动，而且这个滚动量是**粘住的**——
        // 之后再把框加宽也不会自己回到 0（CI 实测：框加到墨迹+36 宽，首字符偏移依旧 -6）。
        // 所以除了留 8px 余量，每次摆好框都要用 EM_SETSEL(0,0) 把滚动量顶回 0，再恢复光标。
        private const int EditScrollPad = 8;
        private const int EM_SETSEL = 0x00B1;
        // v1.5.17：编辑框真实宽度（含探针补量）。OnPaint 的 mm 落点、MeasureWidth、SyncEditBounds
        // 三处必须用同一个数，否则 mm 会被输入框压住或反过来留出假缝。
        private int _boxW;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool GetTextExtentPoint32(IntPtr hdc, string s, int c, out Size sz);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetScrollInfo(IntPtr hWnd, int bar, ref SCROLLINFO si);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct SCROLLINFO { public uint cbSize; public uint fMask; public int nMin, nMax; public uint nPage; public int nPos, nTrackPos; }
        private const int SB_HORZ = 0, SIF_RANGE = 1, SIF_PAGE = 0x10;

        /// <summary>诊断日志：仅当环境变量 NOM_DEBUG 指向文件时写入（CI 取证用，正常运行时零开销）。</summary>
        private static void Dbg(string s)
        {
            try
            {
                string path = Environment.GetEnvironmentVariable("NOM_DEBUG");
                if (string.IsNullOrEmpty(path)) return;
                System.IO.File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + "\r\n");
            }
            catch { }
        }

        /// <summary>单行输入框是否已被横向滚动（nMax 超过 nPage 即文字比客户区宽）。</summary>
        private string ScrollDbg()
        {
            if (!_edit.IsHandleCreated) return "no-handle";
            var si = new SCROLLINFO();
            si.cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(SCROLLINFO));
            si.fMask = SIF_RANGE | SIF_PAGE;
            bool ok = GetScrollInfo(_edit.Handle, SB_HORZ, ref si);
            return (ok ? "nMax=" + si.nMax + " nPage=" + si.nPage + " nPos=" + si.nPos : "nofinfo");
        }
        private const int EM_SETMARGINS = 0x00D3;
        private const int EC_LEFTMARGIN = 1;
        private const int EC_RIGHTMARGIN = 2;

        public NominalField()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Cursor = Cursors.IBeam;

            _edit = new PlainBox
            {
                BorderStyle = BorderStyle.None,
                Font = Theme.F(12f, FontStyle.Bold),
                // 旧版 Center + Bounds 左右外扩 5px + 高 25，是进入编辑瞬间数字水平/垂直跳位的根因；
                // 与自绘数值一致的左对齐、同一 30 高行盒（两者均垂直居中，进入编辑时数字不跳位）。
                TextAlign = HorizontalAlignment.Left,
                BackColor = Color.White,
                ForeColor = Theme.Ink,
                Visible = false,
                Name = "NominalValueEdit"   // UIA AutomationId，供 CI 定位公称尺寸编辑框（极限/配合两实例同名，取可见者）
            };
            _edit.Text = "100";
            // 去掉系统 Edit 默认左右内边距，让文本左缘精确贴齐 Bounds.X（与自绘 valX 重合）。
            _edit.HandleCreated += (s, e) =>
                SendMessage(_edit.Handle, EM_SETMARGINS, (IntPtr)(EC_LEFTMARGIN | EC_RIGHTMARGIN), IntPtr.Zero);
            _edit.TextChanged += (s, e) =>
            {
                // v1.5.17：顺序很重要——先按控件自排宽度量出框宽，再撑开控件自身宽度，
                // 最后才摆编辑框；否则框会被旧控件宽度裁一刀（首字被切的另一半原因）。
                _boxW = ProbeBoxWidth();
                int w = MeasureWidth();
                if (w != Width) Width = w;
                if (_editing) SyncEditBounds();   // 输入时编辑框宽度跟随文本，避免与右侧 mm 重叠
                Invalidate();                       // 重算 mm/下划线随新数值宽度移动
                Changed?.Invoke(this, EventArgs.Empty);
            };
            _edit.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { Commit(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape) { CancelEdit(); e.SuppressKeyPress = true; }
            };
            _edit.Leave += (s, e) => Commit();
            Controls.Add(_edit);

            Size = new Size(MeasureWidth(), 30);
        }

        /// <summary>
        /// v1.5.17：按「输入框自己的 DC」量文字宽——这才是 Edit 控件内部真正的排版宽度。
        /// TextRenderer 量的墨迹宽比它窄（实测 6 位数字差 6px），宽度只按墨迹给的后果是：
        /// 单行输入框认为装不下，横向滚动，把第一个字推出左边界（用户截图：666666 首位只剩右半截）。
        /// </summary>
        private int EditSelfWidth(string text)
        {
            if (!_edit.IsHandleCreated || string.IsNullOrEmpty(text)) return 0;
            IntPtr hdc = GetDC(_edit.Handle);
            if (hdc == IntPtr.Zero) return 0;
            try
            {
                Size sz;
                return GetTextExtentPoint32(hdc, text, text.Length, out sz) ? sz.Width : 0;
            }
            finally { ReleaseDC(_edit.Handle, hdc); }
        }

        /// <summary>
        /// v1.5.17：把框按基准宽摆好，问控件「第 0 个字符是否还在客户区 x>=0」。
        /// 被横向滚动挤出去多少就补多少（兜底，最多 4 轮），并把最终宽度记进 _boxW 供 mm 落点复用。
        /// </summary>
        private int ProbeBoxWidth()
        {
            int w = BoxBaseWidth();
            if (!_edit.IsHandleCreated || _edit.TextLength == 0) { _boxW = w; return w; }
            int x = Math.Max(0, (int)Math.Round(_valX));
            int selStart = _edit.SelectionStart, selLen = _edit.SelectionLength;
            for (int i = 0; i < 4; i++)
            {
                _edit.Bounds = new Rectangle(x, 0, w, EditHeight);
                ResetHScroll(selStart, selLen);          // 滚动量粘住，必须先顶回 0 再量
                int dx = _edit.GetPositionFromCharIndex(0).X;
                if (dx >= 0) break;
                w += -dx + 2;
            }
            _boxW = w;
            return w;
        }

        /// <summary>把单行输入框的横向滚动量顶回 0：EM_SETSEL(0,0) 强制回到左端，再恢复原光标/选区。</summary>
        private void ResetHScroll(int selStart, int selLen)
        {
            if (!_edit.IsHandleCreated) return;
            SendMessage(_edit.Handle, EM_SETSEL, (IntPtr)0, (IntPtr)0);
            if (selStart < 0) selStart = 0;
            if (selStart > _edit.TextLength) selStart = _edit.TextLength;
            if (selStart + selLen > _edit.TextLength) selLen = _edit.TextLength - selStart;
            SendMessage(_edit.Handle, EM_SETSEL, (IntPtr)selStart, (IntPtr)(selStart + selLen));
        }

        /// <summary>编辑框基准宽度：墨迹宽与控件自排宽的较大者 + 固定外扩 + 滚动余量。</summary>
        private int BoxBaseWidth()
        {
            return Math.Max(Math.Max((int)Math.Ceiling(_valW), ValueInkWidth()), EditSelfWidth(_edit.Text)) + EditOverhang + EditScrollPad;
        }

        /// <summary>当前编辑框宽度（未算过时按基准宽兜底，保证 OnPaint/MeasureWidth 永不为 0）。</summary>
        private int BoxWidth()
        {
            if (_boxW <= 0) _boxW = BoxBaseWidth();
            return _boxW;
        }

        private int MeasureWidth()
        {
            using (var fLab = Theme.F(10.5f))
            using (var fVal = Theme.F(12f, FontStyle.Bold))
            using (var fUnit = Theme.F(10f))
            {
                int w = 16 + 8;                                   // 铅笔 + 间距
                w += TextRenderer.MeasureText("公称尺寸", fLab).Width;
                w += 12;
                w += BoxWidth();                                  // 数值框真实宽度（含探针补量）
                w += UnitGap;                                     // 数值(框)右缘到 mm 的固定缝（与 OnPaint 一致）
                w += TextRenderer.MeasureText("mm", fUnit).Width;
                // 右端再留 8px 呼吸，长数字（7–9 位）时 mm 也不会贴住或压到数字
                w += 8;
                return w;
            }
        }

        /// <summary>
        /// 数值墨迹宽度。v1.5.14：改成「整串量 + 逐字量取大」再 +6 冗余——GDI 在 ClearType 下
        /// 逐字步进累计会比整串 MeasureText 宽，7 位以上正好把末位顶到框外（用户截图 3669366 只露出 3669）。
        /// 逐字累加能覆盖这种舍入差，取两者最大值最稳。
        /// </summary>
        private int ValueInkWidth()
        {
            string val = string.IsNullOrEmpty(_edit.Text) ? "100" : _edit.Text;
            using (var fVal = Theme.F(12f, FontStyle.Bold))
            {
                int whole = TextRenderer.MeasureText(val, fVal, Size.Empty, NoPad).Width;
                int perChar = 0;
                foreach (char ch in val)
                {
                    perChar += TextRenderer.MeasureText(ch.ToString(), fVal, Size.Empty, NoPad).Width;
                }
                return Math.Max(whole, perChar);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            using (var fLab = Theme.F(10.5f))
            using (var fVal = Theme.F(12f, FontStyle.Bold))
            using (var fUnit = Theme.F(10f))
            {
                // v1.5.6：全部元素在 30 高行盒内垂直居中（与 AddBarLabel 的 MiddleLeft 同一套
                // TextRenderer 居中标志），铅笔图标与文字共用同一中线，消除“图标/文字高低不一”。
                const int rowH = 30;
                float x = 0;

                // 铅笔图标（16×16，垂直居中于行盒，中心 y=15）
                using (var icon = Glyph.Make(GlyphKind.Pencil, Theme.Ink3, 16, 1.7f))
                    g.DrawImage(icon, x, (rowH - 16) / 2f, 16, 16);
                x += 16 + 8;

                // 标签
                float labW = DrawCentered(g, "公称尺寸", fLab, Theme.Ink, x, rowH);
                x += labW + 12;

                // 数值（粗体）：测量并缓存几何，供编辑框严格重合；记录命中矩形（整行高均可点）
                string val = string.IsNullOrEmpty(_edit.Text) ? "100" : _edit.Text;
                var szVal = TextRenderer.MeasureText(g, val, fVal, Size.Empty, NoPad);
                _valX = x;
                // v1.5.14：mm 的落点用「整串/逐字取大」的墨迹宽，长串下 mm 不会压到末位数字
                _valW = Math.Max(szVal.Width, ValueInkWidth());
                _valueRect = new RectangleF(x - 3, 0, _valW + 6, rowH);

                // 非编辑态才自绘数值与下划线；编辑态由同位置 TextBox 接管（白底盖住，避免重影/穿线）。
                if (!_editing)
                {
                    // v1.5.51（用户：点选后数字往上移动）：空闲态必须和编辑态用**同一套基线**。
                    // 编辑态是 PlainBox：按字体行（参照串「国H0」）居中、画在自己的 Bounds 里；
                    // 这里就照它的 Bounds 与算法把数字画在同一像素位置，两态零位移。
                    // 注意：不能读 _edit.Left——首帧布局前它的 Bounds 还是 0，数字会画到标签上（CI 实测踩过）。
                    // X 一律用 _valX（与 SyncEditBounds 同一个源），纵向用编辑框真实高度与 Top（已按系统钳制居中）。
                    int ex0 = Math.Max(0, (int)Math.Round(_valX)) + EditDx;
                    int eh = _edit.Height > 2 ? _edit.Height : 20;
                    int etop = _edit.Height > 2 ? _edit.Top : (EditHeight - eh) / 2;
                    var rik = TextInk.Measure("国H0", fVal, eh);
                    int rty = etop + (eh - rik.Height) / 2 - rik.Top;
                    int dw = (int)Math.Max(_boxW, _valW + 24) + 8;
                    TextRenderer.DrawText(g, val, fVal,
                        new Rectangle(ex0 + 1, rty, dw, eh), Theme.Ink,
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine |
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                    // 数值下划线：贴墨迹底部（同一套基线算出来，不再随文字高度变）
                    float lineY = rty + rik.Top + rik.Height - 1;
                    using (var pen = new Pen(Theme.CardLineStrong, 1.4f))
                        g.DrawLine(pen, ex0 + 1, lineY, ex0 + 1 + _valW, lineY);
                }
                // v1.5.16/17：编辑态与空闲态用同一落点——数值框真实宽度 + UnitGap。
                // 不再读 _edit.Right（输入框是压在自绘层上的真实窗口，动态取值会随文本宽度跳位，
                // 且会把 mm 顶出控件右缘被裁）。MeasureWidth 已把这两段计入控件宽度，故永不重叠。
                x = x + BoxWidth() + UnitGap;

                // 单位 mm
                DrawCentered(g, "mm", fUnit, Theme.Ink2, x, rowH);
            }
        }

        /// <summary>在 30 高行盒内垂直居中绘制单行文字（与 Label.MiddleLeft 同标志，保证跨控件同中线），返回紧边界宽度。</summary>
        private static float DrawCentered(Graphics g, string text, Font f, Color c, float x, int rowH)
        {
            var sz = TextRenderer.MeasureText(g, text, f, Size.Empty, NoPad);
            var rect = new Rectangle((int)Math.Round(x), 0, sz.Width + 2, rowH);
            TextRenderer.DrawText(g, text, f, rect, c,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            return sz.Width;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = _valueRect.Contains(e.Location) ? Cursors.IBeam : Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!_editing && _valueRect.Contains(e.Location)) BeginEdit();
        }

        private void BeginEdit()
        {
            _editing = true;
            _beginText = _edit.Text;
            // 与自绘数值同一左缘、同一 30 高行盒（单行 TextBox 垂直居中，与 DrawCentered 同中线），
            // 左对齐 + 零边距：进入编辑时数字像素位置不变，仅出现选区/光标。
            SyncEditBounds();
            _edit.Visible = true;
            // v1.5.36（用户：点一下整块都填色，反而看不出选了哪几位）：
            // 编辑框保持白底黑字，只落光标；局部选区由 PlainBox 自绘主题青，不再整块变色。
            _edit.BackColor = Color.White;
            _edit.ForeColor = Theme.Ink;
            _edit.BringToFront();
            _edit.Focus();
            _edit.SelectionStart = _edit.TextLength;
            _edit.SelectionLength = 0;
        }

        /// <summary>按当前文本宽度同步编辑框 Bounds（左缘固定为 _valX，宽度跟随文本，避免与 mm 重叠）。</summary>
        private void SyncEditBounds()
        {
            // v1.5.16：编辑框宽度 = 墨迹宽 + EditOverhang（与 OnPaint/MeasureWidth 同一常量），
            // 右侧 mm 的落点据此确定，长数字边打字边撑开也不会压到单位
            int valW = ProbeBoxWidth();          // v1.5.17：按控件自排宽 + 探针补量，首字不再被横向滚动推出框外
            int x = (int)Math.Round(_valX) + EditDx;
            // 单行 TextBox 设 Height=30 会被系统按字体首选高度钳到约 20px（CI 实测），若 Top=0 则
            // 文字贴行盒顶部、比 OnPaint 的 VerticalCenter 自绘数字高约 5px，进入编辑瞬间数字上跳、
            // 顶部被裁（极限页/配合页两处公称尺寸同因）。先强制建句柄并给行盒高，读回系统钳制后的真实
            // 高度（异常时回退 PreferredHeight），再在 30 高行盒内垂直居中，使编辑/非编辑文字同中线。
            _ = _edit.Handle;
            _edit.Bounds = new Rectangle(x, 0, valW, EditHeight);
            int realH = _edit.Height;
            if (realH <= 0 || realH > EditHeight)
            {
                realH = _edit.PreferredHeight;
                if (realH <= 0 || realH > EditHeight) realH = EditHeight;
            }
            int top = (EditHeight - realH) / 2;
            _edit.Bounds = new Rectangle(x, top, valW, realH);
            ResetHScroll(_edit.SelectionStart, _edit.SelectionLength);
            Dbg("text=" + _edit.Text + " valX=" + _valX.ToString("F1") + " box=" + _boxW
                + " ink=" + ValueInkWidth() + " self=" + EditSelfWidth(_edit.Text)
                + " pos0=" + _edit.GetPositionFromCharIndex(0).X
                + " client=" + _edit.ClientSize.Width + "x" + _edit.ClientSize.Height
                + " " + ScrollDbg());
        }

        private void Commit()
        {
            if (!_editing) return;
            _editing = false;
            _edit.Visible = false;
            _edit.BackColor = Color.White;
            _edit.ForeColor = Theme.Ink;
            Invalidate();
        }

        private void CancelEdit()
        {
            _edit.Text = _beginText;
            _editing = false;
            _edit.Visible = false;
            _edit.BackColor = Color.White;
            _edit.ForeColor = Theme.Ink;
            Invalidate();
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
