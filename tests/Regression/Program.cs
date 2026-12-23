using System;
using System.Linq;
using Toolbox;

// ============================================================================
// 工具箱 数据回归（纯 net8.0，不依赖 WinForms）
// 覆盖：GB/T 1800.1 公差/配合、10 大类螺纹 432 条 + 47 牙套、48 材料、质量默认值。
// 运行：dotnet run -c Release   （CI: windows-latest 与本地均可）
// 退出码 0 = 全部通过；1 = 有失败。
// ============================================================================
internal static class Regression
{
    private static int _pass, _fail;

    private static void Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        // ---------------- 公差 / 配合（GB/T 1800.1-2020） ----------------
        var h6_100 = Tol.CalcBand(false, "h", 6, 100);
        EqI("Φ100 h6 IT=22", h6_100.IT, 22);
        EqI("Φ100 h6 es=0", h6_100.Upper, 0);
        EqI("Φ100 h6 ei=-22", h6_100.Lower, -22);

        var H7_100 = Tol.CalcBand(true, "H", 7, 100);
        EqI("Φ100 H7 IT=35", H7_100.IT, 35);
        EqI("Φ100 H7 ES=+35", H7_100.Upper, 35);
        EqI("Φ100 H7 EI=0", H7_100.Lower, 0);

        var f6_100 = Tol.CalcBand(false, "f", 6, 100);
        EqI("Φ100 f6 es=-36", f6_100.Upper, -36);
        EqI("Φ100 f6 ei=-58", f6_100.Lower, -58);

        var u6_35 = Tol.CalcBand(false, "u", 6, 35);
        EqI("Φ35 u6 es=+76", u6_35.Upper, 76);
        EqI("Φ35 u6 ei=+60", u6_35.Lower, 60);

        var zc7_35 = Tol.CalcBand(false, "zc", 7, 35);
        EqI("Φ35 zc7 es=+299", zc7_35.Upper, 299);
        EqI("Φ35 zc7 ei=+274", zc7_35.Lower, 274);

        EqI("Φ40 e7 es=-50", Tol.CalcBand(false, "e", 7, 40).Upper, -50);
        var d7_40 = Tol.CalcBand(false, "d", 7, 40);
        EqI("Φ40 d7 es=-80", d7_40.Upper, -80);
        EqI("Φ40 d7 ei=-105", d7_40.Lower, -105);
        var f7_40 = Tol.CalcBand(false, "f", 7, 40);
        EqI("Φ40 f7 es=-25", f7_40.Upper, -25);
        EqI("Φ40 f7 ei=-50", f7_40.Lower, -50);
        var g7_40 = Tol.CalcBand(false, "g", 7, 40);
        EqI("Φ40 g7 es=-9", g7_40.Upper, -9);
        EqI("Φ40 g7 ei=-34", g7_40.Lower, -34);

        // 30–40 尺寸段（nominal=35）轴基本偏差 ei（j 之后字母的下偏差）
        int[] ei35 = { 60, 68, 80, 94, 112, 148, 200, 274 };
        string[] letters = { "u", "v", "x", "y", "z", "za", "zb", "zc" };
        for (int i = 0; i < letters.Length; i++)
            EqI($"Φ35 {letters[i]} 基本偏差 ei={ei35[i]}", Tol.CalcBand(false, letters[i], 6, 35).Lower, ei35[i]);

        // 小尺寸段不外推：v/y @10 不可用
        Check("v@10 Available=false（不外推）", !Tol.CalcBand(false, "v", 6, 10).Available);
        Check("y@10 Available=false（不外推）", !Tol.CalcBand(false, "y", 6, 10).Available);

        var fitClear = Tol.CalcFit("H", 7, "f", 6, 100);
        Check("H7/f6@100 为间隙配合", fitClear.Kind == "间隙配合");
        EqI("H7/f6 最大间隙 +93μm", fitClear.MaxClear, 93);
        EqI("H7/f6 最小间隙 +36μm", fitClear.MinClear, 36);

        var fitInterf = Tol.CalcFit("H", 7, "u", 6, 35);
        Check("H7/u6@35 为过盈配合", fitInterf.Kind == "过盈配合");
        EqI("H7/u6 最大过盈 76μm", fitInterf.MaxInterf, 76);
        EqI("H7/u6 最小过盈 35μm", fitInterf.MinInterf, 35);

        // ---------------- 螺纹（10 大类 432 条 + 牙套 62） ----------------
        int[] catCounts = { 99, 62, 29, 45, 77, 0, 26, 32, 11, 51 };
        int total = 0;
        for (int i = 0; i < ThreadData.Categories.Count; i++)
        {
            int c = ThreadData.Build(ThreadData.Categories[i]).Count;
            total += c;
            EqI($"螺纹类[{i + 1}] {ThreadData.Categories[i].Split(' ')[0]} 条数={catCounts[i]}", c, catCounts[i]);
        }
        EqI("螺纹 Build 合计 432 条", total, 432);
        EqI("钢丝螺套 Inserts 66 条", ThreadData.Inserts().Count, 66);
        var spark = ThreadData.Inserts().FindAll(r => r.Type == "火花塞");
        EqI("火花塞螺套 4 条", spark.Count, 4);
        var m14s = spark.Find(r => r.Designation == "M14×1.25");
        Check("M14×1.25 火花塞螺套存在", m14s != null);
        if (m14s != null) Eq("M14×1.25 钻头 14.3", m14s.Drill, 14.3);

        var m1 = FindExact(ThreadData.Categories[0], "M1×0.25");
        Check("M1×0.25 存在", m1 != null);
        if (m1 != null)
        {
            Eq("M1×0.25 中径 D2=0.838", m1.PitchDia ?? -1, 0.838);
            Eq("M1×0.25 小径 D1=0.729", m1.Minor ?? -1, 0.729);
            Eq("M1×0.25 推荐钻头 0.75", m1.DrillStd ?? -1, 0.75);
            EqI("M1×0.25 Profile=0（60°）", m1.Profile, 0);
        }

        var m39 = FindExact(ThreadData.Categories[0], "M39×3");
        Check("M39×3 存在（大规格细牙）", m39 != null);

        var g12 = FindExact(ThreadData.Categories[3], "G1/2");
        Check("G1/2 存在", g12 != null);
        if (g12 != null)
        {
            Eq("G1/2 D2=19.793", g12.PitchDia ?? -1, 19.793);
            Eq("G1/2 D1=18.631", g12.Minor ?? -1, 18.631);
            Eq("G1/2 推荐钻头 19.00", g12.DrillStd ?? -1, 19.00);
            EqI("G1/2 Profile=1（55°）", g12.Profile, 1);
        }

        var pt2 = FindExact(ThreadData.Categories[3], "PT2");
        Check("PT2 存在", pt2 != null);
        if (pt2 != null)
        {
            Eq("PT2 标准钻 55.5", pt2.DrillStd ?? -1, 55.5);
            Eq("PT2 铰孔预钻 TapMin=54.9", pt2.TapMin ?? -1, 54.9);
            Eq("PT2 标准攻牙钻 TapMax=55.5", pt2.TapMax ?? -1, 55.5);
        }

        var r12 = FindExact(ThreadData.Categories[3], "R1/2");
        Check("R1/2 存在（PS1/2-14）", r12 != null);
        if (r12 != null)
        {
            Eq("R1/2 标准钻 18.60", r12.DrillStd ?? -1, 18.60);
            Eq("R1/2 TapMin=18.489", r12.TapMin ?? -1, 18.489);
            Eq("R1/2 TapMax=18.773", r12.TapMax ?? -1, 18.773);
        }

        var r2 = FindExact(ThreadData.Categories[3], "R2");
        Check("R2 存在（PS2-11）", r2 != null);
        if (r2 != null)
        {
            Eq("R2 标准钻 56.50", r2.DrillStd ?? -1, 56.50);
            Eq("R2 TapMin=56.475", r2.TapMin ?? -1, 56.475);
            Eq("R2 TapMax=56.837", r2.TapMax ?? -1, 56.837);
        }

        var npt12 = FindExact(ThreadData.Categories[3], "1/2-14 NPT");
        Check("1/2-14 NPT 存在", npt12 != null);
        if (npt12 != null)
        {
            Eq("1/2-14 NPT D2=19.772", npt12.PitchDia ?? -1, 19.772);
            Eq("1/2-14 NPT D1=18.594", npt12.Minor ?? -1, 18.594);
            Eq("1/2-14 NPT 标准钻 18.26", npt12.DrillStd ?? -1, 18.26);
        }

        var npt2 = FindExact(ThreadData.Categories[3], "2-11-1/2 NPT");
        Check("2-11-1/2 NPT 存在（精确匹配，排除 1-1/2）", npt2 != null);
        if (npt2 != null)
        {
            Eq("2-11-1/2 NPT D2=58.323", npt2.PitchDia ?? -1, 58.323);
            Eq("2-11-1/2 NPT D1=56.888", npt2.Minor ?? -1, 56.888);
            Eq("2-11-1/2 NPT 标准钻 56.36", npt2.DrillStd ?? -1, 56.36);
        }

        // ---------------- 材料 / 质量默认值 ----------------
        EqI("材料库 48 项", MaterialData.All.Count, 48);
        Eq("碳素钢（Q235/45#）密度 7.85", MaterialData.DensityOf("碳素钢（Q235/45#）"), 7.85);
        Eq("黄铜 H62 密度 8.50", MaterialData.DensityOf("黄铜 H62"), 8.50);

        // 168×100×60 mm 长方体：体积 1008 cm³；7.85 g/cm³ → 7.9128 kg；8.50 元/kg → 67.2588 元
        double volCm3 = 168 * 100 * 60 / 1000.0;
        Eq("168×100×60 体积=1008 cm³", volCm3, 1008.0, 1e-6);
        double kg = volCm3 * 7.85 / 1000.0;
        Eq("默认质量=7.9128 kg", kg, 7.9128, 1e-4);
        double yuan = kg * 8.50;
        Eq("默认金额=67.2588 元", yuan, 67.2588, 1e-3);

        // ---------------- 结果卡复制文本（v1.5.89，用户：下在前、上在后，0 写 −0） ----------------
        Check("copy 极限偏差 Φ8 −0.005+0.001", Tol.CopyLimitText(8, 1, -5) == "Φ8 −0.005+0.001", Tol.CopyLimitText(8, 1, -5));
        Check("copy 极限偏差 Φ9 H6 −0+0.009", Tol.CopyLimitText(9, 9, 0) == "Φ9 −0+0.009", Tol.CopyLimitText(9, 9, 0));
        Check("copy 极限偏差 Φ100 H7 −0+0.035", Tol.CopyLimitText(100, 35, 0) == "Φ100 −0+0.035", Tol.CopyLimitText(100, 35, 0));
        Check("copy 极限偏差 Φ9 f6 −0.022−0.013", Tol.CopyLimitText(9, -13, -22) == "Φ9 −0.022−0.013", Tol.CopyLimitText(9, -13, -22));
        Check("copy 配合 9 +0.013+0.037（小值在前）", Tol.CopyFitText(9, 37, 13) == "9 +0.013+0.037", Tol.CopyFitText(9, 37, 13));
        Check("copy 配合过盈 −0.041−0.022", Tol.CopyFitText(9, -41, -22) == "9 −0.041−0.022", Tol.CopyFitText(9, -41, -22));

        // ---------------- 计算器内核（v1.5.87） ----------------
        var c1 = new CalcEngine();
        c1.Digit("1"); c1.Op('+'); c1.Digit("2"); c1.Op('+'); c1.Digit("3"); c1.Equals();
        Check("calc 链式 1+2+3=6", CalcEngine.N(c1.Value) == "6", c1.Value.ToString());

        var c2 = new CalcEngine();
        c2.Digit("5"); c2.Op('+'); c2.Digit("3"); c2.Equals(); c2.Equals();
        Check("calc 连按 = 重复运算 5+3==11", CalcEngine.N(c2.Value) == "11", c2.Value.ToString());

        var c3 = new CalcEngine();
        c3.Digit("5"); c3.Op('+'); c3.Equals();
        Check("calc 缺省右操作数 5+=10", CalcEngine.N(c3.Value) == "10", c3.Value.ToString());

        var c4 = new CalcEngine();
        c4.Digit("1"); c4.Op('÷'); c4.Digit("0"); c4.Equals();
        Check("calc 除零进错误态", c4.Error && c4.Entry == "0", c4.Entry);

        var c5 = new CalcEngine();
        c5.Digit("2"); c5.Op('×'); c5.Digit("3"); c5.Op('+'); c5.Digit("4"); c5.Equals();
        Check("calc 逐次求值 2×3+4=10", CalcEngine.N(c5.Value) == "10", c5.Value.ToString());

        var c6 = new CalcEngine();
        c6.Digit("2"); c6.Digit("0"); c6.Digit("0"); c6.Op('+'); c6.Digit("1"); c6.Digit("0"); c6.Percent(); c6.Equals();
        Check("calc 200+10%=220", CalcEngine.N(c6.Value) == "220", c6.Value.ToString());

        var c7 = new CalcEngine();
        c7.Digit("9"); c7.Digit("9"); c7.Digit("9"); c7.Backspace(); c7.Backspace();
        Check("calc 退格 999→9", c7.Entry == "9", c7.Entry);

        var c8 = new CalcEngine();
        c8.Digit("5"); c8.Negate();
        Check("calc 正负号 5→−5", c8.Entry == "−5", c8.Entry);

        var c9 = new CalcEngine();
        c9.Digit("5"); c9.MemStore(); c9.ClearAll(); c9.Digit("3"); c9.MemAdd(); c9.MemRecall();
        Check("calc 记忆 5 MS +3 M+ → MR=8", CalcEngine.N(c9.Value) == "8", c9.Value.ToString());

        var c10 = new CalcEngine();
        c10.Digit("9"); c10.Sqrt(); c10.Reciprocal();
        Check("calc √9 后取倒数 = 0.333333333333", CalcEngine.N(c10.Value) == "0.333333333333", c10.Value.ToString());

        var c12 = new CalcEngine();
        c12.Digit("4"); c12.Negate(); c12.Sqrt();
        Check("calc −4 开方报错", c12.Error, c12.ErrorText);

        Check("calc 格式化 1/3", CalcEngine.N(1.0 / 3.0) == "0.333333333333", CalcEngine.N(1.0 / 3.0));
        Check("calc 格式化 −2.5 用排版减号", CalcEngine.N(-2.5) == "−2.5", CalcEngine.N(-2.5));
        Check("calc 格式化 0", CalcEngine.N(0) == "0", CalcEngine.N(0));

        // ---------------- 计算器 · 科学模式（v1.6.0） ----------------
        var s1 = new SciEngine();
        s1.Digit("2"); s1.Op('+'); s1.Digit("3"); s1.Op('×'); s1.Digit("4");
        Check("sci 预览 2+3×4 先乘后加 = 14", s1.Value == "14", s1.Value);
        s1.Equals();
        Check("sci = 求值 2+3×4 = 14", s1.Value == "14", s1.Value);

        var s2 = new SciEngine();
        s2.Digit("9"); s2.Unary("sqrt");
        Check("sci √9 = 3", s2.Value == "3", s2.Value);

        var s3 = new SciEngine();
        s3.Deg = true; s3.Digit("3"); s3.Digit("0"); s3.Unary("sin");
        Check("sci DEG sin30 = 0.5", s3.Value == "0.5", s3.Value);
        var s3r = new SciEngine();
        s3r.Deg = false; s3r.Const("π"); s3r.Op('÷'); s3r.Digit("2"); s3r.Equals();
        Check("sci RAD π÷2 ≈ 1.57079632679", s3r.Value.StartsWith("1.570796326"), s3r.Value);

        var s4 = new SciEngine();
        s4.Digit("5"); s4.Factorial();
        Check("sci 5! = 120", s4.Value == "120", s4.Value);

        var s5 = new SciEngine();
        s5.Open(); s5.Digit("1"); s5.Op('+'); s5.Digit("2"); s5.Close(); s5.Op('×'); s5.Digit("3"); s5.Equals();
        Check("sci (1+2)×3 = 9", s5.Value == "9", s5.Value);

        var s6 = new SciEngine();
        s6.Digit("2"); s6.Op('^'); s6.Digit("1"); s6.Digit("0"); s6.Equals();
        Check("sci 2^10 = 1024", s6.Value == "1024", s6.Value);

        var s7 = new SciEngine();
        s7.Digit("1"); s7.Digit("7"); s7.Op('%'); s7.Digit("5"); s7.Equals();
        Check("sci 17 mod 5 = 2", s7.Value == "2", s7.Value);

        var s8 = new SciEngine();
        s8.Digit("1"); s8.Op('÷'); s8.Digit("0"); s8.Equals();
        Check("sci 除以零报错", s8.Error, s8.ErrorText);

        var s9 = new SciEngine();
        s9.Digit("4"); s9.Negate(); s9.Unary("sqrt");
        Check("sci −4 开方报错", s9.Error, s9.ErrorText);

        // ---------------- 计算器 · 程序员模式（v1.6.0） ----------------
        var p1 = new ProgEngine();
        p1.Digit("2"); p1.Digit("5"); p1.Op('+'); p1.Digit("1"); p1.Digit("7"); p1.Equals();
        Check("prog DEC 25+17 = 42", p1.Value == "42", p1.Value);

        var p2 = new ProgEngine();
        p2.SetBase("HEX");
        Check("prog 切 HEX 保留数值 0", p2.Value == "0", p2.Value);
        p2.ClearAll(); p2.Digit("F"); p2.Digit("F");
        Check("prog HEX FF 显示 FF", p2.Value == "FF", p2.Value);
        p2.SetBase("DEC");
        Check("prog HEX FF → DEC 255", p2.Value == "255", p2.Value);

        var p3 = new ProgEngine();
        p3.Digit("6"); p3.Digit("0"); p3.Op('&'); p3.Digit("1"); p3.Digit("5"); p3.Equals();
        Check("prog 60 AND 15 = 12", p3.Value == "12", p3.Value);
        p3.ClearAll(); p3.Digit("6"); p3.Digit("0"); p3.Op('^'); p3.Digit("1"); p3.Digit("5"); p3.Equals();
        Check("prog 60 XOR 15 = 51", p3.Value == "51", p3.Value);

        var p4 = new ProgEngine();
        p4.Digit("1"); p4.Op('L'); p4.Digit("4"); p4.Equals();
        Check("prog 1 LSH 4 = 16", p4.Value == "16", p4.Value);

        var p5 = new ProgEngine();
        p5.Word = 8; p5.Digit("2"); p5.Digit("0"); p5.Digit("0");
        Check("prog 8 位截断 200 → −56", p5.Value == "−56", p5.Value);

        var p6 = new ProgEngine();
        p6.Digit("1"); p6.Not();
        Check("prog NOT 1（64 位）= −2", p6.Value == "−2", p6.Value);

        var p7 = new ProgEngine();
        p7.Digit("5"); p7.Op('/'); p7.Digit("0"); p7.Equals();
        Check("prog 除零报错", p7.Error, p7.ErrorText);

        // ---------------- 计算器 · 日期计算（v1.6.0） ----------------
        int dy, dm, dd;
        DateCalc.Diff(new DateTime(2024, 1, 31), new DateTime(2024, 3, 1), out dy, out dm, out dd);
        Check("date 2024-01-31 → 2024-03-01 = 1 个月 1 天", dy == 0 && dm == 1 && dd == 1, $"{dy}/{dm}/{dd}");
        DateCalc.Diff(new DateTime(2023, 1, 1), new DateTime(2024, 3, 15), out dy, out dm, out dd);
        Check("date 2023-01-01 → 2024-03-15 = 1 年 2 个月 14 天", dy == 1 && dm == 2 && dd == 14, $"{dy}/{dm}/{dd}");
        Check("date 2024-02-29 加 1 年 = 2025-02-28",
            DateCalc.Shift(new DateTime(2024, 2, 29), 1, "年") == new DateTime(2025, 2, 28),
            DateCalc.Shift(new DateTime(2024, 2, 29), 1, "年").ToString("yyyy-MM-dd"));
        Check("date 2024-01-31 加 1 个月 = 2024-02-29",
            DateCalc.Shift(new DateTime(2024, 1, 31), 1, "月") == new DateTime(2024, 2, 29),
            DateCalc.Shift(new DateTime(2024, 1, 31), 1, "月").ToString("yyyy-MM-dd"));
        Check("date 加 2 周 = 14 天",
            DateCalc.Shift(new DateTime(2024, 5, 1), 2, "周") == new DateTime(2024, 5, 15), "");
        DateTime parsed;
        Check("date 解析 2024-02-30 无效", !DateCalc.TryParse("2024", "2", "30", out parsed), "");
        Check("date 解析 2024-02-29 有效", DateCalc.TryParse("2024", "2", "29", out parsed), "");

        // ---------------- 计算器 · 历史记录（v1.6.0） ----------------
        string histFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "toolbox_calc_hist_test.txt");
        try { System.IO.File.Delete(histFile); } catch { }
        CalcHistory.OverridePath = histFile;
        CalcHistory.ResetCache();
        CalcHistory.Add("2+3", "5");
        CalcHistory.Add("6×7", "42");
        Check("hist 最近一条在最前", CalcHistory.Count == 2 && CalcHistory.All[0].Value == "42", CalcHistory.All.Count > 0 ? CalcHistory.All[0].Value : "?");
        CalcHistory.ResetCache();
        Check("hist 落盘后重新载入仍在", CalcHistory.Count == 2 && CalcHistory.All[1].Expr == "2+3", CalcHistory.Count.ToString());
        for (int i = 0; i < 80; i++) CalcHistory.Add("n+" + i, (i + 1).ToString());
        Check("hist 上限 60 条", CalcHistory.Count == 60, CalcHistory.Count.ToString());
        CalcHistory.Clear();
        Check("hist 清空归零", CalcHistory.Count == 0, CalcHistory.Count.ToString());

        // ===== 大写：阿拉伯数字 → 中文大写（v1.6.3 新增模式）=====
        EqS("upper 1234.56", UpperNum.Money(1234.56m), "壹仟贰佰叁拾肆元伍角陆分");
        EqS("upper 100 整", UpperNum.Money(100m), "壹佰元整");
        EqS("upper 0.05 零五分", UpperNum.Money(0.05m), "零元零伍分");
        EqS("upper 0", UpperNum.Money(0m), "零元整");
        EqS("upper 10.5 壹拾元伍角整", UpperNum.Money(10.5m), "壹拾元伍角整");
        EqS("upper 1001 壹仟零壹", UpperNum.Money(1001m), "壹仟零壹元整");
        EqS("upper 100000010", UpperNum.Money(100000010m), "壹亿零壹拾元整");
        EqS("upper 10000000 壹仟万", UpperNum.Money(10000000m), "壹仟万元整");
        EqS("upper 逐位 1234.56", UpperNum.DigitByDigit("1234.56"), "壹贰叁肆点伍陆");
        EqS("upper 负号", UpperNum.Money(-3m), "负叁元整");
        decimal uv;
        Check("upper 解析千分位", UpperNum.TryParse("1,234.5", out uv) && uv == 1234.5m, uv.ToString());
        Check("upper 空串非法", !UpperNum.TryParse("", out uv));

        Console.WriteLine();
        Console.WriteLine($"===== RESULT: {_pass} passed, {_fail} failed =====");
        Environment.Exit(_fail == 0 ? 0 : 1);
    }

    // 去空格后精确匹配规格代号（避免 “2-11-1/2 NPT” 误匹配到 “1-1/2-11-1/2 NPT”）
    private static ThreadSpec FindExact(string category, string key)
    {
        string k = key.Replace(" ", "");
        return ThreadData.Build(category)
            .FirstOrDefault(x => (x.Designation ?? "").Replace(" ", "") == k);
    }

    private static void Check(string name, bool ok, string detail = "")
    {
        if (ok) { _pass++; Console.WriteLine("PASS  " + name); }
        else { _fail++; Console.WriteLine("FAIL  " + name + "  " + detail); }
    }

    private static void Eq(string name, double actual, double expected, double tol = 0.001)
        => Check(name, Math.Abs(actual - expected) <= tol, $"actual={actual} expected={expected}");

    private static void EqS(string name, string actual, string expected)
        => Check(name, actual == expected, $"actual={actual} expected={expected}");

    private static void EqI(string name, int actual, int expected)
        => Check(name, actual == expected, $"actual={actual} expected={expected}");
}
