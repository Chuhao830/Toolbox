using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Toolbox
{
    /// <summary>
    /// v1.6.0 实时汇率：以人民币为基准，拉 open.er-api.com（免 key）的公开汇率。
    /// 拿到后写 data\rates.json 缓存；断网时用缓存并在界面标注汇率时间。
    /// 所有异常都吞掉——汇率拿不到不能让单位换算页报错。
    /// </summary>
    internal static class CurrencyRates
    {
        /// <summary>顺序即下拉顺序：人民币打头，其余按常用度排。</summary>
        public static readonly string[] Order =
        {
            "CNY", "USD", "EUR", "JPY", "HKD", "TWD", "GBP", "KRW", "AUD", "CAD",
            "CHF", "SGD", "THB", "RUB", "INR", "AED", "MYR", "IDR", "PHP", "VND",
            "NZD", "TRY", "SEK", "NOK", "PLN", "MXN", "BRL", "ZAR", "SAR", "ILS"
        };

        private static readonly Dictionary<string, string> CnName = new Dictionary<string, string>
        {
            { "CNY", "人民币" }, { "USD", "美元" }, { "EUR", "欧元" }, { "JPY", "日元" },
            { "HKD", "港币" }, { "TWD", "新台币" }, { "GBP", "英镑" }, { "KRW", "韩元" },
            { "AUD", "澳元" }, { "CAD", "加元" }, { "CHF", "瑞士法郎" }, { "SGD", "新加坡元" },
            { "THB", "泰铢" }, { "RUB", "卢布" }, { "INR", "印度卢比" }, { "AED", "阿联酋迪拉姆" },
            { "MYR", "马来西亚林吉特" }, { "IDR", "印尼盾" }, { "PHP", "菲律宾比索" }, { "VND", "越南盾" },
            { "NZD", "新西兰元" }, { "TRY", "土耳其里拉" }, { "SEK", "瑞典克朗" }, { "NOK", "挪威克朗" },
            { "PLN", "波兰兹罗提" }, { "MXN", "墨西哥比索" }, { "BRL", "巴西雷亚尔" }, { "ZAR", "南非兰特" },
            { "SAR", "沙特里亚尔" }, { "ILS", "以色列谢克尔" }
        };

        /// <summary>1 CNY = Rates[币种]。</summary>
        private static readonly Dictionary<string, double> Rates = new Dictionary<string, double>();

        public static DateTime Stamp { get; private set; } = DateTime.MinValue;   // 汇率时间（本地时间）
        public static string LastError { get; private set; } = "";
        public static bool Busy { get; private set; }
        public static bool HasData { get { return Rates.Count > 0; } }

        /// <summary>汇率更新完毕（联网成功或读缓存完成）。UI 收到后重建货币分组。</summary>
        public static event Action Updated;

        private static bool _inited;

        private static string CachePath
        {
            get { return Path.Combine(AppConfig.DataDir, "rates.json"); }
        }

        /// <summary>启动时读本地缓存（同步、极快），过期则后台补一次。</summary>
        public static void EnsureLoaded()
        {
            if (_inited) return;
            _inited = true;
            LoadCache();
            if (Stamp == DateTime.MinValue || (DateTime.Now - Stamp).TotalHours >= 24)
                RefreshAsync();
        }

        private static void LoadCache()
        {
            try
            {
                if (!File.Exists(CachePath)) return;
                using (var doc = JsonDocument.Parse(File.ReadAllText(CachePath)))
                {
                    var root = doc.RootElement;
                    if (root.TryGetProperty("time", out var t) &&
                        DateTime.TryParse(t.GetString(), CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeLocal, out var when))
                        Stamp = when;
                    if (root.TryGetProperty("rates", out var rs))
                    {
                        foreach (var p in rs.EnumerateObject())
                        {
                            if (p.Value.TryGetDouble(out double v) && v > 0) Rates[p.Name] = v;
                        }
                    }
                }
            }
            catch (Exception ex) { LastError = "读缓存失败：" + ex.Message; }
        }

        /// <summary>联网刷新（后台线程发起，回调在调用方线程上下文里不合适，UI 自己 Invoke）。</summary>
        public static void RefreshAsync()
        {
            if (Busy) return;
            Busy = true;
            Task.Run(() =>
            {
                try
                {
                    using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) })
                    {
                        http.DefaultRequestHeaders.Add("User-Agent", "Toolbox/1.6");
                        string json = http.GetStringAsync("https://open.er-api.com/v6/latest/CNY")
                                          .GetAwaiter().GetResult();
                        using (var doc = JsonDocument.Parse(json))
                        {
                            var root = doc.RootElement;
                            string result = root.TryGetProperty("result", out var r) ? r.GetString() : "";
                            if (result != "success")
                                throw new Exception("接口返回 " + (result == "" ? "未知" : result));
                            if (root.TryGetProperty("rates", out var rs))
                            {
                                var got = new Dictionary<string, double>();
                                foreach (var p in rs.EnumerateObject())
                                    if (p.Value.TryGetDouble(out double v) && v > 0) got[p.Name] = v;
                                if (got.Count > 0)
                                {
                                    lock (Rates)
                                    {
                                        Rates.Clear();
                                        foreach (var kv in got) Rates[kv.Key] = kv.Value;
                                    }
                                    Stamp = DateTime.Now;
                                    LastError = "";
                                    SaveCache();
                                }
                            }
                        }
                    }
                }
                catch (Exception ex) { LastError = "取汇率失败：" + ex.Message; }
                finally
                {
                    Busy = false;
                    var h = Updated;
                    if (h != null) { try { h(); } catch { } }
                }
            });
        }

        private static void SaveCache()
        {
            try
            {
                Directory.CreateDirectory(AppConfig.DataDir);
                var obj = new Dictionary<string, object>
                {
                    { "time", Stamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) }
                };
                var rs = new Dictionary<string, double>();
                lock (Rates) { foreach (var kv in Rates) rs[kv.Key] = kv.Value; }
                obj["rates"] = rs;
                File.WriteAllText(CachePath, JsonSerializer.Serialize(obj,
                    new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        /// <summary>汇率时间文案，例如「汇率时间 2026-12-22 19:40」；没有数据时提示未获取。</summary>
        public static string StampText
        {
            get
            {
                if (Stamp == DateTime.MinValue) return "汇率未获取";
                var txt = "汇率时间 " + Stamp.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                if ((DateTime.Now - Stamp).TotalHours >= 24) txt += "（已过期）";
                return txt;
            }
        }

        /// <summary>按利率取某币种「1 外币 = ? 人民币」的倒数关系用的原始系数（1 CNY = rate）。</summary>
        public static bool TryRate(string code, out double rate)
        {
            rate = 0;
            if (string.IsNullOrEmpty(code)) return false;
            lock (Rates) { return Rates.TryGetValue(code, out rate) && rate > 0; }
        }

        public static string NameOf(string code)
        {
            string n;
            return CnName.TryGetValue(code, out n) ? n : code;
        }

        /// <summary>用当前汇率拼出「货币」分组；没有汇率数据时返回只含人民币的占位分组。</summary>
        public static UnitTab.G BuildGroup()
        {
            var g = new UnitTab.G { Name = "货币", BaseName = "CNY", DefRight = 1 };
            var codes = new List<string>();
            foreach (var c in Order) if (c == "CNY" || TryRate(c, out _)) codes.Add(c);
            if (codes.Count <= 1) codes = new List<string> { "CNY" };
            foreach (var code in codes)
            {
                string c = code;
                double rate;
                if (c == "CNY") rate = 1;
                else if (!TryRate(c, out rate)) rate = 1;
                double rr = rate;
                g.Units.Add(new UnitTab.U
                {
                    Cn = NameOf(c), Sym = c,
                    ToBase = x => x / rr,       // 外币 → 人民币
                    FromBase = x => x * rr      // 人民币 → 外币
                });
            }
            return g;
        }
    }
}
