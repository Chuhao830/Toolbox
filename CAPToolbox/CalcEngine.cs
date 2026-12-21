using System;
using System.Collections.Generic;
using System.Globalization;

namespace Toolbox
{
    /// <summary>
    /// v1.5.87 计算器内核（纯算法，不依赖 WinForms，便于回归测试直接断言）。
    /// 语义对齐 Windows 10 计算器「标准」模式：
    ///  · 链式连续运算：1 + 2 + 3 = 6（不按乘除优先级，逐次求值）
    ///  · 连按 = 重复上次运算：5 + 3 = = → 11
    ///  · 5 + = → 10（缺省右操作数取左操作数）
    ///  · 换运算符只换符号、不动已算好的中间值
    ///  · % ：正在做加减时取「左操作数的百分比」，乘除时取「当前数 /100」
    ///  · 除零 → 错误态（显示提示、结果归 0，下一次数字键自动复位）
    /// </summary>
    internal sealed class CalcEngine
    {
        private readonly List<double> _mem = new List<double>();

        /// <summary>正在输入的数字串（保留原样，便于退格、补小数点）。</summary>
        public string Entry { get; private set; } = "0";
        /// <summary>显示区上行的表达式回显。</summary>
        public string Expr { get; private set; } = "";
        /// <summary>错误态（除零 / 负数开方）。</summary>
        public bool Error { get; private set; }
        /// <summary>错误提示文字。</summary>
        public string ErrorText { get; private set; } = "";
        /// <summary>记忆值个数与内容（用于显示 M 标记与 M˅ 下拉）。</summary>
        public IReadOnlyList<double> Memory => _mem;

        private double _acc;        // 累积值（左操作数）
        private char _op = '\0';    // 待执行运算符
        private bool _fresh = true; // 下一个数字是否重新起数
        private bool _repeat;       // 是否可重复上次 =
        private char _lastOp = '\0';
        private double _lastOperand;
        private bool _unary;        // 当前 Entry 是「一元运算/百分号」算出来的结果（此时它就是要参与运算的右操作数）

        public double Value => Parse(Entry);

        // ===================== 输入 =====================
        public void Digit(string d)
        {
            if (Error) ClearAll();
            _unary = false;
            if (_fresh || Entry == "0") { Entry = d; _fresh = false; }
            else if (Entry.Length < 18) Entry += d;
        }

        public void Dot()
        {
            if (Error) ClearAll();
            _unary = false;
            if (_fresh) { Entry = "0."; _fresh = false; }
            else if (!Entry.Contains(".")) Entry += ".";
        }

        public void Op(char op)
        {
            if (Error) return;
            double cur = Value;
            if (_op != '\0' && (!_fresh || _unary))
            {
                double r = Apply(_acc, cur, _op);
                if (double.IsNaN(r)) { Fail(); return; }
                _acc = r;
                Entry = N(_acc);
                _unary = false;
            }
            else if (_op == '\0')
            {
                _acc = cur;
            }
            _op = op;
            _fresh = true;
            _repeat = false;
            Expr = N(_acc) + " " + _op;
        }

        public void Equals()
        {
            if (Error) return;
            if (_op != '\0')
            {
                double rhs = (_fresh && !_unary) ? _acc : Value;
                double r = Apply(_acc, rhs, _op);
                if (double.IsNaN(r)) { Fail(); return; }
                Expr = N(_acc) + " " + _op + " " + N(rhs) + " =";
                _lastOp = _op; _lastOperand = rhs; _repeat = true;
                _acc = r;
                Entry = N(r);
                _op = '\0';
                _fresh = true;
                _unary = false;
                return;
            }
            if (_repeat && _lastOp != '\0')
            {
                double cur = Value;
                double r = Apply(cur, _lastOperand, _lastOp);
                if (double.IsNaN(r)) { Fail(); return; }
                Expr = N(cur) + " " + _lastOp + " " + N(_lastOperand) + " =";
                _acc = r;
                Entry = N(r);
                _fresh = true;
            }
        }

        public void Percent()
        {
            if (Error) return;
            double v = Value;
            double r = (_op == '+' || _op == '−') ? _acc * v / 100.0 : v / 100.0;
            Entry = N(r);
            _fresh = true;
            _unary = true;
        }

        public void Negate()
        {
            if (Error) return;
            if (Entry.StartsWith("−")) Entry = Entry.Substring(1);
            else if (Entry != "0") Entry = "−" + Entry;
            _fresh = false;
        }

        public void Backspace()
        {
            if (Error) { ClearAll(); return; }
            if (_fresh) return;
            Entry = Entry.Length > 1 ? Entry.Substring(0, Entry.Length - 1) : "0";
            if (Entry == "−") Entry = "0";
        }

        /// <summary>CE：只清当前输入，保留累积值与待执行运算符。</summary>
        public void ClearEntry()
        {
            Error = false; ErrorText = "";
            Entry = "0";
            _fresh = true;
            _unary = false;
        }

        /// <summary>C：全清（记忆值保留，与 Win10 一致）。</summary>
        public void ClearAll()
        {
            Error = false; ErrorText = "";
            Entry = "0";
            _acc = 0;
            _op = '\0';
            _fresh = true;
            _repeat = false;
            _lastOp = '\0';
            _lastOperand = 0;
            _unary = false;
            Expr = "";
        }

        public void Reciprocal()
        {
            if (Error) return;
            double v = Value;
            if (v == 0) { Fail("不能除以零"); return; }
            Entry = N(1.0 / v);
            _fresh = true;
            _unary = true;
            Expr = "1/(" + N(v) + ")";
        }

        public void Square()
        {
            if (Error) return;
            double v = Value;
            Entry = N(v * v);
            _fresh = true;
            _unary = true;
            Expr = "sqr(" + N(v) + ")";
        }

        public void Sqrt()
        {
            if (Error) return;
            double v = Value;
            if (v < 0) { Fail("负数不能开方"); return; }
            Entry = N(Math.Sqrt(v));
            _fresh = true;
            _unary = true;
            Expr = "√(" + N(v) + ")";
        }

        // ===================== 记忆 =====================
        public void MemStore() => _mem.Add(Value);

        public void MemRecall()
        {
            if (_mem.Count == 0) return;
            Entry = N(_mem[_mem.Count - 1]);
            _fresh = true;
            _unary = true;
        }

        public void MemAdd()
        {
            if (_mem.Count == 0) _mem.Add(0);
            _mem[_mem.Count - 1] += Value;
        }

        public void MemSub()
        {
            if (_mem.Count == 0) _mem.Add(0);
            _mem[_mem.Count - 1] -= Value;
        }

        public void MemClear() => _mem.Clear();

        /// <summary>回填某个记忆值（M˅ 下拉选中）。</summary>
        public void MemPick(double v) { Entry = N(v); _fresh = true; _unary = true; }

        private void Fail(string msg = "不能除以零")
        {
            Error = true;
            ErrorText = msg;
            _unary = false;
            Entry = "0";
            _fresh = true;
            _op = '\0';
            Expr = msg;
        }

        // ===================== 纯函数 =====================
        internal static double Apply(double a, double b, char op)
        {
            switch (op)
            {
                case '+': return a + b;
                case '−': return a - b;
                case '×': return a * b;
                case '÷': return b == 0 ? double.NaN : a / b;
            }
            return b;
        }

        /// <summary>结果/中间值格式化：最多 12 位小数、去尾 0；极大极小转科学计数；负号用排版减号 −。</summary>
        internal static string N(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            if (Math.Abs(v) < 1e-12) v = 0;
            double a = Math.Abs(v);
            if (a != 0 && (a >= 1e15 || a < 1e-9))
                return v.ToString("0.########E+0", CultureInfo.InvariantCulture).Replace("-", "−");
            string s = v.ToString("0.############", CultureInfo.InvariantCulture);
            if (s == "-0") s = "0";
            return s.Replace("-", "−");
        }

        private static double Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string t = s.Replace("−", "-");
            return double.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }

        /// <summary>显示用：错误态显示 0，否则原样显示输入串（负号已统一成 −）。</summary>
        internal static string Norm(string entry, bool error)
        {
            if (error) return "0";
            return string.IsNullOrEmpty(entry) ? "0" : entry;
        }
    }
}
