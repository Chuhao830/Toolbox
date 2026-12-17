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
