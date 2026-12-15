using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>螺纹查询（定稿效果图 03/04）：左牙型图+尺寸表+推荐底孔面板，右强选中规格列表；另含钢丝螺套视图。</summary>
    public class ThreadTab : UserControl
    {
        private ComboBox cbCat;
        private TextBox txtSearch;
        private ListBox specList;
        private ThreadProfileBox profile;
        private TableLayoutPanel dimTlp;
        private Label lblNote, lblListFoot;
        private Panel tapStd;
        private Label lblTapStd, lblTapInfo;
        private Panel pnlMain, pnlInsert;
        private ComboBox cbInsertType;
        private TextBox txtInsertSearch;
        private DataGridView insertGrid;
        private Label insNote;
        private Button _btnBack;

        private List<ThreadSpec> _all = new List<ThreadSpec>();
        private List<ThreadSpec> _view = new List<ThreadSpec>();
        private ThreadSpec _cur;
        private bool _insertMode;
        private int _lastCat = 0;
        private Bitmap _boltGray, _boltWhite;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, string lp);
        private const int EM_SETCUEBANNER = 0x1501;
        private static void SetCue(TextBox tb, string cue)
            => SendMessage(tb.Handle, EM_SETCUEBANNER, (IntPtr)1, cue);

        public ThreadTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.White;
            _boltGray = Glyph.Make(GlyphKind.Bolt, Color.FromArgb(0x8A, 0x95, 0x9B), 22, 1.6f);
            _boltWhite = Glyph.Make(GlyphKind.Bolt, Color.White, 22, 1.6f);
            BuildUi();
            LoadCategory(0);
        }

        private void BuildUi()
        {
            // ===== 顶部标题行 =====
            var head = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.White };
            var ico = new PictureBox { Left = 18, Top = 13, Width = 28, Height = 28, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(GlyphKind.Wrench, Theme.TealDark, 28, 1.7f) };
            var title = new Label { Text = "螺纹底孔查询", Left = 54, Top = 12, AutoSize = true, Font = Theme.F(15f, FontStyle.Bold), ForeColor = Theme.Ink };
            var lblCat = new Label { Text = "螺纹类别", Left = 858, Top = 18, AutoSize = true, Font = Theme.F(9.8f), ForeColor = Theme.Sub, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            cbCat = new ComboBox { Left = 936, Top = 13, Width = 300, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(9.8f), FlatStyle = FlatStyle.Flat, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            cbCat.Items.AddRange(ThreadData.Categories.ToArray());
            cbCat.SelectedIndex = 0;
            cbCat.SelectedIndexChanged += (s, e) => { if (!_insertMode) LoadCategory(cbCat.SelectedIndex); };
            head.Controls.Add(ico); head.Controls.Add(title); head.Controls.Add(lblCat); head.Controls.Add(cbCat);

            BuildMain();
            BuildInsert();

            Controls.Add(pnlMain);
            Controls.Add(pnlInsert);
            Controls.Add(head);
        }

        // ================= 主查询视图 =================
        private void BuildMain()
        {
            pnlMain = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            // ---- 右：规格列表卡 ----
            var listCard = new Panel { Dock = DockStyle.Right, Width = 308, BackColor = Color.White, Padding = new Padding(0, 8, 14, 8) };
            var listInner = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };

            var searchBar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Color.White, Padding = new Padding(10, 8, 10, 6) };
            txtSearch = new TextBox { Dock = DockStyle.Fill, Font = Theme.F(10f), BorderStyle = BorderStyle.FixedSingle };
            SetCue(txtSearch, "搜索规格，如 M3 / G1/2 / E5");
            txtSearch.TextChanged += (s, e) => ApplyFilter();
            searchBar.Controls.Add(txtSearch);

            var listFoot = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.FromArgb(0xFB, 0xFD, 0xFD) };
            lblListFoot = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0), Font = Theme.F(8.6f), ForeColor = Theme.Weak, Text = "" };
            var ext = new PictureBox { Dock = DockStyle.Right, Width = 30, Height = 30, SizeMode = PictureBoxSizeMode.CenterImage, Image = Glyph.Make(GlyphKind.External, Theme.Sub, 18, 1.6f) };
            listFoot.Controls.Add(lblListFoot); listFoot.Controls.Add(ext);

            specList = new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
                Font = Theme.F(10.5f), IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 46,
                SelectionMode = SelectionMode.One, BackColor = Color.White
            };
            specList.DrawItem += SpecListDraw;
            specList.SelectedIndexChanged += (s, e) =>
            {
                if (specList.SelectedIndex >= 0 && specList.SelectedIndex < _view.Count)
                    ShowSpec(_view[specList.SelectedIndex]);
            };

            listInner.Controls.Add(specList);
            listInner.Controls.Add(listFoot);
            listInner.Controls.Add(searchBar);
            listCard.Controls.Add(listInner);

            // ---- 左：详情卡 ----
            var detail = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(18, 6, 14, 8) };
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(14, 10, 14, 8) };

            // 底部说明
            lblNote = new Label { Dock = DockStyle.Bottom, Height = 34, Font = Theme.F(8.6f), ForeColor = Theme.Weak, Padding = new Padding(2, 4, 2, 0), Text = "" };

            // 尺寸表 + 推荐底孔（底部行）
            var dimRow = new Panel { Dock = DockStyle.Bottom, Height = 202, BackColor = Color.White };
            BuildDimTable(dimRow);
            BuildTapPanel(dimRow);

            // 牙型图（Fill 剩余）
            profile = new ThreadProfileBox { Dock = DockStyle.Fill, BackColor = Color.FromArgb(0xFC, 0xFE, 0xFE) };

            // Add 顺序：Fill 先，Bottom 后（逆序停靠）
            card.Controls.Add(profile);
            card.Controls.Add(dimRow);
            card.Controls.Add(lblNote);
            detail.Controls.Add(card);

            pnlMain.Controls.Add(detail);
            pnlMain.Controls.Add(listCard);
        }

        // 尺寸表（5 行 × 4 列，TableLayoutPanel）
        private void BuildDimTable(Panel host)
        {
            dimTlp = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 168, ColumnCount = 4, RowCount = 5,
                BackColor = Theme.Line, CellBorderStyle = TableLayoutPanelCellBorderStyle.Single
            };
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27f));
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24.33f));
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24.33f));
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24.34f));
            float[] rh = { 32, 34, 28, 46, 28 };
            foreach (var h in rh) dimTlp.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
            host.Controls.Add(dimTlp);
        }

        private Label Cell(string text, Font f, Color fg, Color bg, ContentAlignment align = ContentAlignment.MiddleCenter)
        {
            return new Label
            {
                Text = text, Font = f, ForeColor = fg, BackColor = bg,
                Dock = DockStyle.Fill, TextAlign = align, Margin = new Padding(0)
            };
        }

        private void FillDimTable(ThreadSpec s)
        {
            dimTlp.Controls.Clear();
            var headBg = Color.FromArgb(0xF2, 0xF6, 0xF6);
            var subBg = Color.FromArgb(0xF7, 0xFA, 0xFA);
            var fHead = Theme.F(9f, FontStyle.Bold);
            var fVal = Theme.F(10.5f, FontStyle.Bold);
            var fBig = Theme.F(13f, FontStyle.Bold);
            var fSub = Theme.F(8.4f);

            // 行0 表头
            dimTlp.Controls.Add(Cell("公称尺寸 M×螺距 P", fHead, Theme.Sub, headBg), 0, 0);
            dimTlp.Controls.Add(Cell("大径 D = d", fHead, Theme.Sub, headBg), 1, 0);
            dimTlp.Controls.Add(Cell("中径 D2 = d2", fHead, Theme.Sub, headBg), 2, 0);
            dimTlp.Controls.Add(Cell("小径 D1 = d1", fHead, Theme.Sub, headBg), 3, 0);
            // 行1 数值
            dimTlp.Controls.Add(Cell(s.Designation, fVal, Theme.Ink, Color.FromArgb(0xFA, 0xFC, 0xFC)), 0, 1);
            dimTlp.Controls.Add(Cell(V(s.Major), fVal, Theme.Ink, Color.White), 1, 1);
            dimTlp.Controls.Add(Cell(V(s.PitchDia), fVal, Theme.Ink, Color.White), 2, 1);
            dimTlp.Controls.Add(Cell(V(s.Minor), fVal, Theme.Ink, Color.White), 3, 1);
            // 行2 子表头（第0列 + 跨3列）
            dimTlp.Controls.Add(Cell("最小底孔径（咬合率）", fSub, Theme.Sub, subBg), 0, 2);
            var span = Cell("最大底孔径 ISO（咬合率）", fSub, Theme.Sub, subBg);
            dimTlp.Controls.Add(span, 1, 2);
            dimTlp.SetColumnSpan(span, 3);
            // 行3 大数值
            string minD = s.Minor.HasValue ? Fmt(s.Minor.Value) : "–";
            dimTlp.Controls.Add(Cell(minD + "  (100%)", fBig, Theme.TealDark, Color.White), 0, 3);
            dimTlp.Controls.Add(Cell(DrillCell(s.Drill4, s.Pct4), fBig, Theme.TealDark, Color.White), 1, 3);
            dimTlp.Controls.Add(Cell(DrillCell(s.Drill5, s.Pct5), fBig, Theme.TealDark, Color.White), 2, 3);
            dimTlp.Controls.Add(Cell(DrillCell(s.Drill6, s.Pct6), fBig, Theme.TealDark, Color.White), 3, 3);
            // 行4 等级
            dimTlp.Controls.Add(Cell("", fSub, Theme.Sub, subBg), 0, 4);
            dimTlp.Controls.Add(Cell("4H", fHead, Theme.Sub, subBg), 1, 4);
            dimTlp.Controls.Add(Cell("5H", fHead, Theme.Sub, subBg), 2, 4);
            dimTlp.Controls.Add(Cell("6H", fHead, Theme.Sub, subBg), 3, 4);
        }

        private static string DrillCell(string drill, string pct)
            => string.IsNullOrEmpty(drill) ? "–" : drill + (string.IsNullOrEmpty(pct) ? "" : "  (" + pct + ")");

        // 推荐底孔面板（右 214）
        private void BuildTapPanel(Panel host)
        {
            var panel = new Panel { Dock = DockStyle.Right, Width = 218, BackColor = Color.White, Padding = new Padding(10, 0, 0, 0) };
            var inner = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };

            var head = new Label { Dock = DockStyle.Top, Height = 30, Text = "推荐底孔（攻牙钻孔）", TextAlign = ContentAlignment.MiddleCenter, Font = Theme.F(9.6f, FontStyle.Bold), ForeColor = Color.White, BackColor = Theme.Teal };
            var body = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(10, 9, 10, 8) };

            tapStd = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Theme.TealLight, BorderStyle = BorderStyle.FixedSingle };
            var stdLab = new Label { Dock = DockStyle.Top, Height = 18, Text = "标准径 · 推荐钻头", TextAlign = ContentAlignment.MiddleCenter, Font = Theme.F(8.2f, FontStyle.Bold), ForeColor = Theme.TealDark };
            lblTapStd = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = Theme.F(20f, FontStyle.Bold), ForeColor = Theme.TealDark, Text = "–" };
            tapStd.Controls.Add(lblTapStd); tapStd.Controls.Add(stdLab);

            lblTapInfo = new Label
            {
                Dock = DockStyle.Fill, Font = Theme.F(8.1f), ForeColor = Theme.Sub,
                Padding = new Padding(3, 8, 3, 2), Text = ""
            };

            var foot = new Label { Dock = DockStyle.Bottom, Height = 26, Font = Theme.F(7.6f), ForeColor = Theme.Weak, Text = "标准径即推荐麻花钻直径；锥管螺纹攻丝后须用锥度塞规检验。" };

            // Add 顺序：Fill 先、Top 次、Bottom 后（逆序停靠）
            body.Controls.Add(lblTapInfo);
            body.Controls.Add(tapStd);
            body.Controls.Add(foot);
            inner.Controls.Add(body);
            inner.Controls.Add(head);
            panel.Controls.Add(inner);
            host.Controls.Add(panel);
        }

        private void FillTapPanel(ThreadSpec s)
        {
            double? std = s.DrillStd ?? s.TapDrill;
            lblTapStd.Text = std.HasValue ? Fmt(std.Value) + " mm" : "–";
            if (!string.IsNullOrWhiteSpace(s.TapExtra))
            {
                lblTapInfo.Text = s.TapExtra;
            }
            else if (s.TapMin.HasValue || s.TapMax.HasValue)
            {
                string mn = s.TapMin.HasValue ? Fmt(s.TapMin.Value) : "–";
                string mx = s.TapMax.HasValue ? Fmt(s.TapMax.Value) : "–";
                lblTapInfo.Text = "钻孔径范围（2 级牙）\r\n最小  " + mn + " mm\r\n最大  " + mx + " mm";
            }
            else
            {
                lblTapInfo.Text = "该规格无标准攻牙底孔数据，仅提供大 / 中 / 小径参考。";
            }
        }

        // 列表自绘：螺栓图标 + 规格，选中青绿实心白字（强对比）
        private void SpecListDraw(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var lb = (ListBox)sender;
            var sp = _view[e.Index];
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (var bg = new SolidBrush(sel ? Theme.Teal : Color.White))
                e.Graphics.FillRectangle(bg, e.Bounds);
            Color fg = sel ? Color.White : Color.FromArgb(0x3A, 0x44, 0x4B);
            var icon = sel ? _boltWhite : _boltGray;
            e.Graphics.DrawImage(icon, e.Bounds.X + 12, e.Bounds.Y + 12, 22, 22);
            using (var f = Theme.F(10.5f, sel ? FontStyle.Bold : FontStyle.Regular))
            using (var b = new SolidBrush(fg))
            {
                var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                e.Graphics.DrawString(sp.Designation, f, b, new RectangleF(e.Bounds.X + 42, e.Bounds.Y, e.Bounds.Width - 48, e.Bounds.Height), sf);
            }
            if (!sel)
            {
                using (var pen = new Pen(Theme.Line2, 1))
                    e.Graphics.DrawLine(pen, e.Bounds.X + 14, e.Bounds.Bottom - 1, e.Bounds.Right - 14, e.Bounds.Bottom - 1);
            }
        }

        // ================= 牙套视图（04） =================
        private void BuildInsert()
        {
            pnlInsert = new Panel { Dock = DockStyle.Fill, Visible = false, BackColor = Color.White };

            var bar = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.White };
            var ico = new PictureBox { Left = 18, Top = 13, Width = 28, Height = 28, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(GlyphKind.Wrench, Theme.TealDark, 28, 1.7f) };
            var t = new Label { Text = "钢丝螺套（牙套）规格与钻孔", Left = 54, Top = 13, AutoSize = true, Font = Theme.F(15f, FontStyle.Bold), ForeColor = Theme.Ink };
            var l1 = new Label { Text = "牙套类型", Left = 430, Top = 18, AutoSize = true, Font = Theme.F(9.6f), ForeColor = Theme.Sub };
            cbInsertType = new ComboBox { Left = 498, Top = 13, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(9.6f), FlatStyle = FlatStyle.Flat };
            cbInsertType.Items.AddRange(new object[] { "全部", "公制粗牙", "公制细牙", "UNC", "UNF", "火星塞" });
            cbInsertType.SelectedIndex = 0;
            cbInsertType.SelectedIndexChanged += (s, e) => LoadInserts();
            txtInsertSearch = new TextBox { Left = 660, Top = 13, Width = 190, Font = Theme.F(9.8f), BorderStyle = BorderStyle.FixedSingle };
            SetCue(txtInsertSearch, "搜索规格，如 M6 / 1/4");
            txtInsertSearch.TextChanged += (s, e) => LoadInserts();
            _btnBack = new Button { Text = "返回螺纹查询", Left = 862, Top = 11, Width = 120, Height = 32 };
            Theme.StyleButton(_btnBack, false);
            _btnBack.Click += (s, e) => CloseInsert();
            bar.Controls.Add(ico); bar.Controls.Add(t); bar.Controls.Add(l1); bar.Controls.Add(cbInsertType);
            bar.Controls.Add(txtInsertSearch); bar.Controls.Add(_btnBack);

            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(18, 4, 18, 8) };
            var inner = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };

            insNote = new Label { Dock = DockStyle.Bottom, Height = 52, BackColor = Color.FromArgb(0xFB, 0xFD, 0xFD), Font = Theme.F(8.6f), ForeColor = Theme.Sub, Padding = new Padding(12, 8, 12, 6), Text = ThreadData.StiNote };

            insertGrid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, ReadOnly = true,
                RowHeadersVisible = false, BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
                ColumnHeadersHeight = 34, RowTemplate = { Height = 30 }, EnableHeadersVisualStyles = false,
                Font = Theme.F(9.2f), SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                AllowUserToResizeRows = false, AllowUserToResizeColumns = false
            };
            string[] cols = { "类型", "规格", "STI 最小", "STI 最大", "适用钻头", "1D 圈数", "1.5D", "2D", "2.5D", "3D" };
            foreach (var c in cols) insertGrid.Columns.Add(c, c);
            insertGrid.Columns[0].Width = 90; insertGrid.Columns[1].Width = 120;
            insertGrid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Teal;
            insertGrid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            insertGrid.ColumnHeadersDefaultCellStyle.Font = Theme.F(9.2f, FontStyle.Bold);
            insertGrid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            insertGrid.DefaultCellStyle.SelectionBackColor = Theme.Teal;
            insertGrid.DefaultCellStyle.SelectionForeColor = Color.White;
            insertGrid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(0xF5, 0xF9, 0xF9);
            insertGrid.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                if (e.ColumnIndex == 0) e.CellStyle.ForeColor = Theme.Sub;
                if (e.ColumnIndex == 1) e.CellStyle.Font = Theme.F(9.6f, FontStyle.Bold);
            };

            inner.Controls.Add(insertGrid);
            inner.Controls.Add(insNote);
            card.Controls.Add(inner);
            pnlInsert.Controls.Add(card);
            pnlInsert.Controls.Add(bar);
        }

        private void OpenInsert()
        {
            _insertMode = true;
            pnlMain.Visible = false;
            pnlInsert.Visible = true;
            pnlInsert.BringToFront();
            LoadInserts();
        }

        private void CloseInsert()
        {
            _insertMode = false;
            pnlInsert.Visible = false;
            pnlMain.Visible = true;
            pnlMain.BringToFront();
            if (cbCat.SelectedIndex == 5) cbCat.SelectedIndex = _lastCat;
            else LoadCategory(cbCat.SelectedIndex);
        }

        private void LoadInserts()
        {
            if (insertGrid == null) return;
            insertGrid.Rows.Clear();
            string filter = cbInsertType.SelectedItem as string;
            string q = txtInsertSearch == null ? "" : txtInsertSearch.Text.Trim().ToLowerInvariant();
            foreach (var r in ThreadData.Inserts())
            {
                if (filter != "全部" && r.Type != filter) continue;
                if (!string.IsNullOrEmpty(q) && !(r.Designation ?? "").ToLowerInvariant().Contains(q) && !(r.Type ?? "").ToLowerInvariant().Contains(q)) continue;
                insertGrid.Rows.Add(r.Type, r.Designation, Fmt(r.Min), Fmt(r.Max), Fmt(r.Drill),
                    r.C1D, r.C15D, r.C2D, r.C25D, r.C3D);
            }
        }

        // ================= 数据加载 =================
        private void LoadCategory(int idx)
        {
            if (idx < 0 || idx >= ThreadData.Categories.Count) return;
            if (idx == 5) { OpenInsert(); return; }
            _lastCat = idx;
            _all = ThreadData.Build(ThreadData.Categories[idx]);
            ApplyFilter();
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
                specList.SelectedIndex = 0;
                ShowSpec(_view[0]);
            }
            else
            {
                _cur = null;
                profile.Spec = null; profile.Invalidate();
                dimTlp.Controls.Clear();
                lblTapStd.Text = "–"; lblTapInfo.Text = "无匹配规格。";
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
            lblNote.Text = "标准/说明：" + (s.Note ?? "");
        }

        private static string V(double? v) => v.HasValue ? Fmt(v.Value) : "–";
        private static string Fmt(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
