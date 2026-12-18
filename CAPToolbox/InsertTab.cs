using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// 钢丝螺套（牙套 / 护套）主选项卡（v1.5.29）：从「螺纹查询」的类别下拉里独立出来，
    /// 单独一页展示 STI 内螺纹尺寸、适用钻头与 1D~3D 自由状态圈数。
    /// 语言与其它页一致：提示条 + 标题行 + 白卡 + 青绿表头。
    /// </summary>
    public class InsertTab : UserControl
    {
        private ComboBox _cbType;
        private TextBox _txt;
        private DataGridView _grid;
        private GridThinBar _bar;
        private bool _userPicked;   // 只有用户点过行，才保留整行选中
        private Label _foot;
        private TipBar _tip;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, string lp);
        private const int EM_SETCUEBANNER = 0x1501;
        private static void SetCue(TextBox tb, string cue)
            => SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, cue);

        public InsertTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            BuildUi();
            LoadRows();
            // 窗体真正显示后再清一次（构造期还没有句柄，不能 BeginInvoke）
            Load += (s, e) => { if (!_userPicked) { _grid.ClearSelection(); _grid.CurrentCell = null; } };
        }

        private void BuildUi()
        {
            _tip = new TipBar
            {
                CardStyle = true, Height = 40, Dock = DockStyle.Bottom,
                Text = "温馨提示：钢丝螺套装入后形成标准内螺纹，钻孔取表中「适用钻头」；圈数为自由状态圈数（±1/4 圈）。数据来自 GB/T 24425.5 与牙套厂商对照表。"
            };

            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };

            // ---- 标题行 + 筛选 ----
            var head = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.PageBg, Margin = new Padding(0, 0, 0, 8) };
            var ico = new PictureBox
            {
                Left = 0, Top = 6, Width = 28, Height = 28, SizeMode = PictureBoxSizeMode.StretchImage,
                Image = Glyph.Make(GlyphKind.Coil, Theme.TealDark, 28, 1.7f)
            };
            var title = new Label
            {
                Text = "钢丝螺套（牙套）规格与钻孔", Left = 38, Top = 5, AutoSize = true,
                Font = Theme.F(15.75f, FontStyle.Bold), ForeColor = Theme.Ink
            };
            var sub = new Label
            {
                Text = "STI 内螺纹 · 适用钻头 · 1D–3D 圈数", Left = 300, Top = 13, AutoSize = true,
                Font = Theme.F(10f), ForeColor = Theme.Sub
            };

            var headRight = new Panel { Dock = DockStyle.Right, Width = 470, BackColor = Theme.PageBg };
            var l1 = new Label { Text = "牙套类型", Left = 0, Top = 0, Width = 70, Height = 40, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(10.5f), ForeColor = Theme.Sub };
            _cbType = new ComboBox { Left = 72, Top = 5, Width = 150, Height = 30, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(10.5f), FlatStyle = FlatStyle.Flat, IntegralHeight = false };
            _cbType.Items.AddRange(new object[] { "全部", "公制粗牙", "公制细牙", "UNC", "UNF", "火星塞" });
            _cbType.SelectedIndex = 0;
            _cbType.SelectedIndexChanged += (s, e) => LoadRows();
            _txt = new PlainBox { Left = 232, Top = 5, Width = 238, Height = 30, Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            PlainBox.SetCue(_txt, "搜索规格，如 M6 / 1/4");
            _txt.TextChanged += (s, e) => LoadRows();
            headRight.Controls.Add(l1);
            headRight.Controls.Add(RoundInputs.WrapField(_cbType, new Rectangle(72, 5, 150, 30)));
            headRight.Controls.Add(RoundInputs.WrapField(_txt, new Rectangle(232, 5, 238, 30)));
            head.Controls.Add(ico);
            head.Controls.Add(title);
            head.Controls.Add(sub);
            head.Controls.Add(headRight);
            head.Layout += (s, e) => { sub.Left = 38 + title.Width + 18; };

            // ---- 表格卡 ----
            var card = new RoundPanel
            {
                Dock = DockStyle.Fill, FillColor = Color.White, BorderColor = Theme.CardLine, Radius = -1,
                Padding = new Padding(12, 10, 12, 10)
            };
            var inner = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardLine, Padding = new Padding(1) };

            _foot = new Label
            {
                Dock = DockStyle.Bottom, Height = 30, BackColor = Color.White,
                Font = Theme.F(9f), ForeColor = Theme.Weak,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0), Text = ""
            };

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, ReadOnly = true,
                RowHeadersVisible = false, BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
                GridColor = Theme.CellLine, CellBorderStyle = DataGridViewCellBorderStyle.Single,   // v1.5.35：细分格子（横竖都分），与其它页表格统一
                ColumnHeadersHeight = 36, RowTemplate = { Height = 32 }, EnableHeadersVisualStyles = false,
                Font = Theme.F(9.8f), SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                AllowUserToResizeRows = false, AllowUserToResizeColumns = false, ScrollBars = ScrollBars.None
            };
            // v1.5.31（用户：整体移动到规格之后）：适用钻头紧跟规格，其余 STI/圈数列顺延
            string[] cols = { "类型", "规格", "适用钻头", "STI 最小", "STI 最大", "1D 圈数", "1.5D", "2D", "2.5D", "3D" };
            foreach (var c in cols) _grid.Columns.Add(c, c);
            int[] widths = { 96, 140, 100, 100, 100, 92, 92, 92, 92, 92 };
            for (int i = 0; i < widths.Length && i < _grid.Columns.Count; i++) _grid.Columns[i].Width = widths[i];
            // v1.5.30（用户：去掉右侧多余项）：不再补空列，改成所有列按权重自适应撑满卡片宽度，
            // 既没有多余的空列，也不会在右侧留白条。
            int[] weights = { 102, 152, 108, 104, 104, 98, 98, 98, 98, 98 };
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            for (int i = 0; i < _grid.Columns.Count; i++)
            {
                _grid.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                _grid.Columns[i].FillWeight = i < weights.Length ? weights[i] : 100;
                _grid.Columns[i].MinimumWidth = 60;
            }
            // v1.5.30（用户：做 Fluent 卡片样式、严格遵守整体规范）：表头与全站表格一致——浅灰底 + 次级墨色字，
            // 不再整条主题色实底（其它页面的表头都是 ColHeadBg，这里跟齐）
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.ColHeadBg;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Ink2;
            _grid.ColumnHeadersDefaultCellStyle.Font = Theme.F(9.6f, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _grid.DefaultCellStyle.SelectionBackColor = Theme.Teal;
            _grid.DefaultCellStyle.SelectionForeColor = Color.White;
            _grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(0xF5, 0xF9, 0xF9);
            Theme.FlatHeaders(_grid);   // v1.5.30：表头自绘，去掉 DataGridView 的系统状态色高亮
            // v1.5.35：DataGridView 默认会把首行当「当前行」画成青底，看起来像用户选中了；
            // 这里在无人点击时一律清掉（切页/重新载入后同样）
            _grid.CellMouseDown += (s2, e2) => { if (e2.RowIndex >= 0) _userPicked = true; };
            _grid.SelectionChanged += (s2, e2) =>
            {
                if (_userPicked) return;
                if (_grid.SelectedRows.Count > 0) { _grid.ClearSelection(); _grid.CurrentCell = null; }
            };
            _grid.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                if (e.ColumnIndex == 0) e.CellStyle.ForeColor = Theme.Sub;
                if (e.ColumnIndex == 1)
                {
                    e.CellStyle.Font = Theme.F(10f, FontStyle.Bold);
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                    e.CellStyle.Padding = new Padding(10, 0, 0, 0);
                }
                if (e.ColumnIndex == 2) e.CellStyle.ForeColor = Theme.TealDark;   // 适用钻头（v1.5.31 移到第 3 列）
            };

            // v1.5.35：网格原生滚动条换成全站统一的 6px 细条
            _bar = new GridThinBar { Dock = DockStyle.Right, Target = _grid };
            inner.Controls.Add(_grid);
            inner.Controls.Add(_bar);
            inner.Controls.Add(_foot);
            card.Controls.Add(inner);

            var note = new Label
            {
                Dock = DockStyle.Bottom, Height = 62, BackColor = Theme.PageBg,
                Font = Theme.F(8.6f), ForeColor = Theme.Sub, Padding = new Padding(2, 6, 2, 0),
                Text = ThreadData.StiNote
            };

            wrap.Controls.Add(card);
            wrap.Controls.Add(note);
            wrap.Controls.Add(head);
            Controls.Add(wrap);
            Controls.Add(_tip);
        }

        private void LoadRows()
        {
            if (_grid == null) return;
            _grid.Rows.Clear();
            string filter = _cbType.SelectedItem as string;
            string q = _txt == null ? "" : _txt.Text.Trim().ToLowerInvariant();
            int shown = 0;
            foreach (var r in ThreadData.Inserts())
            {
                if (filter != "全部" && r.Type != filter) continue;
                if (!string.IsNullOrEmpty(q)
                    && !(r.Designation ?? "").ToLowerInvariant().Contains(q)
                    && !(r.Type ?? "").ToLowerInvariant().Contains(q)) continue;
                _grid.Rows.Add(r.Type, r.Designation, Fmt(r.Drill), Fmt(r.Min), Fmt(r.Max),
                    r.C1D, r.C15D, r.C2D, r.C25D, r.C3D);
                shown++;
            }
            if (_foot != null) _foot.Text = "共 " + shown + " 条 · " + (filter ?? "全部");
            // v1.5.35：筛选/重新载入后不要默认选中第一行（会整行青底，像被选中了）
            _userPicked = false;
            _grid.ClearSelection();
            _grid.CurrentCell = null;

        }

        private static string Fmt(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }
}
