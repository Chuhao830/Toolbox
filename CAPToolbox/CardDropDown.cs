using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// 卡片式下拉弹层（v1.5.36 引入，v1.6.1 重画）。
    /// v1.5.36：原生 ComboBox 的弹出列表是系统窗口（蓝/灰 3D 边、无圆角），改成自绘卡片弹层。
    /// v1.6.1（用户：所有下拉条都跟钢丝螺套页一样、圆角/描边/条目要和全站统一）：
    ///   1. 圆角真正生效 —— Region 用「矩形放大 2px、半径同步 +2」的圆角路径，描边不再被自身裁掉；
    ///   2. 条目改成独立圆角小方块（块间 2px 缝隙），与钢丝螺套页表格同一套块状语言；
    ///   3. 右侧滚动条换成全站 6px 细条（Theme.Weak、170 alpha、静止 1.6s 淡出、悬停/滚动显形、可拖）；
    ///   4. 描边由整圈主题绿改为与输入框一致的灰发丝边。
    /// 交互不变：点外部 / Esc 关闭，上下键 + 回车可选，选中仍走 SelectedIndexChanged。
    /// </summary>
    public class CardDropDown : Form
    {
        private const int RowH = 30, PadY = 5, PadX = 5, ItemGap = 2, BarW = 6, BarPad = 4, MaxRows = 11;
        private const int MaxAlpha = 170, IdleTicks = 32;

        private static CardDropDown _open;

        /// <summary>CI 取证用：当前弹着的卡片（没有则 null）。</summary>
        internal static CardDropDown OpenForTest { get { return _open; } }

        /// <summary>CI 取证用：模拟鼠标滑到第 idx 项上（只改高亮并重绘，不动选中项）。</summary>
        internal void HoverForTest(int idx)
        {
            if (_cb == null) return;
            if (idx < 0 || idx >= _cb.Items.Count) return;
            if (idx < _top) _top = idx;
            if (idx > _top + _rows - 1) _top = idx - _rows + 1;
            _top = Math.Max(0, Math.Min(MaxTop, _top));
            _hover = idx;
            Invalidate();
        }

        private readonly ComboBox _cb;
        private readonly int _w, _rows;
        private int _hover = -1, _top, _shownAt;
        private bool _activated;

        private int _alpha, _idle;
        private bool _barHover, _dragBar;
        private int _dragY0, _dragTop0;
        private readonly Timer _timer;
        private Rectangle _scrRect;          // 弹出时的屏幕矩形（关闭后要按这块把主窗重画一遍）

        public static void Toggle(ComboBox cb, int width)
        {            if (cb == null || cb.Items.Count == 0) return;
            if (_open != null)
            {
                var old = _open;
                _open = null;
                bool same = old._cb == cb;
                try { old.Close(); } catch { }
                if (same) return;      // 再点一次 = 收起
            }
            var d = new CardDropDown(cb, width);
            _open = d;
            d.ShowDrop();
        }

        private CardDropDown(ComboBox cb, int width)
        {
            _cb = cb;
            _w = Math.Max(40, HostWidth(cb, width));   // v1.5.41：严格等于外壳宽度（包括很窄的「基本偏差」那种 60px 小框）
            _rows = Math.Min(MaxRows, cb.Items.Count);
            AutoScaleMode = AutoScaleMode.None;   // v1.5.38：不允许按字体/DPI 再缩放，否则 Region 与窗口不等宽、右边界被裁
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.CardBg;
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            ClientSize = new Size(_w, _rows * RowH + PadY * 2);
            int sel = cb.SelectedIndex;
            _top = Math.Max(0, Math.Min(Math.Max(0, cb.Items.Count - _rows), sel - _rows / 2));
            _hover = sel >= 0 ? sel : 0;
            int fi = Math.Max(0, Math.Min(cb.Items.Count - 1, _hover));
            _hover = fi;
            if (_hover < _top) _top = _hover;
            if (_hover > _top + _rows - 1) _top = _hover - _rows + 1;

            _timer = new Timer { Interval = 50 };
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
            _alpha = MaxAlpha;
            _idle = 0;
        }

        /// <summary>卡片宽度/左缘跟随下拉外壳（找不到 shell 就用控件自身宽度），避免宽出去被裁。</summary>
        private static int HostWidth(ComboBox cb, int fallback)
        {
            var host = HostOf(cb);
            int w = host != null ? host.Width : fallback;
            return w > 40 ? w : fallback;
        }

        private static Control HostOf(Control c)
        {
            for (var p = c == null ? null : c.Parent; p != null; p = p.Parent)
                if (p is RoundFrame) return p;
            return null;
        }

        private void ShowDrop()
        {
            // 卡片与下拉外壳左右对齐（原生 ComboBox 在外壳里有 4px 内缩，直接用它的坐标会错开）
            var host = (Control)HostOf(_cb) ?? _cb;
            int hx = host.PointToScreen(Point.Empty).X;
            int hyTop = host.PointToScreen(Point.Empty).Y;
            int hyBottom = host.PointToScreen(new Point(0, host.Height)).Y;
            var scr = Screen.FromControl(_cb).WorkingArea;
            int h = _rows * RowH + PadY * 2;
            int y = hyBottom + 2;
            if (y + h > scr.Bottom) y = hyTop - h - 2;
            int px = Math.Max(scr.Left, Math.Min(hx, scr.Right - _w));
            y = Math.Max(scr.Top, Math.Min(y, scr.Bottom - h));

            // 先摆好位置和大小再显示，避免「先出现在错误位置再跳过去」把第一行顶到外壳底下
            ClientSize = new Size(_w, h);
            Location = new Point(px, y);
            // v1.6.4（用户：明显跳动覆盖）：给弹层挂上主窗作为 Owner——两者由系统成对合成，
            // 关闭时也不会在中间闪出一帧「主窗已经重画/弹层还没消失」或反过来的白块。
            try
            {
                var owner = _cb.FindForm();
                if (owner != null && owner != this) Owner = owner;
            }
            catch { }
            Show();
            _scrRect = new Rectangle(Location, Size);
            // v1.5.38（用户：下拉框右边界缺失）：窗口显示后可能被系统按 DPI/字体再缩放一档，
            // 那会让「实际宽度」和 Region 对不上、右边被裁。这里在显示后把尺寸与位置再钉一次，
            // 并按最终 ClientSize 重建 Region，四条边就都完整落在窗口内了。
            var want = new Size(_w, h);
            if (ClientSize != want) ClientSize = want;
            Location = new Point(px, y);
            ApplyRegion();
            Invalidate();

            _shownAt = Environment.TickCount;
            Activate();
            BringToFront();
        }

        private static int Rr { get { return Math.Max(0, Theme.RadiusControl); } }

        /// <summary>
        /// v1.6.1：圆角真正生效的关键。
        /// v1.6.1 定稿：矩形只放大 1px、半径 +1 —— 圆弧圆心与描边同心，
        ///   ① 描边外沿（半径 r+0.7）仍在 R=r+1 之内，描边不会被自身裁掉；
        ///   ② 但窗口角点 (0,0) 到圆心距离 = 1.414r > r+1（r≥3.4 时成立），角上多余月牙被真正裁掉，
        ///      露出下面的真实背景（白卡/页面底），不会在白卡上留下一圈浅灰月牙。
        ///   故 OnPaint 里不再用 PageBg 填角，直接 CardBg 即可。
        /// </summary>
        private void ApplyRegion()
        {
            int r = Rr;
            if (r <= 0) { Region = null; return; }   // 直角主题：整块方窗，不裁
            using (var path = Glyph.RoundedRect(
                       new RectangleF(-1, -1, ClientSize.Width + 2, ClientSize.Height + 2), r + 1))
                Region = new Region(path);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRegion();
            Invalidate();
        }

        private int RowAt(int y)
        {
            if (y < PadY) return -1;
            int i = (int)((y - PadY) / (float)RowH);
            if (i < 0 || i >= _rows) return -1;
            int idx = _top + i;
            return idx >= 0 && idx < _cb.Items.Count ? idx : -1;
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _activated = true;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            // 弹出瞬间鼠标抬起会把焦点弹回主窗（Deactivate 立刻触发），不能据此立刻收卡片；
            // 只有「真正激活过、且已过 300ms」之后的失焦才算用户点了别处。
            if (!_activated) return;
            if (Environment.TickCount - _shownAt < 300) return;
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_open == this) _open = null;
            try { _timer.Stop(); _timer.Dispose(); } catch { }
            // v1.6.4（用户：明显跳动覆盖）：弹层收走后，把它原来盖住的那块在主窗上显式重画一次，
            // 否则某些 DPI/合成状态下会留下一个白块，直到鼠标划过才被刷掉。
            try
            {
                var f = _cb != null ? _cb.FindForm() : null;
                if (f != null && !f.IsDisposed && _scrRect.Width > 0)
                {
                    var r = f.RectangleToClient(_scrRect);
                    r.Inflate(6, 6);
                    f.Invalidate(r, true);
                    f.Update();
                }
            }
            catch { }
            base.OnFormClosed(e);
        }

        private bool NeedBar { get { return _cb.Items.Count > _rows; } }
        private int MaxTop { get { return Math.Max(0, _cb.Items.Count - _rows); } }

        private void ShowBar() { if (!NeedBar) return; _alpha = MaxAlpha; _idle = 0; Invalidate(); }

        private void Tick()
        {
            if (!NeedBar) { if (_alpha != 0) { _alpha = 0; Invalidate(); } return; }
            if (_barHover || _dragBar) { _alpha = MaxAlpha; _idle = 0; return; }
            if (_alpha >= MaxAlpha) { if (++_idle < IdleTicks) return; _idle = 0; }
            if (_alpha <= 0) return;
            _alpha = Math.Max(0, _alpha - 18);
            Invalidate(new Rectangle(Math.Max(0, ClientSize.Width - BarW - BarPad - 6), 0, BarW + BarPad + 6, ClientSize.Height));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int w = ClientSize.Width, h = ClientSize.Height;
            int r = Rr;

            // 角上多余月牙已由 Region 裁掉（见 ApplyRegion），这里只用卡片底色铺底
            g.Clear(Theme.CardBg);

            // 卡片本体：整块填充 + 1px 灰发丝描边（与输入框同一套，不再用整圈主题绿）
            var card = new RectangleF(0.5f, 0.5f, Math.Max(1, w - 1), Math.Max(1, h - 1));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var fill = new SolidBrush(Theme.CardBg))
            using (var line = new Pen(Theme.CardLineStrong, 1f))
            {
                if (r > 0)
                {
                    using (var p = Glyph.RoundedRect(card, r)) { g.FillPath(fill, p); g.DrawPath(line, p); }
                }
                else
                {
                    g.FillRectangle(fill, card);
                    g.DrawRectangle(line, 0, 0, w - 1, h - 1);
                }
            }

            int sel = _cb.SelectedIndex;
            int blockW = Math.Max(10, w - PadX * 2 - (NeedBar ? BarW + BarPad : 0));
            int rad = Theme.RadiusSmall;

            using (var bSel = new SolidBrush(Theme.Teal))
            using (var bHover = new SolidBrush(Theme.TealLight))
            using (var bInk = new SolidBrush(Theme.Ink))
            using (var bWhiteTxt = new SolidBrush(Color.White))
            {
                for (int i = 0; i < _rows; i++)
                {
                    int idx = _top + i;
                    if (idx >= _cb.Items.Count) break;
                    // v1.6.1：每个条目是一块独立圆角小方块（块间 2px 缝），与钢丝螺套页表格同一套块状语言
                    var block = new RectangleF(PadX, PadY + i * RowH, blockW, RowH - ItemGap);
                    bool isSel = idx == sel;
                    bool isHov = idx == _hover;
                    if (isSel || isHov)
                    {
                        using (var p = Glyph.RoundedRect(block, Math.Max(0, rad)))
                            g.FillPath(isSel ? bSel : bHover, p);
                    }
                    string txt = _cb.GetItemText(_cb.Items[idx]) ?? "";
                    // 条目左内边距与下拉框里显示的值对齐（PadX 5 + 10 = 外壳内 15，与 ComboCap 的 14+1 同一条竖线），展开前后文字不跳
                    var ik = TextInk.Measure(txt, _cb.Font, (int)block.Height);
                    int ty = (int)(block.Y + (block.Height - ik.Height) / 2 - ik.Top);
                    var tr2 = new Rectangle((int)block.X + 10, ty, Math.Max(6, (int)block.Width - 14), (int)block.Height);
                    TextRenderer.DrawText(g, txt, _cb.Font, tr2, isSel ? Color.White : Theme.Ink,
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine |
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }

                // 右侧 6px 细条：全站同一套（Theme.Weak、淡入淡出、可拖）
                if (NeedBar && _alpha > 0)
                {
                    int track = Math.Max(1, h - PadY * 2);
                    int thumb = Math.Max(30, (int)Math.Round(track * (double)_rows / Math.Max(1, _cb.Items.Count)));
                    int span = Math.Max(1, track - thumb);
                    int pos = (int)Math.Round(span * (_top / (double)Math.Max(1, MaxTop)));
                    pos = Math.Max(0, Math.Min(span, pos));
                    var bar = new RectangleF(w - BarW - BarPad, PadY + pos, BarW, thumb);
                    int rr = r > 0 ? 3 : 0;
                    g.SmoothingMode = rr > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
                    using (var b = new SolidBrush(Color.FromArgb(_alpha, Theme.Weak)))
                    {
                        if (rr > 0) using (var p = Glyph.RoundedRect(bar, rr)) g.FillPath(b, p);
                        else g.FillRectangle(b, bar);
                    }
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragBar)
            {
                int track = Math.Max(1, ClientSize.Height - PadY * 2);
                int thumb = Math.Max(30, (int)Math.Round(track * (double)_rows / Math.Max(1, _cb.Items.Count)));
                int span = Math.Max(1, track - thumb);
                int dy = Cursor.Position.Y - _dragY0;
                int want = _dragTop0 + (int)Math.Round(MaxTop * (double)dy / span);
                _top = Math.Max(0, Math.Min(MaxTop, want));
                Invalidate();
                return;
            }
            bool bh = NeedBar && e.X >= ClientSize.Width - (BarW + BarPad + 6);
            if (bh != _barHover) { _barHover = bh; if (bh) ShowBar(); }
            int idx = RowAt(e.Y);
            if (idx >= 0 && idx != _hover) { _hover = idx; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _barHover = false;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (NeedBar && e.X >= ClientSize.Width - (BarW + BarPad + 6))
            {
                _dragBar = true; _dragY0 = Cursor.Position.Y; _dragTop0 = _top; ShowBar();
                return;
            }
            int idx = RowAt(e.Y);
            if (idx >= 0) Commit(idx);
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragBar = false; ShowBar(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!NeedBar) return;
            _top = Math.Max(0, Math.Min(MaxTop, _top + (e.Delta > 0 ? -2 : 2)));
            ShowBar();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.Enter: case Keys.Escape: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Escape: Close(); break;
                case Keys.Enter: if (_hover >= 0) Commit(_hover); break;
                case Keys.Up: _hover = Math.Max(0, _hover - 1); EnsureHover(); break;
                case Keys.Down: _hover = Math.Min(_cb.Items.Count - 1, _hover + 1); EnsureHover(); break;
                default: return;
            }
            e.Handled = true;
        }

        private void EnsureHover()
        {
            if (_hover < _top) _top = _hover;
            if (_hover > _top + _rows - 1) _top = _hover - _rows + 1;
            _top = Math.Max(0, Math.Min(MaxTop, _top));
            ShowBar();
            Invalidate();
        }

        private void Commit(int idx)
        {
            if (_cb != null && idx >= 0 && idx < _cb.Items.Count)
            {
                _cb.SelectedIndex = idx;   // 照常触发 SelectedIndexChanged
                _cb.Focus();
            }
            Close();
        }
    }
}
