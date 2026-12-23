using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Toolbox
{
    public static class Theme
    {
        // ================== v1.5.65：明暗两套调色板 ==================
        // 深色以 Arous（Chuhao830/Arous，resources/theme.json + frontend/theme.rs）为蓝本：
        //   窗口底 #202020（中性深灰）→ 卡片/表头/控件都在这层底上叠 3.5%~12% 的白，
        //   层级靠亮度递进，分隔线是 7%/12% 白的发丝线，悬停是白色低透明度叠加。
        //   浅色值与 v1.5.61 完全一致，一个像素都不改。
        private static Color _teal = Color.FromArgb(0x13, 0xA8, 0x9A);
        private static Color _tealDark = Color.FromArgb(0x0C, 0x7C, 0x72);
        private static Color _tealLight = Color.FromArgb(0xE4, 0xF5, 0xF2);
        private static Color _tealLl = Color.FromArgb(0xF2, 0xFA, 0xF9);

        /// <summary>当前是否深色（由 AppConfig.ColorMode 经 ApplyColorMode 解析写入）。</summary>
        public static bool Dark { get; private set; }

        public static Color Teal => _teal;
        public static Color TealDark => _tealDark;
        public static Color TealLight => _tealLight;
        public static Color TealLl => _tealLl;

        public static Color Green => Dark ? C(0x4F, 0xD1, 0x8B) : C(0x2E, 0xAE, 0x6B);
        public static Color GreenLight => Dark ? C(0x23, 0x33, 0x2B) : C(0xE1, 0xF4, 0xEA);
        public static Color Blue => Dark ? C(0x7F, 0xA6, 0xFF) : C(0x3B, 0x6F, 0xE0);
        public static Color BlueLight => Dark ? C(0x24, 0x2C, 0x3B) : C(0xE4, 0xEC, 0xFD);

        // 文字
        public static Color Ink => Dark ? C(0xF1, 0xF2, 0xF6) : C(0x1B, 0x1C, 0x22);
        public static Color Ink2 => Dark ? C(0xA9, 0xAD, 0xBB) : C(0x5B, 0x5F, 0x6D);
        public static Color Ink3 => Dark ? C(0x6F, 0x73, 0x84) : C(0x8E, 0x92, 0xA0);
        public static Color Sub => Dark ? C(0xA9, 0xAD, 0xBB) : C(0x5F, 0x6A, 0x72);
        public static Color Weak => Dark ? C(0x80, 0x84, 0x95) : C(0x98, 0xA2, 0xA9);

        // 线：深色改由「面」的相对亮度决定，网格线要能看清一格一格（v1.5.73 拉开层次）
        public static Color Line => Dark ? C(0x30, 0x30, 0x30) : C(0xDD, 0xE3, 0xE5);
        public static Color Line2 => Dark ? C(0x2A, 0x2A, 0x2A) : C(0xE9, 0xEE, 0xF0);

        // 面：v1.5.73 用户反馈「深色各区域分色区别不明显」，改成分层更明确的梯子：
        //   页面 18 → 卡片 22 → 控件面/输入 27 → 表头 2C → 网格 35，两两相差 10 个单位以上；
        //   结果区改成比卡片更暗的「凹槽」1E，示意图底最暗 16。
        public static Color PageBg => Dark ? C(0x20, 0x20, 0x20) : C(0xF3, 0xF3, 0xF3);
        /// <summary>卡片 / 表格 / 输入框的底色（浅色=白，深色=比页面抬升一档）。</summary>
        public static Color CardBg => Dark ? C(0x28, 0x28, 0x28) : Color.White;
        public static Color CardLine => Dark ? C(0x37, 0x37, 0x37) : C(0xEC, 0xEC, 0xEC);
        public static Color CardLineStrong => Dark ? C(0x42, 0x42, 0x42) : C(0xD4, 0xD6, 0xDB);
        public static Color HeadBg => Dark ? C(0x2D, 0x2D, 0x2D) : C(0xF4, 0xF6, 0xF7);
        /// <summary>v1.5.87 计算器数字键面：浅色白、深色 #333，比功能键（HeadBg #2D2D2D）再亮一档。</summary>
        public static Color KeyFace => Dark ? C(0x33, 0x33, 0x33) : Color.White;
        public static Color ColHeadBg => Dark ? C(0x2D, 0x2D, 0x2D) : C(0xF7, 0xF8, 0xFA);
        public static Color AxisBg => Dark ? C(0x1D, 0x1E, 0x21) : C(0xFA, 0xFB, 0xFC);
        public static Color CellLine => Dark ? C(0x37, 0x37, 0x37) : C(0xE6, 0xE7, 0xEA);
        public static Color ResultBg => Dark ? C(0x1D, 0x1E, 0x21) : C(0xF8, 0xFA, 0xF9);
        public static Color ResultLine => Dark ? C(0x30, 0x30, 0x30) : C(0xE6, 0xEB, 0xE9);
        public static Color TipBg => Dark ? C(0x2C, 0x2D, 0x34) : C(0xEC, 0xEE, 0xF1);
        public static Color TipLine => Dark ? C(0x3B, 0x3B, 0x3B) : C(0xE2, 0xE5, 0xE9);
        public static Color Panel => Dark ? C(0x2D, 0x2D, 0x2D) : C(0xF7, 0xFA, 0xFA);
        /// <summary>v1.6.3（用户：预选填充色你用了两种数值，统一用深一点的那套）：
        /// 全站交互控件（选项卡 / 分段 / 列表条目 / 下拉条目 / 复选项）悬停与预选底，只有这一个 token，
        /// 由主色派生（RebuildAccent 里算），深色模式同源，不再另写中性灰。</summary>
        public static Color HoverFill => TealLight;
        /// <summary>数据表格（公差矩阵 / 螺纹表）行格专用的中性悬停底：数据区不泛主色，避免整行发绿。</summary>
        public static Color HoverTint => Dark ? C(0x32, 0x32, 0x32) : C(0xF6, 0xFA, 0xF9);
        /// <summary>牙型图 / 示意图画布底（深色沉到窗口底下一层）。</summary>
        public static Color DiagramBg => Dark ? C(0x26, 0x26, 0x26) : C(0xFC, 0xFE, 0xFE);
        /// <summary>禁用态填充。</summary>
        public static Color DisabledBg => Dark ? C(0x33, 0x33, 0x33) : C(0xF0, 0xF1, 0xF3);

        // 彩色实底块（公差矩阵常用/优先带）。深色下用「深一档的同色 + 白字」，
        // 不用 Arous 的浅彩字块——矩阵是数据表，色块要一眼分得清，白字要读得出。
        public static Color ChipBlue => Dark ? C(0x2C, 0x6E, 0x9E) : C(0x3B, 0x6F, 0xE0);
        public static Color ChipGreen => Dark ? C(0x1E, 0x80, 0x55) : C(0x2E, 0xAE, 0x6B);

        // v1.6.2（用户：预选统一加框显示）——矩阵格子的「状态框」色：各自比实底深一档，
        // 浅色底上能看出框、深色底上也不会糊成一片；非预选格用 CardLineStrong 画灰框。
        public static Color ChipBlueLine => Dark ? C(0x1C, 0x4F, 0x74) : C(0x28, 0x4E, 0xAE);
        public static Color ChipGreenLine => Dark ? C(0x12, 0x5C, 0x3D) : C(0x1C, 0x80, 0x4C);

        // 语义色 / 强调色上文字
        public static Color White => Color.White;
        public static Color OnAccent => Color.White;
        public static Color Warn => Dark ? C(0xF4, 0xB4, 0x46) : C(0xBE, 0x78, 0x14);
        public static Color Red => Dark ? C(0xFF, 0x6A, 0x5C) : C(0xC0, 0x39, 0x2B);
        public static Color UpBlue => Dark ? C(0x8E, 0xB2, 0xFF) : C(0x1F, 0x6F, 0xB2);
        /// <summary>深墨字（原 #22282E 的语义替代，表格/图注常用）。</summary>
        public static Color DeepInk => Dark ? C(0xE4, 0xE6, 0xEC) : C(0x1B, 0x1C, 0x22);

        private static Color C(int r, int g, int b) => Color.FromArgb(r, g, b);

        // ===== v1.5.78：Arous 式换肤 —— 不重建控件树，只把颜色按「旧色 → 新色」映射改写 =====

        /// <summary>所有与明暗相关的 token（新增 token 记得往这里加一行，否则它不会跟着切换）。</summary>
        private static readonly System.Collections.Generic.KeyValuePair<string, Func<Color>>[] TokenList =
        {
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Teal", () => Teal),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("TealDark", () => TealDark),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("TealLight", () => TealLight),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("TealLl", () => TealLl),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Green", () => Green),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("GreenLight", () => GreenLight),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Blue", () => Blue),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("BlueLight", () => BlueLight),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Ink", () => Ink),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Ink2", () => Ink2),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Ink3", () => Ink3),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Sub", () => Sub),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Weak", () => Weak),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Line", () => Line),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Line2", () => Line2),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("PageBg", () => PageBg),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("CardBg", () => CardBg),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("CardLine", () => CardLine),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("CardLineStrong", () => CardLineStrong),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("HeadBg", () => HeadBg),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("ColHeadBg", () => ColHeadBg),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("AxisBg", () => AxisBg),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("CellLine", () => CellLine),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("ResultBg", () => ResultBg),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("ResultLine", () => ResultLine),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("TipBg", () => TipBg),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("TipLine", () => TipLine),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Panel", () => Panel),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("HoverTint", () => HoverTint),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("DiagramBg", () => DiagramBg),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("DisabledBg", () => DisabledBg),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("ChipBlue", () => ChipBlue),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("ChipGreen", () => ChipGreen),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("ChipBlueLine", () => ChipBlueLine),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("ChipGreenLine", () => ChipGreenLine),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Warn", () => Warn),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("Red", () => Red),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("UpBlue", () => UpBlue),
            new System.Collections.Generic.KeyValuePair<string, Func<Color>>("DeepInk", () => DeepInk),
        };

        /// <summary>某一模式下的全部 token 值（按名字）。</summary>
        public static System.Collections.Generic.Dictionary<string, Color> SnapshotTokens(bool dark)
        {
            bool old = Dark;
            Dark = dark;
            RebuildAccent();
            var d = new System.Collections.Generic.Dictionary<string, Color>();
            foreach (var kv in TokenList) d[kv.Key] = kv.Value();
            Dark = old;
            RebuildAccent();
            return d;
        }

        /// <summary>
        /// 目标模式的换色表：当前模式的token值 → 目标模式的token值。
        /// 用「值」做键，所以任何控件只要当初是用 token 上的色，就能被精确翻译。
        /// </summary>
        public static System.Collections.Generic.Dictionary<Color, Color> BuildModeMap(bool toDark)
        {
            var from = SnapshotTokens(!toDark);
            var to = SnapshotTokens(toDark);
            var map = new System.Collections.Generic.Dictionary<Color, Color>();
            foreach (var kv in from)
            {
                Color a = kv.Value, b;
                if (!to.TryGetValue(kv.Key, out b)) continue;
                if (a == b) continue;
                if (a.A != 255 || b.A != 255) continue;
                if (!map.ContainsKey(a)) map[a] = b;   // 同色冲突取先出现的
            }
            return map;
        }

        /// <summary>
        /// Arous 式换肤：递归改写控件树上的颜色属性，不创建/不销毁/不重排任何控件。
        /// 自绘控件本来就在 Paint 里读 Theme.*，换完 token 下次重绘自动是新色。
        /// </summary>
        public static int RecolorTree(Control root, System.Collections.Generic.Dictionary<Color, Color> map)
        {
            if (root == null || map == null || map.Count == 0) return 0;
            int n = 0;
            Action<Control> walk = null;
            Func<Color, Color> tr = c =>
            {
                Color v;
                return (c.A == 255 && map.TryGetValue(c, out v)) ? v : c;
            };
            walk = c =>
            {
                if (c == null) return;
                try
                {
                    var bc = c.BackColor;
                    if (bc.A == 255) { var nb = tr(bc); if (nb != bc) { c.BackColor = nb; n++; } }
                    var fc = c.ForeColor;
                    if (fc.A == 255) { var nf = tr(fc); if (nf != fc) { c.ForeColor = nf; n++; } }

                    var rp = c as RoundPanel;
                    if (rp != null)
                    {
                        var f = tr(rp.FillColor); if (f != rp.FillColor) { rp.FillColor = f; n++; }
                        var bd = tr(rp.BorderColor); if (bd != rp.BorderColor) { rp.BorderColor = bd; n++; }
                        rp.Invalidate();
                    }
                    var btn = c as Button;
                    if (btn != null && btn.FlatStyle == FlatStyle.Flat)
                    {
                        var fa = btn.FlatAppearance;
                        var bd0 = fa.BorderColor; var bd1 = tr(bd0);
                        if (bd1 != bd0) { fa.BorderColor = bd1; n++; }
                        var mo0 = fa.MouseOverBackColor; var mo1 = tr(mo0);
                        if (mo0.A == 255 && mo1 != mo0) { fa.MouseOverBackColor = mo1; n++; }
                        var md0 = fa.MouseDownBackColor; var md1 = tr(md0);
                        if (md0.A == 255 && md1 != md0) { fa.MouseDownBackColor = md1; n++; }
                    }
                    var bt = c as RoundButton;
                    if (bt != null && bt.Image != null)
                    {
                        var sp2 = Glyph.SpecOf(bt.Image);
                        if (sp2 != null)
                        {
                            var nc2 = tr(sp2.Color);
                            if (nc2 != sp2.Color) { bt.Image = Glyph.Make(sp2.Kind, nc2, sp2.Size, sp2.Stroke); n++; }
                        }
                    }
                    var rf = c as RoundFrame;
                    if (rf != null)
                    {
                        var f = tr(rf.FillColor); if (f != rf.FillColor) { rf.FillColor = f; n++; }
                        var bd = tr(rf.BorderColor); if (bd != rf.BorderColor) { rf.BorderColor = bd; n++; }
                        rf.Invalidate();
                    }
                    // PlainBox 把 ForeColor 重定向到内部 _ink，上面的 ForeColor 翻译已覆盖

                    // 图标是预渲染位图（颜色烤在图里），必须按「当初的颜色」重画一遍
                    var pic = c as PictureBox;
                    if (pic != null && pic.Image != null)
                    {
                        var sp = Glyph.SpecOf(pic.Image);
                        if (sp != null)
                        {
                            var nc = tr(sp.Color);
                            if (nc != sp.Color)
                            {
                                pic.Image = Glyph.Make(sp.Kind, nc, sp.Size, sp.Stroke);
                                n++;
                            }
                        }
                    }
                }
                catch { }
                foreach (Control ch in c.Controls) walk(ch);
            };
            walk(root);
            return n;
        }


        /// <summary>应用明暗模式（system 已在 AppConfig 里解析成 light/dark）。</summary>
        public static void ApplyColorMode(string mode)
        {
            Dark = mode == "dark";
            RebuildAccent();
        }

        private static void RebuildAccent()
        {
            // 浅色：主题深色往黑压 38%、浅底往白混 88%/95%（v1.5.61 原值）
            // 深色：主题深色往白提 45%（暗底上深青不可见），浅底改成往卡片底压
            _tealDark = Dark ? Mix(_teal, Color.White, 0.45) : Mix(_teal, C(0x22, 0x28, 0x2E), 0.38);
            _tealLight = Mix(_teal, Dark ? C(0x28, 0x28, 0x28) : Color.White, Dark ? 0.86 : 0.88);
            _tealLl = Mix(_teal, Dark ? C(0x28, 0x28, 0x28) : Color.White, Dark ? 0.93 : 0.95);
        }

        public static void ApplyTheme(string key)
        {
            var (r, g, b) = AppConfig.ThemeRgb(key);
            _teal = Color.FromArgb(r, g, b);
            RebuildAccent();
        }

        private static Color Mix(Color a, Color b, double t)
        {
            int R = (int)(a.R + (b.R - a.R) * t);
            int G = (int)(a.G + (b.G - a.G) * t);
            int B = (int)(a.B + (b.B - a.B) * t);
            return Color.FromArgb(R, G, B);
        }

        /// <summary>v1.5.62：标题栏跟随明暗（Win10 1809+ DWMWA_USE_IMMERSIVE_DARK_MODE=20，旧版 19 兜底）。</summary>
        public static void ApplyWindowDark(Form form)
        {
            try
            {
                if (form == null || !form.IsHandleCreated) return;
                IntPtr h = form.Handle;
                int want = Dark ? 1 : 0;
                // v1.5.75：DWM 对「值没变」的 DwmSetWindowAttribute 直接 no-op，不会重画标题栏。
                // 先写成相反值再写目标值，强制 DWM 认为属性确实变了。
                int flip = want == 1 ? 0 : 1;
                SetImmersiveDark(h, flip);
                SetImmersiveDark(h, want);
                // 外框保持系统行为（v1.5.73 用户决定），圆角偏好沿用原值
                int corner = 2;
                DwmSetWindowAttribute(h, 33, ref corner, sizeof(int));
                // v1.5.76：刷新交给调用方在「解除绘制锁之后」只做一次，避免一次切换闪好几遍
            }
            catch { }
        }

        /// <summary>取标题栏上几点像素，判断它是否已经跟当前明暗一致，不一致写诊断日志。</summary>
        public static void LogCaptionState(Form form)
        {
            try
            {
                if (form == null || !form.IsHandleCreated) return;
                var r = form.Bounds;
                IntPtr screen = GetDC(IntPtr.Zero);
                int x = r.Left + r.Width / 2, lum = 0, n = 0;
                for (int i = -20; i <= 20; i += 10)
                {
                    uint c = GetPixel(screen, x + i, r.Top + 9);
                    if (c == 0xFFFFFFFF) continue;
                    int R = (int)(c & 0xFF), G = (int)((c >> 8) & 0xFF), B = (int)((c >> 16) & 0xFF);
                    lum += (R * 299 + G * 587 + B * 114) / 1000; n++;
                }
                ReleaseDC(IntPtr.Zero, screen);
                if (n == 0) return;
                lum /= n;
                bool mismatch = Dark ? lum > 120 : lum < 80;
                if (mismatch)
                    DiagLog.Write("标题栏未跟随主题: Dark=" + Dark + " 实测亮度=" + lum + " active=" + (GetForegroundWindow() == form.Handle));
            }
            catch { }
        }

        private static void SetImmersiveDark(IntPtr h, int val)
        {
            // 两个属性号都写：19 是 1809~1909 的编号，20 是 18985 之后的编号。
            // 有些 Win10 build 对 20 会返回 S_OK 但实际不生效，所以不能靠返回值判断，直接都写。
            DwmSetWindowAttribute(h, 19, ref val, sizeof(int));
            DwmSetWindowAttribute(h, 20, ref val, sizeof(int));
        }

        /// <summary>
        /// v1.5.75：让 DWM 当场重画标题栏。Win10/11 的标题栏是 DWM 画的，
        /// SWP_FRAMECHANGED / RedrawWindow 只能让「本进程」重算客户区与非客户区矩形，
        /// DWM 侧那张缓存的边框图只会在「激活态变化」等消息上重建 —— 这就是
        /// 「切完深色要鼠标点一下窗口才变」的真正原因。这里按顺序补齐所有能触发它的手段。
        /// </summary>
        public static void RefreshWindowFrame(Form form)
        {
            if (form == null) return;
            try
            {
                if (!form.IsHandleCreated) return;
                IntPtr h = form.Handle;
                bool active = GetForegroundWindow() == h;
                // 1) 激活态消息：DWM 只在收到 WM_NCACTIVATE 时才重建标题栏位图。
                //    先发「相反态」再发「真实态」，两次都写的是真实终态，不会残留错的视觉。
                int cur = active ? 1 : 0;
                SendMessage(h, WM_NCACTIVATE, (IntPtr)(1 - cur), IntPtr.Zero);
                SendMessage(h, WM_NCACTIVATE, (IntPtr)cur, IntPtr.Zero);
                // 2) 让系统重算非客户区
                SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
                // 3) 请求整框重画
                // 只重画非客户区（标题栏/边框），绝不去 invalidate 客户区——否则整页控件会跟着
                // 白一下再画一遍，就是肉眼看到的「多次闪烁」。
                RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, RDW_FRAME | RDW_UPDATENOW);
                // 4) 把提交队列顶到屏幕
                try { DwmFlush(); } catch { }
            }
            catch { }
        }

        public static Font F(float size = 9f, FontStyle style = FontStyle.Regular)
            => new Font("Microsoft YaHei UI", size, style, GraphicsUnit.Point);

        public static void StyleLabel(Label l, float size = 9f, Color? c = null, FontStyle st = FontStyle.Regular)
        {
            l.Font = F(size, st);
            l.ForeColor = c ?? Ink;
            l.BackColor = Color.Transparent;
        }

        public static void StyleCombo(ComboBox c)
        {
            c.FlatStyle = FlatStyle.Flat;
            c.Font = F(9.5f);
            c.BackColor = Theme.CardBg;
            c.ForeColor = Ink;
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Height = 30;
        }

        public static void StyleText(TextBox t)
        {
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Font = F(9.5f);
            t.BackColor = Theme.CardBg;
            t.ForeColor = Ink;
        }

        public static void StyleButton(Button b, bool primary = false)
        {
            // v1.5.16：样式标记交给 RoundButton 自己按 Theme 现取颜色（原实现把 Teal 存进
            // FlatAppearance 就固定住了，主题换色后按钮描边/悬停色不跟随）。
            if (b is RoundButton rb0) rb0.StyleMode = primary ? 1 : 2;
            b.FlatStyle = FlatStyle.Flat;
            b.Font = F(9.5f, primary ? FontStyle.Bold : FontStyle.Regular);
            b.Cursor = Cursors.Hand;
            b.Height = 32;
            b.UseVisualStyleBackColor = false;
            if (primary)
            {
                b.BackColor = Teal;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = TealDark;
            }
            else
            {
                b.BackColor = Theme.CardBg;
                b.ForeColor = TealDark;
                b.FlatAppearance.BorderColor = Teal;
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.MouseOverBackColor = TealLight;
            }
        }

        /// <summary>
        /// v1.5.30：表格表头统一自绘。DataGridView 在表头会用自己的系统状态色（Windows 强调色 #0078D4）
        /// 画「热区/排序」高亮，跟主题青撞色，是最典型的「两种填充色」——这里接管整行表头，
        /// 统一成 ColHeadBg 底 + Ink2 粗字 + 底部发丝线，和全站其它表格一致。
        /// </summary>
        public static void FlatHeaders(DataGridView g)
        {
            if (g == null) return;
            g.EnableHeadersVisualStyles = false;
            g.CellPainting += (s, e) =>
            {
                if (e.RowIndex != -1 || e.ColumnIndex < 0 || e.Graphics == null) return;
                var r = e.CellBounds;
                using (var bg = new SolidBrush(ColHeadBg)) e.Graphics.FillRectangle(bg, r);
                using (var ln = new Pen(CardLine))
                    e.Graphics.DrawLine(ln, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
                string txt = e.FormattedValue == null ? "" : e.FormattedValue.ToString();
                TextRenderer.DrawText(e.Graphics, txt, F(9.6f, FontStyle.Bold), r, Ink2,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                e.Handled = true;
            };
        }

        public static Panel Card()
        {
            return new Panel
            {
                BackColor = Theme.CardBg,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(10)
            };
        }

        /// <summary>v1.5.88：静默复制——只写剪贴板，不弹任何提示（结果卡右键用）。</summary>
        public static bool CopyTextQuiet(string text)
        {
            try
            {
                for (int i = 0; ; i++)
                {
                    try { Clipboard.SetText(text); return true; }
                    catch (System.Runtime.InteropServices.ExternalException)
                    {
                        if (i >= 4) return false;
                        System.Threading.Thread.Sleep(40);
                    }
                }
            }
            catch { return false; }
        }

        public static bool CopyText(string text, Control owner)
        {
            try
            {
                // 剪贴板被别的进程占用时 SetText 会抛异常（CI 截图机、办公软件常见），
                // 重试几次再放弃，避免“点了没反应”（v1.5.30）
                for (int i = 0; ; i++)
                {
                    try { Clipboard.SetText(text); break; }
                    catch (System.Runtime.InteropServices.ExternalException)
                    {
                        if (i >= 4) throw;
                        System.Threading.Thread.Sleep(40);
                    }
                }
                // v1.5.13：优先在顶端标题右侧提示，不压内容区。v1.5.14：这里不再砍到 40 字——
                // 头条右侧有整条空白可用，砍字会让“…”出现在明明放得下的地方。
                // 粘贴内容保持完整；仅在“提示条”里去掉末尾的「（依据 GB/T …）」长串，尽量不出现省略号。
                string shown = System.Text.RegularExpressions.Regex.Replace(text, @"\s*（依据[^）]*）\s*$", "");
                if (HeaderPanel.ShowTipGlobal("已复制：" + shown)) return true;
                string shortText = "已复制：" + (text.Length > 40 ? text.Substring(0, 40) + "…" : text);
                var tip = new ToolTip();
                tip.Show(shortText, owner, 0, 0, 1200);
                var t = new Timer { Interval = 1200 };
                t.Tick += (s, e) => { tip.Hide(owner); t.Stop(); t.Dispose(); tip.Dispose(); };
                t.Start();
                return true;
            }
            catch { return false; }
        }

        public static string FmtMm(double v, int dec = 3)
        {
            if (Math.Abs(v) < 1e-9) v = 0;
            return v.ToString("F" + dec, System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string FmtDev(int um)
        {
            if (um == 0) return "0";
            return (um > 0 ? "+" : "") + um.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // ---------------- 圆角 / DWM ----------------
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr rect, IntPtr rgn, uint flags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmFlush();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern uint GetPixel(IntPtr hdc, int x, int y);

        private const int WM_NCACTIVATE = 0x0086, WM_NCPAINT = 0x0085;

        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004,
                           SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020;
        private const uint RDW_INVALIDATE = 0x0001, RDW_UPDATENOW = 0x0100, RDW_ALLCHILDREN = 0x0080,
                           RDW_FRAME = 0x0400;

        /// <summary>
        /// v1.5.9 D7/D15：窗口外框两态都交系统圆角（DWM），不做自绘 Region——
        /// 实测 SetWindowRgn 会让窗口退回经典(非 DWM)标题栏，破坏 Fluent 观感，故废弃自绘方案。
        /// square → DWMWCP_DONOTROUND（1）；round → DWMWCP_ROUND（2）。不再按系统判断。
        /// </summary>
        public static void ApplyWindowCorner(Form form, string radiusMode)
        {
            try
            {
                int pref = radiusMode == "round" ? 2 : 1;
                int hr = DwmSetWindowAttribute(form.Handle, 33 /*DWMWA_WINDOW_CORNER_PREFERENCE*/, ref pref, sizeof(int));
                DiagLog.Write("DWM 圆角偏好=" + pref + " hr=0x" + hr.ToString("X8"));
            }
            catch (Exception ex) { DiagLog.Write("DWM 圆角设置失败(忽略): " + ex.Message); }
        }

        /// <summary>
        /// 全局圆角基准半径（px）：单一令牌，v1.5.9 起只有两态——
        /// round（圆角界面）=6、square（直角界面）=0；所有控件半径只允许从本属性与下方 Radius* 派生，
        /// 禁止再写死 9f/10f/4f/6f，也禁止为直角另做一套分支（那正是历史遗漏的根源）。
        /// </summary>
        public static int CornerRadius
        {
            get
            {
                try { return AppConfig.Current != null && AppConfig.Current.EffectiveRadius == "round" ? 6 : 0; }
                catch { return 0; }
            }
        }

        // 语义化派生半径（D12–D17）：圆角态卡片 6 / 面板 5 / 控件 4 / 小件 3；直角态全部为 0（与全局基准联动）。
        public static int RadiusCard    => CornerRadius;                                   // 6 主卡片 / 表格外框（D12）/ 窗口内卡
        public static int RadiusPanel   => CornerRadius > 0 ? Math.Max(0, CornerRadius - 1) : 0; // 5 结果面板 / 选项卡
        public static int RadiusControl => CornerRadius > 0 ? Math.Max(0, CornerRadius - 2) : 0; // 4 按钮 / 输入框 / 下拉 / 分段 / 提示条（D13）/ 进度条（D14）
        public static int RadiusSmall   => CornerRadius > 0 ? Math.Max(0, CornerRadius - 3) : 0; // 3 色块 / 复选框 / 小图标钮 / 矩阵格

        /// <summary>设置切换后递归刷新整棵控件树：所有自绘控件按新半径重绘，实现直角/圆角实时生效。</summary>
        public static void ApplyRadius(Control root)
        {
            if (root == null) return;
            try { root.Invalidate(true); } catch { }   // 递归使整棵树失效，TipBar/结果面板/矩阵/选项卡等自绘控件一并重绘
            ApplyRadiusOne(root);
            foreach (Control c in root.Controls) ApplyRadius(c);
        }

        private static void ApplyRadiusOne(Control c)
        {
            try
            {
                if (c is RoundPanel rp) rp.RefreshRadius();
                else if (c is LabelChip lc) lc.RefreshRadius();
                else if (c is RoundFrame rf) rf.RefreshRadius();
                else if (c is RoundButton rb) rb.RefreshRadius();
                else if (c is RoundCheckBox rc) rc.RefreshRadius();
                else if (c is ScrollThinBar sb) sb.RefreshRadius();
            }
            catch { }
        }

        /// <summary>给任意控件套圆角裁剪区域（卡片/面板）；radius&lt;=0 时清除裁剪（直角）。</summary>
        public static void RoundRegion(Control c, int radius)
        {
            try
            {
                if (c == null || c.Width <= 0 || c.Height <= 0) return;
                if (radius <= 0)
                {
                    if (c.Region != null) { c.Region.Dispose(); c.Region = null; }
                    return;
                }
                using (var path = Glyph.RoundedRect(new Rectangle(0, 0, c.Width, c.Height), radius))
                    c.Region = new Region(path);
            }
            catch { }
        }
    }

    /// <summary>应用顶部渐变头（标题 + 副标题）。</summary>
    public class HeaderPanel : Panel
    {
        public string Title { get; set; }
        public string Sub { get; set; }

        // v1.5.13：全局“已复制”提示改到标题右侧的空白区（原来用 ToolTip 弹在内容区左上角，
        // 会压住第一张卡片的顶部）。提示单行、左侧固定距标题 18px、超长省略，3.5s 后 0.5s 淡出。
        private static HeaderPanel _inst;
        private string _tipText;
        private long _tipStartMs = long.MinValue;
        private const int TipHoldMs = 3500;
        private const int TipFadeMs = 500;
        private readonly System.Windows.Forms.Timer _tipTimer;

        /// <summary>把提示打到当前窗口的头条（没有头条时返回 false，由调用方回退）。</summary>
        public static bool ShowTipGlobal(string text)
        {
            var h = _inst;
            if (h == null || h.IsDisposed) return false;
            h.ShowTip(text);
            return true;
        }

        public void ShowTip(string text)
        {
            _tipText = text ?? "";
            _tipStartMs = Environment.TickCount64;
            _tipTimer.Stop();
            _tipTimer.Start();
            Invalidate();
        }

        private float TipAlpha()
        {
            if (string.IsNullOrEmpty(_tipText)) return 0f;
            long e = Environment.TickCount64 - _tipStartMs;
            if (e <= TipHoldMs) return 1f;
            if (e >= TipHoldMs + TipFadeMs) return 0f;
            return 1f - (e - TipHoldMs) / (float)TipFadeMs;
        }

        public HeaderPanel()
        {
            _inst = this;
            _tipTimer = new System.Windows.Forms.Timer { Interval = 60 };
            _tipTimer.Tick += (s, e) =>
            {
                float a = TipAlpha();
                if (a <= 0f)
                {
                    _tipTimer.Stop();
                    _tipText = null;
                }
                Invalidate();
            };
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Theme.PageBg;   // v1.5.5：与 TabBar/内容区同色，去掉通栏底线，顶部一体化
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.PageBg);

            // v1.5.5：移除原底部通栏 1px 分隔线（用户反馈“横线太长、超过 R 角”）；顶部与内容区同色，
            // 层次改由白色圆角卡片承担，不再用横贯全窗的硬线切分。

            if (!string.IsNullOrEmpty(Title))
            {
                using (var f = Theme.F(15f, FontStyle.Bold))
                using (var b = new SolidBrush(Theme.TealDark))
                {
                    var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                    t.Add(Title, f, b.Col(), new RectangleF(18, 0, Width - 36, Height), StringAlignment.Near);
                    t.Flush();
                }
            }
            if (!string.IsNullOrEmpty(Sub))
            {
                using (var f = Theme.F(8.6f))
                using (var b = new SolidBrush(Theme.Sub))
                {
                    var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                    t.AddAt(Sub, f, b.Col(), 20, 32);
                    t.Flush();
                }
            }

            // 标题右侧“已复制”提示：与标题同一基线、单行、超长省略
            float ta = TipAlpha();
            if (ta > 0.01f && !string.IsNullOrEmpty(_tipText))
            {
                int titleW;
                using (var ft = Theme.F(15f, FontStyle.Bold))
                    titleW = TextRenderer.MeasureText(Title ?? "", ft).Width;
                // v1.5.14：用户要求“改黑色字、右边还有大量空间就尽量多显示”——
                // 起点仍紧贴标题右侧 14px，右端一直放到窗口内边距 14px，正文用正文黑（Theme.Ink）而非主题青。
                float tx = 18 + titleW + 14;
                const int TipRightPad = 14;
                Color c = Theme.Ink;
                var blended = Color.FromArgb(
                    255,
                    (int)(Theme.PageBg.R + (c.R - Theme.PageBg.R) * ta),
                    (int)(Theme.PageBg.G + (c.G - Theme.PageBg.G) * ta),
                    (int)(Theme.PageBg.B + (c.B - Theme.PageBg.B) * ta));
                using (var f = Theme.F(10f))
                using (var b = new SolidBrush(blended))
                {
                    var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                    t.Add(_tipText, f, b.Col(),
                          new RectangleF(tx, 0, Math.Max(20, Width - tx - TipRightPad), Height), StringAlignment.Near);
                    t.Flush();
                }
            }
            base.OnPaint(e);
        }
    }

    /// <summary>底部提示条（灯泡图标 + 文字）。CardStyle=true 为 Arous 风格独立圆角灰条（配合页用）；false 为原通栏顶部细线样式（其他页）。</summary>
    public class TipBar : Panel
    {
        public string Text { get; set; }
        /// <summary>true=独立圆角灰底卡片条（圆角 9、细边、内缩）；false=原通栏顶部细线样式。</summary>
        public bool CardStyle;
        public TipBar()
        {
            Dock = DockStyle.Bottom;
            Height = 34;
            BackColor = Color.FromArgb(0xFB, 0xFD, 0xFD);
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            if (CardStyle)
            {
                // 圆角外四角用父容器灰底铺满，保证弧边平滑、不露矩形底色
                Color corner = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : Theme.TipBg;
                using (var b0 = new SolidBrush(corner))
                    g.FillRectangle(b0, ClientRectangle);
                var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
                using (var path = Glyph.RoundedRect(rect, Theme.RadiusControl))
                using (var b = new SolidBrush(Theme.TipBg))
                using (var p = new Pen(Theme.TipLine, 1f))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }
                var ico = Glyph.Make(GlyphKind.Bulb, Theme.Ink2, 16, 1.7f);
                g.DrawImage(ico, 15, (Height - 16) / 2f);
                ico.Dispose();
                if (!string.IsNullOrEmpty(Text))
                {
                    using (var f = Theme.F(8.8f))
                    using (var b = new SolidBrush(Theme.Ink2))
                    {
                        var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                        t.Add(Text, f, b.Col(), new RectangleF(38, 0, Width - 52, Height), StringAlignment.Near);
                        t.Flush();
                    }
                }
                base.OnPaint(e);
                return;
            }

            using (var pen = new Pen(Theme.Line2, 1))
                g.DrawLine(pen, 0, 0, Width, 0);
            var icoOld = Glyph.Make(GlyphKind.Bulb, Theme.Sub, 18, 1.6f);
            g.DrawImage(icoOld, 16, 8);
            icoOld.Dispose();
            if (!string.IsNullOrEmpty(Text))
            {
                using (var f = Theme.F(8.8f))
                using (var b = new SolidBrush(Theme.Sub))
                {
                    var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                    t.Add(Text, f, b.Col(), new RectangleF(40, 8, Width - 56, 22), StringAlignment.Near);
                    t.Flush();
                }
            }
            base.OnPaint(e);
        }
    }

    /// <summary>圆角按钮：抗锯齿自绘，半径跟随 Theme.CornerRadius（Radius=-1）。兼容 StyleButton 的颜色与 Image/Text。</summary>
    public class RoundButton : Button
    {
        public int Radius = -1;
        public int EffectiveRadius => Radius < 0 ? (StyleMode == 2 ? Theme.RadiusPanel : Theme.RadiusControl) : Radius;
        /// <summary>0=自定义配色（沿用 BackColor/FlatAppearance）；1=主按钮；2=次要按钮（v1.5.16）。</summary>
        public int StyleMode = 0;
        private bool _hover;
        private bool _pressed;
        private Color _fg = Color.Empty;
        public RoundButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 1;
            Cursor = Cursors.Hand;
        }
        public void RefreshRadius() { Invalidate(); }
        /// <summary>CI 取证：直接置悬停态（不依赖真实鼠标），用于把「悬停底色」渲染到位图上取色。</summary>
        public void DebugHover(bool on) { _hover = on; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            int r = EffectiveRadius;
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            Color bg, bc; int bs;
            _fg = ForeColor;
            if (StyleMode == 1)
            {
                // 主按钮：实底主题色，悬停/按下加深
                bg = !Enabled ? Theme.DisabledBg : (_hover || _pressed) ? Theme.TealDark : Theme.Teal;
                // v1.6.3（统一选中态）：主色实底一律带 1px 主题深色描边，与顶部导航/设置页选项卡同一套
                bc = Theme.TealDark; bs = 1;
                _fg = Enabled ? Color.White : Theme.Ink3;
            }
            else if (StyleMode == 3)
            {
                // v1.5.87 计算器「运算符」键：浅青底 + 主题深青字，悬停加深一档，按下实底白字
                if (!Enabled) { bg = Theme.DisabledBg; bc = Theme.CardLine; _fg = Theme.Ink3; }
                else if (_pressed) { bg = Theme.Teal; bc = Theme.TealDark; _fg = Color.White; }
                else if (_hover) { bg = Theme.TealLight; bc = Theme.TealDark; _fg = Theme.TealDark; }
                else { bg = Theme.TealLight; bc = Theme.TealLl; _fg = Theme.TealDark; }
                bs = 1;
            }
            else if (StyleMode == 5)
            {
                // v1.5.87 计算器「数字键」：浅色白底细边；深色抬到表头档（#2D2D2D），
                // 否则卡片底与键面同色，只剩一圈发丝边，键位分不出来
                if (!Enabled) { bg = Theme.DisabledBg; bc = Theme.CardLine; _fg = Theme.Ink3; }
                else if (_pressed) { bg = Theme.Teal; bc = Theme.TealDark; _fg = Color.White; }
                else if (_hover) { bg = Theme.TealLight; bc = Theme.TealDark; _fg = Theme.TealDark; }
                else { bg = Theme.KeyFace; bc = Theme.CardLineStrong; _fg = Theme.Ink; }
                bs = 1;
            }
            else if (StyleMode == 4)
            {
                // v1.6.0 计算器「功能键」（C / CE / ⌫ / ± / % / 记忆键）：
                // 用户指出功能键底色与其他键不一致（CE 一块发灰），现与数字键完全同一套
                // 「KeyFace 键面 + 悬停浅青 + 按下实底白字」，只靠字号区分功能键与数字键。
                if (!Enabled) { bg = Theme.DisabledBg; bc = Theme.CardLine; _fg = Theme.Ink3; }
                else if (_pressed) { bg = Theme.Teal; bc = Theme.TealDark; _fg = Color.White; }
                else if (_hover) { bg = Theme.TealLight; bc = Theme.TealDark; _fg = Theme.TealDark; }
                else { bg = Theme.KeyFace; bc = Theme.CardLineStrong; _fg = Theme.Ink; }
                bs = 1;
            }
            else if (StyleMode == 2)
            {
                // 次要按钮（v1.5.26）：与卡片 / 未选中选项卡同一套「白底 + CardLine 发丝边 + Ink 深墨字」，
                // 悬停只是极浅青底 + 加深边（同 TabButton 悬停），不再用主题色描边
                // ——用户：设置页那几个按钮要跟卡片一个样式，整体格式统一。
                if (!Enabled) { bg = Theme.DisabledBg; bc = Theme.CardLineStrong; bs = 1; _fg = Theme.Ink3; }
                // 悬停/按下走同一套「主题色色块」：悬停浅青实底，按下主题色实底白字（与主选项卡选中同一配色）
                else if (_pressed) { bg = Theme.Teal; bc = Theme.TealDark; bs = 1; _fg = Color.White; }
                else if (_hover) { bg = Theme.TealLight; bc = Theme.TealDark; bs = 1; _fg = Theme.TealDark; }
                else { bg = Theme.CardBg; bc = Theme.CardLine; bs = 1; _fg = Theme.Ink; }
            }
            else
            {
                bg = BackColor;
                if (!Enabled) bg = Theme.DisabledBg;
                else if (_hover && FlatAppearance.MouseOverBackColor != Color.Empty) bg = FlatAppearance.MouseOverBackColor;
                bc = Enabled ? FlatAppearance.BorderColor : Theme.CardLineStrong;
                bs = FlatAppearance.BorderSize;
                if (!Enabled) _fg = Theme.Ink3;
            }
            Color corner = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : bg;
            using (var b0 = new SolidBrush(corner)) g.FillRectangle(b0, ClientRectangle);
            using (var path = Glyph.RoundedRect(rect, r))
            {
                using (var bb = new SolidBrush(bg))
                    g.FillPath(bb, path);
                if (bs > 0)
                {
                    using (var p = new Pen(bc, bs))
                        g.DrawPath(p, path);
                }
            }
            DrawContent(g);
        }
        private void DrawContent(Graphics g)
        {
            bool hasImg = Image != null;
            bool hasTxt = !string.IsNullOrEmpty(Text);
            Color fg = _fg != Color.Empty ? _fg : (Enabled ? ForeColor : Theme.Ink3);
            if (hasImg && hasTxt)
            {
                const int gap = 6;
                SizeF ts = g.MeasureString(Text, Font);
                float totalW = Image.Width + gap + ts.Width;
                float x = (Width - totalW) / 2f;
                float iy = (Height - Image.Height) / 2f;
                g.DrawImage(Image, x, iy);
                using (var b = new SolidBrush(fg))
                {
                    var t = new TextLayer(g, 1f, 1f, 0f, 0f);
                    t.Add(Text, Font, b.Col(), new RectangleF(x + Image.Width + gap, 0, ts.Width + 2, Height), StringAlignment.Near);
                    t.Flush();
                }
            }
            else if (hasImg)
            {
                g.DrawImage(Image, (Width - Image.Width) / 2f, (Height - Image.Height) / 2f);
            }
            else if (hasTxt)
            {
                // v1.5.31（用户：这些字体和其他的不一样、发虚）：按钮文字从 GDI+ DrawString
                // 改成 TextRenderer（GDI+ClearType 网格对齐），与标签、表格文字同一套渲染，不再发虚
                // v1.6.3 修（用户：一排按钮文字忽高忽低）：VerticalCenter 是按「行盒」居中，
                // 行盒上下留白随字号/字重变化，9pt 与 10.5pt 摆在一起就高低差 1~2px。
                // 改成全站同一把尺——按真实字形墨迹居中（TextInk），按钮文字从此共用一条基线。
                TextInk.DrawCentered(g, Text, Font, new Rectangle(0, 0, Width, Height), fg, TextInk.Align.Center);
            }
        }
    }

    /// <summary>
    /// v1.6.3（用户：一排里的文字忽高忽低）：按真实字形墨迹垂直居中的单行文字。
    /// 原生 Label 是按「行盒」居中，行盒上下留白随字号/字重变化 —— 粗体 10.5pt 的标题会比旁边
    /// 按钮里的同号字低 1px（实测 199~210 vs 200~211）。用它就能和按钮文字落在同一行像素上。
    /// </summary>
    public class InkLabel : Control
    {
        internal TextInk.Align Align = TextInk.Align.Left;
        public int LeftPad;
        public InkLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.CardBg;
            ForeColor = Theme.Ink;
            Font = Theme.F(10.5f);
        }
        public override string Text { get { return base.Text; } set { base.Text = value; Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, ClientRectangle);
            TextInk.DrawCentered(e.Graphics, Text, Font, ClientRectangle, ForeColor, Align, LeftPad);
        }
    }

    /// <summary>
    /// v1.6.3（用户：有些直角写死了，不随主题变化）：文字标签框。
    /// 原来写法是「RoundPanel + 里面塞一个 Dock=Fill 的 InkLabel」——子控件按矩形铺自己的底色，
    /// 会把外层的圆角弧面和 1px 描边一起盖掉，看着永远是直角（不管主题是圆角还是直角）。
    /// 这里收成单控件自绘：圆角矩形 + 1px 描边 + 墨迹居中文字，半径实时读 Theme.RadiusPanel，
    /// 设置页切「直角 / 圆角」立刻跟着变；框里不再有子控件，圆角不可能被盖住。
    /// </summary>
    public class LabelChip : Control
    {
        internal TextInk.Align Align = TextInk.Align.Center;
        public int LeftPad;
        public Color FillColor = Theme.CardBg;
        public Color BorderColor = Theme.CardLine;
        public int Radius = -1;                                   // -1 = 跟随主题（面板档）
        public int EffectiveRadius => Radius < 0 ? Theme.RadiusPanel : Radius;

        public LabelChip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            ForeColor = Theme.Ink;
            Font = Theme.F(10.5f);
            TabStop = false;
        }

        public override string Text { get { return base.Text; } set { base.Text = value; Invalidate(); } }

        /// <summary>设置页切换直角/圆角后调用：半径在 OnPaint 实时读取，仅需重绘。</summary>
        public void RefreshRadius() { Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var b0 = new SolidBrush(Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : FillColor))
                g.FillRectangle(b0, ClientRectangle);

            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            int r = EffectiveRadius;
            if (r <= 0)
            {
                using (var b = new SolidBrush(FillColor))
                using (var p = new Pen(BorderColor, 1f))
                {
                    g.FillRectangle(b, rect);
                    g.DrawRectangle(p, rect.X, rect.Y, rect.Width, rect.Height);
                }
            }
            else
            {
                using (var path = Glyph.RoundedRect(rect, r))
                using (var b = new SolidBrush(FillColor))
                using (var p = new Pen(BorderColor, 1f))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }
            }

            TextInk.DrawCentered(g, Text, Font, ClientRectangle, ForeColor, Align, LeftPad);
        }
    }

    /// <summary>
    /// v1.5.31：单位换算的 ⇄ 双向切换按钮。原来是字体符号（Segoe UI Symbol 的 ⇄），
    /// 放大后笔画细、糊，且方框只能跟着字号走。改为矢量自绘：圆角方框 + 两支实心箭头，
    /// 任意尺寸都清晰，悬停走主题浅青。
    /// </summary>
    public class SwapButton : Control
    {
        private bool _hover, _pressed;
        public SwapButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Theme.CardBg;
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var b0 = new SolidBrush(Parent != null ? Parent.BackColor : Theme.CardBg)) g.FillRectangle(b0, ClientRectangle);

            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            using (var path = Glyph.RoundedRect(rect, Theme.RadiusControl))
            {
                Color bg = _pressed ? Theme.Teal : _hover ? Theme.TealLight : Theme.CardBg;
                Color bc = (_pressed || _hover) ? Theme.TealDark : Theme.CardLine;
                using (var bb = new SolidBrush(bg)) g.FillPath(bb, path);
                using (var pp = new Pen(bc, 1f)) g.DrawPath(pp, path);
            }

            Color fg = _pressed ? Color.White : (_hover ? Theme.TealDark : Theme.Teal);
            float pad = Math.Max(8f, Width * 0.16f);
            float x1 = pad, x2 = Width - pad;
            float midY = Height / 2f;
            float gap = Math.Min(11f, Height * 0.13f);
            float top = midY - gap, bot = midY + gap;
            const float headL = 9f, headW = 5.2f;
            using (var pen = new Pen(fg, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, x1, top, x2 - headL + 1.5f, top);   // 上行：→
                g.DrawLine(pen, x2, bot, x1 + headL - 1.5f, bot);   // 下行：←
            }
            using (var nb = new SolidBrush(fg))
            {
                g.FillPolygon(nb, new[] { new PointF(x2, top), new PointF(x2 - headL, top - headW), new PointF(x2 - headL, top + headW) });
                g.FillPolygon(nb, new[] { new PointF(x1, bot), new PointF(x1 + headL, bot - headW), new PointF(x1 + headL, bot + headW) });
            }
        }
    }

    /// <summary>圆角复选框：自绘圆角方框 + 对勾，半径跟随全局。</summary>
    public class RoundCheckBox : CheckBox
    {
        public int Radius = -1;
        public int EffectiveRadius => Radius < 0 ? Theme.RadiusSmall : Radius;
        public RoundCheckBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
        }
        public void RefreshRadius() { Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Color parentBg = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : BackColor;
            using (var b0 = new SolidBrush(parentBg)) g.FillRectangle(b0, ClientRectangle);
            const int box = 16;
            float by = (Height - box) / 2f;
            var boxRect = new RectangleF(2, by, box, box);
            int r = EffectiveRadius;
            Color boxBg = Checked ? Theme.Teal : Theme.CardBg;
            using (var path = Glyph.RoundedRect(boxRect, r))
            {
                using (var bb = new SolidBrush(boxBg))
                    g.FillPath(bb, path);
                using (var p = new Pen(Checked ? Theme.Teal : Theme.CardLineStrong, 1.4f))
                    g.DrawPath(p, path);
            }
            if (Checked)
            {
                using (var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, new[] {
                        new PointF(boxRect.X + 3.4f, boxRect.Y + 8.6f),
                        new PointF(boxRect.X + 6.4f, boxRect.Y + 11.6f),
                        new PointF(boxRect.X + 12.6f, boxRect.Y + 4.4f) });
            }
            if (!string.IsNullOrEmpty(Text))
            {
                // v1.5.31 fix7（用户：这行字发虚）：DrawString 走 GDI+ 抗锯齿会发灰发虚，
                // 改用与正文一致的 TextRenderer（ClearType）绘制。
                var trc = new Rectangle((int)boxRect.Right + 7, 0,
                                        Math.Max(0, Width - (int)boxRect.Right - 9), Height);
                TextRenderer.DrawText(g, Text, Font, trc, ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }

    /// <summary>圆角描边容器：包裹 TextBox/ComboBox/NumericUpDown，提供跟随全局的圆角外框（内层 BorderStyle=None 填满）。</summary>

    public class RoundFrame : Panel
    {
        public int Radius = -1;
        public Color BorderColor = Theme.CardLineStrong;
        public Color FillColor = Theme.CardBg;
        public int BorderSize = 1;
        public int EffectiveRadius => Radius < 0 ? Theme.RadiusControl : Radius;

        // v1.5.10：外壳统一负责子控件定位（文本左内边距 7、上下 1、右侧 2），
        // 下拉框右端伸到壳内右缘、由 ComboCap 盖住系统灰底箭头块并改画细箭头。
        public const int FieldH = 30;
        public const int CapW = 26;
        public const int TextInset = 8;
        private Control _field;
        private bool _isCombo;
        private ComboCap _cap;

        public void AttachField(Control field, bool isCombo)
        {
            _field = field;
            _isCombo = isCombo;
            if (isCombo)
            {
                var cb = (ComboBox)field;
                // v1.5.16：弹出列表的选中高亮是系统蓝（不跟主题）。改成自绘项目，
                // 选中项用 Theme.Teal 实底 + 白字，与标签选中态、按钮同一套语言。
                if (cb.DrawMode == DrawMode.Normal)
                {
                    cb.DrawMode = DrawMode.OwnerDrawFixed;
                    if (cb.ItemHeight < 20) cb.ItemHeight = 22;
                    cb.DrawItem += DrawComboItem;
                }
                _cap = new ComboCap(cb);
                Controls.Add(_cap);
                Controls.SetChildIndex(_cap, 0);   // 盖在原生控件之上
            }
            DoLayout();
        }

        /// <summary>自绘下拉项目：选中态跟随主题色（v1.5.16）。</summary>
        private static void DrawComboItem(object sender, DrawItemEventArgs e)
        {
            var cb = sender as ComboBox;
            if (cb == null) return;
            bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var bgB = new SolidBrush(sel ? Theme.Teal : Theme.CardBg))
                e.Graphics.FillRectangle(bgB, e.Bounds);
            string txt = e.Index >= 0 && e.Index < cb.Items.Count ? cb.GetItemText(cb.Items[e.Index]) : cb.Text;
            if (string.IsNullOrEmpty(txt)) return;
            var r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(4, e.Bounds.Width - 10), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, txt, cb.Font, r, sel ? Color.White : Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private void DoLayout()
        {
            if (_field == null) return;
            int innerH = Math.Max(1, Height - 2);
            int left = _isCombo ? 4 : TextInset;
            int w = Math.Max(1, Width - left - 2);
            if (_isCombo)
            {
                _field.SetBounds(left, 1, w, innerH);   // 右侧延伸到壳边缘，箭头块由 ComboCap 覆盖
            }
            else if (_field is PlainBox)
            {
                // v1.5.49：自绘输入框占满壳内高，纵向居中由控件按字体行自己算（不再靠外壳猜顶部偏移）
                _field.SetBounds(left, 1, w, innerH);
            }
            else
            {
                // v1.5.12：输入框位置写死 —— 顶部内缩 FieldTextTop(4)、盒高 = 壳内高 - 3。
                // 单行 TextBox 的字是贴着客户区顶边画的（不随盒高垂直居中），所以“文字在壳里居中”
                // 只能靠固定控件顶边实现：字形顶部 = 控件顶 + 5px（11pt/96DPI 实测），
                // 顶边 4 → 字形墨迹中心正好落在壳中线上。
                // 原来用 _field.Height 算居中：该值受 BorderStyle/DPI/重排时机影响（可能是 20、22、30），
                // 同一版里有的行居中、有的行贴顶（用户截图 L/W/H 三行数字明显偏高就是这么来的）。
                // v1.5.36（用户：数字上下方向也没居中）：不再写死顶边 4px，
                // 按当前字号实测行高把输入框摆到壳里正中，15pt 大数字和 11pt 小数字都能居中（已实测 8/7px 均匀）。
                int th = TextRenderer.MeasureText("国0", _field.Font).Height;
                if (th <= 0) th = _field.Font.Height;
                if (th > innerH - 2) th = Math.Max(1, innerH - 2);
                int top = Math.Max(1, (innerH - th) / 2 - 2);
                _field.SetBounds(left, top, w, th);
            }
            if (_cap != null)
                _cap.SetBounds(1, 1, Math.Max(1, Width - 2), innerH);   // v1.5.13：整框覆盖，自绘文字+箭头
            }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            DoLayout();
        }
        public RoundFrame()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            SyncPadding();
        }
        /// <summary>
        /// 圆角态左右内缩 2px，确保子控件矩形角落在圆角弧内不穿帮；上下仅内缩 1px。
        /// 原因：ComboBox 最小高度≈PreferredHeight（10.5pt 字体在 96DPI 下为 28），
        /// 若上下各缩 2，frame 高 30 时可用高度仅 26，ComboBox 被系统钳制回 28 并向下溢出，
        /// 其 HWND 白底会盖住 frame 底边（真机/CI 均见底边直线段缺失）。上下各 1 时可用 28=prefH，
        /// 且水平内缩 2 已让控件角点落在 r=4 圆角弧内，不会穿帮。直角态四边 1px 贴近原生。
        /// </summary>
        private void SyncPadding()
        {
            int r = EffectiveRadius;
            int px = r >= 3 ? 2 : 1;
            Padding = new Padding(px, 1, px, 1);
        }
        public void RefreshRadius() { SyncPadding(); DoLayout(); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Color corner = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : FillColor;
            using (var b0 = new SolidBrush(corner)) g.FillRectangle(b0, ClientRectangle);
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            int r = EffectiveRadius;
            using (var b = new SolidBrush(FillColor))
            {
                if (r <= 0) g.FillRectangle(b, rect);
                else using (var fillPath = Glyph.RoundedRect(rect, r)) g.FillPath(b, fillPath);
            }
            PaintFieldBorder(g);
            base.OnPaint(e);
        }

        /// <summary>
        /// v1.5.11：单独暴露边框绘制。子控件（ComboCap、原生 ComboBox）会盖住本壳的右边框与右侧两个 R 角，
        /// 由它们在自绘完成后再调用本方法补画一遍边框，接缝处就不会"缺一块"。
        /// </summary>
        public void PaintFieldBorder(Graphics g)
        {
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
            int r = EffectiveRadius;
            var oldSmooth = g.SmoothingMode; var oldPix = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var p = new Pen(BorderColor, BorderSize))
            {
                if (r <= 0) g.DrawRectangle(p, rect.X, rect.Y, rect.Width, rect.Height);
                else using (var path = Glyph.RoundedRect(rect, r)) g.DrawPath(p, path);
            }
            g.SmoothingMode = oldSmooth; g.PixelOffsetMode = oldPix;
        }
    }

    /// <summary>
    /// v1.5.30：自绘输入域统一用它——「无系统蓝选区」的单行输入框。
    /// WinForms 单行 TextBox 的选区底色取自系统 Highlight，程序无法更改（Win32 限制），
    /// 与「主题色是唯一高亮」的规范冲突：一旦拖选/双击选词，就出现主题色 + 系统蓝两种填充。
    /// 这里直接禁用原生选区（拖选 / 双击 / Ctrl+A / Shift+方向 均不产生选区），
    /// 由「进入输入域后首键覆盖」承担原来“全选再输入”的习惯，编辑态只保留主题色一种填充。
    /// </summary>
    /// <summary>
    /// v1.5.35（用户：确实需要「只复制中间几位」，但选中不能出现系统蓝）：
    /// 单行 TextBox 的原生选区色是系统 Highlight，改不了；所以原生选区一次都不产生，
    /// 选区改成「自己记 + 自己画」——鼠标拖选 / Shift+方向键 / Ctrl+A 更新的是 _selStart.._selEnd，
    /// 用 EM_SETSEL 只移动插入符（不选中任何字符），再用主题青+白字把选区画在上面。
    /// 复制：右键点一下（有选区复制选区，没有就复制整值），Ctrl+C 同理。
    /// </summary>
    /// <summary>
    /// 全站唯一的输入框。v1.5.46 按 Arous 的做法整套重做，之前堆的自绘/拦截全部删掉：
    /// 1) 文字永远由控件自己画一次，我不重绘文字——所以不会发糊、不会跳位；
    /// 2) 选中只是淡淡一层主题色底，字色不变、高度贴字形（就是 Arous 设置页那个数值框的观感）；
    /// 3) 系统蓝的根治办法只有一条：画之前先把原生选区收成折叠插入符，系统那层就没东西可画；
    /// 4) 占位提示交回系统 cue banner，跟着文字基线走，不再盖一层自绘。
    /// </summary>
    /// <summary>
    /// v1.5.34（用户：整个软件所有下拉框都要能用鼠标滚轮切换）：
    /// WinForms 的 WM_MOUSEWHEEL 只发给有焦点的控件，滚到别的下拉框上没反应。
    /// 这里装一个全局消息过滤器：滚轮落在哪个下拉框上，就直接让它的选中项上一个/下一个，
    /// 并把消息吞掉（避免连带滚动外层滚动条）。展开着的下拉列表交给系统原生滚动。
    /// </summary>
    public class ComboWheelFilter : IMessageFilter
    {
        private static System.Collections.Generic.IEnumerable<Control> Walk(Control c)
        {
            foreach (Control ch in c.Controls)
            {
                yield return ch;
                foreach (var g in Walk(ch)) yield return g;
            }
        }

        // 按屏幕坐标在窗体内找最贴合的可见下拉框（比 WindowFromPoint 稳，缩放/自绘壳都不影响）
        private static ComboBox HitCombo(Point screen)
        {
            ComboBox best = null;
            int bestArea = int.MaxValue;
            foreach (Form f in Application.OpenForms)
            {
                if (f == null || !f.Visible) continue;
                foreach (var c in Walk(f))
                {
                    var cb = c as ComboBox;
                    if (cb == null || !cb.Visible || !cb.Enabled || cb.DroppedDown || cb.Items.Count <= 1) continue;
                    var r = cb.RectangleToScreen(cb.ClientRectangle);
                    if (!r.Contains(screen)) continue;
                    int area = r.Width * r.Height;
                    if (area < bestArea) { bestArea = area; best = cb; }
                }
            }
            return best;
        }

        public bool PreFilterMessage(ref Message m)
        {
            const int WM_MOUSEWHEEL = 0x020A;
            if (m.Msg != WM_MOUSEWHEEL) return false;
            try
            {
                // 滚轮消息的 lParam 自带「鼠标所在的屏幕坐标」，比 Cursor.Position 可靠
                int lp = m.LParam.ToInt32();
                var pt = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
                if (pt.X == 0 && pt.Y == 0) pt = Cursor.Position;
                var cb = HitCombo(pt);
                if (cb == null) return false;
                int delta = (short)((long)m.WParam >> 16);
                int idx = cb.SelectedIndex + (delta > 0 ? -1 : 1);   // 上滚=上一个，下滚=下一个
                if (idx < 0) idx = 0;
                if (idx > cb.Items.Count - 1) idx = cb.Items.Count - 1;
                if (idx != cb.SelectedIndex)
                {
                    cb.SelectedIndex = idx;
                    cb.Invalidate();
                }
                return true;
            }
            catch { return false; }
        }
    }

    /// <summary>递归把页面内所有 TextBox/ComboBox/NumericUpDown 就地包进圆角 RoundFrame（绝对定位与 Dock 均支持）。</summary>
    public static class RoundInputs
    {
        public static void Apply(Control root)
        {
            if (root == null) return;
            var list = new System.Collections.Generic.List<Control>();
            Collect(root, list);
            foreach (var c in list) Wrap(c);
        }

        private static void Collect(Control c, System.Collections.Generic.List<Control> list)
        {
            if (c == null) return;
            if (c is RoundFrame) return;                              // 已包裹，内部不再处理
            if (c is ComboCap) return;
            if (c.GetType().Name == "NominalField") return;           // 公称尺寸自绘控件内部编辑框有精确基线，跳过
            if (c is PlainBox || c is TextBox || c is ComboBox || c is NumericUpDown) { list.Add(c); return; }
            foreach (Control ch in c.Controls) Collect(ch, list);
        }

        /// <summary>按给定矩形直接建壳（质量页等需要精确网格的行用它，避免"按中心补齐"造成 2px 漂移）。</summary>
        /// <summary>下拉框的系统最小高度（字号越大越高），壳高不足时按它抬壳，避免 HWND 压掉外框底边。</summary>
        private static int NeedH(Control c, int designH)
        {
            int h = Math.Max(designH, RoundFrame.FieldH);
            var cb = c as ComboBox;
            if (cb != null)
            {
                try { if (cb.PreferredHeight + 2 > h) h = cb.PreferredHeight + 2; } catch { }
            }
            return h;
        }

        public static RoundFrame WrapField(Control c, Rectangle rect)
        {
            var frame = new RoundFrame
            {
                Location = rect.Location,
                Size = new Size(rect.Width, NeedH(c, rect.Height))
            };
            Prepare(c);
            frame.Controls.Add(c);
            frame.AttachField(c, c is ComboBox);
            return frame;
        }

        private static void Prepare(Control c)
        {
            c.Dock = DockStyle.None;
            c.Margin = new Padding(0);
            if (c is PlainBox) { }
            else if (c is TextBox tb) tb.BorderStyle = BorderStyle.None;
            else if (c is NumericUpDown nud) nud.BorderStyle = BorderStyle.None;
            var cb = c as ComboBox;
            if (cb != null)
            {
                cb.FlatStyle = FlatStyle.Flat;
                cb.IntegralHeight = false;      // 不解除则 Height 被 ItemHeight 压回 ~24
                // v1.5.31 fix7：撤销 FlatCombo（ItemHeight=24 会把 ComboBox 首选高度撑大，
                // 导致外壳 NeedH 变高、底边被裁，出现「下拉框底部分界缺失」）。
                // 列表项自绘仍由 AttachField → DrawComboItem 负责（选中项主题青，无系统蓝）。
            }
        }

        private static void Wrap(Control c)
        {
            try
            {
                if (c.Parent == null || c.Parent is RoundFrame) return;
                var parent = c.Parent;
                int idx = parent.Controls.GetChildIndex(c);
                // 先记录原停靠方式，再 Prepare（Prepare 会把 Dock 置 None，否则所有控件都会被当成绝对定位）
                var originalDock = c.Dock;
                var originalBounds = c.Bounds;
                Prepare(c);

                int stdH = RoundFrame.FieldH;
                bool absolute = originalDock == DockStyle.None;
                RoundFrame frame;
                if (absolute)
                {
                    // 绝对定位：保持设计 Top（控件高度可能被系统压到 23~28），壳高统一 30
                    frame = WrapField(c, new Rectangle(originalBounds.X, originalBounds.Y, originalBounds.Width, Math.Max(originalBounds.Height, stdH)));
                }
                else
                {
                    var dock = originalDock;
                    frame = new RoundFrame
                    {
                        Dock = dock,
                        Anchor = c.Anchor,
                        Margin = c.Margin,
                        Size = new Size(c.Width, NeedH(c, Math.Max(c.Height, stdH)))
                    };
                    frame.Controls.Add(c);
                    frame.AttachField(c, c is ComboBox);
                }

                parent.Controls.Remove(c);
                parent.Controls.Add(frame);
                parent.Controls.SetChildIndex(frame, idx);
            }
            catch { }
        }
    }

    /// <summary>
    /// 文字墨迹测量（v1.5.15）：GDI 的 TextRenderer 只能给出「行盒高度」（含上下行距），
    /// 拿它做居中对小写字（mm / cm）会天然偏低 1–2px，这就是「单位框的字一直没上下居中」的根因。
    /// 这里把字符串画进一张临时位图，扫描真实墨迹的上下边界并缓存，按墨迹几何居中——
    /// 每根字符串都在自己的盒子里像素级居中，不再受字体上下行距影响。
    /// </summary>
    internal static class TextInk
    {
        internal struct Box
        {
            public int Top;     // 墨迹相对「给定盒高矩形顶部」的偏移
            public int Height;  // 墨迹高度
        }

        private static readonly System.Collections.Generic.Dictionary<string, Box> _cache =
            new System.Collections.Generic.Dictionary<string, Box>();

        /// <summary>
        /// 在「与真实绘制完全相同的矩形高度 + 相同 flags」下量墨迹位置。
        /// 必须带 boxH：TextRenderer 往矩形里绘制时会插入自己的上下内边距，
        /// 只有同高矩形、同 flags 量出来的偏移才与真实绘制一致（否则会整体偏移几个像素、被底部裁掉）。
        /// </summary>
        /// <summary>
        /// v1.5.38（用户：多处文字上下方向没有居中）：TextRenderer 的 VerticalCenter 是按「行盒」居中，
        /// 行盒上下留白不等（CJK 与西文、数字各不同），落到像素上就整体偏 1~3px。
        /// 这里统一改成「按墨迹居中」：先量真实墨迹，再把绘制起点压到 (盒高 - 墨迹高)/2 上。
        /// </summary>
        public enum Align { Left, Center, Right }

        /// <summary>
        /// v1.5.39：在「带缩放/平移变换」的画布上按真实字形墨迹居中（TextRenderer 不吃变换，这里走字形路径）。
        /// 结果卡、矩阵这些父容器整体缩放的地方必须用这个，否则行盒居中永远差 1~3px。
        /// </summary>
        public static void DrawInkPath(Graphics g, string text, Font f, Color color, RectangleF rect,
                                       Align align = Align.Center, float leftPad = 0f)
        {
            if (string.IsNullOrEmpty(text) || rect.Width <= 0 || rect.Height <= 0) return;
            float px = f.Unit == GraphicsUnit.Pixel ? f.Size : f.SizeInPoints * 96f / 72f;
            float lineH = px * 1.22f;
            var lines = text.Split('\n');
            using (var path = new GraphicsPath())
            {
                for (int i = 0; i < lines.Length; i++)
                    path.AddString(lines[i], f.FontFamily, (int)f.Style, px,
                                   new PointF(0, i * lineH), StringFormat.GenericTypographic);
                var bb = path.GetBounds();
                float x = align == Align.Center ? rect.X + (rect.Width - bb.Width) / 2f - bb.X
                        : align == Align.Right ? rect.Right - bb.Right
                        : rect.X + leftPad - bb.X;
                float y = rect.Y + (rect.Height - bb.Height) / 2f - bb.Y;
                using (var m = new Matrix(1, 0, 0, 1, x, y))
                    path.Transform(m);
                using (var b = new SolidBrush(color))
                    g.FillPath(b, path);
            }
        }

        public static void DrawCentered(Graphics g, string text, Font f, Rectangle rect, Color color,
                                        Align align = Align.Center, int leftPad = 0, int rightPad = 0)
        {
            if (string.IsNullOrEmpty(text) || rect.Height <= 0) return;
            // v1.5.39 关键（用户：滚动后列表里的规格全没了）：TextRenderer 走的是 GDI，**不吃 Graphics 的变换**。
            // 滚动列表是 g.TranslateTransform(0,-scroll) 画的——图元（图标/线）跟着滚，文字却按未滚动坐标画到视野外，
            // 于是「有图标、没文字」。这里按当前变换把矩形换算过去：纯平移直接挪矩形（保持清晰），
            // 带缩放的交回字形路径（见 DrawInkPath）。
            var m = g.Transform;
            float sx = m.Elements[0], sy = m.Elements[3], shx = m.Elements[1], shy = m.Elements[2];
            bool pureShift = Math.Abs(sx - 1f) < 0.001f && Math.Abs(sy - 1f) < 0.001f &&
                             Math.Abs(shx) < 0.001f && Math.Abs(shy) < 0.001f;
            if (!pureShift)
            {
                DrawInkPath(g, text, f, color, new RectangleF(rect.X + leftPad, rect.Y,
                    Math.Max(8, rect.Width - leftPad - rightPad), rect.Height), align);
                return;
            }

            int dx = (int)Math.Round(m.Elements[4]), dy = (int)Math.Round(m.Elements[5]);
            var ik = Measure(text, f, rect.Height);
            int ty = rect.Y + (int)Math.Round((rect.Height - ik.Height) / 2.0) - ik.Top + dy;
            // 绘制矩形的「高度」必须和测量时用的高度一致，否则 TextRenderer 按新高度重排版，居中会恒定偏 1~2px
            var r = new Rectangle(rect.X + leftPad + dx, ty,
                                  Math.Max(8, rect.Width - leftPad - rightPad), rect.Height);
            TextRenderer.DrawText(g, text, f, r, color,
                (align == Align.Center ? TextFormatFlags.HorizontalCenter
                 : align == Align.Right ? TextFormatFlags.Right : TextFormatFlags.Left) |
                TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        public static Box Measure(string text, Font f, int boxH)
        {
            if (string.IsNullOrEmpty(text) || boxH <= 0) return new Box { Top = 0, Height = 0 };
            string key = text + "|" + f.FontFamily.Name + "|" + f.SizeInPoints.ToString("0.##") + "|" + (int)f.Style + "|" + boxH;
            Box b;
            if (_cache.TryGetValue(key, out b)) return b;

            int w = Math.Max(16, TextRenderer.MeasureText(text, f).Width + 20);
            using (var bmp = new Bitmap(w, boxH + 8))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    // 固定白底黑字测墨迹：与主题无关，深色/浅色同一套垂直居中结果
                    g.Clear(Color.White);
                    TextRenderer.DrawText(g, text, f, new Rectangle(0, 0, w, boxH), Color.Black,
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding |
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }
                int first = -1, last = -1;
                for (int y = 0; y < boxH; y++)
                {
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        var c = bmp.GetPixel(x, y);
                        if (c.R < 160 && c.G < 160 && c.B < 160)
                        {
                            if (first < 0) first = y;
                            last = y;
                            break;
                        }
                    }
                }
                if (first < 0) { first = 0; last = boxH - 1; }
                b = new Box { Top = first, Height = last - first + 1 };
            }
            _cache[key] = b;
            return b;
        }
    }

    public class ComboCap : Control
    {
        private readonly ComboBox _cb;
        private bool _hover;
        private bool _down;
        /// <summary>右侧留给箭头的宽度（文字区右缘 = Width - CapTextRight）。</summary>
        private const int CapTextRight = 26;

        public ComboCap(ComboBox cb)
        {
            _cb = cb;
            Cursor = Cursors.Hand;
            BackColor = Theme.CardBg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            if (cb != null)
            {
                cb.EnabledChanged += (s, e) => Invalidate();
                cb.SelectedIndexChanged += (s, e) => Invalidate();   // 选中项变化→重画自绘文字
                cb.TextChanged += (s, e) => Invalidate();
                cb.DropDown += (s, e) => { _down = true; Invalidate(); };
                cb.DropDownClosed += (s, e) => { _down = false; Invalidate(); };
                // v1.5.38（用户：多处下拉框异常）：键盘 F4 / Alt+↓ 仍会把系统下拉拉出来（带系统蓝边、字发虚），
                // 这里把这几类按键吃掉，统一改弹自绘卡片。
                cb.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.F4 || (e.Alt && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)))
                    {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        CardDropDown.Toggle(cb, Parent != null ? Parent.Width : cb.Width);
                    }
                };
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            bool en = _cb != null && _cb.Enabled;
            using (var b = new SolidBrush(_hover && en ? Theme.HoverFill : Theme.CardBg))
                g.FillRectangle(b, ClientRectangle);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            // v1.5.13：盖子改为覆盖整个下拉框（不再只盖箭头），选中项文字由这里自绘，
            // 从而能精确垂直居中——原生 ComboBox 的字是系统画的，固定偏上 1–3px，改布局无法纠正。
            string sel = _cb == null ? "" : (_cb.GetItemText(_cb.SelectedItem) ?? "");
            if (sel.Length == 0 && _cb != null) sel = _cb.Text;
            if (sel.Length > 0)
            {
                Color tf = en ? Theme.Ink : Theme.CardLineStrong;
                // v1.5.15：按「墨迹上下边界」居中（不是按行盒）。mm/cm 这类小写字若按行盒居中会偏低 1–2px，
                // 这正是用户反复反馈“单位文字没有上下居中”的根因；这里用实测墨迹把每条字符串钉在盒子正中。
                var ik = TextInk.Measure(sel, _cb.Font, Height);
                int ty = (Height - ik.Height) / 2 - ik.Top;
                // 矩形高度必须与测量时一致（TextRenderer 会按矩形高度加压、且会裁剪），
                // 否则实测偏移对不上、小写字的下伸部（g 的尾巴）会被切掉。
                var tr = new Rectangle(14, ty, Math.Max(6, Width - CapTextRight - 6), Height);
                TextRenderer.DrawText(g, sel, _cb.Font, tr, tf,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                    TextFormatFlags.EndEllipsis);
            }

            float cx = Width - 13f + 0.5f;
            float cy = Height / 2f + 0.5f;
            Color c = !en ? Theme.CardLineStrong : (_hover || _down ? Theme.TealDark : Theme.Ink3);
            using (var p = new Pen(c, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[]
                {
                    new PointF(cx - 3.5f, cy - 1.8f),
                    new PointF(cx, cy + 1.8f),
                    new PointF(cx + 3.5f, cy - 1.8f)
                });

            // v1.5.11：本控件压在圆角外壳右端，白底会把外壳右边框和右侧两个 R 角盖掉，
            // 这里用外壳的同一几何在本控件坐标系里补画一遍（不做变换，靠控件自身裁剪），
            // 右侧圆角就不会"断口、中间缺一块"。
            var rf = Parent as RoundFrame;
            if (rf != null && rf.Width > 0 && rf.Height > 0)
            {
                float fx = -Left, fy = -Top;
                var frect = new RectangleF(fx + 0.5f, fy + 0.5f,
                                           Math.Max(0, rf.Width - 1), Math.Max(0, rf.Height - 1));
                int fr = rf.EffectiveRadius;
                using (var pen = new Pen(rf.BorderColor, Math.Max(1, rf.BorderSize)))
                {
                    if (fr <= 0)
                    {
                        g.DrawLine(pen, fx + rf.Width - 0.5f, fy + 1, fx + rf.Width - 0.5f, fy + rf.Height - 1);
                    }
                    else
                    {
                        using (var path = Glyph.RoundedRect(frect, fr))
                            g.DrawPath(pen, path);
                    }
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_cb == null || !_cb.Enabled) return;
            _cb.Focus();
            // v1.5.36（用户：下拉要有卡片感、去掉系统蓝边）：改弹自绘卡片面板，不再用系统下拉窗
            CardDropDown.Toggle(_cb, Parent != null ? Parent.Width : Width);
        }
    }
}
