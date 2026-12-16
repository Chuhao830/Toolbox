using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>螺纹查询（定稿效果图 03 主界面 / 04 牙套）：左牙型图+尺寸表+推荐底孔面板，右强选中规格列表；另含钢丝螺套视图。</summary>
    public class ThreadTab : UserControl
    {
        private ComboBox cbCat;
        private TextBox txtSearch;
        private ListBox specList;
        private ThreadProfileBox profile;
        private TableLayoutPanel dimTlp;
        private Label[,] _dimCells;   // v1.5.2：尺寸表固定单元格缓存，切换规格只改 Text，避免 Clear/重建整块闪烁
        private Label lblNote, lblListFoot;
        private Panel tapStd, tpRange, tpExtra;
        private Label lblTapStd, lblTapInfo, lblTapFoot, lblMinVal, lblMaxVal, lblMinLab, lblMaxLab;
        private TipBar _tip;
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
            _boltGray = Glyph.Make(GlyphKind.Bolt, Color.FromArgb(0x8A, 0x95, 0x9B), 22, 1.7f);
            _boltWhite = Glyph.Make(GlyphKind.Bolt, Color.White, 22, 1.7f);
            BuildUi();
            LoadCategory(0);
        }

        private void BuildUi()
        {
            BuildMain();
            BuildInsert();
            Controls.Add(pnlMain);
            Controls.Add(pnlInsert);
        }

        // ================= 主查询视图 =================
        private void BuildMain()
        {
            pnlMain = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };

            // 底部温馨提示（Arous 风格独立圆角灰条，纳入 wrap 卡片流与内容左右对齐）
            _tip = new TipBar
            {
                CardStyle = true, Height = 40,
                Text = "温馨提示：螺纹数据资料来自公开标准（GB/T、ISO、ASME、IEC）与攻牙对照表，查询结果仅供参考；攻丝前请按实际材料与刀具复核底孔。"
            };
            _tip.Margin = new Padding(0, 14, 0, 0);

            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(16, 14, 16, 12) };

            // ---- 顶部标题行 ----
            var head = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.PageBg, Margin = new Padding(0, 0, 0, 8) };
            var ico = new PictureBox { Left = 0, Top = 6, Width = 28, Height = 28, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(GlyphKind.Bolt, Theme.TealDark, 28, 1.7f) };
            var title = new Label { Text = "螺纹底孔查询", Left = 38, Top = 5, AutoSize = true, Font = Theme.F(15.75f, FontStyle.Bold), ForeColor = Theme.Ink };

            var headRight = new Panel { Dock = DockStyle.Right, Width = 344, BackColor = Theme.PageBg };
            var catLabel = new Label { Text = "螺纹类别", Left = 0, Top = 0, Width = 76, Height = 40, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(10.5f), ForeColor = Theme.Sub };
            cbCat = new ComboBox
            {
                // v1.5.5：统一 30 高、Top=5 与 40 高标签行垂直居中（原 26 高被圆角内边距压到 22，文字偏上）
                Left = 78, Top = 5, Width = 262, Height = 30, DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Theme.F(10.5f), FlatStyle = FlatStyle.Flat, IntegralHeight = false
            };
            cbCat.Items.AddRange(ThreadData.Categories.ToArray());
            cbCat.SelectedIndex = 0;
            cbCat.SelectedIndexChanged += (s, e) => { if (!_insertMode) LoadCategory(cbCat.SelectedIndex); };
            headRight.Controls.Add(catLabel);
            headRight.Controls.Add(cbCat);
            head.Controls.Add(ico);
            head.Controls.Add(title);
            head.Controls.Add(headRight);

            // ---- 主体：左卡片 + 右列表 ----
            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };

            // 右：规格列表卡（300）
            var listCard = new RoundPanel
            {
                Dock = DockStyle.Right, Width = 300, Radius = -1,
                FillColor = Color.White, BorderColor = Theme.CardLine,   // Arous 浅灰细边
                Margin = new Padding(16, 0, 0, 0),
                Padding = new Padding(10)   // 子控件内缩到圆角弧以内（RoundPanel 已无 Region 裁剪）
            };

            var searchBar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.White, Padding = new Padding(0, 4, 0, 8) };
            txtSearch = new TextBox { Dock = DockStyle.Fill, Font = Theme.F(10.5f), BorderStyle = BorderStyle.FixedSingle };
            SetCue(txtSearch, "搜索规格，如 M3 / G1/2 / E5");
            txtSearch.TextChanged += (s, e) => ApplyFilter();
            searchBar.Controls.Add(txtSearch);

            var listFoot = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Theme.ColHeadBg };
            lblListFoot = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(2, 0, 0, 0), Font = Theme.F(9f), ForeColor = Theme.Weak, Text = "" };
            var ext = new PictureBox { Dock = DockStyle.Right, Width = 30, Height = 34, SizeMode = PictureBoxSizeMode.CenterImage, Image = Glyph.Make(GlyphKind.External, Theme.Sub, 22, 1.7f) };
            listFoot.Controls.Add(lblListFoot);
            listFoot.Controls.Add(ext);

            specList = new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
                Font = Theme.F(11.5f), IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 45,
                SelectionMode = SelectionMode.One, BackColor = Color.White
            };
            specList.DrawItem += SpecListDraw;
            specList.SelectedIndexChanged += (s, e) =>
            {
                EnsureVisible();
                if (specList.SelectedIndex >= 0 && specList.SelectedIndex < _view.Count)
                    ShowSpec(_view[specList.SelectedIndex]);
            };

            listCard.Controls.Add(specList);
            listCard.Controls.Add(listFoot);
            listCard.Controls.Add(searchBar);

            // 左：详情容器（v1.5.3：不再套外层白卡边框，避免“框中框”；改为与页面同色的透明容器，
            // 内部牙型图/尺寸表/推荐卡各自成卡，浮于浅灰底上，层次更清晰）
            var card = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(0)
            };

            // 底部说明（卡片内）
            lblNote = new Label
            {
                Dock = DockStyle.Bottom, Height = 28, Font = Theme.F(9f), ForeColor = Theme.Weak,
                BackColor = Theme.PageBg, Margin = new Padding(0, 8, 0, 0),
                Padding = new Padding(2, 4, 2, 0), Text = ""
            };

            // 尺寸表 + 推荐底孔（v1.5.2：加高到 240，给两行标签/大字数值留足行高，避免拥挤重叠）
            var dimRow = new Panel { Dock = DockStyle.Bottom, Height = 240, BackColor = Theme.PageBg };
            BuildDimTable(dimRow);
            BuildTapPanel(dimRow);

            // 牙型图（固定 228）
            var profileBox = new RoundPanel
            {
                Dock = DockStyle.Fill, Radius = -1,
                FillColor = Color.FromArgb(0xF6, 0xFB, 0xFA), BorderColor = Theme.CardLine,   // Arous 浅灰细边
                Padding = new Padding(10),  // 内缩到圆角内，浅青底与牙型图同色
                Margin = new Padding(0, 0, 0, 16)   // v1.5.3：与下方尺寸表留 16px 白间距，板块明确分离不挤叠
            };
            profile = new ThreadProfileBox { Dock = DockStyle.Fill, BackColor = Color.FromArgb(0xF6, 0xFB, 0xFA) };
            profileBox.Controls.Add(profile);

            // Dock 布局：Fill 先加（最后填充剩余），Bottom 按从下到上顺序后加
            card.Controls.Add(profileBox);
            card.Controls.Add(dimRow);
            card.Controls.Add(lblNote);

            body.Controls.Add(card);
            body.Controls.Add(listCard);

            wrap.Controls.Add(body);
            wrap.Controls.Add(head);
            wrap.Controls.Add(_tip);
            pnlMain.Controls.Add(wrap);
        }

        private void EnsureVisible()
        {
            if (specList == null || specList.SelectedIndex < 0) return;
            int idx = specList.SelectedIndex;
            int visible = Math.Max(1, specList.ClientSize.Height / specList.ItemHeight);
            int top = specList.TopIndex;
            if (idx < top) specList.TopIndex = idx;
            else if (idx >= top + visible) specList.TopIndex = idx - visible + 1;
        }

        // 尺寸表（5 行 × 4 列，TableLayoutPanel）
        private void BuildDimTable(Panel host)
        {
            // v1.5.2：统一 1px 纯黑网格——gridHost 黑底 + dimTlp 黑底作线色，
            // 单元格用不对称 Margin(1,1,0,0) 只在左上留 1px 黑缝，相邻格的缝只由一侧 Margin 贡献，
            // 彻底替代“每格自绘矩形、相邻边框重叠”导致的半像素发灰 / 时粗时细 / 错位重叠。
            // v1.5.4：尺寸表包入圆角卡片（原 gridHost 是直角裸表，与其他 RoundPanel 卡片风格割裂）。
            // 外层 RoundPanel 提供跟随全局的圆角 + 白卡底 + 内边距；内层 gridHost 仍用 CellLine 作 1px 网格缝。
            var tableCard = new RoundPanel
            {
                Dock = DockStyle.Fill, Radius = -1,
                FillColor = Color.White, BorderColor = Theme.CardLine,
                Margin = new Padding(0, 0, 16, 0),
                Padding = new Padding(10)
            };
            var gridHost = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CellLine,
                Margin = new Padding(0),
                Padding = new Padding(1, 1, 0, 0)   // 左上 1px 浅灰缝；右下外框由末行/末列 cell 的 margin 提供
            };
            dimTlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 5,
                BackColor = Theme.CellLine, CellBorderStyle = TableLayoutPanelCellBorderStyle.None,
                Margin = new Padding(0)
            };
            // 第一列加宽到 30%，容纳“公称尺寸 M×螺距 P / 最小底孔径（咬合率）”，其余三列等宽
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23.33f));
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23.33f));
            dimTlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23.34f));
            float[] rp = { 15f, 19f, 18f, 30f, 18f };
            foreach (var p in rp) dimTlp.RowStyles.Add(new RowStyle(SizeType.Percent, p));

            // 双缓冲，消除切换规格时整块擦除/闪烁
            try
            {
                typeof(TableLayoutPanel).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.SetValue(dimTlp, true);
            }
            catch { }

            // 一次性创建 20 个固定单元格并缓存；切换规格只改 Text，不再 Controls.Clear/重建（消除整块色块遮挡）
            var headBg = Theme.HeadBg;
            var subBg = Theme.ColHeadBg;
            var fHead = Theme.F(9.4f, FontStyle.Bold);
            var fHead0 = Theme.F(9.0f, FontStyle.Bold);
            var fVal = Theme.F(10.6f, FontStyle.Bold);
            var fBig = Theme.F(12.5f, FontStyle.Bold);
            var fSub = Theme.F(9.0f);
            _dimCells = new Label[4, 5];

            for (int c = 0; c < 4; c++)
            {
                _dimCells[c, 0] = Cell("", c == 0 ? fHead0 : fHead, Theme.Sub, headBg);
                dimTlp.Controls.Add(_dimCells[c, 0], c, 0);
            }
            _dimCells[0, 1] = Cell("", fVal, Theme.Ink, Color.FromArgb(0xFA, 0xFC, 0xFC));
            _dimCells[1, 1] = Cell("", fVal, Theme.Ink, Color.White);
            _dimCells[2, 1] = Cell("", fVal, Theme.Ink, Color.White);
            _dimCells[3, 1] = Cell("", fVal, Theme.Ink, Color.White);
            for (int c = 0; c < 4; c++) dimTlp.Controls.Add(_dimCells[c, 1], c, 1);

            _dimCells[0, 2] = Cell("", fSub, Theme.Sub, subBg);
            var span = Cell("", fSub, Theme.Sub, subBg);
            _dimCells[1, 2] = _dimCells[2, 2] = _dimCells[3, 2] = span;
            dimTlp.Controls.Add(_dimCells[0, 2], 0, 2);
            dimTlp.Controls.Add(span, 1, 2);
            dimTlp.SetColumnSpan(span, 3);

            for (int c = 0; c < 4; c++)
            {
                _dimCells[c, 3] = Cell("", fBig, Theme.TealDark, Color.White);
                dimTlp.Controls.Add(_dimCells[c, 3], c, 3);
            }
            _dimCells[0, 4] = Cell("", fSub, Theme.Sub, subBg);
            _dimCells[1, 4] = Cell("", fHead, Theme.Sub, subBg);
            _dimCells[2, 4] = Cell("", fHead, Theme.Sub, subBg);
            _dimCells[3, 4] = Cell("", fHead, Theme.Sub, subBg);
            for (int c = 0; c < 4; c++) dimTlp.Controls.Add(_dimCells[c, 4], c, 4);

            gridHost.Controls.Add(dimTlp);
            tableCard.Controls.Add(gridHost);
            host.Controls.Add(tableCard);
        }

        private Label Cell(string text, Font f, Color fg, Color bg, ContentAlignment align = ContentAlignment.MiddleCenter)
        {
            // v1.5.2：不再自绘边框（相邻矩形重叠会发灰/粗细不一）；
            // 统一由 dimTlp 黑底 + 单元格左上 1px Margin 透出均匀、锐利的 1px 纯黑网格线。
            var lab = new Label
            {
                Text = text, Font = f, ForeColor = fg, BackColor = bg,
                Dock = DockStyle.Fill, TextAlign = align,
                AutoSize = false,
                Margin = new Padding(0, 0, 1, 1)   // 右下 1px 黑缝：相邻格只由一侧贡献，内部 1px；末行/末列同时构成右下外框
            };
            return lab;
        }

        private void FillDimTable(ThreadSpec s)
        {
            if (_dimCells == null) return;
            _dimCells[0, 0].Text = "公称尺寸\nM×螺距 P";
            _dimCells[1, 0].Text = "大径 D = d";
            _dimCells[2, 0].Text = "中径 D2 = d2";
            _dimCells[3, 0].Text = "小径 D1 = d1";

            _dimCells[0, 1].Text = s.Designation;
            _dimCells[1, 1].Text = V(s.Major);
            _dimCells[2, 1].Text = V(s.PitchDia);
            _dimCells[3, 1].Text = V(s.Minor);

            _dimCells[0, 2].Text = "最小底孔径\n（咬合率）";
            _dimCells[1, 2].Text = "最大底孔径 ISO（咬合率）";   // 跨 3 列的同一控件

            string minD = s.Minor.HasValue ? Fmt(s.Minor.Value) : "–";
            _dimCells[0, 3].Text = minD + "\n(100%)";
            _dimCells[1, 3].Text = DrillCell(s.Drill4, s.Pct4);
            _dimCells[2, 3].Text = DrillCell(s.Drill5, s.Pct5);
            _dimCells[3, 3].Text = DrillCell(s.Drill6, s.Pct6);

            _dimCells[0, 4].Text = "";
            _dimCells[1, 4].Text = "4H";
            _dimCells[2, 4].Text = "5H";
            _dimCells[3, 4].Text = "6H";
        }

        private static string DrillCell(string drill, string pct)
            => string.IsNullOrEmpty(drill) ? "–" : drill + (string.IsNullOrEmpty(pct) ? "" : "\n(" + pct + ")");

        // 推荐底孔面板（宽 214，紧凑布局，与底部参数表同高）
        private void BuildTapPanel(Panel host)
        {
            var panel = new RoundPanel
            {
                Dock = DockStyle.Right, Width = 214, Radius = -1,
                FillColor = Color.White, BorderColor = Theme.CardLine,   // Arous 浅灰细边
                Padding = new Padding(10)   // 子控件内缩到圆角内（RoundPanel 已无 Region 裁剪）
            };

            var head = new Label
            {
                Dock = DockStyle.Top, Height = 30, Text = "推荐底孔（攻牙钻孔）",
                TextAlign = ContentAlignment.MiddleCenter, Font = Theme.F(10.1f, FontStyle.Bold),
                ForeColor = Color.White, BackColor = Theme.Teal
            };
            var body = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(0, 6, 0, 0) };

            // 标准径大数字（v1.5.2：1px 纯黑边框——黑底+1px Padding，内部浅青底）
            tapStd = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Theme.CardLine, Padding = new Padding(1) };
            var stdLab = new Label
            {
                Dock = DockStyle.Top, Height = 16, Text = "标准径 · 推荐钻头",
                TextAlign = ContentAlignment.MiddleCenter, Font = Theme.F(8.6f, FontStyle.Bold),
                ForeColor = Theme.TealDark, BackColor = Theme.TealLight
            };
            lblTapStd = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, BackColor = Theme.TealLight,
                Font = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Theme.TealDark, Text = "–"
            };
            tapStd.Controls.Add(lblTapStd);
            tapStd.Controls.Add(stdLab);

            // 钻孔径范围（两行；v1.5.2：1px 纯黑边框——黑底+1px Padding，内部白底）
            tpRange = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Theme.CardLine, Padding = new Padding(1) };
            var r1 = new Panel { Dock = DockStyle.Top, Height = 27, BackColor = Color.White };
            lblMinLab = new Label { Text = "最小钻孔径", Dock = DockStyle.Left, Width = 82, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(9.2f), ForeColor = Theme.Sub, Padding = new Padding(8, 0, 0, 0) };
            lblMinVal = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = Theme.F(10.8f, FontStyle.Bold), ForeColor = Theme.Ink, Padding = new Padding(0, 0, 8, 0), Text = "–" };
            r1.Controls.Add(lblMinVal); r1.Controls.Add(lblMinLab);
            var r2 = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            lblMaxLab = new Label { Text = "最大钻孔径", Dock = DockStyle.Left, Width = 82, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(9.2f), ForeColor = Theme.Sub, Padding = new Padding(8, 0, 0, 0) };
            lblMaxVal = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = Theme.F(10.8f, FontStyle.Bold), ForeColor = Theme.Ink, Padding = new Padding(0, 0, 8, 0), Text = "–" };
            var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.CellLine };
            r2.Controls.Add(lblMaxVal); r2.Controls.Add(lblMaxLab); r2.Controls.Add(sep);
            tpRange.Controls.Add(r2);
            tpRange.Controls.Add(r1);

            // 补充说明（无范围时显示）
            tpExtra = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Color.White, Visible = false };
            lblTapInfo = new Label { Dock = DockStyle.Fill, Font = Theme.F(8.6f), ForeColor = Theme.Sub, Padding = new Padding(3, 3, 3, 1), Text = "" };
            tpExtra.Controls.Add(lblTapInfo);

            // 脚注（动态）
            lblTapFoot = new Label
            {
                Dock = DockStyle.Bottom, Height = 64, AutoSize = false,
                TextAlign = ContentAlignment.TopLeft, Font = Theme.F(7.8f), ForeColor = Theme.Weak,
                Padding = new Padding(2, 3, 2, 0), Text = ""
            };

            // Dock 逆序：foot 先（底），extra/range/std 后（顶）
            body.Controls.Add(lblTapFoot);
            body.Controls.Add(tpExtra);
            body.Controls.Add(tpRange);
            body.Controls.Add(tapStd);
            panel.Controls.Add(body);
            panel.Controls.Add(head);
            host.Controls.Add(panel);
        }

        private void FillTapPanel(ThreadSpec s)
        {
            double? std = s.DrillStd ?? s.TapDrill;
            lblTapStd.Text = std.HasValue ? Fmt(std.Value) + " mm" : "–";

            // 锥管（PT/Rc、NPT）的 TapMin/TapMax 是「铰孔预钻 / 不铰孔标准钻」两种工艺径，
            // 并非普通攻牙表的 2 级牙孔径范围，标签必须区分，避免生产误用。
            bool taper = (s.TapGrade ?? "").Contains("NPT") || (s.TapGrade ?? "").Contains("PT")
                         || Regex.IsMatch(s.Designation ?? "", @"^(NPT|PT)\b", RegexOptions.IgnoreCase);
            lblMinLab.Text = taper ? "铰孔预钻" : "最小钻孔径";
            lblMaxLab.Text = taper ? "标准攻牙钻" : "最大钻孔径";

            bool hasRange = s.TapMin.HasValue || s.TapMax.HasValue;
            tpRange.Visible = hasRange;
            if (hasRange)
            {
                lblMinVal.Text = s.TapMin.HasValue ? Fmt(s.TapMin.Value) + " mm" : "–";
                lblMaxVal.Text = s.TapMax.HasValue ? Fmt(s.TapMax.Value) + " mm" : "–";
            }

            // 补充说明：只要有 TapExtra（锥管/管螺纹工艺与口径说明）就展示并按宽度自适应高度；
            // 普通螺纹无范围时才显示通用提示；普通 M 有范围且无说明时保持效果图原样（隐藏 extra）。
            string extra = s.TapExtra;
            if (!string.IsNullOrWhiteSpace(extra))
            {
                tpExtra.Visible = true;
                lblTapInfo.Text = extra;
                const int textW = 188; // 面板 214 - body 左右 padding 20 - 标签左右 padding 6
                var sz = TextRenderer.MeasureText(extra, lblTapInfo.Font,
                    new Size(textW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left);
                tpExtra.Height = Math.Max(34, sz.Height + 8);
            }
            else if (!hasRange)
            {
                tpExtra.Visible = true;
                lblTapInfo.Text = "该规格无标准攻牙底孔数据，仅提供大 / 中 / 小径参考。";
                tpExtra.Height = 40;
            }
            else
            {
                tpExtra.Visible = false;
            }

            // 脚注按类别动态（修复普通 M 误显“锥管螺纹”）
            bool pipe = (s.Category ?? "").Contains("管") ||
                        Regex.IsMatch(s.Designation ?? "", @"^(G|R|NPT|PT|PS|PF|RP|RC)\b", RegexOptions.IgnoreCase);
            lblTapFoot.Text = pipe
                ? "管螺纹攻丝后须用锥度塞规检验；标准径为推荐麻花钻直径，数据来自攻牙对照表。"
                : "2 级牙钻孔径范围；标准径即推荐麻花钻直径，数据来自螺丝攻牙钻孔径对照表。";
        }

        // 列表自绘：螺栓图标 + 规格，选中青绿实心白字（强对比）
        private void SpecListDraw(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var lb = (ListBox)sender;
            var sp = _view[e.Index];
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            if (sel)
            {
                // v1.5.4：选中项改为内缩圆角块（原整行直角实心）
                var rr = new RectangleF(e.Bounds.X + 4, e.Bounds.Y + 2, e.Bounds.Width - 8, e.Bounds.Height - 4);
                using (var path = Glyph.RoundedRect(rr, Theme.RadiusSmall))
                using (var bg = new SolidBrush(Theme.Teal))
                    e.Graphics.FillPath(bg, path);
            }
            else
            {
                using (var bg = new SolidBrush(Color.White))
                    e.Graphics.FillRectangle(bg, e.Bounds);
            }
            Color fg = sel ? Color.White : Color.FromArgb(0x3A, 0x44, 0x4B);
            var icon = sel ? _boltWhite : _boltGray;
            e.Graphics.DrawImage(icon, e.Bounds.X + 14, e.Bounds.Y + (e.Bounds.Height - 22) / 2, 22, 22);
            using (var f = Theme.F(11.5f, sel ? FontStyle.Bold : FontStyle.Regular))
            using (var b = new SolidBrush(fg))
            {
                var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                e.Graphics.DrawString(sp.Designation, f, b, new RectangleF(e.Bounds.X + 47, e.Bounds.Y, e.Bounds.Width - 54, e.Bounds.Height), sf);
            }
            if (!sel)
            {
                using (var pen = new Pen(Theme.CellLine, 1))   // Arous 浅灰分隔线
                    e.Graphics.DrawLine(pen, e.Bounds.X + 14, e.Bounds.Bottom - 1, e.Bounds.Right - 14, e.Bounds.Bottom - 1);
            }
        }

        // ================= 牙套视图（04） =================
        private void BuildInsert()
        {
            pnlInsert = new Panel { Dock = DockStyle.Fill, Visible = false, BackColor = Color.White };

            var bar = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.White };
            var ico = new PictureBox { Left = 18, Top = 13, Width = 28, Height = 28, SizeMode = PictureBoxSizeMode.StretchImage, Image = Glyph.Make(GlyphKind.Coil, Theme.TealDark, 28, 1.7f) };
            var t = new Label { Text = "钢丝螺套（牙套）规格与钻孔", Left = 54, Top = 13, AutoSize = true, Font = Theme.F(15f, FontStyle.Bold), ForeColor = Theme.Ink };
            var l1 = new Label { Text = "牙套类型", Left = 430, Top = 12, Width = 64, Height = 30, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(9.6f), ForeColor = Theme.Sub };
            cbInsertType = new ComboBox { Left = 498, Top = 12, Width = 150, Height = 30, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(9.6f), FlatStyle = FlatStyle.Flat, IntegralHeight = false };
            cbInsertType.Items.AddRange(new object[] { "全部", "公制粗牙", "公制细牙", "UNC", "UNF", "火星塞" });
            cbInsertType.SelectedIndex = 0;
            cbInsertType.SelectedIndexChanged += (s, e) => LoadInserts();
            txtInsertSearch = new TextBox { Left = 660, Top = 12, Width = 190, Height = 30, Font = Theme.F(9.8f), BorderStyle = BorderStyle.FixedSingle };
            SetCue(txtInsertSearch, "搜索规格，如 M6 / 1/4");
            txtInsertSearch.TextChanged += (s, e) => LoadInserts();
            _btnBack = new RoundButton { Text = "返回螺纹查询", Left = 862, Top = 11, Width = 120, Height = 32 };
            Theme.StyleButton(_btnBack, false);
            _btnBack.Click += (s, e) => CloseInsert();
            bar.Controls.Add(ico); bar.Controls.Add(t); bar.Controls.Add(l1); bar.Controls.Add(cbInsertType);
            bar.Controls.Add(txtInsertSearch); bar.Controls.Add(_btnBack);

            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(18, 4, 18, 8) };
            // 牙套表外框统一 1px 浅灰（浅灰底+1px Padding，内部白底）
            var inner = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardLine, Padding = new Padding(1) };

            insNote = new Label { Dock = DockStyle.Bottom, Height = 52, BackColor = Color.FromArgb(0xFB, 0xFD, 0xFD), Font = Theme.F(8.6f), ForeColor = Theme.Sub, Padding = new Padding(12, 8, 12, 6), Text = ThreadData.StiNote };

            insertGrid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, ReadOnly = true,
                RowHeadersVisible = false, BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
                GridColor = Theme.CellLine, CellBorderStyle = DataGridViewCellBorderStyle.Single,   // Arous 浅灰网格线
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
                specList.TopIndex = 0;
                specList.SelectedIndex = 0;
                ShowSpec(_view[0]);
            }
            else
            {
                _cur = null;
                profile.Spec = null; profile.Invalidate();
                // v1.5.2：不再 Clear 单元格（缓存复用），仅清空文本，避免下次选中时表格空白
                if (_dimCells != null)
                    foreach (var l in _dimCells) if (l != null) l.Text = "";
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
