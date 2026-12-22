using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Toolbox
{
    /// <summary>
    /// v1.6.0 计算器历史记录：按下「=」时记一条「表达式 / 结果」，最多保留 60 条，最近的在最上面。
    /// 落盘到 data\calc_history.txt（每行一条，制表符分隔，纯文本、无第三方依赖、单文件发布安全）。
    /// 只做纯数据，无 WinForms 依赖，可回归。
    /// </summary>
    internal static class CalcHistory
    {
        public sealed class Item
        {
            public string Expr = "";
            public string Value = "";
            public string Time = "";
        }

        private const int Max = 60;
        private static List<Item> _items;
        private static bool _dirty;

        /// <summary>回归用例可改写到临时文件，避免污染真实 data 目录。</summary>
        public static string OverridePath = null;

        public static string FilePath
        {
            get
            {
                if (!string.IsNullOrEmpty(OverridePath)) return OverridePath;
                try
                {
                    return Path.Combine(StoreDir(), "calc_history.txt");
                }
                catch { return null; }
            }
        }

        /// <summary>
        /// v1.6.1（用户：单文件 exe 同目录冒出了以前没有的 data 文件夹）：
        /// 便携版（exe 旁有 Toolbox.dll）→ exe\data；单文件版 → %LocalAppData%\Toolbox。
        /// 这里不反向依赖 AppConfig（它引用 DiagLog，回归工程链接不了），保持同一套判断即可。
        /// </summary>
        private static string StoreDir()
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(Environment.ProcessPath); } catch { }
            if (string.IsNullOrEmpty(dir)) dir = AppContext.BaseDirectory;
            bool single = !File.Exists(Path.Combine(dir, "Toolbox.dll"));
            if (!single) return Path.Combine(dir, "data");
            try
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Toolbox");
            }
            catch { return Path.Combine(dir, "data"); }
        }

        public static int Count { get { return Load().Count; } }

        public static List<Item> All { get { return Load(); } }

        public static void Add(string expr, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            var list = Load();
            list.Insert(0, new Item
            {
                Expr = (expr ?? "").Trim(),
                Value = value.Trim(),
                Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
            });
            while (list.Count > Max) list.RemoveAt(list.Count - 1);
            _dirty = true;
            Save();
        }

        public static void Clear()
        {
            Load().Clear();
            _dirty = true;
            Save();
        }

        private static List<Item> Load()
        {
            if (_items != null) return _items;
            _items = new List<Item>();
            try
            {
                string f = FilePath;
                if (f != null && File.Exists(f))
                {
                    foreach (var line in File.ReadAllLines(f, Encoding.UTF8))
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        var parts = line.Split('\t');
                        if (parts.Length < 2) continue;
                        _items.Add(new Item
                        {
                            Expr = parts[0],
                            Value = parts[1],
                            Time = parts.Length > 2 ? parts[2] : ""
                        });
                    }
                }
            }
            catch { _items = new List<Item>(); }
            return _items;
        }

        private static void Save()
        {
            if (!_dirty) return;
            _dirty = false;
            try
            {
                string f = FilePath;
                if (f == null) return;
                string dir = Path.GetDirectoryName(f);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                foreach (var it in _items)
                    sb.Append(it.Expr).Append('\t').Append(it.Value).Append('\t').Append(it.Time).Append("\r\n");
                File.WriteAllText(f, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>清掉内存缓存（切肤/回归用例重置用）。</summary>
        public static void ResetCache() { _items = null; _dirty = false; }
    }
}
