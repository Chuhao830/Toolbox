using System;
using System.Collections.Generic;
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
            using (var b = new SolidBrush(Color.FromArgb(_alpha, Theme.Weak)))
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
            BackColor = Theme.CardBg;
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

        /// <summary>让细条显形一小会儿（内容变化 / CI 截图取证用）。</summary>
        public void FlashBar()
        {
            if (Scrollable <= 0) return;
            _alpha = MaxAlpha; _idle = 0;
            Invalidate(new Rectangle(Math.Max(0, Width - BarW - 8), 0, BarW + 8, Height));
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
                using (var b = new SolidBrush(Color.FromArgb(_alpha, Theme.Weak)))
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
            BackColor = Theme.CardBg;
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
            using (var b = new SolidBrush(Color.FromArgb(_alpha, Theme.Weak)))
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

namespace Toolbox
{
    /// <summary>
    /// v1.5.36（用户：所有格子要每个单独分开、跟随主题设置变化）：
    /// 钢丝螺套页不再用 DataGridView，改成自绘「独立方块」表格——
    /// 每格是一块独立圆角小卡（格间 3px 缝隙，表头也是单独一行块），选中行主题青实底白字，
    /// 悬停浅青；右侧自带 6px 细条，滚轮/拖条都会同步（不再依赖网格的 Scroll 事件）。
    /// </summary>
    public class InsertGridBox : Control
    {
        public string[] Headers = new string[0];
        public float[] Weights = new float[0];
        public readonly List<string[]> Rows = new List<string[]>();
        public int HeadH = 34, RowH = 34, Gap = 3, BarW = 6, BarPad = 4;

        private int _top, _sel = -1, _selCol = -1, _hover = -1, _hoverCol = -1, _alpha, _idle;   // v1.5.37：选中精确到单元格；v1.5.51：预选也精确到单元格
        private bool _dragBar;
        private int _dragY0, _dragTop0;
        private readonly Timer _timer;
        private Font _fHead, _fCell, _fCellB;

        public event EventHandler SelChanged;
        public int SelRow { get { return _sel; } }
        public int SelCol { get { return _selCol; } }

        public InsertGridBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            _timer = new Timer { Interval = 60 };
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
        }

        private void EnsureFonts()
        {
            if (_fHead != null) return;
            _fHead = Theme.F(9.6f, FontStyle.Bold);
            _fCell = Theme.F(9.8f);
            _fCellB = Theme.F(10f, FontStyle.Bold);
        }

        public int ViewRows
        {
            get
            {
                int h = Height - 2 - HeadH - Gap - 2;
                return Math.Max(1, (int)((h + Gap) / (RowH + (float)Gap)));
            }
        }
        private int MaxTop { get { return Math.Max(0, Rows.Count - ViewRows); } }

        public void SetRows(IEnumerable<string[]> rows)
        {
            Rows.Clear();
            if (rows != null) Rows.AddRange(rows);
            _sel = -1; _selCol = -1; _hover = -1; _hoverCol = -1; _top = 0;
            Invalidate();
        }
        public void ClearSelection() { _sel = -1; _selCol = -1; Invalidate(); }

        private void Clamp() { if (_top > MaxTop) _top = MaxTop; if (_top < 0) _top = 0; }

        private void ShowBar() { _alpha = 170; _idle = 0; Invalidate(); }
        private void Tick()
        {
            if (_hover >= 0 || _dragBar) { _alpha = 170; _idle = 0; return; }
            if (_alpha >= 170) { if (++_idle < 32) return; _idle = 0; }
            if (_alpha <= 0) return;
            _alpha = Math.Max(0, _alpha - 18);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            if (Headers.Length == 0 || Width < 60) return;
            EnsureFonts();
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int n = Headers.Length;
            float tableW = Width - (BarW + BarPad + 3);
            // 列宽按权重分配（沿用原表格的 FillWeight 比例），右侧不留空列
            float sumW = 0;
            for (int i = 0; i < n; i++) sumW += (Weights != null && i < Weights.Length && Weights[i] > 0) ? Weights[i] : 100f;
            var xs = new float[n];
            var cws = new float[n];
            float acc = Gap;
            for (int i = 0; i < n; i++)
            {
                float wgt = (Weights != null && i < Weights.Length && Weights[i] > 0) ? Weights[i] : 100f;
                cws[i] = (tableW - Gap * (n + 1)) * wgt / sumW;
                xs[i] = acc;
                acc += cws[i] + Gap;
            }
            if (cws[0] < 8) return;
            float r = Theme.RadiusSmall;
            var sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            var sfL = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };

            using (var bHead = new SolidBrush(Theme.ColHeadBg))
            using (var bWhite = new SolidBrush(Theme.CardBg))
            using (var bSel = new SolidBrush(Theme.Teal))
            using (var bHover = new SolidBrush(Theme.TealLight))
            using (var bInk = new SolidBrush(Theme.Ink))
            using (var bHeadTxt = new SolidBrush(Theme.Ink2))
            using (var bSub = new SolidBrush(Theme.Sub))
            using (var bTeal = new SolidBrush(Theme.TealDark))
            using (var bWhiteTxt = new SolidBrush(Color.White))
            using (var pLine = new Pen(Theme.CellLine, 1f))
            using (var pHead = new Pen(Theme.CardLine, 1f))
            {
                // ---- 表头：单独一行块组 ----
                for (int ci = 0; ci < n; ci++)
                {
                    var rect = new RectangleF(xs[ci], 2, cws[ci], HeadH);
                    using (var p = Glyph.RoundedRect(rect, r))
                    {
                        g.FillPath(bHead, p);
                        g.DrawPath(pHead, p);
                    }
                    TextInk.DrawCentered(g, Headers[ci], _fHead, Rectangle.Round(rect), Theme.Ink2);
                }

                // ---- 数据行 ----
                int view = ViewRows;
                float y0 = 2 + HeadH + Gap;
                for (int i = 0; i < view; i++)
                {
                    int ri = _top + i;
                    if (ri >= Rows.Count) break;
                    var row = Rows[ri];
                    float y = y0 + i * (RowH + Gap);
                    bool rowHov = ri == _hover;   // v1.5.51：预选只亮鼠标下那一格，不再整横
                    bool rowSel = ri == _sel;
                    for (int ci = 0; ci < n; ci++)
                    {
                        var rect = new RectangleF(xs[ci], y, cws[ci], RowH);
                        // v1.5.37（用户：横向不要一次全选，要单独可选）：只亮被点中的那一格
                        bool sel = rowSel && ci == _selCol;
                        bool hov = rowHov && ci == _hoverCol;
                        using (var p = Glyph.RoundedRect(rect, r))
                        {
                            g.FillPath(sel ? bSel : hov ? bHover : bWhite, p);
                            if (!sel) g.DrawPath(pLine, p);
                        }
                        string txt = ci < row.Length ? row[ci] : "";
                        if (string.IsNullOrEmpty(txt)) continue;
                        Brush br = sel ? bWhiteTxt : ci == 0 ? bSub : ci == 2 ? bTeal : bInk;
                        Font fnt = ci == 1 ? _fCellB : _fCell;
                        if (ci == 1)
                            TextInk.DrawCentered(g, txt, fnt, Rectangle.Round(rect), sel ? Color.White : Theme.Ink, TextInk.Align.Left, 10, 2);
                        else
                            TextInk.DrawCentered(g, txt, fnt, Rectangle.Round(rect),
                                                 sel ? Color.White : (ci == 0 ? Theme.Sub : ci == 2 ? Theme.TealDark : Theme.Ink),
                                                 TextInk.Align.Center);
                    }
                }
            }

            // ---- 右侧 6px 细条（滚轮/拖条/翻页都会跟着动）----
            if (_alpha > 0 && MaxTop > 0)
            {
                int track = Math.Max(1, Height - 8);
                int thumb = Math.Max(36, (int)Math.Round(track * (double)ViewRows / Math.Max(1, Rows.Count)));
                int span = Math.Max(1, track - thumb);
                int pos = (int)Math.Round(span * (_top / (double)MaxTop));
                pos = Math.Max(0, Math.Min(span, pos));
                var bar = new RectangleF(Width - BarW - BarPad, pos + 4, BarW, thumb);
                int rr = Theme.CornerRadius > 0 ? 3 : 0;
                g.SmoothingMode = rr > 0 ? System.Drawing.Drawing2D.SmoothingMode.AntiAlias
                                         : System.Drawing.Drawing2D.SmoothingMode.None;
                using (var b = new SolidBrush(Color.FromArgb(_alpha, Theme.Weak)))
                {
                    if (rr > 0) using (var p = Glyph.RoundedRect(bar, rr)) g.FillPath(b, p);
                    else g.FillRectangle(b, bar);
                }
            }
            sfC.Dispose(); sfL.Dispose();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int step = e.Delta > 0 ? -3 : 3;
            _top += step;
            Clamp();
            ShowBar();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragBar)
            {
                int track = Math.Max(1, Height - 8);
                int thumb = Math.Max(36, (int)Math.Round(track * (double)ViewRows / Math.Max(1, Rows.Count)));
                int span = Math.Max(1, track - thumb);
                int dy = Cursor.Position.Y - _dragY0;
                int idx = _dragTop0 + (int)Math.Round(MaxTop * (double)dy / span);
                _top = Math.Max(0, Math.Min(MaxTop, idx));
                Invalidate();
                return;
            }
            int row = RowAt(e.Y);
            int col = row >= 0 ? ColAt(e.X) : -1;
            if (row != _hover || col != _hoverCol)
            {
                _hover = row; _hoverCol = col;
                if (row >= 0) ShowBar(); else Invalidate();
            }
        }

        private int ColAt(int x)
        {
            if (Headers.Length == 0 || Width < 60) return -1;
            float tableW = Width - (BarW + BarPad + 3);
            float sumW = 0;
            for (int i = 0; i < Headers.Length; i++)
                sumW += (Weights != null && i < Weights.Length && Weights[i] > 0) ? Weights[i] : 100f;
            float cellW = (tableW - Gap * (Headers.Length + 1)) / sumW;
            float acc = Gap;
            for (int i = 0; i < Headers.Length; i++)
            {
                float wgt = (Weights != null && i < Weights.Length && Weights[i] > 0) ? Weights[i] : 100f;
                float w = cellW * wgt;
                if (x >= acc && x <= acc + w) return i;
                acc += w + Gap;
            }
            return -1;
        }

        private int RowAt(int y)
        {
            float y0 = 2 + HeadH + Gap;
            if (y < y0) return -1;
            int i = (int)((y - y0) / (RowH + (float)Gap));
            int ri = _top + i;
            return ri >= 0 && ri < Rows.Count ? ri : -1;
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; _hoverCol = -1; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.X >= Width - (BarW + BarPad + 3) && MaxTop > 0)
            {
                _dragBar = true; _dragY0 = Cursor.Position.Y; _dragTop0 = _top; ShowBar();
                return;
            }
            int row = RowAt(e.Y);
            int col = ColAt(e.X);
            if (row >= 0 && col >= 0 && (row != _sel || col != _selCol))
            {
                _sel = row; _selCol = col;
                if (SelChanged != null) SelChanged(this, EventArgs.Empty);
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragBar = false; ShowBar(); }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.PageUp: case Keys.PageDown:
                case Keys.Home: case Keys.End: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int step = 0;
            switch (e.KeyCode)
            {
                case Keys.Up: step = -1; break;
                case Keys.Down: step = 1; break;
                case Keys.PageUp: step = -ViewRows; break;
                case Keys.PageDown: step = ViewRows; break;
                case Keys.Home: step = -Rows.Count; break;
                case Keys.End: step = Rows.Count; break;
                default: return;
            }
            e.Handled = true;
            _top += step; Clamp();
            if (Rows.Count > 0 && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down))
            {
                int s = _sel < 0 ? 0 : Math.Max(0, Math.Min(Rows.Count - 1, _sel + step));
                if (s != _sel) { _sel = s; if (_selCol < 0) _selCol = 0; if (SelChanged != null) SelChanged(this, EventArgs.Empty); }
                if (_sel >= 0)
                {
                    if (_sel < _top) _top = _sel;
                    if (_sel > _top + ViewRows - 1) _top = _sel - ViewRows + 1;
                    Clamp();
                }
            }
            ShowBar();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop(); _timer.Dispose();
                if (_fHead != null) _fHead.Dispose();
                if (_fCell != null) _fCell.Dispose();
                if (_fCellB != null) _fCellB.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
