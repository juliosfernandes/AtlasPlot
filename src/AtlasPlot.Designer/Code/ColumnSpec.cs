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

        /// <summary>
        /// The type of the column: "" (DataGridColumn, a text), "Text" (DataGridTextColumn), "CheckBox", "ComboBox", "Numeric"
        /// or "Date" (DataGrid…Column).
        /// </summary>
        public string Kind = "";

        /// <summary>The kinds <see cref="Kind"/> takes, in the order the editor offers them.</summary>
        public static readonly string[] Kinds = { "", "Text", "CheckBox", "ComboBox", "Numeric", "Date" };

        /// <summary>A check box column: the third state, neither.</summary>
        public bool IsThreeState;

        /// <summary>A list column: its options, as texts (<c>ItemsSource = new[] { "A", "B" }</c>; null: none written, an enum's values).</summary>
        public string[] Options;

        /// <summary>A list column: what each option shows (<c>DisplayMemberBinding = new Binding("Name")</c>), or null.</summary>
        public string DisplayPath;

        /// <summary>A number column: its range (null: none), step, decimal places (-1: as the number has) and unit.</summary>
        public double? Minimum, Maximum;

        /// <summary>A number column: what ↑ and ↓ add.</summary>
        public double Increment = 1;

        /// <summary>A number column: the digits after the point (-1: as many as the number has).</summary>
        public int DecimalPlaces = -1;

        /// <summary>A number column: the unit after the number, or null.</summary>
        public string Unit;

        /// <summary>A date column: the hour and minutes too.</summary>
        public bool ShowTime;

        /// <summary>A date column: how the dates are written (.NET), or null.</summary>
        public string DateFormat;

        // the alignment a column of this kind has by itself (a number: to the right)
        private bool AlignsRightByDefault { get { return Kind == "Numeric"; } }

        private static string Double(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }

        /// <summary>A copy.</summary>
        public ColumnSpec Clone() { return (ColumnSpec)MemberwiseClone(); }

        private static string Number(float v) { return v.ToString("R", CultureInfo.InvariantCulture) + "f"; }

        /// <summary>The statement that adds the column to <paramref name="field"/> (no semicolon).</summary>
        public string Write(string field)
        {
            var args = new List<string> { CSharpText.Quote(Header ?? "") };
            bool typed = !string.IsNullOrEmpty(Kind);
            if (Width != 0 || (!typed && AlignRight)) args.Add(Number(Width));
            if (!typed && AlignRight) args.Add("true");
            var set = new List<string>();
            if (typed && AlignRight != AlignsRightByDefault) set.Add("AlignRight = " + (AlignRight ? "true" : "false"));
            if (MinWidth != 30) set.Add("MinWidth = " + Number(MinWidth));
            if (IsReadOnly) set.Add("IsReadOnly = true");
            if (!CanUserResize) set.Add("CanUserResize = false");
            if (!IsVisible) set.Add("IsVisible = false");
            if (!string.IsNullOrEmpty(BindingPath)) set.Add("Binding = new Binding(" + CSharpText.Quote(BindingPath) + ")");
            switch (Kind)
            {
                case "CheckBox":
                    if (IsThreeState) set.Add("IsThreeState = true");
                    break;
                case "ComboBox":
                    if (Options != null) set.Add(Options.Length == 0 ? "ItemsSource = new string[0]" : "ItemsSource = new[] { " + string.Join(", ", Options.Select(o => CSharpText.Quote(o ?? ""))) + " }");
                    if (!string.IsNullOrEmpty(DisplayPath)) set.Add("DisplayMemberBinding = new Binding(" + CSharpText.Quote(DisplayPath) + ")");
                    break;
                case "Numeric":
                    if (Minimum.HasValue && !double.IsInfinity(Minimum.Value) && !double.IsNaN(Minimum.Value)) set.Add("Minimum = " + Double(Minimum.Value));
                    if (Maximum.HasValue && !double.IsInfinity(Maximum.Value) && !double.IsNaN(Maximum.Value)) set.Add("Maximum = " + Double(Maximum.Value));
                    if (Increment != 1) set.Add("Increment = " + Double(Increment));
                    if (DecimalPlaces >= 0) set.Add("DecimalPlaces = " + DecimalPlaces.ToString(CultureInfo.InvariantCulture));
                    if (!string.IsNullOrEmpty(Unit)) set.Add("Unit = " + CSharpText.Quote(Unit));
                    break;
                case "Date":
                    if (ShowTime) set.Add("ShowTime = true");
                    if (!string.IsNullOrEmpty(DateFormat)) set.Add("CustomDateFormatString = " + CSharpText.Quote(DateFormat));
                    break;
            }
            return "this." + field + ".Columns.Add(new DataGrid" + Kind + "Column(" + string.Join(", ", args) + ")" + (set.Count > 0 ? " { " + string.Join(", ", set) + " }" : "") + ")";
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
            Match m = Regex.Match(s, @"\.Columns\.Add\(\s*new\s+(?:[\w.]+\.)?DataGrid(Text|CheckBox|ComboBox|Numeric|Date)?Column\s*\(");
            if (!m.Success) return null;
            int open = m.Index + m.Length - 1, close = CSharpText.Matching(s, open);
            if (close < 0) return null;
            var spec = new ColumnSpec { Kind = m.Groups[1].Value };
            spec.AlignRight = spec.AlignsRightByDefault;
            List<string> args = CSharpText.SplitTopLevel(s.Substring(open + 1, close - open - 1), ',').Select(a => a.Trim()).Where(a => a.Length > 0).ToList();
            if (args.Count == 0 || args.Count > (spec.Kind.Length > 0 ? 2 : 3)) return null;   // a typed column: (header, width)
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
                if (spec.Kind.Length > 0 && (name == "alignRight" || name == "AlignRight")) return null;   // a typed column has no such argument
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
                    if (name == "DisplayMemberBinding" && binding.Success && spec.Kind == "ComboBox") { spec.DisplayPath = CSharpText.Unquote(binding.Groups[1].Value); if (spec.DisplayPath == null) return null; continue; }
                    if (name == "ItemsSource" && spec.Kind == "ComboBox") { spec.Options = Texts(value); if (spec.Options == null) return null; continue; }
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
                case "IsThreeState": return spec.Kind == "CheckBox" && TryBool(value, out spec.IsThreeState);
                case "ShowTime": return spec.Kind == "Date" && TryBool(value, out spec.ShowTime);
                case "CustomDateFormatString":
                    if (spec.Kind != "Date") return false;
                    spec.DateFormat = CSharpText.Unquote(value);
                    return spec.DateFormat != null;
                case "Unit":
                    if (spec.Kind != "Numeric") return false;
                    spec.Unit = CSharpText.Unquote(value);
                    return spec.Unit != null;
                case "Minimum": case "Maximum": case "Increment":
                {
                    double d;
                    if (spec.Kind != "Numeric" || !double.TryParse(value.Trim().TrimEnd('d', 'D', 'f', 'F'), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return false;
                    if (name == "Minimum") spec.Minimum = d; else if (name == "Maximum") spec.Maximum = d; else spec.Increment = d;
                    return true;
                }
                case "DecimalPlaces":
                {
                    int places;
                    if (spec.Kind != "Numeric" || !int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out places)) return false;
                    spec.DecimalPlaces = places;
                    return true;
                }
                default: return false;
            }
        }

        // the texts of new[] { "A", "B" } (or new string[] { ... }), or null when it is anything else
        private static string[] Texts(string value)
        {
            if (Regex.IsMatch(value.Trim(), @"^new\s+string\s*\[\s*0\s*\]$")) return new string[0];
            Match m = Regex.Match(value.Trim(), @"^new\s*(?:string)?\s*\[\s*\]\s*\{(.*)\}$", RegexOptions.Singleline);
            if (!m.Success) return null;
            var texts = new List<string>();
            foreach (string part in CSharpText.SplitTopLevel(m.Groups[1].Value, ',').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                string text = part.StartsWith("\"", StringComparison.Ordinal) || part.StartsWith("@\"", StringComparison.Ordinal) ? CSharpText.Unquote(part) : null;
                if (text == null) return null;
                texts.Add(text);
            }
            return texts.ToArray();
        }

        /// <summary>The column a property of the data makes: its type by the property's ("Name", and a kind of <see cref="Kinds"/>, "CheckBox3" for a bool?).</summary>
        public static ColumnSpec FromProperty(string name, string kind, bool writable)
        {
            var spec = new ColumnSpec { Header = name, BindingPath = name, Width = 100, IsReadOnly = !writable };
            spec.Kind = kind == "CheckBox3" ? "CheckBox" : Kinds.Contains(kind) ? kind : "";
            spec.IsThreeState = kind == "CheckBox3";
            spec.AlignRight = spec.AlignsRightByDefault;
            if (spec.Kind == "CheckBox") spec.Width = 70;
            return spec;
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
