using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Toolbox
{
    /// <summary>螺纹牙型工程示意图（GDI+ 自绘）。严格按定稿效果图 03 的 760×232 设计坐标系等比缩放居中，复刻原版 CAP 标注风格。</summary>
    public class ThreadProfileBox : Control
    {
        public ThreadSpec Spec;
        // 设计坐标系（与效果图 SVG viewBox 一致）
        private const float DW = 760f, DH = 246f;   // v1.5.30：底部加 14px，容纳「内螺纹」标注（不再用引线）

        public ThreadProfileBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(0xFC, 0xFE, 0xFE);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            if (Spec == null) { DrawHint(g, "选择规格后显示牙型图"); return; }

            // 等比缩放居中（不拉伸）
            float scale = Math.Min(Width / DW, Height / DH);
            float ox = (Width - DW * scale) / 2f;
            float oy = (Height - DH * scale) / 2f;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(scale, scale);

            // v1.5.2 第三轮：牙型图所有线条统一为纯黑、同一粗细（设计坐标 1.2f，经等比缩放后约 1 设备像素）；
            // 仅保留实/虚线型以区分可见轮廓、内螺纹与参考线（工程制图语义），消除原先 2.1/1.4/1.2/1px 与多色造成的粗细明暗杂乱。
            using (var penRef = new Pen(Color.Black, 1.0f) { DashStyle = DashStyle.Dash, DashPattern = new float[] { 6, 4 } })
            using (var penOuter = new Pen(Color.Black, 1.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var penInner = new Pen(Color.Black, 1.0f) { DashStyle = DashStyle.Dash, DashPattern = new float[] { 5, 4 }, LineJoin = LineJoin.Round })
            using (var penDim = new Pen(Color.Black, 1.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var penAng = new Pen(Color.Black, 1.0f))
            using (var bText = new SolidBrush(Color.Black))
            using (var bSub = new SolidBrush(Color.Black))
            using (var f14 = new Font("Segoe UI", 14f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var f135 = new Font("Segoe UI", 13.5f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var f15 = new Font("Segoe UI", 15f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var f15b = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fCn = new Font("Microsoft YaHei UI", 14f, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                // 三条参考线 D / D2 / D1
                g.DrawLine(penRef, 180, 52, 612, 52);
                g.DrawLine(penRef, 180, 96, 612, 96);
                g.DrawLine(penRef, 180, 140, 612, 140);

                // 牙型几何随 Profile 变化：0=60°三角 1=55°三角 2=30°梯形 3=29°ACME 4=特殊/锯齿
                int prof = Spec.Profile;
                PointF[] outer, innerPts;
                if (prof == 2 || prof == 3)
                {
                    // 梯形（30° Tr / 29° ACME）：宽牙顶、宽牙底、斜腰
                    outer = new[]
                    {
                        new PointF(180,140), new PointF(204,140), new PointF(236,52), new PointF(284,52),
                        new PointF(316,140), new PointF(348,140), new PointF(380,52), new PointF(428,52),
                        new PointF(460,140), new PointF(492,140), new PointF(524,52), new PointF(572,52),
                        new PointF(604,140), new PointF(612,140)
                    };
                    innerPts = new[]
                    {
                        new PointF(180,140), new PointF(204,140), new PointF(236,200), new PointF(284,200),
                        new PointF(316,140), new PointF(348,140), new PointF(380,200), new PointF(428,200),
                        new PointF(460,140), new PointF(492,140), new PointF(524,200), new PointF(572,200),
                        new PointF(604,140), new PointF(612,140)
                    };
                }
                else if (prof == 4)
                {
                    // 特殊/锯齿：单边斜
                    outer = new[]
                    {
                        new PointF(180,140), new PointF(200,140), new PointF(290,52), new PointF(300,52),
                        new PointF(324,140), new PointF(348,140), new PointF(438,52), new PointF(448,52),
                        new PointF(468,140), new PointF(492,140), new PointF(582,52), new PointF(592,52),
                        new PointF(612,140)
                    };
                    innerPts = new[]
                    {
                        new PointF(180,140), new PointF(200,140), new PointF(290,200), new PointF(300,200),
                        new PointF(324,140), new PointF(348,140), new PointF(438,200), new PointF(448,200),
                        new PointF(468,140), new PointF(492,140), new PointF(582,200), new PointF(592,200),
                        new PointF(612,140)
                    };
                }
                else
                {
                    // 三角螺纹：0=60° 普通公制/美制，1=55° 惠氏/管
                    outer = new[]
                    {
                        new PointF(180,140), new PointF(212,140), new PointF(252,52), new PointF(292,52),
                        new PointF(332,140), new PointF(372,140), new PointF(412,52), new PointF(452,52),
                        new PointF(492,140), new PointF(532,140), new PointF(572,52), new PointF(612,52)
                    };
                    innerPts = new[]
                    {
                        new PointF(180,140), new PointF(212,140), new PointF(252,200), new PointF(292,200),
                        new PointF(332,140), new PointF(372,140), new PointF(412,200), new PointF(452,200),
                        new PointF(492,140), new PointF(532,140), new PointF(572,200), new PointF(612,200)
                    };
                }
                g.DrawLines(penOuter, outer);
                g.DrawLines(penInner, innerPts);

                // 左侧 H 系列标注（仅三角螺纹；梯形/锯齿的高度公式见下方公式区）
                if (Spec.Profile == 0 || Spec.Profile == 1)
                {
                DimV(g, penDim, 58, 52, 140);
                RotText(g, "H", f14, bText, 42, 100, -90);
                DimV(g, penDim, 92, 52, 96);
                RotText(g, "H/2", f14, bText, 78, 78, -90);
                DimV(g, penDim, 124, 52, 64);
                TextAt(g, "H/8", f14, bText, 132, 54, 44, 16);
                DimV(g, penDim, 124, 64, 140);
                TextAt(g, "H1", f14, bText, 132, 98, 44, 16);
                DimV(g, penDim, 156, 118, 140);
                TextAt(g, "H/4", f14, bText, 164, 125, 44, 16);
                }

                // 右侧 d=D / d2=D2 / d1=D1
                DimH(g, penDim, 612, 640, 52);
                TextAt(g, "d = D", f15, bText, 648, 44, 80, 18);
                DimH(g, penDim, 612, 640, 96);
                TextAt(g, "d2 = D2", f15, bText, 648, 88, 92, 18);
                DimH(g, penDim, 612, 640, 140);
                TextAt(g, "d1 = D1", f15, bText, 648, 132, 92, 18);

                // P 螺距（显示当前规格实际螺距，切换规格时联动）
                DimH(g, penDim, 252, 412, 216);
                string pLab = Spec.Pitch.HasValue
                    ? "P=" + Spec.Pitch.Value.ToString("0.###", CultureInfo.InvariantCulture)
                    : "P";
                using (var pBg = new SolidBrush(BackColor))
                    g.FillRectangle(pBg, 292, 207, 82, 18);   // 压在尺寸线上，形成标准的“文字断开尺寸线”
                TextAt(g, pLab, f135, bText, 292, 207, 82, 18);

                // 牙型角（v1.5.30，用户：角度要标到具体位置、文字不要和线条重叠、半角去掉不要）：
                // 弧线直接画在某一牙的两条牙侧夹角处，标注落进该 V 形空白里——
                // 不再做顶部图例，也不再标半角。
                using (var bHalo = new SolidBrush(BackColor))
                    DrawProfileAngle(g, penDim, f135, bText, bHalo, prof);

                // 内 / 外螺纹（v1.5.30，用户：改到指定位置、无须斜线）：
                // 直接放在轮廓上下的空白带里，不画引线，避免斜线穿过图线。
                TextAt(g, "外螺纹", fCn, bSub, 598, 18, 70, 18);
                TextAt(g, "内螺纹", fCn, bSub, 598, 218, 70, 18);

                // 锥管螺纹（R/Rc/Rp/NPT/PT）：顶部补画 1:16 锥度示意，随规格联动
                string des = Spec.Designation ?? "";
                bool isTaper = des.Contains("NPT") || des.Contains("PT")
                    || Regex.IsMatch(des, @"\bRc?\s*\d", RegexOptions.IgnoreCase)
                    || Regex.IsMatch(des, @"\bRp\s*\d", RegexOptions.IgnoreCase)
                    || (Spec.Note ?? "").Contains("锥度") || (Spec.Category ?? "").Contains("锥管");
                if (isTaper)
                {
                    float cx = 250, cy = 8, cw = 118, ch = 24;
                    using (var penCone = new Pen(Color.Black, 1.0f))
                    {
                        // 锥形轴向剖面（上下母线向右侧收敛，锥度做了夸张示意）
                        g.DrawLines(penCone, new[]
                        {
                            new PointF(cx, cy), new PointF(cx + cw, cy + 6),
                            new PointF(cx + cw, cy + ch - 6), new PointF(cx, cy + ch),
                            new PointF(cx, cy)
                        });
                    }
                    using (var penCL = new Pen(Color.Black, 1.0f) { DashStyle = DashStyle.DashDot })
                        g.DrawLine(penCL, cx - 8, cy + ch / 2, cx + cw + 8, cy + ch / 2);
                    using (var fTaper = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                        g.DrawString("锥管 · 1:16（约 1°47′）", fTaper, bSub, cx + cw + 14, cy + 2);
                }

                // 公式（按牙型类型切换；60° 普通螺纹与效果图一致）
                string formula = Formula(Spec);
                var lines = formula.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    g.DrawString(lines[i], f14, bText, 30, 196 + i * 20);
            }
        }

        /// <summary>
        /// v1.5.30 牙型角就地标注：在某一牙的两条牙侧夹角处画弧，角度数字落在该 V 形空白内。
        /// 坐标与 OnPaint 里 outer / innerPts 的折线完全一致，所以弧线永远贴在真实牙型上，不会压到 D2 参考线。
        /// </summary>
        private static void DrawProfileAngle(Graphics g, Pen pen, Font f, Brush b, Brush halo, int prof)
        {
            // 每条牙侧取「牙底侧一点 + 牙顶侧一点」，两条牙侧延长线的交点就是牙型角顶点；
            // 圆弧以该顶点为圆心、半径小于牙侧长度，因此弧只落在 V 形空白里，
            // 既不会压到 d2/D2 参考线，也不会穿出牙侧（v1.5.30，用户：角度要标到具体位置、文字不要和线条重叠）。
            PointF lb, lt, rb, rt; float r; string lab; RectangleF tr;
            switch (prof)
            {
                case 2:   // 梯形 30°（Tr）
                case 3:   // ACME 29°
                {
                    // v1.5.37（用户：圆弧和线条交叉了、弧还是歪的）：
                    // 原来用「两条牙侧延长线的交点」当圆心，交点在牙根下方 44px，
                    // 弧自然落到内螺纹区、横穿 d1 线。改成以牙槽底中点 (332,140) 为心，
                    // 弧只跨在牙槽这个 V 形里（左右各贴一条牙侧），对称水平、不碰任何线。
                    float cx2 = 332f, cy2 = 140f, rr = 31f;   // 半径取到两条牙侧上，弧正好顶住两个牙侧
                    g.DrawArc(pen, cx2 - rr, cy2 - rr, rr * 2, rr * 2, -137.7f, 95.4f);
                    // 文字压在 d2 参考线上会显得脏：给字描一圈底色描边（不是白块，不缩字、不裁字）
                    string lab2 = (prof == 2) ? "30°" : "29°";
                    for (int dxh = -1; dxh <= 1; dxh++)
                        for (int dyh = -1; dyh <= 1; dyh++)
                            if (dxh != 0 || dyh != 0)
                                TextAt(g, lab2, f, halo, 306 + dxh, 86 + dyh, 54, 18);
                    TextAt(g, lab2, f, b, 306, 86, 54, 18);
                    return;
                }
                case 4:   // 锯齿：示意牙型不成比例，两条牙侧各标一处角（v1.5.31，用户：没有角度标注圆弧）
                    // v1.5.31 fix7（用户：两边数值明显反了、字也压线）：
                    // 锯齿螺纹的 3° 是「陡牙侧（承力侧，近乎径向）」，30° 是「缓牙侧」。
                    // 折线 (200,140)→(290,52) 是缓牙侧（长），(300,52)→(324,140) 是陡牙侧（短），
                    // 所以 30° 标在左（缓侧牙根角）、3° 标在右（陡侧牙根角），文字各自贴在弧外侧空白里。
                    using (var penGuide = new Pen(Color.Black, 1.0f) { DashStyle = DashStyle.Dash, DashPattern = new float[] { 4, 3 } })
                    {
                        g.DrawLine(penGuide, 200, 140, 200, 96);    // 缓牙侧牙根处的法线
                        g.DrawLine(penGuide, 324, 140, 324, 96);    // 陡牙侧牙根处的法线
                    }
                    g.DrawArc(pen, 200 - 28, 140 - 28, 56, 56, -90f, 45.6f);     // 30°：缓牙侧与法线夹角
                    g.DrawArc(pen, 324 - 28, 140 - 28, 56, 56, -105.3f, 15.3f);  // 3°：陡牙侧与法线夹角
                    // 文字各落在自己那个 V 形空白里：30° 贴在缓侧牙根弧右侧，3° 贴在陡侧牙根弧右侧
                    TextAt(g, "30°", f, b, 232, 118, 36, 16);
                    TextAt(g, "3°", f, b, 272, 100, 26, 16);
                    return;
                case 1:   // 惠氏 55°
                    lb = new PointF(332, 140); lt = new PointF(292, 52);
                    rb = new PointF(372, 140); rt = new PointF(412, 52);
                    r = 54; lab = "55°";
                    tr = new RectangleF(332, 102, 40, 18); break;
                default:  // 普通 60°
                    lb = new PointF(332, 140); lt = new PointF(292, 52);
                    rb = new PointF(372, 140); rt = new PointF(412, 52);
                    r = 54; lab = "60°";
                    tr = new RectangleF(332, 102, 40, 18); break;
            }
            float x1 = lb.X, y1 = lb.Y, dx1 = lt.X - lb.X, dy1 = lt.Y - lb.Y;
            float x2 = rb.X, y2 = rb.Y, dx2 = rt.X - rb.X, dy2 = rt.Y - rb.Y;
            float den = dx1 * dy2 - dy1 * dx2;
            if (Math.Abs(den) < 0.0001f) { TextAt(g, lab, f, b, (int)tr.X, (int)tr.Y, (int)tr.Width, (int)tr.Height); return; }
            float tt = ((x2 - x1) * dy2 - (y2 - y1) * dx2) / den;
            float ax = x1 + dx1 * tt, ay = y1 + dy1 * tt;
            double a1 = Math.Atan2(lt.Y - ay, lt.X - ax) * 180.0 / Math.PI;
            double a2 = Math.Atan2(rt.Y - ay, rt.X - ax) * 180.0 / Math.PI;
            if (a2 < a1) { double sw = a1; a1 = a2; a2 = sw; }
            g.DrawArc(pen, ax - r, ay - r, r * 2, r * 2, (float)a1, (float)(a2 - a1));
            TextAt(g, lab, f, b, (int)tr.X, (int)tr.Y, (int)tr.Width, (int)tr.Height);
        }

        private static string Formula(ThreadSpec s)
        {
            // v1.5.31（用户：错位遮挡）：公式一律「一行类型 + 一行公式」，每行都短，
            // 不再有长句横穿下方 P 尺寸线（原来 30°/29° 那两行会压到箭头）
            if (s.Profile == 1)
                return "55° 惠氏 / 管螺纹\nH = 0.96049P　H1 = 0.64033P";
            if (s.Profile == 2)
                return "30° 梯形 Tr\nH = 0.5P　d2 = d − 0.5P";
            if (s.Profile == 3)
                return "29° ACME（爱克姆）\nH = 0.5P　d2 = d − 0.5P";
            if (s.Profile == 4)
                // v1.5.31（用户：错位遮挡）：拆两行短句，第二行不再压在 P 尺寸线上
                return "特殊/专用牙型（圆弧或非标）\n尺寸以对应标准表为准";
            return "H = 0.86660 P\nH1 = 0.5412 P";
        }

        // 竖直双箭头尺寸线
        private static void DimV(Graphics g, Pen p, float x, float y1, float y2)
        {
            g.DrawLine(p, x, y1, x, y2);
            Arrow(g, p, new PointF(x, y1), (float)-Math.PI / 2);
            Arrow(g, p, new PointF(x, y2), (float)Math.PI / 2);
        }
        // 水平双箭头尺寸线
        private static void DimH(Graphics g, Pen p, float x1, float x2, float y)
        {
            g.DrawLine(p, x1, y, x2, y);
            Arrow(g, p, new PointF(x1, y), (float)Math.PI);
            Arrow(g, p, new PointF(x2, y), 0f);
        }
        private static void Arrow(Graphics g, Pen p, PointF tip, float ang)
        {
            float len = 7, spread = 0.42f;
            var p1 = new PointF(tip.X - len * (float)Math.Cos(ang - spread), tip.Y - len * (float)Math.Sin(ang - spread));
            var p2 = new PointF(tip.X - len * (float)Math.Cos(ang + spread), tip.Y - len * (float)Math.Sin(ang + spread));
            g.DrawLine(p, tip, p1);
            g.DrawLine(p, tip, p2);
        }
        private static void TextAt(Graphics g, string t, Font f, Brush b, float x, float y, float w, float h)
        {
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(t, f, b, new RectangleF(x, y, w, h), sf);
        }
        private static void RotText(Graphics g, string t, Font f, Brush b, float cx, float cy, float deg)
        {
            var st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(deg);
            var sz = g.MeasureString(t, f);
            g.DrawString(t, f, b, -sz.Width / 2, -sz.Height / 2);
            g.Restore(st);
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
        private int _shapeIdx;
        /// <summary>形状索引：0 长方体 1 圆柱 2 圆柱管 3 球 4 圆锥 5 圆环。赋值即重绘（v1.5.2 第三轮修复：原为公共字段，切换后不重绘，画面停在初始长方体）。</summary>
        public int Shape
        {
            get => _shapeIdx;
            set
            {
                if (_shapeIdx == value) return;
                _shapeIdx = value;
                Invalidate();
            }
        }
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
