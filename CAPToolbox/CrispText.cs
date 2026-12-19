using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>
    /// v1.5.56：整站文字清晰化。
    /// GDI+ 的 Graphics.DrawString 只做灰度抗锯齿、且落在小数坐标上会糊成灰边；
    /// 这里把所有自绘文字先按「逻辑坐标」排队，绘制结束后退回屏幕坐标，
    /// 统一用 GDI（TextRenderer/ClearType）在整数像素矩形里重画一遍。
    /// 只改渲染通道：字号、颜色、位置、对齐一律沿用调用方传入的值。
    /// </summary>
    internal sealed class TextLayer
    {
        private struct Item
        {
            public string S;
            public string Family;
            public float Px;
            public GraphicsUnit Unit;
            public FontStyle Style;
            public Color Color;
            public RectangleF Rect;   // 逻辑坐标
            public StringAlignment Align;
            public bool BoldHint;
        }

        private readonly Graphics _g;
        private readonly float _sx, _sy, _ox, _oy;
        private readonly List<Item> _items = new List<Item>();
        private static readonly Dictionary<string, Font> Cache = new Dictionary<string, Font>();

        public TextLayer(Graphics g, float sx, float sy, float ox, float oy)
        {
            _g = g; _sx = sx; _sy = sy; _ox = ox; _oy = oy;
        }

        public void Add(string s, Font f, Color c, RectangleF rect, StringAlignment align = StringAlignment.Center)
        {
            if (string.IsNullOrEmpty(s) || f == null) return;
            _items.Add(new Item
            {
                S = s,
                Family = f.FontFamily.Name,
                Px = f.Size,
                Unit = f.Unit,
                Style = f.Style,
                Color = c,
                Rect = rect,
                Align = align
            });
        }

        /// <summary>以「左上角点」摆放（对应原 g.DrawString(s, f, b, x, y)）。</summary>
        public void AddAt(string s, Font f, Color c, float x, float y)
        {
            if (string.IsNullOrEmpty(s) || f == null) return;
            var sz = TextRenderer.MeasureText(s, f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            Add(s, f, c, new RectangleF(x, y, Math.Max(1, sz.Width), Math.Max(1, sz.Height)), StringAlignment.Near);
        }

        private static Font GetFont(string family, float px, FontStyle style)
        {
            if (px < 1) px = 1;
            float rp = (float)Math.Round(px);
            if (rp < 1) rp = 1;
            string key = family + "|" + rp.ToString("0.##") + "|" + (int)style;
            Font f;
            if (Cache.TryGetValue(key, out f)) return f;
            try { f = new Font(family, rp, style, GraphicsUnit.Pixel); }
            catch { f = new Font("Segoe UI", rp, style, GraphicsUnit.Pixel); }
            Cache[key] = f;
            return f;
        }

        /// <summary>退回屏幕坐标，用 GDI ClearType 逐条重画。调用方需保证此后不再有变换绘制。</summary>
        public void Flush()
        {
            if (_items.Count == 0) return;
            var state = _g.Save();
            _g.ResetTransform();
            _g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            try
            {
                foreach (var it in _items)
                {
                    // Pixel 单位即逻辑像素；Point 单位按 1pt = DpiY/72 像素换算（保持原字号观感）
                    float px = (it.Unit == GraphicsUnit.Point ? it.Px * _g.DpiY / 72f : it.Px) * _sy;
                    var f = GetFont(it.Family, px, it.Style);
                    var r = new Rectangle(
                        (int)Math.Round(_ox + it.Rect.X * _sx),
                        (int)Math.Round(_oy + it.Rect.Y * _sy),
                        (int)Math.Round(it.Rect.Width * _sx),
                        (int)Math.Round(it.Rect.Height * _sy));
                    if (r.Width < 1) r.Width = 1;
                    if (r.Height < 1) r.Height = 1;

                    bool multi = it.S.Contains("\n");
                    var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                                TextFormatFlags.VerticalCenter;
                    if (multi) flags |= TextFormatFlags.HorizontalCenter;
                    else
                    {
                        flags |= TextFormatFlags.SingleLine;
                        if (it.Align == StringAlignment.Center) flags |= TextFormatFlags.HorizontalCenter;
                        else if (it.Align == StringAlignment.Far) flags |= TextFormatFlags.Right;
                        else flags |= TextFormatFlags.Left;
                    }
                    // v1.5.57（用户：字没居中 也超边界）：原实现只把右边加宽 8px，
                    // 居中文字被整体右推 4px、右对齐文字右移 8px，窄格还会顶出边框。
                    // 改为按实测字宽「朝对齐的反方向」补足，矩形始终以原中心为准，不裁也不偏。
                    if (!multi)
                    {
                        var sz = TextRenderer.MeasureText(it.S, f, Size.Empty,
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                        int need = sz.Width + 2;
                        if (need > r.Width)
                        {
                            int grow = need - r.Width;
                            if (it.Align == StringAlignment.Center) { r.X -= grow / 2; r.Width = need; }
                            else if (it.Align == StringAlignment.Far) { r.X -= grow; r.Width = need; }
                            else { r.Width = need; }
                        }
                    }

                    TextRenderer.DrawText(_g, it.S, f, r, it.Color, flags);
                }
            }
            finally { _g.Restore(state); _items.Clear(); }
        }
    }

    /// <summary>
    /// v1.5.57：旋转文字清晰化。GDI（TextRenderer）不支持旋转，所以先把字用 ClearType 画到一张不透明小位图，
    /// 再按角度贴回——90° 整数倍用最近邻旋转（像素级无损），其它角度用双三次插值（柔边但远好于灰度抗锯齿）。
    /// </summary>
    internal static class TextBmp
    {
        public static void Draw(Graphics g, string s, Font f, Color fg, Color bg, float cx, float cy, float deg)
        {
            if (string.IsNullOrEmpty(s) || f == null) return;
            var m = g.Transform;
            float sx = (float)Math.Sqrt(Math.Abs(m.Elements[0] * m.Elements[3] - m.Elements[1] * m.Elements[2]));
            if (sx <= 0.01f) sx = 1f;
            float px = (f.Unit == GraphicsUnit.Point ? f.Size * g.DpiY / 72f : f.Size) * sx;
            if (px < 6f) px = 6f;

            using (var ff = new Font(f.FontFamily, (float)Math.Round(px), f.Style, GraphicsUnit.Pixel))
            {
                var sz = TextRenderer.MeasureText(s, ff, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                int w = Math.Max(1, sz.Width);
                int h = Math.Max(1, sz.Height + 2);
                using (var bmp = new Bitmap(w, h))
                {
                    using (var gg = Graphics.FromImage(bmp))
                    {
                        gg.Clear(bg);
                        gg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                        TextRenderer.DrawText(gg, s, ff, new Rectangle(0, 1, w, h - 2), fg,
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                            TextFormatFlags.SingleLine | TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                    }
                    // 位图按屏幕像素制作，回到当前（可能已缩放/平移的）设计坐标系
                    float dw = w / sx, dh = h / sx;
                    var st = g.Save();
                    g.TranslateTransform(cx, cy);
                    if (deg != 0f) g.RotateTransform(deg);
                    float a = Math.Abs(deg) % 180f;
                    g.InterpolationMode = (a < 0.5f || Math.Abs(a - 90f) < 0.5f || Math.Abs(a - 180f) < 0.5f)
                        ? System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor
                        : System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(bmp, new RectangleF(-dw / 2f, -dh / 2f, dw, dh));
                    g.Restore(st);
                }
            }
        }
    }

    internal static class BrushExt
    {        public static Color Col(this Brush b)
        {
            var sb = b as SolidBrush;
            return sb != null ? sb.Color : Color.Black;
        }
    }
}
