using System;
using System.Globalization;
using System.Text;

namespace Toolbox
{
    /// <summary>
    /// v1.6.3（用户：计算器加一个输入阿拉伯数字出大写中文的功能）：
    /// 阿拉伯数字 → 中文大写。两条口径一起给：
    ///   · <see cref="Money"/>：财务金额写法（壹仟贰佰叁拾肆元伍角陆分 / 壹佰元整）；
    ///   · <see cref="DigitByDigit"/>：逐位写法（壹贰叁肆点伍陆），就是用户说的「壹贰这种」。
    /// 纯算法、不依赖 WinForms，回归工程直接链接进来跑断言。
    /// </summary>
    internal static class UpperNum
    {
        private static readonly char[] D = { '零', '壹', '贰', '叁', '肆', '伍', '陆', '柒', '捌', '玖' };
        private static readonly string[] U4 = { "", "拾", "佰", "仟" };
        private static readonly string[] Sec = { "", "万", "亿", "万亿" };

        /// <summary>逐位大写：「1234.56」→「壹贰叁肆点伍陆」。非数字字符（除小数点和负号）直接忽略。</summary>
        public static string DigitByDigit(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (c >= '0' && c <= '9') sb.Append(D[c - '0']);
                else if (c == '.') sb.Append('点');
                else if (c == '-' && sb.Length == 0) sb.Append('负');
            }
            return sb.ToString();
        }

        /// <summary>解析用户输入：容忍空格、千分位逗号；空串/非法返回 false。</summary>
        public static bool TryParse(string raw, out decimal v)
        {
            v = 0m;
            if (string.IsNullOrEmpty(raw)) return false;
            var sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (c >= '0' && c <= '9' || c == '.' || c == '-' || c == '+') sb.Append(c);
            }
            if (sb.Length == 0) return false;
            return decimal.TryParse(sb.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        /// <summary>金额大写：整数部分按「万 / 亿」四进位分节，连续零合并、节末零省略；小数两位（角分）。</summary>
        public static string Money(decimal v)
        {
            bool neg = v < 0m;
            if (neg) v = -v;
            v = Math.Round(v, 2, MidpointRounding.AwayFromZero);

            long yuan = (long)decimal.Truncate(v);
            int cents = (int)Math.Round((v - yuan) * 100m, 0, MidpointRounding.AwayFromZero);
            if (cents >= 100) { yuan++; cents -= 100; }
            int jiao = cents / 10, fen = cents % 10;

            var sb = new StringBuilder();
            if (neg) sb.Append('负');
            sb.Append(IntPart(yuan)).Append('元');
            if (cents == 0) sb.Append('整');
            else if (jiao == 0) sb.Append('零').Append(D[fen]).Append('分');
            else
            {
                sb.Append(D[jiao]).Append('角');
                if (fen == 0) sb.Append('整');
                else sb.Append(D[fen]).Append('分');
            }
            return sb.ToString();
        }

        /// <summary>整数部分：例如 100000010 →「壹亿零壹拾」。</summary>
        private static string IntPart(long n)
        {
            if (n == 0) return "零";
            var secs = new System.Collections.Generic.List<int>();
            long t = n;
            while (t > 0) { secs.Add((int)(t % 10000)); t /= 10000; }

            var sb = new StringBuilder();
            for (int i = secs.Count - 1; i >= 0; i--)
            {
                int s = secs[i];
                if (s == 0)
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != '零') sb.Append('零');
                    continue;
                }
                // 本节不足千位（如 100000010 的低节 0010）且前面已有高位 → 中间要补一个「零」
                if (sb.Length > 0 && s < 1000 && sb[sb.Length - 1] != '零') sb.Append('零');
                sb.Append(Conv4(s));
                if (i < Sec.Length) sb.Append(Sec[i]);
            }
            while (sb.Length > 1 && sb[sb.Length - 1] == '零') sb.Length--;
            return sb.ToString();
        }

        /// <summary>四位一节：1001 → 壹仟零壹，1000 → 壹仟，0010 → 壹拾。</summary>
        private static string Conv4(int n)
        {
            var sb = new StringBuilder();
            bool pendingZero = false;
            for (int pos = 3; pos >= 0; pos--)
            {
                int div = pos == 3 ? 1000 : pos == 2 ? 100 : pos == 1 ? 10 : 1;
                int d = (n / div) % 10;
                if (d == 0)
                {
                    if (sb.Length > 0) pendingZero = true;
                    continue;
                }
                if (pendingZero) { sb.Append('零'); pendingZero = false; }
                sb.Append(D[d]).Append(U4[pos]);
            }
            return sb.ToString();
        }
    }
}
