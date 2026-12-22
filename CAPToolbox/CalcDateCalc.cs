using System;
using System.Globalization;

namespace Toolbox
{
    /// <summary>
    /// v1.6.0 日期计算内核：两日期之差（年/月/日 + 总天数 + 折算）与日期加减。
    /// 纯算法、无 WinForms 依赖，可回归。
    /// </summary>
    internal static class DateCalc
    {
        public static bool TryParse(string y, string m, string d, out DateTime dt)
        {
            dt = DateTime.MinValue;
            int iy, im, id;
            if (!int.TryParse(y, out iy) || !int.TryParse(m, out im) || !int.TryParse(d, out id)) return false;
            if (iy < 1 || iy > 9999 || im < 1 || im > 12 || id < 1 || id > 31) return false;
            if (id > DateTime.DaysInMonth(iy, im)) return false;
            dt = new DateTime(iy, im, id);
            return true;
        }

        /// <summary>
        /// 两日期之差：先求整月数（用 AddMonths 从不早的那端推进、超过就退一个月），
        /// 余量换算成天数。这样 01-31 → 03-01 = 1 个月 1 天（而不是负数天），与 Windows 计算器一致。
        /// </summary>
        public static void Diff(DateTime from, DateTime to, out int years, out int months, out int days)
        {
            DateTime a = from.Date, b = to.Date;
            bool neg = b < a;
            if (neg) { var t = a; a = b; b = t; }

            int total = (b.Year - a.Year) * 12 + (b.Month - a.Month);
            if (total > 0 && a.AddMonths(total) > b) total--;
            DateTime anchor = a.AddMonths(total);
            int d = (int)(b - anchor).TotalDays;

            years = neg ? -total / 12 : total / 12;
            months = neg ? -(total % 12) : total % 12;
            days = neg ? -d : d;
        }

        public static string Signed(int v, string unit)
        {
            if (v == 0) return "0 " + unit;
            return (v > 0 ? "+" : "−") + Math.Abs(v).ToString(CultureInfo.InvariantCulture) + " " + unit;
        }

        public class ShiftResult
        {
            public DateTime Date;
            public bool Ok;
            public string Error = "";
        }

        /// <summary>日期 ± N 个 天/周/月/年。</summary>
        public static DateTime Shift(DateTime d, int n, string unit)
        {
            switch (unit)
            {
                case "周": return d.AddDays(7.0 * n);
                case "月": return d.AddMonths(n);
                case "年": return d.AddYears(n);
                default: return d.AddDays(n);
            }
        }

        public static string Fmt(DateTime d)
        {
            return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                 + "　" + WeekName(d.DayOfWeek);
        }

        public static string WeekName(DayOfWeek w)
        {
            switch (w)
            {
                case DayOfWeek.Monday: return "星期一";
                case DayOfWeek.Tuesday: return "星期二";
                case DayOfWeek.Wednesday: return "星期三";
                case DayOfWeek.Thursday: return "星期四";
                case DayOfWeek.Friday: return "星期五";
                case DayOfWeek.Saturday: return "星期六";
                default: return "星期日";
            }
        }

        /// <summary>闰年判断（供「共 N 天」换算里提示用）。</summary>
        public static bool IsLeap(int y)
        {
            return (y % 4 == 0 && y % 100 != 0) || y % 400 == 0;
        }
    }
}
