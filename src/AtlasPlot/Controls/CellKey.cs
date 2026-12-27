using System;
using System.Globalization;
using System.Linq;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// The text of a cell as a sort compares it: the blanks first, then the numbers by their value, then the texts as the
    /// culture orders them. A column with numbers and texts so has one order, whatever the order its rows were in.
    /// </summary>
    internal struct CellKey : IComparable<CellKey>
    {
        private readonly int kind;       // 0 blank, 1 number, 2 text
        private readonly double number;
        private readonly string text;

        public CellKey(string cell)
        {
            text = cell ?? "";
            number = 0;
            kind = string.IsNullOrWhiteSpace(text) ? 0 : TryNumber(text, CultureInfo.CurrentCulture, out number) ? 1 : 2;
        }

        public int CompareTo(CellKey other)
        {
            if (kind != other.kind) return kind.CompareTo(other.kind);
            return kind == 1 ? number.CompareTo(other.number) : string.Compare(text, other.text, StringComparison.CurrentCultureIgnoreCase);
        }

        /// <summary>Reads a number as <paramref name="culture"/> writes it, its digits in groups or not, or with a decimal point.</summary>
        internal static bool TryNumber(string text, CultureInfo culture, out double number)
        {
            text = text.Trim();
            if (double.TryParse(text, NumberStyles.Float, culture, out number)) return !double.IsNaN(number);
            // 1.000 is a thousand where the point groups digits: only in groups of three, as the framework takes any
            string group = culture.NumberFormat.NumberGroupSeparator, whole = text.TrimStart('+', '-');
            if (string.IsNullOrWhiteSpace(group)) whole = string.Concat(whole.Select(c => char.IsWhiteSpace(c) ? group : c.ToString()));   // any space groups as the culture's
            int point = whole.IndexOf(culture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal);
            string decimals = point < 0 ? "" : whole.Substring(point);
            string[] groups = (point < 0 ? whole : whole.Substring(0, point)).Split(new[] { group }, StringSplitOptions.None);
            if (groups.Length > 1 && groups[0].Length >= 1 && groups[0].Length <= 3 && groups.Skip(1).All(g => g.Length == 3) && groups.All(g => g.All(char.IsDigit)))
                return double.TryParse((text[0] == '-' ? "-" : "") + string.Concat(groups) + decimals, NumberStyles.Float, culture, out number);
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && !double.IsNaN(number);
        }
    }
}
