using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace AtlasPlot.Controls
{
    // what a column does by its type: the text of a cell, the value it sorts by, what a search finds in it, what is copied
    // and spoken. DataGridColumn is the text column; the typed columns below override these.
    public partial class DataGridColumn
    {
        /// <summary>The kind of cell, for the screen reader ("text", "check box", "number", "date", "list").</summary>
        internal virtual string KindName { get { return "text"; } }

        /// <summary>True: the cell draws a check box, which one click (or Space) changes.</summary>
        internal virtual bool IsCheckBox { get { return false; } }

        /// <summary>True: a DataGrid edits it in a text field over the cell (the text and number columns).</summary>
        internal virtual bool EditsAsText { get { return true; } }

        /// <summary>The text of the cell of an object of ItemsSource.</summary>
        internal virtual string CellText(object item)
        {
            return Binding == null ? "" : PathReader.Text(Binding, item) ?? "";
        }

        /// <summary>The value the rows sort by: the property's own value for an object of ItemsSource, else the cell's text read as this type.</summary>
        internal virtual object SortValue(string text, object raw, bool fromSource) { return fromSource ? raw : text; }

        /// <summary>True when a search for <paramref name="query"/> finds the cell.</summary>
        internal virtual bool Matches(string text, string query)
        {
            return (text ?? "").IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        /// <summary>What the screen reader says of the cell: its kind and its value.</summary>
        internal virtual string Spoken(string text) { return Localization.Get("text") + ", " + (text ?? ""); }

        /// <summary>A sort begins: what the column looks up for every row is made once here.</summary>
        internal virtual void BeginSort() { }

        /// <summary>
        /// What was typed or chosen, read as this type: the value to write to the object and the text to show; false when it is
        /// refused (the cell keeps what it had).
        /// </summary>
        internal virtual bool TryRead(string typed, out object value, out string text)
        {
            value = typed;
            text = typed;
            return true;
        }

        /// <summary>The value of an object's cell, as its binding reads it (null when the object has no such property).</summary>
        internal object ValueOf(object item)
        {
            object value;
            return Binding != null && PathReader.TryValue(Binding, item, out value) ? value : null;
        }

        /// <summary>
        /// True when the cell of <paramref name="item"/> can be empty: a row of your own, or a property that takes null (a class,
        /// a <c>double?</c>...). A property of a value type (a <c>double</c>) refuses an empty cell.
        /// </summary>
        internal bool AcceptsEmpty(object item)
        {
            if (item == null) return true;
            Type type = PropertyType(item);
            return type == null || !type.IsValueType || Nullable.GetUnderlyingType(type) != null;
        }

        /// <summary>The declared type of the bound property of <paramref name="item"/>, or null.</summary>
        internal Type PropertyType(object item)
        {
            if (Binding == null || string.IsNullOrEmpty(Binding.Path)) return null;
            object source = Binding.Source ?? item;
            PropertyInfo p = source == null ? null : PathReader.Property(source.GetType(), Binding.Path);
            return p == null ? null : p.PropertyType;
        }

        // the binding shows its own text (a converter or a format): what it says wins over the column's type
        internal bool BindingFormats { get { return Binding != null && (Binding.Converter != null || !string.IsNullOrEmpty(Binding.StringFormat)); } }
    }

    /// <summary>A column of texts, as Avalonia's: the same as <see cref="DataGridColumn"/>, by its name.</summary>
    public class DataGridTextColumn : DataGridColumn
    {
        /// <summary>A column titled <paramref name="header"/>, <paramref name="width"/> pixels wide (0: what is left).</summary>
        public DataGridTextColumn(string header, float width = 0) : base(header, width) { }
    }

    /// <summary>
    /// A column of check boxes, as Avalonia's: one click on the box (or Space on the row) changes it, in a
    /// <see cref="DataGrid"/>, a <see cref="ListBox"/> or a <see cref="TreeView"/> (in a tree, only that row: the children keep
    /// theirs). Bound to a <c>bool?</c>, or with <see cref="IsThreeState"/>, it also shows the third state, neither.
    /// A cell of rows of your own holds "True", "False" or "" (neither).
    /// </summary>
    public class DataGridCheckBoxColumn : DataGridColumn
    {
        /// <summary>A column titled <paramref name="header"/>, <paramref name="width"/> pixels wide (0: what is left).</summary>
        public DataGridCheckBoxColumn(string header, float width = 0) : base(header, width) { }

        /// <summary>True: a click goes from checked to neither, then to not checked (a <c>bool?</c> property does so by itself).</summary>
        public bool IsThreeState { get; set; }

        internal override string KindName { get { return "check box"; } }
        internal override bool IsCheckBox { get { return true; } }
        internal override bool EditsAsText { get { return false; } }

        /// <summary>The state of a cell's text: true, false or null (neither).</summary>
        internal static bool? StateOf(string text)
        {
            bool b;
            return bool.TryParse((text ?? "").Trim(), out b) ? b : (bool?)null;
        }

        internal static string TextOf(bool? state) { return state.HasValue ? (state.Value ? "True" : "False") : ""; }

        internal override string CellText(object item)
        {
            object value = ValueOf(item);
            if (value is bool) return TextOf((bool)value);
            return value == null ? "" : TextOf(StateOf(value.ToString()));
        }

        /// <summary>The state after a click: not checked → checked → (three states: neither →) not checked.</summary>
        internal bool? Next(bool? state, object item)
        {
            bool three = IsThreeState || (item != null && PropertyType(item) == typeof(bool?));
            if (state == true) return three ? (bool?)null : false;
            return state == null ? false : (bool?)true;
        }

        internal override object SortValue(string text, object raw, bool fromSource)
        {
            bool? state = fromSource ? raw as bool? : StateOf(text);
            return state;   // neither first, then not checked, then checked
        }

        internal override bool Matches(string text, string query)
        {
            bool? state = StateOf(text);
            bool wanted;
            if (bool.TryParse(query.Trim(), out wanted)) return state == wanted;
            string q = query.Trim();
            return state.HasValue && string.Equals(q, Localization.Get(state.Value ? "checked" : "not checked"), StringComparison.CurrentCultureIgnoreCase);
        }

        internal override string Spoken(string text)
        {
            bool? state = StateOf(text);
            return Localization.Get("check box") + ", " + Localization.Get(!state.HasValue ? "neither" : state.Value ? "checked" : "not checked");
        }

        internal override bool TryRead(string typed, out object value, out string text)
        {
            bool? state = StateOf(typed);
            value = state;
            text = TextOf(state);
            return true;
        }
    }

    /// <summary>
    /// A column of numbers, edited as a <see cref="NumericUpDown"/> edits: a text field over the cell, ↑ and ↓ a step
    /// (<see cref="Increment"/>), what is typed kept within <see cref="Minimum"/> and <see cref="Maximum"/> and rounded to
    /// <see cref="DecimalPlaces"/>. The numbers are aligned to the right, with their <see cref="Unit"/>; they sort and are
    /// found by their value. What is not a number is refused: the cell keeps what it had.
    /// </summary>
    public class DataGridNumericColumn : DataGridColumn
    {
        /// <summary>A column titled <paramref name="header"/>, <paramref name="width"/> pixels wide (0: what is left).</summary>
        public DataGridNumericColumn(string header, float width = 0) : base(header, width, true) { }

        /// <summary>The smallest number (−∞ by default).</summary>
        public double Minimum { get; set; } = double.NegativeInfinity;

        /// <summary>The largest number (+∞ by default).</summary>
        public double Maximum { get; set; } = double.PositiveInfinity;

        /// <summary>What ↑ and ↓ add while a number is edited (1 by default).</summary>
        public double Increment { get; set; } = 1;

        /// <summary>The digits after the decimal point, shown and kept (-1, the default: as many as the number has).</summary>
        public int DecimalPlaces { get; set; } = -1;

        /// <summary>A unit written after the number ("m", "%"), and taken off what is typed (null: none).</summary>
        public string Unit { get; set; }

        internal override string KindName { get { return "number"; } }

        /// <summary>The number as the cell shows it: its decimal places, and the unit.</summary>
        internal string Format(double number)
        {
            string text = DecimalPlaces >= 0 ? number.ToString("F" + Math.Min(15, DecimalPlaces), CultureInfo.CurrentCulture) : number.ToString("G12", CultureInfo.CurrentCulture);
            return string.IsNullOrWhiteSpace(Unit) ? text : text + " " + Unit.Trim();
        }

        /// <summary>The number in a text, its unit and any spaces taken off; false when it is not one.</summary>
        internal bool TryNumber(string text, out double number)
        {
            number = 0;
            if (text == null) return false;
            text = text.Trim();
            string unit = (Unit ?? "").Trim();
            if (unit.Length > 0 && text.EndsWith(unit, StringComparison.CurrentCultureIgnoreCase)) text = text.Substring(0, text.Length - unit.Length).Trim();
            if (text.Length == 0) return false;
            // a point is a decimal point in every culture, before it is one that groups digits
            bool read = CellKey.TryNumber(text, CultureInfo.CurrentCulture, out number)
                || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
            return read && !double.IsNaN(number) && !double.IsInfinity(number);
        }

        /// <summary>A number within the column's range and decimal places.</summary>
        internal double Limit(double number)
        {
            number = Math.Max(Minimum, Math.Min(Maximum, number));
            if (DecimalPlaces < 0) return number;
            int places = Math.Min(15, DecimalPlaces);
            double rounded = Math.Round(number, places, MidpointRounding.AwayFromZero);
            // rounded, it stays within the range: the nearest number of those places inside it (a maximum of 2.55 with one place: 2.5)
            double scale = Math.Pow(10, places);
            if (rounded > Maximum) rounded = Math.Floor(Maximum * scale) / scale;
            if (rounded < Minimum) rounded = Math.Ceiling(Minimum * scale) / scale;
            return Math.Max(Minimum, Math.Min(Maximum, rounded));
        }

        /// <summary>The number to edit: all its digits, without the unit.</summary>
        internal string EditText(string cell)
        {
            double number;
            return TryNumber(cell, out number) ? number.ToString("G12", CultureInfo.CurrentCulture) : cell ?? "";
        }

        internal override string CellText(object item)
        {
            if (BindingFormats) return base.CellText(item);
            object value = ValueOf(item);
            var convertible = value as IConvertible;
            if (convertible == null || value is string || value is bool) return value == null ? "" : value.ToString();
            try { return Format(convertible.ToDouble(CultureInfo.InvariantCulture)); }
            catch (FormatException) { return value.ToString(); }
            catch (InvalidCastException) { return value.ToString(); }
        }

        internal override object SortValue(string text, object raw, bool fromSource)
        {
            if (fromSource) return raw;
            double number;
            return TryNumber(text, out number) ? (object)number : text;
        }

        internal override bool Matches(string text, string query)
        {
            if (base.Matches(text, query)) return true;
            double cell, wanted;
            return TryNumber(text, out cell) && TryNumber(query, out wanted) && cell == wanted;   // 12 finds 12.00 m
        }

        internal override string Spoken(string text) { return Localization.Get("number") + ", " + (text ?? ""); }

        internal override bool TryRead(string typed, out object value, out string text)
        {
            double number;
            value = null;
            text = null;
            if (string.IsNullOrWhiteSpace(typed)) { text = ""; return true; }   // empty: no number (a property that takes none, or a row of your own)
            if (!TryNumber(typed, out number)) return false;
            number = Limit(number);
            value = number;
            text = Format(number);
            return true;
        }
    }

    /// <summary>
    /// A column of dates, edited in the calendar of a <see cref="CalendarDatePicker"/> that opens by the cell; with
    /// <see cref="ShowTime"/>, the hour and minutes too. The dates sort and are found by their value.
    /// </summary>
    public class DataGridDateColumn : DataGridColumn
    {
        /// <summary>A column titled <paramref name="header"/>, <paramref name="width"/> pixels wide (0: what is left).</summary>
        public DataGridDateColumn(string header, float width = 0) : base(header, width) { }

        /// <summary>Shows and edits the hour and minutes too.</summary>
        public bool ShowTime { get; set; }

        /// <summary>How the dates are written, as .NET formats them (null: the culture's short date, with the time when <see cref="ShowTime"/>).</summary>
        public string CustomDateFormatString { get; set; }

        /// <summary>The first date the calendar offers (null: any).</summary>
        public DateTime? DisplayDateStart { get; set; }

        /// <summary>The last date the calendar offers (null: any).</summary>
        public DateTime? DisplayDateEnd { get; set; }

        internal override string KindName { get { return "date"; } }
        internal override bool EditsAsText { get { return false; } }

        internal string Format(DateTime date)
        {
            string format = !string.IsNullOrEmpty(CustomDateFormatString) ? CustomDateFormatString : ShowTime ? "g" : "d";
            try { return date.ToString(format, CultureInfo.CurrentCulture); }
            catch (FormatException) { return date.ToString(ShowTime ? "g" : "d", CultureInfo.CurrentCulture); }
        }

        internal bool TryDate(string text, out DateTime date)
        {
            date = default(DateTime);
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (!string.IsNullOrEmpty(CustomDateFormatString) && DateTime.TryParseExact(text.Trim(), CustomDateFormatString, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out date)) return true;
            return DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out date)
                || DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date);
        }

        internal override string CellText(object item)
        {
            if (BindingFormats) return base.CellText(item);
            object value = ValueOf(item);
            if (value is DateTime) return Format((DateTime)value);
            if (value is DateTimeOffset) return Format(((DateTimeOffset)value).LocalDateTime);
            return value == null ? "" : value.ToString();
        }

        internal override object SortValue(string text, object raw, bool fromSource)
        {
            if (fromSource) return raw;
            DateTime date;
            return TryDate(text, out date) ? (object)date : text;
        }

        internal override string Spoken(string text) { return Localization.Get("date") + ", " + (text ?? ""); }

        internal override bool TryRead(string typed, out object value, out string text)
        {
            DateTime date;
            value = null;
            text = null;
            if (string.IsNullOrWhiteSpace(typed)) { text = ""; return true; }   // empty: no date
            if (!TryDate(typed, out date)) return false;
            if (!ShowTime) date = date.Date;
            value = date;
            text = Format(date);
            return true;
        }
    }

    /// <summary>
    /// A column whose cells are chosen from a list, as WPF's DataGridComboBoxColumn: the options are the objects of
    /// <see cref="ItemsSource"/>, each shown by <see cref="DisplayMemberBinding"/> (or its ToString()); bound to an enum, the
    /// column offers its values by itself. The cell's <see cref="DataGridColumn.Binding"/> is the object chosen. The rows sort
    /// by the options' order.
    /// </summary>
    public class DataGridComboBoxColumn : DataGridColumn
    {
        /// <summary>A column titled <paramref name="header"/>, <paramref name="width"/> pixels wide (0: what is left).</summary>
        public DataGridComboBoxColumn(string header, float width = 0) : base(header, width) { }

        /// <summary>The options (null: the values of the enum the column is bound to).</summary>
        public IEnumerable ItemsSource { get; set; }

        /// <summary>What each option shows (null: its ToString()).</summary>
        public Binding DisplayMemberBinding { get; set; }

        internal override string KindName { get { return "list"; } }
        internal override bool EditsAsText { get { return false; } }

        /// <summary>The options of the cell of <paramref name="item"/> (an object of ItemsSource, or null for rows of your own).</summary>
        internal List<object> Options(object item)
        {
            if (ItemsSource != null) return ItemsSource.Cast<object>().ToList();
            Type type = item != null ? PropertyType(item) : null;
            if (type != null) type = Nullable.GetUnderlyingType(type) ?? type;
            if (type == null && item != null) { object v = ValueOf(item); if (v is Enum) type = v.GetType(); }
            return type != null && type.IsEnum ? Enum.GetValues(type).Cast<object>().ToList() : new List<object>();
        }

        /// <summary>The text of an option.</summary>
        internal string Display(object option)
        {
            if (option == null) return "";
            if (DisplayMemberBinding != null) return PathReader.Text(DisplayMemberBinding, option) ?? "";
            var formattable = option as IFormattable;
            return formattable != null ? formattable.ToString(null, CultureInfo.CurrentCulture) : option.ToString();
        }

        internal override string CellText(object item)
        {
            if (BindingFormats) return base.CellText(item);
            return Display(ValueOf(item));
        }

        // the place of each option, by object and by text, made once a sort (a lookup per row, not a pass over the options)
        private Dictionary<object, int> placeOf;
        private Dictionary<string, int> placeOfText;

        internal override void BeginSort()
        {
            placeOf = null;
            placeOfText = null;
            if (ItemsSource == null) return;
            placeOf = new Dictionary<object, int>();
            placeOfText = new Dictionary<string, int>();
            int i = 0;
            foreach (object o in ItemsSource)
            {
                if (o != null && !placeOf.ContainsKey(o)) placeOf[o] = i;
                string text = Display(o);
                if (!placeOfText.ContainsKey(text)) placeOfText[text] = i;
                i++;
            }
        }

        internal override object SortValue(string text, object raw, bool fromSource)
        {
            if (ItemsSource == null) return fromSource ? raw : text;   // an enum by its value, a text by itself
            if (placeOf == null) BeginSort();
            int place;
            if (fromSource ? raw != null && placeOf.TryGetValue(raw, out place) : placeOfText.TryGetValue(text ?? "", out place)) return place;
            return fromSource ? Display(raw) : text;
        }

        internal override string Spoken(string text) { return Localization.Get("list") + ", " + (text ?? ""); }

        internal override bool TryRead(string typed, out object value, out string text)
        {
            if (string.IsNullOrEmpty(typed)) { value = null; text = ""; return true; }   // the empty option: none chosen
            object found = ItemsSource == null ? null : ItemsSource.Cast<object>().FirstOrDefault(o => Display(o) == typed);
            value = found ?? typed;
            text = found != null ? Display(found) : typed;
            return ItemsSource == null || found != null;
        }
    }
}
