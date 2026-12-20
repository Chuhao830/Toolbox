using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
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
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(BackColor);
            if (Spec == null) { DrawHint(g, "选择规格后显示牙型图"); return; }

            // 等比缩放居中（不拉伸）
            float scale = Math.Min(Width / DW, Height / DH);
            float ox = (Width - DW * scale) / 2f;
            float oy = (Height - DH * scale) / 2f;
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(scale, scale);
            var txt = new TextLayer(g, scale, scale, ox, oy);   // v1.5.56：非旋转文字走 GDI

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
                        txt.AddAt("锥管 · 1:16（约 1°47′）", fTaper, bSub.Col(), cx + cw + 14, cy + 2);
                }

                // 公式（按牙型类型切换；60° 普通螺纹与效果图一致）
                string formula = Formula(Spec);
                var lines = formula.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    txt.AddAt(lines[i], f14, bText.Col(), 30, 196 + i * 20);
                txt.Flush();   // v1.5.56：退回屏幕坐标用 GDI 重画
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
                    // 文字放到牙槽上半部（牙顶与 d2 之间），既不压参考线也不碰圆弧
                    TextAt(g, (prof == 2) ? "30°" : "29°", f, b, 306, 68, 54, 18);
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
            // v1.5.57：GDI 不能旋转文字，改为「ClearType 画到位图 → 旋转贴回」，观感与旁边直排字一致
            TextBmp.Draw(g, t, f, b.Col(), Color.FromArgb(0xFC, 0xFE, 0xFE), cx, cy, deg);
        }
        private void DrawHint(Graphics g, string t)
        {
            using (var f = Theme.F(10f))
            using (var b = new SolidBrush(Theme.Sub))
            {
                var tx2 = new TextLayer(g, 1f, 1f, 0f, 0f);
                tx2.AddAt(t, f, b.Col(), 16, 16);
                tx2.Flush();
            }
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
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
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
            // v1.5.57：尺寸线标签同样改走「位图 + 旋转」，角度 0 时也走 ClearType
            TextBmp.Draw(g, label, f, b.Col(), BackColor, lp.X, lp.Y, angle);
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
            g.DrawLine(pd, A, new PointF(130, 290));
            g.DrawLine(pd, B, new PointF(341, 412));
            DimLine(g, pd, b, f, new PointF(130, 290), new PointF(341, 412), "L", 30, new PointF(219, 378));
            // W（沿 B-C，外侧右下）
            g.DrawLine(pd, B, new PointF(381, 412));
            g.DrawLine(pd, C, new PointF(507, 339));
            DimLine(g, pd, b, f, new PointF(381, 412), new PointF(507, 339), "W", -30, new PointF(460, 400));
            // H（沿 C-Ct，右侧）
            g.DrawLine(pd, C, new PointF(534, 304));
            g.DrawLine(pd, Ct, new PointF(534, 217));
            DimLine(g, pd, b, f, new PointF(534, 304), new PointF(534, 217), "H", 0, new PointF(560, 262));
        }

        // ---------- 正等轴测公共部分（GB/T 4458.3-2013，简化系数 p=q=r=1） ----------
        // 轴测轴：X 向右上 30°、Y 向右下 30°、Z 竖直；坐标面上的圆投影为椭圆，长轴 1.22d、短轴 0.70d。
        private const float C30 = 0.8660254f;

        /// <summary>坐标面上圆的正等测椭圆（rho 为圆的真实半径，majorDeg 为长轴方向）。</summary>
        private static void IsoEllipse(Graphics g, Pen p, PointF c, float rho, float majorDeg)
        {
            float a = 1.22f * rho, b = 0.70f * rho;
            var st = g.Save();
            g.TranslateTransform(c.X, c.Y);
            if (majorDeg != 0f) g.RotateTransform(majorDeg);
            g.DrawEllipse(p, -a, -b, 2 * a, 2 * b);
            g.Restore(st);
        }

        /// <summary>同一椭圆的局部角度弧（用于被遮挡的后半弧，start/sweep 为椭圆局部角度）。</summary>
        private static void IsoArc(Graphics g, Pen p, PointF c, float rho, float majorDeg, float start, float sweep)
        {
            float a = 1.22f * rho, b = 0.70f * rho;
            var st = g.Save();
            g.TranslateTransform(c.X, c.Y);
            if (majorDeg != 0f) g.RotateTransform(majorDeg);
            g.DrawArc(p, -a, -b, 2 * a, 2 * b, start, sweep);
            g.Restore(st);
        }

        /// <summary>椭圆沿某方向的支撑距离（用于「与轴线平行的母线」偏移：切线到圆心的距离）。</summary>
        private static float IsoSupport(float rho, float majorDeg, float dirDeg)
        {
            double al = (dirDeg - majorDeg) * Math.PI / 180.0;
            double a = 1.22 * rho * Math.Cos(al), b = 0.70 * rho * Math.Sin(al);
            return (float)Math.Sqrt(a * a + b * b);
        }

        /// <summary>过圆心的直线与椭圆在 dirDeg 方向上的交点距离（用于过圆心的直径尺寸端点）。</summary>
        private static float IsoIntercept(float rho, float majorDeg, float dirDeg)
        {
            double al = (dirDeg - majorDeg) * Math.PI / 180.0;
            double a = 1.22 * rho, b = 0.70 * rho;
            double c = Math.Cos(al) / a, s = Math.Sin(al) / b;
            return (float)(1.0 / Math.Sqrt(c * c + s * s));
        }

        /// <summary>椭圆上切线方向平行于某方向的切点（圆柱母线在此点与端面椭圆相切）。</summary>
        private static PointF IsoTangentPoint(PointF c, float rho, float majorDeg, float dirDeg)
        {
            double al = (dirDeg - majorDeg) * Math.PI / 180.0;
            double a = 1.22 * rho, b = 0.70 * rho;
            double h = Math.Sqrt(Math.Pow(a * Math.Cos(al), 2) + Math.Pow(b * Math.Sin(al), 2));
            double lx = a * a * Math.Cos(al) / h, ly = b * b * Math.Sin(al) / h;
            double ph = majorDeg * Math.PI / 180.0;
            return new PointF(c.X + (float)(lx * Math.Cos(ph) - ly * Math.Sin(ph)),
                              c.Y + (float)(lx * Math.Sin(ph) + ly * Math.Cos(ph)));
        }

        /// <summary>过圆心、沿轴测轴方向量取的线性尺寸（轴测图中尺寸线平行于轴测轴）。</summary>
        private void DimAxial(Graphics g, Pen pd, Brush b, Font f, PointF c, float deg, float halfLen, string label, float offUp)
        {
            double rad = deg * Math.PI / 180.0;
            var d = new PointF((float)Math.Cos(rad), (float)Math.Sin(rad));
            var n = new PointF(-d.Y, d.X);   // 线的左法向
            var p1 = new PointF(c.X - d.X * halfLen, c.Y - d.Y * halfLen);
            var p2 = new PointF(c.X + d.X * halfLen, c.Y + d.Y * halfLen);
            DimLine(g, pd, b, f, p1, p2, label, deg, new PointF(c.X + n.X * offUp, c.Y + n.Y * offUp));
        }

        // 圆柱 / 圆柱管（正等测：轴线沿 X 轴测轴；端面为侧平面椭圆，长轴与 X 轴测轴成 60°，短/长 = 0.574）
        private void DrawCylinder(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f, bool tube)
        {
            var c = new PointF(322, 236);
            float len = 250, rho = 62;               // 轴线长 / 圆半径（D = 124）
            const float MAJ = 120f;                  // 端面椭圆长轴方向 = 轴线方向 + 90°
            const float AXL = 30f;                   // 轴线沿 X 轴测轴（与长方体 L 边同向：右下 30°）
            var ux = new PointF(C30, 0.5f);          // X 轴测轴
            var uy = new PointF(C30, -0.5f);         // Y 轴测轴（端面内、右上 30°）
            var up = new PointF(-0.5f, C30);         // 垂直轴线、朝下的一侧
            var far = new PointF(c.X - ux.X * len / 2f, c.Y - ux.Y * len / 2f);
            var near = new PointF(c.X + ux.X * len / 2f, c.Y + ux.Y * len / 2f);
            float iy = IsoIntercept(rho, MAJ, -30f); // 沿 Y 轴测轴到圆心的距离（直径端点）
            float aa = 1.22f * rho;                  // 轮廓母线到轴线的距离（= 长半轴）

            // 两条可见母线：端面椭圆长短轴端点处的公切线
            var fp1 = new PointF(far.X + up.X * aa, far.Y + up.Y * aa);
            var fp2 = new PointF(far.X - up.X * aa, far.Y - up.Y * aa);
            var np1 = new PointF(near.X + up.X * aa, near.Y + up.Y * aa);
            var np2 = new PointF(near.X - up.X * aa, near.Y - up.Y * aa);
            g.DrawLine(pen, fp1, np1);
            g.DrawLine(pen, fp2, np2);
            // 近端整椭圆实线；远端的后半弧虚线（端点在公切点上，与母线自然接合）
            IsoEllipse(g, pen, near, rho, MAJ);
            IsoArc(g, ph, far, rho, MAJ, 0f, 180f);

            if (tube)
            {
                float ri = rho * 0.58f;
                IsoEllipse(g, pen, near, ri, MAJ);   // 近端孔口
                IsoEllipse(g, pen, far, ri, MAJ);    // 透过内孔可见的远端孔口
                // d：自内孔右缘引到端面之外
                var q = new PointF(near.X + ux.X * 0.70f * ri, near.Y + ux.Y * 0.70f * ri);
                var qe = new PointF(near.X + ux.X * (0.70f * rho + 36), near.Y + ux.Y * (0.70f * rho + 36));
                g.DrawLine(pd, q, qe);
                TextBmp.Draw(g, "d", f, b.Col(), BackColor, qe.X + 4, qe.Y - 8, 0f);
            }

            // D：过近端面圆心、沿 Y 轴测轴，标签落在椭圆外侧
            DimLine(g, pd, b, f,
                new PointF(near.X - uy.X * iy, near.Y - uy.Y * iy),
                new PointF(near.X + uy.X * iy, near.Y + uy.Y * iy),
                "D", -30f, new PointF(near.X + uy.X * (iy + 30), near.Y + uy.Y * (iy + 30)));

            // L：轴线长度，尺寸线沿 X 轴测轴、整体下移，两端尺寸界线沿垂直轴线方向
            float oy = 34;
            var a1 = new PointF(fp1.X + up.X * oy, fp1.Y + up.Y * oy);
            var a2 = new PointF(np1.X + up.X * oy, np1.Y + up.Y * oy);
            g.DrawLine(pd, fp1, a1);
            g.DrawLine(pd, np1, a2);
            DimLine(g, pd, b, f, a1, a2, "L", 30f,
                new PointF((a1.X + a2.X) / 2f + up.X * 20, (a1.Y + a2.Y) / 2f + up.Y * 20));
        }

        // 球（正等测：轮廓为圆，直径 1.22D；赤道为水平面椭圆，长轴水平）
        private void DrawSphere(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            var c = new PointF(320, 230);
            float R = 120;                         // 轮廓圆半径 = 1.22D/2
            g.DrawEllipse(pen, c.X - R, c.Y - R, 2 * R, 2 * R);
            IsoEllipse(g, pen, c, R / 1.22f, 0f);  // 赤道：短轴/长轴 = 0.574
            using (var cl = new Pen(Color.FromArgb(0xB9, 0xC2, 0xC7), 1.1f) { DashStyle = DashStyle.DashDot })
            {
                g.DrawLine(cl, c.X, c.Y - R - 22, c.X, c.Y + R + 22);
                g.DrawLine(cl, c.X - R - 22, c.Y, c.X + R + 22, c.Y);
            }
            DimLine(g, pd, b, f, new PointF(c.X - R, c.Y + R + 30), new PointF(c.X + R, c.Y + R + 30), "D", 0, new PointF(c.X, c.Y + R + 54));
        }

        // 圆锥（正等测：轴线竖直，底圆为水平面椭圆，母线为过锥顶的底椭圆切线）
        private void DrawCone(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            var c = new PointF(320, 330);          // 底面中心
            float rho = 100, h = 240;               // 底半径 D=200，锥高
            float a = 1.22f * rho, bb = 0.70f * rho;
            var apex = new PointF(c.X, c.Y - h);
            // 切点：x = a²m/h，y = -b²/h（m = √(h²−b²)/a）
            float m = (float)(Math.Sqrt(h * h - bb * bb) / a);
            float xt = a * a * m / h;
            float yt = -bb * bb / h;
            // 底椭圆：前半实线、后半虚线
            IsoArc(g, pen, c, rho, 0f, 0f, 180f);
            IsoArc(g, ph, c, rho, 0f, 180f, 180f);
            // 两条母线到切点
            g.DrawLine(pen, apex, new PointF(c.X - xt, c.Y + m * xt - h));
            g.DrawLine(pen, apex, new PointF(c.X + xt, c.Y + m * xt - h));
            using (var cl = new Pen(Color.FromArgb(0xB9, 0xC2, 0xC7), 1.1f) { DashStyle = DashStyle.DashDot })
                g.DrawLine(cl, c.X, apex.Y - 20, c.X, c.Y + bb + 30);
            // L 高（右侧，平行于 Z 轴测轴）
            float lx = c.X + a + 30;
            g.DrawLine(pd, apex.X + 8, apex.Y, lx, apex.Y);
            g.DrawLine(pd, c.X + a, c.Y, lx, c.Y);
            DimLine(g, pd, b, f, new PointF(lx, apex.Y), new PointF(lx, c.Y), "L", 0, new PointF(lx + 24, (apex.Y + c.Y) / 2));
            // D 底径（下方，平行于水平方向）
            DimLine(g, pd, b, f, new PointF(c.X - a, c.Y + bb + 34), new PointF(c.X + a, c.Y + bb + 34), "D", 0, new PointF(c.X, c.Y + bb + 58));
        }

        // 圆环（严格正等轴测：按法线垂直于视线 N·(1,−1,1)=0 求轮廓线，得到外轮廓 + 内孔两条闭合曲线）
        private void DrawTorus(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            var c = new PointF(320, 228);
            float R = 96, r = 40;                    // 中径 / 管半径：外径 D = 2(R+r) = 272，内径 d = 2(R−r) = 112
            float minX = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            float hMinX = float.MaxValue, hMinXy = 0f;
            for (int k = 0; k < 2; k++)
            {
                var pts = new System.Collections.Generic.List<PointF>();
                for (int i = 0; i <= 360; i += 2)
                {
                    double th = i * Math.PI / 180.0;
                    // 视线沿 (1,−1,1)，N ∝ (cosφcosθ, cosφsinθ, sinφ) ⇒ tanφ = sinθ − cosθ
                    double ph2 = Math.Atan(Math.Sin(th) - Math.Cos(th)) + k * Math.PI;
                    double rad = R + r * Math.Cos(ph2);
                    double X = rad * Math.Cos(th), Y = rad * Math.Sin(th), Z = r * Math.Sin(ph2);
                    var sp = new PointF(c.X + (float)(C30 * X + C30 * Y),
                                        c.Y + (float)(0.5 * X - 0.5 * Y - Z));
                    pts.Add(sp);
                    if (k == 0)
                    {
                        minX = Math.Min(minX, sp.X); maxX = Math.Max(maxX, sp.X); maxY = Math.Max(maxY, sp.Y);
                    }
                    else if (sp.X < hMinX) { hMinX = sp.X; hMinXy = sp.Y; }
                }
                g.DrawLines(pen, pts.ToArray());
            }
            // D：外径，标在下方
            float dy = maxY + 30;
            g.DrawLine(pd, new PointF(minX, maxY - 6), new PointF(minX, dy + 6));
            g.DrawLine(pd, new PointF(maxX, maxY - 6), new PointF(maxX, dy + 6));
            DimLine(g, pd, b, f, new PointF(minX, dy), new PointF(maxX, dy), "D", 0, new PointF(c.X, dy + 26));
            // d：内径，自内孔左缘向左引出
            var q = new PointF(hMinX, hMinXy);
            var qe = new PointF(q.X - 34, q.Y);
            g.DrawLine(pd, q, qe);
            TextBmp.Draw(g, "d", f, b.Col(), BackColor, qe.X - 14, qe.Y - 8, 0f);
        }
    }

    /// <summary>
    /// v1.5.57：CI 取证钩子。把质量页 6 个示意图离屏渲染成 PNG（--shot-shapes=&lt;dir&gt;），
    /// 便于在无交互环境下核对轴测比例与标注，普通运行不受影响。
    /// </summary>
    internal static class ShapeShots
    {
        public static void SaveAll(string dir, int w, int h)
        {
            string[] names = { "s0_box", "s1_cyl", "s2_tube", "s3_sphere", "s4_cone", "s5_torus" };
            Directory.CreateDirectory(dir);
            for (int i = 0; i < 6; i++)
            {
                using (var box = new MassShapeBox { Shape = i, Size = new Size(w, h) })
                using (var host = new Form
                {
                    FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000),
                    Size = new Size(w, h), BackColor = Color.White
                })
                {
                    host.Controls.Add(box);
                    host.Show();
                    Application.DoEvents();
                    using (var bmp = new Bitmap(w, h))
                    {
                        box.DrawToBitmap(bmp, new Rectangle(0, 0, w, h));
                        bmp.Save(Path.Combine(dir, names[i] + ".png"), ImageFormat.Png);
                    }
                    host.Hide();
                    host.Controls.Remove(box);
                }
            }
        }
    }
}
