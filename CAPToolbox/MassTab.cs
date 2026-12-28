using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>质量计算（定稿效果图 05）：左表单（6 形状/材料/密度/数量/单价/识别/尺寸单位），右等轴测线框 + 超大 kg/元 数字。</summary>
    public class MassTab : UserControl
    {
        private ComboBox cbShape, cbMat, cbDenUnit, cbPriceUnit;
        private PlainBox txtDensity, txtQty, txtPrice, txtSpec;
        private System.Windows.Forms.Timer _specTimer;   // 识别框防抖：边打边识别
        private Button btnCustomMat;
        private TipBar _tip;
        private readonly List<PlainBox> _dimBoxes = new List<PlainBox>();
        private readonly List<ComboBox> _dimUnits = new List<ComboBox>();
        // v1.6.4：左栏自适应（用户：缩放时左边没有变化）
        private readonly List<RoundFrame> _dimFrames = new List<RoundFrame>();
        private readonly List<RoundFrame> _dimUnitFrames = new List<RoundFrame>();
        private readonly List<Control> _rows = new List<Control>();
        // v1.6.4（用户：960×600 下质量页纵向放不下、高 H 跑出窗口）：
        // 记下每行「图标 / 标签 / 控件宿主」，矮窗口按卡片实高自动压缩行距，保证 9 行全在栏内。
        private readonly List<Control[]> _rowParts = new List<Control[]>();
        private readonly List<PictureBox> _dimIcos = new List<PictureBox>();
        private readonly List<Label> _dimLabs = new List<Label>();
        private int _rowStep = 48;
        private const int DimPool = 3;       // 尺寸行常驻池：最多 3 行，切形状只换文字/显隐，不销毁重建
        // v1.6.5：Dock 布局不认 Margin，卡片之间/卡片与提示条之间的间距必须用显式占位条撑出来
        private const int GapCol = 10;       // 左卡与右卡的水平间距
        private const int GapRow = 10;       // 卡片下沿与底部提示条上沿的垂直间距
        private const int FormTop = 68;      // 标题块 18 + 50，第一行 y
        private readonly Dictionary<Control, int[]> _geo = new Dictionary<Control, int[]>();
        private Panel _leftHost;
        private Panel _wrap;
        private RoundPanel _leftCard;

        /// <summary>记下这一行里各控件在 301 宽基准下的左缘/宽度，供按栏宽等比重排。</summary>
        private void TrackRow(Control host)
        {
            if (host == null) return;
            foreach (Control c in host.Controls)
                if (!_geo.ContainsKey(c)) _geo[c] = new[] { c.Left, c.Width };
            if (!_rows.Contains(host)) _rows.Add(host);
        }

        /// <summary>
        /// v1.6.4（用户：只有形状下拉框异常——选中任意一项会闪现，未下拉时滚轮滑动也闪现）：
        /// 形状一改就要重排整页，而 WinForms 里每次给控件赋 Left/Top/Width/Height 都会真的发一次
        /// SetWindowPos，父面板随即把「控件让出来的那块」刷成白底再等子控件重画——几十次位移叠起来
        /// 就是肉眼可见的闪现。这些位置本来每次算出来都一模一样，所以只在真的变了才赋值，绝大多数重排变成空操作。
        /// </summary>
        private static int _posWrites;   // 取证用：真正发生了位移/改尺寸的控件次数（切形状时应当为 0）
        private static readonly List<string> _posLog = new List<string>();
        private static void LogMove(Control c, string prop, int v)
        {
            if (_posLog.Count < 24) _posLog.Add((string.IsNullOrEmpty(c.Name) ? c.GetType().Name : c.Name) + "." + prop + "=" + v);
        }
        private static void SL(Control c, int v) { if (c != null && c.Left != v) { c.Left = v; _posWrites++; LogMove(c, "L", v); } }
        private static void ST(Control c, int v) { if (c != null && c.Top != v) { c.Top = v; _posWrites++; LogMove(c, "T", v); } }
        private static void SW(Control c, int v) { if (c != null && c.Width != v) { c.Width = v; _posWrites++; LogMove(c, "W", v); } }
        private static void SH(Control c, int v) { if (c != null && c.Height != v) { c.Height = v; _posWrites++; LogMove(c, "H", v); } }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool LockWindowUpdate(IntPtr hWndLock);

        /// <summary>
        /// 冻结本页（含所有子控件）的重绘，做完事再一次性上屏。
        /// 只关父窗口重绘挡不住子控件——LockWindowUpdate 才是连子窗口一起压住的那个。
        /// </summary>
        private void Frozen(Action body)
        {
            bool locked = false;
            if (IsHandleCreated) { try { locked = LockWindowUpdate(Handle); } catch { } }
            try { body(); }
            finally
            {
                if (locked) { try { LockWindowUpdate(IntPtr.Zero); } catch { } }
                Invalidate(true);
                Update();
            }
        }

        /// <summary>左栏宽度 = 窗口宽 45%（夹在 472~620），行内控件按 301 基准等比拉伸。</summary>
        private void LayoutForm()
        {
            _layoutCalls++;
            if (_leftHost == null) return;
            int w = Math.Min(620, Math.Max(472, (int)Math.Round(ClientSize.Width * 0.45f)));
            if (_leftHost.Width != w) _leftHost.Width = w;
            int hostW = Math.Max(240, w - 171);          // 472 → 301（149 左侧图标/标签列 + 22 右留白）
            double k = hostW / 301.0;
            foreach (var host in _rows)
            {
                if (host == null || host == dimHost) continue;
                SW(host, hostW);
                foreach (Control c in host.Controls)
                {
                    int[] b; if (!_geo.TryGetValue(c, out b)) continue;
                    if (c is RoundButton) { SW(c, b[1]); SL(c, Math.Max(0, hostW - b[1] - 0)); }
                    else { SL(c, (int)Math.Round(b[0] * k)); SW(c, Math.Max(20, (int)Math.Round(b[1] * k))); }
                }
            }
            LayoutRowsV();
            LayoutDimRows(w);
            if (_placeBand != null) _placeBand();  // 左卡底部的 V 带：贴内侧、左右各让 1px 给边线
            if (_placeVol != null) _placeVol();   // 尺寸行宽度定下来后再对一次 V 框右缘
            // v1.6.4（用户：有明显跳动覆盖）：万一还是被滚走了，把左卡强制拉回顶端——内容本来就按整卡高度排，不该有滚动偏移。
            if (_leftCard != null && (_leftCard.AutoScrollPosition.X != 0 || _leftCard.AutoScrollPosition.Y != 0))
                _leftCard.AutoScrollPosition = new Point(0, 0);
        }

        /// <summary>
        /// 行距：按「左卡实高 − 底部 V 带」反算出刚好收口的行距（34~78）。
        /// v1.6.4（用户：鼠标滑动选择时下面的材质密度那些会跳闪）：上一版把余量用 dimHost.Top += rest 累加，
        /// 每次重排（下拉展开/鼠标事件都会触发）都再加一遍，行位就一点点往下爬 → 跳闪。
        /// 现在所有位置每次都从 FormTop 重新算，重排多少次结果都一样。
        /// </summary>
        private void LayoutRowsV()
        {
            if (_leftCard == null || _rowParts.Count == 0) return;
            int cardH = _leftCard.Height > 60 ? _leftCard.Height : 0;
            if (_leftHost != null && _leftHost.Height > 60)
                cardH = cardH > 0 ? Math.Min(cardH, _leftHost.Height) : _leftHost.Height;
            cardH -= 2;
            int rowH = _dimFrames.Count > 0 && _dimFrames[0].Height > 0 ? _dimFrames[0].Height : 36;
            // 矮窗口把 V 带收薄（46→42→36），让 9 行仍能压在本带上方而不是骑到带上
            // v1.6.5：卡片与提示条之间加了 10px 间距后，960×600 下卡片矮了 10px，
            // 原来 42 的带会把尺寸行（行距已压到下限 34）顶住 → 最矮一档再收 6px 到 36。
            int bandPlain = cardH < 540 ? 36 : (cardH < 620 ? 42 : 46);
            if (_volBand != null && _volBand.Height != bandPlain) _volBand.Height = bandPlain;
            int bandH = _volBand != null ? _volBand.Height + 8 : 0;
            // 尺寸行墨色底边落在这条线上：带顶再往上让 12（容器自身还有 2 的下沿留白 + 想留 6 的白）
            int target = cardH - bandH - 12;
            // v1.6.4（用户：形状下拉滑动选择时下面材质/密度那些会跳闪）：
            // 行距原来按「当前形状有几个尺寸行」均摊，切形状时 6 个固定行会整体被推下去再拉回来（实测 135→152→135）。
            // 现在一律按固定预算（最多 3 个尺寸行）算行距，形状只影响尺寸块里有几行，6 个固定行和尺寸块顶一律不动。
            int budget = Math.Max(_rowParts.Count > 0 ? 1 : 0, DimPool);
            int denom = _rowParts.Count + budget - 1;
            int fixedH = FormTop + 12 + 3 + rowH;
            int step = denom > 0 ? (target - fixedH) / denom : 48;
            step = Math.Max(34, Math.Min(78, step));
            _rowStep = step;
            PlaceRows(step);
            if (dimHost != null)
            {
                // v1.6.4（用户：不再用「余量往下塞」的二次修正——那个余量是按当前形状的尺寸行数算的，
                // 切形状时会把尺寸块整体顶下去（960×600 实测顶下去整整一个行距 34）。行距已经按固定预算排好，直接摆。
                ST(dimHost, FormTop + _rowParts.Count * step + 12);
            }
        }

        /// <summary>把行按给定行距摆一遍（左栏 6 行 + 尺寸行容器）。</summary>
        private void PlaceRows(int step)
        {
            for (int i = 0; i < _rowParts.Count; i++)
            {
                var t = _rowParts[i];
                int top = FormTop + i * step;
                ST(t[0], top + (step >= 46 ? 6 : 5));
                ST(t[1], top + 3);
                ST(t[2], top);
            }
            ST(dimHost, FormTop + _rowParts.Count * step + 12);
            LayoutDimRowsV();
        }

        /// <summary>左栏最后一个输入框的底边（左卡坐标系）。</summary>
        private int LastRowBottom()
        {
            if (dimHost == null || _dimFrames.Count == 0) return 0;
            var f = _dimFrames[_dimFrames.Count - 1];
            return dimHost.Top + f.Top + f.Height;
        }


        private void LayoutDimRows(int w)
        {
            if (dimHost == null || _dimFrames.Count == 0) return;
            int dw = Math.Max(240, w - 48);              // 472 → 424
            double k = dw / 424.0;
            SW(dimHost, dw);
            int tbW = Math.Max(60, (int)Math.Round(193 * k));
            int cbW = Math.Max(50, (int)Math.Round(104 * k));
            int cbX = 123 + tbW + 4;
            for (int i = 0; i < _dimFrames.Count; i++)
            {
                var f1 = _dimFrames[i];
                SL(f1, 123); SW(f1, tbW);
                if (i < _dimUnitFrames.Count) { var f2 = _dimUnitFrames[i]; SL(f2, cbX); SW(f2, cbW); }
            }
            LayoutDimRowsV();
        }

        private void LayoutDimRowsV()
        {
            if (dimHost == null || _dimFrames.Count == 0) return;
            int step = _rowStep > 0 ? _rowStep : 48;
            for (int i = 0; i < _dimFrames.Count; i++)
            {
                int top = i * step;
                if (i < _dimIcos.Count) ST(_dimIcos[i], top + (step >= 46 ? 6 : 5));
                if (i < _dimLabs.Count) ST(_dimLabs[i], top + 3);
                ST(_dimFrames[i], top + 3);
                if (i < _dimUnitFrames.Count) ST(_dimUnitFrames[i], top + 3);
            }
            // v1.6.4：容器高度原来写 dims*step+6，比最后一行实际占用多出整整一个 step 的空白，
            // 行距撑开后这块空白会把 dimBot 顶出左卡（CI 实测 688 > 卡高 669）。改成按最后一行实底收口，
            // 下沿只留 2（原来是 6，会把容器底顶过 V 带顶）。
            int rowH = _dimFrames[0].Height > 0 ? _dimFrames[0].Height : 36;
            // v1.6.4（用户：只有形状下拉框异常——选中任意一项会闪现）：
            // 容器高度原来按「当前形状有几行」收口，切形状时这个白面板就一会儿高一会儿矮，
            // 它下面那一整条白底跟着刷两遍——正是左卡下半截那块「跳动覆盖」。
            // 现在高度恒按满池（DimPool 行）算，与形状无关，切形状时一次都不改。
            SH(dimHost, Math.Max(rowH + 2, (DimPool - 1) * step + 3 + rowH + 2));
        }
        private Panel dimHost;
        private MassShapeBox diagram;
        private Label lblVol;
        private Label lblVolTag, lblVolUnit;   // v1.6.3：「体 积 V」标签 + 单位（数字青绿，单位灰，与右卡 kg/元 同一套）
        private BigNumberBox kgBox, amtBox;
        private RoundPanel _rightCard;       // 右侧结果卡（底内边距与左卡同为 14）
        private NumFrame _kgFrame, _amtFrame, _volFrame;
        private NumFrame volFrame, volUnitFrame;   // V 行：数值框 / 单位框（与尺寸行同一套网格）
        private PictureBox volIco;                 // V 行左侧立方体图标
        private Panel _volBand;              // 左卡底部的「V = …」带（底边与右卡 kg/元 框同线）
        private Action _placeVol;            // 摆 V 框（右缘跟尺寸行容器同一条线）
        private Action _placeBand;           // 摆 V 带（左右各让 1px，不盖左卡边线）

        private int _shape;
        private bool _sync;
        private int _layoutCalls;   // 取证用：LayoutForm 被调用的次数（下拉时若暴涨说明在反复重排）

        private static readonly string[] ShapeNames = { "长方体", "圆柱体", "圆柱管", "球体", "圆锥体", "圆环" };
        // 每种形状的尺寸键 / 标签 / 默认值
        private static readonly string[][] Keys =
        {
            new[] { "L", "W", "H" },
            new[] { "L", "D" },
            new[] { "L", "D", "d" },
            new[] { "D" },
            new[] { "L", "D" },
            new[] { "D", "d" }
        };
        private static readonly string[][] KeyNames =
        {
            new[] { "长 L", "宽 W", "高 H" },
            new[] { "长度 L", "直径 D" },
            new[] { "长度 L", "外径 D", "内径 d" },
            new[] { "直径 D" },
            new[] { "高度 L", "底径 D" },
            new[] { "外径 D", "内径 d" }
        };
        private static readonly string[][] Defaults =
        {
            new[] { "168", "100", "60" },
            new[] { "100", "50" },
            new[] { "100", "50", "40" },
            new[] { "50" },
            new[] { "80", "50" },
            new[] { "80", "40" }
        };
        private static readonly double[] UnitMm = { 1, 10, 1000, 25.4 }; // mm cm m inch
        private static readonly string[] UnitNames = { "mm", "cm", "m", "inch" };
        private static Color FicoColor => Theme.Sub;
        private Bitmap _pencilGray, _pencilWhite;
        private int _customIdx = -1;           // 自定义材质在材质下拉里的下标（-1 = 还没有）
        private string _customName = "";
        private double _customDen = 7.85;
        private bool _customOn;                // 当前选中的是否自定义材质


        public MassTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            _pencilGray = Glyph.Make(GlyphKind.Pencil, FicoColor, 16, 1.7f);
            _pencilWhite = Glyph.Make(GlyphKind.Pencil, Color.White, 16, 1.7f);
            BuildUi();
            RebuildDimRows();
            Recalc();
        }

        private void BuildUi()
        {
            // ============ 左：表单卡片（固定 472，可滚动） ============
            // v1.6.3（用户：进度条改成和其他的一样，不要系统自带的）：
            // 卡片套一层宿主，卡片在宿主里 Dock=Fill 并保留 AutoScroll，
            // 宿主上再压一条和螺纹/螺栓/设置页同一套的 ScrollThinBar（6px 细条，滚动/悬停淡入），
            // 系统那条灰底方块 + 上下箭头的滚动条由 ScrollThinBar 在 HandleCreated/Resize 时隐藏。
            // v1.6.4（用户：缩放时左边没有变化）：左栏宽度不再写死 472，
            // 按窗口宽度自适应（472~620，45%），行内输入框/单位框随栏宽等比拉伸。
            var leftHost = _leftHost = new Panel { Dock = DockStyle.Left, Width = 472, BackColor = Theme.PageBg, Margin = new Padding(0, 0, 7, 0) };
            var left = _leftCard = new RoundPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true,
                BackColor = Theme.CardBg, FillColor = Theme.CardBg, BorderColor = Theme.CardLine, Radius = -1,
                // v1.6.4：底内边距 14，与右卡一致（底部「V = …」框与右侧 kg/元 框同一底边）
                Padding = new Padding(0, 0, 0, 14)
            };
            var leftBar = new ScrollThinBar { Target = left, BackColor = Theme.CardBg };
            // v1.6.4（用户：质量页有明显跳动覆盖）：AutoScroll 容器里子控件一拿到焦点，WinForms 会把内容自动滚到
            // 「露出该控件」的位置，整栏所有子控件跟着位移——表现出来就是一块白底跳来跳去、盖住别的东西。
            // 这一页的内容本来就是按整卡高度排的，不需要任何滚动偏移：只要被滚走就立刻拉回顶端。
            left.Scroll += (s, e) =>
            {
                if (left.AutoScrollPosition.X != 0 || left.AutoScrollPosition.Y != 0)
                    left.AutoScrollPosition = new Point(0, 0);
            };
            leftHost.Controls.Add(left);
            leftHost.Controls.Add(leftBar);
            int y = 18;

            var tico = new PictureBox { Left = 26, Top = y, Width = 34, Height = 34, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(GlyphKind.Cube, Theme.Ink, 34, 1.6f) };
            var title = new Label { Text = "物体质量计算", Left = 71, Top = y + 4, AutoSize = true, Font = Theme.F(17.25f, FontStyle.Bold), ForeColor = Theme.Ink };
            left.Controls.Add(tico); left.Controls.Add(title); y += 50;

            // 形状（WrapCombo 统一 1px 深灰边框；不用 Dock=Fill 直接放宿主——FlatStyle.Flat 的 Combo 会丢编辑区边框）
            y = AddRow(left, y, "形 状：", GlyphKind.Cube, out var shapeHost);
            cbShape = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(11f), FlatStyle = FlatStyle.Flat };
            cbShape.Items.AddRange(ShapeNames);
            cbShape.SelectedIndex = 0;
            // v1.6.4（用户：只有形状下拉框异常——选中任意一项会闪现、未下拉滚轮滑动也闪现）：
            // 切形状要改尺寸行文字 + 重排整页 + 重画右图，中间任何一帧被单独刷上屏就是肉眼看到的「闪现」。
            // 整段冻结重绘，算完一次性上屏。
            cbShape.SelectedIndexChanged += (s, e) =>
            {
                if (cbShape.SelectedIndex < 0) return;
                Frozen(() => { _shape = cbShape.SelectedIndex; diagram.Shape = _shape; RebuildDimRows(); Recalc(); });
            };
            shapeHost.Controls.Add(RoundInputs.WrapField(cbShape, new Rectangle(0, 3, 301, 30)));

            // 材质 + 铅笔
            y = AddRow(left, y, "材 质：", GlyphKind.Cube, out var matHost);
            cbMat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(10.5f), FlatStyle = FlatStyle.Flat };
            // v1.5.31（用户：下拉框去掉所有的密度，太长了导致显示不全）：只留「组 ｜ 名称」，
            // 密度仍由选中后自动填进密度框，信息不丢
            foreach (var m in MaterialData.All) cbMat.Items.Add(m.Group + " ｜ " + m.Name);
            // 显式选中碳素钢（不依赖列表排序），此时事件尚未挂载，避免在密度框创建前触发
            int carbon = -1;
            for (int i = 0; i < MaterialData.All.Count; i++)
                if (MaterialData.All[i].Name.Contains("碳素钢")) { carbon = i; break; }
            cbMat.SelectedIndex = carbon >= 0 ? carbon : 0;
            cbMat.SelectedIndexChanged += (s, e) =>
            {
                if (_sync || cbMat.SelectedIndex < 0) return;
                if (cbMat.SelectedIndex == _customIdx) { RefreshCustomBtn(); return; }
                if (cbMat.SelectedIndex >= MaterialData.All.Count) { RefreshCustomBtn(); return; }
                var m = MaterialData.All[cbMat.SelectedIndex];
                _sync = true; txtDensity.Text = FmtD(m.Density); _sync = false;
                RefreshCustomBtn();
                Recalc();
            };
            btnCustomMat = new RoundButton
            {
                Left = 267, Top = 3, Width = 34, Height = 30, FlatStyle = FlatStyle.Flat,
                BackColor = Theme.CardBg, Cursor = Cursors.Hand,
                Image = _pencilGray,
                ImageAlign = ContentAlignment.MiddleCenter, Text = ""
            };
            btnCustomMat.FlatAppearance.BorderColor = Theme.CardLineStrong;
            btnCustomMat.FlatAppearance.BorderSize = 1;
            btnCustomMat.FlatAppearance.MouseOverBackColor = Theme.TealLight;
            // v1.5.29（用户：这个按钮没有启用功能、选中后没跟随主题色填充）：
            // 改为真正可用的「自定义材质」入口——弹窗填名称 + 密度，写入材质下拉并立即参与计算；
            // 当前选中的是自定义材质时，按钮变主题色实底 + 白色铅笔。
            btnCustomMat.Click += (s, e) => EditCustomMaterial();
            matHost.Controls.Add(RoundInputs.WrapField(cbMat, new Rectangle(0, 3, 262, 30))); matHost.Controls.Add(btnCustomMat);

            // 密度 + 单位
            y = AddRow(left, y, "密 度：", GlyphKind.Grid, out var denHost);
            txtDensity = new PlainBox { Left = 0, Top = 3, Width = 193, Height = 30, Text = "7.85", Font = Theme.F(11f), BorderStyle = BorderStyle.FixedSingle };
            cbDenUnit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(10.5f), FlatStyle = FlatStyle.Flat };
            cbDenUnit.Items.AddRange(new object[] { "g/cm³", "kg/m³" });
            cbDenUnit.SelectedIndex = 0;
            cbDenUnit.SelectedIndexChanged += (s, e) => Recalc();
            txtDensity.TextChanged += (s, e) => Recalc();
            denHost.Controls.Add(RoundInputs.WrapField(txtDensity, new Rectangle(0, 3, 193, 30)));
            denHost.Controls.Add(RoundInputs.WrapField(cbDenUnit, new Rectangle(197, 3, 104, 30)));

            // 数量（输入框与密度/单价同宽 193，单位“件”对齐到单位列 x197/宽104，所有“输入框+单位”行右缘统一）
            y = AddRow(left, y, "数 量：", GlyphKind.Database, out var qtyHost);
            txtQty = new PlainBox { Left = 0, Top = 3, Width = 193, Height = 30, Text = "1", Font = Theme.F(11f), BorderStyle = BorderStyle.FixedSingle };
            var qtyUnit = new Label { Left = 197, Top = 3, Width = 104, Height = 30, Text = "件", TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(11f), ForeColor = Theme.Ink };
            txtQty.TextChanged += (s, e) => Recalc();
            qtyHost.Controls.Add(RoundInputs.WrapField(txtQty, new Rectangle(0, 3, 193, 30))); qtyHost.Controls.Add(qtyUnit);

            // 单价 + 单位
            y = AddRow(left, y, "单 价：", GlyphKind.Tag, out var priceHost);
            txtPrice = new PlainBox { Left = 0, Top = 3, Width = 193, Height = 30, Text = "8.50", Font = Theme.F(11f), BorderStyle = BorderStyle.FixedSingle };
            cbPriceUnit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(10.5f), FlatStyle = FlatStyle.Flat };
            // 单价只按重量计（元/kg、元/克）：原来带「元/件」时金额只随件数变，
            // 改密度/尺寸金额纹丝不动，看着就是"写死了"。全部按重量计价后左边任何一项改，右边三项都动。
            cbPriceUnit.Items.AddRange(new object[] { "元/kg", "元/克" });
            cbPriceUnit.SelectedIndex = 0;
            cbPriceUnit.SelectedIndexChanged += (s, e) => Recalc();
            txtPrice.TextChanged += (s, e) => Recalc();
            priceHost.Controls.Add(RoundInputs.WrapField(txtPrice, new Rectangle(0, 3, 193, 30)));
            priceHost.Controls.Add(RoundInputs.WrapField(cbPriceUnit, new Rectangle(197, 3, 104, 30)));

            // 识别（效果图无按钮，输入框占满，回车识别）
            y += 2;
            y = AddRow(left, y, "识 别：", GlyphKind.Search, out var specHost);
            txtSpec = new PlainBox { Name = "SpecBox", Left = 0, Top = 3, Width = 301, Height = 30, Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            PlainBox.SetCue(txtSpec, "输入尺寸自动识别，如：200*135*20");
            txtSpec.Name = "SpecBox";   // UIA AutomationId，供 CI 自动验证边打边识别
            txtSpec.KeyDown += (s, e) => { if (e.KeyCode == System.Windows.Forms.Keys.Enter) ParseSpec(true); };
            // v1.5.12：边打边识别（220ms 防抖），不再必须回车；回车仍立即触发并带提示
            _specTimer = new System.Windows.Forms.Timer { Interval = 220 };
            _specTimer.Tick += (s, e) => { _specTimer.Stop(); ParseSpec(false); };
            txtSpec.TextChanged += (s, e) => { if (_specTimer != null) { _specTimer.Stop(); _specTimer.Start(); } };
            specHost.Controls.Add(RoundInputs.WrapField(txtSpec, new Rectangle(0, 3, 301, 30)));

            // 动态尺寸行
            y += 10;
            dimHost = new Panel { Name = "dimHost", Left = 26, Top = y, Width = 424, Height = 200 };
            left.Controls.Add(dimHost);

            // v1.6.4：把「输入框列」那些行登记下来（都是 301 宽的 host），并挂上窗口缩放重排
            foreach (Control c in left.Controls)
                if (c is Panel && c != dimHost && c.Width == 301) TrackRow(c);
            LayoutForm();
            Resize += (s9, e9) => LayoutForm();

            // v1.5.3：左右改为两张独立白卡片（RoundPanel），卡片间距由 Margin 提供，不再需要竖分隔线

            // ============ 右：结果卡片 ============
            var right = new RoundPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.CardBg, FillColor = Theme.CardBg, BorderColor = Theme.CardLine, Radius = -1,
                // 底内缩 22（10→18→22）：结果卡两行口径小字压在卡片底边、紧贴下方提示条，用户箭头指的就是这里；
                // 960×600 下实测小字末行与提示条只剩 7px 白，再抬 4px 到 11px。
                // v1.6.4：底内边距与左卡统一 14 —— 两卡同高，kg/元 框底边与左卡里的「V = …」框底边自动同线
                Padding = new Padding(20, 12, 20, 14),
                Margin = new Padding(7, 0, 0, 0)
            };

            // 底部结果行：v1.6.4（用户：加三个边界线框起）两列各套一个发丝边框，
            // 中间不再要竖线 —— 两个框本身就是分界。
            var resultRow = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = 92, ColumnCount = 2, RowCount = 1,
                BackColor = Theme.CardBg, Padding = new Padding(0, 2, 0, 0)
            };
            resultRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            resultRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            resultRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            kgBox = new BigNumberBox { Unit = "kg", Dock = DockStyle.Fill };
            amtBox = new BigNumberBox { Unit = "元", Dock = DockStyle.Fill };
            var kgFrame = new NumFrame { Dock = DockStyle.Fill, Padding = new Padding(8, 6, 8, 6), Margin = new Padding(0, 0, 7, 0) };
            var amtFrame = new NumFrame { Dock = DockStyle.Fill, Padding = new Padding(8, 6, 8, 6), Margin = new Padding(7, 0, 0, 0) };
            kgFrame.Controls.Add(kgBox);
            amtFrame.Controls.Add(amtBox);
            resultRow.Controls.Add(kgFrame, 0, 0);
            resultRow.Controls.Add(amtFrame, 1, 0);
            _kgFrame = kgFrame; _amtFrame = amtFrame;

            // 右下外链图标（复制全部）
            var extLink = new RoundButton
            {
                FlatStyle = FlatStyle.Flat, Size = new Size(30, 30),
                BackColor = Theme.CardBg, Cursor = Cursors.Hand,
                Image = Glyph.Make(GlyphKind.External, Theme.Sub, 20, 1.7f),
                ImageAlign = ContentAlignment.MiddleCenter, Text = ""
            };
            extLink.FlatAppearance.BorderSize = 0;
            extLink.Click += (s, e) => CopyAll();

            var rightTitle = new Label
            {
                Dock = DockStyle.Top, Height = 38, Text = "质量计算",
                TextAlign = ContentAlignment.MiddleRight,
                Font = Theme.F(16.5f, FontStyle.Bold), ForeColor = Theme.Ink
            };

            var diagramHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBg };
            diagram = new MassShapeBox { Dock = DockStyle.Fill, Shape = 0, BackColor = Theme.CardBg };
            // v1.6.5（用户：改成和上面的高 H 一样，体积 V 文字单独分开，格子和上排对齐）：
            // 原来 V 是一条横跨整条的满宽描边卡，和上下那些「图标｜标签｜输入框｜单位」的行不是一个语言。
            // 现在完全照尺寸行拆成四段：立方体图标｜「体积 V」标签（框外左侧，和「高 H」同字号同位置）
            // ｜白框装数值（宽 193、左缘与长/宽/高输入框同一列）｜单位框（宽 104、与 mm 同一列）。
            lblVolTag = new Label
            {
                AutoSize = false, Text = "体积 V", Font = Theme.F(12f),
                ForeColor = Theme.Ink, BackColor = Theme.CardBg,
                TextAlign = ContentAlignment.MiddleLeft
            };
            lblVol = new Label
            {
                AutoSize = false, Text = "1008",
                Font = new Font("Segoe UI", 12.75f, FontStyle.Regular, GraphicsUnit.Point),
                ForeColor = Theme.Teal, BackColor = Theme.CardBg,
                TextAlign = ContentAlignment.MiddleLeft
            };
            lblVolUnit = new Label
            {
                AutoSize = false, Text = "cm³", Font = Theme.F(10.5f),
                ForeColor = Theme.Sub, BackColor = Theme.CardBg,
                TextAlign = ContentAlignment.MiddleLeft
            };
            volIco = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.StretchImage,
                Image = Glyph.Make(GlyphKind.Cube, FicoColor, 23, 1.6f),
                BackColor = Theme.CardBg
            };
            // 两个框沿用尺寸行同一套 NumFrame（1px 发丝边 + 跟随主题的圆角）
            var volBand = new Panel { Height = 46, BackColor = Theme.CardBg };
            volFrame = new NumFrame { BackColor = Theme.CardBg };
            volUnitFrame = new NumFrame { BackColor = Theme.CardBg };
            _volFrame = volFrame;
            volFrame.Controls.Add(lblVol);
            volUnitFrame.Controls.Add(lblVolUnit);
            // v1.6.5（用户：去掉不要）：V 读数旁边的复制小图标去掉——全站结果区一律「单击或右键直接复制」。
            extLink.Visible = false;
            Action copyVol = () => CopyVol();
            foreach (var c in new Control[] { volFrame, volUnitFrame, volIco, lblVolTag, lblVol, lblVolUnit })
            {
                c.Cursor = Cursors.Hand;
                c.Click += (s, e) => copyVol();
                var cc = c;
                cc.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) copyVol(); };
            }
            Action placeVol = () =>
            {
                if (_leftCard == null || dimHost == null) return;
                // 与尺寸行同一个坐标系（dimHost 和这四个控件都直接挂在 left 上）：
                // 图标 0 / 标签 34 / 数值框 123 宽 193 / 单位框 320 宽 104 —— 与 _dimPool 里那套完全同值，
                // 于是 V 行的两格与上排输入框、mm 框左右缘严丝合缝。
                int bx = dimHost.Left;
                // 垂直方向跟着尺寸行的行距走：V 行顶 = 最后一行顶 + 一个 step，于是它和上面三行一样"等距"。
                // 矮窗口下行距会压到 35，这时 step-30 只有 5，收口到最小 2，免得 V 框底顶出左卡。
                int step = _rowStep > 0 ? _rowStep : 48;
                int rowH = _dimFrames.Count > 0 && _dimFrames[0].Height > 0 ? _dimFrames[0].Height : 30;
                int top = dimHost.Top + (DimPool - 1) * step + 3 + rowH + Math.Max(0, step - rowH);
                if (top <= 0) return;
                // 夹紧：矮窗口（960×600）下行距压到 34 时这一行会顶出左卡底边，整体上移贴到卡内底（距底 4px）。
                int maxTop = (left != null ? left.ClientSize.Height : _leftCard.ClientSize.Height) - 8 - 30;
                if (maxTop > 0 && top > maxTop) top = maxTop;
                // 两格宽度必须取尺寸行实框（LayoutDimRows 会按窗口宽把 193/104 按比例缩放，写死就错列）
                int tbW = _dimFrames.Count > 0 && _dimFrames[0].Width > 0 ? _dimFrames[0].Width : 193;
                int tbX = _dimFrames.Count > 0 ? _dimFrames[0].Left : 123;
                int unX = _dimUnitFrames.Count > 0 ? _dimUnitFrames[0].Left : 320;
                int unW = _dimUnitFrames.Count > 0 && _dimUnitFrames[0].Width > 0 ? _dimUnitFrames[0].Width : 104;
                // 图标必须是正方形：StretchImage 下给 23×30 会把立方体拉长成变形（用户：图标缩放不合理 变形了）
                volIco.SetBounds(bx, top + 3, 23, 23);
                lblVolTag.SetBounds(bx + 34, top, 78, 30);
                volFrame.SetBounds(bx + tbX, top, tbW, 30);
                volUnitFrame.SetBounds(bx + unX, top, unW, 30);
                // 文字块必须比框内缩一圈：Label 的底色是实色，顶到框边会把 1px 发丝边的上下边整段盖掉
                //（CI 1366 档实测只剩左右两条竖线，看着像残缺的引号）。
                lblVol.SetBounds(12, 3, Math.Max(40, tbW - 26), 24);
                lblVolUnit.SetBounds(14, 3, Math.Max(20, unW - 28), 24);
            };
            // 带的位置自己算：贴左卡内侧、左右各留 1px 给边线（不参与 Dock，免得铺满盖掉边线）
            Action placeBand = () =>
            {
                if (_leftCard == null) return;
                int h = volBand.Height;
                int bottom = Math.Max(h, _leftCard.ClientSize.Height - 14);
                volBand.Bounds = new Rectangle(1, bottom - h, Math.Max(0, _leftCard.ClientSize.Width - 2), h);
            };
            volBand.Layout += (s, e) => { placeBand(); placeVol(); };
            lblVol.TextChanged += (s, e) => placeVol();
            _volBand = volBand;
            _placeVol = placeVol;
            _placeBand = placeBand;
            // v1.6.5：V 行四个控件直接挂在 left 上（绝对定位），坐标由 placeVol 按尺寸行网格算；
            // volBand 保留但不再显示——它仍然参与布局预算（bandPlain 决定左卡底部预留多高）。
            volBand.Visible = false;
            volBand.BackColor = Theme.CardBg;
            left.Controls.Add(volBand);
            left.Controls.Add(volIco);
            left.Controls.Add(lblVolTag);
            left.Controls.Add(volFrame);
            left.Controls.Add(volUnitFrame);
            placeVol();

            diagramHost.Controls.Add(diagram);   // 右卡：只剩示意图 + 底部结果行

            right.Controls.Add(diagramHost);
            right.Controls.Add(resultRow);
            right.Controls.Add(rightTitle);
            _rightCard = right;

            // 底部提示条（Arous 独立圆角灰条）
            _tip = new TipBar
            {
                CardStyle = true, Height = 40,
                Text = "温馨提示：材料密度表资料参照于公开密度表，可自行定义材料密度；体积按几何公式计算，重量 = 体积 × 密度，金额 = 总重量 × 单价，计算结果仅供参考。"
            };
            // v1.6.5（用户：错位 / 分界线重合了 / 中间没有明显边界）：WinForms 的 Dock 布局**不认 Margin**，
            // 原来靠 leftHost.Margin=(0,0,7,0)、_tip.Margin=(0,14,0,0) 留的间距全被忽略——
            // 结果左卡右边线和右卡左边线并排贴在相邻两列（看起来像一条 2px 粗线：错位），
            // 卡片底边又和提示条贴死（分界线重合）。改用一个不参与正文的占位控件显式撑出间距。
            _tip.Margin = new Padding(0);

            // 统一灰底留白容器：左表单卡 + 右结果卡 + 底部提示条（外边距由 wrap.Padding 统一提供）
            var wrap = _wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };
            // 卡片之间 / 卡片与提示条之间的间距用显式占位条（Dock 会忽略 Margin）
            var colGap = new Panel { Dock = DockStyle.Left, Width = GapCol, BackColor = Theme.PageBg };
            var rowGap = new Panel { Dock = DockStyle.Bottom, Height = GapRow, BackColor = Theme.PageBg };
            // 提示条仍靠 Dock 停在 wrap 底部（wrap 是页面 Dock.Fill，页面多给的高度由行距压缩吸收）
            // Dock 顺序（后加的先进布局）：tip 占底 → rowGap 占提示条上方 → leftHost 占左 → colGap 占左卡右侧 → right 填中
            wrap.Controls.Add(right);
            wrap.Controls.Add(colGap);
            wrap.Controls.Add(leftHost);
            wrap.Controls.Add(rowGap);
            wrap.Controls.Add(_tip);

            // 细滚动条贴卡片右内缘（尾巴留 2px，别压到卡片那圈发丝边），并在每次布局后重新贴边
            Action placeBar = () =>
            {
                // 右缘内缩 2px（不盖卡片那圈发丝边），上下各留 6px（圆角模式下不糊住四个圆角）
                leftBar.Bounds = new Rectangle(
                    Math.Max(0, leftHost.ClientSize.Width - leftBar.Width - 2),
                    6, leftBar.Width, Math.Max(0, leftHost.ClientSize.Height - 12));
                leftBar.BringToFront();
            };
            leftHost.Layout += (s5, e5) => placeBar();
            leftHost.Resize += (s5, e5) => placeBar();
            placeBar();
            Controls.Add(wrap);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, string lp);
        private const int EM_SETCUEBANNER = 0x1501;
        private static void SetCue(Control tb, string cue) => PlainBox.SetCue(tb, cue);

        // 左表单行：图标(26) + 标签(60,宽78) + 控件宿主(149,宽301)；返回下一 y
        /// <summary>
        /// CI 用：复现「在形状下拉里滑动选择」这条路径，逐步记录行位/滚动位置/重排次数。
        /// 只要某一步的 r0/r1/r2 或 dimTop 变了、或 vsb 冒出来，就是用户看到的「跳闪」。
        /// </summary>
        public string DebugDropProbe()
        {
            var sb = new System.Text.StringBuilder();
            Func<string> snap = () =>
            {
                int r0 = _rowParts.Count > 0 ? _rowParts[0][0].Top : -1;
                int r1 = _rowParts.Count > 1 ? _rowParts[1][0].Top : -1;
                int r2 = _rowParts.Count > 2 ? _rowParts[2][0].Top : -1;
                return string.Format("dimTop={0} r0={1} r1={2} r2={3} band={4} vsb={5} sc={6} lay={7} asp={8} pw={9} px={10}",
                    dimHost != null ? dimHost.Top : -1, r0, r1, r2,
                    _volBand != null ? _volBand.Top : -1,
                    _leftCard != null && _leftCard.VerticalScroll.Visible ? 1 : 0,
                    _leftCard != null ? _leftCard.VerticalScroll.Value : -9,
                    _layoutCalls,
                    _leftCard != null ? _leftCard.AutoScrollPosition.Y : -9,
                    _posWrites,
                    PixelFingerprint());
            };
            try
            {
                sb.AppendLine("FLK base   " + snap());
                sb.Append(ScreenProbe());
                CardDropDown.Toggle(cbShape, cbShape.Parent != null ? cbShape.Parent.Width : cbShape.Width);
                Application.DoEvents();
                PumpLocal(140);
                sb.AppendLine("FLK open   " + snap());
                var d = CardDropDown.OpenForTest;
                if (d != null)
                {
                    for (int i = 0; i < ShapeNames.Length; i++)
                    {
                        d.HoverForTest(i);
                        PumpLocal(60);
                        sb.AppendLine("FLK hover" + i + " " + snap());
                    }
                    d.Close();
                }
                PumpLocal(120);
                sb.AppendLine("FLK closed " + snap());
                for (int i = 0; i < ShapeNames.Length; i++)
                {
                    _posLog.Clear();
                    cbShape.SelectedIndex = i;
                    Application.DoEvents();
                    PumpLocal(60);
                    sb.AppendLine("FLK pick" + i + "  " + snap() + " mv=" + string.Join(",", _posLog.ToArray()));
                }
                cbShape.SelectedIndex = 0;
                Application.DoEvents();
                PumpLocal(120);
                sb.AppendLine("FLK reset  " + snap() + " mv=" + string.Join(",", _posLog.ToArray()));
            }
            catch (Exception ex) { sb.AppendLine("FLK err " + ex.Message); }
            return sb.ToString();
        }

        private static void PumpLocal(int ms)
        {
            var end = Environment.TickCount + ms;
            while (Environment.TickCount < end) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
        }

        /// <summary>CI 用：把「形状下面那几行」这块区域渲染一遍取指纹——指纹变了就说明底下真的在变。</summary>
        private string PixelFingerprint()
        {
            try
            {
                int y0 = _rowParts.Count > 1 ? Math.Max(0, _rowParts[1][0].Top - 4) : 0;
                int y1 = _rowParts.Count > 3 ? Math.Min(Height, _rowParts[3][0].Top + 40) : Height;
                int x0 = 0, x1 = Math.Min(Width, _leftHost != null ? _leftHost.Right : Width);
                using (var full = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                {
                    DrawToBitmap(full, new Rectangle(0, 0, full.Width, full.Height));
                    unchecked
                    {
                        uint hsh = 2166136261;
                        for (int y = y0; y < y1; y += 3)
                            for (int x = x0; x < x1; x += 3)
                            {
                                var c = full.GetPixel(x, y);
                                hsh = (hsh ^ (uint)(c.R | (c.G << 8) | (c.B << 16))) * 16777619u;
                            }
                        return hsh.ToString("x8");
                    }
                }
            }
            catch (Exception ex) { return "err:" + ex.Message; }
        }

        /// <summary>
        /// CI 用：真抓屏幕（不是 DrawToBitmap——那会强制整页重绘，把「残留白块」洗掉），
        /// 在下拉打开/滑动的每一帧里看左卡右上角 / 弹出卡片区域有没有闪出别的东西。
        /// </summary>
        private string ScreenProbe()
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                var f = FindForm();
                if (f == null) return "FLS noform" + Environment.NewLine;
                var org = f.PointToScreen(Point.Empty);
                Func<Rectangle, string> grab = r =>
                {
                    try
                    {
                        using (var bmp = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height)))
                        {
                            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                            unchecked
                            {
                                uint hsh = 2166136261;
                                int white = 0, ink = 0;
                                for (int y = 0; y < bmp.Height; y += 2)
                                    for (int x = 0; x < bmp.Width; x += 2)
                                    {
                                        var c = bmp.GetPixel(x, y);
                                        hsh = (hsh ^ (uint)(c.R | (c.G << 8) | (c.B << 16))) * 16777619u;
                                        if (c.R > 235 && c.G > 235 && c.B > 235) white++;
                                        else if (c.R < 210 || c.G < 210 || c.B < 210) ink++;
                                    }
                                return hsh.ToString("x8") + "/w" + white + "/i" + ink;
                            }
                        }
                    }
                    catch (Exception ex) { return "err:" + ex.Message; }
                };
                // 左卡右上角（用户画框的位置）与弹出卡片可能停留的位置
                var tr = new Rectangle(org.X + 560, org.Y + 70, 90, 90);
                var pop = new Rectangle(org.X + 20, org.Y + 180, 430, 210);
                sb.AppendLine("FLS f0 tr=" + grab(tr) + " pop=" + grab(pop));
                CardDropDown.Toggle(cbShape, cbShape.Parent != null ? cbShape.Parent.Width : cbShape.Width);
                for (int i = 1; i <= 6; i++)
                {
                    Application.DoEvents(); PumpLocal(45);
                    sb.AppendLine("FLS f" + i + " tr=" + grab(tr) + " pop=" + grab(pop));
                }
                var d = CardDropDown.OpenForTest;
                if (d != null) { for (int i = 0; i < ShapeNames.Length; i++) { d.HoverForTest(i); Application.DoEvents(); PumpLocal(40); } d.Close(); }
                for (int i = 7; i <= 10; i++)
                {
                    Application.DoEvents(); PumpLocal(45);
                    sb.AppendLine("FLS f" + i + " tr=" + grab(tr) + " pop=" + grab(pop));
                }
            }
            catch (Exception ex) { sb.AppendLine("FLS err " + ex.Message); }
            return sb.ToString();
        }

        /// <summary>CI 用：矮窗口下行距/尺寸行是否全部落在左卡内（dimBot 必须 ≤ cardH）。</summary>
        public string DumpMassFit()
        {
            int over = 0;
            try
            {
                var f = FindForm();
                if (f != null && IsHandleCreated && f.IsHandleCreated)
                    over = Math.Max(0, PointToScreen(new Point(0, Height)).Y - f.PointToScreen(new Point(0, f.ClientSize.Height)).Y);
            }
            catch { over = 0; }
            string hostInfo = "";
            try
            {
                var f2 = FindForm();
                if (f2 != null && IsHandleCreated && f2.IsHandleCreated)
                {
                    int pageTop = PointToScreen(Point.Empty).Y - f2.PointToScreen(Point.Empty).Y;
                    hostInfo = string.Format(" pageTop={0} pageH={1} formCH={2}", pageTop, Height, f2.ClientSize.Height);
                }
            }
            catch { }
            // v1.6.4：三框底边 / 左栏末行底边（两者应同线）+ 框宽（kg 框与元框应等宽）
            string frameInfo = "";
            try
            {
                if (_rightCard != null && _kgFrame != null && _amtFrame != null && _volFrame != null)
                {
                    // 三处读数分别住在左右两张卡里，统一换算到本页坐标系再比底边
                    Func<Control, Rectangle> rc = c => new Rectangle(PointToClient(c.PointToScreen(Point.Empty)), c.Size);
                    var kf = rc(_kgFrame); var af = rc(_amtFrame); var vf = rc(_volFrame);
                    // v1.6.5：V 行改成和尺寸行同构的四段（图标｜标签｜数值框｜单位框），
                    // 断言对象也从「V 卡 vs dimHost 容器」换成「V 数值框 vs 尺寸行输入框壳、V 单位框 vs mm 框」。
                    int dimFL = -1, dimFW = -1, unitL = -1, unitUW = -1, dRowBot = -1;
                    if (_dimFrames.Count > 0 && _dimUnitFrames.Count > 0)
                    {
                        var f1 = rc(_dimFrames[_dimFrames.Count - 1]); var f2 = rc(_dimUnitFrames[_dimUnitFrames.Count - 1]);
                        dimFL = f1.Left; dimFW = f1.Width; unitL = f2.Left; unitUW = f2.Width; dRowBot = f1.Bottom;
                    }
                    int cardBot = _volFrame != null && _volFrame.Parent != null ? rc(_volFrame.Parent).Bottom : -1;
                    int vUnitB = volUnitFrame != null ? rc(volUnitFrame).Bottom : -1;
                    int vUnitL = volUnitFrame != null ? rc(volUnitFrame).Left : -1;
                    int vUnitW = volUnitFrame != null ? rc(volUnitFrame).Width : -1;
                    frameInfo = string.Format(" kgB={0} amtB={1} volB={2} VU={3} kgW={4} amtW={5} volL={6} volW={7} dimFL={8} dimFW={9} unitL={10} unitUW={11} vUnL={12} vUnW={13} rowBot={14} cardBot={15}",
                        kf.Bottom, af.Bottom, vf.Bottom, vUnitB, kf.Width, af.Width,
                        vf.Left, vf.Width, dimFL, dimFW, unitL, unitUW, vUnitL, vUnitW, dRowBot, cardBot);
                }
            }
            catch { }
            return string.Format("MASSL step={0} cardH={1} dimTop={2} dimBot={3} rows={4} tipW={5} tipH={6} over={7} vsb={8}",
                _rowStep, _leftCard != null ? _leftCard.Height : -1,
                dimHost != null ? dimHost.Top : -1, dimHost != null ? dimHost.Top + dimHost.Height : -1,
                _rowParts.Count, _tip != null ? _tip.Width : -1, _tip != null ? _tip.Height : -1, over,
                _leftCard != null && _leftCard.VerticalScroll.Visible ? 1 : 0) + hostInfo + frameInfo;
        }

        private int AddRow(Control parent, int y, string label, GlyphKind icon, out Panel host)
        {
            var ico = new PictureBox
            {
                Left = 26, Top = y + 6, Width = 23, Height = 23,
                SizeMode = PictureBoxSizeMode.StretchImage,
                Image = Glyph.Make(icon, FicoColor, 23, 1.6f)
            };
            var l = new Label
            {
                Left = 60, Top = y + 3, Width = 78, Height = 30, Text = label,
                Font = Theme.F(12f), ForeColor = Theme.Ink, TextAlign = ContentAlignment.MiddleLeft
            };
            host = new Panel { Left = 149, Top = y, Width = 301, Height = 36 };
            parent.Controls.Add(ico); parent.Controls.Add(l); parent.Controls.Add(host);
            host.Name = "row" + _rowParts.Count; ico.Name = "ico" + _rowParts.Count;
            _rowParts.Add(new Control[] { ico, l, host });
            return y + 48;
        }

        // ---------------- 动态尺寸行 ----------------
        private void RebuildDimRows()
        {
            // v1.6.4（用户：形状下拉滑动选择时下面材质/密度那些会跳闪）：
            // 原来每次切形状都 dimHost.Controls.Clear() 重建全部尺寸行——6 个固定行被顺带重排、控件销毁重建本身也闪一下。
            // 现在尺寸行做成常驻 3 行池：切形状只改标签/默认值/显隐，控件一个都不动。
            EnsureDimPool();
            _dimBoxes.Clear(); _dimUnits.Clear(); _dimFrames.Clear(); _dimUnitFrames.Clear();
            _dimIcos.Clear(); _dimLabs.Clear();
            string[] names = KeyNames[_shape];
            string[] defs = Defaults[_shape];
            _sync = true;
            try
            {
                for (int i = 0; i < DimPool; i++)
                {
                    var r = _dimPool[i];
                    bool on = i < names.Length;
                    // 显隐只在真变了才动：Visible 赋值会让父容器重刷（白底一闪）
                    if (r.Ico.Visible != on) { r.Ico.Visible = on; r.Lab.Visible = on; r.Frame.Visible = on; r.UnitFrame.Visible = on; }
                    if (!on) continue;
                    if (r.Lab.Text != names[i]) r.Lab.Text = names[i];
                    if (r.Tb.Text != defs[i]) r.Tb.Text = defs[i];
                    if (r.Unit.SelectedIndex != 0) r.Unit.SelectedIndex = 0;
                    _dimIcos.Add(r.Ico); _dimLabs.Add(r.Lab);
                    _dimFrames.Add(r.Frame); _dimUnitFrames.Add(r.UnitFrame);
                    _dimBoxes.Add(r.Tb); _dimUnits.Add(r.Unit);
                }
            }
            finally { _sync = false; }
            // 容器高度一律交给 LayoutForm → LayoutDimRowsV 按「最后一行实底」收口；
            // 这里原来先按 3 行预算写一次、再被改成实际值，等于每次切形状都把 dimHost 拖着改两次高度
            // ——下面那片白底跟着刷两次，就是「闪现」（CI 实测每次切形状搬控件 12 次）。
            LayoutForm();
        }

        private class DimRow
        {
            public PictureBox Ico; public Label Lab; public PlainBox Tb; public ComboBox Unit;
            public RoundFrame Frame, UnitFrame;
        }
        private readonly List<DimRow> _dimPool = new List<DimRow>();

        private void EnsureDimPool()
        {
            if (_dimPool.Count == DimPool) return;
            dimHost.Controls.Clear();
            _dimPool.Clear();
            for (int i = 0; i < DimPool; i++)
            {
                int top = i * 48;
                var ico = new PictureBox
                {
                    Left = 0, Top = top + 6, Width = 23, Height = 23,
                    SizeMode = PictureBoxSizeMode.StretchImage,
                    Image = Glyph.Make(GlyphKind.Pencil, FicoColor, 23, 1.6f)
                };
                // dimHost 位于 left 卡片 x26：ico 0→绝对26、lab 34→60、tb 123→149，与 AddRow 固定行同列。
                // 输入框宽 193（右缘绝对 342），单位下拉 320→绝对346、宽104→右缘450，与密度/单价行完全同网格。
                var lab = new Label { Left = 34, Top = top + 3, Width = 78, Height = 30, Font = Theme.F(12f), ForeColor = Theme.Ink, TextAlign = ContentAlignment.MiddleLeft };
                var tb = new PlainBox { Left = 123, Top = top + 3, Width = 193, Height = 30, Font = Theme.F(11f), BorderStyle = BorderStyle.FixedSingle };
                var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(10.5f), FlatStyle = FlatStyle.Flat };
                cb.Items.AddRange(UnitNames);
                cb.SelectedIndex = 0;
                tb.TextChanged += (s, e) => { if (!_sync) Recalc(); };
                cb.SelectedIndexChanged += (s, e) => { if (!_sync) Recalc(); };
                dimHost.Controls.Add(ico); dimHost.Controls.Add(lab);
                var f1 = RoundInputs.WrapField(tb, new Rectangle(123, top + 3, 193, 30));
                var f2 = RoundInputs.WrapField(cb, new Rectangle(320, top + 3, 104, 30));
                dimHost.Controls.Add(f1); dimHost.Controls.Add(f2);
                _dimPool.Add(new DimRow { Ico = ico, Lab = lab, Tb = tb, Unit = cb, Frame = f1, UnitFrame = f2 });
            }
        }

        // ---------------- 尺寸串识别 ----------------
        private void ParseSpec(bool showMsg)
        {
            if (_sync) return;
            string s = txtSpec.Text.Trim();
            if (string.IsNullOrEmpty(s)) return;
            var vals = new Dictionary<string, double>();
            var tagged = Regex.Matches(s, @"([LWHDd])\s*[:：=]?\s*(\d+(?:\.\d+)?)");
            foreach (Match m in tagged)
            {
                string raw = m.Groups[1].Value;
                string k = raw == "d" ? "d" : raw.ToUpperInvariant();
                vals[k] = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            }
            string[] keys = Keys[_shape];
            bool allTagged = keys.All(k => vals.ContainsKey(k));
            if (allTagged)
            {
                for (int i = 0; i < keys.Length; i++) _dimBoxes[i].Text = FmtNum(vals[keys[i]]);
            }
            else
            {
                var nums = Regex.Matches(s, @"\d+(?:\.\d+)?");
                if (nums.Count >= keys.Length)
                {
                    for (int i = 0; i < keys.Length; i++)
                        _dimBoxes[i].Text = FmtNum(double.Parse(nums[i].Value, CultureInfo.InvariantCulture));
                }
                else if (nums.Count > 0)
                {
                    for (int i = 0; i < Math.Min(keys.Length, nums.Count); i++)
                        _dimBoxes[i].Text = FmtNum(double.Parse(nums[i].Value, CultureInfo.InvariantCulture));
                    if (showMsg) Theme.CopyText("已按数字顺序填入前 " + Math.Min(keys.Length, nums.Count) + " 个尺寸；建议用 L/W/H 或 D/d 标签精确识别。", this);
                    return;
                }
                else
                {
                    if (showMsg) Theme.CopyText("未识别到尺寸数字，示例：168*100*60 或 L168 W100 H60 或 D50*L100", this);
                    return;
                }
            }
            Recalc();
        }

        private static string FmtNum(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string FmtD(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        private double DimMm(int i)
        {
            if (i >= _dimBoxes.Count) return 0;
            if (!double.TryParse(_dimBoxes[i].Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double v)) return 0;
            int ui = _dimUnits[i].SelectedIndex;
            if (ui < 0) ui = 0;
            return v * UnitMm[ui];
        }

        // ---------------- 计算引擎（6 形状 + 单位） ----------------
        /// <summary>CI 取证：切到「元/克」并把单价设 99，验证 7 位数金额按宽度缩字号、不被裁尾。</summary>
        public string DebugPriceGram()
        {
            if (cbPriceUnit == null) return "mass.notab";
            cbPriceUnit.SelectedIndex = 1;
            if (txtPrice != null) txtPrice.Text = "99";
            Application.DoEvents();
            if (amtBox != null) { amtBox.Invalidate(); Application.DoEvents(); }
            return "gram " + ReadOut() + " amtW=" + (amtBox == null ? 0 : amtBox.Width);
        }

        /// <summary>取证后复位到出厂状态（元/kg、8.50）。</summary>
        public void DebugResetPriceUnit()
        {
            if (cbPriceUnit == null) return;
            cbPriceUnit.SelectedIndex = 0;
            if (txtPrice != null) txtPrice.Text = "8.50";
            Application.DoEvents();
        }

        /// <summary>CI 取证用：切到指定形状（0 长方体 / 3 球体 …），并排一次版。</summary>
        public void DebugShowShape(int idx)
        {
            if (cbShape == null || idx < 0 || idx >= cbShape.Items.Count) return;
            cbShape.SelectedIndex = idx;
            Application.DoEvents();
            PumpLocal(80);
        }

        /// <summary>v1.6.3：CI 性能探针——改一次密度（联动重算 + 重排）平均耗时。</summary>
        internal string MeasureRecalc(int times)
        {
            if (txtDensity == null) return "recalc no-field";
            string old = txtDensity.Text;
            long sum = 0;
            int n = Math.Max(1, times);
            for (int i = 0; i < n; i++)
            {
                var t = System.Diagnostics.Stopwatch.StartNew();
                txtDensity.Text = (7.85 + (i % 3) * 0.01).ToString("0.00", CultureInfo.InvariantCulture);
                Application.DoEvents();
                t.Stop();
                sum += t.ElapsedMilliseconds;
            }
            txtDensity.Text = old;
            return "recalc avg=" + (sum / n) + "ms (times=" + n + ")";
        }

        /// <summary>CI 自检用：读当前三项输出。</summary>
        private string ReadOut()
        {
            return "V=[" + (lblVol == null ? "" : lblVol.Text + (lblVolUnit == null ? "" : " " + lblVolUnit.Text)) + "] kg=[" + (kgBox == null ? "" : kgBox.Value) +
                   "] amt=[" + (amtBox == null ? "" : amtBox.Value) + "]";
        }

        /// <summary>
        /// CI 自检（用户：数值无联动变化，写死了）：只改动真实控件（文本框文本 / 下拉选中项），
        /// 不直接调 Recalc —— 走的就是用户敲键盘、拉下拉的那条事件链。
        /// 每一步都要求读数发生变化，任一步不变就 changed=NG，CI 直接让构建失败。
        /// </summary>
        public string LinkSelfTest()
        {
            if (lblVol == null || kgBox == null || amtBox == null) return "link.notab";
            // mass=true 的步骤属于「几何/重量」输入：必须同时让重量与金额都变，只动一个都算 NG。
            var steps = new List<(string key, Action act, bool mass)>
            {
                ("density",   () => txtDensity.Text = "3.85", true),
                ("qty",       () => txtQty.Text = "3", true),
                ("price",     () => txtPrice.Text = "99", false),
                ("priceUnit", () => cbPriceUnit.SelectedIndex = 1, false),
                ("dimLen",    () => { if (_dimBoxes.Count > 0) _dimBoxes[0].Text = "200"; }, true),
                ("dimW",      () => { if (_dimBoxes.Count > 1) _dimBoxes[1].Text = "120"; }, true),
                ("dimH",      () => { if (_dimBoxes.Count > 2) _dimBoxes[2].Text = "100"; }, true),
                ("denUnit",   () => cbDenUnit.SelectedIndex = 1, true),
                ("shape",     () => cbShape.SelectedIndex = 1, true),
            };
            var sb = new System.Text.StringBuilder();
            string prev = ReadOut();
            sb.AppendLine("link.base " + prev);
            int ok = 0, ng = 0;
            foreach (var st in steps)
            {
                string prevKg = kgBox.Value, prevAmt = amtBox.Value;
                bool massOk;
                try { st.act(); Application.DoEvents(); }
                catch (Exception ex)
                {
                    sb.AppendLine("link." + st.key + " EX " + ex.Message);
                    ng++; prev = ReadOut(); continue;
                }
                string now = ReadOut();
                massOk = !st.mass || (kgBox.Value != prevKg && amtBox.Value != prevAmt);
                bool changed = (now != prev) && massOk;
                if (changed) ok++; else ng++;
                sb.AppendLine("link." + st.key + " changed=" + (changed ? "OK" : "NG") +
                              (st.mass ? " kg+amt=" + (massOk ? "OK" : "NG") : "") + " " + now);
                prev = now;
            }
            sb.AppendLine("link.result ok=" + ok + " ng=" + ng + " " + (ng == 0 ? "OK" : "NG"));
            return sb.ToString().TrimEnd();
        }

        private void Recalc()
        {
            if (lblVol == null || _dimBoxes.Count == 0) return;
            double volMm3 = 0;
            switch (_shape)
            {
                case 0: // 长方体
                    volMm3 = DimMm(0) * DimMm(1) * DimMm(2);
                    break;
                case 1: // 圆柱
                {
                    double L = DimMm(0), D = DimMm(1);
                    volMm3 = Math.PI * (D / 2.0) * (D / 2.0) * L;
                    break;
                }
                case 2: // 圆柱管
                {
                    double L = DimMm(0), D = DimMm(1), d = DimMm(2);
                    double area = Math.PI * ((D / 2.0) * (D / 2.0) - (d / 2.0) * (d / 2.0));
                    if (area < 0) area = 0;
                    volMm3 = area * L;
                    break;
                }
                case 3: // 球
                {
                    double D = DimMm(0);
                    volMm3 = 4.0 / 3.0 * Math.PI * Math.Pow(D / 2.0, 3);
                    break;
                }
                case 4: // 圆锥
                {
                    double L = DimMm(0), D = DimMm(1);
                    volMm3 = 1.0 / 3.0 * Math.PI * (D / 2.0) * (D / 2.0) * L;
                    break;
                }
                case 5: // 圆环体 torus：外径 D、内径 d
                {
                    double D = DimMm(0), d = DimMm(1);
                    double r = (D - d) / 4.0;
                    double R = (D + d) / 4.0;
                    if (r < 0) r = 0;
                    volMm3 = 2.0 * Math.PI * Math.PI * R * r * r;
                    break;
                }
            }
            double volCm3 = volMm3 / 1000.0;

            double den = double.TryParse(txtDensity.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double dd) ? dd : 0;
            if (cbDenUnit.SelectedIndex == 1) den /= 1000.0; // kg/m³ → g/cm³
            decimal qty = decimal.TryParse(txtQty.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal q) ? q : 1m;
            decimal price = decimal.TryParse(txtPrice.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal p) ? p : 0m;

            decimal massG = (decimal)volCm3 * (decimal)den;
            decimal massKg = massG / 1000m;
            decimal totalKg = massKg * qty;
            // 金额恒等于「总重 × 单价」：改尺寸 → 体积变 → 重量变 → 金额变；改密度、改数量同理。
            // 不再有"只随件数变"的分支，右侧三个读数都与左侧输入联动。
            decimal pricePerKg = cbPriceUnit.SelectedIndex == 1 ? price * 1000m : price;
            decimal amount = Math.Round(totalKg * pricePerKg, 2, MidpointRounding.AwayFromZero);

            lblVol.Text = volCm3.ToString("0.##", CultureInfo.InvariantCulture);   // 数值走青绿大字号，单位另放
            kgBox.Value = totalKg.ToString("F2", CultureInfo.InvariantCulture);
            amtBox.Value = amount.ToString("F2", CultureInfo.InvariantCulture);
            // v1.6.4（用户：灰色小字去掉不要）：数字下面那行「V × 密度 / 重量 × 单价」的口径小字整行删除，
            // 读数只留大数字 + 单位（联动关系靠数值本身变化体现）。
            kgBox.Sub = "";
            amtBox.Sub = "";
        }

        /// <summary>自定义材质：弹窗输入名称 + 密度，写入下拉并参与计算（v1.5.29）。</summary>
        private void EditCustomMaterial()
        {
            string name = _customOn ? _customName : "";
            double den = _customOn ? _customDen : 7.85;
            using (var dlg = new CustomMaterialDialog(name, den))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                AddOrUpdateCustom(dlg.MatName, dlg.Density);
            }
        }

        private void AddOrUpdateCustom(string name, double density)
        {
            _customName = string.IsNullOrWhiteSpace(name) ? "自定义材质" : name.Trim();
            _customDen = density > 0 ? density : 1;
            string text = "自定义 ｜ " + _customName + "（" + FmtD(_customDen) + "）";
            _sync = true;
            if (_customIdx < 0 || _customIdx >= cbMat.Items.Count)
            {
                cbMat.Items.Add(text);
                _customIdx = cbMat.Items.Count - 1;
            }
            else
            {
                cbMat.Items[_customIdx] = text;
            }
            cbMat.SelectedIndex = _customIdx;
            txtDensity.Text = FmtD(_customDen);
            _sync = false;
            RefreshCustomBtn();
            Recalc();
            Theme.CopyText("已应用自定义材质：" + _customName + "（" + FmtD(_customDen) + " g/cm³）", this);
        }

        /// <summary>铅笔按钮随「是否选中自定义材质」切换：选中=主题色实底白笔，未选中=白底灰笔。</summary>
        private void RefreshCustomBtn()
        {
            if (btnCustomMat == null) return;
            _customOn = _customIdx >= 0 && cbMat.SelectedIndex == _customIdx;
            btnCustomMat.BackColor = _customOn ? Theme.Teal : Theme.CardBg;
            btnCustomMat.FlatAppearance.BorderColor = _customOn ? Theme.TealDark : Theme.CardLineStrong;
            btnCustomMat.FlatAppearance.MouseOverBackColor = _customOn ? Theme.TealDark : Theme.TealLight;
            btnCustomMat.Image = _customOn ? _pencilWhite : _pencilGray;
            btnCustomMat.Invalidate();
        }

        // ===== v1.6.8 CI：复制入口实测用 =====
        /// <summary>v1.6.8 CI：程序内触发 lblVol 的 OnClick，区分「事件没绑」与「鼠标没点到」。</summary>
        internal bool VolClickSelfTest()
        {
            if (lblVol == null) return false;
            try
            {
                var mi = typeof(System.Windows.Forms.Control).GetMethod("OnClick",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (mi == null) return false;
                mi.Invoke(lblVol, new object[] { EventArgs.Empty });
                string t = "";
                try { t = Clipboard.ContainsText() ? Clipboard.GetText() : ""; } catch { }
                return !string.IsNullOrEmpty(t) && t != "__PROBE_EMPTY__";
            }
            catch { return false; }
        }

        // ===== v1.6.8：体积 V 行的「单击即复制」兜底 =====
        // 真机实测（--copy-probe）发现：鼠标点在 V 行读数上，点击事件收不到（消息被上层容器吃掉），
        // 程序内 OnClick 能复制、真实鼠标不能 —— 用户点了就是没反应。
        // 这里给出与公差页 / 计算器同一套做法：主窗体消息过滤器在左键抬起时按屏幕矩形判定，
        // 命中 V 行就直接复制，不再依赖哪个控件先拿到这条消息。
        private void CopyVol()
        {
            if (lblVol == null) return;
            Theme.CopyText(lblVol.Text + " " + (lblVolUnit == null ? "" : lblVolUnit.Text), this);
        }

        /// <summary>V 行（图标 / 标签 / 数值框 / 单位框）的屏幕命中判定。</summary>
        internal bool HitVolArea(Point screenPt)
        {
            var items = new Control[] { volFrame, volUnitFrame, volIco, lblVolTag, lblVol, lblVolUnit };
            foreach (var c in items)
            {
                if (c == null || !c.Visible) continue;
                if (c.RectangleToScreen(c.ClientRectangle).Contains(screenPt)) return true;
            }
            return false;
        }

        /// <summary>命中 V 行就复制并返回 true（主窗体消息过滤器调用）。</summary>
        internal bool HandleLeftClickAt(Point screenPt)
        {
            if (HitVolArea(screenPt)) { CopyVol(); return true; }
            if (kgBox != null && kgBox.Visible && kgBox.RectangleToScreen(kgBox.ClientRectangle).Contains(screenPt))
            {
                Theme.CopyText(kgBox.Value, this);
                return true;
            }
            if (amtBox != null && amtBox.Visible && amtBox.RectangleToScreen(amtBox.ClientRectangle).Contains(screenPt))
            {
                Theme.CopyText(amtBox.Value, this);
                return true;
            }
            return false;
        }

        internal string VolDiagForProbe
        {
            get
            {
                if (lblVol == null) return "lblVol=null";
                var r = lblVol.RectangleToScreen(lblVol.ClientRectangle);
                var f = volFrame != null ? volFrame.RectangleToScreen(volFrame.ClientRectangle) : Rectangle.Empty;
                var chain = new List<string>();
                System.Windows.Forms.Control c = lblVol;
                while (c != null)
                {
                    chain.Add(c.GetType().Name + "[" + c.Left + "," + c.Top + " " + c.Width + "x" + c.Height + "]");
                    c = c.Parent;
                    if (chain.Count > 6) break;
                }
                return "lblVol screen=" + r.X + "," + r.Y + " " + r.Width + "x" + r.Height
                     + " visible=" + lblVol.Visible + " enabled=" + lblVol.Enabled
                     + " | volFrame screen=" + f.X + "," + f.Y + " " + f.Width + "x" + f.Height
                     + " | 层级=" + string.Join(" < ", chain.ToArray());
            }
        }
        internal string VolTextForTest
        {
            get { return lblVol == null ? "" : (lblVol.Text + " " + (lblVolUnit == null ? "" : lblVolUnit.Text)).Trim(); }
        }
        internal string KgTextForTest
        {
            get { return kgBox == null ? "" : kgBox.Value; }
        }
        internal Rectangle VolScreenRect()
        {
            return lblVol == null || !lblVol.Visible ? Rectangle.Empty : lblVol.RectangleToScreen(lblVol.ClientRectangle);
        }
        internal Rectangle KgScreenRect()
        {
            return kgBox == null || !kgBox.Visible ? Rectangle.Empty : kgBox.RectangleToScreen(kgBox.ClientRectangle);
        }

        private void CopyAll()
        {
            string s = string.Format(CultureInfo.InvariantCulture,
                "【质量计算】{0}\r\n尺寸：{1}\r\n体积：{2}\r\n材质：{3}（密度 {4} {5}）\r\n数量：{6} 件；单价：{7} {8}\r\n总质量：{9} kg；总金额：{10} 元",
                ShapeNames[_shape],
                string.Join("，", Keys[_shape].Select((k, i) => k + "=" + _dimBoxes[i].Text.Trim() + _dimUnits[i].SelectedItem)),
                "V = " + lblVol.Text + " " + lblVolUnit.Text,
                cbMat.SelectedItem, txtDensity.Text, cbDenUnit.SelectedItem, txtQty.Text, txtPrice.Text, cbPriceUnit.SelectedItem,
                kgBox.Value, amtBox.Value);
            Theme.CopyText(s, this);
        }
    }

    /// <summary>超大数字组：青绿数字（底部 3px 下划线）+ 右侧单位，横向 baseline 居中；点击复制数值。</summary>
    /// <summary>自定义材质弹窗：名称 + 密度（g/cm³），与主界面同一套留白与按钮语言。</summary>
    internal class CustomMaterialDialog : Form
    {
        private readonly PlainBox _tbName, _tbDen;
        public string MatName { get { return (_tbName.Text ?? "").Trim(); } }
        public double Density
        {
            get
            {
                double d;
                if (!double.TryParse((_tbDen.Text ?? "").Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out d)
                    && !double.TryParse((_tbDen.Text ?? "").Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.CurrentCulture, out d))
                    d = 0;
                return d;
            }
        }

        public CustomMaterialDialog(string name, double density)
        {
            Text = "自定义材质";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            ClientSize = new Size(380, 196);
            BackColor = Theme.CardBg;
            Font = Theme.F(10f);

            var title = new Label
            {
                Text = "自定义材质", Left = 20, Top = 16, AutoSize = true,
                Font = Theme.F(13f, FontStyle.Bold), ForeColor = Theme.Ink
            };
            var tip = new Label
            {
                Text = "填名称与密度，确定后写入材质下拉并立即参与计算。", Left = 20, Top = 46, AutoSize = true,
                Font = Theme.F(9f), ForeColor = Theme.Sub
            };

            var l1 = new Label { Text = "名 称", Left = 20, Top = 84, Width = 56, Height = 30, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Sub };
            _tbName = new PlainBox { Text = name ?? "", Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            var f1 = RoundInputs.WrapField(_tbName, new Rectangle(80, 84, 274, 30));

            var l2 = new Label { Text = "密 度", Left = 20, Top = 122, Width = 56, Height = 30, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Sub };
            _tbDen = new PlainBox
            {
                Text = density > 0 ? density.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) : "7.85",
                Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle
            };
            var f2 = RoundInputs.WrapField(_tbDen, new Rectangle(80, 122, 214, 30));
            var unit = new Label { Text = "g/cm³", Left = 300, Top = 122, Width = 60, Height = 30, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Ink };

            var ok = new RoundButton { Text = "确 定", Width = 78, Height = 30, Left = 168, Top = 158 };
            Theme.StyleButton(ok, true);
            ok.Text = "确 定";   // StyleButton 不改文字
            var cancel = new RoundButton { Text = "取 消", Width = 78, Height = 30, Left = 256, Top = 158 };
            Theme.StyleButton(cancel, false);
            cancel.Text = "取 消";
            ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            AcceptButton = ok;
            CancelButton = cancel;

            Controls.Add(title); Controls.Add(tip);
            Controls.Add(l1); Controls.Add(f1);
            Controls.Add(l2); Controls.Add(f2); Controls.Add(unit);
            Controls.Add(ok); Controls.Add(cancel);
        }
    }

    internal class BigNumberBox : Control
    {
        // 必须是属性并在赋值后 Invalidate：Recalc 每次输入都更新数值，
        // 若用公共字段则画面停在旧值（与 MassShapeBox.Shape 同类的“改了不重绘”问题）。
        private string _value = "0.00";
        public string Value
        {
            get => _value;
            set { if (_value != value) { _value = value; Invalidate(); } }
        }
        public string Unit = "kg";

        // v1.6.3（用户：数值无联动变化，写死了）：数字下面直接写出计算口径，
        // 让每一项改动对结果的影响可见（体积×密度→重量，重量×单价→金额）。
        private string _sub = "";
        public string Sub
        {
            get => _sub;
            set { if (_sub != value) { _sub = value ?? ""; Invalidate(); } }
        }

        public BigNumberBox()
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
            g.Clear(BackColor);

            // 数字字号按控件宽度自适应（下限 16pt）：切到「元/克」后金额可能是 7 位数，
            // 固定 30pt 会被右边缘裁掉尾巴（右侧读数必须永远完整可读）
            float numPt = 30f;
            Font fNum = null, fUnit = null;
            float numW, numH;
            while (true)
            {
                if (fNum != null) { fNum.Dispose(); fUnit.Dispose(); }
                fNum = new Font("Segoe UI", numPt, FontStyle.Regular, GraphicsUnit.Point);
                fUnit = new Font("Segoe UI", 13.5f * numPt / 30f, FontStyle.Regular, GraphicsUnit.Point);
                var m = g.MeasureString(Value, fNum);
                numW = m.Width; numH = m.Height;
                float need = numW + 12 + g.MeasureString(Unit, fUnit).Width;
                if (need <= Width - 8 || numPt <= 16f) break;
                numPt -= 0.5f;
            }
            try
            {
            using (var bNum = new SolidBrush(Theme.Teal))
            using (var bUnit = new SolidBrush(Theme.Sub))
            {
                var szNum = new SizeF(numW, numH);
                var szUnit = g.MeasureString(Unit, fUnit);
                float gap = 12;
                float totalW = szNum.Width + gap + szUnit.Width;
                float x = (Width - totalW) / 2f;
                if (x < 4) x = 4;

                // 数字垂直居中，下划线在数字下方；数字块 + 口径小字整体居中
                float lineH = 2.5f;
                float subH = string.IsNullOrEmpty(_sub) ? 0f : 14f;
                float blockH = numH + 6 + lineH + subH;
                float top = (Height - blockH) / 2f;
                float numY = top;
                var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                t.AddAt(Value, fNum, bNum.Col(), x, numY);
                float lineY = numY + numH + 2;
                g.FillRectangle(bNum, x, lineY, szNum.Width, lineH);

                // 单位：底部与数字底部（不含下划线）对齐
                float unitX = x + szNum.Width + gap;
                float unitY = numY + numH - szUnit.Height - 2;
                t.AddAt(Unit, fUnit, bUnit.Col(), unitX, unitY);
                t.Flush();

                if (subH > 0f)
                {
                    var fSub = Theme.F(8.5f);   // 共享字体，不 Dispose
                    {
                        // v1.6.4（用户：这行里的字母 g 被遮挡）：原来画在固定 14px 高的矩形里。
                        // 100% 缩放下 8.5pt 的行高正好 11px 没事；但用户机器是放大显示（字体行高约 14px），
                        // 矩形下沿就把 g / j / y 的下伸部分切掉了，看着像「没有尾巴的 g」或糊成 a。
                        // 改成 TextRenderer 的点定位重载：不套矩形 = 永远不会切字形，水平仍按实测宽度居中。
                        var subFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
                        var szSub = TextRenderer.MeasureText(g, _sub, fSub, new Size(int.MaxValue, int.MaxValue), subFlags);
                        int sx = Math.Max(0, (Width - szSub.Width) / 2);
                        TextRenderer.DrawText(g, _sub, fSub, new Point(sx, (int)(lineY + lineH + 1) + 1), Theme.Weak, subFlags);
                    }
                }
            }
            }
            finally { fNum.Dispose(); fUnit.Dispose(); }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Theme.CopyText(Value, this);
        }
    }

    /// <summary>
    /// v1.6.4（用户：加三个边界线框起）：读数外框。
    /// 1px 发丝边 + 全站同源圆角（直角主题 0 / 圆角主题 4），底色跟卡片一致，不填色不投影。
    /// </summary>
    internal class NumFrame : Panel
    {
        public NumFrame()
        {
            DoubleBuffered = true;
            BackColor = Theme.CardBg;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // v1.6.5（用户：V 行要和上面的字段框一样）：原来 1px 边框压在像素边界上，被抗锯齿摊成半透明，
            // 同一张卡里就跟尺寸行的 RoundFrame（PixelOffsetMode.Half + 0.5 起点，实色 1px）不是一条线。
            // 这里改成和它同一套取整方式，三处读数框与输入框的发丝边粗细密度完全一致。
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.Clear(BackColor);
            int rad = Math.Max(0, Theme.RadiusControl);
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (var pen = new Pen(Theme.CardLineStrong, 1f))
            {
                if (rad < 2)
                {
                    g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
                }
                else
                {
                    using (var path = Glyph.RoundedRect(rect, rad)) g.DrawPath(pen, path);
                }
            }
        }
    }
}
