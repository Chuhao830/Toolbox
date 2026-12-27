using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Toolbox
{
    /// <summary>
    /// v1.6.0 科学模式内核：表达式式状态机 + 递归下降求值。
    /// 支持 + − × ÷ ^ mod、括号、一元正负、阶乘 !、常数 π e、
    /// 三角与反三角（DEG/RAD 可切）、双曲、ln/log、√。纯算法，无 WinForms 依赖，可回归。
    /// </summary>
    internal class SciEngine
    {
        public bool Deg = true;                 // true = 角度制
        public bool Error;
        public string ErrorText = "";

        private string _prefix = "";            // 已确定的表达式（含运算符/左括号/函数名）
        private string _cur = "";               // 正在输入的数
        private bool _justEq;

        public string Expr
        {
            get { return _prefix + _cur; }
        }

        /// <summary>当前显示的数值：能算就显示预览值，算不了就把当前的数原样显示。</summary>
        public string Value
        {
            get
            {
                if (Error) return ErrorText;
                string full = _prefix + _cur;
                if (full.Length == 0) return "0";
                if (!EndsWithNumber(full)) return LastValueText();
                double v;
                if (TryEval(full, Deg, out v)) return Num(v);
                return Num(ParseNumber(_cur));
            }
        }

        private string _lastValue = "0";
        private string LastValueText() { return _lastValue; }

        private static bool EndsWithNumber(string s)
        {
            if (s.Length == 0) return false;
            char c = s[s.Length - 1];
            return (c >= '0' && c <= '9') || c == '.' || c == ')' || c == '!' || c == 'π' || c == 'e';
        }

        // ---------------- 输入 ----------------
        public void Digit(string d)
        {
            if (Error) { ClearAll(); }
            if (_justEq) { _prefix = ""; _cur = ""; _justEq = false; }
            if (_cur == "0") _cur = d;
            else _cur += d;
        }

        public void Dot()
        {
            if (Error) ClearAll();
            if (_justEq) { _prefix = ""; _cur = "0"; _justEq = false; }
            if (_cur.IndexOf('.') >= 0) return;
            _cur = _cur.Length == 0 ? "0." : _cur + ".";
        }

        public void Const(string name)
        {
            if (Error) ClearAll();
            if (_justEq) { _prefix = ""; _justEq = false; }
            if (_cur.Length > 0) Commit();
            _cur = name == "π" ? Num(Math.PI) : Num(Math.E);
        }

        public void Op(char op)
        {
            if (Error) return;
            _justEq = false;
            if (_cur.Length > 0) Commit();
            else if (_prefix.Length > 0)
            {
                char last = _prefix[_prefix.Length - 1];
                if (last == '×' || last == '÷' || last == '−' || last == '+' || last == '^')
                    _prefix = _prefix.Substring(0, _prefix.Length - 1);   // 连按运算符只保留最后一个
            }
            _prefix += op;
        }

        public void Open()
        {
            if (Error) ClearAll();
            if (_justEq) { _prefix = ""; _cur = ""; _justEq = false; }
            if (_cur.Length > 0) { _prefix += _cur + "×"; _cur = ""; }
            _prefix += "(";
        }

        public void Close()
        {
            if (Error) return;
            if (_cur.Length > 0) Commit();
            if (Count(_prefix, '(') > Count(_prefix, ')')) _prefix += ")";
        }

        /// <summary>一元函数：立刻作用在当前数值上（与 Windows 计算器一致）。</summary>
        public void Unary(string name)
        {
            if (Error) return;
            double v = CurrentValue();
            if (double.IsNaN(v)) { Fail("输入无效"); return; }
            double r;
            if (!TryUnary(name, v, Deg, out r)) { Fail("函数无定义"); return; }
            _cur = Num(r); _prefix = _prefix; _justEq = false;
            _lastValue = _cur;
        }

        public void Factorial()
        {
            if (Error) return;
            double v = CurrentValue();
            if (v < 0 || Math.Abs(v - Math.Round(v)) > 1e-9 || v > 170) { Fail("阶乘超出范围"); return; }
            double r = 1;
            for (int i = 2; i <= (int)Math.Round(v); i++) r *= i;
            _cur = Num(r);
            _lastValue = _cur;
        }

        public void Negate()
        {
            if (Error) return;
            if (_cur.Length == 0) { _cur = "−"; return; }
            if (_cur[0] == '−') _cur = _cur.Substring(1);
            else _cur = "−" + _cur;
        }

        public void Percent()
        {
            if (Error) return;
            double v = CurrentValue();
            _cur = Num(v / 100.0);
            _lastValue = _cur;
        }

        public void Backspace()
        {
            if (Error) { ClearAll(); return; }
            if (_justEq) { _prefix = ""; _justEq = false; }
            if (_cur.Length > 0) _cur = _cur.Substring(0, _cur.Length - 1);
            else if (_prefix.Length > 0) _prefix = _prefix.Substring(0, _prefix.Length - 1);
        }

        /// <summary>v1.6.0：把历史记录里的数值放回输入位。</summary>
        public void LoadNumber(double v)
        {
            Error = false; ErrorText = "";
            _prefix = "";
            _cur = Num(v);
            _justEq = false;
            _lastValue = _cur;
        }

        public void ClearEntry()
        {
            if (Error) { ClearAll(); return; }
            _cur = "";
        }

        public void ClearAll()
        {
            _prefix = ""; _cur = ""; _justEq = false;
            Error = false; ErrorText = ""; _lastValue = "0";
        }

        public void Equals()
        {
            if (Error) return;
            string full = _prefix + _cur;
            if (full.Length == 0) return;
            while (Count(full, '(') > Count(full, ')')) full += ")";
            double v;
            if (!TryEval(full, Deg, out v)) { Fail("表达式无效"); return; }
            _lastValue = Num(v);
            _cur = _lastValue;
            _prefix = "";
            _justEq = true;
        }

        // ---------------- 内部 ----------------
        private void Commit()
        {
            _lastValue = Num(ParseNumber(_cur));
            _prefix += _cur;
            _cur = "";
        }

        private double CurrentValue()
        {
            if (_cur.Length > 0) return ParseNumber(_cur);
            double v;
            if (_prefix.Length > 0 && TryEval(_prefix, Deg, out v)) return v;
            double last;
            return double.TryParse(_lastValue, NumberStyles.Float, CultureInfo.InvariantCulture, out last) ? last : 0;
        }

        private void Fail(string why)
        {
            Error = true; ErrorText = why;
        }

        private static int Count(string s, char c)
        {
            int n = 0;
            foreach (var ch in s) if (ch == c) n++;
            return n;
        }

        internal static double ParseNumber(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            s = s.Replace('−', '-');
            double v;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        /// <summary>数值格式化：12 位有效小数、去尾 0、负号用排版减号。</summary>
        public static string Num(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "错误";
            if (Math.Abs(v) < 1e-14) v = 0;
            double a = Math.Abs(v);
            string s;
            if (a >= 1e15 || (a > 0 && a < 1e-9))
                s = v.ToString("0.##########E+0", CultureInfo.InvariantCulture);
            else
                s = v.ToString("0.###########", CultureInfo.InvariantCulture);
            return s.Replace('-', '−');
        }

        // ================= 求值器 =================
        internal static bool TryEval(string s, bool deg, out double result)
        {
            result = 0;
            try
            {
                var p = new Parser(s, deg);
                double v = p.ParseExpr();
                p.SkipSpace();
                if (!p.AtEnd) return false;
                if (double.IsNaN(v) || double.IsInfinity(v)) return false;
                result = v;
                return true;
            }
            catch { return false; }
        }

        internal static bool TryUnary(string name, double v, bool deg, out double r)
        {
            r = 0;
            double x = deg ? v * Math.PI / 180.0 : v;
            switch (name)
            {
                case "sin": r = Math.Sin(x); break;
                case "cos": r = Math.Cos(x); break;
                case "tan": r = Math.Tan(x); break;
                case "sinh": r = Math.Sinh(v); break;
                case "cosh": r = Math.Cosh(v); break;
                case "tanh": r = Math.Tanh(v); break;
                case "asin":
                    if (v < -1 || v > 1) return false;
                    r = Math.Asin(v); if (deg) r = r * 180.0 / Math.PI; break;
                case "acos":
                    if (v < -1 || v > 1) return false;
                    r = Math.Acos(v); if (deg) r = r * 180.0 / Math.PI; break;
                case "atan":
                    r = Math.Atan(v); if (deg) r = r * 180.0 / Math.PI; break;
                case "ln":
                    if (v <= 0) return false;
                    r = Math.Log(v); break;
                case "log":
                    if (v <= 0) return false;
                    r = Math.Log10(v); break;
                case "sqrt":
                    if (v < 0) return false;
                    r = Math.Sqrt(v); break;
                case "sqr": r = v * v; break;
                case "cube": r = v * v * v; break;
                case "recip":
                    if (v == 0) return false;
                    r = 1.0 / v; break;
                case "cubeRoot": r = AppEnv.Cbrt(v); break;
                default: return false;
            }
            return !double.IsNaN(r) && !double.IsInfinity(r);
        }

        private sealed class Parser
        {
            private readonly string _s;
            private readonly bool _deg;
            private int _i;
            public Parser(string s, bool deg) { _s = s; _deg = deg; }

            public bool AtEnd { get { SkipSpace(); return _i >= _s.Length; } }

            public void SkipSpace() { while (_i < _s.Length && _s[_i] == ' ') _i++; }

            private char Peek { get { SkipSpace(); return _i < _s.Length ? _s[_i] : '\0'; } }

            public double ParseExpr()
            {
                double v = ParseTerm();
                while (true)
                {
                    char c = Peek;
                    if (c == '+' || c == '−' || c == '-')
                    {
                        _i++;
                        double r = ParseTerm();
                        v = (c == '+') ? v + r : v - r;
                    }
                    else return v;
                }
            }

            private double ParseTerm()
            {
                double v = ParseUnary();
                while (true)
                {
                    char c = Peek;
                    if (c == '×' || c == '*' || c == '÷' || c == '/' || c == '%' || c == 'm' || c == 'n')
                    {
                        string word = "";
                        int save = _i;
                        SkipSpace();
                        if (_i < _s.Length && (char.IsLetter(_s[_i])))
                        {
                            int st = _i;
                            while (_i < _s.Length && char.IsLetter(_s[_i])) _i++;
                            word = _s.Substring(st, _i - st);
                        }
                        if (word == "mod")
                        {
                            double r = ParseUnary();
                            if (r == 0) throw new DivideByZeroException();
                            v = v % r;
                            continue;
                        }
                        _i = save;
                        c = Peek;
                        if (c != '×' && c != '*' && c != '÷' && c != '/' && c != '%') return v;
                        _i++;
                        if (c == '%')                       // v1.6.0：% 在表达式里按取模算（100 分母的百分比另有 Percent()）
                        {
                            double md = ParseUnary();
                            if (md == 0) throw new DivideByZeroException();
                            v = v % md;
                            continue;
                        }
                        double r2 = ParseUnary();
                        if (c == '÷' || c == '/')
                        {
                            if (r2 == 0) throw new DivideByZeroException();
                            v = v / r2;
                        }
                        else v = v * r2;
                    }
                    else return v;
                }
            }

            private double ParseUnary()
            {
                char c = Peek;
                if (c == '−' || c == '-') { _i++; return -ParseUnary(); }
                if (c == '+') { _i++; return ParseUnary(); }
                return ParsePower();
            }

            private double ParsePower()
            {
                double v = ParsePostfix();
                if (Peek == '^')
                {
                    _i++;
                    double e = ParseUnary();      // 右结合
                    return Math.Pow(v, e);
                }
                return v;
            }

            private double ParsePostfix()
            {
                double v = ParsePrimary();
                while (Peek == '!')
                {
                    _i++;
                    if (v < 0 || Math.Abs(v - Math.Round(v)) > 1e-9 || v > 170) throw new Exception("阶乘");
                    double r = 1;
                    for (int k = 2; k <= (int)Math.Round(v); k++) r *= k;
                    v = r;
                }
                return v;
            }

            private double ParsePrimary()
            {
                SkipSpace();
                if (_i >= _s.Length) throw new Exception("意外结束");
                char c = _s[_i];
                if (c == '(')
                {
                    _i++;
                    double v = ParseExpr();
                    SkipSpace();
                    if (_i < _s.Length && _s[_i] == ')') _i++;
                    return v;
                }
                if (c == 'π') { _i++; return Math.PI; }
                if (char.IsLetter(c))
                {
                    int st = _i;
                    while (_i < _s.Length && char.IsLetter(_s[_i])) _i++;
                    string name = _s.Substring(st, _i - st);
                    if (name == "e") return Math.E;
                    SkipSpace();
                    double arg;
                    if (_i < _s.Length && _s[_i] == '(')
                    {
                        _i++;
                        arg = ParseExpr();
                        SkipSpace();
                        if (_i < _s.Length && _s[_i] == ')') _i++;
                    }
                    else
                    {
                        arg = ParseUnary();
                    }
                    double r;
                    if (!TryUnary(name, arg, _deg, out r)) throw new Exception("函数 " + name);
                    return r;
                }
                int s0 = _i;
                while (_i < _s.Length && (char.IsDigit(_s[_i]) || _s[_i] == '.')) _i++;
                if (_i == s0) throw new Exception("无法识别");
                return double.Parse(_s.Substring(s0, _i - s0), CultureInfo.InvariantCulture);
            }
        }
    }
}
