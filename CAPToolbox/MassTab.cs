using System;
using System.Collections.Generic;
using System.Drawing;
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
        private TextBox txtDensity, txtQty, txtPrice, txtSpec;
        private Button btnCustomMat, btnRecognize;
        private readonly List<TextBox> _dimBoxes = new List<TextBox>();
        private readonly List<ComboBox> _dimUnits = new List<ComboBox>();
        private readonly List<Label> _dimLabels = new List<Label>();
        private Panel dimHost;
        private MassShapeBox diagram;
        private Label lblVol, lblKg, lblAmount;

        private int _shape;
        private bool _sync;

        private static readonly string[] ShapeNames = { "长方体", "圆柱体", "圆柱管", "球体", "圆锥体", "圆环（圆环体）" };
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

        public MassTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.White;
            BuildUi();
            RebuildDimRows();
            Recalc();
        }

        private void BuildUi()
        {
            // ============ 左：表单（固定 472，可滚动） ============
            var left = new Panel { Dock = DockStyle.Left, Width = 472, BackColor = Color.White, AutoScroll = true };
            int y = 16;

            var title = new Label { Text = "物体质量计算", Left = 26, Top = y, AutoSize = true, Font = Theme.F(15f, FontStyle.Bold), ForeColor = Theme.Ink };
            var tico = new PictureBox { Left = 0, Top = y - 2, Width = 30, Height = 30, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(GlyphKind.Cube, Theme.Ink, 30, 1.6f) };
            left.Controls.Add(tico); left.Controls.Add(title); y += 44;

            // 形状
            y = AddRow(left, y, "形 状：", out var shapeHost, 336);
            cbShape = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(10f), FlatStyle = FlatStyle.Flat };
            cbShape.Items.AddRange(ShapeNames);
            cbShape.SelectedIndex = 0;
            cbShape.SelectedIndexChanged += (s, e) => { _shape = cbShape.SelectedIndex; diagram.Shape = _shape; RebuildDimRows(); Recalc(); };
            shapeHost.Controls.Add(cbShape);

            // 材质 + 铅笔
            y = AddRow(left, y, "材 质：", out var matHost, 336);
            cbMat = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(9.4f), FlatStyle = FlatStyle.Flat };
            foreach (var m in MaterialData.All) cbMat.Items.Add(m.Group + " ｜ " + m.Name + "（" + FmtD(m.Density) + "）");
            cbMat.SelectedIndex = 0;
            cbMat.SelectedIndexChanged += (s, e) =>
            {
                if (_sync) return;
                var m = MaterialData.All[cbMat.SelectedIndex];
                _sync = true; txtDensity.Text = FmtD(m.Density); _sync = false;
                Recalc();
            };
            btnCustomMat = new Button { Text = "✎", Dock = DockStyle.Right, Width = 38, FlatStyle = FlatStyle.Flat, Font = Theme.F(11f), BackColor = Color.White };
            btnCustomMat.FlatAppearance.BorderColor = Theme.Line;
            btnCustomMat.Click += (s, e) =>
            {
                cbMat.DropDownStyle = ComboBoxStyle.DropDown;
                cbMat.Focus();
                Theme.CopyText("可直接在材质框输入自定义名称，密度在下方填写", this);
            };
            matHost.Controls.Add(cbMat); matHost.Controls.Add(btnCustomMat);

            // 密度 + 单位
            y = AddRow(left, y, "密 度：", out var denHost, 336);
            txtDensity = new TextBox { Dock = DockStyle.Fill, Text = "7.85", Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            cbDenUnit = new ComboBox { Dock = DockStyle.Right, Width = 104, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(9.4f), FlatStyle = FlatStyle.Flat };
            cbDenUnit.Items.AddRange(new object[] { "g/cm³", "kg/m³" });
            cbDenUnit.SelectedIndex = 0;
            cbDenUnit.SelectedIndexChanged += (s, e) => Recalc();
            txtDensity.TextChanged += (s, e) => Recalc();
            denHost.Controls.Add(txtDensity); denHost.Controls.Add(cbDenUnit);

            // 数量
            y = AddRow(left, y, "数 量：", out var qtyHost, 336);
            txtQty = new TextBox { Dock = DockStyle.Fill, Text = "1", Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            var qtyUnit = new Label { Text = "件", Dock = DockStyle.Right, Width = 34, TextAlign = ContentAlignment.MiddleRight, Font = Theme.F(10f), ForeColor = Theme.Ink };
            txtQty.TextChanged += (s, e) => Recalc();
            qtyHost.Controls.Add(txtQty); qtyHost.Controls.Add(qtyUnit);

            // 单价 + 单位
            y = AddRow(left, y, "单 价：", out var priceHost, 336);
            txtPrice = new TextBox { Dock = DockStyle.Fill, Text = "8.50", Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            cbPriceUnit = new ComboBox { Dock = DockStyle.Right, Width = 104, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(9.4f), FlatStyle = FlatStyle.Flat };
            cbPriceUnit.Items.AddRange(new object[] { "元/kg", "元/件" });
            cbPriceUnit.SelectedIndex = 0;
            cbPriceUnit.SelectedIndexChanged += (s, e) => Recalc();
            txtPrice.TextChanged += (s, e) => Recalc();
            priceHost.Controls.Add(txtPrice); priceHost.Controls.Add(cbPriceUnit);

            // 识别
            y += 4;
            y = AddRow(left, y, "识 别：", out var specHost, 336);
            txtSpec = new TextBox { Dock = DockStyle.Fill, Font = Theme.F(9.8f), BorderStyle = BorderStyle.FixedSingle };
            SetCue(txtSpec, "输入尺寸自动识别，如：200*135*20");
            btnRecognize = new Button { Text = "识别", Dock = DockStyle.Right, Width = 56, FlatStyle = FlatStyle.Flat, Font = Theme.F(9.4f), BackColor = Theme.Teal, ForeColor = Color.White };
            btnRecognize.FlatAppearance.BorderSize = 0;
            btnRecognize.Click += (s, e) => ParseSpec(true);
            txtSpec.KeyDown += (s, e) => { if (e.KeyCode == System.Windows.Forms.Keys.Enter) ParseSpec(true); };
            specHost.Controls.Add(txtSpec); specHost.Controls.Add(btnRecognize);

            // 动态尺寸行
            y += 8;
            dimHost = new Panel { Left = 26, Top = y, Width = 420, Height = 200 };
            left.Controls.Add(dimHost);

            // ============ 分隔线 ============
            var vline = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Theme.Line };

            // ============ 右：结果 ============
            var right = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            var resultRow = new Panel { Dock = DockStyle.Bottom, Height = 118, BackColor = Color.White };
            var kgGroup = MakeBigNumber("质量", out lblKg);
            var div = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Theme.Line };
            var amtGroup = MakeBigNumber("金额", out lblAmount);
            var copyAll = new Button { Text = "复制全部", Dock = DockStyle.Right, Width = 96, Height = 32, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            Theme.StyleButton(copyAll, false);
            copyAll.Click += (s, e) => CopyAll();
            resultRow.Controls.Add(copyAll);
            resultRow.Controls.Add(amtGroup);
            resultRow.Controls.Add(div);
            resultRow.Controls.Add(kgGroup);

            var rightTitle = new Label { Dock = DockStyle.Top, Height = 40, Text = "质量计算", TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, 0, 26, 0), Font = Theme.F(17f, FontStyle.Bold), ForeColor = Theme.Ink };

            var diagramHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            diagram = new MassShapeBox { Dock = DockStyle.Fill, Shape = 0, BackColor = Color.White };
            lblVol = new Label { AutoSize = true, Font = new Font("Georgia", 13f, FontStyle.Italic), ForeColor = Color.FromArgb(0x2B, 0x33, 0x38), Text = "V = 1008 cm³" };
            diagramHost.Controls.Add(diagram);
            diagramHost.Controls.Add(lblVol);
            diagramHost.Resize += (s, e) => { lblVol.Location = new Point(diagramHost.Width - 230, diagramHost.Height - 44); };

            right.Controls.Add(diagramHost);
            right.Controls.Add(resultRow);
            right.Controls.Add(rightTitle);

            Controls.Add(right);
            Controls.Add(vline);
            Controls.Add(left);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, string lp);
        private const int EM_SETCUEBANNER = 0x1501;
        private static void SetCue(TextBox tb, string cue) => SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, cue);

        // 左表单行：标签 + 控件宿主（宽 250）；返回下一 y
        private int AddRow(Control parent, int y, string label, out Panel host, int hostWidth)
        {
            var l = new Label { Left = 26, Top = y + 5, Width = 78, Height = 28, Text = label, Font = Theme.F(10.5f), ForeColor = Theme.Ink, TextAlign = ContentAlignment.MiddleLeft };
            host = new Panel { Left = 110, Top = y, Width = hostWidth, Height = 34 };
            parent.Controls.Add(l); parent.Controls.Add(host);
            return y + 42;
        }

        private Panel MakeBigNumber(string caption, out Label valueLabel)
        {
            var p = new Panel { Dock = DockStyle.Fill, Cursor = Cursors.Hand };
            var cap = new Label { Dock = DockStyle.Top, Height = 22, Text = caption, TextAlign = ContentAlignment.MiddleCenter, Font = Theme.F(9.5f), ForeColor = Theme.Sub };
            var vl = new Label
            {
                Text = "0.00", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.F(34f, FontStyle.Regular), ForeColor = Theme.Teal,
                Padding = new Padding(0, 0, 0, 6)
            };
            // 下划线
            var underline = new Panel { Dock = DockStyle.Bottom, Height = 3, BackColor = Theme.Teal, Margin = new Padding(40, 0, 40, 0) };
            var unit = new Label { Dock = DockStyle.Bottom, Height = 24, Text = caption == "质量" ? "kg" : "元", TextAlign = ContentAlignment.MiddleCenter, Font = Theme.F(13f), ForeColor = Color.FromArgb(0x4A, 0x55, 0x5C) };
            p.Controls.Add(vl); p.Controls.Add(cap); p.Controls.Add(unit); p.Controls.Add(underline);
            p.Click += (s, e) => Theme.CopyText(vl.Text, this);
            vl.Click += (s, e) => Theme.CopyText(vl.Text, this);
            valueLabel = vl;
            return p;
        }

        // ---------------- 动态尺寸行 ----------------
        private void RebuildDimRows()
        {
            _dimBoxes.Clear(); _dimUnits.Clear(); _dimLabels.Clear();
            dimHost.Controls.Clear();
            string[] names = KeyNames[_shape];
            string[] keys = Keys[_shape];
            string[] defs = Defaults[_shape];
            for (int i = 0; i < names.Length; i++)
            {
                int top = i * 42;
                var lab = new Label { Left = 0, Top = top + 5, Width = 78, Height = 28, Text = names[i], Font = Theme.F(10.5f), ForeColor = Theme.Ink, TextAlign = ContentAlignment.MiddleLeft };
                var tb = new TextBox { Left = 84, Top = top + 2, Width = 238, Height = 28, Text = defs[i], Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
                var cb = new ComboBox { Left = 330, Top = top + 2, Width = 90, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(9.4f), FlatStyle = FlatStyle.Flat };
                cb.Items.AddRange(UnitNames);
                cb.SelectedIndex = 0;
                tb.TextChanged += (s, e) => Recalc();
                cb.SelectedIndexChanged += (s, e) => Recalc();
                dimHost.Controls.Add(lab); dimHost.Controls.Add(tb); dimHost.Controls.Add(cb);
                _dimLabels.Add(lab); _dimBoxes.Add(tb); _dimUnits.Add(cb);
            }
            dimHost.Height = names.Length * 42 + 6;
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
            decimal amount = cbPriceUnit.SelectedIndex == 1
                ? Math.Round(qty * price, 2, MidpointRounding.AwayFromZero)
                : Math.Round(totalKg * price, 2, MidpointRounding.AwayFromZero);

            lblVol.Text = "V = " + volCm3.ToString("0.##", CultureInfo.InvariantCulture) + " cm³";
            lblKg.Text = totalKg.ToString("F2", CultureInfo.InvariantCulture);
            lblAmount.Text = amount.ToString("F2", CultureInfo.InvariantCulture);
        }

        private void CopyAll()
        {
            string s = string.Format(CultureInfo.InvariantCulture,
                "【质量计算】{0}\r\n尺寸：{1}\r\n体积：{2}\r\n材质：{3}（密度 {4} {5}）\r\n数量：{6} 件；单价：{7} {8}\r\n总质量：{9} kg；总金额：{10} 元",
                ShapeNames[_shape],
                string.Join("，", Keys[_shape].Select((k, i) => k + "=" + _dimBoxes[i].Text.Trim() + _dimUnits[i].SelectedItem)),
                lblVol.Text,
                cbMat.SelectedItem, txtDensity.Text, cbDenUnit.SelectedItem, txtQty.Text, txtPrice.Text, cbPriceUnit.SelectedItem,
                lblKg.Text, lblAmount.Text);
            Theme.CopyText(s, this);
        }
    }
}
