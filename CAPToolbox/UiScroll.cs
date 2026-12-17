using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// 悬浮细滚动条容器（v1.5.9）：隐藏系统 17px 滚动条，改为右缘 6px 圆角悬浮细条，
    /// 滚动或悬停时淡入、静止约 900ms 后淡出；支持拖拽滑块，滚轮沿用 Panel 原生行为。
    /// 用法：new ThinScroll { Dock = DockStyle.Fill, AutoScroll = true, BackColor = ... }
    /// </summary>
    public class ThinScroll : Panel
    {
        [DllImport("user32.dll")]
        private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);
        private const int SB_VERT = 1;

        private const int TrackW = 10;        // 覆盖层宽（滑块 6 + 左右各 2 留白）
        private const int ThumbW = 6;
        private const int ThumbRadius = 3;    // 与 RadiusSmall 同档
        private const int MinThumbH = 36;
        private const int MaxAlpha = 170;

        private readonly Panel _thumb;
        private readonly Timer _timer;
        private int _alpha;
        private bool _drag;
        private int _dragStartY, _dragStartVal;

        public ThinScroll()
        {
            AutoScroll = true;
            _timer = new Timer { Interval = 40 };
            _timer.Tick += (s, e) => FadeStep();
            _thumb = new Panel { Width = TrackW, BackColor = BackColor, Visible = false };
            DiagLog.Write("[ThinScroll] ctor ok");
            _thumb.Paint += (s, e) => PaintThumb(e);
            _thumb.MouseDown += ThumbDown;
            _thumb.MouseMove += ThumbMove;
            _thumb.MouseUp += ThumbUp;
            _thumb.MouseEnter += (s, e) => ShowBar();
            Controls.Add(_thumb);
        }

        /// <summary>切换直角 / 圆角后同步滑块半径（0=直角）。</summary>
        public void RefreshRadius()
        {
            _thumb.Invalidate();
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            HideNativeBar();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            HideNativeBar();
            SyncThumb();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            SyncThumb();
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            HideNativeBar();
            SyncThumb();
            ShowBar();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            SyncThumb();
            ShowBar();
        }

        private void HideNativeBar()
        {
            try { if (IsHandleCreated) ShowScrollBar(Handle, SB_VERT, false); } catch { }
        }

        private int ContentH => Math.Max(1, AutoScrollMinSize.Height);
        private int ViewH => Math.Max(1, ClientSize.Height);
        private int Scrollable => Math.Max(0, ContentH - ViewH);
        private int TrackLen => Math.Max(1, ViewH - 8);
        private int ThumbH => Math.Max(MinThumbH, (int)Math.Round(TrackLen * (double)ViewH / ContentH));

        /// <summary>把覆盖层钉在可视右缘（子控件坐标随滚动位移，需反向补偿）。</summary>
        private int _syncLogCount;
        private void SyncThumb()
        {
            if (_thumb == null || _timer == null) return;
            bool need = Scrollable > 0;
            if (!need)
            {
                _thumb.Visible = false;
                _timer.Stop();
                _alpha = 0;
                return;
            }
            _thumb.Left = Math.Max(0, ClientSize.Width - TrackW);
            _thumb.Top = -AutoScrollPosition.Y;      // 抵消滚动位移 → 视觉固定在右侧
            _thumb.Height = ViewH;
            _thumb.Invalidate();
            if (_syncLogCount++ < 12)
                DiagLog.Write("[ThinScroll] sync L=" + _thumb.Left + " T=" + _thumb.Top + " H=" + _thumb.Height + " alpha=" + _alpha + " vis=" + _thumb.Visible);
        }

        private void ShowBar()
        {
            DiagLog.Write("[ThinScroll] ShowBar scrollable=" + Scrollable + " visible=" + _thumb.Visible);
            if (Scrollable <= 0) return;
            if (!_thumb.Visible) { SyncThumb(); _thumb.Visible = true; _thumb.BringToFront(); }
            _alpha = MaxAlpha;
            _idleTicks = 0;          // 每次滚动/悬停重新计时，避免上一轮残留导致立刻淡出
            _thumb.Invalidate();
            _timer.Stop();
            _timer.Start();
        }

        // 淡出：每 tick 递减，滚轮/拖拽期间由 ShowBar 重置 alpha
        private int _idleTicks;
        private void FadeStep()
        {
            if (_thumb == null) return;
            if (_alpha >= MaxAlpha)
            {
                if (++_idleTicks < 40) return;       // 约 1.6s 静止后才开始淡出
                _idleTicks = 0;
            }
            if (_drag) return;
            _alpha = Math.Max(0, _alpha - 18);
            _thumb.Invalidate();
            if (_alpha <= 0)
            {
                _timer.Stop();
                _thumb.Visible = false;
            }
        }

        private int _paintLogCount;
        private void PaintThumb(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (_alpha <= 0 || Scrollable <= 0) return;

            int h = ThumbH;
            int span = Math.Max(1, TrackLen - h);
            int pos = (int)Math.Round(span * (-AutoScrollPosition.Y / (double)Scrollable));
            pos = Math.Max(0, Math.Min(span, pos));

            if (_paintLogCount++ < 6)
                DiagLog.Write("[ThinScroll] paint alpha=" + _alpha + " pos=" + pos + " h=" + h + " W=" + Width);
            var rect = new RectangleF(2, pos + 4, ThumbW, h);
            int r = Theme.CornerRadius > 0 ? ThumbRadius : 0;

            g.SmoothingMode = Theme.CornerRadius > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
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

        private void ThumbDown(object s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            _drag = true;
            _dragStartY = Cursor.Position.Y;
            _dragStartVal = -AutoScrollPosition.Y;
            ShowBar();
        }

        private void ThumbMove(object s, MouseEventArgs e)
        {
            if (!_drag || e.Button != MouseButtons.Left) return;
            int h = ThumbH;
            int span = Math.Max(1, TrackLen - h);
            int dy = Cursor.Position.Y - _dragStartY;
            int val = _dragStartVal + (int)Math.Round(Scrollable * (double)dy / span);
            val = Math.Max(0, Math.Min(Scrollable, val));
            AutoScrollPosition = new Point(0, val);
            SyncThumb();
            ShowBar();
        }

        private void ThumbUp(object s, MouseEventArgs e)
        {
            _drag = false;
            ShowBar();
        }
    }
}
