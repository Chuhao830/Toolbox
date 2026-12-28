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
        // v1.6.3：极限结果卡「屏上那份」数值（复制时直接用它，保证复制=所见）
        private double _limNom; private int _limUp, _limLo; private bool _limPainted;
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
        internal void ShowMode(int mode)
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
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, FillColor = Theme.CardBg,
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
                Dock = DockStyle.Top, Height = 80, BackColor = Theme.CardBg, FillColor = Theme.CardBg,
                BorderColor = Theme.CardLine, Radius = -1, Padding = new Padding(14, 8, 14, 8)
            };
            var topBar = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBg };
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
            var gapTop = new Panel { Dock = DockStyle.Top, Height = 18, BackColor = Theme.PageBg };
            var gapBottom = new Panel { Dock = DockStyle.Bottom, Height = 18, BackColor = Theme.PageBg };

            // Dock 顺序（后加先停靠）：tip 占底 → opt 占顶 → 上/下间隔条 → main 填中间
            wrap.Controls.Add(mainCard);
            wrap.Controls.Add(gapTop);
            wrap.Controls.Add(gapBottom);
            wrap.Controls.Add(optCard);
            wrap.Controls.Add(_tipLim);
            _lim.Controls.Add(wrap);
        }

        // 顶部条右侧：切换器在第一行最右、图例在第二行最右（随宽度右对齐）
        // v1.6.8：按用户要求「1.6.3 的排列不要变」，这里还原成 1.6.3 的原摆位。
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

        // CI 钩子：--shot-fit 时直接切到「配合公差」视图（核对两页切换器是否同位置）
        public void ShowFitForShot()
        {
            ShowMode(1);
        }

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
                BackColor = Theme.CardLineStrong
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
                BackColor = Theme.CardBg
            };
            // 仅作数据载体（不加入控件树），Text 由 ComputeLimit 更新、FloatPaint 读取绘制
            _lblNom = new Label { Font = new Font("Segoe UI", 30f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Theme.Ink, Text = "100" };
            _lblLetter = new Label { Font = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Theme.Ink, Text = "H6" };
            _lblUp = new Label { Font = new Font("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Theme.Ink, Text = "+0" };
            _lblDn = new Label { Font = new Font("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Theme.Ink, Text = "−0.022" };
            var copyBtn = _copyBtn = new RoundButton
            {
                Size = new Size(30, 30), Location = new Point(334, 27), FlatStyle = FlatStyle.Flat,
                BackColor = Theme.CardBg, Cursor = Cursors.Hand, Text = "",
                Image = Glyph.Make(GlyphKind.Copy, Theme.Ink2, 16, 1.7f), ImageAlign = ContentAlignment.MiddleCenter
            };
            copyBtn.FlatAppearance.BorderColor = Theme.CardLineStrong;
            copyBtn.FlatAppearance.BorderSize = 1;
            copyBtn.Click += (s, e) => CopyLimit();
            _float.Controls.Add(copyBtn);
            // v1.5.88：结果卡内右键 = 直接复制（静默，不弹菜单、不弹提示）
            HookRightCopy(_float, () => CopyLimit(true));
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
            g.Clear(Theme.CardBg);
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
                var t = new TextLayer(g, 1f, 1f, 0f, 0f);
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
                t.AddAt(_lblNom.Text, fNom, b.Col(), nx, ny);

                float lx = nx + szNom.Width + 10;
                float ly = baseY - BaselineOffset(fLet);   // 与公称尺寸同一基线
                t.AddAt(_lblLetter.Text, fLet, b.Col(), lx, ly);

                float dx = lx + szLet.Width + 30;
                // v1.5.9：上/下偏差在 devW 列内右对齐（原两行都左对齐，"+0.022" 与 "0" 右缘参差）
                t.AddAt(_lblUp.Text, _lblUp.Font, b.Col(), dx + (devW - szUp.Width), 12);
                t.AddAt(_lblDn.Text, _lblDn.Font, b.Col(), dx + (devW - szDn.Width), 40);
                t.Flush();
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
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, FillColor = Theme.CardBg,
                BorderColor = Theme.CardLine, Radius = -1, Padding = new Padding(16, 14, 16, 14)
            };
            _matrix = new FitMatrixBox { Dock = DockStyle.Fill };
            _matrix.Picked += (r, c) => MatrixPicked(r, c);
            _matrix.CopyRequested += () => CopyFit();
            // v1.5.88：配合结果卡右键 = 直接复制（静默，不弹菜单、不弹提示）
            HookRightCopy(_matrix, () => CopyFit(true), pt => _matrix.InResultCard(pt));
            mainCard.Controls.Add(_matrix);

            // 选项卡：左侧「基孔/基轴 + 公称尺寸」，右侧「极限偏差/配合公差」视图切换
            var optCard = new RoundPanel
            {
                Dock = DockStyle.Top, Height = 54, BackColor = Theme.CardBg, FillColor = Theme.CardBg,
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
            var gapTop = new Panel { Dock = DockStyle.Top, Height = 18, BackColor = Theme.PageBg };
            var gapBottom = new Panel { Dock = DockStyle.Bottom, Height = 18, BackColor = Theme.PageBg };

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
            _limNom = _nominal; _limUp = b.Upper; _limLo = b.Lower; _limPainted = b.Available;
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

        /// <summary>
        /// v1.5.87（用户：复制成能直接粘出去的尺寸标注）：只给「Φ公称 上偏差下偏差」，
        /// 不带代号、不带「上偏差/下偏差」字样、不带依据，粘到图纸/文档里可直接用。
        /// 例：Φ8 +0.001−0.005。复制图标与卡内右键「复制」共用本方法。
        /// </summary>
        /// <summary>
        /// v1.5.90：结果卡内右键 = 立刻复制，不弹菜单、不弹提示。
        /// 走 ContextMenuStrip.Opening + e.Cancel：右键消息由系统送到控件后立刻被截住，
        /// 这条通路就是 v1.5.87 弹菜单时验证过的通路（鼠标消息确实能到卡片），
        /// 比只挂 MouseDown 稳（部分环境下卡片自绘会把 MouseDown 吃掉）。
        /// </summary>
        private DateTime _lastQuietCopy = DateTime.MinValue;
        private bool QuietGuard()
        {
            var now = DateTime.UtcNow;
            if ((now - _lastQuietCopy).TotalMilliseconds < 300) return false;
            _lastQuietCopy = now;
            return true;
        }

        private static void HookRightCopy(Control root, Action act, Func<Point, bool> allow = null)
        {
            var menu = new ContextMenuStrip();
            menu.Opening += (s, e) =>
            {
                e.Cancel = true;                                  // 菜单不显示，只做复制
                Point p;
                try { p = root.PointToClient(Cursor.Position); } catch { p = Point.Empty; }
                if (allow != null && !allow(p)) return;
                act();
            };
            root.ContextMenuStrip = menu;                          // 兜底通路，主通路是页面级消息过滤器
            foreach (Control ch in root.Controls) HookRightCopy(ch, act);
        }

        internal string BuildLimitText()
        {
            // v1.6.3：复制文本一律取「屏幕上正在显示的那份」数值，不再重新算一遍 ——
            // 重算一旦用的字段和画上去的不是同一次状态，就会复制出错值（用户：复制的数值是错误的）。
            if (_limPainted)
                return Tol.CopyLimitText(_limNom, _limUp, _limLo);
            var b = Tol.CalcBand(_hole, _letter, _grade, _nominal);
            return b.Available
                ? Tol.CopyLimitText(_nominal, b.Upper, b.Lower)
                : $"Φ{FmtNom(_nominal)} {b.Code} 在该尺寸段标准未列。";
        }

        private void CopyLimit(bool quiet = false)
        {
            if (quiet && !QuietGuard()) return;
            string s = BuildLimitText();
            bool ok = quiet ? Theme.CopyTextQuiet(s) : Theme.CopyText(s, this);
            if (!ok) RClickLog("写入剪贴板失败(极限偏差): " + s);
        }

        // ===== v1.5.91：页面级右键兜底（不依赖具体哪个控件收到消息）=====
        /// <summary>
        /// 极限结果卡的屏幕矩形。
        /// v1.6.3 修（用户：配合公差里复制出来的数值是错的）：隐藏视图里的控件虽然看不见，
        /// RectangleToScreen 仍会算出一份「上次布局」的屏幕矩形，而且和配合结果卡正好叠在同一角落，
        /// 于是配合模式下右键先被这张幽灵卡片命中，复制出去的是极限偏差那份陈旧数值（还带 Φ）。
        /// 这里按视图可见性收口：不在当前模式就返回空矩形，右键只可能命中屏上真正那张卡。
        /// </summary>
        internal Rectangle LimitCardScreenRect()
        {
            if (_float == null || _float.Parent == null) return Rectangle.Empty;
            if (_lim == null || !_lim.Visible || !_float.Visible) return Rectangle.Empty;
            return _float.RectangleToScreen(_float.ClientRectangle);
        }

        /// <summary>配合结果卡（右下角自绘面板）的屏幕矩形。同样只在配合模式下有效。</summary>
        internal Rectangle FitCardScreenRect()
        {
            if (_matrix == null) return Rectangle.Empty;
            if (_fit == null || !_fit.Visible || !IsMatrixOnScreen()) return Rectangle.Empty;
            return _matrix.ResultCardScreenRect();
        }

        /// <summary>配合矩阵当前是否真的在屏上（切到极限视图后它被 _fit 一起隐藏）。</summary>
        private bool IsMatrixOnScreen()
        {
            var c = _matrix as Control;
            while (c != null)
            {
                if (!c.Visible) return false;
                if (c == this) break;
                c = c.Parent;
            }
            return true;
        }

        /// <summary>
        /// 页面级右键处理：屏幕坐标落在哪张结果卡里就复制哪张，返回 true 表示已处理（要吞掉消息）。
        /// 走的是应用消息过滤器，所以不管右键消息落到 _float、_matrix 还是它们的子控件都能命中。
        /// </summary>
        internal bool HandleRightClickAt(Point screenPt)
        {
            try
            {
                var lr = LimitCardScreenRect();
                if (!lr.IsEmpty && lr.Contains(screenPt))
                {
                    CopyLimit(false);
                    return true;
                }
                var fr = FitCardScreenRect();
                if (!fr.IsEmpty && fr.Contains(screenPt))
                {
                    CopyFit(false);
                    return true;
                }
            }
            catch (Exception ex) { RClickLog("HandleRightClickAt 异常: " + ex.Message); }
            return false;
        }

        /// <summary>右键诊断日志（%TEMP%\toolbox_rclick.log），只在右键链路异常时写，便于定位。</summary>
        internal static void RClickLog(string msg)
        {
            try
            {
                string p = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "toolbox_rclick.log");
                System.IO.File.AppendAllText(p, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }

        // ===== v1.5.90：右键链路自检（CI 用真实鼠标右键点结果卡，再读剪贴板核对）=====
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);

        private static void Pump(int ms)
        {
            var until = Environment.TickCount + ms;
            while (Environment.TickCount < until) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
        }

        private static void RightClickAt(Point screenPt)
        {
            SetCursorPos(screenPt.X, screenPt.Y);
            System.Threading.Thread.Sleep(60);
            mouse_event(0x0008, 0, 0, 0, IntPtr.Zero);   // RIGHTDOWN
            System.Threading.Thread.Sleep(30);
            mouse_event(0x0010, 0, 0, 0, IntPtr.Zero);   // RIGHTUP
        }

        private static string RectBrief(Rectangle r)
            => r.IsEmpty ? "0x0" : (r.Width + "x" + r.Height);

        private static string ClipNow()
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; } catch { return "(读剪贴板失败)"; }
        }

        /// <summary>
        /// v1.6.3：CI 性能探针——整帧重绘耗时。同一进程里跑「缓存布局」与「每次重算」两组各 N 帧，
        /// 取中位数对比；CI 机器本身噪声很大（同一份代码不同 run 能差 40%），只有同进程 A/B 才可信。
        /// </summary>
        internal string MeasurePaint(int times)
        {
            if (_map == null) return "paint no-map";
            var box = _map;
            if (!box.Visible) box.Visible = true;
            Application.DoEvents();
            int n = Math.Max(6, times);
            var a = new List<double>();
            for (int i = 0; i < n; i++) a.Add(Frame(box));
            box.DisableLayoutCache = true;
            var b = new List<double>();
            for (int i = 0; i < n; i++) b.Add(Frame(box));
            box.DisableLayoutCache = false;
            Frame(box);
            return "paint cached med=" + Median(a).ToString("0.0") + "ms min=" + Min(a).ToString("0.0")
                 + " | nocache med=" + Median(b).ToString("0.0") + "ms min=" + Min(b).ToString("0.0")
                 + " | 省 " + (Median(b) - Median(a)).ToString("0.0") + "ms/帧 (n=" + n + ")";
        }

        private static double Frame(BandMapBox box)
        {
            var t = System.Diagnostics.Stopwatch.StartNew();
            box.Invalidate();
            box.Update();
            Application.DoEvents();
            t.Stop();
            return t.Elapsed.TotalMilliseconds;
        }

        private static double Median(List<double> v)
        {
            if (v.Count == 0) return 0;
            var c = new List<double>(v); c.Sort();
            return c[c.Count / 2];
        }

        private static double Min(List<double> v)
        {
            double m = double.MaxValue;
            foreach (var x in v) if (x < m) m = x;
            return v.Count == 0 ? 0 : m;
        }

        internal string RClickSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                var form = FindForm();
                if (form != null) { try { form.Activate(); form.Focus(); } catch { } Pump(300); }
                // ②' 极限模式下两张卡的命中矩形（配合那张必须是空的，否则会抢走右键）
                sb.AppendLine("lim.mode.limrect=" + RectBrief(LimitCardScreenRect()) + " lim.mode.fitrect=" + RectBrief(FitCardScreenRect()));
                // ① 极限偏差结果卡
                try { Clipboard.SetText("--清空占位--"); } catch { }
                var c1 = _float.PointToScreen(new Point(_float.Width / 3, _float.Height / 2));
                RightClickAt(c1);
                Pump(500);
                sb.AppendLine("limit.got=[" + ClipNow() + "]");
                sb.AppendLine("limit.exp=[" + BuildLimitText() + "]");

                // ② 配合结果卡（切到配合视图，点卡中心，再切回极限）
                _swLim.Select(1);
                Pump(700);
                // v1.6.3：配合模式下列出两张卡的命中矩形 —— 极限那张必须是 0x0，
                // 否则隐藏视图里的幽灵矩形会和配合结果卡叠在同一角落，右键复制到极限偏差的陈旧数值。
                sb.AppendLine("fit.mode.limrect=" + RectBrief(LimitCardScreenRect()) + " fit.mode.fitrect=" + RectBrief(FitCardScreenRect()));
                var c2 = _matrix.PointToScreen(_matrix.ResultCardCenter());
                RightClickAt(c2);
                Pump(500);
                sb.AppendLine("fit.got=[" + ClipNow() + "]");
                sb.AppendLine("fit.exp=[" + BuildFitText() + "]");
                sb.AppendLine("fit.caption=[" + _matrix.Caption + "]");
                _swLim.Select(0);
                Pump(300);
            }
            catch (Exception ex) { sb.AppendLine("EX " + ex.Message); }
            return sb.ToString();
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

        /// <summary>
        /// v1.5.87（用户：配合这边不带 Φ、也不要代号）：公称 + 两个数值，小值在前。
        /// 例：9 +0.013+0.037（屏上两个青色值，青 1 = 最大间隙 / 青 2 = 最小间隙）。
        /// </summary>
        internal string BuildFitText()
        {
            // v1.6.3：优先直接取绘到卡上的两个数值（Nominal/Clear1/Clear2），复制=所见
            if (_matrix != null && !string.IsNullOrEmpty(_matrix.Caption))
                return Tol.CopyFitText(_matrix.Nominal, _matrix.Clear1, _matrix.Clear2);
            double nom = _nominalField.Value;
            var row0 = FitRows[_fitRow];
            int hg = int.Parse(row0.H.Substring(1), CultureInfo.InvariantCulture);
            string hl, sl;
            if (_baseHole) { hl = "H"; sl = FitLetters[_fitCol]; }
            else { hl = FitLetters[_fitCol].ToUpperInvariant(); sl = "h"; }
            var f = Tol.CalcFit(hl, hg, sl, row0.G, nom);
            int a, b;
            if (f.Kind == "间隙配合") { a = f.MaxClear; b = f.MinClear; }
            else if (f.Kind == "过盈配合") { a = -f.MaxInterf; b = -f.MinInterf; }
            else { a = f.MaxClear; b = -f.MaxInterf; }
            return Tol.CopyFitText(nom, a, b);
        }

        private void CopyFit(bool quiet = false)
        {
            if (quiet && !QuietGuard()) return;
            string txt = BuildFitText();
            bool ok = quiet ? Theme.CopyTextQuiet(txt) : Theme.CopyText(txt, this);
            if (!ok) RClickLog("写入剪贴板失败(配合): " + txt);
        }

        // ===================== 工具 =====================
        // ===== v1.6.8 CI：复制入口实测用（真实点击坐标）=====
        /// <summary>v1.6.8 CI：键盘注入在 CI 会话里到不了被测进程时，用输入框自身的 CopySelection 验证复制内容。</summary>
        internal bool CopyNominalViaEditApi()
        {
            try
            {
                var ed = NominalEditBoxForProbe;
                if (ed == null) return false;
                var selAll = ed.GetType().GetMethod("SelectAll", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (selAll != null) selAll.Invoke(ed, null);
                var mi = ed.GetType().GetMethod("CopySelection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (mi == null) return false;
                mi.Invoke(ed, new object[] { false });
                return true;
            }
            catch { return false; }
        }

        internal Control NominalEditBoxForProbe
        {
            get
            {
                var f = (_nominalFieldLim != null && _nominalFieldLim.Visible) ? _nominalFieldLim : _nominalField;
                return f != null ? f.EditBox : null;
            }
        }
        internal string NominalTextForTest
        {
            get
            {
                var f = (_nominalFieldLim != null && _nominalFieldLim.Visible) ? _nominalFieldLim : _nominalField;
                return f != null && f.EditBox != null ? f.EditBox.Text.Trim() : "";
            }
        }
        internal Rectangle CopyBtnScreenRect()
        {
            return _copyBtn == null || !_copyBtn.Visible || _copyBtn.Parent == null
                ? Rectangle.Empty : _copyBtn.RectangleToScreen(_copyBtn.ClientRectangle);
        }
        internal Rectangle NominalEditScreenRect()
        {
            var f = (_nominalFieldLim != null && _nominalFieldLim.Visible) ? _nominalFieldLim : _nominalField;
            if (f == null || !f.Visible) return Rectangle.Empty;
            var e = f.EditBox;
            return e == null ? Rectangle.Empty : e.RectangleToScreen(e.ClientRectangle);
        }
        internal bool InFitMode { get { return _fit != null && _fit.Visible; } }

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
        /// <summary>把逻辑矩形换算成「设备像素上整格对齐」的矩形，再换算回逻辑坐标。
        /// 同一个格子的底色、边框、悬停环都从这一组整像素坐标出发，所以三者永远互相对齐，
        /// 悬停环按固定整数内缩后四缝必然等宽，也不会出现抗锯齿糊边（整像素边界填充是硬的）。</summary>
        internal static RectangleF SnapToDevice(RectangleF r, float sx, float sy, float ox, float oy)
        {
            float dl = MathF.Round(ox + r.X * sx), dt = MathF.Round(oy + r.Y * sy);
            float dr = MathF.Round(ox + r.Right * sx), db = MathF.Round(oy + r.Bottom * sy);
            if (dr - dl < 4) dr = dl + 4;
            if (db - dt < 4) db = dt + 4;
            return new RectangleF((dl - ox) / sx, (dt - oy) / sy, (dr - dl) / sx, (db - dt) / sy);
        }

        /// <summary>v1.6.3 修：悬停框三条硬要求——①四边等宽不糊边 ②完全居中 ③半径跟随「直角/圆角」主题。
        /// 矩阵绘制在 Translate/Scale 之后（极限偏差页还是非等比 sx≠sy），逻辑坐标描边会被拉成横竖不同宽，
        /// 所以整框（含圆角）都放到**设备像素空间**画，且入参 dev 必须是 SnapToDevice 出来的整像素矩形。
        /// 画法是「圆角矩形环」填充而不是描边：外框 = 整像素格子四边各内缩 gap，内框 = 外框再内缩线宽，
        /// 用 FillMode.Alternate 填成环。坐标全是整数 ⇒ 边缘硬、四缝恒为 gap 个整像素，不用逐格试相位。
        /// 半径取同心值（外半径 = 格子圆角 − gap，内半径 = 外半径 − 线宽），直角主题 RadiusSmall=0 直接方角。</summary>
        internal static void DrawEqualFrame(Graphics g, Color color, RectangleF dev, float devRadius, float px)
        {
            int w = Math.Max(1, (int)MathF.Round(px));
            float gap = 1f;                                    // v1.6.3：紧贴格子线（格子线本身占 1px），既不重合也不留白缝
            int L = (int)MathF.Round(dev.Left), T = (int)MathF.Round(dev.Top);
            int R = (int)MathF.Round(dev.Right), B = (int)MathF.Round(dev.Bottom);
            if (R - L - (gap + w) * 2 < 8 || B - T - (gap + w) * 2 < 8) return;
            // GDI+ 的填充把给定坐标当像素中心，整像素边界会各沾 50%，所以整体 -0.5 让带宽正好铺满整像素。
            // 宽高按「首末像素都算进去」取：内侧可用像素 = R-L-1，环占满除两侧 gap 之外的全部，
            // 这样左右（上下）两条框线都紧贴格子线，不会出现一侧贴住、另一侧差 1px。
            var outer = new RectangleF(L + gap - 0.5f, T + gap - 0.5f, R - L - gap * 2 + 1, B - T - gap * 2 + 1);
            var inner = new RectangleF(outer.X + w, outer.Y + w, outer.Width - w * 2, outer.Height - w * 2);
            float radOut = devRadius <= 0.01f ? 0f : Math.Max(0f, devRadius - gap);
            float radIn = devRadius <= 0.01f ? 0f : Math.Max(0f, radOut - w);
            var st = g.Save();
            g.ResetTransform();
            using (var path = new GraphicsPath(FillMode.Alternate))
            using (var po = Glyph.RoundedRect(outer, radOut))
            using (var pi = Glyph.RoundedRect(inner, radIn))
            using (var br = new SolidBrush(color))
            {
                path.AddPath(po, false);
                path.AddPath(pi, false);
                g.FillPath(br, path);
            }
            g.Restore(st);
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
            BackColor = Theme.CardBg;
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
                using (var penSep = new Pen(Theme.CardLineStrong, 1f))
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
                FlatAppearance.MouseOverBackColor = Theme.CardBg;
                FlatAppearance.MouseDownBackColor = Theme.CardBg;
                BackColor = Theme.CardBg;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                g.Clear(BackColor);
                var f = Theme.F(12.75f, Active ? FontStyle.Bold : FontStyle.Regular);   // 共享字体，不 Dispose
                using (var b = new SolidBrush(Active ? Theme.Ink : Theme.Weak))
                {
                    var sf = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center,
                        FormatFlags = StringFormatFlags.NoWrap
                    };
                    var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                    t.Add(Text, f, b.Col(), new RectangleF(0, 0, Width, Height - 3));
                    t.Flush();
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
            BackColor = Theme.CardBg;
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
            var f = Theme.F(9.75f);   // 共享字体，不 Dispose
            using (var b = new SolidBrush(Theme.Sub))
            using (var bb = new SolidBrush(Theme.ChipBlue))
            using (var bg = new SolidBrush(Theme.ChipGreen))
            using (var bw = new SolidBrush(Theme.CardBg))
            using (var pBlue = new Pen(Theme.ChipBlueLine, 1.5f))
            using (var pGreen = new Pen(Theme.ChipGreenLine, 1.5f))
            using (var pGray = new Pen(Theme.CardLineStrong, 1.5f))
            {
                // v1.6.2（用户：预选统一加框显示、白格也要有标记）：图例跟着矩阵一起说「框」——
                //   常用 = 蓝底+蓝框、优先选用 = 绿底+绿框、非预选 = 白底+灰框，三种状态都能对上号。
                var items = new[]
                {
                    new { Txt = "常用公差带", Fill = bb, Pen = pBlue },
                    new { Txt = "优先选用公差带", Fill = bg, Pen = pGreen },
                    new { Txt = "非预选", Fill = bw, Pen = pGray },
                };
                // v1.5.15：按墨迹宽 + 4px 余量算，右端再留 4px，保证最后一个字（“带”）完整不被裁边
                var ws = new float[items.Length];
                float total = 0;
                const float gap = 18, box = 14, ib = 6, rightPad = 4;
                for (int i = 0; i < items.Length; i++)
                {
                    ws[i] = (float)TextRenderer.MeasureText(g, items[i].Txt, f, Size.Empty, TextFormatFlags.NoPadding).Width;
                    total += box + ib + ws[i] + (i < items.Length - 1 ? gap : 0);
                }
                total += rightPad;
                float x = (float)Math.Floor(Width - total);
                // 整数落点 + 正方形（14×14）+ 半径 3：四边对称，不再一角色深一角发虚
                float y = (float)Math.Floor((Height - box) / 2f);
                // v1.5.17：半径不再写死 3，派生自 Theme.RadiusSmall（直角态 0 / 圆角态 3），
                // 与其余控件同一套令牌，切直角界面时不会再残留一个圆角色块。
                var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                for (int i = 0; i < items.Length; i++)
                {
                    using (var lp = Glyph.RoundedRect(new RectangleF(x, y, box, box), Theme.RadiusSmall))
                    {
                        g.FillPath(items[i].Fill, lp);
                        g.DrawPath(items[i].Pen, lp);
                    }
                    t.AddAt(items[i].Txt, f, b.Col(), x + box + ib, y - 1);
                    x = (float)Math.Floor(x + box + ib + ws[i] + gap);
                }
                t.Flush();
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
        // v1.6.3（用户：鼠标移过去后没有任何变化）：格级悬停态——记住悬停代号与它上次的屏幕矩形，只重画这两块
        private string _hoverCode = "";
        private Rectangle _hoverRect = Rectangle.Empty;

        public BandMapBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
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

        /// <summary>v1.6.3：矩阵布局缓存（尺寸/列集合不变就复用，悬停重绘不再重算）。</summary>
        private sealed class MapLayout
        {
            public string Key;
            public float Sx = 1f, Sy = 1f, Ox, Oy, Scale = 1f, CellPx = 15f;
            public int UsePx = 15;
            public readonly List<(string Code, RectangleF Rect)> Cells = new List<(string, RectangleF)>();
            public readonly List<RectangleF> Hit = new List<RectangleF>();
            private readonly Dictionary<string, float> _th = new Dictionary<string, float>(StringComparer.Ordinal);
            public float TextH(string code, Font f, Graphics g)
            {
                float v;
                if (_th.TryGetValue(code, out v)) return v;
                v = g.MeasureString(code, f).Height;
                _th[code] = v;
                return v;
            }
        }

        private MapLayout _lay;

        /// <summary>v1.6.3：CI 性能探针用——置 true 时每次重算布局（与缓存版同进程 A/B 对比，抵消机器噪声）。</summary>
        internal bool DisableLayoutCache;

        private MapLayout EnsureLayout()
        {
            string key = Width + "/" + Height + "/" + (Hole ? 1 : 0) + "/" + (ShowAllColumns ? 1 : 0) + "/" + ReserveBottom;
            if (_lay != null && _lay.Key == key && !DisableLayoutCache) return _lay;

            var lay = new MapLayout { Key = key };
            var cols = new List<(string L, int G0, int G1, int Gap)>(ActiveCols());

            float availW = Math.Max(120, Width - 16);
            float availH = Math.Max(120, Height - 10 - ReserveBottom);

            int minG = int.MaxValue, maxG = 0, xa = int.MaxValue, xb = 0, xx = 0;
            foreach (var c in cols)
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
            lay.Sx = sx; lay.Sy = sy;
            lay.Scale = Math.Min(sx, sy);
            lay.Ox = 8f - xa * sx;
            lay.Oy = 2f - (minG - 1) * (CH + GY) * sy;

            // v1.5.57：网格一律不动，只在 15px 塞不下最宽代号时整块降到装得下的最大字号
            int px15 = (int)Math.Round(15f * sy);
            int availPx = (int)Math.Round(CW * sx) - 6;
            int usePx = px15;
            for (; usePx > 10; usePx--)
            {
                bool fit = true;
                using (var tf = new Font("Segoe UI", usePx, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    foreach (var c0 in cols)
                    {
                        for (int gr0 = c0.G0; gr0 <= c0.G1 && fit; gr0++)
                        {
                            string cd = (Hole ? c0.L.ToUpperInvariant() : c0.L) + gr0.ToString(CultureInfo.InvariantCulture);
                            var m = TextRenderer.MeasureText(cd, tf, Size.Empty,
                                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                            if (m.Width > availPx) fit = false;
                        }
                        if (!fit) break;
                    }
                }
                if (fit) break;
            }
            if (usePx < 10) usePx = 10;
            lay.UsePx = usePx;
            lay.CellPx = usePx / sy;

            int x = 0;
            foreach (var c in cols)
            {
                x += c.Gap;
                for (int gr = c.G0; gr <= c.G1; gr++)
                {
                    int top = (gr - 1) * (int)(CH + GY);
                    string letter = Hole ? c.L.ToUpperInvariant() : c.L;
                    var rect = SnapToDevice(new RectangleF(x, top, CW, CH), sx, sy, lay.Ox, lay.Oy);
                    lay.Cells.Add((letter + gr.ToString(CultureInfo.InvariantCulture), rect));
                    lay.Hit.Add(new RectangleF(lay.Ox + rect.X * sx, lay.Oy + rect.Y * sy, rect.Width * sx, rect.Height * sy));
                }
                x += (int)(CW + GX);
            }
            _lay = lay;
            return lay;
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
            // v1.6.3（性能）：几何、字号拟合、命中矩形全部来自缓存布局 —— 这几样只跟控件尺寸/列集合有关，
            // 跟悬停/选中无关。原来是每帧重算：最多 5 个候选字号 × 全矩阵每格一次 TextRenderer.MeasureText，
            // 鼠标扫过时一帧要跑两三百次 GDI 排版。现在布局不变就直接复用。
            var lay = EnsureLayout();
            float scale = lay.Scale;                 // 仅用于描边粗细换算
            g.TranslateTransform(lay.Ox, lay.Oy);
            g.ScaleTransform(lay.Sx, lay.Sy);
            var txt = new TextLayer(g, lay.Sx, lay.Sy, lay.Ox, lay.Oy);   // v1.5.56：文字统一走 GDI 清晰化
            float cellPx = lay.CellPx;


            using (var f = new Font("Segoe UI", cellPx, FontStyle.Bold, GraphicsUnit.Pixel))   // v1.5.53：格子代号加粗
            using (var sfCell = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            // v1.6.2（用户：预选统一加框显示、白格也要有标记）：
            //   绿底→深绿框 / 蓝底→深蓝框 / 白底→灰框，三种状态都靠「框」表达，白格不再是一片空白。
            using (var penPlain = new Pen(Theme.CardLineStrong, 1.5f / scale))
            using (var penBlueF = new Pen(Theme.ChipBlueLine, 1.5f / scale))
            using (var penGreenF = new Pen(Theme.ChipGreenLine, 1.5f / scale))
            using (var penSel = new Pen(Theme.TealDark, 2.5f / scale))
            using (var bWhite = new SolidBrush(Theme.CardBg))
            using (var bBlue = new SolidBrush(Theme.ChipBlue))
            using (var bGreen = new SolidBrush(Theme.ChipGreen))
            using (var bInk = new SolidBrush(Theme.DeepInk))
            using (var bBlueTxt = new SolidBrush(Color.White))
            using (var bGreenTxt = new SolidBrush(Color.White))
            {
                // 格子圆角跟随全局设置：直角模式=0，圆角模式取较小半径（不写死 R 角）
                float cellR = Theme.RadiusSmall;   // 极限页错落矩阵格子：跟随全局（圆角态 3 / 直角态 0）
                // v1.6.3（性能）：格子几何/代号/命中共用一份缓存，绘制只做填色描边 + 缓存字高
                string selCode = (Hole ? Letter.ToUpperInvariant() : Letter) + Grade.ToString(CultureInfo.InvariantCulture);
                for (int ci = 0; ci < lay.Cells.Count; ci++)
                {
                    string code = lay.Cells[ci].Code;
                    var rect = lay.Cells[ci].Rect;

                    bool pref = Hole ? Tol.PrefHole.Contains(code) : ToleranceTab.PrefAxis.Contains(code);
                    bool common = Hole ? Tol.CommonHole.Contains(code) : ToleranceTab.CommonAxis.Contains(code);
                    Brush bg = pref ? bGreen : common ? bBlue : bWhite;
                    Brush fg = pref ? bGreenTxt : common ? bBlueTxt : bInk;

                    var path = RoundRect(rect, cellR);
                    g.FillPath(bg, path);
                    g.DrawPath(pref ? penGreenF : common ? penBlueF : penPlain, path);
                    // v1.6.3：悬停反馈——格内再叠一圈主题青细框；非预选白格额外铺极浅青底
                    if (_hoverCode.Length > 0 && code == _hoverCode)
                    {
                        if (!pref && !common)
                            using (var bh = new SolidBrush(Theme.TealLl)) g.FillPath(bh, path);
                        else
                            using (var bh = new SolidBrush(Color.FromArgb(44, 255, 255, 255))) g.FillPath(bh, path);
                        if (code != selCode)
                        {
                            bool solid = pref || common;
                            DrawEqualFrame(g, solid ? Theme.TealDark : Theme.Teal, lay.Hit[ci],
                                           cellR * Math.Min(lay.Sx, lay.Sy), 2f);
                        }
                    }
                    // v1.5.36：按实测字高精确垂直居中（字高按代号缓存，同一布局下只量一次）
                    float th = lay.TextH(code, f, g);
                    float cy2 = rect.Y + (rect.Height - th) / 2f;
                    txt.Add(code, f, fg.Col(), new RectangleF(rect.X, cy2, rect.Width, th));

                    if (code == selCode)
                    {
                        var sel = new RectangleF(rect.X + 1.2f, rect.Y + 1.2f, rect.Width - 2.4f, rect.Height - 2.4f);
                        g.DrawPath(penSel, RoundRect(sel, cellR));
                    }

                    _hit.Add(lay.Hit[ci]);
                    _hitCode.Add(code);
                }
            }   // using(画笔/画刷)
            // v1.5.56：几何画完后退回屏幕坐标，用 GDI ClearType 在整数像素上重画文字
            txt.Flush();

            // 矩阵绘制完成后，按当前真实尺寸校正浮动结果卡位置（_float 是本子控件，层级在矩阵之上）
            OverlayLayout?.Invoke();
        }

        /// <summary>v1.6.3：CI 性能探针用——取几个格子代号（模拟鼠标扫过）。</summary>
        internal List<string> HoverSamples()
        {
            var r = new List<string>();
            for (int i = 0; i < _hitCode.Count && r.Count < 8; i += Math.Max(1, _hitCode.Count / 8)) r.Add(_hitCode[i]);
            return r;
        }

        /// <summary>v1.6.3：CI 性能探针用——直接设悬停格（与 OnMouseMove 里那段等价）。</summary>
        internal void SetHoverCode(string code)
        {
            if (code == _hoverCode) return;
            _hoverCode = code ?? "";
            _hoverRect = Rectangle.Empty;
            for (int i = 0; i < _hitCode.Count; i++)
                if (_hitCode[i] == _hoverCode) { _hoverRect = Rectangle.Round(_hit[i]); break; }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = -1;
            for (int i = 0; i < _hit.Count; i++) { if (_hit[i].Contains(e.Location)) { idx = i; break; } }
            string code = idx < 0 ? "" : _hitCode[idx];
            Cursor = idx < 0 ? Cursors.Default : Cursors.Hand;
            if (code == _hoverCode) return;
            var old = _hoverRect;
            _hoverCode = code;
            _hoverRect = idx < 0 ? Rectangle.Empty : Rectangle.Round(_hit[idx]);
            if (old.Width > 0) Invalidate(Rectangle.Inflate(old, 3, 3));
            if (_hoverRect.Width > 0) Invalidate(Rectangle.Inflate(_hoverRect, 3, 3));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverCode.Length == 0) return;
            var old = _hoverRect;
            _hoverCode = ""; _hoverRect = Rectangle.Empty;
            Cursor = Cursors.Default;
            if (old.Width > 0) Invalidate(Rectangle.Inflate(old, 3, 3));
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

        /// <summary>v1.5.91：结果卡的屏幕矩形（页面级右键命中用）。</summary>
        public Rectangle ResultCardScreenRect()
        {
            var rc = _resultRect;
            var r = new RectangleF(_ox + rc.X * _scale, _oy + rc.Y * _scale, rc.Width * _scale, rc.Height * _scale);
            var cr = Rectangle.Round(r);
            return RectangleToScreen(cr);
        }

        /// <summary>v1.5.90：结果卡中心（控件坐标），自检时用来对准右键。</summary>
        public Point ResultCardCenter()
        {
            var rc = _resultRect;
            var r = new RectangleF(_ox + rc.X * _scale, _oy + rc.Y * _scale, rc.Width * _scale, rc.Height * _scale);
            return Point.Round(new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f));
        }

        /// <summary>v1.5.88：点是否落在右下结果卡内（右键直接复制的命中判定）。</summary>
        public bool InResultCard(Point p)
        {
            var rc = _resultRect;
            var onScreen = new RectangleF(_ox + rc.X * _scale, _oy + rc.Y * _scale, rc.Width * _scale, rc.Height * _scale);
            return onScreen.Contains(p);
        }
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
        // v1.6.3（用户：鼠标移过去后没有任何变化）：格级悬停态（按命中序号 + 上次屏幕矩形只重画两块）
        private int _hoverIdx = -1;
        private Rectangle _hoverRect = Rectangle.Empty;

        public FitMatrixBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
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
            // v1.6.8（用户截图：960 宽窗口下矩阵最右一列 X5 直接看不见）：
            // 上面那套「先按高度定 scale、再按宽度填列」在窄而矮的窗口里会算出刚好压线，
            // 右缘差一列就整列落到可视区外。这里加最后一道兜底：宽度放不下就只按宽度缩。
            if (tw * scale > Width - 12)
            {
                scale = (Width - 12) / tw;
                if (scale < 0.35f) scale = 0.35f;
            }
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
            var txt = new TextLayer(g, scale, scale, ox, oy);   // v1.5.56：文字清晰化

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
            using (var bWhite = new SolidBrush(Theme.CardBg))
            using (var bGreen = new SolidBrush(Theme.ChipGreen))
            using (var bInk = new SolidBrush(Theme.Ink))
            using (var bSub = new SolidBrush(Theme.Ink2))
            using (var bWhiteTxt = new SolidBrush(Color.White))
            using (var penCell = new Pen(Theme.CellLine, 1f / scale))
            using (var penZone = new Pen(Theme.CardLineStrong, 1.2f / scale))
            // v1.6.2：预选格统一「实底 + 深一档的框」，非预选白格加灰框，三态靠框都能分辨
            using (var penPref = new Pen(Theme.ChipGreenLine, 1.5f / scale))
            using (var penPlain = new Pen(Theme.CardLineStrong, 1.5f / scale))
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
                txt.Add(cornerTxt, fCn, bSub.Col(), corner);

                // axis 行
                var axis = new RectangleF(RH, 0, 19 * _cw, AH);
                g.FillRectangle(bAxis, axis);
                g.DrawRectangle(penCell, axis.X, axis.Y, axis.Width, axis.Height);
                txt.Add(BaseHole ? "轴" : "孔", fCnB, bSub.Col(), axis);

                // 列头
                for (int ci = 0; ci < 19; ci++)
                {
                    var r = new RectangleF(RH + ci * _cw, AH, _cw, CH);
                    g.FillRectangle(bCol, r);
                    g.DrawRectangle(penCell, r.X, r.Y, r.Width, r.Height);
                    string lab = BaseHole ? FitLetters[ci] : FitLetters[ci].ToUpperInvariant();
                    txt.Add(lab, fNumB, bInk.Col(), r);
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
                    txt.Add(z.Name, fZone, bSub.Col(), r);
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
                    txt.Add(rowHead, fRow, bInk.Col(), rh);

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
                        var cell = SnapToDevice(new RectangleF(slot.X + CellGap, slot.Y + CellGap,
                                                  slot.Width - CellGap * 2, slot.Height - CellGap * 2), scale, scale, ox, oy);
                        bool pref = Array.IndexOf(row.Pref, letter) >= 0;
                        int hitIdx = _hit.Count;   // v1.6.3：悬停按命中序号判定（本格马上要加入 _hit）
                        using (var cellPath = Glyph.RoundedRect(cell, Theme.RadiusSmall))
                        {
                            g.FillPath(pref ? bGreen : bWhite, cellPath);
                            g.DrawPath(pref ? penPref : penPlain, cellPath);
                            // v1.6.3：悬停反馈——白格铺极浅青底 + 主题青细框；绿格只加青框，不动实底；
                            // 当前选中格已有 2.5px 深青外框，不再叠框。
                            if (_hoverIdx == hitIdx)
                            {
                                if (!pref) using (var bh = new SolidBrush(Theme.TealLl)) g.FillPath(bh, cellPath);
                                // 绿实底上青框几乎看不出来，再叠一层淡淡的提亮，悬停才读得出来
                                else using (var bh = new SolidBrush(Color.FromArgb(44, 255, 255, 255))) g.FillPath(bh, cellPath);
                                if (!(ri == SelRow && ci == SelCol))
                                {
                                    // v1.6.3 修：同 BandMapBox——走设备像素空间，四边等宽
                                    DrawEqualFrame(g, pref ? Theme.TealDark : Theme.Teal,
                                                   new RectangleF(ox + cell.X * scale, oy + cell.Y * scale,
                                                                  cell.Width * scale, cell.Height * scale),
                                                   Theme.RadiusSmall * scale, 2f);
                                }
                            }
                        }

                        string topCode, botCode;
                        if (BaseHole) { topCode = row.H; botCode = letter + row.G.ToString(CultureInfo.InvariantCulture); }
                        else { topCode = letter.ToUpperInvariant() + hGrade.ToString(CultureInfo.InvariantCulture); botCode = "h" + row.G.ToString(CultureInfo.InvariantCulture); }

                        var txtBrush = pref ? bWhiteTxt : bInk;
                        // 上代号（粗体，主色）——v1.5.36（用户：上下两行往中线靠、字放大）：
                        // 按实测文字高度把两行整体居中摆放，不再一贴顶一贴底。
                        var szTop = g.MeasureString(topCode, fNumB);
                        var szBot = g.MeasureString(botCode, fNum);
                        float midY = cell.Y + cell.Height / 2f;
                        float topY = midY - 1.5f - szTop.Height;
                        txt.Add(topCode, fNumB, txtBrush.Col(), new RectangleF(cell.X, topY, cell.Width, szTop.Height));
                        // 横线：v1.5.14 修「线条大小不一」——原来按 cell 宽 78% + 小数 y 用 Pen 画，
                        // 每个格子落在不同亚像素相位，有的 1px 实、有的 2px 虚，绿格里 0xCC 白更“胖”。
                        // 改为：长度固定左右各内缩 9px，粗细锁死 1 个设备像素（先对齐像素栅格再 FillRectangle），
                        // 颜色统一（绿格纯白、灰格 Ink3），所有格子完全一致。
                        float barX1 = cell.X + 9f, barX2 = cell.Right - 9f;
                        float barDevY = (float)Math.Round((cell.Y + cell.Height / 2f) * scale) / scale;
                        using (var barBrush = new SolidBrush(pref ? Color.White : Theme.Ink3))
                            g.FillRectangle(barBrush, barX1, barDevY, barX2 - barX1, 1f / scale);
                        // 下代号（粗体、次级灰；优先格仍为白）——恢复 v1.5.59 观感
                        var loBrush = pref ? bWhiteTxt : bSub;
                        txt.Add(botCode, fNumB, loBrush.Col(), new RectangleF(cell.X, midY + 1.5f, cell.Width, szBot.Height));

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
            DrawFitResult(g, txt);   // 矩阵格子绘制完后，在右下空白自绘配合结果（同一坐标系，随矩阵缩放）

            // 恢复裁剪并绘制圆角外框（描边宽度按缩放还原为物理 1px）
            g.Restore(matrixState);
            using (var framePath = Glyph.RoundedRect(matrixRect, Theme.RadiusPanel))
            using (var framePen = new Pen(Theme.CardLine, 1f / scale))
                g.DrawPath(framePen, framePath);

            txt.Flush();   // v1.5.56：退回屏幕坐标，GDI ClearType 重画全部文字
        }

        // 右下结果区：浅底圆角面板（图例 + 公式 + 复制按钮 + 底部说明），全部在矩阵同一逻辑坐标系内随缩放联动。
        private void DrawFitResult(Graphics g, TextLayer outer)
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
            using (var bBtn = new SolidBrush(Theme.CardBg))
            using (var pBtn = new Pen(Theme.CardLine, 1f))
            {
                g.FillPath(bBtn, btnPath);
                g.DrawPath(pBtn, btnPath);
            }
            using (var icon = Glyph.Make(GlyphKind.Copy, Theme.Ink3, 14, 1.6f))
                g.DrawImage(icon, btnLogical.X + 6, btnLogical.Y + 6, 14, 14);

            using (var fLegend = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var fNom = new Font("Segoe UI", 23f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fFrac = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel))   // v1.5.61：与矩阵格子同一字体（原来是 Georgia 斜体）
            using (var fDev = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fClear = new Font("Segoe UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fCap = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var bInk = new SolidBrush(Theme.Ink))
            using (var bSub = new SolidBrush(Theme.Ink2))
            using (var bGreen = new SolidBrush(Theme.ChipGreen))
            using (var bClear = new SolidBrush(Theme.TealDark))
            using (var bCap = new SolidBrush(Theme.Ink3))
            {
                // 图例：圆角绿块 + 文字（与复制按钮同一行，垂直居中）
                var legendRow = new RectangleF(rc.X + 14, rc.Top + 10, rc.Width - 14 - btnS - 24, 26);
                var gb = new RectangleF(legendRow.X, legendRow.Y + (legendRow.Height - 15) / 2f, 15, 15);
                using (var gp = Glyph.RoundedRect(gb, Theme.RadiusSmall))
                    g.FillPath(bGreen, gp);
                outer.Add("优先选用配合", fLegend, bSub.Col(),
                        new RectangleF(legendRow.X + 21, legendRow.Y, legendRow.Width - 21, legendRow.Height), StringAlignment.Near);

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
                // fit 变换叠加在矩阵变换之上：屏幕缩放 = _scale*fit，屏幕原点 = (_ox + tx*_scale, _oy + ty*_scale)
                var ftxt = new TextLayer(g, _scale * fit, _scale * fit,
                                         _ox + tx * _scale, _oy + ty * _scale);

                float x = 0;
                // v1.5.36（用户：两条线粗细不一、左边模糊）：分数横线与偏差分隔线先只记逻辑位置，
                // 等退出缩放变换后统一按物理 1px、像素栅格对齐画一遍，全部一样粗、一样实。
                var crispLines = new List<float[]>();
                ftxt.AddAt(nom, fNom, bInk.Col(), x, (contentH - szNom.Height) / 2f);
                x += szNom.Width + gap;

                float fy = (contentH - fracH) / 2f;
                ftxt.AddAt(HoleCode, fFrac, bInk.Col(), x + (fracW - szFracT.Width) / 2f, fy);
                crispLines.Add(new[] { x, fy + szFracT.Height + 2, x + fracW });
                ftxt.AddAt(ShaftCode, fFrac, bInk.Col(), x + (fracW - szFracB.Width) / 2f, fy + szFracT.Height + 2 + 1.8f + 2);
                x += fracW + gap;

                float dy = (contentH - devH) / 2f;
                float lineY = dy;
                // v1.5.9：偏差列一律右对齐（原左对齐导致 "+0.022" 与 "0" 右缘不齐，视觉发虚）
                Action<string, float> devLine = (txt, y) =>
                {
                    if (string.IsNullOrEmpty(txt)) return;
                    float tw = g.MeasureString(txt, fDev).Width;
                    ftxt.Add(txt, fDev, bInk.Col(), new RectangleF(x, y, devW, devLineH), StringAlignment.Far);
                };
                devLine(hu, lineY); lineY += devLineH;
                devLine(hl, lineY); lineY += devLineH + 2;
                crispLines.Add(new[] { x, lineY, x + devW }); lineY += 1.5f + 2;
                devLine(su, lineY); lineY += devLineH;
                devLine(sl, lineY);
                x += devW + gap;

                float cy = (contentH - clearH) / 2f;
                ftxt.AddAt(c1, fClear, bClear.Col(), x, cy);
                ftxt.AddAt(c2, fClear, bClear.Col(), x, cy + szC1.Height + 3);

                g.Restore(state);
                ftxt.Flush();   // v1.5.56：GDI 清晰化（公式区）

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
                    outer.Add(Caption, fCap, bCap.Col(), capRect);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = -1;
            for (int i = 0; i < _hit.Count; i++) { if (_hit[i].Contains(e.Location)) { idx = i; break; } }
            Cursor = (idx >= 0 || _copyHit.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
            if (idx == _hoverIdx) return;
            var old = _hoverRect;
            _hoverIdx = idx;
            _hoverRect = idx < 0 ? Rectangle.Empty : Rectangle.Round(_hit[idx]);
            if (old.Width > 0) Invalidate(Rectangle.Inflate(old, 3, 3));
            if (_hoverRect.Width > 0) Invalidate(Rectangle.Inflate(_hoverRect, 3, 3));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIdx < 0) return;
            var old = _hoverRect;
            _hoverIdx = -1; _hoverRect = Rectangle.Empty;
            Cursor = Cursors.Default;
            if (old.Width > 0) Invalidate(Rectangle.Inflate(old, 3, 3));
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
            BackColor = Theme.CardBg;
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
                    using (var p = new Pen(Theme.Ink3, 1.4f))
                        g.DrawPath(p, path);
                }
            }
            var f = Theme.F(10.9f);   // 共享字体，不 Dispose
            using (var b = new SolidBrush(Theme.Ink))
            {
                var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                t.AddAt(Text, f, b.Col(), 22, (Height - 20) / 2f);
                t.Flush();
            }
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
        // v1.5.52（用户）：公称尺寸改成和「质量计算」页一模一样的输入框——
        // 1px 发丝边 + 主题圆角 + 白底，常驻可输入；原来的数值下划线去掉，
        // 也不再保留「点进去才冒出输入框」那一层（那层正是点选跳位的来源）。
        private readonly PlainBox _edit;
        private readonly RoundFrame _shell;
        private string _beginText = "100";
        private bool _laying;

        private const int LeadW = 16 + 8;      // 铅笔 16 + 间距 8
        private const int GapLab = 12;         // 标签到框
        private const int UnitGap = 12;        // 框到 mm
        private const int BoxMinW = 96;        // 最小框宽（看起来就是个框）
        private const int BoxInset = 8;        // = RoundFrame.TextInset，文字左内边距
        private const int RowH = 30;

        private const TextFormatFlags NoPad =
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.Left | TextFormatFlags.NoPrefix;

        public event EventHandler Changed;

        /// <summary>内部输入框（一直可见，数据载体）。</summary>
        public PlainBox EditBox { get { return _edit; } }

        /// <summary>解析后的公称尺寸；非法/非正回退 100（与 ParseNominal 同口径）。</summary>
        public double Value { get { return ToleranceTab.ParseNominal(_edit, 100.0); } }

        public NominalField()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;

            _edit = new PlainBox
            {
                Font = Theme.F(12f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Left,
                BackColor = Theme.CardBg,
                ForeColor = Theme.Ink,
                Name = "NominalValueEdit"   // UIA AutomationId，供 CI 定位公称尺寸输入框
            };
            _edit.Text = "100";
            _edit.TextChanged += (s, e) => { LayoutNow(); Invalidate(); Changed?.Invoke(this, EventArgs.Empty); };
            _edit.GotFocus += (s, e) => _beginText = _edit.Text;
            _edit.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { Focus(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape)
                {
                    _edit.Text = _beginText;      // 还原（Changed 会重算一次，结果回到原值）
                    _edit.Select(0, 0);
                    Focus();
                    e.SuppressKeyPress = true;
                }
            };

            _shell = RoundInputs.WrapField(_edit, new Rectangle(0, 0, BoxMinW, RowH));
            // 点到框的内边距（那 8px 属于外壳，不属于输入控件）也要能进框打字
            _shell.MouseDown += (s, e) => { _edit.Focus(); };
            Controls.Add(_shell);
            LayoutNow();
        }

        /// <summary>框宽：跟着数字位数变长，但不小于 BoxMinW（与质量页输入框同一观感）。</summary>
        private int BoxWidth()
        {
            string val = string.IsNullOrEmpty(_edit.Text) ? "100" : _edit.Text;
            int ink;
            var f = Theme.F(12f, FontStyle.Bold);   // 共享字体，不 Dispose
                ink = TextRenderer.MeasureText(val, f, Size.Empty, NoPad).Width;
            return Math.Max(BoxMinW, ink + BoxInset + 1 + 12);
        }

        // v1.6.8（用户：960 窗口下「配合公差」还是被遮挡）：
        // 这两个宽度原来按当前运行时的字体实际测量。.NET Framework 4.8 与 .NET 8 对
        // "Microsoft YaHei UI" 的度量不一致（4.8 宽约 15%），于是 net48 版这一整段比 1.6.3 宽出
        // 三十多像素，右缘越过切换器文字起点、把「配」的左半边盖住。
        // 这里把这两处宽度写成固定值（略大于任何版本的实测值，不会裁字），两版尺寸就完全一致。
        private static int LabelWidth() { return 60; }   // 「公称尺寸」4 字 @10.5pt
        private static int MmWidth() { return 24; }      // "mm" @10pt

        public int MeasureWidth()
        {
            return LeadW + LabelWidth() + GapLab + BoxWidth() + UnitGap + MmWidth() + 8;
        }

        private void LayoutNow()
        {
            if (_laying) return;
            _laying = true;
            try
            {
                int x = LeadW + LabelWidth() + GapLab;
                int w = BoxWidth();
                int h = Height > 0 ? Math.Min(Height, RowH) : RowH;
                _shell.SetBounds(x, 0, w, h);
                int total = x + w + UnitGap + MmWidth() + 8;
                if (Width != total) Width = total;
                if (Height != RowH) Height = RowH;
            }
            finally { _laying = false; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutNow();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            int rowH = Height > 0 ? Height : RowH;

            // 铅笔图标（16×16，垂直居中）
            using (var icon = Glyph.Make(GlyphKind.Pencil, Theme.Ink3, 16, 1.7f))
                g.DrawImage(icon, 0, (rowH - 16) / 2f, 16, 16);

            // 标签
            var fLab = Theme.F(10.5f);   // 共享字体，不 Dispose
            {
                int lw = LabelWidth();
                TextRenderer.DrawText(g, "公称尺寸", fLab, new Rectangle(LeadW, 0, lw + 6, rowH), Theme.Ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            // 单位 mm（框右缘 + 固定缝）
            var fUnit = Theme.F(10f);   // 共享字体，不 Dispose
            {
                int mx = _shell.Right + UnitGap;
                TextRenderer.DrawText(g, "mm", fUnit,
                    new Rectangle(mx, 0, Math.Max(8, Width - mx), rowH), Theme.Ink2,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ===================== 圆角卡片 =====================
    internal class RoundPanel : Panel
    {
        // -1 = 跟随全局 Theme.CornerRadius（设置页直角/圆角实时生效）；>=0 = 显式半径
        public int Radius = -1;
        public Color FillColor = Theme.CardBg;
        public Color BorderColor = Theme.Line;

        public int EffectiveRadius => Radius < 0 ? Theme.CornerRadius : Radius;

        public RoundPanel()
        {
            // v1.5.2：不再用 Region 硬裁剪——Region 边缘是 1-bit 像素掩码、无抗锯齿，是 Win11 下 R 角锯齿根源。
            // 改为 OnPaint 抗锯齿自绘；子控件由使用方通过 Padding 内缩到圆角弧以内，避免溢出。
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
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
