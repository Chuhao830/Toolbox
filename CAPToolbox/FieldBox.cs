using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// v1.5.49（用户：所有输入框按 Arous 的方式重做，去掉之前那些补画/找蓝的 hack）。
    ///
    /// 结构：**一个控件，一个画手，一份排版**。
    ///   · 不再有原生 EDIT。Arous 的输入框就是一个自己画的元素：字、选中底、光标都从同一份排版派生；
    ///     以前这里放着一个原生 TextBox，它自己会画字、画系统蓝高亮、画光标，我只能在后面补画去盖，
    ///     两个画手抢同一块像素 → 反复覆盖闪动、字和光标两套坐标 → 数值上下摆。根子就在这里。
    ///   · 排版：每个字符的前进宽度量一次（TextRenderer，NoPadding/SingleLine/NoPrefix），
    ///     得到 adv[i]（前 i 个字的宽度）。文字按 adv[i] 逐字落笔，选中底和光标也从 adv 取 → 天生对齐。
    ///   · 纵向：字形墨迹居中（TextInk），和全站文字同一把尺，和控件高度/DPI 无关。
    ///   · 光标：自己画、自己闪（530ms），有选中时不显示。
    ///   · 输入：键、鼠标、剪贴板、输入法（WM_IME_CHAR）都在这里处理。
    ///
    /// 对外保留原来 TextBox 的那点接口（Text/TextLength/SelectionStart/SelectionLength/
    /// Select/SelectAll/GetPositionFromCharIndex/PreferredHeight/Cue/TextAlign），调用处不用改。
    /// </summary>
    internal class PlainBox : Control
    {
        private string _text = "";
        private int _anchor, _caret;
        private int _scroll;
        private bool _drag;
        private string _cue;
        private bool _readOnly;
        private HorizontalAlignment _align = HorizontalAlignment.Left;
        private Color _ink = Theme.Ink;

        private bool _caretOn = true;
        private System.Windows.Forms.Timer _blink;

        // 排版缓存（同一串字 + 同一字体只量一次）
        private string _layText;
        private Font _layFont;
        private int[] _adv;      // _adv[i] = 前 i 个字的宽度，长度 n+1

        private const int LeftPad = 1;

        private const TextFormatFlags TF = TextFormatFlags.Left | TextFormatFlags.Top |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        public PlainBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Theme.CardBg;
            ForeColor = Theme.Ink;
            Cursor = Cursors.IBeam;
            Font = Theme.F(10.5f);
            AccessibleRole = AccessibleRole.Text;
        }

        // ---------------- 对外接口（与原 TextBox 同名） ----------------
        public override string Text
        {
            get { return _text; }
            set { SetTextCore(value, false); }
        }

        public int TextLength { get { return _text.Length; } }

        /// <summary>兼容旧调用（旧版会设 FixedSingle 再由外壳改 None）：这里没有原生边框，忽略即可。</summary>
        public BorderStyle BorderStyle { get; set; }

        public int PreferredHeight { get { return Height; } }

        public HorizontalAlignment TextAlign
        {
            get { return _align; }
            set { _align = value; Invalidate(); }
        }

        public bool ReadOnly
        {
            get { return _readOnly; }
            set { _readOnly = value; Invalidate(); }
        }

        public int SelectionStart
        {
            get { return Math.Min(_anchor, _caret); }
            set { Select(value, SelectionLength); }
        }

        public int SelectionLength
        {
            get { return Math.Abs(_caret - _anchor); }
            set { Select(SelectionStart, value); }
        }

        public void Select(int start, int length)
        {
            start = Math.Max(0, Math.Min(_text.Length, start));
            int end = Math.Max(start, Math.Min(_text.Length, start + Math.Max(0, length)));
            _anchor = start;
            _caret = end;
            EnsureCaretVisible();
            RestartBlink();
            Invalidate();
        }

        public void SelectAll()
        {
            _anchor = 0;
            _caret = _text.Length;
            EnsureCaretVisible();
            Invalidate();
        }

        public Point GetPositionFromCharIndex(int index)
        {
            EnsureLayout();
            index = Math.Max(0, Math.Min(_text.Length, index));
            return new Point(LeftPad + _adv[index] - _scroll, 0);
        }

        /// <summary>占位提示：自己画灰字（Arous 也是独立一层，不用系统 cue banner）。</summary>
        public string Cue
        {
            get { return _cue; }
            set { _cue = value; Invalidate(); }
        }

        public static void SetCue(Control tb, string cue)
        {
            var pb = tb as PlainBox;
            if (pb != null) { pb.Cue = cue; return; }
        }

        public override Color ForeColor
        {
            get { return _ink; }
            set { _ink = value; Invalidate(); }
        }

        protected override void OnBackColorChanged(EventArgs e) { base.OnBackColorChanged(e); Invalidate(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); _adv = null; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); EnsureCaretVisible(); Invalidate(); }

        // ---------------- 文本与排版 ----------------
        private void SetTextCore(string s, bool selectAll)
        {
            s = s ?? "";
            s = s.Replace("\r", "").Replace("\n", "");   // 单行：换行一律吃掉
            if (s == _text) return;
            _text = s;
            _adv = null;
            if (selectAll) { _anchor = 0; _caret = s.Length; }
            else { _anchor = _caret = Math.Min(_caret, s.Length); }
            EnsureCaretVisible();
            RestartBlink();
            Invalidate();
            OnTextChanged(EventArgs.Empty);
        }

        private void EnsureLayout()
        {
            string t = _text;
            if (_adv != null && _layText == t && _layFont == Font) return;
            _layText = t;
            _layFont = Font;
            var adv = new int[t.Length + 1];
#if NET48
            // v1.6.8（用户截图：数字中间裂开一条缝，"7 .85" / "1 68" / "6 0"）：
            // .NET Framework 的 TextRenderer.MeasureText 量「整串」时比它自己逐字画出来的宽 1~3px，
            // 而本控件是逐字落笔、坐标取整串累计宽——每字后面就多出一小块空白，越靠前越明显。
            // .NET 8 那套 MeasureText 已经和 DrawText 对齐，所以只有 net48 版露馅。
            // 这里改成「逐字量、再累加」，与逐字绘制严格同源；数字没有 kerning，丢掉整串 kerning 无副作用。
            int acc = 0;
            for (int i = 1; i <= t.Length; i++)
            {
                int cw = TextRenderer.MeasureText(t.Substring(i - 1, 1), Font,
                    new Size(int.MaxValue, int.MaxValue), TF).Width;
                acc += Math.Max(1, cw);
                adv[i] = acc;
            }
#else
            for (int i = 1; i <= t.Length; i++)
            {
                int w = TextRenderer.MeasureText(t.Substring(0, i), Font, new Size(int.MaxValue, int.MaxValue),
                    TF).Width;
                adv[i] = Math.Max(adv[i - 1], w);
            }
#endif
            _adv = adv;
        }

        private int MeasureCue(string cue)
        {
            if (string.IsNullOrEmpty(cue)) return 0;
            return TextRenderer.MeasureText(cue, Font, new Size(int.MaxValue, int.MaxValue), TF).Width;
        }

        /// <summary>横向：把光标/选区拉回可视区（自己滚动，不再问原生）。</summary>
        private void EnsureCaretVisible()
        {
            if (_adv == null) EnsureLayout();
            int view = Math.Max(1, ClientSize.Width - LeftPad * 2);
            int cx = _adv[Math.Max(0, Math.Min(_text.Length, _caret))];
            if (cx - _scroll > view) _scroll = cx - view;
            if (cx - _scroll < 0) _scroll = cx;
            if (_scroll < 0) _scroll = 0;
        }

        // ---------------- 绘制：唯一画手 ----------------
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int w = ClientSize.Width, h = ClientSize.Height;
            using (var bg = new SolidBrush(BackColor)) g.FillRectangle(bg, 0, 0, w, h);
            if (w <= 0 || h <= 0) return;
            EnsureLayout();

            // 纵向：按「字体行」居中——参照串带升部+降部+CJK，量一次就固定不动。
            // 不能用当前字符串的墨迹：数字没有降部，按它居中会整体偏高；换个数值墨迹高度也变，
            // 于是同一行数字上下跳（v1.5.49 用户实测：数值框文字没上下居中）。
            var ik = RefInk(h);
            int ty = (h - ik.Height) / 2 - ik.Top;

            if (_text.Length == 0)
            {
                if (!string.IsNullOrEmpty(_cue))
                {
                    int cw = MeasureCue(_cue);
                    int cx = TextOriginX(cw, w);
                    TextRenderer.DrawText(g, _cue, Font, new Rectangle(cx, ty, Math.Max(8, w - cx), h),
                        Theme.Weak, TF);
                }
                DrawCaret(g, ty, ik, w);
                return;
            }

            // 选中底：只包住被选中的那几个字形；没焦点不画（Arous 同规矩，也避免程序回填数值后
            // 整片淡底常驻——那正是 v1.5.49「为什么永久选中上色」的来源）
            if (Focused && _anchor != _caret)
            {
                int s0 = Math.Min(_anchor, _caret), e0 = Math.Max(_anchor, _caret);
                s0 = Math.Max(0, Math.Min(_text.Length, s0));
                e0 = Math.Max(0, Math.Min(_text.Length, e0));
                int x0 = LeftPad + _adv[s0] - _scroll;
                int x1 = LeftPad + _adv[e0] - _scroll;
                x0 = Math.Max(0, x0);
                x1 = Math.Min(w, x1);
                if (x1 > x0)
                {
                    using (var br = new SolidBrush(Blend(BackColor, Theme.Teal, 0.34)))
                        g.FillRectangle(br, new Rectangle(x0, ty + ik.Top - 1, x1 - x0, ik.Height + 2));
                }
            }

            // 文字：逐字按 adv 落笔（和光标、选中底同一份排版）
            Color col = Enabled ? _ink : Theme.Weak;
            TextRenderer.DrawText(g, "", Font, Rectangle.Empty, col, TF);   // 建立 GDI 缓存，避免首帧慢
            for (int i = 0; i < _text.Length; i++)
            {
                int x = LeftPad + _adv[i] - _scroll;
                if (x >= w) break;
                int cw = Math.Max(4, _adv[i + 1] - _adv[i] + 2);
                if (x + cw <= 0) continue;
                TextRenderer.DrawText(g, _text[i].ToString(), Font, new Rectangle(x, ty, cw + 6, h), col, TF);
            }

            DrawCaret(g, ty, ik, w);
        }

        // 参照墨迹（字体行）：只跟字体和控件高度有关，与具体数值无关
        private TextInk.Box _refInk;
        private int _refBoxH = -1;
        private Font _refFont;

        private TextInk.Box RefInk(int h)
        {
            if (_refBoxH != h || !ReferenceEquals(_refFont, Font))
            {
                _refInk = TextInk.Measure("国H0", Font, h);   // 不带降部：数字/大写字母的墨迹块正好上下均分，和旁边下拉框同一防线
                _refBoxH = h;
                _refFont = Font;
            }
            return _refInk;
        }

        private int TextOriginX(int textWidth, int view)
        {
            if (_align == HorizontalAlignment.Center) return Math.Max(LeftPad, (view - textWidth) / 2);
            if (_align == HorizontalAlignment.Right) return Math.Max(LeftPad, view - textWidth - LeftPad);
            return LeftPad;
        }

        private void DrawCaret(Graphics g, int ty, TextInk.Box ik, int w)
        {
            if (!Focused || !_caretOn || !Enabled) return;
            if (_anchor != _caret) return;                 // 有选中就不显示光标（同 Arous）
            int cx = LeftPad + _adv[Math.Max(0, Math.Min(_text.Length, _caret))] - _scroll;
            if (cx < 0 || cx > w) return;
            using (var b = new SolidBrush(_ink))
                g.FillRectangle(b, new Rectangle(cx, ty + ik.Top - 1, 1, ik.Height + 2));
        }

        private static Color Blend(Color back, Color fore, double a)
        {
            return Color.FromArgb(
                (int)Math.Round(back.R * (1 - a) + fore.R * a),
                (int)Math.Round(back.G * (1 - a) + fore.G * a),
                (int)Math.Round(back.B * (1 - a) + fore.B * a));
        }

        // ---------------- 光标闪烁 ----------------
        private void RestartBlink()
        {
            _caretOn = true;
            if (_blink == null)
            {
                _blink = new System.Windows.Forms.Timer { Interval = 530 };
                _blink.Tick += (s, e) => { _caretOn = !_caretOn; Invalidate(); };
            }
            _blink.Stop();
            if (Focused) _blink.Start();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            RestartBlink();
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            if (_blink != null) _blink.Stop();
            _caretOn = false;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _blink != null) { _blink.Stop(); _blink.Dispose(); _blink = null; }
            base.Dispose(disposing);
        }

        // ---------------- 编辑操作 ----------------
        private void ReplaceSelection(string insert)
        {
            if (_readOnly) return;
            int s0 = Math.Min(_anchor, _caret), e0 = Math.Max(_anchor, _caret);
            s0 = Math.Max(0, Math.Min(_text.Length, s0));
            e0 = Math.Max(0, Math.Min(_text.Length, e0));
            string t = _text.Substring(0, s0) + insert + _text.Substring(e0);
            int caret = s0 + insert.Length;
            _text = t;
            _adv = null;
            _anchor = _caret = caret;
            EnsureCaretVisible();
            RestartBlink();
            Invalidate();
            OnTextChanged(EventArgs.Empty);
        }

        private void DeleteSelection()
        {
            if (_readOnly) return;
            int s0 = Math.Min(_anchor, _caret), e0 = Math.Max(_anchor, _caret);
            if (e0 <= s0) return;
            _text = _text.Remove(s0, e0 - s0);
            _adv = null;
            _anchor = _caret = s0;
            EnsureCaretVisible();
            Invalidate();
            OnTextChanged(EventArgs.Empty);
        }

        private void CopySelection(bool cut)
        {
            int s0 = Math.Min(_anchor, _caret), e0 = Math.Max(_anchor, _caret);
            string v = e0 > s0 ? _text.Substring(s0, e0 - s0) : _text;
            if (string.IsNullOrEmpty(v)) return;
            try { Theme.CopyText(v, this); } catch { try { Clipboard.SetText(v); } catch { } }
            if (cut && e0 > s0) DeleteSelection();
        }

        private void PasteFromClipboard()
        {
            if (_readOnly) return;
            string v = null;
            try { if (Clipboard.ContainsText()) v = Clipboard.GetText(); } catch { }
            if (string.IsNullOrEmpty(v)) return;
            v = v.Replace("\r", "").Replace("\n", "").Replace("\t", " ");
            ReplaceSelection(v);
        }

        private int IndexAtX(int x)
        {
            EnsureLayout();
            int px = x - LeftPad + _scroll;
            int lo = 0, hi = _text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_adv[mid] <= px) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>方向键/Home/End/Delete 必须当"输入键"收进来，否则会被 WinForms 当成对话框导航键抢走。</summary>
        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
                case Keys.Home: case Keys.End: case Keys.Delete: case Keys.Back:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        // ---------------- 键 ----------------
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (e.Handled) return;
            char ch = e.KeyChar;
            if (ch < ' ' || ch == (char)127) return;                 // 退格/回车等交给 OnKeyDown
            if (_readOnly || !Enabled) return;
            ReplaceSelection(ch.ToString());
            e.Handled = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);                                        // 先把 KeyDown 交给外部（Enter/Esc 等）
            if (e.Handled || e.SuppressKeyPress) return;

            bool shift = (ModifierKeys & Keys.Shift) != 0;
            bool ctrl = (ModifierKeys & Keys.Control) != 0;
            int s0 = Math.Min(_anchor, _caret), e0 = Math.Max(_anchor, _caret);

            if (ctrl)
            {
                switch (e.KeyCode)
                {
                    case Keys.A: SelectAll(); e.Handled = e.SuppressKeyPress = true; return;
                    case Keys.C: CopySelection(false); e.Handled = e.SuppressKeyPress = true; return;
                    case Keys.X: CopySelection(true); e.Handled = e.SuppressKeyPress = true; return;
                    case Keys.V: PasteFromClipboard(); e.Handled = e.SuppressKeyPress = true; return;
                }
                return;
            }

            switch (e.KeyCode)
            {
                case Keys.Back:
                    if (_readOnly) return;
                    if (e0 > s0) DeleteSelection();
                    else if (_caret > 0)
                    {
                        _text = _text.Remove(_caret - 1, 1);
                        _adv = null;
                        _anchor = _caret = _caret - 1;
                        EnsureCaretVisible(); RestartBlink(); Invalidate();
                        OnTextChanged(EventArgs.Empty);
                    }
                    e.Handled = e.SuppressKeyPress = true;
                    return;

                case Keys.Delete:
                    if (_readOnly) return;
                    if (e0 > s0) DeleteSelection();
                    else if (_caret < _text.Length)
                    {
                        _text = _text.Remove(_caret, 1);
                        _adv = null;
                        EnsureCaretVisible(); RestartBlink(); Invalidate();
                        OnTextChanged(EventArgs.Empty);
                    }
                    e.Handled = e.SuppressKeyPress = true;
                    return;

                case Keys.Left:
                    MoveCaret(shift, s0 > e0 || (e0 > s0 && !shift) ? s0 : Math.Max(0, _caret - 1), shift);
                    e.Handled = e.SuppressKeyPress = true;
                    return;

                case Keys.Right:
                    MoveCaret(shift, (e0 > s0 && !shift) ? e0 : Math.Min(_text.Length, _caret + 1), shift);
                    e.Handled = e.SuppressKeyPress = true;
                    return;

                case Keys.Home:
                    MoveCaret(shift, 0, shift);
                    e.Handled = e.SuppressKeyPress = true;
                    return;

                case Keys.End:
                    MoveCaret(shift, _text.Length, shift);
                    e.Handled = e.SuppressKeyPress = true;
                    return;
            }
        }

        private void MoveCaret(bool shift, int target, bool extend)
        {
            if (extend)
            {
                if (_anchor == _caret) _anchor = _caret;
                _caret = Math.Max(0, Math.Min(_text.Length, target));
            }
            else
            {
                _anchor = _caret = Math.Max(0, Math.Min(_text.Length, target));
            }
            EnsureCaretVisible();
            RestartBlink();
            Invalidate();
        }

        // ---------------- 鼠标 ----------------
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (!Focused) Focus();
            _drag = true;
            int i = IndexAtX(e.X);
            _anchor = _caret = i;
            RestartBlink();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_drag) return;
            int i = IndexAtX(e.X);
            if (i == _caret) return;
            _caret = i;
            EnsureCaretVisible();
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) { _drag = false; return; }
            if (e.Button == MouseButtons.Right)
            {
                // 右键即复制（与全站数值框一致）
                int s0 = Math.Min(_anchor, _caret), e0 = Math.Max(_anchor, _caret);
                if (e0 <= s0) { CopySelection(false); return; }
                CopySelection(false);
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left) SelectAll();
        }

        // ---------------- 系统消息 ----------------
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct COMPOSITIONFORM
        {
            public int dwStyle; public POINT ptCurrentPos; public RECT rcArea;
        }
        [DllImport("imm32.dll")]
        private static extern IntPtr ImmGetContext(IntPtr hWnd);
        [DllImport("imm32.dll")]
        private static extern bool ImmSetCompositionWindow(IntPtr hIMC, ref COMPOSITIONFORM form);
        [DllImport("imm32.dll")]
        private static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder sb, int max);

        private const int WM_SETTEXT = 0x000C, WM_GETTEXT = 0x000D, WM_GETTEXTLENGTH = 0x000E,
                          WM_ERASEBKGND = 0x0014, WM_IME_CHAR = 0x0286,
                          WM_IME_STARTCOMPOSITION = 0x010D, WM_CHAR = 0x0102, EM_SETSEL = 0x00B1;

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_SETTEXT:
                    {
                        // 外部程序直接发 WM_SETTEXT：只换文字，不选中（否则程序回填数值会留下整片选中底）
                        string s = Marshal.PtrToStringUni(m.LParam) ?? "";
                        SetTextCore(s, false);
                        _anchor = _caret = _text.Length;
                        m.Result = IntPtr.Zero;
                        return;
                    }
                case EM_SETSEL:   // 0x00B1：wParam=起点，lParam=终点（负值表示取末尾），给自动化显式选区用
                    {
                        int a5 = (int)m.WParam;
                        int b5 = (int)m.LParam;
                        int n5 = _text.Length;
                        if (b5 < 0) b5 = n5;
                        a5 = Math.Max(0, Math.Min(n5, a5));
                        b5 = Math.Max(0, Math.Min(n5, b5));
                        _anchor = a5; _caret = b5;
                        EnsureCaretVisible();
                        RestartBlink();
                        Invalidate();
                        m.Result = IntPtr.Zero;
                        return;
                    }
                case WM_GETTEXTLENGTH:
                    m.Result = (IntPtr)_text.Length;
                    return;
                case WM_GETTEXT:
                    {
                        int max = (int)m.WParam;
                        if (max > 0 && m.LParam != IntPtr.Zero)
                        {
                            string s = _text.Length >= max ? _text.Substring(0, max - 1) : _text;
                            var bytes = System.Text.Encoding.Unicode.GetBytes(s + "\0");
                            Marshal.Copy(bytes, 0, m.LParam, bytes.Length);
                            m.Result = (IntPtr)s.Length;
                        }
                        else m.Result = IntPtr.Zero;
                        return;
                    }
                case WM_ERASEBKGND:
                    m.Result = (IntPtr)1;
                    return;
                case WM_CHAR:
                    {
                        // 真实打字走 WinForms 的 ProcessKeyMessage → OnKeyPress，不会到这里；
                        // 这里是给「直接 SendMessage(WM_CHAR)」的自动化留的通路。
                        char c1 = (char)((int)m.WParam & 0xFFFF);
                        OnKeyPress(new KeyPressEventArgs(c1) { Handled = false });
                        m.Result = IntPtr.Zero;
                        return;
                    }
                case 0x0100:   // WM_KEYDOWN（同上：直接投递时才有）
                    {
                        OnKeyDown(new KeyEventArgs((Keys)((int)m.WParam & 0xFFFF)));
                        m.Result = IntPtr.Zero;
                        return;
                    }
                case WM_IME_CHAR:
                    {
                        if (!_readOnly && Enabled)
                        {
                            char ch = (char)((int)m.WParam & 0xFFFF);
                            if (ch >= ' ') ReplaceSelection(ch.ToString());
                        }
                        m.Result = IntPtr.Zero;
                        return;
                    }
                case WM_IME_STARTCOMPOSITION:
                    {
                        MoveCompositionWindow();
                        base.WndProc(ref m);
                        return;
                    }
            }
            base.WndProc(ref m);
        }

        private void MoveCompositionWindow()
        {
            try
            {
                if (!IsHandleCreated) return;
                EnsureLayout();
                IntPtr h = ImmGetContext(Handle);
                if (h == IntPtr.Zero) return;
                int cx = LeftPad + _adv[Math.Max(0, Math.Min(_text.Length, _caret))] - _scroll;
                var form = new COMPOSITIONFORM
                {
                    dwStyle = 2,   // CFS_POINT
                    ptCurrentPos = new POINT { x = cx, y = Math.Max(0, (ClientSize.Height - Font.Height) / 2) },
                    rcArea = new RECT { left = 0, top = 0, right = ClientSize.Width, bottom = ClientSize.Height }
                };
                ImmSetCompositionWindow(h, ref form);
                ImmReleaseContext(Handle, h);
            }
            catch { }
        }
    }
}
