using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// 中英单位换算（v1.5.28 新增主选项卡）：公制（SI）↔ 英制（US / Imperial）。
    /// 交互与螺栓页同一套语言：顶部提示条 + 标题行 + 白色圆角卡；分类用色块胶囊，结果用「一格一块」的细分块表格。
    /// </summary>
    public class UnitTab : UserControl
    {
        internal sealed class U
        {
            public string Cn;                  // 中文名（英寸）
            public string Sym;                 // 符号（in）
            public Func<double, double> ToBase;
            public Func<double, double> FromBase;
        }

        internal sealed class G
        {
            public string Name;
            public string BaseName;            // 基准单位名（换算基准，仅提示用）
            public readonly List<U> Units = new List<U>();
        }

        private static readonly G[] Groups = BuildGroups();

        // ---------------- 数据 ----------------
        private static Func<double, double> Lin(double k) => x => x * k;
        private static Func<double, double> Inv(double k) => x => x / k;

        private static U Lu(string cn, string sym, double toBase) => new U
        {
            Cn = cn, Sym = sym, ToBase = Lin(toBase), FromBase = Inv(toBase)
        };

        private static G[] BuildGroups()
        {
            var len = new G { Name = "长度", BaseName = "m" };
            len.Units.Add(Lu("毫米", "mm", 1e-3));
            len.Units.Add(Lu("厘米", "cm", 1e-2));
            len.Units.Add(Lu("米", "m", 1));
            len.Units.Add(Lu("千米", "km", 1e3));
            len.Units.Add(Lu("英寸", "in", 0.0254));
            len.Units.Add(Lu("英尺", "ft", 0.3048));
            len.Units.Add(Lu("码", "yd", 0.9144));
            len.Units.Add(Lu("英里", "mile", 1609.344));
            len.Units.Add(Lu("海里", "nmi", 1852));

            var area = new G { Name = "面积", BaseName = "m²" };
            area.Units.Add(Lu("平方毫米", "mm²", 1e-6));
            area.Units.Add(Lu("平方厘米", "cm²", 1e-4));
            area.Units.Add(Lu("平方米", "m²", 1));
            area.Units.Add(Lu("平方英寸", "in²", 0.00064516));
            area.Units.Add(Lu("平方英尺", "ft²", 0.09290304));
            area.Units.Add(Lu("平方码", "yd²", 0.83612736));
            area.Units.Add(Lu("英亩", "acre", 4046.8564224));

            var vol = new G { Name = "体积", BaseName = "m³" };
            vol.Units.Add(Lu("毫升", "mL", 1e-6));
            vol.Units.Add(Lu("升", "L", 1e-3));
            vol.Units.Add(Lu("立方米", "m³", 1));
            vol.Units.Add(Lu("立方英寸", "in³", 1.6387064e-5));
            vol.Units.Add(Lu("立方英尺", "ft³", 0.028316846592));
            vol.Units.Add(Lu("美制液盎司", "fl oz", 2.95735295625e-5));
            vol.Units.Add(Lu("美制加仑", "gal", 0.003785411784));

            var mass = new G { Name = "质量", BaseName = "kg" };
            mass.Units.Add(Lu("克", "g", 1e-3));
            mass.Units.Add(Lu("千克", "kg", 1));
            mass.Units.Add(Lu("吨", "t", 1000));
            mass.Units.Add(Lu("盎司", "oz", 0.028349523125));
            mass.Units.Add(Lu("磅", "lb", 0.45359237));
            mass.Units.Add(Lu("英石", "st", 6.35029318));

            var temp = new G { Name = "温度", BaseName = "°C" };
            temp.Units.Add(new U { Cn = "摄氏度", Sym = "°C", ToBase = x => x, FromBase = x => x });
            temp.Units.Add(new U
            {
                Cn = "华氏度", Sym = "°F",
                ToBase = x => (x - 32.0) * 5.0 / 9.0,
                FromBase = x => x * 9.0 / 5.0 + 32.0
            });
            temp.Units.Add(new U
            {
                Cn = "开尔文", Sym = "K",
                ToBase = x => x - 273.15,
                FromBase = x => x + 273.15
            });
            temp.Units.Add(new U
            {
                Cn = "兰氏度", Sym = "°R",
                ToBase = x => (x - 491.67) * 5.0 / 9.0,
                FromBase = x => (x + 273.15) * 9.0 / 5.0
            });

            var speed = new G { Name = "速度", BaseName = "m/s" };
            speed.Units.Add(Lu("米每秒", "m/s", 1));
            speed.Units.Add(Lu("千米每小时", "km/h", 1.0 / 3.6));
            speed.Units.Add(Lu("英里每小时", "mph", 0.44704));
            speed.Units.Add(Lu("节", "kn", 0.5144444444444444));
            speed.Units.Add(Lu("英尺每秒", "ft/s", 0.3048));

            var press = new G { Name = "压力", BaseName = "Pa" };
            press.Units.Add(Lu("帕", "Pa", 1));
            press.Units.Add(Lu("千帕", "kPa", 1e3));
            press.Units.Add(Lu("兆帕", "MPa", 1e6));
            press.Units.Add(Lu("巴", "bar", 1e5));
            press.Units.Add(Lu("磅力每平方英寸", "psi", 6894.757293168));
            press.Units.Add(Lu("千克力每平方厘米", "kgf/cm²", 98066.5));

            return new[] { len, area, vol, mass, temp, speed, press };
        }

        /// <summary>换算值格式化：按有效位给足小数（约 7 位有效数字，最多 12 位小数，去尾 0）；
        /// 只有极大 / 极小（≥1e9 或 &lt;1e-12）才用科学计数。</summary>
        internal static string Fmt(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "—";
            double a = Math.Abs(v);
            if (a < 1e-12) return "0";
            if (a >= 1e9) return v.ToString("0.######E+0", CultureInfo.InvariantCulture);
            int dec = 7 - (int)Math.Floor(Math.Log10(a)) - 1;
            if (dec < 0) dec = 0;
            if (dec > 12) dec = 12;
            return v.ToString(dec <= 0 ? "0" : "0." + new string('#', dec), CultureInfo.InvariantCulture);
        }

        private G _group;
        private int _iA, _iB;              // 左栏（源）/ 右栏（目标）单位索引
        private bool _sync;                // 防止双栏互相触发
        private UnitGridBox _grid;
        private UnitChipBar _chips;
        private TextBox _txtA, _txtB;
        private ComboBox _cbA, _cbB;
        private TipBar _tip;
        private Panel _conv, _paneA, _paneB;
        private RoundButton _swap;

        /// <summary>各分类的默认目标单位（英制侧）：长度 in、面积 in²、体积 gal、质量 lb、温度 °F、速度 mph、压力 psi。</summary>
        private static readonly int[] DefaultRight = { 4, 3, 6, 4, 1, 2, 4 };

        public UnitTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            BuildUi();
            _group = Groups[0];
            FillUnits();
            SetDefaultPair();
            _sync = true; _txtA.Text = "1"; _sync = false;
            Recalc();
        }

        // ---------------- 界面 ----------------
        private void BuildUi()
        {
            _tip = new TipBar
            {
                CardStyle = true, Height = 40,
                Text = "温馨提示：左右两栏可双向输入——改哪一栏，另一栏与下方全量表立即同步；点下方任意一行可把右栏切到该单位并复制数值。换算系数取国际码定义，结果仅供工程参考。"
            };
            _tip.Margin = new Padding(0, 14, 0, 0);

            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };

            // ---- 标题行 ----
            var head = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.PageBg };
            var ico = new PictureBox
            {
                Left = 0, Top = 6, Width = 28, Height = 28, SizeMode = PictureBoxSizeMode.StretchImage,
                Image = Glyph.Make(GlyphKind.Cube, Theme.TealDark, 28, 1.7f)
            };
            var title = new Label
            {
                Text = "中英单位换算", Left = 38, Top = 5, AutoSize = true,
                Font = Theme.F(15.75f, FontStyle.Bold), ForeColor = Theme.Ink
            };
            var sub = new Label
            {
                Text = "公制 SI ↔ 英制 US / Imperial　·　左右两栏双向换算",
                Left = 200, Top = 13, AutoSize = true, Font = Theme.F(10f), ForeColor = Theme.Sub
            };
            head.Controls.Add(ico); head.Controls.Add(title); head.Controls.Add(sub);
            head.Layout += (s2, e2) => { sub.Left = 38 + title.Width + 16; };

            // ---- 主卡 ----
            var card = new RoundPanel
            {
                Dock = DockStyle.Fill, FillColor = Color.White, BorderColor = Theme.CardLine, Radius = -1,
                Padding = new Padding(14, 12, 14, 12)
            };

            _chips = new UnitChipBar(Groups) { Dock = DockStyle.Top, Height = 36, BackColor = Color.White };
            _chips.Selected = 0;
            _chips.Changed += idx =>
            {
                _group = Groups[idx];
                FillUnits();
                SetDefaultPair();
                _sync = true; _txtA.Text = "1"; _sync = false;
                Recalc();
            };

            // ---- 左右两栏（双向）----
            _conv = new Panel { Dock = DockStyle.Top, Height = 126, BackColor = Color.White };
            _paneA = MakePane(_conv, "源数值（可直接改）", out _txtA, out _cbA);
            _paneB = MakePane(_conv, "目标数值（可直接改）", out _txtB, out _cbB);
            _swap = new RoundButton { Text = "⇄", Width = 42, Height = 34, Font = new Font("Segoe UI Symbol", 13f) };
            Theme.StyleButton(_swap, false);
            _swap.Click += (s, e) => SwapUnits();
            _conv.Controls.Add(_swap);
            _conv.Resize += (s, e) => LayoutConv();

            _grid = new UnitGridBox { Dock = DockStyle.Fill, BackColor = Color.White };
            _grid.RowClicked += i =>
            {
                if (i < 0 || _group == null || i >= _group.Units.Count) return;
                _iB = i;
                _sync = true; _cbB.SelectedIndex = i; _sync = false;
                Recalc();
            };

            card.Controls.Add(_grid);
            card.Controls.Add(_conv);
            card.Controls.Add(_chips);
            wrap.Controls.Add(card);
            wrap.Controls.Add(head);
            Controls.Add(wrap);
            Controls.Add(_tip);

            // ---- 双向绑定 ----
            _txtA.TextChanged += (s, e) => { if (!_sync) FromA(); };
            _txtB.TextChanged += (s, e) => { if (!_sync) FromB(); };
            _cbA.SelectedIndexChanged += (s, e) =>
            {
                if (_sync || _cbA.SelectedIndex < 0) return;
                _iA = _cbA.SelectedIndex;
                FromA();
            };
            _cbB.SelectedIndexChanged += (s, e) =>
            {
                if (_sync || _cbB.SelectedIndex < 0) return;
                _iB = _cbB.SelectedIndex;
                FromA();
            };
        }

        private Panel MakePane(Panel host, string caption, out TextBox txt, out ComboBox cb)
        {
            var pane = new Panel { BackColor = Color.White };
            var lab = new Label { Text = caption, Left = 2, Top = 0, AutoSize = true, Font = Theme.F(9.3f, FontStyle.Bold), ForeColor = Theme.Sub };
            txt = new TextBox
            {
                BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Left, BackColor = Color.White, ForeColor = Theme.Ink
            };
            var fa = RoundInputs.WrapField(txt, new Rectangle(0, 20, 240, 36));
            cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            Theme.StyleCombo(cb);
            var fb = RoundInputs.WrapField(cb, new Rectangle(0, 64, 240, 30));
            pane.Controls.Add(lab); pane.Controls.Add(fa); pane.Controls.Add(fb);
            pane.Tag = new object[] { fa, fb, lab };
            host.Controls.Add(pane);
            return pane;
        }

        private void LayoutConv()
        {
            if (_conv == null || _paneA == null || _paneB == null) return;
            const int mid = 112;
            int pw = Math.Max(150, (_conv.Width - mid) / 2);
            _paneA.Bounds = new Rectangle(0, 2, pw, 116);
            _paneB.Bounds = new Rectangle(Math.Max(0, _conv.Width - pw), 2, pw, 116);
            foreach (var p in new[] { _paneA, _paneB })
            {
                var arr = p.Tag as object[];
                if (arr == null) continue;
                var fa = arr[0] as RoundFrame;
                var fb = arr[1] as RoundFrame;
                if (fa != null) { fa.Left = 0; fa.Width = pw - 4; }
                if (fb != null) { fb.Left = 0; fb.Width = pw - 4; }
            }
            if (_swap != null) _swap.Location = new Point((_conv.Width - _swap.Width) / 2, 44);
        }

        // ---------------- 逻辑 ----------------
        private void FillUnits()
        {
            _sync = true;
            _cbA.Items.Clear(); _cbB.Items.Clear();
            foreach (var u in _group.Units) { string t = u.Cn + "  " + u.Sym; _cbA.Items.Add(t); _cbB.Items.Add(t); }
            _sync = false;
        }

        private void SetDefaultPair()
        {
            int gi = Array.IndexOf(Groups, _group);
            int n = _group.Units.Count;
            _iA = 0;
            _iB = Math.Max(0, Math.Min(n - 1, gi >= 0 ? DefaultRight[gi] : 0));
            _sync = true;
            _cbA.SelectedIndex = _iA;
            _cbB.SelectedIndex = _iB;
            _sync = false;
        }

        private static bool TryNum(string s, out double v)
        {
            v = 0;
            s = (s ?? "").Trim();
            if (s.Length == 0) return false;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)
                || double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out v);
        }

        private void FromA()
        {
            if (_group == null || _grid == null) return;
            double v;
            if (TryNum(_txtA.Text, out v))
            {
                double baseVal = _group.Units[Math.Min(_iA, _group.Units.Count - 1)].ToBase(v);
                SetB(Fmt(_group.Units[Math.Min(_iB, _group.Units.Count - 1)].FromBase(baseVal)));
                RecalcList(v);
            }
            else
            {
                SetB("");
                RecalcList(0);
            }
        }

        private void FromB()
        {
            if (_group == null || _grid == null) return;
            double v;
            if (!TryNum(_txtB.Text, out v)) return;
            double baseVal = _group.Units[Math.Min(_iB, _group.Units.Count - 1)].ToBase(v);
            double back = _group.Units[Math.Min(_iA, _group.Units.Count - 1)].FromBase(baseVal);
            SetA(Fmt(back));
            RecalcList(back);
        }

        private void SwapUnits()
        {
            if (_group == null) return;
            int t = _iA; _iA = _iB; _iB = t;
            _sync = true; _cbA.SelectedIndex = _iA; _cbB.SelectedIndex = _iB; _sync = false;
            Recalc();
        }

        private void SetA(string t) { _sync = true; _txtA.Text = t; _sync = false; }
        private void SetB(string t) { _sync = true; _txtB.Text = t; _sync = false; }

        private void Recalc()
        {
            if (_grid == null || _group == null) return;
            double v;
            if (!TryNum(_txtA.Text, out v)) v = 0;
            double baseVal = _group.Units[Math.Min(_iA, _group.Units.Count - 1)].ToBase(v);
            SetB(Fmt(_group.Units[Math.Min(_iB, _group.Units.Count - 1)].FromBase(baseVal)));
            RecalcList(v);
        }

        /// <summary>下方全量表：以左栏数值为基准，列出同类别所有单位等值。</summary>
        private void RecalcList(double leftValue)
        {
            if (_grid == null || _group == null) return;
            double baseVal = _group.Units[Math.Min(_iA, _group.Units.Count - 1)].ToBase(leftValue);
            var rows = new List<UnitGridBox.Cell>();
            for (int i = 0; i < _group.Units.Count; i++)
            {
                var u = _group.Units[i];
                rows.Add(new UnitGridBox.Cell
                {
                    Cn = u.Cn, Sym = u.Sym, Val = Fmt(u.FromBase(baseVal)),
                    Input = i == _iA, Target = i == _iB
                });
            }
            _grid.Cells = rows;
        }
    }

    /// <summary>类别选择：一排色块胶囊（选中 = 主题色实底白字，与主选项卡同一套），悬停极浅青底。</summary>
    internal class UnitChipBar : Control
    {
        private readonly string[] _names;
        private readonly int[] _left, _widths;
        private int _hover = -1;
        private int _sel;
        public event Action<int> Changed;

        public UnitChipBar(UnitTab.G[] groups)
        {
            _names = new string[groups.Length];
            _left = new int[groups.Length];
            _widths = new int[groups.Length];
            for (int i = 0; i < groups.Length; i++) _names[i] = groups[i].Name;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
        }

        public int Selected
        {
            get { return _sel; }
            set { if (value >= 0 && value < _names.Length) { _sel = value; Invalidate(); } }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            int x = 0;
            int h = 30, top = (Height - h) / 2;
            using (var f = Theme.F(10f, FontStyle.Bold))
            using (var fn = Theme.F(10f))
            {
                for (int i = 0; i < _names.Length; i++)
                {
                    var sz = TextRenderer.MeasureText(g, _names[i], f, Size.Empty, TextFormatFlags.NoPadding);
                    int w = sz.Width + 26;
                    _left[i] = x;
                    _widths[i] = w;
                    bool sel = i == _sel;
                    var rect = new RectangleF(x + 0.5f, top + 0.5f, w - 1, h - 1);
                    using (var path = Glyph.RoundedRect(rect, Theme.RadiusControl))
                    {
                        using (var bb = new SolidBrush(sel ? Theme.Teal : (i == _hover ? Color.FromArgb(0xF6, 0xFA, 0xF9) : Color.White)))
                            g.FillPath(bb, path);
                        using (var pen = new Pen(sel ? Theme.TealDark : (i == _hover ? Theme.CardLineStrong : Theme.CardLine), 1f))
                            g.DrawPath(pen, path);
                    }
                    TextRenderer.DrawText(g, _names[i], sel ? f : fn,
                        new Rectangle(x, top, w, h), sel ? Color.White : Theme.Ink,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    x += w + 8;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = Hit(e.X, e.Y);
            if (idx != _hover) { _hover = idx; Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int idx = Hit(e.X, e.Y);
            if (idx < 0 || idx == _sel) return;
            _sel = idx;
            Invalidate();
            Changed?.Invoke(idx);
        }

        private int Hit(int x, int y)
        {
            int top = (Height - 30) / 2;
            if (y < top || y > top + 30) return -1;
            for (int i = 0; i < _names.Length; i++)
                if (x >= _left[i] && x < _left[i] + _widths[i]) return i;
            return -1;
        }
    }

    /// <summary>换算结果表：表头一格 + 每行三块（单位 / 符号 / 数值），块间留缝、圆角跟随主题；点行复制数值。</summary>
    internal class UnitGridBox : Control
    {
        internal struct Cell { public string Cn, Sym, Val; public bool Input, Target; }

        private List<Cell> _cells = new List<Cell>();
        private int _hover = -1;
        private string _copied;
        /// <summary>点击某一行：把右栏切到该单位（数值已复制到剪贴板）。</summary>
        public event Action<int> RowClicked;
        private int _copiedTick;

        private const int Gap = 5, HeadH = 40, RowH = 30;

        public List<Cell> Cells
        {
            get { return _cells; }
            set { _cells = value ?? new List<Cell>(); _hover = -1; Invalidate(); }
        }

        public UnitGridBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        private int ColW(int i)
        {
            int avail = Math.Max(300, Width);
            switch (i)
            {
                case 0: return Math.Max(150, (int)(avail * 0.32));
                case 1: return Math.Max(90, (int)(avail * 0.14));
                default: return Math.Max(120, avail - ColW(0) - ColW(1) - 2 * Gap);
            }
        }

        private int ColX(int i)
        {
            int x = 0;
            for (int k = 0; k < i; k++) x += ColW(k) + Gap;
            return x;
        }

        private int RowY(int i) => HeadH + Gap + i * (RowH + Gap);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);

            int rad = Theme.RadiusControl;
            string[] heads = { "单位", "符号", "换算值" };

            using (var fh = Theme.F(9.9f, FontStyle.Bold))
            using (var bh = new SolidBrush(Theme.Ink2))
            using (var fb = Theme.F(10.2f, FontStyle.Bold))
            using (var fr = Theme.F(10.2f))
            using (var bb = new SolidBrush(Theme.Ink))
            using (var br = new SolidBrush(Theme.Ink2))
            using (var bsel = new SolidBrush(Color.White))
            {
                for (int c = 0; c < 3; c++)
                {
                    var r = new Rectangle(ColX(c), 0, ColW(c), HeadH);
                    Block(g, r, Theme.ColHeadBg, Theme.CardLine, rad);
                    var hr = new Rectangle(r.X + 12, r.Y, Math.Max(8, r.Width - 24), r.Height);
                    TextRenderer.DrawText(g, heads[c], fh, hr, Theme.Ink2,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                        (c == 2 ? TextFormatFlags.Right : TextFormatFlags.Left));
                }

                for (int i = 0; i < _cells.Count; i++)
                {
                    var cell = _cells[i];
                    bool hov = i == _hover;
                    for (int c = 0; c < 3; c++)
                    {
                        var r = new Rectangle(ColX(c), RowY(i), ColW(c), RowH);
                        Block(g, r, hov ? Color.FromArgb(0xF6, 0xFA, 0xF9) : Color.White,
                              hov ? Theme.CardLineStrong : Theme.CardLine, rad);
                        string txt = c == 0 ? cell.Cn : c == 1 ? cell.Sym : cell.Val;
                        if (c == 0 && cell.Input) txt = "● " + txt;      // 源单位加圆点标记
                        else if (c == 0 && cell.Target) txt = "◇ " + txt;  // 目标单位加菱形标记
                        var cr = new Rectangle(r.X + 12, r.Y, Math.Max(8, r.Width - 24), r.Height);
                        Color fg = c == 0 ? Theme.Ink : (c == 1 ? Theme.Ink2 : ((cell.Input || cell.Target) ? Theme.TealDark : Theme.Ink));
                        TextRenderer.DrawText(g, txt, c == 0 ? fb : fr, cr, fg,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                            (c == 2 ? TextFormatFlags.Right : TextFormatFlags.Left));
                    }
                }
            }

            if (!string.IsNullOrEmpty(_copied) && Environment.TickCount - _copiedTick < 1600)
            {
                using (var f = Theme.F(9.6f))
                {
                    var sz = TextRenderer.MeasureText(g, _copied, f, Size.Empty, TextFormatFlags.NoPadding);
                    var r = new Rectangle(Math.Max(0, Width - sz.Width - 6), HeadH + 4, sz.Width, 18);
                    TextRenderer.DrawText(g, _copied, f, r, Theme.TealDark, TextFormatFlags.NoPadding);
                }
            }
        }

        private void Block(Graphics g, Rectangle r, Color fill, Color line, int radius)
        {
            var rect = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
            using (var path = Glyph.RoundedRect(rect, radius))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var p = new Pen(line, 1f)) g.DrawPath(p, path);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitRow(e.Y);
            if (idx != _hover) { _hover = idx; Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int idx = HitRow(e.Y);
            if (idx < 0) return;
            RowClicked?.Invoke(idx);
            try
            {
                Clipboard.SetText(_cells[idx].Val);
                _copied = "已复制 " + _cells[idx].Val;
                _copiedTick = Environment.TickCount;
                Invalidate();
                var t = new Timer { Interval = 1700 };
                t.Tick += (s, ev) => { t.Stop(); t.Dispose(); _copied = null; Invalidate(); };
                t.Start();
            }
            catch { }
            var rc = RowClicked;
            if (rc != null) { try { rc(idx); } catch { } }
        }

        private int HitRow(int y)
        {
            if (y < HeadH + Gap) return -1;
            int i = (y - HeadH - Gap) / (RowH + Gap);
            if (i < 0 || i >= _cells.Count) return -1;
            if ((y - HeadH - Gap) % (RowH + Gap) >= RowH) return -1;
            return i;
        }
    }
}
