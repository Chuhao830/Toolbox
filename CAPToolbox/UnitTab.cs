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
            public int DefRight;               // 默认右栏单位下标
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
            var len = new G { Name = "长度", BaseName = "m", DefRight = 4 };
            len.Units.Add(Lu("毫米", "mm", 1e-3));
            len.Units.Add(Lu("厘米", "cm", 1e-2));
            len.Units.Add(Lu("米", "m", 1));
            len.Units.Add(Lu("千米", "km", 1e3));
            len.Units.Add(Lu("英寸", "in", 0.0254));
            len.Units.Add(Lu("英尺", "ft", 0.3048));
            len.Units.Add(Lu("码", "yd", 0.9144));
            len.Units.Add(Lu("英里", "mile", 1609.344));
            len.Units.Add(Lu("海里", "nmi", 1852));

            var area = new G { Name = "面积", BaseName = "m²", DefRight = 3 };
            area.Units.Add(Lu("平方毫米", "mm²", 1e-6));
            area.Units.Add(Lu("平方厘米", "cm²", 1e-4));
            area.Units.Add(Lu("平方米", "m²", 1));
            area.Units.Add(Lu("平方英寸", "in²", 0.00064516));
            area.Units.Add(Lu("平方英尺", "ft²", 0.09290304));
            area.Units.Add(Lu("平方码", "yd²", 0.83612736));
            area.Units.Add(Lu("英亩", "acre", 4046.8564224));

            var vol = new G { Name = "容量", BaseName = "L", DefRight = 6 };
            vol.Units.Add(Lu("毫升", "mL", 1e-6));
            vol.Units.Add(Lu("升", "L", 1e-3));
            vol.Units.Add(Lu("立方米", "m³", 1));
            vol.Units.Add(Lu("立方英寸", "in³", 1.6387064e-5));
            vol.Units.Add(Lu("立方英尺", "ft³", 0.028316846592));
            vol.Units.Add(Lu("美制液盎司", "fl oz", 2.95735295625e-5));
            vol.Units.Add(Lu("美制加仑", "gal", 0.003785411784));

            var mass = new G { Name = "质量", BaseName = "kg", DefRight = 4 };
            mass.Units.Add(Lu("克", "g", 1e-3));
            mass.Units.Add(Lu("千克", "kg", 1));
            mass.Units.Add(Lu("吨", "t", 1000));
            mass.Units.Add(Lu("盎司", "oz", 0.028349523125));
            mass.Units.Add(Lu("磅", "lb", 0.45359237));
            mass.Units.Add(Lu("英石", "st", 6.35029318));

            var temp = new G { Name = "温度", BaseName = "°C", DefRight = 1 };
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

            var speed = new G { Name = "速度", BaseName = "m/s", DefRight = 2 };
            speed.Units.Add(Lu("米每秒", "m/s", 1));
            speed.Units.Add(Lu("千米每小时", "km/h", 1.0 / 3.6));
            speed.Units.Add(Lu("英里每小时", "mph", 0.44704));
            speed.Units.Add(Lu("节", "kn", 0.5144444444444444));
            speed.Units.Add(Lu("英尺每秒", "ft/s", 0.3048));

            var press = new G { Name = "压力", BaseName = "Pa", DefRight = 4 };
            press.Units.Add(Lu("帕", "Pa", 1));
            press.Units.Add(Lu("千帕", "kPa", 1e3));
            press.Units.Add(Lu("兆帕", "MPa", 1e6));
            press.Units.Add(Lu("巴", "bar", 1e5));
            press.Units.Add(Lu("磅力每平方英寸", "psi", 6894.757293168));
            press.Units.Add(Lu("千克力每平方厘米", "kgf/cm²", 98066.5));

            var energy = new G { Name = "能量", BaseName = "J", DefRight = 6 };
            energy.Units.Add(Lu("焦耳", "J", 1));
            energy.Units.Add(Lu("千焦", "kJ", 1000));
            energy.Units.Add(Lu("卡", "cal", 4.184));
            energy.Units.Add(Lu("千卡", "kcal", 4184));
            energy.Units.Add(Lu("瓦时", "Wh", 3600));
            energy.Units.Add(Lu("千瓦时", "kWh", 3.6e6));
            energy.Units.Add(Lu("英热单位", "BTU", 1055.05585262));
            energy.Units.Add(Lu("英尺磅", "ft·lb", 1.3558179483314004));
            energy.Units.Add(Lu("电子伏", "eV", 1.602176634e-19));

            var time = new G { Name = "时间", BaseName = "s", DefRight = 5 };
            time.Units.Add(Lu("秒", "s", 1));
            time.Units.Add(Lu("毫秒", "ms", 1e-3));
            time.Units.Add(Lu("微秒", "μs", 1e-6));
            time.Units.Add(Lu("纳秒", "ns", 1e-9));
            time.Units.Add(Lu("分钟", "min", 60));
            time.Units.Add(Lu("小时", "h", 3600));
            time.Units.Add(Lu("天", "day", 86400));
            time.Units.Add(Lu("周", "week", 604800));

            var power = new G { Name = "功率", BaseName = "W", DefRight = 3 };
            power.Units.Add(Lu("瓦", "W", 1));
            power.Units.Add(Lu("千瓦", "kW", 1000));
            power.Units.Add(Lu("兆瓦", "MW", 1e6));
            power.Units.Add(Lu("英制马力", "hp", 745.6998715822702));
            power.Units.Add(Lu("公制马力", "PS", 735.49875));
            power.Units.Add(Lu("英热单位每小时", "BTU/h", 0.29307107017));

            var data = new G { Name = "数据", BaseName = "bit", DefRight = 3 };
            data.Units.Add(Lu("位", "bit", 1));
            data.Units.Add(Lu("字节", "B", 8));
            data.Units.Add(Lu("千字节", "kB", 8000));
            data.Units.Add(Lu("兆字节", "MB", 8e6));
            data.Units.Add(Lu("吉字节", "GB", 8e9));
            data.Units.Add(Lu("太字节", "TB", 8e12));
            data.Units.Add(Lu("KiB", "KiB", 8192));
            data.Units.Add(Lu("MiB", "MiB", 8388608));
            data.Units.Add(Lu("GiB", "GiB", 8589934592));
            data.Units.Add(Lu("TiB", "TiB", 8796093022208));

            var angle = new G { Name = "角度", BaseName = "°", DefRight = 1 };
            angle.Units.Add(Lu("度", "°", 1));
            angle.Units.Add(Lu("弧度", "rad", 57.29577951308232));
            angle.Units.Add(Lu("梯度", "grad", 0.9));
            angle.Units.Add(Lu("角分", "′", 1.0 / 60.0));
            angle.Units.Add(Lu("角秒", "″", 1.0 / 3600.0));
            angle.Units.Add(Lu("圈", "turn", 360));

            var cur = CurrencyRates.BuildGroup();

            return new[] { len, mass, temp, vol, area, speed, press, energy, time, power, data, angle, cur };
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
        internal Rectangle CellScreenRect(int row)
        {
            return _grid == null || !_grid.Visible ? Rectangle.Empty : _grid.CellScreenRect(row);
        }

        private UnitChipBar _chips;
        private UnitMiniChip _btnRate;
        private Label _lblRate;
        private Action _chipLayout;

        private void ApplyGroup(int idx)
        {
            if (idx < 0 || idx >= Groups.Length) return;
            _group = Groups[idx];
            FillUnits();
            SetDefaultPair();
            _sync = true; _txtA.Text = "1"; _sync = false;
            _grid.ResetView();   // 换类别：滚动回顶部、清掉上一类的选中行
            Recalc();
            UpdateRateUi();
        }

        /// <summary>CI 取证用：把结果表滚到最后一屏（核对货币 30 项能下拉到 AUD）。</summary>
        public void DebugScrollToEnd()
        {
            if (_grid != null) _grid.DebugScrollToEnd();
        }

        /// <summary>CI 取证用：类别数量（脚本按序号切，不必传中文）。</summary>
        public static int DebugGroupCount { get { return Groups.Length; } }

        /// <summary>CI 取证用：第 i 个类别名。</summary>
        public static string DebugGroupName(int i) { return i >= 0 && i < Groups.Length ? Groups[i].Name : null; }

        /// <summary>CI 取证用：按类别名切过去（例如「货币」），便于截图核对汇率行。</summary>
        public void DebugSelectGroup(string name)
        {
            for (int i = 0; i < Groups.Length; i++)
            {
                if (Groups[i].Name != name) continue;
                _chips.Selected = i;
                ApplyGroup(i);
                return;
            }
        }
        private PlainBox _txtA, _txtB;
        private ComboBox _cbA, _cbB;
        private TipBar _tip;
        private Panel _conv, _paneA, _paneB;
        private SwapButton _swap;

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
            CurrencyRates.Updated += OnRatesUpdated;
            CurrencyRates.EnsureLoaded();
            RebuildCurrencyGroup();   // 静态分组是在汇率之前建的，这里按缓存补建一次
            UpdateRateUi();
        }

        // ---------------- 界面 ----------------
        private void BuildUi()
        {
            _tip = new TipBar
            {
                CardStyle = true, Height = 40,
                // v1.6.4（用户：最小时字超了，说明简洁化）：原来 118 字，946 宽放不下被截断；压到 59 字可整句显示
                Text = "温馨提示：两栏双向换算，另一栏与全量表即时同步；点任一行切到该单位并复制。系数取国际码，货币按每日联网汇率，仅供参考。"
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
                Text = "13 类单位　·　左右两栏双向换算",
                Left = 200, Top = 13, AutoSize = true, Font = Theme.F(10f), ForeColor = Theme.Sub
            };
            head.Controls.Add(ico); head.Controls.Add(title); head.Controls.Add(sub);
            head.Layout += (s2, e2) => { sub.Left = 38 + title.Width + 16; };

            // ---- 主卡 ----
            var card = new RoundPanel
            {
                Dock = DockStyle.Fill, FillColor = Theme.CardBg, BorderColor = Theme.CardLine, Radius = -1,
                Padding = new Padding(14, 12, 4, 12)   // v1.6.2：右内边距 14→4，细条贴边（右留白 17→8）
            };

            // 右内距 8：普通 Panel 不认子控件 Margin，刷新汇率格子要靠行自身的 Padding 才不贴卡片边
            var chipRow = new Panel { Dock = DockStyle.Top, BackColor = Theme.CardBg, Height = 40, Padding = new Padding(0, 0, 8, 0) };
            _chips = new UnitChipBar(Groups) { Dock = DockStyle.Fill, BackColor = Theme.CardBg };
            // v1.6.3 修（用户：刷新汇率改成常规小格子，和左边「货币」「角度」那种一样大）：
            // 原来是 84 宽的圆角按钮 + 210 宽的整句时间，把 13 个分类挤到第二行。
            // 现在按钮换成与分类 chip 同一套度量（30 高 / 10pt 粗体 / 同一根发丝边 / 同圆角），时间只留 "12-23 19:01"。
            _btnRate = new UnitMiniChip
            {
                Text = "刷新汇率", Dock = DockStyle.Right, Visible = false, TabStop = false
            };
            _btnRate.Click += (s2, e2) => { CurrencyRates.RefreshAsync(); UpdateRateUi(); };
            _lblRate = new Label
            {
                Dock = DockStyle.Right, Width = 84, TextAlign = ContentAlignment.MiddleRight,
                Font = Theme.F(9f), ForeColor = Theme.Sub, Visible = false, Text = ""
            };
            chipRow.Controls.Add(_chips);
            chipRow.Controls.Add(_lblRate);
            chipRow.Controls.Add(_btnRate);
            _chips.Selected = 0;
            _chips.Changed += idx => ApplyGroup(idx);

            // ---- 左右两栏（双向）----
            _conv = new Panel { Dock = DockStyle.Top, Height = 126, BackColor = Theme.CardBg };
            _paneA = MakePane(_conv, "源数值（可直接改）", out _txtA, out _cbA);
            _paneB = MakePane(_conv, "目标数值（可直接改）", out _txtB, out _cbB);
            // v1.5.30（用户：这个框加大到同左右两侧等高，常用件、方便选择）：⇄ 拉成与两行等高的大按钮
            // v1.5.31（用户：方格再加宽一些、中间双箭头加大并高清）：换成矢量自绘按钮，宽 68、与两行等高
            _swap = new SwapButton { Width = 68, Height = 82 };
            _swap.Click += (s, e) => SwapUnits();
            _conv.Controls.Add(_swap);
            _conv.Resize += (s, e) => LayoutConv();

            _grid = new UnitGridBox { Dock = DockStyle.Fill, BackColor = Theme.CardBg };
            _grid.RowClicked += i =>
            {
                if (i < 0 || _group == null || i >= _group.Units.Count) return;
                _iB = i;
                _sync = true; _cbB.SelectedIndex = i; _sync = false;
                Recalc();
            };

            card.Controls.Add(_grid);
            card.Controls.Add(_conv);
            card.Controls.Add(chipRow);
            Action layoutChips = () =>
            {
                int avail = chipRow.ClientSize.Width;
                if (_btnRate.Visible) avail -= _btnRate.Width + 8;
                if (_lblRate.Visible) avail -= _lblRate.Width + 8;
                int need = _chips.MeasureHeight(avail);
                if (chipRow.Height != need) chipRow.Height = need;
            };
            chipRow.Resize += (s4, e4) => { layoutChips(); };
            _chipLayout = layoutChips;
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

        private Panel MakePane(Panel host, string caption, out PlainBox txt, out ComboBox cb)
        {
            var pane = new Panel { BackColor = Theme.CardBg };
            var lab = new Label { Text = caption, Left = 2, Top = 0, AutoSize = true, Font = Theme.F(9.3f, FontStyle.Bold), ForeColor = Theme.Sub };
            txt = new PlainBox
            {
                BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Left, BackColor = Theme.CardBg, ForeColor = Theme.Ink
            };
            var fa = RoundInputs.WrapField(txt, new Rectangle(0, 20, 240, 36));
            cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            Theme.StyleCombo(cb);
            // v1.5.31（用户：单位格高度调高，和目标数值一样高）：单位选择框与上面数值框同高（36）
            var fb = RoundInputs.WrapField(cb, new Rectangle(0, 66, 240, 36));
            pane.Controls.Add(lab); pane.Controls.Add(fa); pane.Controls.Add(fb);
            pane.Tag = new object[] { fa, fb, lab };
            host.Controls.Add(pane);
            return pane;
        }

        private void LayoutConv()
        {
            if (_conv == null || _paneA == null || _paneB == null) return;
            const int mid = 136;      // v1.5.31：给 68 宽的 ⇄ 留出左右边距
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
            if (_swap != null) _swap.Bounds = new Rectangle((_conv.Width - _swap.Width) / 2, 20, 68, 82);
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
            int n = _group.Units.Count;
            _iA = 0;
            _iB = Math.Max(0, Math.Min(n - 1, _group.DefRight));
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

        private bool IsCurrency
        {
            get { return _group != null && _group.Name == "货币"; }
        }

        private void UpdateRateUi()
        {
            if (_btnRate == null || _lblRate == null) return;
            bool cur = IsCurrency;
            _btnRate.Visible = cur;
            _lblRate.Visible = cur;
            if (!cur) return;
            _btnRate.Enabled = !CurrencyRates.Busy;
            _btnRate.Text = CurrencyRates.Busy ? "刷新中…" : "刷新汇率";
            // v1.6.3：整句「汇率时间 2026-12-23 19:01」占掉 150+ px，全都在挤分类那一行；
            // 改成 "12-23 19:01"（过期再加两个字），年份对汇率时效判断没意义。
            string t;
            if (CurrencyRates.Stamp == DateTime.MinValue) t = "汇率未获取";
            else
            {
                t = CurrencyRates.Stamp.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
                if ((DateTime.Now - CurrencyRates.Stamp).TotalHours >= 24) t += " 过期";
            }
            if (!string.IsNullOrEmpty(CurrencyRates.LastError) && !CurrencyRates.HasData) t = "汇率未获取";
            _lblRate.Text = t;
            if (_chipLayout != null) _chipLayout();
            _lblRate.ForeColor = (CurrencyRates.Stamp == DateTime.MinValue) ? Theme.Ink3 : Theme.Sub;
        }

        private void OnRatesUpdated()
        {
            try
            {
                if (InvokeRequired) { BeginInvoke((Action)OnRatesUpdated); return; }
                RebuildCurrencyGroup();
                UpdateRateUi();
            }
            catch { }
        }

        /// <summary>把「货币」分组的币种/系数按当前汇率重建；正在看货币页时同步刷新下拉与数值。</summary>
        private void RebuildCurrencyGroup()
        {
            try
            {
                var g = Groups.Length > 0 ? Groups[Groups.Length - 1] : null;
                if (g == null || g.Name != "货币") return;
                var fresh = CurrencyRates.BuildGroup();
                g.Units.Clear();
                g.Units.AddRange(fresh.Units);
                if (IsCurrency)
                {
                    FillUnits();
                    SetDefaultPair();
                    Recalc();
                }
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) CurrencyRates.Updated -= OnRatesUpdated;
            base.Dispose(disposing);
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
        private readonly int[] _left, _widths, _tops;
        private int _hover = -1;
        private int _sel;
        private int _rows = 1;
        public event Action<int> Changed;

        // v1.6.3 修（用户：右边改小，最小化时左边不要换行）：缝 8→6、内边距 26→20，
        // 13 个分类在 960 宽下必须排成一行，不再掉到第二行把首行撑成 76px。
        private const int ChipH = 30, GapX = 6, GapY = 6, ChipPad = 20;

        public UnitChipBar(UnitTab.G[] groups)
        {
            _names = new string[groups.Length];
            _left = new int[groups.Length];
            _widths = new int[groups.Length];
            _tops = new int[groups.Length];
            for (int i = 0; i < groups.Length; i++) _names[i] = groups[i].Name;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            Cursor = Cursors.Hand;
        }

        public int Selected
        {
            get { return _sel; }
            set { if (value >= 0 && value < _names.Length) { _sel = value; Invalidate(); } }
        }

        /// <summary>当前排布需要的高度（1 行 40，2 行 76…），父级据此调整自身高度。</summary>
        public int NeededHeight { get { return _rows * ChipH + (_rows - 1) * GapY + 10; } }

        /// <summary>v1.6.0：类别变多（13 类），按宽度自动换行，不再一条排不下就溢出。</summary>
        private int Arrange(int width, Graphics g)
        {
            int x = 0, y = 5, rows = 1;
            var f = Theme.F(10f, FontStyle.Bold);   // 共享字体，不 Dispose
            {
                for (int i = 0; i < _names.Length; i++)
                {
                    int w = (g == null ? Math.Max(40, _names[i].Length * 12 + ChipPad)
                                       : TextRenderer.MeasureText(g, _names[i], f, Size.Empty, TextFormatFlags.NoPadding).Width + ChipPad);
                    if (x > 0 && x + w > width - 2) { x = 0; y += ChipH + GapY; rows++; }
                    _left[i] = x; _widths[i] = w; _tops[i] = y;
                    x += w + GapX;
                }
            }
            return rows;
        }

        /// <summary>给定可用宽度时需要的控件高度（父级据此调高，避免第二行被裁）。</summary>
        public int MeasureHeight(int width)
        {
            int rows;
            if (width <= 0) rows = 1;
            else
            {
                try
                {
                    using (var g = CreateGraphics()) rows = Arrange(width, g);
                }
                catch { rows = 1; }
            }
            return rows * ChipH + (rows - 1) * GapY + 10;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            Arrange(Width, g);
            var f = Theme.F(10f, FontStyle.Bold);   // 共享字体，不 Dispose
            var fn = Theme.F(10f);   // 共享字体，不 Dispose
            {
                for (int i = 0; i < _names.Length; i++)
                {
                    bool sel = i == _sel;
                    var rect = new RectangleF(_left[i] + 0.5f, _tops[i] + 0.5f, _widths[i] - 1, ChipH - 1);
                    using (var path = Glyph.RoundedRect(rect, Theme.RadiusControl))
                    {
                        using (var bb = new SolidBrush(sel ? Theme.Teal : (i == _hover ? Theme.HoverFill : Theme.CardBg)))
                            g.FillPath(bb, path);
                        using (var pen = new Pen(sel ? Theme.TealDark : (i == _hover ? Theme.CardLineStrong : Theme.CardLine), 1f))
                            g.DrawPath(pen, path);
                    }
                    TextInk.DrawCentered(g, _names[i], sel ? f : fn,
                        new Rectangle(_left[i], _tops[i], _widths[i], ChipH), sel ? Color.White : Theme.Ink);
                }
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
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
            for (int i = 0; i < _names.Length; i++)
                if (x >= _left[i] && x < _left[i] + _widths[i] && y >= _tops[i] && y < _tops[i] + ChipH) return i;
            return -1;
        }
    }

    /// <summary>换算结果表：表头一格 + 每行三块（单位 / 符号 / 数值），块间留缝、圆角跟随主题；点行复制数值。</summary>
    internal class UnitGridBox : Control
    {
        internal struct Cell { public string Cn, Sym, Val; public bool Input, Target; }

        private List<Cell> _cells = new List<Cell>();
        private int _hover = -1;
        /// <summary>点击某一行：把右栏切到该单位（数值已复制到剪贴板）。</summary>
        public event Action<int> RowClicked;

        private const int Gap = 5, HeadH = 36, RowH = 36;   // v1.5.30：与上排输入框同高（36），上下协调
        // v1.6.1（用户：货币 30 项无法下拉）：补滚动窗口 + 全站 6px 淡入淡出细条（与钢丝螺套页同一套）
        private const int BarW = 6, BarPad = 4, MaxAlpha = 170, IdleTicks = 32;
        private int _top, _alpha, _idle;
        private bool _dragBar, _barHover;
        private int _dragY0, _dragTop0;
        private readonly Timer _timer;

        public List<Cell> Cells
        {
            get { return _cells; }
            set
            {
                _cells = value ?? new List<Cell>();
                _hover = -1;
                // 重算（每次输入都会触发）不重置滚动位置与细条，只把窗口夹回范围内
                if (_top > MaxTop) _top = MaxTop;
                if (_top < 0) _top = 0;
                Invalidate();
            }
        }

        public UnitGridBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            _timer = new Timer { Interval = 50 };
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
        }

        /// <summary>右侧细条车道：始终留出，避免「行多/行少」时列宽来回跳。</summary>
        private int Lane { get { return BarW + BarPad + 3; } }
        private int BodyTop { get { return HeadH + Gap; } }
        private int ViewRows
        {
            get
            {
                int h = Height - BodyTop - 2;
                return Math.Max(1, (h + Gap) / (RowH + Gap));
            }
        }
        private int MaxTop { get { return Math.Max(0, _cells.Count - ViewRows); } }

        private void Clamp() { if (_top > MaxTop) _top = MaxTop; if (_top < 0) _top = 0; }

        private void ShowBar() { _alpha = MaxAlpha; _idle = 0; Invalidate(); }

        private void Tick()
        {
            if (_barHover || _dragBar) { _alpha = MaxAlpha; _idle = 0; return; }
            if (_alpha >= MaxAlpha) { if (++_idle < IdleTicks) return; _idle = 0; }
            if (_alpha <= 0) return;
            _alpha = Math.Max(0, _alpha - 18);
            Invalidate(new Rectangle(Math.Max(0, Width - BarW - BarPad - 4), 0, BarW + BarPad + 4, Height));
        }

        private int ColW(int i)
        {
            int avail = Math.Max(300, Width - Lane);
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

        private int _sel = -1;   // 点击选中的行（主题青实底）
        private int RowY(int i) => BodyTop + (i - _top) * (RowH + Gap);

        /// <summary>换类别时回到顶部并清掉选中（Cells 重算本身不动滚动位置）。</summary>
        public void ResetView()
        {
            _top = 0; _sel = -1; _hover = -1; _alpha = 0;
            Invalidate();
        }

        /// <summary>CI 取证用：滚到最后一屏并让细条显形（核对 30 项货币能下拉）。</summary>
        public void DebugScrollToEnd()
        {
            _top = MaxTop;
            ShowBar();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.CardBg);

            int rad = Theme.RadiusControl;
            string[] heads = { "单位", "符号", "换算值" };

            var fh = Theme.F(9.9f, FontStyle.Bold);
            var fb = Theme.F(10.2f, FontStyle.Bold);
            var fr = Theme.F(10.2f);
            using (var bh = new SolidBrush(Theme.Ink2))
            using (var bb = new SolidBrush(Theme.Ink))
            using (var br = new SolidBrush(Theme.Ink2))
            using (var bsel = new SolidBrush(Theme.CardBg))
            {
                for (int c = 0; c < 3; c++)
                {
                    var r = new Rectangle(ColX(c), 0, ColW(c), HeadH);
                    Block(g, r, Theme.ColHeadBg, Theme.CardLine, rad);
                    var hr = new Rectangle(r.X + 12, r.Y, Math.Max(8, r.Width - 24), r.Height);
                    TextInk.DrawCentered(g, heads[c], fh, hr, Theme.Ink2, c == 2 ? TextInk.Align.Right : TextInk.Align.Left);
                }

                // v1.6.1：数据区只画窗口内这几行（表头固定不滚），并裁掉溢出部分
                Clamp();
                var bodyState = g.Save();
                g.SetClip(new Rectangle(0, BodyTop, Math.Max(1, Width), Math.Max(1, Height - BodyTop)));
                int viewRows = ViewRows;
                for (int k = 0; k < viewRows; k++)
                {
                    int i = _top + k;
                    if (i >= _cells.Count) break;
                    var cell = _cells[i];
                    bool sel = i == _sel;          // v1.5.32（用户：选中时要遵循规范填充色）
                    bool hov = !sel && i == _hover;
                    for (int c = 0; c < 3; c++)
                    {
                        var r = new Rectangle(ColX(c), RowY(i), ColW(c), RowH);
                        Block(g, r,
                              sel ? Theme.Teal : (hov ? Theme.HoverFill : Theme.CardBg),
                              sel ? Theme.TealDark : (hov ? Theme.CardLineStrong : Theme.CardLine), rad);
                        string txt = c == 0 ? cell.Cn : c == 1 ? cell.Sym : cell.Val;
                        if (c == 0 && cell.Input) txt = "● " + txt;      // 源单位加圆点标记
                        else if (c == 0 && cell.Target) txt = "◇ " + txt;  // 目标单位加菱形标记
                        var cr = new Rectangle(r.X + 12, r.Y, Math.Max(8, r.Width - 24), r.Height);
                        Color fg = sel ? Color.White
                                  : (c == 0 ? Theme.Ink : (c == 1 ? Theme.Ink2 : ((cell.Input || cell.Target) ? Theme.TealDark : Theme.Ink)));
                        TextInk.DrawCentered(g, txt, c == 0 ? fb : fr, cr, fg, c == 2 ? TextInk.Align.Right : TextInk.Align.Left);
                    }
                }
                g.Restore(bodyState);
            }

            // v1.6.1：右侧 6px 淡入淡出细条（滚轮/拖条/悬停都会显形，与钢丝螺套页同一套）
            if (_alpha > 0 && MaxTop > 0)
            {
                int track = Math.Max(1, Height - BodyTop - 8);
                int thumb = Math.Max(36, (int)Math.Round(track * (double)ViewRows / Math.Max(1, _cells.Count)));
                int span = Math.Max(1, track - thumb);
                int pos = (int)Math.Round(span * (_top / (double)MaxTop));
                pos = Math.Max(0, Math.Min(span, pos));
                var bar = new RectangleF(Width - BarW - BarPad, BodyTop + 4 + pos, BarW, thumb);
                int rr = Theme.CornerRadius > 0 ? 3 : 0;
                g.SmoothingMode = rr > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
                using (var b = new SolidBrush(Color.FromArgb(_alpha, Theme.Weak)))
                {
                    if (rr > 0) using (var p = Glyph.RoundedRect(bar, rr)) g.FillPath(b, p);
                    else g.FillRectangle(b, bar);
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
            if (_dragBar)
            {
                int track = Math.Max(1, Height - BodyTop - 8);
                int thumb = Math.Max(36, (int)Math.Round(track * (double)ViewRows / Math.Max(1, _cells.Count)));
                int span = Math.Max(1, track - thumb);
                int dy = Cursor.Position.Y - _dragY0;
                int want = _dragTop0 + (int)Math.Round(MaxTop * (double)dy / span);
                _top = Math.Max(0, Math.Min(MaxTop, want));
                Invalidate();
                return;
            }
            bool bh = MaxTop > 0 && e.X >= Width - (BarW + BarPad + 4);
            if (bh != _barHover) { _barHover = bh; if (bh) ShowBar(); }
            int idx = HitRow(e.Y);
            if (idx != _hover)
            {
                _hover = idx;
                Cursor = bh ? Cursors.Default : (idx >= 0 ? Cursors.Hand : Cursors.Default);
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _barHover = false;
            if (_hover != -1) { _hover = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (MaxTop > 0 && e.X >= Width - (BarW + BarPad + 4))
            {
                _dragBar = true; _dragY0 = Cursor.Position.Y; _dragTop0 = _top; ShowBar();
                return;
            }
            int idx = HitRow(e.Y);
            if (idx < 0) return;
            if (_sel != idx) { _sel = idx; Invalidate(); }
            try
            {
                // v1.5.30（用户：提示词遮挡，换到顶部“工具箱”三个字后面，统一位置）：
                // 不再在表格右上角自绘提示，统一走全局头条提示
                Theme.CopyText(_cells[idx].Val, this);
            }
            catch { }
            var rc = RowClicked;
            if (rc != null) { try { rc(idx); } catch { } }
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragBar = false; ShowBar(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxTop <= 0) return;
            _top += e.Delta > 0 ? -3 : 3;
            Clamp();
            ShowBar();
            Invalidate();
        }

        /// <summary>v1.6.8 CI：第 idx 行的屏幕矩形（真实点击复制单元格用）。</summary>
        public Rectangle CellScreenRect(int idx)
        {
            int i = idx - _top;
            if (i < 0 || i >= ViewRows) return Rectangle.Empty;
            return RectangleToScreen(new Rectangle(10, RowY(idx), Math.Max(40, Width - 20), RowH));
        }

        private int HitRow(int y)
        {
            if (y < BodyTop) return -1;
            int i = (y - BodyTop) / (RowH + Gap);
            if (i < 0 || i >= ViewRows) return -1;
            if ((y - BodyTop) % (RowH + Gap) >= RowH) return -1;
            int idx = _top + i;
            return idx >= 0 && idx < _cells.Count ? idx : -1;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null) { _timer.Stop(); _timer.Dispose(); }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// v1.6.3（用户：刷新汇率改成常规的小格子，和左边「货币」「角度」那种一样大）：
    /// 与 UnitChipBar 的分类 chip 共用一套度量 —— 30 高、10pt 粗体、同一根发丝边、同一圆角，
    /// 只在行内右端占一格。控件本身撑满行高（40），胶囊垂直居中，所以与左侧 chip 同顶同底。
    /// </summary>
    internal class UnitMiniChip : Control
    {
        private const int ChipH = 30, PadX = 20, SidePad = 4;
        private string _text = "";
        private bool _hover;

        public override string Text
        {
            get { return _text; }
            set { _text = value ?? ""; AutoWidth(); Invalidate(); }
        }

        public UnitMiniChip()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            Cursor = Cursors.Hand;
            AutoWidth();
        }

        private void AutoWidth()
        {
            var f = Theme.F(10f, FontStyle.Bold);   // 共享字体，不 Dispose
                Width = TextRenderer.MeasureText(_text, f, Size.Empty, TextFormatFlags.NoPadding).Width
                        + PadX + SidePad * 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            int top = (Height - ChipH) / 2;
            var rect = new RectangleF(SidePad + 0.5f, top + 0.5f, Width - SidePad * 2 - 1, ChipH - 1);
            using (var path = Glyph.RoundedRect(rect, Theme.RadiusControl))
            {
                using (var bb = new SolidBrush(Enabled && _hover ? Theme.HoverFill : Theme.CardBg))
                    g.FillPath(bb, path);
                using (var pen = new Pen(Enabled && _hover ? Theme.CardLineStrong : Theme.CardLine, 1f))
                    g.DrawPath(pen, path);
            }
            var f = Theme.F(10f, FontStyle.Bold);   // 共享字体，不 Dispose
                TextInk.DrawCentered(g, _text, f,
                    new Rectangle(SidePad, top, Width - SidePad * 2, ChipH),
                    Enabled ? Theme.Ink : Theme.Ink3);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (Enabled) { _hover = true; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover) { _hover = false; Invalidate(); }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }
}
