using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>螺纹牙型工程示意图（GDI+ 自绘），复刻原版 CAP 螺纹工具标注风格。</summary>
    public class ThreadProfileBox : Control
    {
        public ThreadSpec Spec;
        public ThreadProfileBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);
            if (Spec == null) { DrawHint(g, "选择规格后显示牙型图"); return; }

            int w = Width, h = Height;
            float left = 96, right = 168, top = 46, bottom = 52;
            float cx = left + (w - left - right) * 0.52f;
            float mid = top + (h - top - bottom) * 0.52f;

            double p = Spec.Pitch ?? (Spec.Tpi.HasValue ? 25.4 / Spec.Tpi.Value : 1.0);
            double angle = Spec.Profile == 1 ? 55 : Spec.Profile == 2 ? 30 : Spec.Profile == 3 ? 29 : 60;
            double half = angle / 2.0;

            int n = 5;
            float availW = w - left - right - 40;
            float pitchPx = Math.Min(64f, availW / n);
            float toothH = (float)(pitchPx / (2.0 * Math.Tan(half * Math.PI / 180.0)));
            float maxH = (h - top - bottom) * 0.42f;
            if (toothH > maxH) { toothH = maxH; pitchPx = (float)(2 * toothH * Math.Tan(half * Math.PI / 180.0)); }

            float x0 = cx - n * pitchPx / 2f;
            float H = toothH * 2f;
            float h4 = H / 8f;

            using (var pen = new Pen(Theme.Ink, 1.7f))
            using (var penThin = new Pen(Theme.Sub, 1.0f))
            using (var penDim = new Pen(Theme.TealDark, 1.0f))
            using (var brush = new SolidBrush(Theme.TealDark))
            using (var brushSub = new SolidBrush(Theme.Sub))
            using (var f = Theme.F(9f))
            using (var fb = Theme.F(9.5f, FontStyle.Bold))
            using (var fSmall = Theme.F(8f))
            {
                using (var dash = new Pen(Color.FromArgb(150, 160, 165), 1f) { DashStyle = DashStyle.DashDot })
                    g.DrawLine(dash, left - 30, mid, w - right + 30, mid);

                float yD = mid - toothH, yD1 = mid - toothH + h4;
                DrawRefLine(g, left - 20, w - right + 20, yD);
                DrawRefLine(g, left - 20, w - right + 20, yD1);
                DrawRefLine(g, left - 20, w - right + 20, mid + toothH - h4);
                DrawRefLine(g, left - 20, w - right + 20, mid + toothH);

                var upper = new System.Collections.Generic.List<PointF>();
                var lower = new System.Collections.Generic.List<PointF>();
                for (int i = 0; i <= n; i++)
                {
                    float x = x0 + i * pitchPx;
                    upper.Add(new PointF(x, yD));
                    if (i < n)
                    {
                        upper.Add(new PointF(x + pitchPx / 2f, yD1));
                        upper.Add(new PointF(x + pitchPx, yD));
                    }
                    lower.Add(new PointF(x, mid + toothH));
                    if (i < n)
                    {
                        lower.Add(new PointF(x + pitchPx / 2f, mid + toothH - h4));
                        lower.Add(new PointF(x + pitchPx, mid + toothH));
                    }
                }
                g.DrawLines(pen, upper.ToArray());
                g.DrawLines(pen, lower.ToArray());

                using (var dash2 = new Pen(Theme.Teal, 1.1f) { DashStyle = DashStyle.Dash })
                    g.DrawLine(dash2, x0 - 14, mid, x0 + n * pitchPx + 14, mid);

                float py = top - 14;
                DrawHdim(g, penDim, brush, fb, x0, x0 + pitchPx, py, "P");

                float ax = x0 + pitchPx / 2f;
                g.DrawArc(penDim, ax - 15, yD1 - 2, 30, 30, 200, 140);
                g.DrawString(angle.ToString("0") + "°", fb, brush, ax + 12, yD1 - 16);

                float lx = left - 58;
                DrawVdim(g, penDim, brush, fb, lx, yD, mid + toothH, "H");
                DrawVdim(g, penDim, brush, f, lx + 26, yD, yD1, "H1");
                DrawVdim(g, penDim, brushSub, fSmall, lx + 46, yD1, mid, "H2");
                g.DrawLine(penThin, lx + 62, yD, lx + 62, yD + H / 16f);
                g.DrawString("H8", fSmall, brushSub, lx + 66, yD - 2);
                g.DrawLine(penThin, lx + 62, yD1 - h4, lx + 62, yD1);
                g.DrawString("H4", fSmall, brushSub, lx + 66, yD1 - h4 - 2);

                float rx = w - right + 18;
                DrawDlabel(g, penDim, brush, f, rx, yD, "d = D  大径");
                DrawDlabel(g, penDim, brush, f, rx, mid, "d2 = D2  中径");
                DrawDlabel(g, penDim, brush, f, rx, yD1, "d1 = D1  小径");

                string formula;
                if (Spec.Profile == 1)
                    formula = "55° 惠氏/管螺纹：H = 0.96049P；d2 = d − 0.64033P；d1 = d − 1.01604P";
                else if (Spec.Profile == 2)
                    formula = "30° 梯形 Tr：H = 0.5P；d2 = d − 0.5P；d3 = d − P − 2ac（ac 为间隙）";
                else if (Spec.Profile == 3)
                    formula = "29° ACME 爱克姆：H = 0.5P；d2 = d − 0.5P；d1 ≈ d − P（ASME B1.8）";
                else if (Spec.Profile == 4)
                    formula = "特殊/专用牙型（圆弧或非标），尺寸以对应标准表为准";
                else
                    formula = "60° 普通螺纹：H = 0.86603P；H1 = 0.54127P；d2 = D2 = d − 0.64952P；d1 = D1 = d − 1.08253P";
                using (var f2 = Theme.F(8.6f))
                using (var b2 = new SolidBrush(Theme.Sub))
                    g.DrawString(formula, f2, b2, 14, h - 24);
            }
        }

        private void DrawRefLine(Graphics g, float x1, float x2, float y)
        {
            using (var pen = new Pen(Color.FromArgb(190, 198, 202), 1f) { DashStyle = DashStyle.Dash })
                g.DrawLine(pen, x1, y, x2, y);
        }

        private void DrawHdim(Graphics g, Pen pen, Brush b, Font f, float x1, float x2, float y, string text)
        {
            g.DrawLine(pen, x1, y, x2, y);
            g.DrawLine(pen, x1, y - 4, x1, y + 4);
            g.DrawLine(pen, x2, y - 4, x2, y + 4);
            var sz = g.MeasureString(text, f);
            g.DrawString(text, f, b, (x1 + x2) / 2 - sz.Width / 2, y - sz.Height - 1);
        }

        private void DrawVdim(Graphics g, Pen pen, Brush b, Font f, float x, float y1, float y2, string text)
        {
            g.DrawLine(pen, x, y1, x, y2);
            g.DrawLine(pen, x - 4, y1, x + 4, y1);
            g.DrawLine(pen, x - 4, y2, x + 4, y2);
            g.DrawString(text, f, b, x - 22, (y1 + y2) / 2 - 7);
        }

        private void DrawDlabel(Graphics g, Pen pen, Brush b, Font f, float x, float y, string text)
        {
            g.DrawLine(pen, x - 12, y, x, y);
            g.DrawString(text, f, b, x + 4, y - 8);
        }

        private void DrawHint(Graphics g, string t)
        {
            using (var f = Theme.F(10f))
            using (var b = new SolidBrush(Theme.Sub))
                g.DrawString(t, f, b, 16, 16);
        }
    }

    /// <summary>质量计算形状等轴测线框示意图（定稿效果图 05 风格，支持 6 种形状）。</summary>
    public class MassShapeBox : Control
    {
        public int Shape; // 0 长方体 1 圆柱 2 圆柱管 3 球 4 圆锥 5 圆环
        public MassShapeBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);

            // 统一映射到 640×470 设计坐标系并居中缩放
            float scale = Math.Min(Width / 640f, Height / 470f);
            float ox = (Width - 640 * scale) / 2f;
            float oy = (Height - 470 * scale) / 2f;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(scale, scale);

            using (var pen = new Pen(Color.FromArgb(0x22, 0x28, 0x2E), 2.2f))
            using (var penDim = new Pen(Color.FromArgb(0x3A, 0x44, 0x4B), 1.3f))
            using (var penHide = new Pen(Color.FromArgb(0x9A, 0xA4, 0xAB), 1.5f) { DashStyle = DashStyle.Dash })
            using (var brush = new SolidBrush(Color.FromArgb(0x3A, 0x44, 0x4B)))
            using (var fDim = new Font("Segoe UI", 22f, FontStyle.Italic))
            using (var fLab = new Font("Segoe UI", 15f, FontStyle.Regular))
            {
                switch (Shape)
                {
                    case 0: DrawBox(g, pen, penDim, penHide, brush, fDim); break;
                    case 1: DrawCylinder(g, pen, penDim, penHide, brush, fDim, false); break;
                    case 2: DrawCylinder(g, pen, penDim, penHide, brush, fDim, true); break;
                    case 3: DrawSphere(g, pen, penDim, penHide, brush, fDim); break;
                    case 4: DrawCone(g, pen, penDim, penHide, brush, fDim); break;
                    case 5: DrawTorus(g, pen, penDim, penHide, brush, fDim); break;
                }
            }
        }

        // 带箭头的尺寸线（设计坐标）
        private void DimLine(Graphics g, Pen p, Brush b, Font f, PointF a, PointF c, string label, float angle = 0, PointF? labelPos = null)
        {
            g.DrawLine(p, a, c);
            // 箭头
            float ang = (float)Math.Atan2(c.Y - a.Y, c.X - a.X);
            DrawArrow(g, p, c, ang);
            DrawArrow(g, p, a, ang + (float)Math.PI);
            var lp = labelPos ?? new PointF((a.X + c.X) / 2, (a.Y + c.Y) / 2 - 8);
            var st = g.Save();
            g.TranslateTransform(lp.X, lp.Y);
            if (angle != 0) g.RotateTransform(angle);
            var sz = g.MeasureString(label, f);
            g.DrawString(label, f, b, -sz.Width / 2, -sz.Height / 2);
            g.Restore(st);
        }
        private void DrawArrow(Graphics g, Pen p, PointF tip, float ang)
        {
            float len = 9, spread = 0.42f;
            var p1 = new PointF(tip.X - len * (float)Math.Cos(ang - spread), tip.Y - len * (float)Math.Sin(ang - spread));
            var p2 = new PointF(tip.X - len * (float)Math.Cos(ang + spread), tip.Y - len * (float)Math.Sin(ang + spread));
            g.DrawLine(p, tip, p1);
            g.DrawLine(p, tip, p2);
        }

        // 长方体（精确复刻定稿效果图顶点）
        private void DrawBox(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            var A = new PointF(150, 255); var B = new PointF(361, 377); var C = new PointF(487, 304); var D = new PointF(276, 182);
            var At = new PointF(150, 168); var Bt = new PointF(361, 290); var Ct = new PointF(487, 217); var Dt = new PointF(276, 95);

            // 隐藏棱（虚线）
            g.DrawLine(ph, A, D); g.DrawLine(ph, D, C); g.DrawLine(ph, D, Dt);
            // 可见三面
            g.DrawPolygon(pen, new[] { A, B, Bt, At });
            g.DrawPolygon(pen, new[] { B, C, Ct, Bt });
            g.DrawPolygon(pen, new[] { At, Bt, Ct, Dt });

            // L（沿 A-B，外侧左下）
            g.DrawLine(pd, A, new PointF(137, 278));
            g.DrawLine(pd, B, new PointF(348, 400));
            DimLine(g, pd, b, f, new PointF(137, 278), new PointF(348, 400), "L", 30, new PointF(232, 353));
            // W（沿 B-C，外侧右下）
            g.DrawLine(pd, B, new PointF(373, 398));
            g.DrawLine(pd, C, new PointF(499, 325));
            DimLine(g, pd, b, f, new PointF(373, 398), new PointF(499, 325), "W", -30, new PointF(445, 375));
            // H（沿 C-Ct，右侧）
            g.DrawLine(pd, C, new PointF(528, 304));
            g.DrawLine(pd, Ct, new PointF(528, 217));
            DimLine(g, pd, b, f, new PointF(528, 304), new PointF(528, 217), "H", 0, new PointF(552, 262));
        }

        // 圆柱 / 圆柱管（轴线水平）
        private void DrawCylinder(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f, bool tube)
        {
            float cx = 320, cy = 235, len = 300, r = 92;
            float xL = cx - len / 2, xR = cx + len / 2;
            // 上下母线
            g.DrawLine(pen, xL, cy - r, xR, cy - r);
            g.DrawLine(pen, xL, cy + r, xR, cy + r);
            // 左端面（远，虚线半弧）+ 右端面（近，实线椭圆）
            g.DrawEllipse(pen, xL - 26, cy - r, 52, 2 * r);
            g.DrawEllipse(pen, xR - 26, cy - r, 52, 2 * r);
            using (var dash = new Pen(Color.FromArgb(0x9A, 0xA4, 0xAB), 1.5f) { DashStyle = DashStyle.Dash })
                g.DrawArc(dash, xL - 26, cy - r, 52, 2 * r, 90, 180);
            // 中心线
            using (var cl = new Pen(Color.FromArgb(0xB9, 0xC2, 0xC7), 1.1f) { DashStyle = DashStyle.DashDot })
                g.DrawLine(cl, xL - 44, cy, xR + 44, cy);

            if (tube)
            {
                float ri = r * 0.52f;
                g.DrawEllipse(pen, xR - 26, cy - ri, 52, 2 * ri);
                using (var dash = new Pen(Color.FromArgb(0x9A, 0xA4, 0xAB), 1.3f) { DashStyle = DashStyle.Dash })
                    g.DrawEllipse(dash, xL - 26, cy - ri, 52, 2 * ri);
                DimLine(g, pd, b, f, new PointF(xR + 30, cy - ri), new PointF(xR + 96, cy - ri), "d", 0, new PointF(xR + 70, cy - ri - 14));
                DimLine(g, pd, b, f, new PointF(xR + 30, cy - r), new PointF(xR + 96, cy - r), "D", 0, new PointF(xR + 70, cy - r - 14));
            }
            else
            {
                DimLine(g, pd, b, f, new PointF(xR + 30, cy - r), new PointF(xR + 30, cy + r), "D", 0, new PointF(xR + 58, cy));
            }
            // L 长度
            g.DrawLine(pd, xL, cy + r, xL, cy + r + 34);
            g.DrawLine(pd, xR, cy + r, xR, cy + r + 34);
            DimLine(g, pd, b, f, new PointF(xL, cy + r + 34), new PointF(xR, cy + r + 34), "L", 0, new PointF(cx, cy + r + 58));
        }

        // 球
        private void DrawSphere(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            float cx = 320, cy = 235, r = 120;
            g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r);
            // 赤道椭圆（虚线）+ 竖直中心线
            using (var dash = new Pen(Color.FromArgb(0x9A, 0xA4, 0xAB), 1.4f) { DashStyle = DashStyle.Dash })
                g.DrawEllipse(dash, cx - r, cy - r * 0.32f, 2 * r, r * 0.64f);
            using (var cl = new Pen(Color.FromArgb(0xB9, 0xC2, 0xC7), 1.1f) { DashStyle = DashStyle.DashDot })
                g.DrawLine(cl, cx, cy - r - 24, cx, cy + r + 24);
            DimLine(g, pd, b, f, new PointF(cx - r, cy + r + 30), new PointF(cx + r, cy + r + 30), "D", 0, new PointF(cx, cy + r + 54));
        }

        // 圆锥（轴线竖直）
        private void DrawCone(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            float cx = 320, baseY = 330, apexY = 110, r = 120;
            // 底椭圆
            g.DrawEllipse(pen, cx - r, baseY - 34, 2 * r, 68);
            // 两母线
            g.DrawLine(pen, cx, apexY, cx - r, baseY);
            g.DrawLine(pen, cx, apexY, cx + r, baseY);
            // 底后半弧虚线
            using (var dash = new Pen(Color.FromArgb(0x9A, 0xA4, 0xAB), 1.4f) { DashStyle = DashStyle.Dash })
                g.DrawArc(dash, cx - r, baseY - 34, 2 * r, 68, 180, 180);
            // 中心线
            using (var cl = new Pen(Color.FromArgb(0xB9, 0xC2, 0xC7), 1.1f) { DashStyle = DashStyle.DashDot })
                g.DrawLine(cl, cx, apexY - 20, cx, baseY + 40);
            // L 高
            g.DrawLine(pd, cx + r + 20, apexY, cx + r + 56, apexY);
            g.DrawLine(pd, cx + r + 20, baseY, cx + r + 56, baseY);
            DimLine(g, pd, b, f, new PointF(cx + r + 56, apexY), new PointF(cx + r + 56, baseY), "L", 0, new PointF(cx + r + 82, (apexY + baseY) / 2));
            // D 底径
            DimLine(g, pd, b, f, new PointF(cx - r, baseY + 52), new PointF(cx + r, baseY + 52), "D", 0, new PointF(cx, baseY + 76));
        }

        // 圆环体（俯视：外圆 + 内圆 + 中心线）
        private void DrawTorus(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            float cx = 320, cy = 235, R = 130, r = 52;
            g.DrawEllipse(pen, cx - R, cy - R, 2 * R, 2 * R);
            g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r);
            using (var cl = new Pen(Color.FromArgb(0xB9, 0xC2, 0xC7), 1.1f) { DashStyle = DashStyle.DashDot })
            {
                g.DrawLine(cl, cx - R - 24, cy, cx + R + 24, cy);
                g.DrawLine(cl, cx, cy - R - 24, cx, cy + R + 24);
            }
            DimLine(g, pd, b, f, new PointF(cx - R, cy + R + 30), new PointF(cx + R, cy + R + 30), "D", 0, new PointF(cx, cy + R + 54));
            DimLine(g, pd, b, f, new PointF(cx - r, cy - r - 26), new PointF(cx + r, cy - r - 26), "d", 0, new PointF(cx, cy - r - 48));
        }
    }
}
