using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// v1.5.87 新增主选项卡：计算器。
    /// 功能对标 Windows 10 计算器「标准」模式（记忆行 MC/MR/M+/M−/MS/M˅、四则、%±、⌫、CE/C、
    /// 1/x、x²、√x、链式连续运算、连按 = 重复上次运算），
    /// 外观完全沿用工具箱既有语言：卡片底 + 1px 发丝边 + 主题青、圆角/直角随设置、深色随系统。
    /// </summary>
    internal class CalcTab : UserControl
    {
        private CalcDisplay _disp;
        private readonly List<double> _mem = new List<double>();
        private ContextMenuStrip _menuResult, _menuMem;

        // ---- 运算状态（对齐 Win10 标准模式）----
        private string _entry = "0";     // 正在输入的这串数字（保持原样，便于退格/补小数点）
        private double _acc;             // 累积值（左操作数）
        private char _op = '\0';         // 待执行运算符 + − × ÷
        private bool _fresh = true;      // 下一个数字是否重新起数
        private bool _repeat;            // 是否可重复上次 = 运算
        private char _lastOp = '\0';
        private double _lastOperand;
        private string _expr = "";       // 显示区上行
        private bool _err;               // 除零等错误态

        public CalcTab()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            BuildUi();
            RefreshDisplay();
        }

        // ===================== 界面 =====================
        private void BuildUi()
        {
            var wrap = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.PageBg,
                Padding = new Padding(16, 14, 16, 12)
            };

            // ---- 标题行（与其它页同一套：图标 28 + 15.75 粗标题 + 10pt 副标题）----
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
            var sub = new Label
            {
                Text = "标准型　·　四则运算　·　支持键盘输入", Left = 130, Top = 13, AutoSize = true,
                Font = Theme.F(10f), ForeColor = Theme.Sub
            };
            head.Controls.Add(ico); head.Controls.Add(title); head.Controls.Add(sub);
            head.Layout += (s2, e2) => { sub.Left = 38 + title.Width + 16; };

            // ---- 主卡：显示区 / 记忆行 / 键盘，三行按比例分 ----
            var card = new RoundPanel
            {
                Dock = DockStyle.Fill, FillColor = Theme.CardBg, BorderColor = Theme.CardLine, Radius = -1,
                Padding = new Padding(14, 12, 14, 12)
            };
            var stack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg,
                ColumnCount = 1, RowCount = 3, Margin = new Padding(0), Padding = new Padding(0)
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 132f));   // 显示区
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));    // 记忆行
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));    // 键盘

            _disp = new CalcDisplay { Dock = DockStyle.Fill, Margin = new Padding(4, 2, 4, 8) };
            _menuResult = MakeMenu("复制结果", () => Theme.CopyText(_disp.Value, this));
            _disp.ContextMenuStrip = _menuResult;
            stack.Controls.Add(_disp, 0, 0);

            // 记忆行：MC MR M+ M− MS M˅（Win10 同名同序）
            var memRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, ColumnCount = 6, RowCount = 1,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            for (int i = 0; i < 6; i++) memRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6f));
            string[] memKeys = { "MC", "MR", "M+", "M−", "MS", "M˅" };
            Action[] memActs =
            {
                MemClear, MemRecall, MemAdd, MemSub, MemStore, MemDropDown
            };
            for (int i = 0; i < memKeys.Length; i++)
            {
                var b = Key(memKeys[i], 4, memActs[i], 9.5f);
                b.Margin = new Padding(4, 2, 4, 4);
                memRow.Controls.Add(b, i, 0);
            }
            stack.Controls.Add(memRow, 0, 1);

            // 键盘：4 列 × 6 行（与 Win10 标准模式同布局）
            var pad = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.CardBg, ColumnCount = 4, RowCount = 6,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            for (int i = 0; i < 4; i++) pad.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            for (int i = 0; i < 6; i++) pad.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6f));

            // 行 1：% CE C ⌫
            pad.Controls.Add(Key("%", 4, Percent, 13f), 0, 0);
            pad.Controls.Add(Key("CE", 4, ClearEntry, 11.5f), 1, 0);
            pad.Controls.Add(Key("C", 4, ClearAll, 11.5f), 2, 0);
            pad.Controls.Add(Key("⌫", 4, Backspace, 13f), 3, 0);
            // 行 2：1/x x² √x ÷
            pad.Controls.Add(Key("1/x", 4, Reciprocal, 11.5f), 0, 1);
            pad.Controls.Add(Key("x²", 4, Square, 11.5f), 1, 1);
            pad.Controls.Add(Key("√x", 4, Sqrt, 11.5f), 2, 1);
            pad.Controls.Add(Key("÷", 3, () => PressOp('÷'), 16f), 3, 1);
            // 行 3：7 8 9 ×
            pad.Controls.Add(Key("7", 2, () => Digit("7"), 15f), 0, 2);
            pad.Controls.Add(Key("8", 2, () => Digit("8"), 15f), 1, 2);
            pad.Controls.Add(Key("9", 2, () => Digit("9"), 15f), 2, 2);
            pad.Controls.Add(Key("×", 3, () => PressOp('×'), 16f), 3, 2);
            // 行 4：4 5 6 −
            pad.Controls.Add(Key("4", 2, () => Digit("4"), 15f), 0, 3);
            pad.Controls.Add(Key("5", 2, () => Digit("5"), 15f), 1, 3);
            pad.Controls.Add(Key("6", 2, () => Digit("6"), 15f), 2, 3);
            pad.Controls.Add(Key("−", 3, () => PressOp('−'), 16f), 3, 3);
            // 行 5：1 2 3 +
            pad.Controls.Add(Key("1", 2, () => Digit("1"), 15f), 0, 4);
            pad.Controls.Add(Key("2", 2, () => Digit("2"), 15f), 1, 4);
            pad.Controls.Add(Key("3", 2, () => Digit("3"), 15f), 2, 4);
            pad.Controls.Add(Key("+", 3, () => PressOp('+'), 16f), 3, 4);
            // 行 6：± 0 . =
            pad.Controls.Add(Key("±", 2, Negate, 14f), 0, 5);
            pad.Controls.Add(Key("0", 2, () => Digit("0"), 15f), 1, 5);
            pad.Controls.Add(Key(".", 2, Dot, 15f), 2, 5);
            pad.Controls.Add(Key("=", 1, Equals, 16f), 3, 5);

            stack.Controls.Add(pad, 0, 2);
            card.Controls.Add(stack);

            wrap.Controls.Add(card);
            wrap.Controls.Add(head);
            Controls.Add(wrap);
        }

        /// <summary>键帽：样式全部走 RoundButton 的 StyleMode（1=主题实底 / 2=卡片细边 / 3=浅青运算符 / 4=浅灰功能键）。</summary>
        private RoundButton Key(string text, int mode, Action act, float size)
        {
            var b = new RoundButton
            {
                Text = text, Dock = DockStyle.Fill, StyleMode = mode,
                Margin = new Padding(5), TabStop = false,
                Font = Theme.F(size, mode == 1 ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = Theme.Ink
            };
            b.Click += (s, e) => act();
            return b;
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

        // ===================== 键盘 =====================
        private Form _host;
        private bool _hooked;

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            // 只有本页可见时才接管全局按键，不影响其它页的输入框
            if (Visible) HookKeys(); else UnhookKeys();
        }

        protected override void Dispose(bool disposing)
        {
            UnhookKeys();
            if (disposing)
            {
                _menuResult?.Dispose();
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
            var k = e.KeyCode;
            if (k >= Keys.D0 && k <= Keys.D9) { Digit(((char)('0' + (k - Keys.D0))).ToString()); e.IsInputKey = true; return; }
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) { Digit(((char)('0' + (k - Keys.NumPad0))).ToString()); e.IsInputKey = true; return; }
            switch (k)
            {
                case Keys.Decimal:
                case Keys.OemPeriod:
                case Keys.Oemcomma: Dot(); e.IsInputKey = true; break;
                case Keys.Add: PressOp('+'); e.IsInputKey = true; break;
                case Keys.Subtract: case Keys.OemMinus: PressOp('−'); e.IsInputKey = true; break;
                case Keys.Multiply: PressOp('×'); e.IsInputKey = true; break;
                case Keys.Divide: case Keys.OemQuestion: PressOp('÷'); e.IsInputKey = true; break;
                case Keys.Enter: Equals(); e.IsInputKey = true; break;
                case Keys.Back: Backspace(); e.IsInputKey = true; break;
                case Keys.Escape: ClearAll(); e.IsInputKey = true; break;
                case Keys.Delete: ClearEntry(); e.IsInputKey = true; break;
                case Keys.D5 when e.Shift: Percent(); e.IsInputKey = true; break;
                case Keys.F9: Negate(); e.IsInputKey = true; break;
            }
        }

        // ===================== 数字与运算 =====================
        private void Digit(string d)
        {
            if (_err) ClearAll();
            if (_fresh || _entry == "0") { _entry = d; _fresh = false; }
            else if (_entry.Length < 18) _entry += d;
            RefreshDisplay();
        }

        private void Dot()
        {
            if (_err) ClearAll();
            if (_fresh) { _entry = "0."; _fresh = false; }
            else if (!_entry.Contains(".")) _entry += ".";
            RefreshDisplay();
        }

        private void PressOp(char op)
        {
            if (_err) return;
            double cur = CurrentValue();
            if (_op != '\0' && !_fresh)
            {
                double r = Apply(_acc, cur, _op);
                if (double.IsNaN(r)) { ShowError(); return; }
                _acc = r;
                _entry = N(_acc);
            }
            else if (_op == '\0')
            {
                _acc = cur;
            }
            _op = op;
            _fresh = true;
            _repeat = false;
            _expr = N(_acc) + " " + Sym(_op);
            RefreshDisplay();
        }

        private void Equals()
        {
            if (_err) return;
            if (_op != '\0')
            {
                double rhs = _fresh ? _acc : CurrentValue();
                double r = Apply(_acc, rhs, _op);
                if (double.IsNaN(r)) { ShowError(); return; }
                _expr = N(_acc) + " " + Sym(_op) + " " + N(rhs) + " =";
                _lastOp = _op; _lastOperand = rhs; _repeat = true;
                _acc = r;
                _entry = N(r);
                _op = '\0';
                _fresh = true;
                RefreshDisplay();
                return;
            }
            // 连按 = ：重复上一次运算
            if (_repeat && _lastOp != '\0')
            {
                double r = Apply(CurrentValue(), _lastOperand, _lastOp);
                if (double.IsNaN(r)) { ShowError(); return; }
                _expr = N(CurrentValue()) + " " + Sym(_lastOp) + " " + N(_lastOperand) + " =";
                _acc = r;
                _entry = N(r);
                _fresh = true;
                RefreshDisplay();
            }
        }

        private void Percent()
        {
            if (_err) return;
            double v = CurrentValue();
            // Win10：加减时按「左操作数的百分比」，乘除时按「当前数 /100」
            double r = (_op == '+' || _op == '−') ? _acc * v / 100.0 : v / 100.0;
            _entry = N(r);
            _fresh = true;
            RefreshDisplay();
        }

        private void Negate()
        {
            if (_err) return;
            if (_entry.StartsWith("−") || _entry.StartsWith("-")) _entry = _entry.Substring(1);
            else if (_entry != "0") _entry = "−" + _entry.Replace("−", "").Replace("-", "");
            _fresh = false;
            RefreshDisplay();
        }

        private void Backspace()
        {
            if (_err) { ClearAll(); return; }
            if (_fresh) return;
            _entry = _entry.Length > 1 ? _entry.Substring(0, _entry.Length - 1) : "0";
            if (_entry == "−" || _entry == "-") _entry = "0";
            RefreshDisplay();
        }

        private void ClearEntry()
        {
            _err = false;
            _entry = "0";
            _fresh = true;
            RefreshDisplay();
        }

        private void ClearAll()
        {
            _err = false;
            _entry = "0";
            _acc = 0;
            _op = '\0';
            _fresh = true;
            _repeat = false;
            _lastOp = '\0';
            _lastOperand = 0;
            _expr = "";
            RefreshDisplay();
        }

        private void Reciprocal()
        {
            double v = CurrentValue();
            if (v == 0) { ShowError("不能除以零"); return; }
            _entry = N(1.0 / v);
            _fresh = true;
            _expr = "1/(" + N(v) + ")";
            RefreshDisplay();
        }

        private void Square()
        {
            double v = CurrentValue();
            _entry = N(v * v);
            _fresh = true;
            _expr = "sqr(" + N(v) + ")";
            RefreshDisplay();
        }

        private void Sqrt()
        {
            double v = CurrentValue();
            if (v < 0) { ShowError("负数不能开方"); return; }
            _entry = N(Math.Sqrt(v));
            _fresh = true;
            _expr = "√(" + N(v) + ")";
            RefreshDisplay();
        }

        // ===================== 记忆 =====================
        private void MemStore()
        {
            _mem.Add(CurrentValue());
            RefreshDisplay();
        }

        private void MemRecall()
        {
            if (_mem.Count == 0) return;
            _entry = N(_mem[_mem.Count - 1]);
            _fresh = true;
            RefreshDisplay();
        }

        private void MemAdd()
        {
            if (_mem.Count == 0) _mem.Add(0);
            _mem[_mem.Count - 1] += CurrentValue();
            RefreshDisplay();
        }

        private void MemSub()
        {
            if (_mem.Count == 0) _mem.Add(0);
            _mem[_mem.Count - 1] -= CurrentValue();
            RefreshDisplay();
        }

        private void MemClear()
        {
            _mem.Clear();
            RefreshDisplay();
        }

        /// <summary>M˅：列出已存记忆，可点击回填，或整体清除。</summary>
        private void MemDropDown()
        {
            _menuMem?.Dispose();
            var m = new ContextMenuStrip
            {
                Font = Theme.F(10f), BackColor = Theme.CardBg, ForeColor = Theme.Ink,
                ShowImageMargin = false, Padding = new Padding(2)
            };
            if (_mem.Count == 0)
            {
                var none = new ToolStripMenuItem("（没有记忆值）") { Enabled = false, ForeColor = Theme.Ink3 };
                m.Items.Add(none);
            }
            else
            {
                for (int i = _mem.Count - 1; i >= 0; i--)
                {
                    double v = _mem[i];
                    var it = new ToolStripMenuItem(N(v)) { ForeColor = Theme.Ink };
                    it.Click += (s, e) => { _entry = N(v); _fresh = true; RefreshDisplay(); };
                    m.Items.Add(it);
                }
                m.Items.Add(new ToolStripSeparator());
                var clr = new ToolStripMenuItem("清除全部记忆") { ForeColor = Theme.Ink };
                clr.Click += (s, e) => MemClear();
                m.Items.Add(clr);
            }
            _menuMem = m;
            m.Show(this, new Point(Width - 220, 170));
        }

        // ===================== 计算与显示 =====================
        private double CurrentValue()
        {
            string s = _entry.Replace("−", "-");
            return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }

        private static double Apply(double a, double b, char op)
        {
            switch (op)
            {
                case '+': return a + b;
                case '−': return a - b;
                case '×': return a * b;
                case '÷': return b == 0 ? double.NaN : a / b;
            }
            return b;
        }

        private static string Sym(char op) => op.ToString();

        private void ShowError(string msg = "不能除以零")
        {
            _err = true;
            _entry = "0";
            _fresh = true;
            _op = '\0';
            _expr = msg;
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            if (_disp == null) return;
            string val = _err ? "0" : Norm(_entry);
            _disp.Expr = (_mem.Count > 0 ? "M　" : "") + _expr;
            _disp.Value = val;
            _disp.Invalidate();
        }

        /// <summary>输入串里的负号统一成排版减号 −，去掉多余前导 0 之后的空串。</summary>
        private static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "0";
            return s.Replace("-", "−");
        }

        /// <summary>结果数字格式化：最多 12 位小数、去尾 0；极大/极小转科学计数。</summary>
        internal static string N(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            if (Math.Abs(v) < 1e-12) v = 0;
            double a = Math.Abs(v);
            if (a != 0 && (a >= 1e15 || a < 1e-9))
                return v.ToString("0.########E+0", CultureInfo.InvariantCulture).Replace("-", "−");
            string s = v.ToString("0.############", CultureInfo.InvariantCulture);
            if (s == "-0") s = "0";
            return s.Replace("-", "−");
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
            // 上行：表达式（右对齐小字，弱化）
            using (var fExpr = Theme.F(10.5f))
            using (var bExpr = new SolidBrush(Theme.Ink3))
            {
                var r = new RectangleF(padX, 10f, Width - padX * 2, 20f);
                var fmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Near, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString(_expr, fExpr, bExpr, r, fmt);
                fmt.Dispose();
            }

            // 下行：结果（右对齐大字；超宽逐级缩字号，最小 15pt）
            float size = 30f, avail = Width - padX * 2, baseTop = Height - 12f;
            Font fVal = null;
            SizeF sz = SizeF.Empty;
            try
            {
                for (; size >= 15f; size -= 1f)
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
}
