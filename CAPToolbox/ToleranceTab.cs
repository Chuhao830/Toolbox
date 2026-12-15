using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>公差查询：① 极限偏差（左参数卡 + 蜂窝公差带图 + 大结果）② 配合公差（分数矩阵 + 右结果栏）。</summary>
    public class ToleranceTab : UserControl
    {
        private static readonly int[] Grades = { 5, 6, 7, 8, 9, 10, 11, 12 };

        // 极限偏差
        private ComboBox cbBasis, cbLetter, cbGrade;
        private TextBox txtSize;
        private BandMapBox _map;
        private Label lblCode, lblUp, lblDn, lblDetail;
        private TipBar _tipLim;
        private Panel _lim;
        private bool _hole;

        // 配合
        private RadioButton rbHole, rbShaft;
        private TextBox txtFitSize;
        private DataGridView fitGrid;
        private FitZoneBar _zone;
        private Label lblFitCode, lblFitHole, lblFitShaft, lblFitClear, lblFitKind, lblFitDetail;
        private TipBar _tipFit;
        private Panel _fit;
        private int _fitRow = 1, _fitCol = 7; // 默认 H7/f6

        // 配合矩阵行定义（定稿效果图：行孔等级 + 该行推荐轴等级 + 存在列 + 优先列）
        private class FitRowDef
        {
            public string Hole; public int HG, SG; public string Start;
            public HashSet<string> Cells; public HashSet<string> Pref;
            public FitRowDef(string h, int hg, int sg, string start, string[] cells, string[] pref)
            { Hole = h; HG = hg; SG = sg; Start = start; Cells = new HashSet<string>(cells); Pref = new HashSet<string>(pref); }
        }
        private static readonly string[] FitLetters = { "a", "b", "c", "d", "e", "f", "g", "h", "js", "k", "m", "n", "p", "r", "s", "t", "u", "v", "x" };
        private static readonly FitRowDef[] FitRows =
        {
            new FitRowDef("H6", 6, 5, "f", new[]{"f","g","h","js","k","m","n","p","r","s","t"}, new string[0]),
            new FitRowDef("H7", 7, 6, "f", new[]{"f","g","h","js","k","m","n","p","r","s","t","u","v","x"}, new[]{"g","h","k","n","p","s","u"}),
            new FitRowDef("H8", 8, 7, "e", new[]{"e","f","g","h","js","k","m","n","p","r","s","t","u"}, new[]{"f","h"}),
            new FitRowDef("H9", 9, 9, "c", new[]{"c","d","e","f","h"}, new[]{"d","h"}),
            new FitRowDef("H10",10,10,"c", new[]{"c","d","e","f","h"}, new[]{"d"}),
            new FitRowDef("H11",11,11,"a", new[]{"a","b","c","d","h"}, new[]{"c","h"}),
            new FitRowDef("H12",12,12,"b", new[]{"b","c","d","e","f","g","h"}, new[]{"c","h"}),
        };

        public ToleranceTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.White;
            BuildUi();
            RefreshMap();
            ComputeLimit();
            RefreshFitGrid();
            ComputeFit();
        }

        private void BuildUi()
        {
            // ===== 顶部模式切换条 =====
            var modeBar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.White };
            var btnLim = new Button { Text = "极限偏差", Left = 20, Top = 6, Width = 110, Height = 32, FlatStyle = FlatStyle.Flat, Font = Theme.F(11f, FontStyle.Bold), Cursor = Cursors.Hand };
            var btnFit = new Button { Text = "配合公差", Left = 132, Top = 6, Width = 110, Height = 32, FlatStyle = FlatStyle.Flat, Font = Theme.F(11f), Cursor = Cursors.Hand };
            btnLim.FlatAppearance.BorderSize = 0; btnFit.FlatAppearance.BorderSize = 0;
            btnLim.Click += (s, e) => SetMode(false, btnLim, btnFit);
            btnFit.Click += (s, e) => SetMode(true, btnLim, btnFit);
            modeBar.Controls.Add(btnLim); modeBar.Controls.Add(btnFit);
            var modeHint = new Label { Text = "依据 GB/T 1800.1-2020 / ISO 286-1，单位 μm；点击网格中的公差带可联动结果", AutoSize = true, ForeColor = Theme.Sub, Font = Theme.F(8.6f), Left = 256, Top = 14 };
            modeBar.Controls.Add(modeHint);

            BuildLimitView();
            BuildFitView();

            Controls.Add(_fit);
            Controls.Add(_lim);
            Controls.Add(modeBar);
            SetMode(false, btnLim, btnFit);
        }

        private void SetMode(bool fit, Button bFit, Button bLim)
        {
            _lim.Visible = !fit;
            _fit.Visible = fit;
            if (fit)
            {
                bFit.ForeColor = Theme.TealDark; bFit.Font = Theme.F(11f, FontStyle.Bold);
                bLim.ForeColor = Theme.Weak; bLim.Font = Theme.F(11f);
                bFit.BackColor = Theme.TealLl; bLim.BackColor = Color.White;
                RefreshFitGrid(); ComputeFit();
            }
            else
            {
                bLim.ForeColor = Theme.TealDark; bLim.Font = Theme.F(11f, FontStyle.Bold);
                bFit.ForeColor = Theme.Weak; bFit.Font = Theme.F(11f);
                bLim.BackColor = Theme.TealLl; bFit.BackColor = Color.White;
                RefreshMap(); ComputeLimit();
            }
        }

        // ================= 极限偏差视图 =================
        private void BuildLimitView()
        {
            _lim = new Panel { Dock = DockStyle.Fill, Visible = true, BackColor = Color.White };

            // 左参数卡
            var left = new Panel { Dock = DockStyle.Left, Width = 252, BackColor = Color.White, Padding = new Padding(14, 12, 10, 12) };
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(0xFB, 0xFE, 0xFE), BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(14) };
            left.Controls.Add(card);

            int y = 12;
            // 查询类型
            var qtype = new ComboBox { Left = 14, Top = y, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(10f, FontStyle.Bold), FlatStyle = FlatStyle.Flat };
            qtype.Items.AddRange(new object[] { "轴偏差查询（小写）", "孔偏差查询（大写）" });
            qtype.SelectedIndex = 0;
            qtype.SelectedIndexChanged += (s, e) => { _hole = qtype.SelectedIndex == 1; FillLetters(); RefreshMap(); ComputeLimit(); };
            card.Controls.Add(qtype); y += 44;

            cbLetter = MakeParamCombo(card, ref y, "基本偏差", new[] { "h" }, 0);
            cbGrade = MakeParamCombo(card, ref y, "公差等级", Grades.Select(g => "IT" + g).ToArray(), 1);
            cbGrade.SelectedIndexChanged += (s, e) => { RefreshMap(); ComputeLimit(); };
            FillLetters(); // 填充全部 28 个轴/孔基本偏差字母并选中 h/H（须在 cbGrade 创建后，避免空引用）
            cbLetter.SelectedIndexChanged += (s, e) => { RefreshMap(); ComputeLimit(); };

            // 公称尺寸
            var lblSize = new Label { Text = "公称尺寸", Left = 14, Top = y + 6, Width = 74, Font = Theme.F(9.6f), ForeColor = Theme.Ink };
            txtSize = new TextBox { Left = 92, Top = y + 2, Width = 96, Text = "100", Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            var lblMm = new Label { Text = "mm", Left = 194, Top = y + 6, AutoSize = true, Font = Theme.F(9.5f), ForeColor = Theme.Sub };
            card.Controls.Add(lblSize); card.Controls.Add(txtSize); card.Controls.Add(lblMm);
            txtSize.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { RefreshMap(); ComputeLimit(); } };
            y += 44;

            // 图例
            var lg1 = new Panel { Left = 14, Top = y, Width = 14, Height = 14, BackColor = Theme.Blue };
            var lt1 = new Label { Text = "常用公差带", Left = 32, Top = y - 1, AutoSize = true, Font = Theme.F(8.8f), ForeColor = Theme.Sub };
            var lg2 = new Panel { Left = 118, Top = y, Width = 14, Height = 14, BackColor = Theme.Green };
            var lt2 = new Label { Text = "优先选用", Left = 136, Top = y - 1, AutoSize = true, Font = Theme.F(8.8f), ForeColor = Theme.Sub };
            card.Controls.Add(lg1); card.Controls.Add(lt1); card.Controls.Add(lg2); card.Controls.Add(lt2);

            // 右主区
            var right = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            // 底部结果卡
            var result = new Panel { Dock = DockStyle.Bottom, Height = 118, BackColor = Theme.TealLl, Padding = new Padding(18, 10, 16, 10) };
            lblCode = new Label { Left = 18, Top = 12, Width = 230, Height = 44, Font = Theme.F(24f, FontStyle.Bold), ForeColor = Color.FromArgb(0x2B, 0x33, 0x38), Text = "" };
            lblUp = new Label { Left = 250, Top = 10, Width = 150, Height = 30, Font = Theme.F(15f, FontStyle.Bold), ForeColor = Theme.UpBlue, Text = "" };
            lblDn = new Label { Left = 250, Top = 42, Width = 150, Height = 30, Font = Theme.F(15f, FontStyle.Bold), ForeColor = Theme.Red, Text = "" };
            lblDetail = new Label { Left = 410, Top = 12, Width = 560, Height = 86, Font = Theme.F(9.2f), ForeColor = Theme.Ink, Text = "" };
            var btnCopy = new Button { Text = "复制结果", Dock = DockStyle.Right, Width = 104, Height = 34, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            Theme.StyleButton(btnCopy, false);
            btnCopy.Click += (s, e) => CopyLimit();
            var copyHost = new Panel { Dock = DockStyle.Right, Width = 116, Padding = new Padding(8, 4, 0, 0) };
            copyHost.Controls.Add(btnCopy);
            result.Controls.Add(lblDetail);
            result.Controls.Add(lblDn);
            result.Controls.Add(lblUp);
            result.Controls.Add(lblCode);
            result.Controls.Add(copyHost);

            // 蜂窝图
            _map = new BandMapBox { Dock = DockStyle.Fill, BackColor = Color.White };
            _map.CellClick += (letter, grade) =>
            {
                cbLetter.SelectedItem = letter;
                int gi = Array.IndexOf(Grades, grade);
                if (gi >= 0) cbGrade.SelectedIndex = gi;
                ComputeLimit();
            };

            right.Controls.Add(_map);
            right.Controls.Add(result);

            _tipLim = new TipBar { Text = "" };

            // 停靠顺序：Fill 先，Left/Bottom 后
            _lim.Controls.Add(right);
            _lim.Controls.Add(left);
            _lim.Controls.Add(_tipLim);
        }

        private ComboBox MakeParamCombo(Control parent, ref int y, string label, string[] items, int sel)
        {
            var l = new Label { Text = label, Left = 14, Top = y + 6, Width = 74, Font = Theme.F(9.6f), ForeColor = Theme.Ink };
            var cb = new ComboBox { Left = 92, Top = y + 2, Width = 122, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(9.8f), FlatStyle = FlatStyle.Flat };
            cb.Items.AddRange(items);
            if (sel >= 0 && sel < cb.Items.Count) cb.SelectedIndex = sel;
            parent.Controls.Add(l); parent.Controls.Add(cb);
            y += 40;
            return cb;
        }

        private void FillLetters()
        {
            string[] letters = _hole ? Tol.HoleLetters : Tol.ShaftLetters;
            string keep = cbLetter.SelectedItem as string;
            cbLetter.Items.Clear();
            cbLetter.Items.AddRange(letters);
            int idx = Array.IndexOf(letters, keep);
            if (idx < 0) idx = Array.IndexOf(letters, _hole ? "H" : "h");
            cbLetter.SelectedIndex = idx >= 0 ? idx : 0;
        }

        private double Nominal()
            => double.TryParse(txtSize.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double v) && v > 0 ? v : 100;

        private void RefreshMap()
        {
            if (_map == null) return;
            _map.Hole = _hole;
            _map.Nominal = Nominal();
            _map.SelectedLetter = cbLetter?.SelectedItem as string;
            int gi = cbGrade?.SelectedIndex ?? 1;
            _map.SelectedGrade = Grades[Math.Max(0, gi)];
            _map.Invalidate();
        }

        private void ComputeLimit()
        {
            if (lblCode == null) return;
            string letter = cbLetter.SelectedItem as string ?? "h";
            int grade = Grades[cbGrade.SelectedIndex < 0 ? 1 : cbGrade.SelectedIndex];
            double d = Nominal();
            var b = Tol.CalcBand(_hole, letter, grade, d);
            string kind = _hole ? "孔" : "轴";
            if (!b.Available)
            {
                lblCode.Text = string.Format(CultureInfo.InvariantCulture, "Φ{0} {1}{2}", d, letter, grade);
                lblUp.Text = "该代号在该尺寸段"; lblDn.Text = "标准未列";
                lblDetail.Text = "请换用其他代号或公差等级（蜂窝图中空白格表示该组合标准未规定）。";
                _tipLim.Text = "Φ" + d + " " + letter + grade + " 在该尺寸段标准未列，请更换代号或等级。";
                return;
            }
            lblCode.Text = string.Format(CultureInfo.InvariantCulture, "Φ{0}  {1}{2}", d, letter, grade);
            lblUp.Text = string.Format(CultureInfo.InvariantCulture, "{0} = {1}", b.UpperName, Tol.FmtUm(b.Upper));
            lblDn.Text = string.Format(CultureInfo.InvariantCulture, "{0} = {1}", b.LowerName, Tol.FmtUm(b.Lower));
            lblDetail.Text = string.Format(CultureInfo.InvariantCulture,
                "最大极限尺寸 {0:F3} mm    最小极限尺寸 {1:F3} mm    公差 IT{2} = {3} μm（{4:F3} mm）\r\n" +
                "上偏差 {5} μm（{6:F3} mm）    下偏差 {7} μm（{8:F3} mm）    依据 GB/T 1800.1-2020 / ISO 286-1",
                b.Dmax, b.Dmin, grade, b.IT, b.IT / 1000.0,
                Tol.FmtUm(b.Upper), b.Upper / 1000.0, Tol.FmtUm(b.Lower), b.Lower / 1000.0);
            _tipLim.Text = string.Format(CultureInfo.InvariantCulture,
                "通过计算 Φ{0} {1}{2} 得到{3}的上极限偏差 {4}，下极限偏差 {5}；最大尺寸 {6:F3} mm，最小尺寸 {7:F3} mm。点击蜂窝图中的公差带可联动结果。",
                d, letter, grade, kind, Tol.FmtUm(b.Upper), Tol.FmtUm(b.Lower), b.Dmax, b.Dmin);
        }

        private void CopyLimit()
        {
            string text = lblCode.Text + "\r\n" + lblUp.Text + "   " + lblDn.Text + "\r\n" + lblDetail.Text;
            Theme.CopyText(text, this);
        }

        // ================= 配合公差视图 =================
        private void BuildFitView()
        {
            _fit = new Panel { Dock = DockStyle.Fill, Visible = false, BackColor = Color.White };

            var root = new Panel { Dock = DockStyle.Fill };

            // 右结果栏
            var rightBar = new Panel { Dock = DockStyle.Right, Width = 372, BackColor = Color.White, Padding = new Padding(18, 14, 18, 10) };
            var legend = new Panel { Left = 18, Top = 14, Width = 20, Height = 20, BackColor = Theme.Green };
            var legendLbl = new Label { Text = "优先选用配合", Left = 44, Top = 16, AutoSize = true, Font = Theme.F(10f), ForeColor = Theme.Sub };
            rightBar.Controls.Add(legend); rightBar.Controls.Add(legendLbl);

            lblFitCode = new Label { Left = 18, Top = 46, Width = 330, Height = 52, Font = Theme.F(26f, FontStyle.Bold), ForeColor = Color.FromArgb(0x2B, 0x33, 0x38), Text = "" };
            lblFitHole = new Label { Left = 18, Top = 104, Width = 330, Height = 26, Font = Theme.F(11f, FontStyle.Bold), ForeColor = Theme.UpBlue, Text = "" };
            lblFitShaft = new Label { Left = 18, Top = 132, Width = 330, Height = 26, Font = Theme.F(11f, FontStyle.Bold), ForeColor = Theme.Red, Text = "" };
            lblFitClear = new Label { Left = 18, Top = 164, Width = 330, Height = 30, Font = Theme.F(15f, FontStyle.Bold), ForeColor = Theme.TealDark, Text = "" };
            lblFitKind = new Label { Left = 18, Top = 196, Width = 330, Height = 24, Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Ink, Text = "" };
            lblFitDetail = new Label { Left = 18, Top = 226, Width = 330, Height = 120, Font = Theme.F(9.2f), ForeColor = Theme.Sub, Text = "" };
            var btnFitCopy = new Button { Text = "复制结果", Left = 18, Top = 356, Width = 120, Height = 32 };
            Theme.StyleButton(btnFitCopy, false);
            btnFitCopy.Click += (s, e) => CopyFit();
            rightBar.Controls.Add(lblFitCode); rightBar.Controls.Add(lblFitHole); rightBar.Controls.Add(lblFitShaft);
            rightBar.Controls.Add(lblFitClear); rightBar.Controls.Add(lblFitKind); rightBar.Controls.Add(lblFitDetail);
            rightBar.Controls.Add(btnFitCopy);

            // 底部选项：基准制 + 公称尺寸
            var opt = new Panel { Dock = DockStyle.Bottom, Height = 44, BackColor = Color.White };
            rbHole = new RadioButton { Text = "基孔制配合", Left = 18, Top = 12, Width = 110, Checked = true, Font = Theme.F(9.8f) };
            rbShaft = new RadioButton { Text = "基轴制配合", Left = 132, Top = 12, Width = 110, Font = Theme.F(9.8f) };
            rbHole.CheckedChanged += (s, e) => { if (rbHole.Checked) { RefreshFitGrid(); ComputeFit(); } };
            rbShaft.CheckedChanged += (s, e) => { if (rbShaft.Checked) { RefreshFitGrid(); ComputeFit(); } };
            var lblFs = new Label { Text = "公称尺寸", Left = 258, Top = 14, AutoSize = true, Font = Theme.F(9.8f), ForeColor = Theme.Ink };
            txtFitSize = new TextBox { Left = 330, Top = 10, Width = 70, Text = "100", Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            var lblFm = new Label { Text = "mm", Left = 406, Top = 14, AutoSize = true, Font = Theme.F(9.5f), ForeColor = Theme.Sub };
            txtFitSize.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { RefreshFitGrid(); ComputeFit(); } };
            opt.Controls.Add(rbHole); opt.Controls.Add(rbShaft); opt.Controls.Add(lblFs); opt.Controls.Add(txtFitSize); opt.Controls.Add(lblFm);
            rightBar.Controls.Add(opt);

            // 左矩阵
            var fitHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(16, 8, 8, 8) };
            _zone = new FitZoneBar { Dock = DockStyle.Top, Height = 26 };
            fitGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false, ReadOnly = true, RowHeadersVisible = false,
                BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
                ColumnHeadersHeight = 30, RowTemplate = { Height = 46 },
                EnableHeadersVisualStyles = false, Font = Theme.F(9f),
                SelectionMode = DataGridViewSelectionMode.CellSelect, MultiSelect = false,
                AllowUserToResizeRows = false, AllowUserToResizeColumns = false,
                ScrollBars = ScrollBars.Both
            };
            fitGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(0xF2, 0xF6, 0xF6);
            fitGrid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Sub;
            fitGrid.ColumnHeadersDefaultCellStyle.Font = Theme.F(9f, FontStyle.Bold);
            fitGrid.DefaultCellStyle.SelectionBackColor = Color.White;
            fitGrid.DefaultCellStyle.SelectionForeColor = Theme.Ink;
            fitGrid.CellPainting += FitGridCellPainting;
            fitGrid.CellClick += FitGridClick;
            fitGrid.ColumnWidthChanged += (s, e) => _zone.Invalidate();
            fitGrid.DataBindingComplete += (s, e) => _zone.Invalidate();
            _zone.Grid = fitGrid;
            fitHost.Controls.Add(fitGrid);
            fitHost.Controls.Add(_zone);

            _tipFit = new TipBar { Text = "" };

            root.Controls.Add(fitHost);
            root.Controls.Add(rightBar);
            _fit.Controls.Add(root);
            _fit.Controls.Add(_tipFit);
        }

        private double FitNominal()
            => double.TryParse(txtFitSize.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double v) && v > 0 ? v : 100;

        private bool BasisHole => rbHole == null || rbHole.Checked;

        // 计算某行某列的配合结果（基孔制/基轴制），不可用返回 null
        private Tol.FitResult FitAt(int row, int col)
        {
            var def = FitRows[row];
            string L = FitLetters[col];
            double d = FitNominal();
            if (BasisHole)
            {
                if (!def.Cells.Contains(L)) return null;
                return Tol.CalcFit(def.Hole, def.HG, L, def.SG, d);
            }
            else
            {
                if (!def.Cells.Contains(L)) return null;
                string holeL = L.ToUpperInvariant();
                // 基轴制：轴 h{SG}（基准轴），孔 {L大写}{HG}，与基孔制 H{HG}/{L}{SG} 等价
                return Tol.CalcFit(holeL, def.HG, "h", def.SG, d);
            }
        }

        private void RefreshFitGrid()
        {
            if (fitGrid == null) return;
            fitGrid.Columns.Clear();
            fitGrid.Rows.Clear();
            var rowHead = new DataGridViewTextBoxColumn { HeaderText = BasisHole ? "基准孔" : "基准轴", Width = 52, SortMode = DataGridViewColumnSortMode.NotSortable };
            fitGrid.Columns.Add(rowHead);
            foreach (var L in FitLetters)
            {
                var col = new DataGridViewTextBoxColumn { HeaderText = L, Width = 42, SortMode = DataGridViewColumnSortMode.NotSortable };
                fitGrid.Columns.Add(col);
            }
            for (int r = 0; r < FitRows.Length; r++)
            {
                int ri = fitGrid.Rows.Add(BasisHole ? FitRows[r].Hole : "h" + FitRows[r].SG);
                fitGrid.Rows[ri].Cells[0].Style.Font = Theme.F(9.5f, FontStyle.Bold);
                fitGrid.Rows[ri].Cells[0].Style.BackColor = Color.FromArgb(0xF2, 0xF6, 0xF6);
                fitGrid.Rows[ri].Cells[0].Style.ForeColor = Theme.Ink;
                for (int c = 0; c < FitLetters.Length; c++)
                {
                    var cell = fitGrid.Rows[ri].Cells[c + 1];
                    var fr = FitAt(r, c);
                    if (fr == null || !fr.Hole.Available || !fr.Shaft.Available)
                    {
                        cell.Value = "";
                        cell.Style.BackColor = Color.White;
                    }
                    else
                    {
                        cell.Value = "1"; // 占位，实际由 CellPainting 绘制分数
                        cell.Tag = fr;
                    }
                }
            }
            _zone?.Invalidate();
        }

        private void FitGridCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex <= 0) return; // 行头用默认
            int r = e.RowIndex, c = e.ColumnIndex - 1;
            var fr = fitGrid.Rows[r].Cells[e.ColumnIndex].Tag as Tol.FitResult;
            var def = FitRows[r];
            bool pref = BasisHole ? def.Pref.Contains(FitLetters[c]) : Tol.PrefHole.Contains((FitLetters[c].ToUpperInvariant()) + def.HG);
            bool sel = (r == _fitRow && c == _fitCol);

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle b = e.CellBounds;
            Color bg = pref ? Theme.Green : Color.White;
            using (var br = new SolidBrush(bg)) g.FillRectangle(br, b);
            using (var pen = new Pen(Theme.Line, 1)) g.DrawRectangle(pen, b.X, b.Y, b.Width - 1, b.Height - 1);

            if (fr == null || !fr.Hole.Available || !fr.Shaft.Available)
            {
                using (var f = Theme.F(9f))
                using (var sb = new SolidBrush(Theme.Weak))
                    g.DrawString("—", f, sb, b, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
            }
            else
            {
                string top = BasisHole ? fr.Hole.Code : fr.Hole.Code;
                string bot = BasisHole ? fr.Shaft.Code : fr.Shaft.Code;
                Color fg = pref ? Color.White : Color.FromArgb(0x2B, 0x33, 0x38);
                using (var f1 = Theme.F(8.6f, FontStyle.Bold))
                using (var f2 = Theme.F(8.6f))
                using (var tb = new SolidBrush(fg))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(top, f1, tb, new RectangleF(b.X, b.Y + 3, b.Width, 15), sf);
                    using (var lp = new Pen(pref ? Color.FromArgb(220, 255, 255) : Color.FromArgb(0x9A, 0xA4, 0xAB), 1))
                        g.DrawLine(lp, b.X + 8, b.Y + 20, b.Right - 8, b.Y + 20);
                    g.DrawString(bot, f2, tb, new RectangleF(b.X, b.Y + 21, b.Width, 15), sf);
                }
            }
            if (sel)
            {
                using (var pen = new Pen(Theme.TealDark, 2.5f))
                    g.DrawRectangle(pen, b.X + 1, b.Y + 1, b.Width - 3, b.Height - 3);
            }
            e.Handled = true;
        }

        private void FitGridClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex <= 0) return;
            _fitRow = e.RowIndex;
            _fitCol = e.ColumnIndex - 1;
            fitGrid.Invalidate();
            ComputeFit();
        }

        private void ComputeFit()
        {
            if (lblFitCode == null) return;
            var fr = FitAt(_fitRow, _fitCol);
            double d = FitNominal();
            if (fr == null || !fr.Hole.Available || !fr.Shaft.Available)
            {
                lblFitCode.Text = "该组合标准未列";
                lblFitHole.Text = ""; lblFitShaft.Text = ""; lblFitClear.Text = ""; lblFitKind.Text = "";
                lblFitDetail.Text = "请点击矩阵中其他配合代号（空白/—格表示该组合在该尺寸段标准未规定）。";
                _tipFit.Text = "该配合在当前尺寸段标准未列，请更换。";
                return;
            }
            string fitName = fr.Hole.Code + "/" + fr.Shaft.Code;
            lblFitCode.Text = string.Format(CultureInfo.InvariantCulture, "Φ{0}  {1}", d, fitName);
            lblFitHole.Text = string.Format(CultureInfo.InvariantCulture, "孔 {0}：{1} / {2}（{3:F3} ~ {4:F3} mm）",
                fr.Hole.Code, Tol.FmtUm(fr.Hole.Upper), Tol.FmtUm(fr.Hole.Lower), fr.Hole.Dmin, fr.Hole.Dmax);
            lblFitShaft.Text = string.Format(CultureInfo.InvariantCulture, "轴 {0}：{1} / {2}（{3:F3} ~ {4:F3} mm）",
                fr.Shaft.Code, Tol.FmtUm(fr.Shaft.Upper), Tol.FmtUm(fr.Shaft.Lower), fr.Shaft.Dmin, fr.Shaft.Dmax);
            if (fr.Kind == "间隙配合")
                lblFitClear.Text = string.Format(CultureInfo.InvariantCulture, "最大间隙 +{0}   最小间隙 +{1} μm", fr.MaxClear, fr.MinClear);
            else if (fr.Kind == "过盈配合")
                lblFitClear.Text = string.Format(CultureInfo.InvariantCulture, "最大过盈 -{0}   最小过盈 -{1} μm", fr.MaxInterf, fr.MinInterf);
            else
                lblFitClear.Text = string.Format(CultureInfo.InvariantCulture, "最大间隙 +{0}   最大过盈 -{1} μm", fr.MaxClear, fr.MinInterf);
            lblFitKind.Text = "配合性质：" + fr.Kind + "    配合公差 Tf = " + fr.FitTol + " μm";
            lblFitDetail.Text = fr.Summary + "\r\n矩阵绿块=优先选用配合；点击任意格联动结果。依据 GB/T 1800.1-2020 / ISO 286-1。";
            string tip;
            if (fr.Kind == "间隙配合")
                tip = string.Format(CultureInfo.InvariantCulture, "温馨提示：公称尺寸 Φ{0} {1} 的配合为间隙配合，最大间隙 {2:F3} mm，最小间隙 {3:F3} mm。点击矩阵中的配合代号可联动结果。", d, fitName, fr.MaxClear / 1000.0, fr.MinClear / 1000.0);
            else if (fr.Kind == "过盈配合")
                tip = string.Format(CultureInfo.InvariantCulture, "温馨提示：公称尺寸 Φ{0} {1} 的配合为过盈配合，最大过盈 {2:F3} mm，最小过盈 {3:F3} mm。", d, fitName, fr.MaxInterf / 1000.0, fr.MinInterf / 1000.0);
            else
                tip = string.Format(CultureInfo.InvariantCulture, "温馨提示：公称尺寸 Φ{0} {1} 为过渡配合，可能出现间隙或过盈。", d, fitName);
            _tipFit.Text = tip;
        }

        private void CopyFit()
        {
            string text = lblFitCode.Text + "\r\n" + lblFitHole.Text + "\r\n" + lblFitShaft.Text + "\r\n" + lblFitClear.Text + "\r\n" + lblFitKind.Text + "\r\n" + lblFitDetail.Text;
            Theme.CopyText(text, this);
        }
    }

    /// <summary>蜂窝公差带图：数据驱动（仅绘制该尺寸段标准可用的代号×等级），绿=优先、蓝=常用。</summary>
    internal class BandMapBox : Panel
    {
        public bool Hole;
        public double Nominal = 100;
        public string SelectedLetter = "h";
        public int SelectedGrade = 6;
        public event Action<string, int> CellClick;

        private const int CW = 30, CH = 24, GX = 3, GY = 3, PADX = 36, PADY = 10;
        private readonly List<Rectangle> _rects = new List<Rectangle>();
        private readonly List<string> _codes = new List<string>();

        public BandMapBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoScroll = true;
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);
            _rects.Clear(); _codes.Clear();

            string[] letters = Hole ? Tol.HoleLetters : Tol.ShaftLetters;
            int x = PADX;
            int stepY = CH + GY;
            int totalW = 0;
            for (int li = 0; li < letters.Length; li++)
            {
                string letter = letters[li];
                // 分组留白：c 后、j 后
                if (letter == "cd" || letter == "k") x += 14;
                for (int grade = 5; grade <= 12; grade++)
                {
                    var b = Tol.CalcBand(Hole, letter, grade, Nominal);
                    if (!b.Available) continue;
                    int y = PADY + (grade - 5) * stepY;
                    var rect = new Rectangle(x, y, CW, CH);
                    _rects.Add(rect);
                    _codes.Add(letter + grade);

                    bool pref = Hole ? Tol.PrefHole.Contains(letter + grade) : Tol.PrefShaft.Contains(letter + grade);
                    bool common = Hole ? Tol.CommonHole.Contains(letter + grade) : Tol.CommonShaft.Contains(letter + grade);
                    bool sel = letter == SelectedLetter && grade == SelectedGrade;

                    Color fill = pref ? Theme.Green : common ? Theme.Blue : Color.White;
                    Color fg = (pref || common) ? Color.White : Color.FromArgb(0x3A, 0x44, 0x4B);
                    using (var br = new SolidBrush(fill))
                        g.FillRectangle(br, rect);
                    using (var pen = new Pen(pref || common ? fill : Color.FromArgb(0xC7, 0xD0, 0xD4), 1))
                        g.DrawRectangle(pen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
                    using (var f = Theme.F(7.8f, sel ? FontStyle.Bold : FontStyle.Regular))
                    using (var tb = new SolidBrush(fg))
                    {
                        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                        g.DrawString(letter + grade, f, tb, rect, sf);
                    }
                    if (sel)
                    {
                        using (var pen = new Pen(Theme.TealDark, 2.4f))
                            g.DrawRectangle(pen, rect.X + 1, rect.Y + 1, rect.Width - 3, rect.Height - 3);
                    }
                }
                x += CW + GX;
                totalW = x;
            }
            int totalH = PADY * 2 + 8 * stepY;
            AutoScrollMinSize = new Size(Math.Max(totalW, ClientSize.Width), totalH);

            // 顶部等级刻度
            using (var f = Theme.F(8f))
            using (var tb = new SolidBrush(Theme.Sub))
            {
                for (int grade = 5; grade <= 12; grade++)
                {
                    int y = PADY + (grade - 5) * stepY;
                    g.DrawString("IT" + grade, f, tb, 2, y + 5);
                }
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Point vp = new Point(e.X - AutoScrollPosition.X, e.Y - AutoScrollPosition.Y);
            for (int i = 0; i < _rects.Count; i++)
            {
                if (_rects[i].Contains(vp))
                {
                    string code = _codes[i];
                    int gi = 0;
                    while (gi < code.Length && !char.IsDigit(code[gi])) gi++;
                    string letter = code.Substring(0, gi);
                    int grade = int.Parse(code.Substring(gi), CultureInfo.InvariantCulture);
                    SelectedLetter = letter; SelectedGrade = grade;
                    Invalidate();
                    CellClick?.Invoke(letter, grade);
                    break;
                }
            }
        }
    }

    /// <summary>配合矩阵顶部分区条：间隙 / 过渡 / 过盈。</summary>
    internal class FitZoneBar : Panel
    {
        public DataGridView Grid;
        public FitZoneBar()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.White;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Grid == null) return;
            var g = e.Graphics;
            using (var f = Theme.F(9f, FontStyle.Bold))
            using (var tb = new SolidBrush(Theme.Sub))
            using (var pen = new Pen(Theme.Line, 1.4f))
            {
                string[] zones = { "间隙配合", "过渡配合", "过盈配合" };
                int[] spans = { 8, 4, 7 };
                int col = 1;
                for (int z = 0; z < 3; z++)
                {
                    var r0 = Grid.GetCellDisplayRectangle(col, -1, false);
                    var r1 = Grid.GetCellDisplayRectangle(col + spans[z] - 1, -1, false);
                    if (r0.Width <= 0 || r1.Width <= 0) continue;
                    int x0 = r0.X, x1 = r1.Right;
                    g.DrawLine(pen, x0, Height - 4, x1, Height - 4);
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(zones[z], f, tb, new Rectangle(x0, 0, x1 - x0, Height - 4), sf);
                    col += spans[z];
                }
            }
        }
    }
}
