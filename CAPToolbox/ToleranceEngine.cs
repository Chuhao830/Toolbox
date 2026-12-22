using System;
using System.Collections.Generic;
using System.Globalization;

namespace Toolbox
{
    /// <summary>
    /// 公差与配合引擎 —— 依据 GB/T 1800.1-2020 / ISO 286-1。
    /// 标准公差 IT5~IT18 取标准表值；轴基本偏差 a~zc 取标准表 4/表 5（41 个细分尺寸段），
    /// 孔基本偏差由通用规则 + Δ 推导。所有偏差单位 μm。
    /// </summary>
    public static class Tol
    {
        // 主尺寸段（21 段，IT 与多数字母使用）
        public static readonly double[] MainLo = { 0, 3, 6, 10, 18, 30, 50, 80, 120, 180, 250, 315, 400, 500, 630, 800, 1000, 1250, 1600, 2000, 2500 };
        public static readonly double[] MainHi = { 3, 6, 10, 18, 30, 50, 80, 120, 180, 250, 315, 400, 500, 630, 800, 1000, 1250, 1600, 2000, 2500, 3150 };

        // 细分尺寸段（41 段，a/b/c 与 r~zc 使用，与标准表 4/表 5 行一致）
        public static readonly double[] FineLo = { 0,3,6,10,14,18,24,30,40,50,65,80,100,120,140,160,180,200,225,250,280,315,355,400,450,500,560,630,710,800,900,1000,1120,1250,1400,1600,1800,2000,2240,2500,2800 };
        public static readonly double[] FineHi = { 3,6,10,14,18,24,30,40,50,65,80,100,120,140,160,180,200,225,250,280,315,355,400,450,500,560,630,710,800,900,1000,1120,1250,1400,1600,1800,2000,2240,2500,2800,3150 };

        public const int NA = int.MinValue;

        public static int MainIndex(double d)
        {
            if (d <= 0) return 0;
            for (int i = 0; i < MainHi.Length; i++)
                if (d <= MainHi[i]) return i;
            return MainHi.Length - 1;
        }
        public static int FineIndex(double d)
        {
            if (d <= 0) return 0;
            for (int i = 0; i < FineHi.Length; i++)
                if (d <= FineHi[i]) return i;
            return FineHi.Length - 1;
        }
        public static double GeoMain(int i) => i == 0 ? 1.0 : Math.Sqrt(MainLo[i] * MainHi[i]);
        public static double GeoFine(int i) => i == 0 ? 1.0 : Math.Sqrt(FineLo[i] * FineHi[i]);

        // IT5..IT18 标准公差值（μm），行=主尺寸段，列=等级 5..18
        private static readonly int[,] ITTable =
        {
            {4,6,10,14,25,40,60,100,140,250,400,600,1000,1400},
            {5,8,12,18,30,48,75,120,180,300,480,750,1200,1800},
            {6,9,15,22,36,58,90,150,220,360,580,900,1500,2200},
            {8,11,18,27,43,70,110,180,270,430,700,1100,1800,2700},
            {9,13,21,33,52,84,130,210,330,520,840,1300,2100,3300},
            {11,16,25,39,62,100,160,250,390,620,1000,1600,2500,3900},
            {13,19,30,46,74,120,190,300,460,740,1200,1900,3000,4600},
            {15,22,35,54,87,140,220,350,540,870,1400,2200,3500,5400},
            {18,25,40,63,100,160,250,400,630,1000,1600,2500,4000,6300},
            {20,29,46,72,115,185,290,460,720,1150,1850,2900,4600,7200},
            {23,32,52,81,130,210,320,520,810,1300,2100,3200,5200,8100},
            {25,36,57,89,140,230,360,570,890,1400,2300,3600,5700,8900},
            {27,40,63,97,155,250,400,630,970,1550,2500,4000,6300,9700},
            {32,44,70,110,175,280,440,700,1100,1750,2800,4400,7000,11000},
            {36,50,80,125,200,320,500,800,1250,2000,3200,5000,8000,12500},
            {40,56,90,140,230,360,560,900,1400,2300,3600,5600,9000,14000},
            {47,66,105,165,260,420,660,1050,1650,2600,4200,6600,10500,16500},
            {55,78,125,195,310,500,780,1250,1950,3100,5000,7800,12500,19500},
            {65,92,150,230,370,600,920,1500,2300,3700,6000,9200,15000,23000},
            {78,110,175,280,440,700,1100,1750,2800,4400,7000,11000,17500,28000},
            {96,135,210,330,540,860,1350,2100,3300,5400,8600,13500,21000,33000}
        };

        public static int IT(double d, int grade)
        {
            int mi = MainIndex(d);
            if (grade >= 5 && grade <= 18) return ITTable[mi, grade - 5];
            double D = GeoMain(mi);
            double it;
            switch (grade)
            {
                case 1: it = 0.8 + 0.020 * D; break;
                case 2: it = (0.8 + 0.020 * D) * Math.Pow(IT(d, 5) / (0.8 + 0.020 * D), 0.25); break;
                case 3: it = (0.8 + 0.020 * D) * Math.Pow(IT(d, 5) / (0.8 + 0.020 * D), 0.5); break;
                case 4: it = (0.8 + 0.020 * D) * Math.Pow(IT(d, 5) / (0.8 + 0.020 * D), 0.75); break;
                default: it = 0.3 + 0.008 * D; break; // IT01/IT0
            }
            return (int)Math.Round(it, MidpointRounding.AwayFromZero); // it 已是 μm
        }

        // ---------- 轴基本偏差表（表4/表5，按 41 细分段；NA=标准未列） ----------
        private static readonly int[] A = { -270,-270,-280,-290,-290,-300,-300,-310,-320,-340,-360,-380,-410,-460,-520,-580,-660,-740,-820,-920,-1050,-1200,-1350,-1500,-1650, NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA };
        private static readonly int[] B = { -140,-140,-150,-150,-150,-160,-160,-170,-180,-190,-200,-220,-240,-260,-280,-310,-340,-380,-420,-480,-540,-600,-680,-760,-840, NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA };
        private static readonly int[] C = { -60,-70,-80,-95,-95,-110,-110,-120,-130,-140,-150,-170,-180,-200,-210,-230,-240,-260,-280,-300,-330,-360,-400,-440,-480,-560,-600,-660,-700,-780,-820,-880,-920,-1000,-1050,-1150,-1200,-1300,-1350,-1450,-1500 };
        private static readonly int[] K = { 0,1,1,1,1,2,2,2,2,2,2,3,3,3,3,3,4,4,4,4,4,4,4,5,5,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0 };
        private static readonly int[] M = { 2,4,6,7,7,8,8,9,9,11,11,13,13,15,15,15,17,17,17,20,20,21,21,23,23,26,26,30,30,34,34,40,40,48,48,58,58,68,68,76,76 };
        private static readonly int[] N = { 4,8,10,12,12,15,15,17,17,20,20,23,23,27,27,27,31,31,31,34,34,37,37,40,40,44,44,50,50,56,56,66,66,78,78,92,92,110,110,135,135 };
        private static readonly int[] P = { 6,12,15,18,18,22,22,26,26,32,32,37,37,43,43,43,50,50,50,56,56,62,62,68,68,78,78,88,88,100,100,120,120,140,140,170,170,195,195,240,240 };
        private static readonly int[] R = { 10,15,19,23,23,28,28,34,34,41,43,51,54,63,65,68,77,80,84,94,98,108,114,126,132,150,155,175,185,210,220,250,260,300,330,370,400,440,460,550,580 };
        private static readonly int[] S = { 14,19,23,28,28,35,35,43,43,53,59,71,79,92,100,108,122,130,140,158,170,190,208,232,252,280,310,340,380,430,470,520,580,640,720,820,920,1000,1100,1250,1400 };
        private static readonly int[] T = { NA,NA,NA,NA,NA,41,41,48,54,66,75,91,104,122,134,146,166,180,196,218,240,268,294,330,360,400,450,500,560,620,680,780,840,960,1050,1200,1350,1500,1650,1900,2100 };
        // 注：U/V/X/Y/Z/ZA/ZB/ZC 为轴下偏差 ei（正值），按 41 细分段；fi=7 为 >30~40 段，
        // 已按 GB/T 1800.2-2020 表29/表15/表32 与国标公式复核修正（u60/v68/x80/y94/z112/za148/zb200/zc274）。
        private static readonly int[] U = { 18,23,28,33,33,41,48,60,70,87,102,124,144,172,190,210,236,258,284,315,350,390,435,490,540,600,660,740,840,940,1050,1150,1300,1450,1600,1850,2000,2300,2500,2900,3200 };
        private static readonly int[] V = { NA,NA,NA,NA,39,47,55,68,81,102,120,146,172,202,228,252,284,310,340,385,425,475,530,595,660, NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA };
        private static readonly int[] X = { 20,28,34,40,45,54,64,80,97,122,146,178,210,248,280,310,350,385,425,475,525,590,660,740,820, NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA };
        private static readonly int[] Y = { NA,NA,NA,NA,NA,63,75,94,114,144,174,214,254,300,340,380,425,470,520,580,650,730,820,920,1000, NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA,NA };
        private static readonly int[] Z = { 26,35,42,50,60,73,88,112,136,172,210,258,310,365,415,465,520,575,640,710,790,900,1000,1100,1250,1400,1500,1600,1700,1850,2000,2100,2250,2400,2500,2700,2900,3100,3300,3600,3800 };
        private static readonly int[] ZA = { 32,42,52,64,77,98,118,148,180,226,274,335,400,470,535,600,670,740,820,920,1000,1150,1300,1450,1600,1750,1900,2000,2150,2300,2450,2600,2800,3000,3200,3400,3600,3800,4000,4300,4600 };
        private static readonly int[] ZB = { 40,50,67,90,108,136,160,200,242,300,360,445,525,620,700,780,880,960,1050,1200,1300,1500,1650,1850,2100,2300,2500,2700,2900,3100,3300,3500,3700,3900,4100,4400,4600,4800,5100,5400,5700 };
        private static readonly int[] ZC = { 60,80,97,130,150,188,218,274,325,405,480,585,690,800,900,1000,1150,1250,1350,1550,1700,1900,2100,2400,2600,2800,3000,3200,3400,3600,3800,4000,4200,4400,4600,4800,5000,5200,5500,5800,6100 };

        // d/e/f/g 轴上偏差 es（负值，按 21 个主尺寸段），取自 GB/T 1800.2-2020 表18/表19/表20/表21，
        // 替代经验公式以消除 μm 级圆整误差（如 e 在 30–50 段公式 −49、标准 −50）。
        private static readonly int[] D = { -20,-30,-40,-50,-65,-80,-100,-120,-145,-170,-190,-210,-230,-260,-290,-320,-350,-390,-430,-480,-520 };
        private static readonly int[] E = { -14,-20,-25,-32,-40,-50,-60,-72,-85,-100,-110,-125,-135,-145,-160,-170,-195,-220,-240,-260,-290 };
        private static readonly int[] F = { -6,-10,-13,-16,-20,-25,-30,-36,-43,-50,-56,-62,-68,-76,-80,-86,-98,-110,-120,-130,-145 };
        private static readonly int[] G = { -2,-4,-5,-6,-7,-9,-10,-12,-14,-15,-17,-18,-20,-22,-24,-26,-28,-30,-32,-34,-38 };

        // j 的基本偏差（下偏差 ei，按主段；列：IT5/6、IT7、IT8）
        private static readonly int[,] J =
        {
            {-2,-2,-6},{-2,-4,-5},{-2,-5,NA},{-3,-6,NA},{-4,-8,NA},
            {-5,-10,NA},{-7,-12,NA},{-9,-15,NA},{-11,-18,NA},{-13,-21,NA},
            {-16,-26,NA},{-18,-28,NA},{-20,-32,NA},{NA,NA,NA},{NA,NA,NA},
            {NA,NA,NA},{NA,NA,NA},{NA,NA,NA},{NA,NA,NA},{NA,NA,NA},{NA,NA,NA}
        };

        private static int[] FineArray(string letter)
        {
            switch (letter)
            {
                case "a": return A; case "b": return B; case "c": return C;
                case "k": return K; case "m": return M; case "n": return N; case "p": return P;
                case "r": return R; case "s": return S; case "t": return T; case "u": return U;
                case "v": return V; case "x": return X; case "y": return Y; case "z": return Z;
                case "za": return ZA; case "zb": return ZB; case "zc": return ZC;
                default: return null;
            }
        }

        /// <summary>轴基本偏差（μm）。a~h 返回 es（负值）；j~zc 返回 ei（正值）；js 由调用方对称处理。</summary>
        public static int? ShaftFund(string letter, double d, int grade)
        {
            string L = letter.ToLowerInvariant();
            int fi = FineIndex(d), mi = MainIndex(d);
            double Df = GeoFine(fi), Dm = GeoMain(mi);

            var arr = FineArray(L);
            if (arr != null)
            {
                // 轴 k：IT8~IT18 基本偏差为 0（ISO 286-2 / GB/T 1800.2 中 k8 及更粗无基本偏差，
                // 不得沿用 k4~k7 的 +2/+3/+4）
                if (L == "k" && grade >= 8) return 0;
                int v = arr[fi];
                if (v != NA) return v;
            }

            switch (L)
            {
                // d/e/f/g 直接查 GB/T 1800.2-2020 标准表（21 主段），避免公式圆整误差
                case "d": return D[mi];
                case "e": return E[mi];
                case "f": return F[mi];
                case "g": return G[mi];
                case "h": return 0;
                case "cd":
                {
                    int c = ShaftFund("c", d, grade) ?? 0, dd = ShaftFund("d", d, grade) ?? 0;
                    return -(int)Math.Round(Math.Sqrt(Math.Abs(c) * Math.Abs(dd)), MidpointRounding.AwayFromZero);
                }
                case "ef":
                {
                    int e = ShaftFund("e", d, grade) ?? 0, f = ShaftFund("f", d, grade) ?? 0;
                    return -(int)Math.Round(Math.Sqrt(Math.Abs(e) * Math.Abs(f)), MidpointRounding.AwayFromZero);
                }
                case "fg":
                {
                    int f = ShaftFund("f", d, grade) ?? 0, g = ShaftFund("g", d, grade) ?? 0;
                    return -(int)Math.Round(Math.Sqrt(Math.Abs(f) * Math.Abs(g)), MidpointRounding.AwayFromZero);
                }
                case "j":
                {
                    int col = grade <= 6 ? 0 : grade == 7 ? 1 : 2;
                    int jv = J[mi, col];
                    return jv == NA ? (int?)null : jv;
                }
                // v 国标仅 d>14mm 起采用、y 仅 d>18mm 起采用；超范围不得外推，返回 null（UI 显示 —）
                case "v": if (d <= 14) return null; return (int)Math.Round(IT(d, 7) + 1.25 * Df, MidpointRounding.AwayFromZero);
                case "x": return (int)Math.Round(IT(d, 7) + 1.6 * Df, MidpointRounding.AwayFromZero);
                case "y": if (d <= 18) return null; return (int)Math.Round(IT(d, 7) + 2.0 * Df, MidpointRounding.AwayFromZero);
                case "za": return (int)Math.Round(IT(d, 8) + 3.15 * Df, MidpointRounding.AwayFromZero);
                case "zb": return (int)Math.Round(IT(d, 9) + 4.0 * Df, MidpointRounding.AwayFromZero);
                case "zc": return (int)Math.Round(IT(d, 10) + 5.0 * Df, MidpointRounding.AwayFromZero);
            }
            return null;
        }

        /// <summary>孔基本偏差（μm）。A~H 返回 EI；J~ZC 返回 ES；JS 由调用方对称处理。</summary>
        public static int? HoleFund(string letter, double d, int grade)
        {
            string U = letter.ToUpperInvariant();
            string L = letter.ToLowerInvariant();
            if (U == "JS") return null;
            if ("ABCDEFGH".IndexOf(U) >= 0)
            {
                int? es = ShaftFund(L, d, grade);
                return es.HasValue ? -es.Value : (int?)null; // EI = -es
            }
            if (U == "J")
            {
                int? ei = ShaftFund("j", d, grade);
                if (!ei.HasValue) return null;
                if (grade <= 8) { int delta = IT(d, grade) - IT(d, grade - 1); return -ei.Value + delta; }
                return -ei.Value;
            }
            // K M N P R S T U V X Y Z ZA ZB ZC
            {
                int? ei = ShaftFund(L, d, grade);
                if (!ei.HasValue) return null;
                // N：IT9 及更粗的基本偏差为 0（ES=0，EI=−IT）
                if (U == "N" && grade >= 9) return 0;
                bool special = (U == "K" || U == "M" || U == "N") ? grade <= 8 : grade <= 7;
                // Δ 只在 d>3mm 的段内叠加；≤3mm 段 K/M/N…ZC 的基本偏差即等于 −ei
                if (special && d > 3)
                {
                    int delta = IT(d, grade) - IT(d, grade - 1);
                    return -ei.Value + delta; // ES
                }
                return -ei.Value;
            }
        }

        public class Band
        {
            public bool Hole;
            public string Letter;
            public int Grade;
            public double Nominal;
            public int IT;
            public int Upper, Lower; // μm：孔 ES/EI，轴 es/ei
            public double Dmax, Dmin;
            public bool Available = true;
            public string Code => Letter + Grade.ToString(CultureInfo.InvariantCulture);
            public string UpperName => Hole ? "ES" : "es";
            public string LowerName => Hole ? "EI" : "ei";
        }

        public static Band CalcBand(bool hole, string letter, int grade, double nominal)
        {
            var b = new Band { Hole = hole, Letter = letter, Grade = grade, Nominal = nominal, IT = IT(nominal, grade) };
            string L = letter.ToLowerInvariant();
            string U = letter.ToUpperInvariant();

            if (L == "js")
            {
                int half = b.IT / 2;
                if (b.IT % 2 == 1) half = (b.IT - 1) / 2;
                b.Upper = half; b.Lower = -half;
            }
            else if (hole)
            {
                if ("ABCDEFGH".IndexOf(U) >= 0)
                {
                    int? ei0 = HoleFund(letter, nominal, grade);
                    if (!ei0.HasValue) { b.Available = false; }
                    int ei = ei0 ?? 0;
                    b.Lower = ei; b.Upper = ei + b.IT;
                }
                else
                {
                    int? es0 = HoleFund(letter, nominal, grade);
                    if (!es0.HasValue) { b.Available = false; }
                    int es = es0 ?? 0;
                    b.Upper = es; b.Lower = es - b.IT;
                }
            }
            else
            {
                if ("abcdefgh".IndexOf(L) >= 0)
                {
                    int? es0 = ShaftFund(letter, nominal, grade);
                    if (!es0.HasValue) { b.Available = false; }
                    int es = es0 ?? 0;
                    b.Upper = es; b.Lower = es - b.IT;
                }
                else
                {
                    int? ei0 = ShaftFund(letter, nominal, grade);
                    if (!ei0.HasValue) { b.Available = false; }
                    int ei = ei0 ?? 0;
                    b.Lower = ei; b.Upper = ei + b.IT;
                }
            }
            b.Dmax = nominal + b.Upper / 1000.0;
            b.Dmin = nominal + b.Lower / 1000.0;
            return b;
        }

        public class FitResult
        {
            public Band Hole, Shaft;
            public string Kind;
            public int MaxClear, MinClear;
            public int MaxInterf, MinInterf;
            public int FitTol;
            public string Summary;
        }

        public static FitResult CalcFit(string hLetter, int hGrade, string sLetter, int sGrade, double nominal)
        {
            var h = CalcBand(true, hLetter, hGrade, nominal);
            var s = CalcBand(false, sLetter, sGrade, nominal);
            int maxClear = h.Upper - s.Lower;
            int minClear = h.Lower - s.Upper;
            var r = new FitResult { Hole = h, Shaft = s, FitTol = h.IT + s.IT };
            if (minClear >= 0)
            {
                r.Kind = "间隙配合";
                r.MaxClear = maxClear; r.MinClear = minClear;
                r.Summary = string.Format(CultureInfo.InvariantCulture,
                    "最大间隙 +{0} μm（{1:F3} mm）；最小间隙 +{2} μm（{3:F3} mm）",
                    maxClear, maxClear / 1000.0, minClear, minClear / 1000.0);
            }
            else if (maxClear <= 0)
            {
                r.Kind = "过盈配合";
                r.MaxInterf = -minClear; r.MinInterf = -maxClear;
                r.Summary = string.Format(CultureInfo.InvariantCulture,
                    "最大过盈 -{0} μm（{1:F3} mm）；最小过盈 -{2} μm（{3:F3} mm）",
                    -minClear, -minClear / 1000.0, -maxClear, -maxClear / 1000.0);
            }
            else
            {
                r.Kind = "过渡配合";
                r.MaxClear = maxClear; r.MinInterf = -minClear;
                r.Summary = string.Format(CultureInfo.InvariantCulture,
                    "最大间隙 +{0} μm；最大过盈 -{1} μm", maxClear, -minClear);
            }
            return r;
        }

        public static readonly HashSet<string> PrefShaft = new HashSet<string> {
            "a11","b11","c11","d9","e8","f7","g6","h6","h7","h8","h9","h10","h11",
            "js6","k6","m6","n6","p6","r6","s6","t6","u6","v6","x6" };
        public static readonly HashSet<string> PrefHole = new HashSet<string> {
            "A11","B11","C11","D9","E8","F7","G7","H7","H8","H9","H10","H11",
            "JS7","K7","M7","N7","P7","R7","S7","T7","U7","X7" };

        public static readonly HashSet<string> CommonShaft = new HashSet<string> {
            "c10","d8","e7","f6","g5","h5","js5","js7","k5","m5","n5","p5","r5","s5","t5","u5","v5","x5",
            "c9","d10","e9","f8","g7","h12","js8","k7","m7","n7","p7","r7","s7","t7","u7","v7","x7",
            "d11","e10","f9","g8","h13","js9","k8","m8","n8","p8","r8","s8","t8","u8","v8","x8" };
        public static readonly HashSet<string> CommonHole = new HashSet<string> {
            "C10","D8","E7","F6","G6","H6","H12","JS6","JS8","K6","M6","N6","P6","R6","S6","T6","U6","V6","X6",
            "C9","D10","E9","F8","G8","H13","JS9","K8","M8","N8","P8","R8","S8","T8","U8","V8","X8",
            "D11","E10","F9","G9","H5","JS5","K5","M5","N5","P5","R5","S5","T5","U5","V5","X5" };

        public static readonly string[] ShaftLetters = { "a","b","c","cd","d","e","ef","f","fg","g","h","js","j","k","m","n","p","r","s","t","u","v","x","y","z","za","zb","zc" };
        public static readonly string[] HoleLetters = { "A","B","C","CD","D","E","EF","F","FG","G","H","JS","J","K","M","N","P","R","S","T","U","V","X","Y","Z","ZA","ZB","ZC" };
        public static readonly int[] Grades = { 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18 };

        public static string FmtUm(int v)
        {
            if (v == 0) return "0";
            return (v > 0 ? "+" : "") + v.ToString(CultureInfo.InvariantCulture);
        }

        // ===== v1.5.87：结果卡「复制成能直接粘出去的样子」（用户指定格式）=====

        /// <summary>公称尺寸：最多 3 位小数、去尾 0。</summary>
        public static string FmtNom(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>偏差（μm → mm）：+0.001 / −0.005 / 0，负号用排版减号。</summary>
        public static string FmtDev(int um)
        {
            if (um == 0) return "0";
            return (um > 0 ? "+" : "−") + (Math.Abs(um) / 1000.0).ToString("0.000", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 两个偏差拼成一段：都为非零时直接连写（Φ8 +0.001−0.005）；
        /// 有一侧是 0 时加「/」分隔（Φ9 +0.009/0），否则会读成 +0.0090。
        /// </summary>
        private static string JoinDev(int first, int second)
        {
            string a = FmtDev(first), b = FmtDev(second);
            return (first == 0 || second == 0) ? a + "/" + b : a + b;
        }

        /// <summary>极限偏差复制文本：Φ公称 上偏差下偏差（例：Φ8 +0.001−0.005、Φ9 +0.009/0）。</summary>
        public static string CopyLimitText(double nominal, int upper, int lower)
            => "Φ" + FmtNom(nominal) + " " + JoinDev(upper, lower);

        /// <summary>配合复制文本：公称 两个青色数值（不带 Φ、不带代号，小值在前。例：9 +0.013+0.037）。</summary>
        public static string CopyFitText(double nominal, int c1, int c2)
            => FmtNom(nominal) + " " + JoinDev(Math.Min(c1, c2), Math.Max(c1, c2));
    }
}
