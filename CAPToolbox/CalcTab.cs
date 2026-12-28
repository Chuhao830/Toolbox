using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// v1.6.0 计算器页：顶部一排分段切换「标准 · 科学 · 程序员 · 日期计算」，
    /// 功能对齐 Windows 10 计算器（不做计算器专属设置页，圆角/主题一律走主设置），
    /// 外观沿用工具箱语言：卡片底 + 发丝边 + 主题青、深色随系统。
    /// </summary>
    internal class CalcTab : UserControl
    {
        private readonly CalcEngine _calc = new CalcEngine();
        private readonly SciEngine _sci = new SciEngine();
        private readonly ProgEngine _prog = new ProgEngine();

        private CalcDisplay _disp;
        private Panel _stage;
        private Label _sub;
        private Panel _body;
        private RoundPanel _card;
        private readonly RoundButton[] _modeBtns = new RoundButton[5];
        private ContextMenuStrip _menuMem;

        private TableLayoutPanel _outer;
        // v1.6.3（用户：键盘末行贴窗口底）：
        // 标准模式纵向是「显示区 + 记忆键行 + 键盘」三段，前两段写死 Absolute，不跟窗口收缩，
        // 窗口一矮，减掉的高度全部砸到 6 行键盘上，键盘按自身最小行高把最后一行顶出卡片。
        // 这里把两段的 RowStyle 留成字段，按可用高度实时分配。
        private TableLayoutPanel _stdStack;      // 兼容保留（历史：三段 TLP）
        private Panel _stdHost;                  // 标准模式纵向容器（改为绝对定位，像素可控）
        private Control _stdMemRow;
        private Control _stdPad;
        private const int ModeRowH = 46;    // root 第一行（标准/科学/… 模式条）高度
        private Panel _histHost;
        private Panel _histHead;                 // 历史栏头行（标题 + 清空），高度按左侧模式条实测
        private Panel _histWrap;                 // 列表卡的承载层，上下内缩由 AlignHistory 实时算
        private SmoothList _histList;
        private Label _histEmpty;
        private RoundButton _histBtn;
        private Panel _bar;                      // 模式条容器（手排，见 LayoutBar）
        private List<RoundButton> _barChips;     // 5 个模式键 + 历史键
        private bool _histOpen;
        private const int HistWidth = 226;

        private int _mode;                       // 0 标准 / 1 科学 / 2 程序员 / 3 日期 / 4 大写
        private static readonly string[] ModeNames = { "标准", "科学", "程序员", "日期计算", "大写" };
        private static readonly string[] ModeSubs =
        {
            "标准型　·　四则运算　·　支持键盘输入",
            "科学型　·　三角函数　·　对数指数　·　表达式运算",
            "程序员型　·　HEX / DEC / OCT / BIN　·　位运算",
            "日期计算　·　两个日期之差　·　日期加减",
            "大写　·　阿拉伯数字 → 中文大写金额　·　逐位大写"
        };
        // v1.6.1（用户：切换模式时框起的位置大小不要变化）：四种模式共用同一卡片宽度（按最宽的日期页取 720）。
        // 键位都是百分比列，只换内容不换框，切换时卡片像素级不动。
        private const int CardW = 720;

        public CalcTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            InitDates();
            BuildUi();
            Rebuild();
            RefreshHistory();
        }

        // ===================== 骨架 =====================
        private void BuildUi()
        {
            var wrap = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.PageBg,
                Padding = new Padding(16, 14, 16, 12)
            };

            var head = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.PageBg };
            var ico = new PictureBox
            {
                Left = 0, Top = 6, Width = 28, Height = 28, SizeMode = PictureBoxSizeMode.StretchImage,
                Image = Glyph.Make(GlyphKind.Calc, Theme.TealDark, 28, 1.7f)
            };
            var title = new Label
            {
                Text = "计算器", Left = 38, Top = 5, AutoSize = true,
                Font = Theme.F(15.75f, FontStyle.Bold), ForeColor = Theme.Ink
            };
            _sub = new Label
            {
                Text = ModeSubs[0], Left = 130, Top = 13, AutoSize = true,
                Font = Theme.F(10f), ForeColor = Theme.Sub
            };
            head.Controls.Add(ico); head.Controls.Add(title); head.Controls.Add(_sub);
            head.Layout += (s2, e2) => { _sub.Left = 38 + title.Width + 16; };

            _body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };
            _card = new RoundPanel
            {
                FillColor = Theme.CardBg, BorderColor = Theme.CardLine, Radius = -1,
                // v1.6.4（用户：左右留白不一样宽）：右内边距 4→14 与左侧对称，
                // 按键/显示区与卡片左右边各留 22px（14 卡片内边距 + 8 内容边距），左右等宽。
                Padding = new Padding(14, 12, 14, 12)
            };
            // 关键：卡片高度交给 Anchor（Top|Bottom）由框架跟随父容器拉伸，
            // 不能只靠手动 PlaceCard —— 窗口收缩时手工 Bounds 会留在旧高度，键盘末行被窗口切掉。
            // v1.6.3：高度只认 PlaceCard 一个真源。原来再加 Top|Bottom 锚定，
            // 框架会把卡片拉到父容器高度、PlaceCard 又设一次，两处写同一个值，
            // DrawToBitmap 强制重排时就会抢到「旧高度」，键盘末行被推出窗口。
            _card.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _body.Controls.Add(_card);
            // v1.6.3 修（用户：小窗口下键盘末行被窗口底边切掉）：
            // 只挂 Layout 时，窗口缩小时 _body 已变更而卡片高度还停在旧值 —— 卡片比页面高，
            // 键盘末行就顶到窗口外。Resize 一并挂上，并把卡片高度夹在可视区内。
            _body.Layout += (s3, e3) => PlaceCard();
            _body.Resize += (s3, e3) => { PlaceCard(); try { BeginInvoke((Action)PlaceCard); } catch { } };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg,
                ColumnCount = 1, RowCount = 2, Margin = new Padding(0), Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));    // 模式切换
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));    // 各模式内容

            // v1.6.4（用户：竖直方向对齐）：原来模式条是「百分比列 + 78 绝对列」的 TableLayoutPanel，
            // 六列总宽会超出可用宽度，末键被顶出条外 3~7px，左右都对不上显示区。
            // 改成普通 Panel + 手排：首键左缘 = 显示区左缘、末键右缘 = 显示区右缘，一条竖线拉到底。
            var bar = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBg, Margin = new Padding(0) };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var b = new RoundButton
                {
                    Text = ModeNames[i], StyleMode = i == 0 ? 1 : 2, TabStop = false,
                    Font = Theme.F(10.5f, i == 0 ? FontStyle.Bold : FontStyle.Regular),
                    ForeColor = Theme.Ink
                };
                b.Click += (s, e) => SelectMode(idx);
                _modeBtns[i] = b;
                bar.Controls.Add(b);
            }
            _histBtn = new RoundButton
            {
                Text = "历史", StyleMode = 2, TabStop = false,
                Font = Theme.F(10.5f), ForeColor = Theme.Ink
            };
            _barChips = new List<RoundButton>();
            for (int i = 0; i < 5; i++) _barChips.Add(_modeBtns[i]);
            _barChips.Add(_histBtn);
            _bar = bar;
            _histBtn.Click += (s, e) => ToggleHistory(!_histOpen);
            bar.Controls.Add(_histBtn);
            bar.Layout += (s, e) => LayoutBar();
            bar.Resize += (s, e) => LayoutBar();

            root.Controls.Add(bar, 0, 0);

            _stage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBg, Margin = new Padding(0) };
            // v1.6.4：显示区在各模式里带不同的 Margin，只有在舞台真排完版之后它的左缘才是最终值；
            // 排完再对一次竖线，日期计算模式就不会再差 4px。
            _stage.Layout += (s, e) => LayoutBar();
            root.Controls.Add(_stage, 0, 1);

            _histHost = BuildHistoryPanel();

            _outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, ColumnCount = 2, RowCount = 1,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            _outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _outer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0f));
            _outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _outer.Controls.Add(root, 0, 0);
            _outer.Controls.Add(_histHost, 1, 0);
            _card.Controls.Add(_outer);

            wrap.Controls.Add(_body);
            wrap.Controls.Add(head);
            Controls.Add(wrap);
            Resize += (s4, e4) => { PlaceCard(); try { BeginInvoke((Action)PlaceCard); } catch { } };
            PlaceCard();
        }

        private void PlaceCard()
        {
            if (_body == null || _card == null) return;
            int w = Math.Min(CardW + (_histOpen ? HistWidth : 0), Math.Max(1, _body.ClientSize.Width));
            int h = Math.Max(1, _body.ClientSize.Height);
            _card.Bounds = new Rectangle((_body.ClientSize.Width - w) / 2, 0, w, h);
            LayoutStdStack();
            LayoutBar();
            AlignHistory();
        }

        /// <summary>
        /// v1.6.4（用户：竖直方向对齐）：模式条手排。
        /// 目标只有一条：首键左缘 = 显示区左缘，末键右缘 = 显示区右缘（显示区自身带 4px 内容边距，
        /// 所以条的左右内缩也取 4），中间 8px 等缝，末键「历史」固定 78 宽。
        /// 用显示区实测坐标反推内缩，卡片宽度/历史栏开合/窗口缩放都能自洽。
        /// </summary>
        private void LayoutBar()
        {
            if (_bar == null || _barChips == null || _barChips.Count == 0) return;
            int W = _bar.ClientSize.Width, H = _bar.ClientSize.Height;
            if (W < 240 || H < 20) return;
            int inset = 4, gap = 8, histW = 78;
            // 显示区相对本条的左内缩（正常 = 4；取不到就按 4）
            if (_disp != null && _disp.Parent != null)
            {
                var p = _bar.PointToClient(_disp.PointToScreen(Point.Empty));
                inset = Math.Max(0, Math.Min(24, p.X));
            }
            int n = _barChips.Count;
            int flexible = n - 1;
            int avail = W - inset * 2 - gap * (n - 1) - histW;
            int cw = Math.Max(40, avail / Math.Max(1, flexible));
            int hh = Math.Max(16, H - 10);
            int x = inset;
            for (int i = 0; i < flexible; i++)
            {
                var c = _barChips[i];
                var b = new Rectangle(x, 2, cw, hh);
                if (c.Bounds != b) c.Bounds = b;
                x += cw + gap;
            }
            var lastChip = _barChips[n - 1];
            var lb = new Rectangle(W - inset - histW, 2, histW, hh);
            if (lastChip.Bounds != lb) lastChip.Bounds = lb;
        }

        /// <summary>
        /// v1.6.4（用户：历史栏下边界没对齐 —— 列表卡底边比键盘底高出一截）：
        /// 上一版用「host 高 − 实测坐标」倒算内缩，但首帧取到的 host 还是旧高度（窗口刚变大/刚打开历史栏时
        /// 比实际小 35px 的差值会整个加到下内缩上），于是列表卡底边被顶上去一截。
        /// 现在不使用任何实测高度，直接给与左侧同一套常量：
        /// 头行 = 模式条 46（chip 正好落在模式键那条 36px 带上）；
        /// 顶内缩 = 显示区自身 Margin（标准模式 0，其他模式 2）；
        /// 底内缩 = 键盘底留白（标准模式 20 = LayoutStdStack 的 bottomGap，其他模式 4 = 键自身 Margin）。
        /// 在 host.Layout 里应用，任何一次重排之后都成立。
        /// </summary>
        private void AlignHistory()
        {
            if (_histHead == null || _histWrap == null) return;
            if (_histHead.Height != ModeRowH) _histHead.Height = ModeRowH;
            // 底内缩 24 = 键盘底留白 20 + 按键自身 Margin 4：历史卡底边与「= 键」白块底边严格同一条线
            // v1.6.4（用户：科学 / 程序员模式历史卡底边比「=」键高一截）：非标准模式原来写 8，
            // 但键盘容器底到按键白块的留白只有「键自身 Margin 4」，多出的 4 就是把底边顶上去了 —— 改成 4。
            // 程序员模式顶内缩 0：进制条上边距已归 0，白块顶边 = 舞台上沿，历史卡顶边压在同一条线上
            // （第八轮：进制条上留白改由模式键自身 8px 下边距提供，这里跟着回到 0）。
            var pad = new Padding(0, _mode == 0 ? 0 : (_mode == 2 ? 0 : 2), 0, _mode == 0 ? 24 : 4);
            if (_histWrap.Padding != pad) _histWrap.Padding = pad;
        }

        /// <summary>
        /// v1.6.3：按卡片实际可用高度给「显示区 / 记忆键行 / 键盘」三段分高度。
        /// 规则：优先保住显示区 132 与键盘 6×28；不够就先压显示区（下限 96），再不够压记忆键行。
        /// 键盘最后一行的底边永远留 8px，不再贴窗口底。
        /// </summary>
        /// <summary>CI 取证：把标准模式三段实际分到的高度写出来。</summary>
        public string DumpFit()
        {
            if (_stdHost == null) return "calc mode=" + _mode + " (no std host)";
            return "calc mode=" + _mode +
                   " hostH=" + _stdHost.ClientSize.Height +
                   " disp=" + (_disp != null ? _disp.Height : -1) +
                   " mem=" + (_stdMemRow != null ? _stdMemRow.Height : -1) +
                   " pad=" + (_stdPad != null ? _stdPad.Height : -1);
        }

        /// <summary>CI 取证：历史栏列表卡的上下边，与左侧「显示区顶边 / 键盘末行底边」的像素差（都应为 0）。</summary>
        public string DumpHistAlign()
        {
            if (_histWrap == null || _histHead == null || _histHost == null || _outer == null || _stage == null)
                return "HIST not built";
            if (_histWrap.Controls.Count == 0) return "HIST no box";
            var box = _histWrap.Controls[0];
            int bt = _outer.PointToClient(box.PointToScreen(Point.Empty)).Y;
            int bb = bt + box.Height;
            // 左列「该模式最上面那一块」的顶边：历史卡必须与它同顶。
            // 标准 = 显示区；科学 = 显示区；程序员 = 舞台上沿（进制条那一排的容器顶）；大写 = 大框顶。
            int dt = -1;
            if (_mode == 4 && _upCard != null)
                dt = _outer.PointToClient(_upCard.PointToScreen(Point.Empty)).Y;
            else if (_mode == 2 && _baseBtns != null && _baseBtns[0] != null)
                dt = _outer.PointToClient(_baseBtns[0].PointToScreen(Point.Empty)).Y;   // 进制条白块顶
            else if (_disp != null)
                dt = _outer.PointToClient(_disp.PointToScreen(Point.Empty)).Y;
            // 按键白块底 = pad 底 − 按键 Margin 4（跟用户看到的「= 键」下边比，不再拿容器底自欺）
            int pb = _stdPad != null
                ? _outer.PointToClient(_stdPad.PointToScreen(new Point(0, _stdPad.Height))).Y - 4
                : _outer.PointToClient(_stage.PointToScreen(new Point(0, _stage.Height))).Y - 4;
            return "HIST box=" + bt + ".." + bb + " left=" + dt + ".." + pb +
                   " dTop=" + (bt - dt) + " dBot=" + (bb - pb) +
                   " hostH=" + _histHost.Height + " headH=" + _histHead.Height +
                   " pad=" + _histWrap.Padding.Top + "/" + _histWrap.Padding.Bottom;
        }

        /// <summary>CI 取证：显示区 / 记忆键行 / 键盘 / 历史卡 四条边是否落在同一组基线上。</summary>
        public string DumpStdAlign()
        {
            if (_stdHost == null || _disp == null || _stdPad == null || _stdMemRow == null) return "STD notab";
            // 所有矩形都换算到 _outer 同一坐标系（disp 在左列、历史卡在右列，拿 _stdHost 换会错位一整个列宽）
            var parent = (Control)_outer ?? _stdHost;
            Func<Control, Rectangle> r = c => new Rectangle(parent.PointToClient(c.PointToScreen(Point.Empty)), c.Size);
            var d = r(_disp); var m = r(_stdMemRow); var p = r(_stdPad);
            string extra = "";
            int dL = 0, dR = 0, dB = 0;
            if (_histWrap != null && _histWrap.Controls.Count > 0)
            {
                var box = _histWrap.Controls[0];
                var hr = r(box);
                // 左/右：显示区淡色块 vs 按键白块（pad 内的键还有 4px Margin）
                dL = d.Left - (p.Left + 4);
                dR = (p.Right - 4) - d.Right;
                // 底：历史卡底边 vs 「= 键」白块底边
                dB = (p.Bottom - 4) - hr.Bottom;
                extra = " hist=" + hr.Left + ".." + hr.Right + " bottom=" + hr.Bottom;
            }
            return "STD disp=" + d.Left + ".." + d.Right + " bottom=" + d.Bottom +
                   " mem=" + m.Left + ".." + m.Right +
                   " pad=" + p.Left + ".." + p.Right + " bottom=" + p.Bottom + extra +
                   " dL=" + dL + " dR=" + dR + " dB=" + dB;
        }

        /// <summary>
        /// CI 取证（用户：记忆键行 / 进制条 / 阿拉伯数字行「上下留白不等高」）：
        /// 每一条「带」的上下两个留白必须相等，返回 top / bot 两个值。
        /// 标准 = 显示区底 → 记忆键白块顶 / 记忆键白块底 → 键盘首行白块顶；
        /// 程序员 = 舞台顶 → 进制条白块顶 / 进制条白块底 → 显示区块顶；
        /// 大写 = 大框内顶 → 阿拉伯数字行顶 / 阿拉伯数字行底 → 金额大写出格顶。
        /// </summary>
        public string DumpGaps()
        {
            if (_outer == null) return "GAP none";
            Func<Control, Rectangle> r = c => new Rectangle(_outer.PointToClient(c.PointToScreen(Point.Empty)), c.Size);
            try
            {
                if (_mode == 0 && _disp != null && _stdMemRow != null && _stdPad != null && _stdMemRow.Controls.Count > 0)
                {
                    var mk = r(_stdMemRow.Controls[0]);
                    var padT = _stdPad as TableLayoutPanel;
                    var p0 = padT != null ? padT.GetControlFromPosition(0, 0) : null;
                    int top = mk.Top - r(_disp).Bottom;
                    int bot = p0 != null ? r(p0).Top - mk.Bottom : -999;
                    return "GAP std top=" + top + " bot=" + bot + " rowH=" + mk.Height;
                }
                if (_mode == 2 && _baseBtns != null && _disp != null && _stage != null)
                {
                    var bb = r(_baseBtns[0]);
                    int top = bb.Top - (_modeBtns != null && _modeBtns[0] != null ? r(_modeBtns[0]).Bottom : r(_stage).Top);
                    int bot = r(_disp).Top - bb.Bottom;
                    return "GAP prog top=" + top + " bot=" + bot + " rowH=" + bb.Height;
                }
                if (_mode == 4 && _upCard != null && _upChip != null && _upBoxA != null)
                {
                    var ch = r(_upChip);
                    int top = ch.Top - r(_upCard).Top - 1;      // 扣掉大框 1px 描边
                    int bot = r(_upBoxA).Top - ch.Bottom;
                    return "GAP upper top=" + top + " bot=" + bot + " rowH=" + ch.Height;
                }
            }
            catch { }
            return "GAP n/a";
        }

        /// <summary>CI 取证：逐模式（0 标准 / 1 科学 / 2 程序员 / 3 日期 / 4 大写）把边线与留白全量倒一遍。</summary>
        public string DebugDumpAllAlign()
        {
            var sb = new System.Text.StringBuilder();
            int keepMode = _mode; bool keepHist = _histOpen;
            for (int i = 0; i < 5; i++)
            {
                DebugSetMode(i);
                if (i != 3 && !_histOpen) DebugToggleHistory(true);
                if (_stage != null) _stage.PerformLayout();
                if (_outer != null) _outer.PerformLayout();
                Application.DoEvents();
                sb.AppendLine("MODE " + i + " " + DumpGaps() + " | " + DumpHistAlign());
                sb.AppendLine("MODE " + i + " " + DumpStdAlign());
                sb.AppendLine("MODE " + i + " " + DumpBarLine());
            }
            DebugSetMode(keepMode);
            if (_histOpen != keepHist) DebugToggleHistory(keepHist);
            return sb.ToString();
        }

        /// <summary>v1.6.4 探针：模式条首键左缘 / 末键右缘 与显示区左右边框的差（都应 = 0）。</summary>
        internal string DumpBarLine()
        {
            if (_bar == null || _barChips == null || _barChips.Count == 0 || _disp == null) return "BARL none";
            Func<Control, Rectangle> r = c => new Rectangle(_card.PointToClient(c.PointToScreen(Point.Empty)), c.Size);
            var d = r(_disp);
            var f = r(_barChips[0]);
            var l = r(_barChips[_barChips.Count - 1]);
            return "BARL dL=" + (f.Left - d.Left) + " dR=" + (l.Right - d.Right) +
                   " chipL=" + f.Left + " chipR=" + l.Right + " disp=" + d.Left + ".." + d.Right;
        }

        /// <summary>v1.6.3：CI 性能探针——切模式耗时，每个模式跑 3 轮取中位数（首轮含首次构建）。</summary>
        internal string MeasureModes()
        {
            var acc = new Dictionary<int, List<double>>();
            foreach (int k in new[] { 1, 2, 3, 0 }) acc[k] = new List<double>();
            for (int rep = 0; rep < 3; rep++)
            {
                foreach (int idx in new[] { 1, 2, 3, 0 })
                {
                    var t = System.Diagnostics.Stopwatch.StartNew();
                    SelectMode(idx);
                    Application.DoEvents();
                    t.Stop();
                    acc[idx].Add(t.Elapsed.TotalMilliseconds);
                }
            }
            var sb = new System.Text.StringBuilder("modes");
            foreach (int idx in new[] { 0, 1, 2, 3 })
            {
                var v = new List<double>(acc[idx]); v.Sort();
                sb.Append(" m" + idx + "=" + v[v.Count / 2].ToString("0") + "ms");
            }
            return sb.ToString();
        }

        private void SelectMode(int idx)
        {            if (idx == _mode) return;
            _mode = idx;
            for (int i = 0; i < 5; i++)
            {
                _modeBtns[i].StyleMode = i == idx ? 1 : 2;
                _modeBtns[i].Font = Theme.F(10.5f, i == idx ? FontStyle.Bold : FontStyle.Regular);
                _modeBtns[i].Invalidate();
            }
            _sub.Text = ModeSubs[idx];
            if (idx == 3 && _histOpen) ToggleHistory(false);
            _histBtn.Enabled = idx != 3;
            PlaceCard();
            Rebuild();
        }

        /// <summary>CI 取证用：直接切到第 idx 个模式（0 标准 / 1 科学 / 2 程序员 / 3 日期），不做过渡动画。</summary>
        public void DebugSetMode(int idx)
        {
            if (idx < 0 || idx > 4) return;
            SelectMode(idx);
        }

        public static string DebugModeName(int idx) { return idx >= 0 && idx < 5 ? ModeNames[idx] : "?"; }

        /// <summary>CI 取证用：开/关历史栏（截图核对历史面板宽度与列表排版）。</summary>
        public void DebugToggleHistory(bool open) { ToggleHistory(open); }

        /// <summary>CI 取证用：塞几条示例记录，截图能看清列表排版（不进用户真实历史也不落盘）。</summary>
        public void DebugSeedHistory()
        {
            CalcHistory.OverridePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "toolbox_shot_hist.txt");
            try { System.IO.File.Delete(CalcHistory.OverridePath); } catch { }
            CalcHistory.ResetCache();
            CalcHistory.Add("2+3×4", "14");
            CalcHistory.Add("(1+2)×3", "9");
            CalcHistory.Add("sin30", "0.5");
            // 多塞几条：让列表超出一屏，截图才能核对右侧细条（v1.6.1）
            for (int i = 0; i < 12; i++) CalcHistory.Add("125 × " + (i + 3), (125 * (i + 3)).ToString(CultureInfo.InvariantCulture));
            RefreshHistory();
        }

        /// <summary>按当前模式重建内容区（切换模式时整块清掉重画，避免残留控件分层错乱）。</summary>
        private void Rebuild()
        {
            foreach (Control c in _stage.Controls) c.Dispose();
            _stage.Controls.Clear();
            _disp = null;
            _stdStack = null; _stdHost = null; _stdMemRow = null; _stdPad = null;   // 每次重建重新挂引用

            switch (_mode)
            {
                case 0: BuildStandard(); break;
                case 1: BuildSci(); break;
                case 2: BuildProg(); break;
                case 3: BuildDate(); break;
                default: BuildUpper(); break;
            }
            RefreshDisplay();
            LayoutStdStack();
        }

        // ===================== 标准 =====================
        private void BuildStandard()
        {
            // v1.6.3（用户：键盘末行贴窗口底）：
            // 原来「显示区 132 + 记忆键行 40 + 键盘 100%」三段用 TableLayoutPanel 分行，
            // 两个 Absolute 行会被 TLP 按内容最小高度撑大（实测 132 被排成 158），
            // 键盘被整体下推 20 多像素，末行顶到窗口外。
            // 改成普通 Panel + 手工 SetBounds：三段高度在 LayoutStdStack 里一次算清，
            // 键盘底边固定留 8px，不依赖任何布局控件的内部规则。
            var stack = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBg };
            _stdHost = stack;

            _disp = NewDisplay(new Padding(4, 2, 4, 8));
            _disp.Dock = DockStyle.None;
            stack.Controls.Add(_disp);

            var memRow = new TableLayoutPanel
            {
                BackColor = Theme.CardBg, ColumnCount = 6, RowCount = 1,
                Margin = new Padding(0), Padding = new Padding(0), Dock = DockStyle.None
            };
            for (int i = 0; i < 6; i++) memRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6f));
            string[] memKeys = { "MC", "MR", "M+", "M−", "MS", "M˅" };
            Action[] memActs = { MemClear, MemRecall, MemAdd, MemSub, MemStore, MemDropDown };
            for (int i = 0; i < memKeys.Length; i++)
            {
                var b = Key(memKeys[i], 4, memActs[i], 9.5f);
                // v1.6.4（用户：记忆键行上下留白不等高）：原来上 2 下 4 —— 记忆键与显示区只隔 2px、
                // 与下面的键盘隔 8px，看着就是这条被压在上沿。改成上 8 下 4（+键盘键自身 Margin 4 = 8），
                // 上下一律 8，与键与键之间的 8 同一节奏。
                b.Margin = new Padding(4, 8, 4, 4);
                memRow.Controls.Add(b, i, 0);
            }
            stack.Controls.Add(memRow);
            _stdMemRow = memRow;

            var pad = Grid(4, 6);
            pad.Dock = DockStyle.None;
            pad.Controls.Add(Key("%", 4, Percent, 13f), 0, 0);
            pad.Controls.Add(Key("CE", 4, ClearEntry, 11.5f), 1, 0);
            pad.Controls.Add(Key("C", 4, ClearAll, 11.5f), 2, 0);
            pad.Controls.Add(BackKey(), 3, 0);
            pad.Controls.Add(Key("1/x", 4, Reciprocal, 11.5f), 0, 1);
            pad.Controls.Add(Key("x²", 4, Square, 11.5f), 1, 1);
            pad.Controls.Add(Key("√x", 4, Sqrt, 11.5f), 2, 1);
            pad.Controls.Add(Key("÷", 3, () => PressOp('÷'), 16f), 3, 1);
            pad.Controls.Add(Key("7", 5, () => Digit("7"), 15f), 0, 2);
            pad.Controls.Add(Key("8", 5, () => Digit("8"), 15f), 1, 2);
            pad.Controls.Add(Key("9", 5, () => Digit("9"), 15f), 2, 2);
            pad.Controls.Add(Key("×", 3, () => PressOp('×'), 16f), 3, 2);
            pad.Controls.Add(Key("4", 5, () => Digit("4"), 15f), 0, 3);
            pad.Controls.Add(Key("5", 5, () => Digit("5"), 15f), 1, 3);
            pad.Controls.Add(Key("6", 5, () => Digit("6"), 15f), 2, 3);
            pad.Controls.Add(Key("−", 3, () => PressOp('−'), 16f), 3, 3);
            pad.Controls.Add(Key("1", 5, () => Digit("1"), 15f), 0, 4);
            pad.Controls.Add(Key("2", 5, () => Digit("2"), 15f), 1, 4);
            pad.Controls.Add(Key("3", 5, () => Digit("3"), 15f), 2, 4);
            pad.Controls.Add(Key("+", 3, () => PressOp('+'), 16f), 3, 4);
            pad.Controls.Add(Key("±", 4, Negate, 14f), 0, 5);
            pad.Controls.Add(Key("0", 5, () => Digit("0"), 15f), 1, 5);
            pad.Controls.Add(Key(".", 5, Dot, 15f), 2, 5);
            pad.Controls.Add(Key("=", 1, Equals, 16f), 3, 5);
            stack.Controls.Add(pad);
            _stdPad = pad;

            stack.Layout += (s6, e6) => LayoutStdStack();
            stack.Resize += (s6, e6) => LayoutStdStack();
            _stage.Controls.Add(stack);
            LayoutStdStack();
        }

        /// <summary>
        /// 标准模式三段定位：显示区 / 记忆键行 / 键盘。
        /// 规则：优先保显示区 132 且键盘 6×28，不够先压显示区（下限 96），再不够压记忆键行；
        /// 键盘底边永远留 8px —— 这一条就是「末行不再贴窗口底」。
        /// </summary>
        private void LayoutStdStack()
        {
            if (_stdHost == null || _disp == null || _stdMemRow == null || _stdPad == null) return;
            int H = _stdHost.ClientSize.Height, W = _stdHost.ClientSize.Width;
            if (H <= 40 || W <= 40) return;

            const int padNeedMin = 168;    // 键盘 6 行 × 28（键面 20 + 上下各 4）
            // v1.6.3：8px 太窄，末行仍然贴着窗口底边走。留 20px，
            // 600 高时键盘压到 32px/行（键面 24），末行离窗口底正好一条留白。
            const int bottomGap = 20;
            // v1.6.4：记忆键行自身高 44（键面 32 = 44 − 上 8 − 下 4），上下各留 8。
            int memH = H >= 430 ? 44 : 36;
            int dispH = 132;
            int padH = H - memH - dispH - bottomGap;
            if (padH < padNeedMin)
            {
                dispH = Math.Max(96, H - memH - padNeedMin - bottomGap);
                padH = H - memH - dispH - bottomGap;
            }
            if (padH < 96) padH = 96;

            // v1.6.3（用户用箭头指了显示区左缘、记忆键左缘、键盘右缘）：
            // 三段统一左右内缩 4 = 按键自身 Margin 4，这样显示区淡色块与按键外缘落在同一条竖线上。
            const int sideIn = 4;         // 键盘容器自身的外边距
            const int keyIn = 4;          // 按键 Margin 4：按键白块的左右边线在容器内再进 4
            int cw = Math.Max(40, W - sideIn * 2);
            // 显示区淡色块铺满自身控件，所以控件要落在「按键白块」那两条线上（sideIn+keyIn），
            // 而不是落在容器线上 —— 否则淡色块比按键网格每侧宽出 4px，看着就是没对齐。
            int inX = sideIn + keyIn;
            int inW = Math.Max(40, W - inX * 2);
            _disp.SetBounds(inX, 0, inW, dispH);
            _stdMemRow.SetBounds(sideIn, dispH, cw, memH);
            _stdPad.SetBounds(sideIn, dispH + memH, cw, padH);
        }

        // ===================== 科学 =====================
        private void BuildSci()
        {
            var stack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg,
                ColumnCount = 1, RowCount = 2, Margin = new Padding(0), Padding = new Padding(0)
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 132f));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _disp = NewDisplay(new Padding(4, 2, 4, 8));
            stack.Controls.Add(_disp, 0, 0);

            var pad = Grid(5, 9);
            // 三角
            pad.Controls.Add(Key("sin", 4, () => SciUnary("sin"), 10.5f), 0, 0);
            pad.Controls.Add(Key("cos", 4, () => SciUnary("cos"), 10.5f), 1, 0);
            pad.Controls.Add(Key("tan", 4, () => SciUnary("tan"), 10.5f), 2, 0);
            pad.Controls.Add(Key("ln", 4, () => SciUnary("ln"), 11f), 3, 0);
            pad.Controls.Add(Key("log", 4, () => SciUnary("log"), 11f), 4, 0);
            pad.Controls.Add(Key("asin", 4, () => SciUnary("asin"), 10.5f), 0, 1);
            pad.Controls.Add(Key("acos", 4, () => SciUnary("acos"), 10.5f), 1, 1);
            pad.Controls.Add(Key("atan", 4, () => SciUnary("atan"), 10.5f), 2, 1);
            pad.Controls.Add(Key("xʸ", 4, () => SciOp('^'), 12f), 3, 1);
            pad.Controls.Add(Key("n!", 4, SciFact, 12f), 4, 1);
            pad.Controls.Add(Key("sinh", 4, () => SciUnary("sinh"), 10f), 0, 2);
            pad.Controls.Add(Key("cosh", 4, () => SciUnary("cosh"), 10f), 1, 2);
            pad.Controls.Add(Key("tanh", 4, () => SciUnary("tanh"), 10f), 2, 2);
            pad.Controls.Add(Key("√", 4, () => SciUnary("sqrt"), 13f), 3, 2);
            pad.Controls.Add(Key("x²", 4, () => SciUnary("sqr"), 12f), 4, 2);
            pad.Controls.Add(Key("π", 4, () => SciConst("π"), 13f), 0, 3);
            pad.Controls.Add(Key("e", 4, () => SciConst("e"), 13f), 1, 3);
            pad.Controls.Add(Key("1/x", 4, () => SciUnary("recip"), 11f), 2, 3);
            pad.Controls.Add(Key("mod", 4, () => SciOp('m'), 11f), 3, 3);
            pad.Controls.Add(Key("%", 4, SciPercent, 13f), 4, 3);
            pad.Controls.Add(Key("(", 4, SciOpen, 14f), 0, 4);
            pad.Controls.Add(Key(")", 4, SciClose, 14f), 1, 4);
            pad.Controls.Add(BackKey(), 2, 4);
            pad.Controls.Add(Key("CE", 4, SciClearEntry, 11.5f), 3, 4);
            pad.Controls.Add(Key("C", 4, SciClearAll, 11.5f), 4, 4);
            // 数字区
            pad.Controls.Add(Key("7", 5, () => SciDigit("7"), 15f), 0, 5);
            pad.Controls.Add(Key("8", 5, () => SciDigit("8"), 15f), 1, 5);
            pad.Controls.Add(Key("9", 5, () => SciDigit("9"), 15f), 2, 5);
            pad.Controls.Add(Key("÷", 3, () => SciOp('÷'), 16f), 3, 5);
            var deg = Key("DEG", 4, ToggleDeg, 11f);
            pad.Controls.Add(deg, 4, 5);
            _degBtn = deg;
            pad.Controls.Add(Key("4", 5, () => SciDigit("4"), 15f), 0, 6);
            pad.Controls.Add(Key("5", 5, () => SciDigit("5"), 15f), 1, 6);
            pad.Controls.Add(Key("6", 5, () => SciDigit("6"), 15f), 2, 6);
            pad.Controls.Add(Key("×", 3, () => SciOp('×'), 16f), 3, 6);
            pad.Controls.Add(Key("±", 4, SciNegate, 14f), 4, 6);
            pad.Controls.Add(Key("1", 5, () => SciDigit("1"), 15f), 0, 7);
            pad.Controls.Add(Key("2", 5, () => SciDigit("2"), 15f), 1, 7);
            pad.Controls.Add(Key("3", 5, () => SciDigit("3"), 15f), 2, 7);
            pad.Controls.Add(Key("−", 3, () => SciOp('−'), 16f), 3, 7);
            var eq = Key("=", 1, SciEquals, 16f);
            eq.Margin = new Padding(5);
            pad.Controls.Add(eq, 4, 7);
            pad.SetRowSpan(eq, 2);
            var zero = Key("0", 5, () => SciDigit("0"), 15f);
            pad.Controls.Add(zero, 0, 8);
            pad.SetColumnSpan(zero, 2);                       // 0 占两格，与 ÷ × − + 竖列对齐
            pad.Controls.Add(Key(".", 5, SciDot, 15f), 2, 8);
            pad.Controls.Add(Key("+", 3, () => SciOp('+'), 16f), 3, 8);

            stack.Controls.Add(pad, 0, 1);
            _stage.Controls.Add(stack);
            UpdateDegText();
        }

        private RoundButton _degBtn;

        private void ToggleDeg()
        {
            _sci.Deg = !_sci.Deg;
            UpdateDegText();
            RefreshDisplay();
        }

        private void UpdateDegText()
        {
            if (_degBtn == null) return;
            _degBtn.Text = _sci.Deg ? "DEG" : "RAD";
            _degBtn.Invalidate();
        }

        // ===================== 程序员 =====================
        private void BuildProg()
        {
            var stack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg,
                ColumnCount = 1, RowCount = 4, Margin = new Padding(0), Padding = new Padding(0)
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));   // 进制切换（v1.6.4：38→36，上下各 8：上靠模式键自身 8px 下边距，下靠本行 4 + 显示区 4）
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 118f));  // 显示
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));   // 字长
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));   // 键盘

            // 进制：HEX / DEC / OCT / BIN
            var baseRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, ColumnCount = 4, RowCount = 1,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            for (int i = 0; i < 4; i++) baseRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            string[] codes = { "HEX", "DEC", "OCT", "BIN" };
            _baseBtns = new RoundButton[4];
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var b = new RoundButton
                {
                    Text = codes[i], Dock = DockStyle.Fill, TabStop = false,
                    StyleMode = codes[i] == _prog.BaseCode ? 1 : 2,
                    Margin = new Padding(4, 0, 4, 4), Font = Theme.F(9.5f, FontStyle.Bold),
                    ForeColor = Theme.Ink
                };
                b.Click += (s, e) => SetBase(codes[idx]);
                _baseBtns[i] = b;
                baseRow.Controls.Add(b, i, 0);
            }
            stack.Controls.Add(baseRow, 0, 0);

            // v1.6.4（用户：进制条上下留白不等高）：上 8（模式键下边距 8 + 本行 Margin 0）、下 8（本行 Margin 4 + 显示区 Margin 4）
            _disp = NewDisplay(new Padding(4, 4, 4, 8));
            stack.Controls.Add(_disp, 0, 1);

            // 字长：8 / 16 / 32 / 64
            var wordRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, ColumnCount = 4, RowCount = 1,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            for (int i = 0; i < 4; i++) wordRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            int[] bits = { 8, 16, 32, 64 };
            _wordBtns = new RoundButton[4];
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var b = new RoundButton
                {
                    Text = bits[i] + " 位", Dock = DockStyle.Fill, TabStop = false,
                    StyleMode = bits[i] == _prog.Word ? 1 : 2,
                    Margin = new Padding(4, 0, 4, 4), Font = Theme.F(9f),
                    ForeColor = Theme.Ink
                };
                b.Click += (s, e) => SetWord(bits[idx]);
                _wordBtns[i] = b;
                wordRow.Controls.Add(b, i, 0);
            }
            stack.Controls.Add(wordRow, 0, 2);

            var pad = Grid(5, 7);
            // 十六进制字母
            string[] hex = { "A", "B", "C", "D", "E" };
            for (int i = 0; i < 5; i++)
            {
                string h = hex[i];
                var b = Key(h, 5, () => ProgDigit(h), 14f);
                pad.Controls.Add(b, i, 0);
            }
            _hexKeys = new List<RoundButton>();
            foreach (Control c in pad.Controls) if (c is RoundButton rb) _hexKeys.Add(rb);

            pad.Controls.Add(Key("F", 5, () => ProgDigit("F"), 14f), 0, 1);
            pad.Controls.Add(Key("LSH", 4, () => ProgOp('L'), 10.5f), 1, 1);
            pad.Controls.Add(Key("RSH", 4, () => ProgOp('R'), 10.5f), 2, 1);
            pad.Controls.Add(Key("AND", 4, () => ProgOp('&'), 10.5f), 3, 1);
            pad.Controls.Add(Key("OR", 4, () => ProgOp('|'), 10.5f), 4, 1);

            pad.Controls.Add(Key("XOR", 4, () => ProgOp('^'), 10.5f), 0, 2);
            pad.Controls.Add(Key("NOT", 4, ProgNot, 10.5f), 1, 2);
            pad.Controls.Add(Key("CE", 4, ProgClearEntry, 11.5f), 2, 2);
            pad.Controls.Add(Key("C", 4, ProgClearAll, 11.5f), 3, 2);
            pad.Controls.Add(BackKey(), 4, 2);

            pad.Controls.Add(Key("7", 5, () => ProgDigit("7"), 15f), 0, 3);
            pad.Controls.Add(Key("8", 5, () => ProgDigit("8"), 15f), 1, 3);
            pad.Controls.Add(Key("9", 5, () => ProgDigit("9"), 15f), 2, 3);
            pad.Controls.Add(Key("÷", 3, () => ProgOp('/'), 16f), 3, 3);
            pad.Controls.Add(Key("±", 4, ProgNegate, 14f), 4, 3);

            pad.Controls.Add(Key("4", 5, () => ProgDigit("4"), 15f), 0, 4);
            pad.Controls.Add(Key("5", 5, () => ProgDigit("5"), 15f), 1, 4);
            pad.Controls.Add(Key("6", 5, () => ProgDigit("6"), 15f), 2, 4);
            pad.Controls.Add(Key("×", 3, () => ProgOp('*'), 16f), 3, 4);
            var eq2 = Key("=", 1, ProgEquals, 16f);
            pad.Controls.Add(eq2, 4, 4);
            pad.SetRowSpan(eq2, 3);

            pad.Controls.Add(Key("1", 5, () => ProgDigit("1"), 15f), 0, 5);
            pad.Controls.Add(Key("2", 5, () => ProgDigit("2"), 15f), 1, 5);
            pad.Controls.Add(Key("3", 5, () => ProgDigit("3"), 15f), 2, 5);
            pad.Controls.Add(Key("−", 3, () => ProgOp('-'), 16f), 3, 5);

            var pz = Key("0", 5, () => ProgDigit("0"), 15f);
            pad.Controls.Add(pz, 0, 6);
            pad.SetColumnSpan(pz, 2);
            var pplus = Key("+", 3, () => ProgOp('+'), 16f);
            pad.Controls.Add(pplus, 2, 6);
            pad.SetColumnSpan(pplus, 2);

            stack.Controls.Add(pad, 0, 3);
            // v1.6.8（用户截图：960x600 下程序员键盘最后一行「0 / +」被窗口切掉）：
            // 原来显示区写死 118，窗口一矮就把键盘挤出可视区。这里按可用高度压缩显示区
            // （最低 88），把高度让给键盘，保证 7 行键至少各 30px。
            stack.Layout += (s, e) =>
            {
                int H = stack.ClientSize.Height;
                if (H <= 0) return;
                const int baseH = 36, wordH = 34, padMin = 7 * 30, bottomGap = 8;
                int disp = H - baseH - wordH - padMin - bottomGap;
                if (disp > 118) disp = 118;
                if (disp < 88) disp = 88;
                if ((int)stack.RowStyles[1].Height != disp) stack.RowStyles[1].Height = disp;
            };
            _stage.Controls.Add(stack);
            ApplyBaseKeyState();
        }

        private RoundButton[] _baseBtns, _wordBtns;
        private List<RoundButton> _hexKeys;

        private void SetBase(string code)
        {
            _prog.SetBase(code);
            for (int i = 0; i < _baseBtns.Length; i++)
            {
                bool on = _baseBtns[i].Text == code;
                _baseBtns[i].StyleMode = on ? 1 : 2;
                _baseBtns[i].Font = Theme.F(9.5f, FontStyle.Bold);
                _baseBtns[i].Invalidate();
            }
            ApplyBaseKeyState();
            RefreshDisplay();
        }

        private void SetWord(int bits)
        {
            _prog.SetWord(bits);
            int[] b = { 8, 16, 32, 64 };
            for (int i = 0; i < _wordBtns.Length; i++)
            {
                _wordBtns[i].StyleMode = b[i] == bits ? 1 : 2;
                _wordBtns[i].Invalidate();
            }
            RefreshDisplay();
        }

        /// <summary>当前进制下无效的字母键（BIN 下 A–F 全灰、DEC 下全灰、OCT 下 A–F 全灰）置灰。</summary>
        private void ApplyBaseKeyState()
        {
            if (_hexKeys == null) return;
            int radix = ProgEngine.Radix(_prog.BaseCode);
            foreach (var k in _hexKeys)
            {
                int d = k.Text[0] - 'A' + 10;
                k.Enabled = d < radix;
                k.Invalidate();
            }
        }

        // ===================== 日期计算 =====================
        private PlainBox _d1y, _d1m, _d1d, _d2y, _d2m, _d2d;
        private PlainBox _d3y, _d3m, _d3d, _d3n;
        private Label _lblDiff, _lblDiffStat, _lblDiffSub, _lblShift, _lblShiftStat, _lblShiftSub;
        private RoundButton _btnPlus, _btnUnit;
        private string _shiftUnit = "天";
        private bool _shiftPlus = true;

        private void InitDates()
        {
            var t = DateTime.Today;
            _dateA = new DateTime(t.Year, 1, 1);
            _dateB = t;
            _dateShift = t;
        }

        private DateTime _dateA, _dateB, _dateShift;

        private void BuildDate()
        {
            var stack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg,
                ColumnCount = 1, RowCount = 2, Margin = new Padding(0), Padding = new Padding(0)
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 52f));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 48f));

            // ---- 卡 1：两个日期之差 ----
            var c1 = new RoundPanel
            {
                FillColor = Theme.ResultBg, BorderColor = Theme.ResultLine, Radius = -1,
                Dock = DockStyle.Fill, Margin = new Padding(4, 2, 4, 10), Padding = new Padding(16, 12, 16, 12)
            };
            var l1 = new Label
            {
                Text = "两个日期之差", Dock = DockStyle.Top, Height = 24, AutoSize = false,
                Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Ink
            };
            var row1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, Height = 40, BackColor = Theme.ResultBg,
                FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0)
            };
            row1.Controls.Add(Cap("起始"));
            _d1y = DateBox(out _d1m, out _d1d, row1, _dateA);
            _d1y.Name = "DateYearStart";               // UIA AutomationId
            _d1y.AccessibleName = "DateYearStart";     // UIA Name（默认取 Text，这里给稳定标识，供 CI 造选中态）
            row1.Controls.Add(Cap("结束", 14));
            _d2y = DateBox(out _d2m, out _d2d, row1, _dateB);

            _lblDiff = new Label
            {
                Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = Theme.Ink, Text = "", Margin = new Padding(0)
            };
            _lblDiffStat = new Label
            {
                Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.F(13f, FontStyle.Bold), ForeColor = Theme.TealDark, Text = "", Margin = new Padding(0)
            };
            _lblDiffSub = new Label
            {
                Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.F(9.5f), ForeColor = Theme.Sub, Text = "", Margin = new Padding(0)
            };
            var res1 = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.ResultBg, ColumnCount = 1, RowCount = 3,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            res1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            res1.RowStyles.Add(new RowStyle(SizeType.Percent, 56f));
            res1.RowStyles.Add(new RowStyle(SizeType.Percent, 22f));
            res1.RowStyles.Add(new RowStyle(SizeType.Percent, 22f));
            res1.Controls.Add(_lblDiff, 0, 0);
            res1.Controls.Add(_lblDiffStat, 0, 1);
            res1.Controls.Add(_lblDiffSub, 0, 2);

            var line1 = new HairLine { Dock = DockStyle.Top, LineColor = Theme.ResultLine };
            c1.Controls.Add(res1);
            c1.Controls.Add(line1);
            c1.Controls.Add(row1);
            c1.Controls.Add(l1);

            // ---- 卡 2：日期加减 ----
            var c2 = new RoundPanel
            {
                FillColor = Theme.ResultBg, BorderColor = Theme.ResultLine, Radius = -1,
                Dock = DockStyle.Fill, Margin = new Padding(4, 0, 4, 2), Padding = new Padding(16, 12, 16, 12)
            };
            var l2 = new Label
            {
                Text = "日期加减", Dock = DockStyle.Top, Height = 24, AutoSize = false,
                Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Ink
            };
            var row2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, Height = 40, BackColor = Theme.ResultBg,
                FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0)
            };
            row2.Controls.Add(Cap("基准"));
            _d3y = DateBox(out _d3m, out _d3d, row2, _dateShift);
            _btnPlus = new RoundButton
            {
                Text = "+", Width = 44, Height = 30, StyleMode = 1, TabStop = false,
                Margin = new Padding(14, 5, 4, 0), Font = Theme.F(12f, FontStyle.Bold)
            };
            _btnPlus.Click += (s, e) => { _shiftPlus = !_shiftPlus; SyncShiftButtons(); CalcShift(); };
            row2.Controls.Add(_btnPlus);
            _d3n = DateField(row2, "30", 62);
            _d3n.TextChanged += (s, e) => CalcShift();
            _btnUnit = new RoundButton
            {
                Text = "天", Width = 58, Height = 30, StyleMode = 2, TabStop = false,
                Margin = new Padding(8, 5, 4, 0), Font = Theme.F(10.5f)
            };
            _btnUnit.Click += (s, e) => CycleUnit();
            row2.Controls.Add(_btnUnit);

            _lblShift = new Label
            {
                Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold), ForeColor = Theme.Ink, Text = "", Margin = new Padding(0)
            };
            _lblShiftStat = new Label
            {
                Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.F(13f, FontStyle.Bold), ForeColor = Theme.TealDark, Text = "", Margin = new Padding(0)
            };
            _lblShiftSub = new Label
            {
                Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.F(9.5f), ForeColor = Theme.Sub, Text = "", Margin = new Padding(0)
            };
            var res2 = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.ResultBg, ColumnCount = 1, RowCount = 3,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            res2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            res2.RowStyles.Add(new RowStyle(SizeType.Percent, 56f));
            res2.RowStyles.Add(new RowStyle(SizeType.Percent, 22f));
            res2.RowStyles.Add(new RowStyle(SizeType.Percent, 22f));
            res2.Controls.Add(_lblShift, 0, 0);
            res2.Controls.Add(_lblShiftStat, 0, 1);
            res2.Controls.Add(_lblShiftSub, 0, 2);

            var line2 = new HairLine { Dock = DockStyle.Top, LineColor = Theme.ResultLine };
            c2.Controls.Add(res2);
            c2.Controls.Add(line2);
            c2.Controls.Add(row2);
            c2.Controls.Add(l2);

            stack.Controls.Add(c1, 0, 0);
            stack.Controls.Add(c2, 0, 1);
            _stage.Controls.Add(stack);

            CalcDiff();
            CalcShift();
        }

        /// <summary>说明文字：与质量页/插入页输入框左侧的标签同一套（10.5pt Sub 色、30 高、中间左对齐），
        /// 这样和旁边的 30 高输入壳同一条中线，不再是各自 9px 硬凑的 top。</summary>
        private static Label Cap(string text, int leftGap = 0)
        {
            return new Label
            {
                Text = text, AutoSize = false, Height = RoundFrame.FieldH, Width = TextRenderer.MeasureText(text, Theme.F(10.5f)).Width + 2,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.F(10.5f), ForeColor = Theme.Sub,
                Margin = new Padding(leftGap, 5, 6, 0)
            };
        }

        private PlainBox DateBox(out PlainBox month, out PlainBox day, Control host, DateTime init)
        {
            var y = DateField(host, init.Year.ToString("0000"), 58);
            var m = DateField(host, init.Month.ToString("00"), 40);
            var d = DateField(host, init.Day.ToString("00"), 40);
            month = m; day = d;
            y.TextChanged += (s, e) => OnDateEdited();
            m.TextChanged += (s, e) => OnDateEdited();
            d.TextChanged += (s, e) => OnDateEdited();
            return y;
        }

        /// <summary>日期小框：v1.6.3 修（用户：没有统一选中填充色）——原生 TextBox 的选区是系统蓝，
        /// 换成全站统一的 PlainBox（自绘选区底 + 主题青光标），外面套同一个圆角输入壳，
        /// 与公差/质量/单位页的输入框完全同一套观感。</summary>
        private PlainBox DateField(Control host, string text, int w)
        {
            var t = new PlainBox
            {
                Width = w, Height = RoundFrame.FieldH - 2, Text = text, TextAlign = HorizontalAlignment.Center,
                Font = Theme.F(10.5f), BackColor = Theme.CardBg, ForeColor = Theme.Ink
            };
            var shell = RoundInputs.WrapField(t, new Rectangle(0, 0, w + RoundFrame.TextInset + 2, RoundFrame.FieldH));
            shell.Margin = new Padding(0, 5, 6, 0);
            host.Controls.Add(shell);
            return t;
        }

        private void OnDateEdited()
        {
            DateTime a, b;
            if (DateCalc.TryParse(_d1y.Text, _d1m.Text, _d1d.Text, out a)) _dateA = a;
            if (DateCalc.TryParse(_d2y.Text, _d2m.Text, _d2d.Text, out b)) _dateB = b;
            DateTime c;
            if (DateCalc.TryParse(_d3y.Text, _d3m.Text, _d3d.Text, out c)) _dateShift = c;
            CalcDiff();
            CalcShift();
        }

        private void CalcDiff()
        {
            if (_lblDiff == null) return;
            DateTime a, b;
            if (!DateCalc.TryParse(_d1y.Text, _d1m.Text, _d1d.Text, out a) ||
                !DateCalc.TryParse(_d2y.Text, _d2m.Text, _d2d.Text, out b))
            {
                _lblDiff.Text = "—";
                _lblDiffStat.Text = "";
                _lblDiffSub.Text = "请填写有效的年 / 月 / 日";
                return;
            }
            int y, m, d;
            DateCalc.Diff(a, b, out y, out m, out d);
            _lblDiff.Text = Math.Abs(y) + " 年 " + Math.Abs(m) + " 个月 " + Math.Abs(d) + " 天";
            int total = Math.Abs((int)(b.Date - a.Date).TotalDays);
            _lblDiffStat.Text = "共 " + total.ToString(CultureInfo.InvariantCulture) + " 天"
                + "　·　折合 " + (total / 7).ToString(CultureInfo.InvariantCulture) + " 周 "
                + (total % 7).ToString(CultureInfo.InvariantCulture) + " 天";
            _lblDiffSub.Text = a.ToString("yyyy-MM-dd") + "（" + DateCalc.WeekName(a.DayOfWeek) + "）→ "
                + b.ToString("yyyy-MM-dd") + "（" + DateCalc.WeekName(b.DayOfWeek) + "）"
                + (b.Date < a.Date ? "　·　结束日期早于起始日期，按绝对值给出" : "");
        }

        private void CalcShift()
        {
            if (_lblShift == null) return;
            DateTime baseDate;
            if (!DateCalc.TryParse(_d3y.Text, _d3m.Text, _d3d.Text, out baseDate))
            {
                _lblShift.Text = "—";
                if (_lblShiftStat != null) _lblShiftStat.Text = "";
                if (_lblShiftSub != null) _lblShiftSub.Text = "";
                return;
            }
            int n;
            if (!int.TryParse(_d3n.Text, out n)) { _lblShift.Text = "—"; if (_lblShiftStat != null) _lblShiftStat.Text = ""; if (_lblShiftSub != null) _lblShiftSub.Text = ""; return; }
            if (n > 100000) n = 100000;
            var r = DateCalc.Shift(baseDate, _shiftPlus ? n : -n, _shiftUnit);
            _lblShift.Text = DateCalc.Fmt(r);
            if (_lblShiftStat != null)
                _lblShiftStat.Text = "共 " + Math.Abs((int)(r.Date - baseDate.Date).TotalDays).ToString(CultureInfo.InvariantCulture) + " 天";
            if (_lblShiftSub != null)
                _lblShiftSub.Text = baseDate.ToString("yyyy-MM-dd") + "（" + DateCalc.WeekName(baseDate.DayOfWeek) + "）"
                    + " " + (_shiftPlus ? "+" : "−") + " "
                    + Math.Abs(n).ToString(CultureInfo.InvariantCulture) + " " + _shiftUnit;
        }

        private void SyncShiftButtons()
        {
            if (_btnPlus == null) return;
            _btnPlus.Text = _shiftPlus ? "+" : "−";
            _btnPlus.Invalidate();
        }

        private void CycleUnit()
        {
            string[] units = { "天", "周", "月", "年" };
            int i = Array.IndexOf(units, _shiftUnit);
            _shiftUnit = units[(i + 1) % units.Length];
            _btnUnit.Text = _shiftUnit;
            _btnUnit.Invalidate();
            CalcShift();
        }

        // ===================== 大写（数字 → 中文大写） =====================
        private RoundPanel _upCard;
        private Panel _upSub;
        private RoundPanel _upBoxA;   // 金额大写那个格子框
        private PlainBox _upEdit;
        private Label _upMoney, _upDigits, _upRaw;
        private Control _upChip, _upShell;              // 输入行「阿拉伯数字」标签框 + 输入壳（右键复制阿拉伯数字）
        private string _upDigitsVal = "", _upRawVal = "";  // 逐位大写 / 原文的纯值（不带前缀，用来复制）

        /// <summary>v1.6.3 新增（用户：计算器加一个输入阿拉伯数字出大写中文字）：第 5 个模式「大写」。
        /// 排版沿用全站语言：左侧说明文字（Cap）+ PlainBox 圆角输入壳 + 右侧清空次要按钮，
        /// 结果放在 ResultBg 结果卡里（和日期页两块结果卡同一套），点/右键即可复制。</summary>
        private void BuildUpper()
        {
            // v1.6.3 修（用户：下框扩大 高度和右边的历史记录一样 / 阿拉伯数字那排放到这个框内 /
            // 不要线 / 逐位大写原文加边框）：整页只留一个大框 —— 框顶 = 左列显示区顶边，
            // 框底 = 键盘末行底边（即与右列历史列表卡同顶同底）；第一行是「阿拉伯数字 [输入] 清空」，
            // 行下不画分隔线，逐位大写 / 原文收紧到一个浅底小卡里。
            // 这里不用 TableLayoutPanel 分带：本页只有一条 30 高的输入带 + 三段固定块，
            // 直接按「一条基线 + 固定行高」绝对摆放，避免嵌套表格在首帧把行高压成半截。
            const int RowH = 30;      // 输入带高度 = 「清空」按钮高度 = 「阿拉伯数字」标签框高度
            const int ChipW = 104;
            const int ClrW = 70;
            const int Gap = 8;

            var card = new RoundPanel
            {
                FillColor = Theme.CardBg, BorderColor = Theme.ResultLine, Radius = -1,
                Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(18, 10, 18, 12)
            };
            _upCard = card;

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CardBg, Margin = new Padding(0) };

            // v1.6.3 修（用户：有些直角写死了，不随主题变化）：标签框改成单控件自绘，
            // 圆角 + 描边由它自己在 OnPaint 里画，框内不再有「铺底色的子控件」把圆角盖成直角。
            var chip = new LabelChip
            {
                Text = "阿拉伯数字", Font = Theme.F(10.5f), ForeColor = Theme.Ink
            };

            _upEdit = new PlainBox
            {
                Width = 320, Height = RoundFrame.FieldH - 2, Font = Theme.F(12f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Left, BackColor = Theme.CardBg, ForeColor = Theme.Ink,
                Name = "UpperEdit", AccessibleName = "UpperEdit"
            };
            var shell = RoundInputs.WrapField(_upEdit, new Rectangle(0, 0, 320 + RoundFrame.TextInset + 2, RoundFrame.FieldH));
            _upEdit.Text = "1234.56";
            _upEdit.TextChanged += (s2, e2) => RefreshUpper();

            var clr = new RoundButton
            {
                Text = "清空", StyleMode = 2, TabStop = false, Font = Theme.F(10.5f)
            };
            clr.Click += (s2, e2) => { _upEdit.Text = ""; _upEdit.Focus(); };

            var cap = new Label
            {
                Text = "金额大写", AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(9.5f), ForeColor = Theme.Sub
            };
            _upMoney = new Label
            {
                Text = "壹仟贰佰叁拾肆元伍角陆分", AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft, Font = Theme.F(19f, FontStyle.Bold), ForeColor = Theme.Ink
            };
            _upDigits = new Label
            {
                AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.F(11f), ForeColor = Theme.TealDark
            };
            _upRaw = new Label
            {
                AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.F(9.5f), ForeColor = Theme.Ink3
            };

            // v1.6.3 修（用户：金额大写 / 逐位大写原文 各做一个格子框起来）：
            // 大框里再分两个格子，各自 1px 描边、底色与大框同为白（不留浅底、不出现第二层白边）。
            var boxA = new RoundPanel
            {
                FillColor = Theme.CardBg, BorderColor = Theme.Line, Radius = -1
            };
            boxA.Controls.Add(cap);
            boxA.Controls.Add(_upMoney);

            var sub = new RoundPanel
            {
                FillColor = Theme.CardBg, BorderColor = Theme.Line, Radius = -1
            };
            sub.Controls.Add(_upRaw);
            sub.Controls.Add(_upDigits);
            _upSub = sub;
            _upBoxA = boxA;

            _upChip = chip;
            _upShell = shell;
            body.Controls.Add(chip);
            body.Controls.Add(shell);
            body.Controls.Add(clr);
            body.Controls.Add(boxA);
            body.Controls.Add(sub);

            // v1.6.3 修（用户：右键复制还是没反应）：不再只靠主窗体的消息过滤器 ——
            // 卡片本体、金额、逐位、原文、输入框各自直接吃右键，控件级与过滤器级任一命中即复制。
            // v1.6.3 修（用户：这里右键复制阿拉伯数字 / 那里右键复制大写汉字）：右键按区域取内容，
            // 输入行（阿拉伯数字标签框 + 输入框）= 阿拉伯数字，逐位大写那行 = 逐位大写，原文那行 = 原文，
            // 其余（金额大写、卡片空白）= 金额大写。
            void HookRight(Control c, Action copy)
            {
                if (c == null) return;
                c.MouseUp += (s2, e2) => { if (e2.Button == MouseButtons.Right) copy(); };
            }
            HookRight(card, CopyUpper); HookRight(body, CopyUpper); HookRight(_upMoney, CopyUpper);
            HookRight(boxA, CopyUpper); HookRight(sub, CopyUpper);
            HookRight(_upDigits, CopyDigits); HookRight(_upRaw, CopyRaw);
            HookRight(chip, CopyInput); HookRight(shell, CopyInput); HookRight(_upEdit, CopyInput);
            // 左键同理：点哪个区就复制哪个区的内容
            _upDigits.Cursor = Cursors.Hand;
            _upRaw.Cursor = Cursors.Hand;
            _upDigits.Click += (s2, e2) => CopyDigits();
            _upRaw.Click += (s2, e2) => CopyRaw();

            // 一条竖基线 + 固定行高，全部在 Resize 里重算（不靠 Margin/Padding 拼）
            body.Resize += (s2, e2) =>
            {
                int w = body.ClientSize.Width, h = body.ClientSize.Height;
                chip.SetBounds(0, 0, ChipW, RowH);
                shell.SetBounds(ChipW + Gap, 0, Math.Max(120, w - ChipW - Gap * 2 - ClrW), RowH);
                clr.SetBounds(w - ClrW, 0, ClrW, RowH);
                // 两个格子：金额大写一个、逐位大写 + 原文一个；格子内左右各留 14 的内缩
                const int Inset = 14;
                // v1.6.4（用户：阿拉伯数字这排上下留白不等高）：原来上 10 下 16，改成上下一律 10。
                int boxATop = RowH + 10;
                // 上格高度按「上留白 = 下留白」反推：金钱大写字身底约在格内 +68，上下各留 14
                const int boxAH = 82;
                boxA.SetBounds(0, boxATop, w, boxAH);
                cap.SetBounds(Inset, 10, Math.Max(40, w - Inset * 2), 18);
                // 文字块底边离格子底边留 2px，避免 Label 底色把格子下描边盖掉
                _upMoney.SetBounds(Inset, 28, Math.Max(40, w - Inset * 2), 50);
                int subTop = boxATop + boxAH + 12;
                // 下格同理：逐位字身顶 +18、原文底 +66，上下留白对齐为 18
                int subH = Math.Min(84, Math.Max(64, h - subTop));
                sub.SetBounds(0, subTop, w, subH);
                _upDigits.SetBounds(Inset, 9, Math.Max(40, w - Inset * 2), 30);
                _upRaw.SetBounds(Inset, 40, Math.Max(40, w - Inset * 2), Math.Max(20, subH - 46));
            };

            card.Controls.Add(body);
            // 注意：普通 Panel 里 Dock 不认 Margin（只有 TableLayout/FlowLayout 认），
            // 所以外面套一层带 Padding 的壳，让大框顶边 = 显示区顶边、底边 = 键盘末行底边。
            var wrapUp = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, Margin = new Padding(0),
                Padding = new Padding(4, 2, 4, 4)
            };
            wrapUp.Controls.Add(card);
            _stage.Controls.Add(wrapUp);
            RefreshUpper();
        }

        /// <summary>大写结果复制：单击 / 右键都直接进剪贴板，不出图标、不再点第二次。</summary>
        /// <summary>v1.6.8 CI：当前显示区（主显示屏）的屏幕矩形。</summary>
        /// <summary>v1.6.8 CI：切换计算器模式（0 标准 / 1 科学 / 2 程序员 / 3 日期 / 4 大写）。</summary>
        internal void ShowModeForProbe(int mode)
        {
            try { DebugSetMode(mode); } catch { }
        }

        internal Rectangle DispScreenRect()
        {
            return _disp == null || !_disp.Visible ? Rectangle.Empty : _disp.RectangleToScreen(_disp.ClientRectangle);
        }

        private void CopyUpper()
        {
            if (_upMoney == null || string.IsNullOrEmpty(_upMoney.Text)) return;
            Theme.CopyText(_upMoney.Text, this);
        }

        /// <summary>输入行右键：复制阿拉伯数字（用户：这里右键 复制为阿拉伯数字）。</summary>
        private void CopyInput()
        {
            string t = _upEdit != null ? _upEdit.Text.Trim() : "";
            if (t.Length > 0) Theme.CopyText(t, this);
        }

        /// <summary>逐位大写那行右键：复制逐位大写本身（不带「逐位大写：」前缀）。</summary>
        private void CopyDigits()
        {
            if (!string.IsNullOrEmpty(_upDigitsVal) && _upDigitsVal != "—") Theme.CopyText(_upDigitsVal, this);
        }

        /// <summary>原文那行右键：复制原文数字（不带「原文：」前缀）。</summary>
        private void CopyRaw()
        {
            if (!string.IsNullOrEmpty(_upRawVal)) Theme.CopyText(_upRawVal, this);
        }

        private void RefreshUpper()
        {
            if (_upMoney == null) return;
            decimal v;
            if (!UpperNum.TryParse(_upEdit != null ? _upEdit.Text : "", out v))
            {
                // v1.6.3 修（用户：清空后不要这两个横杠）：金额大写 / 逐位大写直接留空，不再占位画「—」
                _upMoney.Text = "";
                _upDigitsVal = "";
                _upRawVal = _upEdit != null ? _upEdit.Text.Trim() : "";
                _upDigits.Text = "";
                _upRaw.Text = "输入阿拉伯数字，支持两位小数（角 / 分），最大到万亿。";
                return;
            }
            _upMoney.Text = UpperNum.Money(v);
            _upDigitsVal = UpperNum.DigitByDigit(_upEdit.Text);
            _upRawVal = _upEdit.Text.Trim();
            _upDigits.Text = "逐位大写：" + _upDigitsVal;
            _upRaw.Text = "原文：" + _upRawVal;
        }

        // ===================== 通用小件 =====================
        private CalcDisplay NewDisplay(Padding margin)
        {
            // v1.6.3 修（用户：单击结果卡直接复制要保留 / 统一风格）：
            // 显示区左键单击即复制，右键由主窗体的 IMessageFilter 兜底同样直接复制 —— 与公差页一套交互，
            // 不再挂 ContextMenuStrip（右键弹菜单再点一次是老毛病）。
            var d = new CalcDisplay { Dock = DockStyle.Fill, Margin = margin, Cursor = Cursors.Hand };
            d.Click += (s, e) => Theme.CopyText(d.Value, this);
            d.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) Theme.CopyText(d.Value, this); };
            return d;
        }

        /// <summary>
        /// 结果区右键：不弹菜单，直接复制（与公差页同一套）。坐标是屏幕坐标。
        /// v1.6.3 修（用户：先右键复制 1 区域后，再右键 2 区域要点两次才复制）：
        /// 命中区原来是「金额大写 / 逐位小卡」两块矩形，输入行走不到，而且只吞 RBUTTONUP ——
        /// 输入框先收到 RBUTTONDOWN 就进入自己的捕获态，第一次右键被吃掉、第二次才生效。
        /// 现在命中区放大成整张大写卡（含输入行），并在 RBUTTONDOWN 就处理，控件根本收不到这次右键。
        /// </summary>
        public bool HitCopyZone(Point screenPt)
        {
            if (!Visible) return false;
            if (_disp != null && _disp.Visible && ScreenRect(_disp).Contains(screenPt)) return true;
            if (_mode == 4 && _upCard != null && _upCard.Visible && ScreenRect(_upCard).Contains(screenPt)) return true;
            return false;
        }

        /// <summary>命中复制区就复制当前结果；返回是否命中。</summary>
        public bool CopyAt(Point screenPt)
        {
            if (!Visible) return false;
            if (_disp != null && _disp.Visible && ScreenRect(_disp).Contains(screenPt))
            {
                Theme.CopyText(_disp.Value, this);
                return true;
            }
            if (_mode != 4 || _upCard == null || !_upCard.Visible) return false;
            // 大字写页按区域取内容：输入行 → 阿拉伯数字 / 逐位那行 → 逐位大写 / 原文那行 → 原文 / 其余 → 金额大写
            if (InScreen(_upChip, screenPt) || InScreen(_upShell, screenPt)) { CopyInput(); return true; }
            if (InScreen(_upDigits, screenPt)) { CopyDigits(); return true; }
            if (InScreen(_upRaw, screenPt)) { CopyRaw(); return true; }
            if (ScreenRect(_upCard).Contains(screenPt)) { CopyUpper(); return true; }
            return false;
        }

        private static bool InScreen(Control c, Point pt)
        {
            return c != null && c.Visible && c.IsHandleCreated && ScreenRect(c).Contains(pt);
        }

        /// <summary>
        /// CI 自测（用户：先右键复制 1 区域后，2 区域要点两次）：验证大写页整卡都是复制区，
        /// 而且落点在输入行上也能一次复制到「金额大写」。返回诊断文本写进 rclick_test.txt。
        /// </summary>
        internal string RClickSelfTest()
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                DebugSetMode(4);
                if (_upEdit != null) _upEdit.Text = "1234.56";
                if (_upCard == null || !_upCard.IsHandleCreated) return "NO_UPPER_CARD";
                var card = ScreenRect(_upCard);
                string exp = _upMoney != null ? _upMoney.Text : "";

                // 1) 落点在输入行（x 已在输入框内），旧逻辑这里不复制
                var pIn = new Point(card.Left + 140, card.Top + 22);
                sb.AppendLine("zone.in=" + HitCopyZone(pIn));
                sb.AppendLine("copy.hit=" + CopyAt(pIn));
                sb.AppendLine("copy.got=[" + ClipText() + "]");

                // 2) 紧接一次落在「金额大写」上，必须也是一次就复制
                var rm = ScreenRect(_upMoney);
                var pMoney = new Point(Math.Min(rm.Left + 40, rm.Right - 2), rm.Top + rm.Height / 2);
                sb.AppendLine("copy2.hit=" + CopyAt(pMoney));
                sb.AppendLine("copy2.got=[" + ClipText() + "]");
                sb.AppendLine("copy.exp=[" + exp + "]");

                // 3) 真实鼠标注入：走完整消息链路（等同用户手动右键）。
                // 逐点各按一次，每点都要求剪贴板变成「金额大写」——
                // 覆盖输入行 / 金额 / 逐位 / 原文 / 卡片空白，用户能点到的位置全部要过。
                // 清空态自检：金额大写 / 逐位大写必须为空，不能画占位横杠
                string keep = _upEdit != null ? _upEdit.Text : "";
                if (_upEdit != null) _upEdit.Text = "";
                RefreshUpper();
                string clearMoney = _upMoney != null ? _upMoney.Text : "?";
                string clearDigits = _upDigits != null ? _upDigits.Text : "?";
                bool clearOk = clearMoney == "" && clearDigits == ""
                               && (_upRaw == null || _upRaw.Text.IndexOf('—') < 0);
                if (_upEdit != null) _upEdit.Text = keep;
                RefreshUpper();
                sb.AppendLine("clear.empty=" + (clearOk ? "OK" : "NG") + " [money='" + clearMoney + "' digits='" + clearDigits + "']");

                string expMoney = _upMoney != null ? _upMoney.Text : "";
                string expInput = _upEdit != null ? _upEdit.Text.Trim() : "";
                var probes = new (string name, Point p, string exp)[]
                {
                    ("input", new Point(card.Left + 200, card.Top + 22), expInput),
                    ("money", new Point(card.Left + 60, ScreenRect(_upMoney).Top + 24), expMoney),
                    ("digits", CenterOf(_upDigits, card), _upDigitsVal),
                    ("raw", CenterOf(_upRaw, card), _upRawVal),
                    ("blank", new Point(card.Left + 60, card.Bottom - 40), expMoney),
                };
                foreach (var pr in probes)
                {
                    try { Clipboard.SetText("__probe__"); } catch { }
                    RClickTrace.AppendLine("[selftest] right-click " + pr.name + " at " + pr.p);
                    try
                    {
                        SetCursorPos(pr.p.X, pr.p.Y);
                        Pump(120);
                        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, UIntPtr.Zero);
                        Pump(50);
                        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, UIntPtr.Zero);
                        Pump(320);
                    }
                    catch (Exception ex) { sb.AppendLine("inject.ex=" + pr.name + " " + ex.Message); }
                    string got = ClipText();
                    sb.AppendLine("real." + pr.name + "=" + (got == pr.exp ? "OK" : "NG") + " [" + got + "]");
                }
            }
            catch (Exception ex) { sb.AppendLine("EX " + ex.Message); }
            return sb.ToString().Trim();
        }

        private static string ClipText()
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; } catch { return "<clipboard n/a>"; }
        }

        /// <summary>CI 自测用：控件屏幕中心点（控件未就绪时退回卡片内的近似点）。</summary>
        private static Point CenterOf(Control c, Rectangle fallback)
        {
            if (c != null && c.IsHandleCreated)
            {
                var r = ScreenRect(c);
                if (r.Width > 4 && r.Height > 4) return new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
            }
            return new Point(fallback.Left + 60, fallback.Top + 200);
        }

        /// <summary>CI 自测用：右键过滤器每次看到的坐标命中情况（写进 rclick_test.txt）。</summary>
        internal static readonly System.Text.StringBuilder RClickTrace = new System.Text.StringBuilder();

        /// <summary>CI 自测用：大写卡（整卡即复制区）的屏幕矩形。</summary>
        internal Rectangle UpperCardScreenRect()
        {
            return _upCard != null && _upCard.IsHandleCreated ? ScreenRect(_upCard) : Rectangle.Empty;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;

        private static void Pump(int ms)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
        }

        /// <summary>CI 取证：第 idx 个模式按钮的屏幕矩形（悬停取色用）。</summary>
        public Rectangle ModeButtonRect(int idx)
        {
            if (_modeBtns == null || idx < 0 || idx >= _modeBtns.Length) return Rectangle.Empty;
            return ScreenRect(_modeBtns[idx]);
        }

        /// <summary>CI 取证：第 idx 个模式按钮控件本身（要往里发 WM_MOUSEMOVE 触发悬停）。</summary>
        public Control ModeButtonControl(int idx)
        {
            if (_modeBtns == null || idx < 0 || idx >= _modeBtns.Length) return null;
            return _modeBtns[idx];
        }

        private static Rectangle ScreenRect(Control c)        {
            if (c == null || !c.IsHandleCreated) return Rectangle.Empty;
            return c.RectangleToScreen(c.ClientRectangle);
        }

        private TableLayoutPanel Grid(int cols, int rows)
        {
            var pad = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, ColumnCount = cols, RowCount = rows,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            for (int i = 0; i < cols; i++) pad.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));
            for (int i = 0; i < rows; i++) pad.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            return pad;
        }

        /// <summary>
        /// 计算器键：重写 PreferredSize 返回 0，
        /// 否则 TableLayoutPanel 会把每一行撑到「按钮文字最小高 + Margin」，
        /// 空间不足时宁可溢出容器也不压缩 —— 就是末行被窗口切掉的直接原因。
        /// </summary>
        private class CalcKey : RoundButton
        {
            public override Size GetPreferredSize(Size proposedSize) { return new Size(0, 0); }
        }

        private RoundButton Key(string text, int mode, Action act, float size)
        {
            var b = new CalcKey
            {
                Text = text, Dock = DockStyle.Fill, StyleMode = mode,
                Margin = new Padding(4), TabStop = false,
                Font = Theme.F(size, mode == 1 ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = Theme.Ink
            };
            b.Click += (s, e) => act();
            return b;
        }

        private RoundButton BackKey()
        {
            var bk = new CalcKey
            {
                Dock = DockStyle.Fill, StyleMode = 4, Margin = new Padding(4), TabStop = false,
                Image = Glyph.Make(GlyphKind.Backspace, Theme.Ink, 20, 1.7f),
                ImageAlign = ContentAlignment.MiddleCenter
            };
            bk.Click += (s, e) => Backspace();
            return bk;
        }

        private ContextMenuStrip MakeMenu(string text, Action act)
        {
            var m = new ContextMenuStrip
            {
                Font = Theme.F(10f), BackColor = Theme.CardBg, ForeColor = Theme.Ink,
                ShowImageMargin = true, Padding = new Padding(2)
            };
            var it = new ToolStripMenuItem(text, Glyph.Make(GlyphKind.Copy, Theme.Ink2, 16, 1.7f));
            it.ForeColor = Theme.Ink;
            it.Click += (s, e) => act();
            m.Items.Add(it);
            return m;
        }

        // ===================== 历史记录 =====================
        private Panel BuildHistoryPanel()
        {
            // v1.6.3 修（用户：要对齐）：历史栏里「标题 / 清空 / 列表卡片」必须共用同一个左右内缩。
            // 注意：普通 Panel 里 Dock 不认 Margin（只有 TableLayout/FlowLayout 认），
            // 之前给列表卡片写的 10/2 margin 其实完全没生效 —— 所以改成用 host.Padding 统一内缩，
            // 分隔线改成 host 自己画，不参与布局，这样标题、清空、列表卡片三条边严格对齐。
            // v1.6.3 修（用户：多一条线做什么）：删掉 host 自画的竖分隔线，边界交给卡片自家圆角描边。
            // 左内缩 4 与模式键间距同节奏（收起右缘 4 + 历史栏左侧 4 = 8，和两个模式键之间一样宽），
            // 右内缩 12 让列表卡右缘、清空右缘贴齐；头上不再留 4px 顶距，标题/清空与模式键同一条水平基准。
            const int HistPadL = 4, HistPadR = 12;
            var host = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, Visible = false,
                Padding = new Padding(HistPadL, 0, HistPadR, 0), Margin = new Padding(0)
            };

            // v1.6.1（用户：历史栏的灰色方角滚动条要跟全站统一）：原生 ListBox 的系统滚动条改不掉，
            // 换成项目里既有的自绘平滑列表（右侧自带 6px 淡入淡出细条，钢丝螺套页规格列表同款）。
            _histList = new SmoothList
            {
                Dock = DockStyle.Fill, RowH = 46, Margin = new Padding(0), BackColor = Theme.ResultBg
            };
            _histList.RowPaint = HistRowPaint;
            _histList.Click += (s, e) => HistPick(false);
            _histList.MouseDoubleClick += (s, e) => HistPick(true);   // 用 MouseDoubleClick：自绘控件不保证 StandardDoubleClick

            _histEmpty = new Label
            {
                Dock = DockStyle.Fill, AutoSize = false, Text = "还没有计算记录\r\n按下「=」后自动记录",
                TextAlign = ContentAlignment.MiddleCenter, Font = Theme.F(9.5f), ForeColor = Theme.Ink3,
                BackColor = Theme.ResultBg
            };

            var box = new RoundPanel
            {
                FillColor = Theme.ResultBg, BorderColor = Theme.ResultLine, Radius = -1,
                Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(2, 6, 2, 2)
            };
            box.Controls.Add(_histList);
            box.Controls.Add(_histEmpty);
            box.Controls.SetChildIndex(_histEmpty, 0);   // 空态提示压在列表之上，否则永远看不见

            // v1.6.3 修（用户：水平方向对齐 / 同顶同底）：
            // 列表卡顶边要和左列「显示区」顶边、底边要和左列键盘末行底边落在同一像素。
            // 左列：显示区 = 舞台顶 + 2（自身 Margin 上 2），键盘末行 = 舞台底 − 4（每个键 Margin 4）；
            // 右列：头行 46 之后整块再上缩 2、下缩 4 —— 用 wrap 的 Padding 算，不靠子控件 Margin 去凑。
            // v1.6.4：这里的 2/4 只是初值，真实上下缩由 AlignHistory() 按左侧控件实测像素覆盖。
            var boxWrap = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, Margin = new Padding(0),
                Padding = new Padding(0, 2, 0, 4)
            };
            boxWrap.Controls.Add(box);
            _histWrap = boxWrap;

            // 头行高 46 = 模式条行高（真实值由 AlignHistory 按左侧模式条实测覆盖）
            var head = new Panel
            {
                Dock = DockStyle.Top, Height = ModeRowH, BackColor = Theme.CardBg,
                Padding = new Padding(0, 2, 0, 8), Margin = new Padding(0)
            };
            _histHead = head;
            // v1.6.3 修（用户：加边框 / 格子高度要一致 / 竖直边框对齐）：
            // 标题做成和「清空」同高（36）的小标签框，左缘与下方列表卡左缘共用 host 的左内缩 → 一条竖线到底。
            // 文字走 LabelChip 自绘（墨迹居中，粗体也不会比右侧「清空」低 1px；
            // 框内没有子控件，圆角不会被铺底色盖成直角）
            var chip = new LabelChip
            {
                Text = "历史记录", Dock = DockStyle.Left, Width = 94,
                Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Ink,
                Margin = new Padding(0)
            };

            var clr = new RoundButton
            {
                Text = "清空", Dock = DockStyle.Right, Width = 58, StyleMode = 2, TabStop = false,
                Font = Theme.F(10.5f), Margin = new Padding(0)
            };
            clr.Click += (s, e) => { CalcHistory.Clear(); RefreshHistory(); };
            head.Controls.Add(chip);
            head.Controls.Add(clr);

            host.Controls.Add(boxWrap);
            host.Controls.Add(head);
            // 每次重排都重新贴一次（窗口大小变、切模式、开合历史栏都会走到这里）
            host.Layout += (s, e) => AlignHistory();
            AlignHistory();
            return host;
        }

        private void ToggleHistory(bool open)
        {
            _histOpen = open && _mode != 3;
            if (_histHost != null) _histHost.Visible = _histOpen;
            if (_outer != null) _outer.ColumnStyles[1].Width = _histOpen ? HistWidth : 0;
            if (_histBtn != null)
            {
                // 开合状态用文案区分，不再和「当前模式」抢同一块青色实底
                _histBtn.Text = _histOpen ? "收起" : "历史";
                _histBtn.StyleMode = 2;
                _histBtn.Invalidate();
            }
            PlaceCard();
            RefreshHistory();
        }

        private void RefreshHistory()
        {
            if (_histList == null) return;
            var all = CalcHistory.All;
            _histList.Items.Clear();
            for (int i = 0; i < all.Count; i++) _histList.Items.Add(all[i].Expr ?? "");
            _histList.SelectedIndex = -1;
            _histList.ScrollTop();
            _histList.FlashBar();   // 内容变化时让细条显形一下，避免「有滚动却看不见条」
            _histList.Invalidate();
            if (_histEmpty != null) _histEmpty.Visible = all.Count == 0;
        }

        /// <summary>历史行自绘：表达式小字 + 结果加粗右对齐 + 条目间发丝线（原 ListBox.DrawItem 的同一套排版）。</summary>
        private void HistRowPaint(int index, Graphics g, Rectangle bounds, bool selected, bool hover)
        {
            var all = CalcHistory.All;
            if (index < 0 || index >= all.Count) return;
            var it = all[index];
            using (var bg = new SolidBrush(selected ? Theme.TealLight : (hover ? Theme.HoverFill : Theme.ResultBg)))
                g.FillRectangle(bg, bounds);
            if (selected)
                using (var bar = new SolidBrush(Theme.Teal))
                    g.FillRectangle(bar, bounds.X, bounds.Y, 3, bounds.Height);
            if (index < all.Count - 1)
                using (var pen = new Pen(Theme.ResultLine, 1f))
                    g.DrawLine(pen, bounds.X + 8, bounds.Bottom - 1, bounds.Right - 8, bounds.Bottom - 1);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var rExpr = new Rectangle(bounds.X + 8, bounds.Y + 4, Math.Max(8, bounds.Width - 16), 18);
            var rVal = new Rectangle(bounds.X + 8, bounds.Y + 21, Math.Max(8, bounds.Width - 16), 20);
            var f1 = Theme.F(9f);   // 共享字体，不 Dispose
            using (var b1 = new SolidBrush(Theme.Ink3))
                g.DrawString(it.Expr, f1, b1, rExpr);
            using (var f2 = new Font("Segoe UI", 11.5f, FontStyle.Bold, GraphicsUnit.Point))
            using (var b2 = new SolidBrush(selected ? Theme.TealDark : Theme.Ink))
            using (var fmt = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(it.Value, f2, b2, rVal, fmt);
        }

        /// <summary>点历史条目：把该结果放回输入位；双击同时复制到剪贴板。</summary>
        private void HistPick(bool copy)
        {
            if (_histList == null) return;
            int idx = _histList.SelectedIndex;
            var all = CalcHistory.All;
            if (idx < 0 || idx >= all.Count) return;
            var it = all[idx];
            if (copy) Theme.CopyText(it.Value, this);
            ApplyHistoryValue(it.Value);
        }

        private void ApplyHistoryValue(string value)
        {
            if (_mode == 2)
            {
                string code = _prog.BaseCode, digits = value;
                int sp = value.IndexOf(' ');
                if (sp > 0)
                {
                    var head = value.Substring(0, sp);
                    if (head == "HEX" || head == "DEC" || head == "OCT" || head == "BIN")
                    {
                        code = head;
                        digits = value.Substring(sp + 1);
                    }
                }
                long v = ProgEngine.ParseEntry(digits, ProgEngine.Radix(code));
                _prog.LoadNumber(v);
            }
            else
            {
                double v;
                if (double.TryParse(value.Replace("−", "-"), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                {
                    if (_mode == 1) _sci.LoadNumber(v);
                    else _calc.MemPick(v);
                }
            }
            RefreshDisplay();
        }

        private void RecordHistory(string expr, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            CalcHistory.Add(string.IsNullOrEmpty(expr) ? value : expr, value);
            if (_histOpen) RefreshHistory();
        }

        // ===================== 键盘 =====================
        private Form _host;
        private bool _hooked;

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) HookKeys(); else UnhookKeys();
        }

        protected override void Dispose(bool disposing)
        {
            UnhookKeys();
            if (disposing)
            {
                _menuMem?.Dispose();
            }
            base.Dispose(disposing);
        }

        private void HookKeys()
        {
            if (_hooked) return;
            _host = FindForm();
            if (_host == null) return;
            _host.KeyPreview = true;
            _host.PreviewKeyDown += HostKey;
            _hooked = true;
        }

        private void UnhookKeys()
        {
            if (!_hooked) return;
            if (_host != null)
            {
                _host.PreviewKeyDown -= HostKey;
                _host.KeyPreview = false;
            }
            _hooked = false;
        }

        private void HostKey(object sender, PreviewKeyDownEventArgs e)
        {
            if (!Visible) return;
            if (_mode == 3)
            {
                // 日期页：正文有输入框，键盘交给输入框自己处理
                return;
            }
            var k = e.KeyCode;
            if (k >= Keys.D0 && k <= Keys.D9) { InDigit(((char)('0' + (k - Keys.D0))).ToString(), e.Shift); e.IsInputKey = true; return; }
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) { InDigit(((char)('0' + (k - Keys.NumPad0))).ToString(), false); e.IsInputKey = true; return; }
            if (_mode == 2)
            {
                if (k >= Keys.A && k <= Keys.F) { ProgDigit(((char)('A' + (k - Keys.A))).ToString()); e.IsInputKey = true; return; }
            }
            switch (k)
            {
                case Keys.Decimal:
                case Keys.OemPeriod:
                case Keys.Oemcomma: InDot(); e.IsInputKey = true; break;
                case Keys.Add: InOp('+'); e.IsInputKey = true; break;
                case Keys.Subtract: case Keys.OemMinus: InOp('−'); e.IsInputKey = true; break;
                case Keys.Multiply: InOp('×'); e.IsInputKey = true; break;
                case Keys.Divide: case Keys.OemQuestion: InOp('÷'); e.IsInputKey = true; break;
                case Keys.Enter: InEquals(); e.IsInputKey = true; break;
                case Keys.Back: Backspace(); e.IsInputKey = true; break;
                case Keys.Escape: InClearAll(); e.IsInputKey = true; break;
                case Keys.Delete: InClearEntry(); e.IsInputKey = true; break;
                case Keys.D5 when e.Shift: InPercent(); e.IsInputKey = true; break;
                case Keys.F9: InNegate(); e.IsInputKey = true; break;
            }
        }

        private void InDigit(string d, bool shift)
        {
            if (shift && _mode == 0) { Percent(); return; }
            if (_mode == 1) SciDigit(d); else if (_mode == 2) ProgDigit(d); else Digit(d);
        }

        private void InDot() { if (_mode == 1) SciDot(); else if (_mode != 2) Dot(); }

        private void InOp(char op)
        {
            if (_mode == 1) SciOp(op);
            else if (_mode == 2) ProgOp(op == '÷' ? '/' : op == '×' ? '*' : op == '−' ? '-' : '+');
            else PressOp(op);
        }

        private void InEquals() { if (_mode == 1) SciEquals(); else if (_mode == 2) ProgEquals(); else Equals(); }
        private void InClearAll() { if (_mode == 1) SciClearAll(); else if (_mode == 2) ProgClearAll(); else ClearAll(); }
        private void InClearEntry() { if (_mode == 1) SciClearEntry(); else if (_mode == 2) ProgClearEntry(); else ClearEntry(); }
        private void InPercent() { if (_mode == 1) SciPercent(); else if (_mode == 0) Percent(); }
        private void InNegate() { if (_mode == 1) SciNegate(); else if (_mode == 2) ProgNegate(); else Negate(); }

        // ===================== 动作（标准）=====================
        private void Digit(string d) { _calc.Digit(d); RefreshDisplay(); }
        private void Dot() { _calc.Dot(); RefreshDisplay(); }
        private void PressOp(char op) { _calc.Op(op); RefreshDisplay(); }
        private void Equals()
        {
            string expr = _calc.Expr;
            _calc.Equals();
            if (!_calc.Error) RecordHistory(expr, CalcEngine.Norm(_calc.Entry, false));
            RefreshDisplay();
        }
        private void Percent() { _calc.Percent(); RefreshDisplay(); }
        private void Negate() { _calc.Negate(); RefreshDisplay(); }
        private void ClearEntry() { _calc.ClearEntry(); RefreshDisplay(); }
        private void ClearAll() { _calc.ClearAll(); RefreshDisplay(); }
        private void Reciprocal() { _calc.Reciprocal(); RefreshDisplay(); }
        private void Square() { _calc.Square(); RefreshDisplay(); }
        private void Sqrt() { _calc.Sqrt(); RefreshDisplay(); }
        private void MemStore() { _calc.MemStore(); RefreshDisplay(); }
        private void MemRecall() { _calc.MemRecall(); RefreshDisplay(); }
        private void MemAdd() { _calc.MemAdd(); RefreshDisplay(); }
        private void MemSub() { _calc.MemSub(); RefreshDisplay(); }
        private void MemClear() { _calc.MemClear(); RefreshDisplay(); }

        private void MemDropDown()
        {
            _menuMem?.Dispose();
            var m = new ContextMenuStrip
            {
                Font = Theme.F(10f), BackColor = Theme.CardBg, ForeColor = Theme.Ink,
                ShowImageMargin = false, Padding = new Padding(2)
            };
            if (_calc.Memory.Count == 0)
            {
                m.Items.Add(new ToolStripMenuItem("（没有记忆值）") { Enabled = false, ForeColor = Theme.Ink3 });
            }
            else
            {
                for (int i = _calc.Memory.Count - 1; i >= 0; i--)
                {
                    double v = _calc.Memory[i];
                    var it = new ToolStripMenuItem(CalcEngine.N(v)) { ForeColor = Theme.Ink };
                    it.Click += (s, e) => { _calc.MemPick(v); RefreshDisplay(); };
                    m.Items.Add(it);
                }
                m.Items.Add(new ToolStripSeparator());
                var clr = new ToolStripMenuItem("清除全部记忆") { ForeColor = Theme.Ink };
                clr.Click += (s, e) => MemClear();
                m.Items.Add(clr);
            }
            _menuMem = m;
            m.Show(this, new Point(Width - 220, 210));
        }

        private void Backspace()
        {
            if (_mode == 1) { _sci.Backspace(); RefreshDisplay(); return; }
            if (_mode == 2) { _prog.Backspace(); RefreshDisplay(); return; }
            _calc.Backspace(); RefreshDisplay();
        }

        // ===================== 动作（科学）=====================
        private void SciDigit(string d) { _sci.Digit(d); RefreshDisplay(); }
        private void SciDot() { _sci.Dot(); RefreshDisplay(); }
        private void SciConst(string c) { _sci.Const(c); RefreshDisplay(); }
        private void SciOp(char op) { _sci.Op(op == 'm' ? '%' : op); RefreshDisplay(); }
        private void SciUnary(string name) { _sci.Unary(name); RefreshDisplay(); }
        private void SciFact() { _sci.Factorial(); RefreshDisplay(); }
        private void SciPercent() { _sci.Percent(); RefreshDisplay(); }
        private void SciNegate() { _sci.Negate(); RefreshDisplay(); }
        private void SciOpen() { _sci.Open(); RefreshDisplay(); }
        private void SciClose() { _sci.Close(); RefreshDisplay(); }
        private void SciEquals()
        {
            string expr = _sci.Expr;
            _sci.Equals();
            if (!_sci.Error) RecordHistory(expr, _sci.Value);
            RefreshDisplay();
        }
        private void SciClearAll() { _sci.ClearAll(); RefreshDisplay(); }
        private void SciClearEntry() { _sci.ClearEntry(); RefreshDisplay(); }

        // ===================== 动作（程序员）=====================
        private void ProgDigit(string d) { _prog.Digit(d); RefreshDisplay(); }
        private void ProgOp(char op) { _prog.Op(op); RefreshDisplay(); }
        private void ProgEquals()
        {
            string expr = _prog.Expr.Length > 0 ? _prog.Expr + " " + _prog.Value : _prog.Value;
            _prog.Equals();
            if (!_prog.Error) RecordHistory(expr, _prog.BaseCode + " " + _prog.Value);
            RefreshDisplay();
        }
        private void ProgNot() { _prog.Not(); RefreshDisplay(); }
        private void ProgNegate() { _prog.Negate(); RefreshDisplay(); }
        private void ProgClearEntry() { _prog.ClearEntry(); RefreshDisplay(); }
        private void ProgClearAll() { _prog.ClearAll(); RefreshDisplay(); }

        // ===================== 显示 =====================
        private void RefreshDisplay()
        {
            if (_disp == null) return;
            switch (_mode)
            {
                case 1:
                    _disp.Expr = _sci.Error ? "" : _sci.Expr;
                    _disp.Value = _sci.Value;
                    break;
                case 2:
                    _disp.Expr = _prog.Error ? "" : ((_prog.Expr.Length > 0 ? _prog.Expr + "　" : "") + _prog.PreviewLine());
                    _disp.Value = _prog.Error ? _prog.ErrorText : _prog.Value;
                    break;
                case 3:
                    break;
                default:
                    _disp.Expr = (_calc.Memory.Count > 0 ? "M　" : "") + _calc.Expr;
                    _disp.Value = CalcEngine.Norm(_calc.Entry, _calc.Error);
                    break;
            }
            _disp.Invalidate();
        }
    }

    /// <summary>
    /// 计算器显示区：凹槽浅底圆角面板（同全站结果面板），
    /// 上行表达式小字、下行结果大字（右对齐、超宽自动缩字号），右键可复制结果。
    /// </summary>
    internal class CalcDisplay : Control
    {
        private string _expr = "";
        private string _value = "0";

        public string Expr { get => _expr; set => _expr = value ?? ""; }
        public string Value { get => _value; set => _value = value ?? "0"; }

        public CalcDisplay()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (var b0 = new SolidBrush(Parent?.BackColor ?? Theme.CardBg)) g.FillRectangle(b0, ClientRectangle);

            var rc = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            using (var path = Glyph.RoundedRect(rc, Theme.RadiusPanel))
            using (var fill = new SolidBrush(Theme.ResultBg))
            using (var pen = new Pen(Theme.ResultLine, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            const int padX = 16;
            var fExpr = Theme.F(10.5f);   // 共享字体，不 Dispose
            using (var bExpr = new SolidBrush(Theme.Ink3))
            {
                var r = new RectangleF(padX, 10f, Width - padX * 2, 20f);
                var fmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Near, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString(_expr, fExpr, bExpr, r, fmt);
                fmt.Dispose();
            }

            float size = 34f, avail = Width - padX * 2, baseTop = Height - 12f;
            Font fVal = null;
            SizeF sz = SizeF.Empty;
            try
            {
                for (; size >= 16f; size -= 1f)
                {
                    fVal?.Dispose();
                    fVal = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Point);
                    sz = g.MeasureString(_value, fVal, int.MaxValue, StringFormat.GenericTypographic);
                    if (sz.Width <= avail) break;
                }
                using (var bVal = new SolidBrush(Theme.Ink))
                {
                    var r = new RectangleF(padX, baseTop - sz.Height, avail, sz.Height);
                    var fmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap };
                    g.DrawString(_value, fVal, bVal, r, fmt);
                    fmt.Dispose();
                }
            }
            finally { fVal?.Dispose(); }
        }
    }

    /// <summary>0.5 逻辑像素发丝线：与公差页 DrawLine(…, 0.5f, …) 同一口径。
    /// 原来用 Height=1 的实心 Panel，在高 DPI 下会被放大成 2 物理像素，比别处的分隔线粗一档。</summary>
    internal class HairLine : Control
    {
        public Color LineColor = Theme.ResultLine;
        public HairLine()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            Height = 1;
            TabStop = false;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (var p = new Pen(LineColor, 1f))
                e.Graphics.DrawLine(p, 0, 0.5f, Width, 0.5f);
        }
    }
}
