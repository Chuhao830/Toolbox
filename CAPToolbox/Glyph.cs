using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

namespace Toolbox
{
    public enum GlyphKind
    {
        Bolt, Wrench, Cube, Copy, Warn, Bulb, Search, Folder, Gear,
        External, Pencil, Database, Check, Info, Close, Minus, Plus, Tag, Chart, Grid, Coil, Theme, Calc, Backspace
    }

    /// <summary>统一 24×24 线性图标（GDI+ 矢量绘制，颜色/尺寸参数化，无外部资源）。</summary>
    public static class Glyph
    {
        /// <summary>当前主显示器 DPI 缩放（PerMonitorV2 下用于高清位图，避免高 DPI 拉伸锯齿）。</summary>
        public static float CurrentDpiScale()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                    return g.DpiX / 96f;
            }
            catch { return 1f; }
        }

        /// <summary>
        /// 生成线性图标位图。按 DPI 感知创建物理像素（size*dpiScale），高 DPI 下不被拉伸模糊；
        /// dpiScale&lt;=0 时自动取系统 DPI。
        /// </summary>
        /// <summary>v1.5.78：图标位图是按颜色烤好的，换肤时要知道「这张图当初是什么颜色画的」才能重画。</summary>
        public sealed class IconSpec
        {
            public GlyphKind Kind; public Color Color; public int Size; public float Stroke;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Image, IconSpec> Specs =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Image, IconSpec>();

        public static IconSpec SpecOf(Image img)
        {
            IconSpec sp;
            return img != null && Specs.TryGetValue(img, out sp) ? sp : null;
        }

        public static Bitmap Make(GlyphKind kind, Color color, int size = 24, float stroke = 1.7f, float dpiScale = 0f)
        {
            var produced = MakeCore(kind, color, size, stroke, dpiScale);
            Specs.Add(produced, new IconSpec { Kind = kind, Color = color, Size = size, Stroke = stroke });
            return produced;
        }

        private static Bitmap MakeCore(GlyphKind kind, Color color, int size, float stroke, float dpiScale)
        {
            if (dpiScale <= 0f) dpiScale = CurrentDpiScale();
            int px = Math.Max(1, (int)Math.Round(size * dpiScale));
            var bmp = new Bitmap(px, px);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                float s = dpiScale * size / 24f;
                g.ScaleTransform(s, s);
                using (var pen = new Pen(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                using (var brush = new SolidBrush(color))
                {
                    Draw(kind, g, pen, brush);
                }
            }
            return bmp;
        }

        public static void Draw(GlyphKind kind, Graphics g, Pen pen, Brush brush)
        {
            switch (kind)
            {
                case GlyphKind.Bolt: DrawBolt(g, pen); break;
                case GlyphKind.Wrench: DrawWrench(g, pen); break;
                case GlyphKind.Cube: DrawCube(g, pen); break;
                case GlyphKind.Copy: DrawCopy(g, pen); break;
                case GlyphKind.Warn: DrawWarn(g, pen); break;
                case GlyphKind.Bulb: DrawBulb(g, pen); break;
                case GlyphKind.Search: DrawSearch(g, pen); break;
                case GlyphKind.Folder: DrawFolder(g, pen); break;
                case GlyphKind.Gear: DrawGear(g, pen); break;
                case GlyphKind.External: DrawExternal(g, pen); break;
                case GlyphKind.Pencil: DrawPencil(g, pen); break;
                case GlyphKind.Database: DrawDatabase(g, pen); break;
                case GlyphKind.Check: DrawCheck(g, pen); break;
                case GlyphKind.Info: DrawInfo(g, pen); break;
                case GlyphKind.Close: DrawClose(g, pen); break;
                case GlyphKind.Minus: DrawMinus(g, pen); break;
                case GlyphKind.Plus: DrawPlus(g, pen); break;
                case GlyphKind.Tag: DrawTag(g, pen); break;
                case GlyphKind.Chart: DrawChart(g, pen); break;
                case GlyphKind.Grid: DrawGrid(g, pen); break;
                case GlyphKind.Coil: DrawCoil(g, pen); break;
                case GlyphKind.Theme: DrawTheme(g, pen); break;
                case GlyphKind.Calc: DrawCalc(g, pen, brush); break;
                case GlyphKind.Backspace: DrawBackspace(g, pen); break;
            }
        }

        // 退格（v1.5.87 计算器用）：左尖三角 + 方框 + 中间小叉，24 网格内清晰
        private static void DrawBackspace(Graphics g, Pen p)
        {
            g.DrawLines(p, new[]
            {
                new PointF(9.6f, 6.4f), new PointF(19.8f, 6.4f), new PointF(19.8f, 17.6f),
                new PointF(9.6f, 17.6f), new PointF(4.2f, 12f), new PointF(9.6f, 6.4f)
            });
            g.DrawLine(p, 12.6f, 9.9f, 16.2f, 14.1f);
            g.DrawLine(p, 16.2f, 9.9f, 12.6f, 14.1f);
        }

        // 计算器（v1.5.87）：机身圆角框 + 显示屏 + 3×2 按键点
        private static void DrawCalc(Graphics g, Pen p, Brush b)
        {
            using (var body = RoundedRect(new RectangleF(4.2f, 3.4f, 15.6f, 17.2f), 2.6f))
                g.DrawPath(p, body);
            // 显示屏
            g.DrawLine(p, 7.2f, 7.6f, 16.8f, 7.6f);
            // 按键点（3 列 × 2 行）
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++)
                {
                    float cx = 8.4f + c * 3.6f, cy = 12.4f + r * 4.2f;
                    g.FillEllipse(b, cx - 1.05f, cy - 1.05f, 2.1f, 2.1f);
                }
        }

        // 螺栓（垂直侧视，小尺寸清晰）：平顶六角头 + 螺杆 + 三条螺纹斜纹
        private static void DrawBolt(Graphics g, Pen p)
        {
            // 六角头（侧视，平顶带倒角）
            g.DrawLines(p, new[]
            {
                new PointF(7.2f, 3.2f), new PointF(16.8f, 3.2f), new PointF(18.4f, 5.0f),
                new PointF(18.4f, 9.0f), new PointF(16.8f, 10.8f), new PointF(7.2f, 10.8f),
                new PointF(5.6f, 9.0f), new PointF(5.6f, 5.0f), new PointF(7.2f, 3.2f)
            });
            // 螺杆
            g.DrawLine(p, 10.2f, 10.8f, 10.2f, 21.2f);
            g.DrawLine(p, 13.8f, 10.8f, 13.8f, 21.2f);
            g.DrawLine(p, 10.2f, 21.2f, 13.8f, 21.2f);
            // 螺纹斜纹
            g.DrawLine(p, 10.2f, 14.6f, 13.8f, 13.6f);
            g.DrawLine(p, 10.2f, 17.0f, 13.8f, 16.0f);
            g.DrawLine(p, 10.2f, 19.4f, 13.8f, 18.4f);
        }

        private static void DrawWrench(Graphics g, Pen p)
        {
            // 扳手（斜向开口扳手）
            var st = g.Save();
            g.TranslateTransform(12, 12); g.RotateTransform(-45); g.TranslateTransform(-12, -12);
            g.DrawArc(p, 3.5f, 3.5f, 9, 9, 30, 250);
            g.DrawLine(p, 9.6f, 9.6f, 19.5f, 19.5f);
            g.DrawLine(p, 17.2f, 17.2f, 20.5f, 20.5f);
            g.Restore(st);
        }

        // 钢丝螺套（牙套）：套筒轮廓 + 三条斜螺纹线，小尺寸下清晰可辨
        private static void DrawCoil(Graphics g, Pen p)
        {
            g.DrawRectangle(p, 6.5f, 4.5f, 11f, 15f);
            g.DrawLine(p, 6.5f, 8.6f, 17.5f, 6.3f);
            g.DrawLine(p, 6.5f, 12.6f, 17.5f, 10.3f);
            g.DrawLine(p, 6.5f, 16.6f, 17.5f, 14.3f);
        }

        private static void DrawCube(Graphics g, Pen p)
        {
            g.DrawPolygon(p, new[] { new PointF(12, 3), new PointF(20, 7.5f), new PointF(20, 16.5f), new PointF(12, 21), new PointF(4, 16.5f), new PointF(4, 7.5f) });
            g.DrawLine(p, 12, 12, 20, 7.5f);
            g.DrawLine(p, 12, 12, 12, 21);
            g.DrawLine(p, 12, 12, 4, 7.5f);
        }

        private static void DrawCopy(Graphics g, Pen p)
        {
            g.DrawRectangle(p, 8, 8, 12, 12);
            g.DrawLines(p, new[] { new PointF(16, 8), new PointF(16, 6), new PointF(6, 6), new PointF(6, 16), new PointF(8, 16) });
        }

        private static void DrawWarn(Graphics g, Pen p)
        {
            g.DrawLines(p, new[] { new PointF(12, 3.5f), new PointF(21.5f, 20), new PointF(2.5f, 20), new PointF(12, 3.5f) });
            g.DrawLine(p, 12, 10, 12, 14.5f);
            g.FillEllipse(Brushes.Black, 11.1f, 16.2f, 1.8f, 1.8f);
        }

        private static void DrawBulb(Graphics g, Pen p)
        {
            g.DrawArc(p, 6, 3, 12, 12, 200, 140);
            g.DrawLine(p, 8.5f, 14.5f, 15.5f, 14.5f);
            g.DrawLine(p, 9.5f, 17.5f, 14.5f, 17.5f);
            g.DrawLine(p, 10.5f, 20, 13.5f, 20);
            g.DrawLine(p, 12, 1.5f, 12, 3);
        }

        private static void DrawSearch(Graphics g, Pen p)
        {
            g.DrawEllipse(p, 4.5f, 4.5f, 11, 11);
            g.DrawLine(p, 13, 13, 20, 20);
        }

        private static void DrawFolder(Graphics g, Pen p)
        {
            g.DrawLines(p, new[] { new PointF(3, 7), new PointF(9, 7), new PointF(11, 9), new PointF(21, 9), new PointF(21, 19), new PointF(3, 19), new PointF(3, 7) });
        }

        private static void DrawGear(Graphics g, Pen p)
        {
            g.DrawEllipse(p, 8, 8, 8, 8);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                float x1 = 12 + (float)Math.Cos(a) * 6.2f, y1 = 12 + (float)Math.Sin(a) * 6.2f;
                float x2 = 12 + (float)Math.Cos(a) * 8.6f, y2 = 12 + (float)Math.Sin(a) * 8.6f;
                g.DrawLine(p, x1, y1, x2, y2);
            }
        }

        private static void DrawExternal(Graphics g, Pen p)
        {
            g.DrawLines(p, new[] { new PointF(14, 4), new PointF(20, 4), new PointF(20, 10) });
            g.DrawLine(p, 20, 4, 11, 13);
            g.DrawLines(p, new[] { new PointF(18, 14), new PointF(18, 20), new PointF(4, 20), new PointF(4, 6), new PointF(10, 6) });
        }

        private static void DrawPencil(Graphics g, Pen p)
        {
            g.DrawLines(p, new[] { new PointF(4, 20), new PointF(5.5f, 14.5f), new PointF(16.5f, 3.5f), new PointF(20.5f, 7.5f), new PointF(9.5f, 18.5f), new PointF(4, 20) });
            g.DrawLine(p, 14.5f, 5.5f, 18.5f, 9.5f);
        }

        private static void DrawDatabase(Graphics g, Pen p)
        {
            g.DrawEllipse(p, 4, 4, 16, 5);
            g.DrawLine(p, 4, 6.5f, 4, 18);
            g.DrawLine(p, 20, 6.5f, 20, 18);
            g.DrawArc(p, 4, 15.5f, 16, 5, 0, 180);
            g.DrawArc(p, 4, 10.5f, 16, 5, 0, 180);
        }

        private static void DrawCheck(Graphics g, Pen p)
        {
            g.DrawLines(p, new[] { new PointF(4, 12.5f), new PointF(10, 18), new PointF(20, 6) });
        }

        private static void DrawInfo(Graphics g, Pen p)
        {
            g.DrawEllipse(p, 4, 4, 16, 16);
            g.DrawLine(p, 12, 11, 12, 17);
            g.FillEllipse(Brushes.Black, 11.1f, 7.2f, 1.8f, 1.8f);
        }

        private static void DrawClose(Graphics g, Pen p)
        {
            g.DrawLine(p, 6, 6, 18, 18);
            g.DrawLine(p, 18, 6, 6, 18);
        }

        private static void DrawMinus(Graphics g, Pen p) => g.DrawLine(p, 5, 12, 19, 12);
        private static void DrawPlus(Graphics g, Pen p)
        {
            g.DrawLine(p, 12, 5, 12, 19);
            g.DrawLine(p, 5, 12, 19, 12);
        }

        private static void DrawTag(Graphics g, Pen p)
        {
            g.DrawLines(p, new[] { new PointF(3, 12), new PointF(12, 3), new PointF(21, 3), new PointF(21, 12), new PointF(12, 21), new PointF(3, 12) });
            g.FillEllipse(Brushes.Black, 16.2f, 6.2f, 2.2f, 2.2f);
        }

        private static void DrawChart(Graphics g, Pen p)
        {
            g.DrawLine(p, 4, 20, 20, 20);
            g.DrawLine(p, 4, 20, 4, 4);
            g.DrawLines(p, new[] { new PointF(7, 16), new PointF(11, 11), new PointF(14, 14), new PointF(19, 7) });
        }

        // 密度：圆角方块 + 3×3 点阵（复刻效果图密度行图标）
        private static void DrawGrid(Graphics g, Pen p)
        {
            using (var path = RoundedRect(new Rectangle(3, 3, 18, 18), 3))
                g.DrawPath(p, path);
            using (var b = new SolidBrush(p.Color))
            {
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        float cx = 8f + c * 4f, cy = 8f + r * 4f;
                        g.FillEllipse(b, cx - 1.15f, cy - 1.15f, 2.3f, 2.3f);
                    }
            }
        }

        /// <summary>
        /// 应用/托盘图标：优先加载嵌入的多尺寸 Assets/app.ico（16–256，标题栏/任务栏/托盘均清晰）；
        /// 资源缺失时用 256 高清矢量工具箱兜底。
        /// </summary>
        public static Icon MakeAppIcon(Color bg)
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (var st = asm.GetManifestResourceStream("Toolbox.Assets.app.ico"))
                {
                    if (st != null)
                    {
                        var ms = new MemoryStream();
                        st.CopyTo(ms);
                        ms.Position = 0;
                        return new Icon(ms);
                    }
                }
            }
            catch { }
            return MakeFallbackIcon(bg);
        }

        private static Icon MakeFallbackIcon(Color bg)
        {
            const int S = 256;
            using (var bmp = new Bitmap(S, S))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                // 直角满幅青绿底（与 Assets/app.ico 同源，无 R 角）
                Color dark = Color.FromArgb(
                    Math.Max(0, bg.R - 18), Math.Max(0, bg.G - 22), Math.Max(0, bg.B - 20));
                using (var br = new LinearGradientBrush(new Rectangle(0, 0, S, S), bg, dark, 45f))
                    g.FillRectangle(br, 0, 0, S, S);
                // 白色几何「工」字（上横短、下横长、中竖），小尺寸也清晰
                using (var white = new SolidBrush(Color.White))
                {
                    g.FillRectangle(white, 58, 60, 140, 28);   // 上横
                    g.FillRectangle(white, 116, 60, 24, 138);  // 中竖
                    g.FillRectangle(white, 42, 168, 172, 28);  // 下横
                }
                IntPtr h = bmp.GetHicon();
                return Icon.FromHandle(h);
            }
        }

        /// <summary>左两角为直角的圆角矩形（v1.5.10：配合结果卡与矩阵接缝处要保持一条笔直竖线）。</summary>
        public static GraphicsPath RoundedRectLeftFlat(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float rad = Math.Max(0f, Math.Min(radius, Math.Min(r.Width, r.Height) / 2f));
            if (rad <= 0.01f) { path.AddRectangle(r); return path; }
            float d = rad * 2;
            path.AddLine(r.X, r.Y, r.Right - rad, r.Y);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddLine(r.Right, r.Bottom - rad, r.Right, r.Bottom - rad);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddLine(r.Right - rad, r.Bottom, r.X, r.Bottom);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath RoundedRect(Rectangle r, int radius)
            => RoundedRect(new RectangleF(r.X, r.Y, r.Width, r.Height), radius);

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            if (r.Width <= 0 || r.Height <= 0)
            {
                path.AddRectangle(new RectangleF(r.X, r.Y, Math.Max(0, r.Width), Math.Max(0, r.Height)));
                return path;
            }
            float rad = Math.Max(0f, Math.Min(radius, Math.Min(r.Width, r.Height) / 2f));
            if (rad <= 0.01f)
            {
                path.AddRectangle(r);
                return path;
            }
            float d = rad * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>v1.5.62：主题（明暗）图标——圆 + 垂直直径线，与「主题」行左侧图标一致。</summary>
        private static void DrawTheme(Graphics g, Pen pen)
        {
            g.DrawEllipse(pen, 4.2f, 4.2f, 15.6f, 15.6f);
            g.DrawLine(pen, 12f, 4.6f, 12f, 19.4f);
        }
    }
}
