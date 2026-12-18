using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// 悬浮细滚动条（v1.5.9）：贴在页面右缘的独立覆盖层，不参与滚动，
    /// 6px 圆角细条，滚动 / 悬停淡入、静止约 1.6s 淡出，可拖拽；同时隐藏目标容器的系统滚动条。
    /// 用法：var bar = new ScrollThinBar { Target = scrollPanel }; Controls.Add(bar); bar.BringToFront();
    /// 需在容器 Resize 时把 bar 重新贴到右缘（见 SettingsTab.LayoutSettings）。
    /// </summary>
    public class ScrollThinBar : Panel
    {
        [DllImport("user32.dll")]
        private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);
        private const int SB_VERT = 1;

        private const int ThumbW = 6;
        private const int ThumbRadius = 3;
        private const int MinThumbH = 36;
        private const int MaxAlpha = 170;
        private const int IdleTicks = 32;      // 50ms × 32 ≈ 1.6s

        private Control _target;
        private readonly Timer _timer;
        private int _alpha;
        private int _idle;
        private bool _hover;
        private bool _drag;
        private int _dragStartY, _dragStartVal, _lastOffset;

        public ScrollThinBar()
        {
            Width = 16;
            BackColor = Theme.PageBg;
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            _timer = new Timer { Interval = 50 };
            _timer.Tick += (s, e) => Tick();
            _timer.Start();                    // 常驻轻量计时器：跟随目标容器滚动即时重绘
        }

        public Control Target
        {
            get { return _target; }
            set
            {
                _target = value;
                if (_target != null)
                {
                    _target.HandleCreated += (s, e) => HideNativeBar();
                    _target.Resize += (s, e) => { HideNativeBar(); Invalidate(); };
                    _target.MouseWheel += (s, e) => Show();
                    _target.MouseEnter += (s, e) => { _hover = true; };
                    _target.MouseLeave += (s, e) => { };
                }
                Invalidate();
            }
        }

        /// <summary>切换直角 / 圆角后重绘（半径实时读取主题令牌）。</summary>
        public void RefreshRadius() { Invalidate(); }

        private Panel P => _target as Panel;
        private int ContentH => P == null ? 0 : Math.Max(1, P.AutoScrollMinSize.Height);
        private int ViewH => P == null ? 0 : Math.Max(1, P.ClientSize.Height);
        private int Scrollable => Math.Max(0, ContentH - ViewH);
        private int Offset => P == null ? 0 : -P.AutoScrollPosition.Y;
        private int TrackLen => Math.Max(1, ViewH - 8);
        private int ThumbH => ContentH <= 0 ? MinThumbH : Math.Max(MinThumbH, (int)Math.Round(TrackLen * (double)ViewH / ContentH));

        private void HideNativeBar()
        {
            try { if (_target != null && _target.IsHandleCreated) ShowScrollBar(_target.Handle, SB_VERT, false); }
            catch { }
        }

        private void Show()
        {
            _alpha = MaxAlpha;
            _idle = 0;
            Invalidate();
        }

        private void Tick()
        {
            if (P == null) return;
            int off = Offset;
            bool scrolled = off != _lastOffset;
            _lastOffset = off;

            if (scrolled) Show();
            if (_hover && Scrollable > 0) { _alpha = MaxAlpha; _idle = 0; }

            if (_drag) { _alpha = MaxAlpha; _idle = 0; Invalidate(); return; }

            if (_alpha >= MaxAlpha)
            {
                if (++_idle < IdleTicks) { if (scrolled) Invalidate(); return; }
                _idle = 0;
            }
            if (_alpha <= 0) return;
            _alpha = Math.Max(0, _alpha - 18);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            if (_alpha <= 0 || Scrollable <= 0) return;

            int h = ThumbH;
            int span = Math.Max(1, TrackLen - h);
            int pos = (int)Math.Round(span * (Offset / (double)Scrollable));
            pos = Math.Max(0, Math.Min(span, pos));

            var rect = new RectangleF(Width - ThumbW - 4, pos + 4, ThumbW, h);
            int r = Theme.CornerRadius > 0 ? ThumbRadius : 0;
            g.SmoothingMode = r > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
            using (var path = r > 0 ? Glyph.RoundedRect(rect, r) : RectPath(rect))
            using (var b = new SolidBrush(Color.FromArgb(_alpha, 0x60, 0x66, 0x6E)))
                g.FillPath(b, path);
        }

        private static GraphicsPath RectPath(RectangleF r)
        {
            var p = new GraphicsPath();
            p.AddRectangle(r);
            return p;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Show(); }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || P == null || Scrollable <= 0) return;
            _drag = true;
            _dragStartY = Cursor.Position.Y;
            _dragStartVal = Offset;
            Show();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_drag || P == null) return;
            int h = ThumbH;
            int span = Math.Max(1, TrackLen - h);
            int dy = Cursor.Position.Y - _dragStartY;
            int val = _dragStartVal + (int)Math.Round(Scrollable * (double)dy / span);
            val = Math.Max(0, Math.Min(Scrollable, val));
            P.AutoScrollPosition = new Point(0, val);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _drag = false;
            Show();
        }
    }
}

namespace Toolbox
{
    /// <summary>
    /// 自绘平滑列表（v1.5.10）：替代原生 ListBox —— 原生控件强制带 16px 方角滚动条（灰底方块+上下箭头），
    /// 与全站细滚动条/圆角卡片割裂。本控件按像素滚动、行内圆角块抗锯齿自绘，右侧自带淡入淡出细滚动条。
    /// 用法：Items.Clear/Add → 设 SelectedIndex；行绘制通过 RowPaint 回调，由使用方决定内容。
    /// </summary>
    public class SmoothList : Control
    {
        public delegate void RowPaintHandler(int index, Graphics g, Rectangle bounds, bool selected, bool hover);

        public int RowH = 45;
        public RowPaintHandler RowPaint;
        public readonly System.Collections.Generic.List<string> Items = new System.Collections.Generic.List<string>();

        private int _scroll;
        private int _sel = -1;
        private int _hover = -1;
        private int _alpha;
        private int _idle;
        private bool _barHover, _dragging;
        private int _dragStartY, _dragStartScroll;
        private readonly Timer _timer;
        private const int MaxAlpha = 170, IdleTicks = 32, BarW = 6, BarPad = 4;

        public event EventHandler SelectedIndexChanged;

        public SmoothList()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            _timer = new Timer { Interval = 50 };
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
        }

        public int ItemHeight { get { return RowH; } set { RowH = Math.Max(12, value); Invalidate(); } }

        public int Count { get { return Items.Count; } }
        public int ContentH { get { return Math.Max(1, Items.Count * RowH); } }
        public int ViewH { get { return Math.Max(1, ClientSize.Height); } }
        public int Scrollable { get { return Math.Max(0, ContentH - ViewH); } }
        public int ScrollY { get { return _scroll; } }

        public int SelectedIndex
        {
            get { return _sel; }
            set
            {
                int v = value;
                if (v < -1) v = -1;
                if (v >= Items.Count) v = Items.Count - 1;
                if (v == _sel) return;
                _sel = v;
                Invalidate();
                var h = SelectedIndexChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public string SelectedItem { get { return _sel >= 0 && _sel < Items.Count ? Items[_sel] : null; } }

        public int TopIndex
        {
            get { return RowH <= 0 ? 0 : _scroll / RowH; }
            set { ScrollTo(value * RowH); }
        }

        public void BeginUpdate() { }
        public void EndUpdate() { Invalidate(); }

        /// <summary>强制回到首行（ScrollTo(0) 在已为 0 时会提前 return，这里绕过）。</summary>
        public void ScrollTop()
        {
            if (_scroll == 0) return;
            _scroll = 0;
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            int max = Scrollable;
            if (_scroll > max) { _scroll = max; Invalidate(); }
        }

        public void ScrollTo(int y)
        {
            y = Math.Max(0, Math.Min(Scrollable, y));
            if (y == _scroll) return;
            _scroll = y;
            _alpha = MaxAlpha; _idle = 0;
            Invalidate();
        }

        public void EnsureVisible(int index)
        {
            if (index < 0) return;
            // 布局尚未完成（视口高度 < 一行）时不要滚动：否则会按 1px 视口把列表误顶掉一行
            if (!IsHandleCreated || ClientSize.Height < RowH) return;
            int top = index * RowH, bot = top + RowH;
            if (top < _scroll) ScrollTo(top);
            else if (bot > _scroll + ViewH) ScrollTo(bot - ViewH);
        }

        private void Tick()
        {
            if (_alpha <= 0) return;
            if (_barHover || _dragging) { _alpha = MaxAlpha; _idle = 0; return; }
            if (_alpha >= MaxAlpha)
            {
                if (++_idle < IdleTicks) return;
                _idle = 0;
            }
            _alpha = Math.Max(0, _alpha - 18);
            Invalidate(new Rectangle(Math.Max(0, Width - BarW - 8), 0, BarW + 8, Height));
            if (_alpha <= 0) Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollTo(_scroll - Math.Sign(e.Delta) * RowH);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                int span = Math.Max(1, ViewH - 8 - ThumbH);
                int dy = Cursor.Position.Y - _dragStartY;
                ScrollTo(_dragStartScroll + (int)Math.Round(Scrollable * (double)dy / span));
                return;
            }
            int idx = (e.Y + _scroll) / RowH;
            if (idx < 0 || idx >= Items.Count) idx = -1;
            if (idx != _hover) { _hover = idx; Invalidate(); }
            bool bh = Scrollable > 0 && e.X >= Width - BarW - BarPad - 6;
            if (bh != _barHover) { _barHover = bh; if (bh) { _alpha = MaxAlpha; _idle = 0; } Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
            _barHover = false;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Scrollable > 0 && e.X >= Width - BarW - BarPad - 6)
            {
                _dragging = true; _dragStartY = Cursor.Position.Y; _dragStartScroll = _scroll;
                _alpha = MaxAlpha; _idle = 0; Invalidate();
                return;
            }
            int idx = (e.Y + _scroll) / RowH;
            if (idx >= 0 && idx < Items.Count) SelectedIndex = idx;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        private int ThumbH
        {
            get
            {
                int track = Math.Max(1, ViewH - 8);
                return ContentH <= 0 ? 36 : Math.Max(36, (int)Math.Round(track * (double)ViewH / ContentH));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            if (RowH <= 0) return;
            int first = _scroll / RowH;
            int last = Math.Min(Items.Count - 1, (_scroll + ViewH) / RowH);
            var st = g.Save();
            g.TranslateTransform(0, -_scroll);
            for (int i = first; i <= last; i++)
            {
                // v1.5.11：右侧给滚动条留出独立车道，行块不再伸到条下面（原来条压在选中/悬浮块上）
                int lane = Scrollable > 0 ? BarW + BarPad + 4 : 0;
                var bounds = new Rectangle(0, i * RowH, Math.Max(1, Width - lane), RowH);
                if (RowPaint != null) RowPaint(i, g, bounds, i == _sel, i == _hover);
            }
            g.Restore(st);

            if (_alpha > 0 && Scrollable > 0)
            {
                int h = ThumbH;
                int span = Math.Max(1, ViewH - 8 - h);
                int pos = (int)Math.Round(span * (_scroll / (double)Scrollable));
                pos = Math.Max(0, Math.Min(span, pos));
                var rect = new RectangleF(Width - BarW - BarPad, pos + 4, BarW, h);
                int r = Theme.CornerRadius > 0 ? 3 : 0;
                g.SmoothingMode = r > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
                using (var path = r > 0 ? Glyph.RoundedRect(rect, r) : RectPath(rect))
                using (var b = new SolidBrush(Color.FromArgb(_alpha, 0x60, 0x66, 0x6E)))
                    g.FillPath(b, path);
            }
        }

        private static GraphicsPath RectPath(RectangleF r)
        {
            var p = new GraphicsPath();
            p.AddRectangle(r);
            return p;
        }
    }
}

namespace Toolbox
{
    /// <summary>
    /// v1.5.35（用户：软件所有下拉/列表的滑动条统一成细条）：
    /// DataGridView 自带的 17px 方角滚动条带上下箭头，跟全站 6px 淡入淡出细条割裂。
    /// 这里把网格原生滚动条关掉，用这条细条接管（滚轮仍由网格原生处理，本控件跟随重绘）。
    /// </summary>
    public class GridThinBar : Control
    {
        private const int BarW = 6, BarPad = 4, MaxAlpha = 170, IdleTicks = 32;

        private DataGridView _g;
        private int _alpha, _idle;
        private bool _drag, _hover;
        private int _dragY0, _dragFirst0;
        private readonly Timer _timer;

        public GridThinBar()
        {
            Width = BarW + BarPad + 4;
            BackColor = Color.White;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            _timer = new Timer { Interval = 50 };
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
        }

        public DataGridView Target
        {
            get { return _g; }
            set
            {
                _g = value;
                if (_g != null)
                {
                    _g.Scroll += (s, e) => Show();
                    _g.Resize += (s, e) => Invalidate();
                    _g.RowsAdded += (s, e) => Invalidate();
                    _g.RowsRemoved += (s, e) => Invalidate();
                    _g.MouseEnter += (s, e) => { _hover = true; Show(); };
                    _g.MouseLeave += (s, e) => { _hover = false; };
                }
                Invalidate();
            }
        }

        private int Total { get { return _g == null ? 0 : _g.Rows.Count; } }
        private int ViewRows { get { return _g == null ? 0 : Math.Max(1, _g.DisplayedRowCount(false)); } }
        private int First
        {
            get
            {
                if (_g == null || _g.Rows.Count == 0) return 0;
                try { return Math.Max(0, _g.FirstDisplayedScrollingRowIndex); } catch { return 0; }
            }
        }
        private int MaxFirst { get { return Math.Max(0, Total - ViewRows); } }

        private void Show() { _alpha = MaxAlpha; _idle = 0; Invalidate(); }

        private void Tick()
        {
            if (_hover) { _alpha = MaxAlpha; _idle = 0; return; }
            if (_drag) { _alpha = MaxAlpha; return; }
            if (_alpha >= MaxAlpha) { if (++_idle < IdleTicks) return; _idle = 0; }
            if (_alpha <= 0) return;
            _alpha = Math.Max(0, _alpha - 18);
            Invalidate();
        }

        private int ThumbH
        {
            get
            {
                int track = Math.Max(1, Height - 8);
                if (Total <= 0) return 36;
                return Math.Max(36, (int)Math.Round(track * (double)ViewRows / Math.Max(1, Total)));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            if (_alpha <= 0 || MaxFirst <= 0) return;
            int h = ThumbH, track = Math.Max(1, Height - 8);
            int span = Math.Max(1, track - h);
            int pos = (int)Math.Round(span * (First / (double)MaxFirst));
            pos = Math.Max(0, Math.Min(span, pos));
            var rect = new RectangleF(Width - BarW - BarPad, pos + 4, BarW, h);
            int r = Theme.CornerRadius > 0 ? 3 : 0;
            g.SmoothingMode = r > 0 ? System.Drawing.Drawing2D.SmoothingMode.AntiAlias : System.Drawing.Drawing2D.SmoothingMode.None;
            using (var b = new SolidBrush(Color.FromArgb(_alpha, 0x60, 0x66, 0x6E)))
            {
                if (r > 0) using (var p = Glyph.RoundedRect(rect, r)) g.FillPath(b, p);
                else g.FillRectangle(b, rect);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Show(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || MaxFirst <= 0) return;
            _drag = true; _dragY0 = Cursor.Position.Y; _dragFirst0 = First; Show();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_drag || _g == null) return;
            int h = ThumbH, track = Math.Max(1, Height - 8), span = Math.Max(1, track - h);
            int dy = Cursor.Position.Y - _dragY0;
            int idx = _dragFirst0 + (int)Math.Round(MaxFirst * (double)dy / span);
            idx = Math.Max(0, Math.Min(MaxFirst, idx));
            try { _g.FirstDisplayedScrollingRowIndex = idx; } catch { }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _drag = false; Show(); }
    }
}
