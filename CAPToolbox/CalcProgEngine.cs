using System;
using System.Globalization;
using System.Text;

namespace Toolbox
{
    /// <summary>
    /// v1.6.0 程序员模式内核：整数、四进制显示（HEX/DEC/OCT/BIN）、位运算、8/16/32/64 位字长。
    /// 纯算法、无 WinForms 依赖，可回归。
    /// </summary>
    internal class ProgEngine
    {
        public string BaseCode = "DEC";     // HEX / DEC / OCT / BIN
        public int Word = 64;               // 8 / 16 / 32 / 64
        public bool Error;
        public string ErrorText = "";

        private string _entry = "0";        // 当前输入（按当前进制的字符串）
        private long _acc;
        private char _op = '\0';            // + − × ÷ & | ^ « » 用字符表示：'+','-','*','/','&','|','^','L','R'
        private bool _fresh = true;         // 下一个数字开始新数
        private string _expr = "";

        public string Expr { get { return Error ? ErrorText : _expr; } }
        public string Value { get { return _entry; } }

        private long Mask
        {
            get
            {
                if (Word >= 64) return unchecked((long)0xFFFFFFFFFFFFFFFF);
                return (1L << Word) - 1;
            }
        }

        private long Wrap(long v)
        {
            long m = Mask;
            long x = v & m;
            // 有符号显示：最高位为 1 视为负数（DEC 下与 Windows 一致）
            if (Word < 64 && (x & (1L << (Word - 1))) != 0) x |= ~m;
            return x;
        }

        // ---------------- 进制 ----------------
        public static int Radix(string code)
        {
            switch (code)
            {
                case "HEX": return 16;
                case "OCT": return 8;
                case "BIN": return 2;
                default: return 10;
            }
        }

        private long Current
        {
            get { return ParseEntry(_entry, Radix(BaseCode)); }
        }

        public static long ParseEntry(string s, int radix)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            s = s.Replace(" ", "").Replace(",", "");
            bool neg = false;
            if (s.StartsWith("−") || s.StartsWith("-")) { neg = true; s = s.Substring(1); }
            long v = 0;
            foreach (char c in s)
            {
                int d;
                if (c >= '0' && c <= '9') d = c - '0';
                else if (c >= 'A' && c <= 'F') d = c - 'A' + 10;
                else if (c >= 'a' && c <= 'f') d = c - 'a' + 10;
                else continue;
                if (d >= radix) continue;
                v = v * radix + d;
            }
            return neg ? -v : v;
        }

        public static string Format(long v, int radix)
        {
            if (v == 0) return "0";
            bool neg = v < 0;
            ulong u = neg ? unchecked((ulong)(-v)) : (ulong)v;
            var sb = new StringBuilder();
            while (u > 0)
            {
                int d = (int)(u % (ulong)radix);
                sb.Insert(0, d < 10 ? (char)('0' + d) : (char)('A' + d - 10));
                u /= (ulong)radix;
            }
            return neg ? "−" + sb : sb.ToString();
        }

        private string FormatCurrent(long v)
        {
            long w = Wrap(v);
            if (BaseCode == "DEC") return Format(w, 10);
            return Format(w & Mask, Radix(BaseCode));
        }

        // ---------------- 输入 ----------------
        public void Digit(string d)
        {
            if (Error) ClearAll();
            int radix = Radix(BaseCode);
            int digit = d.Length == 1 && d[0] >= 'A' ? d[0] - 'A' + 10 : (d.Length == 1 ? d[0] - '0' : 0);
            if (digit < 0 || digit >= radix) return;         // 当前进制下无效键：忽略（键本身是灰的）
            if (_fresh) { _entry = d; _fresh = false; }
            else
            {
                string cand = (_entry == "0" ? "" : _entry.Replace("−", "")) + d;
                if (cand.Length > 64) return;                 // 防呆：最多 64 个字符
                _entry = (_entry.StartsWith("−") ? "−" : "") + cand;
                _entry = FormatCurrent(Current);     // 超出当前字长即回绕（8 位 200 → −56）
            }
        }

        public void Op(char op)
        {
            if (Error) return;
            if (_op != '\0' && !_fresh) DoOp();
            _acc = Wrap(Current);
            _op = op;
            _fresh = true;
            _expr = FormatCurrent(_acc) + " " + OpText(op);
        }

        public static string OpText(char op)
        {
            switch (op)
            {
                case '+': return "+";
                case '-': return "−";
                case '*': return "×";
                case '/': return "÷";
                case '&': return "AND";
                case '|': return "OR";
                case '^': return "XOR";
                case 'L': return "LSH";
                case 'R': return "RSH";
                default: return "";
            }
        }

        private void DoOp()
        {
            long b = Current;
            long a = _acc;
            long r;
            switch (_op)
            {
                case '+': r = a + b; break;
                case '-': r = a - b; break;
                case '*': r = a * b; break;
                case '/':
                    if (b == 0) { Fail("不能除以零"); return; }
                    r = a / b; break;
                case '&': r = a & b; break;
                case '|': r = a | b; break;
                case '^': r = a ^ b; break;
                case 'L': r = a << (int)(b & 63); break;
                case 'R': r = (long)((ulong)a >> (int)(b & 63)); break;
                default: r = b; break;
            }
            _entry = FormatCurrent(r);
            _acc = Wrap(r);
        }

        public void Equals()
        {
            if (Error) return;
            if (_op != '\0')
            {
                DoOp();
                _expr = "";
                _op = '\0';
            }
            _fresh = true;
        }

        /// <summary>NOT / 取反（按字长）。</summary>
        public void Not()
        {
            if (Error) return;
            long v = ~Current;
            _entry = FormatCurrent(v);
            _fresh = true;
        }

        public void Negate()
        {
            if (Error) return;
            long v = Wrap(-Current);
            _entry = FormatCurrent(v);
        }

        public void Backspace()
        {
            if (Error) { ClearAll(); return; }
            if (_entry.Length <= 1 || (_entry.Length == 2 && _entry[0] == '−')) _entry = "0";
            else _entry = _entry.Substring(0, _entry.Length - 1);
        }

        /// <summary>v1.6.0：把历史记录里的数值放回输入位（按当前进制/字长重显示）。</summary>
        public void LoadNumber(long v)
        {
            Error = false; ErrorText = "";
            _acc = Wrap(v);
            _op = '\0';
            _expr = "";
            _entry = FormatCurrent(v);
            _fresh = true;
        }

        public void ClearEntry() { _entry = "0"; _fresh = true; Error = false; ErrorText = ""; }

        public void ClearAll()
        {
            _entry = "0"; _acc = 0; _op = '\0'; _fresh = true; _expr = "";
            Error = false; ErrorText = "";
        }

        /// <summary>切进制：把当前值按新进制重新显示（数值不变）。</summary>
        public void SetBase(string code)
        {
            if (code == BaseCode) return;
            long v = Wrap(Current);
            BaseCode = code;
            _entry = FormatCurrent(v);
            _fresh = true;
        }

        /// <summary>切字长：按新字长截断并重显示。</summary>
        public void SetWord(int bits)
        {
            long v = Current;
            Word = bits;
            _entry = FormatCurrent(v);
            _fresh = true;
        }

        /// <summary>其它进制的等值预览（右上小字用）：HEX/DEC/OCT/BIN 四种一起给出。</summary>
        public string PreviewLine()
        {
            long w = Wrap(Current);
            if (BaseCode == "DEC")
                return "HEX " + Format(w & Mask, 16) + "　OCT " + Format(w & Mask, 8);
            return "DEC " + Format(w, 10);
        }

        private void Fail(string why) { Error = true; ErrorText = why; }
    }
}
