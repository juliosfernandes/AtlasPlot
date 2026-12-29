using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// A column of a ListBox, a TreeView or a DataGrid as the designer file writes it:
    /// <c>this.list.Columns.Add(new DataGridColumn("Name", 120f, true) { MinWidth = 40f });</c>
    /// </summary>
    public sealed class ColumnSpec
    {
        /// <summary>The title in the header.</summary>
        public string Header = "";

        /// <summary>Pixels; 0: what is left.</summary>
        public float Width;

        /// <summary>The narrowest the column gets (30 by default).</summary>
        public float MinWidth = 30;

        /// <summary>The texts at the right of the cells.</summary>
        public bool AlignRight;

        /// <summary>Not edited in a DataGrid.</summary>
        public bool IsReadOnly;

        /// <summary>The user can drag its line (true by default).</summary>
        public bool CanUserResize = true;

        /// <summary>Shown (true by default).</summary>
        public bool IsVisible = true;

        /// <summary>The property of each object of the ItemsSource it shows (<c>Binding = new Binding("Steps")</c>), or null.</summary>
        public string BindingPath;

        /// <summary>A copy.</summary>
        public ColumnSpec Clone() { return (ColumnSpec)MemberwiseClone(); }

        private static string Number(float v) { return v.ToString("R", CultureInfo.InvariantCulture) + "f"; }

        /// <summary>The statement that adds the column to <paramref name="field"/> (no semicolon).</summary>
        public string Write(string field)
        {
            var args = new List<string> { CSharpText.Quote(Header ?? "") };
            if (Width != 0 || AlignRight) args.Add(Number(Width));
            if (AlignRight) args.Add("true");
            var set = new List<string>();
            if (MinWidth != 30) set.Add("MinWidth = " + Number(MinWidth));
            if (IsReadOnly) set.Add("IsReadOnly = true");
            if (!CanUserResize) set.Add("CanUserResize = false");
            if (!IsVisible) set.Add("IsVisible = false");
            if (!string.IsNullOrEmpty(BindingPath)) set.Add("Binding = new Binding(" + CSharpText.Quote(BindingPath) + ")");
            return "this." + field + ".Columns.Add(new DataGridColumn(" + string.Join(", ", args) + ")" + (set.Count > 0 ? " { " + string.Join(", ", set) + " }" : "") + ")";
        }

        /// <summary>A statement on the columns of <paramref name="field"/>: Columns.Add(...), Columns.Clear()...</summary>
        public static Regex Statement(string field)
        {
            return new Regex(@"^\s*this\." + Regex.Escape(field) + @"\.Columns\.(Add|AddRange|Clear|Insert)\s*\(");
        }

        /// <summary>The column a statement adds, or null when it says more than <see cref="Write"/> does (or is not one).</summary>
        public static ColumnSpec Read(string statement)
        {
            string s = statement.Trim().TrimEnd(';').Trim();
            Match m = Regex.Match(s, @"\.Columns\.Add\(\s*new\s+(?:[\w.]+\.)?DataGridColumn\s*\(");
            if (!m.Success) return null;
            int open = m.Index + m.Length - 1, close = CSharpText.Matching(s, open);
            if (close < 0) return null;
            var spec = new ColumnSpec();
            List<string> args = CSharpText.SplitTopLevel(s.Substring(open + 1, close - open - 1), ',').Select(a => a.Trim()).Where(a => a.Length > 0).ToList();
            if (args.Count == 0 || args.Count > 3) return null;
            for (int i = 0; i < args.Count; i++)
            {
                string a = args[i];
                int colon = a.IndexOf(':');
                string name = i == 0 ? "header" : i == 1 ? "width" : "alignRight";
                if (colon > 0 && CSharpText.IsIdentifier(a.Substring(0, colon).Trim()) && !a.StartsWith("\"", StringComparison.Ordinal))
                {
                    name = a.Substring(0, colon).Trim();
                    a = a.Substring(colon + 1).Trim();
                }
                if (!Set(spec, name, a)) return null;
            }
            string rest = s.Substring(close + 1).Trim();
            if (rest.StartsWith("{", StringComparison.Ordinal))
            {
                int end = CSharpText.Matching(rest, 0);
                if (end < 0) return null;
                foreach (string init in CSharpText.SplitTopLevel(rest.Substring(1, end - 1), ',').Select(x => x.Trim()).Where(x => x.Length > 0))
                {
                    int eq = init.IndexOf('=');
                    if (eq < 0) return null;
                    string name = init.Substring(0, eq).Trim(), value = init.Substring(eq + 1).Trim();
                    // Binding = new Binding("Path"): the path alone (more than that is kept as written)
                    Match binding = Regex.Match(value, @"^new\s+(?:[\w.]+\.)?Binding\s*\(\s*(@?""(?:[^""\\]|\\.)*"")\s*\)$");
                    if (name == "Binding" && binding.Success) { spec.BindingPath = CSharpText.Unquote(binding.Groups[1].Value); if (spec.BindingPath == null) return null; continue; }
                    if (!Set(spec, name, value)) return null;
                }
                rest = rest.Substring(end + 1).Trim();
            }
            return rest == ")" ? spec : null;
        }

        private static bool Set(ColumnSpec spec, string name, string value)
        {
            float f;
            switch (name)
            {
                case "header": case "Header":
                    if (!value.StartsWith("\"", StringComparison.Ordinal) && !value.StartsWith("@\"", StringComparison.Ordinal)) return false;
                    spec.Header = CSharpText.Unquote(value);
                    return spec.Header != null;
                case "width": case "Width":
                    if (!TryNumber(value, out f)) return false;
                    spec.Width = f;
                    return true;
                case "MinWidth":
                    if (!TryNumber(value, out f)) return false;
                    spec.MinWidth = f;
                    return true;
                case "alignRight": case "AlignRight": return TryBool(value, out spec.AlignRight);
                case "IsReadOnly": return TryBool(value, out spec.IsReadOnly);
                case "CanUserResize": return TryBool(value, out spec.CanUserResize);
                case "IsVisible": return TryBool(value, out spec.IsVisible);
                default: return false;
            }
        }

        private static bool TryNumber(string s, out float f)
        {
            s = s.Trim().TrimEnd('f', 'F', 'd', 'D', 'm', 'M');
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f);
        }

        private static bool TryBool(string s, out bool b)
        {
            b = s == "true";
            return s == "true" || s == "false";
        }
    }
}
