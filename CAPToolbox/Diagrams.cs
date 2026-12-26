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
            BackColor = Theme.DiagramBg;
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
            using (var penRef = new Pen(Theme.Ink, 1.0f) { DashStyle = DashStyle.Dash, DashPattern = new float[] { 6, 4 } })
            using (var penOuter = new Pen(Theme.Ink, 1.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var penInner = new Pen(Theme.Ink, 1.0f) { DashStyle = DashStyle.Dash, DashPattern = new float[] { 5, 4 }, LineJoin = LineJoin.Round })
            using (var penDim = new Pen(Theme.Ink, 1.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var penAng = new Pen(Theme.Ink, 1.0f))
            using (var bText = new SolidBrush(Theme.Ink))
            using (var bSub = new SolidBrush(Theme.Ink))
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
                    using (var penCone = new Pen(Theme.Ink, 1.0f))
                    {
                        // 锥形轴向剖面（上下母线向右侧收敛，锥度做了夸张示意）
                        g.DrawLines(penCone, new[]
                        {
                            new PointF(cx, cy), new PointF(cx + cw, cy + 6),
                            new PointF(cx + cw, cy + ch - 6), new PointF(cx, cy + ch),
                            new PointF(cx, cy)
                        });
                    }
                    using (var penCL = new Pen(Theme.Ink, 1.0f) { DashStyle = DashStyle.DashDot })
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
                    using (var penGuide = new Pen(Theme.Ink, 1.0f) { DashStyle = DashStyle.Dash, DashPattern = new float[] { 4, 3 } })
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
            TextBmp.Draw(g, t, f, b.Col(), Theme.DiagramBg, cx, cy, deg);
        }
        private void DrawHint(Graphics g, string t)
        {
            var f = Theme.F(10f);   // 共享字体，不 Dispose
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
            BackColor = Theme.CardBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Theme.DiagramBg);

            // 统一映射到 640×470 设计坐标系并居中缩放
            float scale = Math.Min(Width / 640f, Height / 470f);
            float ox = (Width - 640 * scale) / 2f;
            float oy = (Height - 470 * scale) / 2f;

            // v1.5.83：六张图各画各的坐标，墨迹并不在设计坐标系正中。先把「墨迹外接框」量出来，
            // 再把外接框中心对齐到画布中心，六张图才能都居中。
            var off = MeasureInkOffset();
            ox += off.X * scale;
            oy += off.Y * scale;

            g.TranslateTransform(ox, oy);
            g.ScaleTransform(scale, scale);
            _txt = new TextLayer(g, scale, scale, ox, oy);   // 尺寸字母走 GDI 整数像素（清晰）
            DrawAll(g);
            _txt.Flush();
            _txt = null;
        }

        // ---------- 通用：尺寸线与尺寸字母 ----------
        private TextLayer _txt;

        /// <summary>按当前形状/控件尺寸把整张图画一遍（不含平移缩放），供绘制与量墨迹复用。</summary>
        private void DrawAll(Graphics g)
        {
            using (var pen = new Pen(Theme.Ink, 2.2f))
            using (var penDim = new Pen(Theme.DeepInk, 1.3f))
            using (var penHide = new Pen(Theme.Ink3, 1.3f) { DashStyle = DashStyle.Custom, DashPattern = new float[] { 5f, 3f } })
            using (var brush = new SolidBrush(Theme.DeepInk))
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

        private const int DWv = 640, DHv = 470;   // 设计坐标系（与绘制代码里的坐标一致）
        private PointF _inkOff = PointF.Empty;
        private int _inkShape = -1;
        private Size _inkSize = Size.Empty;

        /// <summary>量出墨迹外接框，返回「把外接框中心挪到画布中心」所需的平移量（设计坐标）。</summary>
        private PointF MeasureInkOffset()
        {
            if (_inkShape == _shapeIdx && _inkSize == Size) return _inkOff;
            _inkShape = _shapeIdx; _inkSize = Size;
            _inkOff = PointF.Empty;
            try
            {
                using (var bmp = new Bitmap(DWv, DHv, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        g.Clear(Theme.DiagramBg);
                        var save = _txt;
                        _txt = new TextLayer(g, 1f, 1f, 0f, 0f);
                        DrawAll(g);
                        _txt.Flush();
                        _txt = save;
                    }
                    int minX = DWv, minY = DHv, maxX = -1, maxY = -1;
                    var bg = Theme.DiagramBg.ToArgb() & 0x00FFFFFF;
                    var rect = new Rectangle(0, 0, DWv, DHv);
                    var data = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly,
                        System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    try
                    {
                        int stride = data.Stride;
                        var buf = new byte[stride * DHv];
                        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, buf, 0, buf.Length);
                        for (int y = 0; y < DHv; y++)
                        {
                            int rowOff = y * stride;
                            for (int x = 0; x < DWv; x++)
                            {
                                int o = rowOff + x * 4;
                                int rgb = (buf[o] | (buf[o + 1] << 8) | (buf[o + 2] << 16)) & 0x00FFFFFF;
                                if (rgb != bg)
                                {
                                    if (x < minX) minX = x;
                                    if (x > maxX) maxX = x;
                                    if (y < minY) minY = y;
                                    if (y > maxY) maxY = y;
                                }
                            }
                        }
                    }
                    finally { bmp.UnlockBits(data); }
                    if (maxX >= minX && maxY >= minY)
                    {
                        float cx = (minX + maxX) / 2f, cy = (minY + maxY) / 2f;
                        _inkOff = new PointF(DWv / 2f - cx, DHv / 2f - cy);
                    }
                }
            }
            catch { _inkOff = PointF.Empty; }
            return _inkOff;
        }


        // 带箭头的尺寸线（设计坐标）。标签角度为 0 时走 GDI 整数像素直绘（清晰），倾斜时才旋转位图。
        private void DimLine(Graphics g, Pen p, Brush b, Font f, PointF a, PointF c, string label, float angle = 0, PointF? labelPos = null)
        {
            g.DrawLine(p, a, c);
            float ang = (float)Math.Atan2(c.Y - a.Y, c.X - a.X);
            DrawArrow(g, p, c, ang);
            DrawArrow(g, p, a, ang + (float)Math.PI);
            var lp = labelPos ?? new PointF((a.X + c.X) / 2f, (a.Y + c.Y) / 2f - 8);
            Label(g, label, f, b, lp, angle);
        }

        /// <summary>尺寸字母：水平摆放走 TextLayer（GDI ClearType、整数像素），倾斜才用位图旋转。</summary>
        private void Label(Graphics g, string t, Font f, Brush b, PointF p, float angle)
        {
            if (Math.Abs(angle) < 0.5f && _txt != null)
            {
                var sz = TextRenderer.MeasureText(t, f, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                float w = sz.Width + 4, h = sz.Height + 2;
                _txt.Add(t, f, b.Col(), new RectangleF(p.X - w / 2f, p.Y - h / 2f, w, h), StringAlignment.Center);
                return;
            }
            TextBmp.Draw(g, t, f, b.Col(), BackColor, p.X, p.Y, angle);
        }

        private void DrawArrow(Graphics g, Pen p, PointF tip, float ang)
        {
            float len = 9, spread = 0.42f;
            var p1 = new PointF(tip.X - len * (float)Math.Cos(ang - spread), tip.Y - len * (float)Math.Sin(ang - spread));
            var p2 = new PointF(tip.X - len * (float)Math.Cos(ang + spread), tip.Y - len * (float)Math.Sin(ang + spread));
            g.DrawLine(p, tip, p1);
            g.DrawLine(p, tip, p2);
        }

        // 长方体：可见三面用粗实线；背面交于隐藏顶点的三条棱按制图规范画细虚线，只收在形体内部。
        private void DrawBox(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            var A = new PointF(150, 255); var B = new PointF(361, 377); var C = new PointF(487, 304); var D = new PointF(276, 182);
            var At = new PointF(150, 168); var Bt = new PointF(361, 290); var Ct = new PointF(487, 217); var Dt = new PointF(276, 95);

            g.DrawLine(ph, A, D); g.DrawLine(ph, D, C); g.DrawLine(ph, D, Dt);
            g.DrawPolygon(pen, new[] { A, B, Bt, At });
            g.DrawPolygon(pen, new[] { B, C, Ct, Bt });
            g.DrawPolygon(pen, new[] { At, Bt, Ct, Dt });

            // L（沿 A-B，外侧左下）
            g.DrawLine(pd, A, new PointF(130, 290));
            g.DrawLine(pd, B, new PointF(341, 412));
            DimLine(g, pd, b, f, new PointF(130, 290), new PointF(341, 412), "L", 0, new PointF(216, 396));
            // W（沿 B-C，外侧右下）
            g.DrawLine(pd, B, new PointF(381, 412));
            g.DrawLine(pd, C, new PointF(507, 339));
            DimLine(g, pd, b, f, new PointF(381, 412), new PointF(507, 339), "W", 0, new PointF(478, 396));
            // H（沿 C-Ct，右侧）
            g.DrawLine(pd, C, new PointF(534, 304));
            g.DrawLine(pd, Ct, new PointF(534, 217));
            DimLine(g, pd, b, f, new PointF(534, 304), new PointF(534, 217), "H", 0, new PointF(560, 262));
        }

        // ---------- 正等轴测公共部分（GB/T 4458.3-2013，简化系数 p=q=r=1） ----------
        // 轴测轴：X 向右下 30°、Y 向右上 30°、Z 竖直；坐标面上的圆投影为椭圆，长轴 1.22d、短轴 0.70d。
        private const float C30 = 0.8660254f;

        private static void IsoEllipse(Graphics g, Pen p, PointF c, float rho, float majorDeg)
        {
            float a = 1.22f * rho, b = 0.70f * rho;
            var st = g.Save();
            g.TranslateTransform(c.X, c.Y);
            if (majorDeg != 0f) g.RotateTransform(majorDeg);
            g.DrawEllipse(p, -a, -b, 2 * a, 2 * b);
            g.Restore(st);
        }

        private static void IsoArc(Graphics g, Pen p, PointF c, float rho, float majorDeg, float start, float sweep)
        {
            float a = 1.22f * rho, b = 0.70f * rho;
            var st = g.Save();
            g.TranslateTransform(c.X, c.Y);
            if (majorDeg != 0f) g.RotateTransform(majorDeg);
            g.DrawArc(p, -a, -b, 2 * a, 2 * b, start, sweep);
            g.Restore(st);
        }

        /// <summary>过圆心、沿某个屏幕方向到椭圆边缘的距离（尺寸端点）。</summary>
        private static float IsoIntercept(float rho, float majorDeg, float dirDeg)
        {
            double al = (dirDeg - majorDeg) * Math.PI / 180.0;
            double a = 1.22 * rho, b = 0.70 * rho;
            double cc = Math.Cos(al) / a, ss = Math.Sin(al) / b;
            return (float)(1.0 / Math.Sqrt(cc * cc + ss * ss));
        }

        /// <summary>椭圆/椭圆弧点集：中心 c；长轴方向 m（单位向量）半长 A；短轴方向 n（单位向量）半短 B。</summary>
        private static PointF[] EPts(PointF c, PointF m, float A, PointF n, float B, double t0, double t1, int steps)
        {
            var pts = new PointF[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                double t = t0 + (t1 - t0) * i / steps;
                float u = (float)(A * Math.Cos(t)), v = (float)(B * Math.Sin(t));
                pts[i] = new PointF(c.X + m.X * u + n.X * v, c.Y + m.Y * u + n.Y * v);
            }
            return pts;
        }

        // 椭圆沿某单位方向 dir 的半径（用于把 D 的尺寸线严格放在轴测轴方向上）
        private static float EHit(PointF m, float A, PointF n, float B, PointF dir)
        {
            float c1 = (dir.X * m.X + dir.Y * m.Y) / A;                 // 沿长轴分量
            float c2 = (dir.X * -m.Y + dir.Y * m.X) / B;                // 沿短轴分量
            return (float)(1.0 / Math.Sqrt(c1 * c1 + c2 * c2));
        }

        // 圆柱 / 圆柱管：轴线严格沿 X 轴测轴（左上 30°），端面椭圆长轴 ⟂ 轴线（1.22ρ : 0.70ρ）；
        // 素线与端面椭圆相切、严格平行轴线；远端面被本体遮挡，不画。
        private void DrawCylinder(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f, bool tube)
        {
            float rho = 62f, len = 250f;
            float A = 1.2247f * rho, B = 0.7071f * rho;
            var ax = new PointF(-C30, -0.5f);                  // 轴线：左上（与长方体 L 边同向）
            var nr = new PointF(0.5f, -C30);                   // 端面椭圆长轴，⟂ 轴线
            var near = new PointF(366f, 262f);
            var far = new PointF(near.X + ax.X * len, near.Y + ax.Y * len);

            var t1a = new PointF(near.X + nr.X * A, near.Y + nr.Y * A);
            var t2a = new PointF(near.X - nr.X * A, near.Y - nr.Y * A);
            g.DrawLine(pen, t1a, new PointF(far.X + nr.X * A, far.Y + nr.Y * A));
            g.DrawLine(pen, t2a, new PointF(far.X - nr.X * A, far.Y - nr.Y * A));
            g.DrawLines(pen, EPts(near, nr, A, ax, B, 0, 2 * Math.PI, 160));      // 近端面整椭圆
            // 远端面：外侧半圈为可见轮廓（粗实线）；被筒身遮住的内侧半圈按"必要时画出不可见部分"
            // 用细虚线补齐，与长方体的隐藏棱一致
            g.DrawLines(pen, EPts(far, nr, A, ax, B, 0, Math.PI, 90));
            g.DrawLines(ph, EPts(far, nr, A, ax, B, Math.PI, 2 * Math.PI, 90));

            if (tube)
            {
                float ri = 0.58f * rho, Ai = 1.2247f * ri, Bi = 0.7071f * ri;
                g.DrawLines(pen, EPts(near, nr, Ai, ax, Bi, 0, 2 * Math.PI, 140)); // 近端孔口
                g.DrawLines(ph, EPts(far, nr, Ai, ax, Bi, 0, 2 * Math.PI, 140));   // 远端孔口（不可见，细虚线）
                // d：自孔口下缘竖直引出，避开 D 尺寸线
                var p0 = new PointF(near.X - ax.X * Bi, near.Y - ax.Y * Bi);
                var p1 = new PointF(p0.X, near.Y + 96f);
                g.DrawLine(pd, p0, p1);
                Label(g, "d", f, b, new PointF(p1.X + 10f, p1.Y - 2f), 0f);
            }

            // D：端面直径。GB/T 4458.3：尺寸线应沿轴测轴方向——此处沿 Y 轴测轴（右上 30°）
            var uy = new PointF(C30, -0.5f);
            float tD = EHit(nr, A, ax, B, uy);
            var d1 = new PointF(near.X - uy.X * tD, near.Y - uy.Y * tD);
            var d2 = new PointF(near.X + uy.X * tD, near.Y + uy.Y * tD);
            DimLine(g, pd, b, f, d1, d2, "D", 0f,
                new PointF(d2.X + 26f, d2.Y - 10f));

            // L：轴线长度，尺寸线沿 X 轴测轴、移到形体下方，尺寸界线竖直（沿 Z 轴）
            float dyL = 72f;
            var v1 = new PointF(far.X - nr.X * A, far.Y - nr.Y * A);
            var v2 = new PointF(near.X - nr.X * A, near.Y - nr.Y * A);
            var l1 = new PointF(v1.X, v1.Y + dyL);
            var l2 = new PointF(v2.X, v2.Y + dyL);
            g.DrawLine(pd, v1, l1);
            g.DrawLine(pd, v2, l2);
            DimLine(g, pd, b, f, l1, l2, "L", 0f,
                new PointF((l1.X + l2.X) / 2f, (l1.Y + l2.Y) / 2f + 22f));
        }

        // 球（正等测：轮廓为圆；赤道只画朝向观察者的前半，后半不可见不画）
        private void DrawSphere(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            var c = new PointF(320, 226);
            float R = 118;
            g.DrawEllipse(pen, c.X - R, c.Y - R, 2 * R, 2 * R);
            var sA = 1.2247f * (R / 1.2247f); var sB = 0.7071f * (R / 1.2247f);
            g.DrawLines(pen, EPts(c, new PointF(1f, 0f), sA, new PointF(0f, 1f), sB, 0, Math.PI, 90));            // 赤道前半（可见）
            g.DrawLines(ph, EPts(c, new PointF(1f, 0f), sA, new PointF(0f, 1f), sB, Math.PI, 2 * Math.PI, 90));  // 赤道后半（不可见，细虚线）
            // D：沿 X 轴测轴（右下 30°）量取，尺寸界线竖直
            var ux = new PointF(C30, 0.5f);
            var q1 = new PointF(c.X - ux.X * R, c.Y - ux.Y * R);
            var q2 = new PointF(c.X + ux.X * R, c.Y + ux.Y * R);
            DimLine(g, pd, b, f, q1, q2, "D", 0f,
                new PointF(c.X - 12f, c.Y - 30f));
        }

        // 圆锥：轴线竖直；底圆在正等测中为水平椭圆（长轴 1.22ρ 水平、短轴 0.70ρ 竖直），
        // 前半可见为粗实线、后半不可见为细虚线；素线为顶点到底椭圆的切线。
        private void DrawCone(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            var c = new PointF(320, 318);
            float rho = 96f, h = 212f;
            float A = 1.2247f * rho, B = 0.7071f * rho;
            var apex = new PointF(c.X, c.Y - h);
            var mx = new PointF(1f, 0f);
            var mn = new PointF(0f, 1f);

            float yt = -B * B / h;                                     // 素线与底圆的切点纵坐标（相对底圆心）
            float xt = A * (float)Math.Sqrt(1 - yt * yt / (B * B));
            g.DrawLine(pen, apex, new PointF(c.X - xt, c.Y + yt));
            g.DrawLine(pen, apex, new PointF(c.X + xt, c.Y + yt));

            // 底圆：可见/不可见的分界点就是两条素线的切点（不是椭圆左右端点）
            float al = (float)Math.Asin(Math.Max(-1f, Math.Min(1f, yt / B)));
            g.DrawLines(pen, EPts(c, mx, A, mn, B, al, Math.PI - al, 130));            // 下方可见弧（粗实线）
            g.DrawLines(ph, EPts(c, mx, A, mn, B, Math.PI - al, 2 * Math.PI + al, 90));// 上方被遮弧（细虚线）

            using (var cl = new Pen(Theme.Ink3, 1.1f) { DashStyle = DashStyle.DashDot })
                g.DrawLine(cl, c.X, apex.Y - 16f, c.X, c.Y + B + 16f);

            // L：轴线高度，尺寸线竖直（Z 轴），尺寸界线沿 X 轴测轴（右下 30°）引出
            var ux = new PointF(C30, 0.5f);
            var top = new PointF(c.X, apex.Y);
            var bot = new PointF(c.X + A, c.Y);   // 底圆右缘，避免尺寸界线穿过图形
            float lx = c.X + A + 46f;
            float k1 = (lx - top.X) / ux.X;
            var la = new PointF(lx, top.Y + ux.Y * k1);
            var lb = new PointF(lx, bot.Y + ux.Y * k1);
            g.DrawLine(pd, top, la);
            g.DrawLine(pd, bot, lb);
            DimLine(g, pd, b, f, la, lb, "L", 0f, new PointF(lx + 22f, (la.Y + lb.Y) / 2f));

            // D：底圆直径，尺寸线沿 X 轴测轴（右下 30°）通过圆心
            float tD = EHit(mx, A, mn, B, ux);
            var e1 = new PointF(c.X - ux.X * tD, c.Y - ux.Y * tD);
            var e2 = new PointF(c.X + ux.X * tD, c.Y + ux.Y * tD);
            DimLine(g, pd, b, f, e1, e2, "D", 0f, new PointF(c.X - 26f, c.Y - 20f));
        }

        // 圆环：正等测简化画法——外圆（外赤道圆）与内圆（内赤道圆）的投影椭圆，两椭圆同心
        private void DrawTorus(Graphics g, Pen pen, Pen pd, Pen ph, Brush b, Font f)
        {
            var c = new PointF(320, 226);
            float R = 108f, r = 34f;
            float Ao = 1.2247f * (R + r), Bo = 0.7071f * (R + r);
            float Ai = 1.2247f * (R - r), Bi = 0.7071f * (R - r);
            var mx = new PointF(1f, 0f);
            var mn = new PointF(0f, 1f);

            g.DrawLines(pen, EPts(c, mx, Ao, mn, Bo, 0, 2 * Math.PI, 180));   // 外圆
            g.DrawLines(pen, EPts(c, mx, Ai, mn, Bi, 0, 2 * Math.PI, 160));   // 内圆（孔口），与外圆同心

            using (var cl = new Pen(Theme.Ink3, 1.1f) { DashStyle = DashStyle.DashDot })
            {
                g.DrawLine(cl, c.X, c.Y - Bo - 18f, c.X, c.Y + Bo + 18f);
                g.DrawLine(cl, c.X - Ao - 18f, c.Y, c.X + Ao + 18f, c.Y);
            }

            // D：外径，尺寸线沿 X 轴测轴（右下 30°）
            var ux = new PointF(C30, 0.5f);
            float tD = EHit(mx, Ao, mn, Bo, ux);
            var e1 = new PointF(c.X - ux.X * tD, c.Y - ux.Y * tD);
            var e2 = new PointF(c.X + ux.X * tD, c.Y + ux.Y * tD);
            DimLine(g, pd, b, f, e1, e2, "D", 0f, new PointF(e1.X - 18f, e1.Y - 12f));

            // d：内径，自内圆左缘引出
            var lft = new PointF(c.X - Ai, c.Y);
            g.DrawLine(pd, lft, new PointF(lft.X - 34f, lft.Y));
            Label(g, "d", f, b, new PointF(lft.X - 52f, lft.Y - 11f), 0f);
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
                    Size = new Size(w, h), BackColor = Theme.CardBg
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
