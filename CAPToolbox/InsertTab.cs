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
        private PlainBox _txt;
        private InsertGridBox _grid;
        private Label _foot;
        private TipBar _tip;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, string lp);
        private const int EM_SETCUEBANNER = 0x1501;
        private static void SetCue(Control tb, string cue) => PlainBox.SetCue(tb, cue);

        public InsertTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            BuildUi();
            LoadRows();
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
                // v1.6.8（用户：这几个字去掉不要）：副标题只留「内螺纹 · 适用钻头」，
                // 尾部「1D–3D 圈数」去掉——它在窄窗口里会顶到「牙套类型」下拉框上。
                Text = "内螺纹 · 适用钻头", Left = 300, Top = 13, AutoSize = true,
                Font = Theme.F(10f), ForeColor = Theme.Sub
            };

            var headRight = new Panel { Dock = DockStyle.Right, Width = 470, BackColor = Theme.PageBg };
            var l1 = new Label { Text = "牙套类型", Left = 0, Top = 0, Width = 70, Height = 40, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(10.5f), ForeColor = Theme.Sub };
            _cbType = new ComboBox { Left = 72, Top = 5, Width = 150, Height = 30, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.F(10.5f), FlatStyle = FlatStyle.Flat, IntegralHeight = false };
            // v1.5.61：类型与数据源一一对应（公制粗牙/公制细牙/UNC/UNF/火花塞），
            // 下拉里不再出现没有数据的条目，避免选中即空表。
            _cbType.Items.AddRange(new object[] { "全部", "公制粗牙", "公制细牙", "UNC", "UNF", "火花塞" });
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
            // v1.6.8（用户截图：960 宽窗口下副标题盖住了「牙套类型」下拉框，只剩半截 ▼）：
            // 副标题是纯装饰，放不下就整段让位，右侧筛选优先。
            // v1.6.8：原来挂在 Layout 上，但 AutoSize 的 Label 首次量不到宽度、Layout 又只跑一次，
            // 结果窄窗隐藏后到大窗口也不再显形。改挂 Resize 并直接用 MeasureText 量，随窗口尺寸稳定复算。
            System.Action placeSub = () =>
            {
                sub.Left = 38 + title.Width + 18;
                int subW = TextRenderer.MeasureText(sub.Text, sub.Font, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
                sub.Visible = sub.Left + subW + 12 <= headRight.Left;
            };
            head.Resize += (s, e) => placeSub();
            placeSub();

            // ---- 表格卡 ----
            var card = new RoundPanel
            {
                Dock = DockStyle.Fill, FillColor = Theme.CardBg, BorderColor = Theme.CardLine, Radius = -1,
                Padding = new Padding(12, 10, 4, 10)   // v1.6.2：右侧内边距 12→4，6px 细条贴到卡片边上（右留白 16→8）
            };
            // v1.5.85（用户：角要跟随主题变化）：原来这里还有一层 inner 灰框（普通 Panel，四角永远直角），
            // 在圆角模式下就是表格左下角那颗方角。删掉它，表格与「共 N 条」直接落在卡片内边距里，
            // 四角只由 RoundPanel 负责，随主题 0 / 6px 变化。

            _foot = new Label
            {
                Dock = DockStyle.Bottom, Height = 30, BackColor = Theme.CardBg,
                Font = Theme.F(9f), ForeColor = Theme.Weak,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0), Text = ""
            };

            // v1.5.36（用户：所有格子要每个单独分开、跟随主题设置变化）：DataGridView 整体换成自绘「独立方块」表，
            // 每格一块独立圆角小卡（格间 3px 缝隙）、表头单独一行块、选中行主题青白字、右侧自带细条。
            string[] cols = { "类型", "规格", "适用钻头", "STI 最小", "STI 最大", "1D 圈数", "1.5D", "2D", "2.5D", "3D" };
            float[] weights = { 102, 152, 108, 104, 104, 98, 98, 98, 98, 98 };
            _grid = new InsertGridBox
            {
                Dock = DockStyle.Fill,
                Headers = cols,
                Weights = weights,
                HeadH = 34, RowH = 32, Gap = 3
            };

            card.Controls.Add(_grid);
            card.Controls.Add(_foot);

            // v1.6.3：说明精简成一行多（62 → 40），腾出的高度全给表格
            var note = new Label
            {
                Dock = DockStyle.Bottom, Height = 40, BackColor = Theme.PageBg,
                Font = Theme.F(8.6f), ForeColor = Theme.Sub, Padding = new Padding(2, 4, 2, 0),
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
            string filter = _cbType.SelectedItem as string;
            string q = _txt == null ? "" : _txt.Text.Trim().ToLowerInvariant();
            var list = new List<string[]>();
            foreach (var r in ThreadData.Inserts())
            {
                if (filter != "全部" && r.Type != filter) continue;
                if (!string.IsNullOrEmpty(q)
                    && !(r.Designation ?? "").ToLowerInvariant().Contains(q)
                    && !(r.Type ?? "").ToLowerInvariant().Contains(q)) continue;
                list.Add(new[]
                {
                    r.Type, r.Designation, Fmt(r.Drill), Fmt(r.Min), Fmt(r.Max),
                    r.C1D, r.C15D, r.C2D, r.C25D, r.C3D
                });
            }
            _grid.SetRows(list);   // 换数据后不默认选中任何行
            if (_foot != null) _foot.Text = "共 " + list.Count + " 条 · " + (filter ?? "全部");
        }

        private static string Fmt(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }
}
