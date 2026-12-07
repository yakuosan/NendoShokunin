using System;
using System.Collections.Generic;

namespace Nendo.Core
{
    /// <summary>画面の文の表（R-TECH-08）。CSV：key,ja,en。値の中の「,」は「\,」と書く。</summary>
    public sealed class TextTable
    {
        public enum Lang { Ja, En }
        readonly Dictionary<string, string[]> rows = new Dictionary<string, string[]>();
        public Lang Current = Lang.Ja;
        public IEnumerable<string> Keys => rows.Keys;

        public static TextTable Parse(string csv)
        {
            var t = new TextTable();
            var lines = csv.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (i == 0 || line.Trim().Length == 0 || line.StartsWith("#")) continue;
                var cols = SplitEscaped(line);
                if (cols.Count < 3) throw new FormatException($"line {i + 1}: need key,ja,en");
                if (t.rows.ContainsKey(cols[0])) throw new FormatException($"line {i + 1}: duplicate key {cols[0]}");
                t.rows[cols[0]] = new[] { cols[1], cols[2] };
            }
            return t;
        }

        static List<string> SplitEscaped(string line)
        {
            var list = new List<string>();
            var cur = new System.Text.StringBuilder();
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\\' && i + 1 < line.Length && line[i + 1] == ',') { cur.Append(','); i++; }
                else if (c == ',') { list.Add(cur.ToString()); cur.Clear(); }
                else cur.Append(c);
            }
            list.Add(cur.ToString());
            return list;
        }

        public bool Has(string key) => rows.ContainsKey(key);

        public string Get(string key) => Get(key, Current);

        public string Get(string key, Lang lang)
        {
            if (!rows.TryGetValue(key, out var v)) return "#" + key;
            return v[(int)lang];
        }

        /// <summary>ブラウザの言語（"ja-JP" など）から、最初の言語を選ぶ。</summary>
        public static Lang FromBrowser(string browserLang) =>
            !string.IsNullOrEmpty(browserLang) && browserLang.StartsWith("ja", StringComparison.OrdinalIgnoreCase) ? Lang.Ja : Lang.En;
    }
}
