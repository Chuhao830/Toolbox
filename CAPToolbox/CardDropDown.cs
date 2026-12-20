using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// v1.5.36（用户：很多下拉框没有卡片化跟随主题，而且有蓝边）：
    /// 原生 ComboBox 的弹出列表是系统窗口，外框带系统蓝/灰 3D 边、没有圆角，自绘项改不动它。
    /// 这里改成自绘卡片弹层：白底、1px 主题青描边、圆角跟随 Theme.CornerRadius、
    /// 当前项主题青实底白字、悬停浅青；点外部 / Esc 关闭，上下键 + 回车可选，选中仍走 SelectedIndexChanged。
    /// </summary>
    public class CardDropDown : Form
    {
        private const int RowH = 30, PadY = 5, PadX = 5, BarW = 6, MaxRows = 11;

        private static CardDropDown _open;

        private readonly ComboBox _cb;
        private readonly int _w, _rows;
        private int _hover = -1, _top, _shownAt;
        private bool _activated;

        public static void Toggle(ComboBox cb, int width)
        {
            if (cb == null || cb.Items.Count == 0) return;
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
            Show();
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

        private void ApplyRegion()
        {
            using (var path = Glyph.RoundedRect(new RectangleF(-1, -1, ClientSize.Width + 2, ClientSize.Height + 2),
                                                Math.Max(0, Theme.RadiusControl - 1)))
                Region = new Region(path);   // 比窗口略大：圆角只会切掉窗口外的部分，永远不会切到描边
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
            base.OnFormClosed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            // 卡片外框：先铺一整块主题色圆角块，再铺内层底色，留出 1px 边。
            // 不用 Pen 描边——Region 圆角 + 抗锯齿会把描边削掉半边，就是用户看到的「R 角断裂/缺边」。
            g.Clear(Theme.CardBg);
            // 边框同样不开抗锯齿：整数像素铺边色、再铺内层底色，圆角用轮廓裁剪。
            // 抗锯齿画 1px 边在非整数缩放下会被摊成两行半透明，看着就是「边发白/缺一边」。
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.None;
            using (var clip = Glyph.RoundedRect(new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), Rr))
            {
                g.SetClip(clip, System.Drawing.Drawing2D.CombineMode.Intersect);
                using (var b = new SolidBrush(Theme.Teal)) g.FillRectangle(b, 0, 0, ClientSize.Width, ClientSize.Height);
                using (var b = new SolidBrush(Theme.CardBg))
                    g.FillRectangle(b, 1, 1, Math.Max(1, ClientSize.Width - 2), Math.Max(1, ClientSize.Height - 2));
                g.ResetClip();
            }

            int sel = _cb.SelectedIndex;
            using (var bSel = new SolidBrush(Theme.Teal))
            using (var bHover = new SolidBrush(Theme.TealLight))
            using (var bInk = new SolidBrush(Theme.Ink))
            using (var bWhiteTxt = new SolidBrush(Color.White))
            {
                for (int i = 0; i < _rows; i++)
                {
                    int idx = _top + i;
                    if (idx >= _cb.Items.Count) break;
                    var rect = new RectangleF(PadX, PadY + i * RowH, ClientSize.Width - PadX * 2 - (NeedBar ? BarW : 0), RowH - 2);
                    bool isSel = idx == sel;
                    bool isHov = idx == _hover;
                    if (isSel || isHov)
                    {
                        using (var p = Glyph.RoundedRect(rect, Theme.RadiusSmall))
                            g.FillPath(isSel ? bSel : bHover, p);
                    }
                    string txt = _cb.GetItemText(_cb.Items[idx]) ?? "";
                    // v1.5.38：条目左内边距与下拉框里显示的值对齐（PadX 5 + 10 = 外壳内 15，与 ComboCap 的 14+1 同一条竖线），展开前后文字不跳；
                    // 垂直方向按墨迹居中，和 ComboCap 用的是同一套算法。
                    var ik = TextInk.Measure(txt, _cb.Font, (int)rect.Height);
                    int ty = (int)(rect.Y + (rect.Height - ik.Height) / 2 - ik.Top);
                    var tr2 = new Rectangle((int)rect.X + 10, ty, Math.Max(6, (int)rect.Width - 14), (int)rect.Height);
                    TextRenderer.DrawText(g, txt, _cb.Font, tr2, isSel ? Color.White : Theme.Ink,
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine |
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }

                // 右侧细条（项多时出现，与全站 6px 细条一致）
                if (NeedBar)
                {
                    int track = ClientSize.Height - PadY * 2;
                    int total = _cb.Items.Count;
                    int thumb = Math.Max(30, (int)Math.Round(track * (double)_rows / total));
                    int span = Math.Max(1, track - thumb);
                    int maxTop = Math.Max(1, total - _rows);
                    int pos = (int)Math.Round(span * (_top / (double)maxTop));
                    var bar = new RectangleF(ClientSize.Width - BarW - 4, PadY + Math.Max(0, Math.Min(span, pos)), BarW, thumb);
                    using (var b = new SolidBrush(Color.FromArgb(150, 0x60, 0x66, 0x6E)))
                    using (var p = Glyph.RoundedRect(bar, 3))
                        g.FillPath(b, p);
                }
            }

        }

        private static int Rr { get { return Math.Max(0, Theme.RadiusControl); } }
        private static int RrI { get { return Math.Max(0, Theme.RadiusControl - 1); } }

        private static void FillRound(Graphics g, RectangleF r, int radius, Color c)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var path = Glyph.RoundedRect(r, radius))
            using (var b = new SolidBrush(c))
                g.FillPath(b, path);
        }

        private bool NeedBar { get { return _cb.Items.Count > _rows; } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = RowAt(e.Y);
            if (idx >= 0 && idx != _hover) { _hover = idx; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = RowAt(e.Y);
            if (idx >= 0) Commit(idx);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!NeedBar) return;
            int maxTop = Math.Max(0, _cb.Items.Count - _rows);
            _top = Math.Max(0, Math.Min(maxTop, _top + (e.Delta > 0 ? -2 : 2)));
            Invalidate();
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
            int maxTop = Math.Max(0, _cb.Items.Count - _rows);
            switch (e.KeyCode)
            {
                case Keys.Escape: Close(); break;
                case Keys.Enter: if (_hover >= 0) Commit(_hover); break;
                case Keys.Up: _hover = Math.Max(0, _hover - 1); EnsureHover(maxTop); break;
                case Keys.Down: _hover = Math.Min(_cb.Items.Count - 1, _hover + 1); EnsureHover(maxTop); break;
                default: return;
            }
            e.Handled = true;
        }

        private void EnsureHover(int maxTop)
        {
            if (_hover < _top) _top = _hover;
            if (_hover > _top + _rows - 1) _top = _hover - _rows + 1;
            _top = Math.Max(0, Math.Min(maxTop, _top));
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
