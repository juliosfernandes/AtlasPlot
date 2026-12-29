using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>What a <see cref="ListEditor"/> edits.</summary>
    public enum ListEditorKind
    {
        /// <summary>Texts: the items of a list.</summary>
        Texts,
        /// <summary>Sizes of rows or columns: Auto, pixels or a share of what is left (*).</summary>
        GridLengths,
        /// <summary>The columns of a list, a tree or a grid: header, widths and switches.</summary>
        Columns,
        /// <summary>The rows of a list of columns: the text and a value per column.</summary>
        Rows,
    }

    /// <summary>
    /// A dialog that edits a list: the items of a ListBox or a ComboBox, or the rows or columns of a Grid. Add, remove,
    /// up and down beside it; the selected one is edited below, live.
    /// </summary>
    public sealed class ListEditor
    {
        private static readonly string[] SizeKinds = { "Auto", "Pixels", "Star (*)" };
        private readonly ListEditorKind kind;
        private readonly ListEditorView view = new ListEditorView();
        private readonly ListBox list;
        private readonly TextBox text;
        private readonly ComboBox sizeKind;
        private readonly NumericUpDown sizeValue;
        private bool updating;
        private readonly List<TextBox> cells = new List<TextBox>();   // Rows: a box per column after the first

        private ListEditor(ListEditorKind kind, IEnumerable<string> items)
        {
            this.kind = kind;
            list = view.List;
            text = view.TextBox;
            sizeKind = view.SizeKind;
            sizeValue = view.SizeValue;
            foreach (string i in items) list.Items.Add(new ListBoxItem(i));
            view.ColumnWidth.ValueChanged += (s, e) => ColumnChanged();
            view.ColumnMinWidth.ValueChanged += (s, e) => ColumnChanged();
            foreach (CheckBox box in new[] { view.AlignRight, view.ReadOnly, view.Resizable, view.ColumnVisible, view.ThreeState, view.ShowTime }) box.IsCheckedChanged += (s, e) => ColumnChanged();
            // the type of a column and what it shows: the options of the type below it
            view.ColumnType.SelectionChanged += (s, e) => { KindChanged(); ColumnChanged(); };
            foreach (TextBox box in new TextBox[] { view.ColumnBinding, view.ListDisplay, view.NumberMinimum, view.NumberMaximum, view.NumberUnit, view.DateFormat }) box.TextChanged += (s, e) => ColumnChanged();
            // the options are read again only when their box is typed in: a width changed leaves them as they were written
            view.ListItems.TextChanged += (s, e) => { if (!updating) optionsTyped = true; ColumnChanged(); };
            view.NumberIncrement.ValueChanged += (s, e) => ColumnChanged();
            view.NumberDecimals.ValueChanged += (s, e) => ColumnChanged();
            view.FromDataButton.Click += (s, e) => AddFromData();
            list.SelectionChanged += (s, e) => ShowSelected();
            text.TextChanged += (s, e) =>
            {
                if (updating || Selected == null) return;
                Selected.Text = text.Text ?? "";
                var column = Selected.Tag as ColumnSpec;
                if (column != null) column.Header = Selected.Text;
                list.Invalidate();
            };
            // Enter: the next one after it, to be typed at once, as a list is written line by line (the dialog stays open)
            text.Submitted += (s, e) => { if (kind != ListEditorKind.GridLengths) Add(); };
            sizeKind.SelectionChanged += (s, e) => SizeChanged();
            sizeValue.ValueChanged += (s, e) => SizeChanged();
        }

        /// <summary>The dialog shown.</summary>
        public Dialog Dialog { get; private set; }

        /// <summary>The columns as they are now (<see cref="ListEditorKind.Columns"/>).</summary>
        public List<ColumnSpec> Columns { get { return list.Items.Select(i => ((ColumnSpec)i.Tag).Clone()).ToList(); } }

        /// <summary>Shows the editor of the columns of a list; <paramref name="done"/> gets them when it is closed with OK.</summary>
        public static ListEditor ShowColumns(Figure figure, string message, IEnumerable<ColumnSpec> columns, Action<List<ColumnSpec>> done,
            IEnumerable<string> properties = null, Func<IEnumerable<ColumnSpec>, List<ColumnSpec>> fromData = null)
        {
            var editor = new ListEditor(ListEditorKind.Columns, new string[0]);
            editor.fromData = fromData;
            editor.view.FromDataButton.IsVisible = fromData != null;
            editor.view.ColumnBinding.ItemsSource.Clear();
            if (properties != null) editor.view.ColumnBinding.ItemsSource.AddRange(properties);
            foreach (ColumnSpec c in columns) editor.list.Items.Add(new ListBoxItem(c.Header) { Tag = c.Clone() });
            editor.Build("Columns", message, l => done(editor.Columns));
            editor.text.PlaceholderText = "Header";
            editor.Dialog.Show(figure);
            if (editor.list.Items.Count > 0) editor.list.Select(editor.list.Items[0]);
            return editor;
        }

        /// <summary>The rows as they are now (<see cref="ListEditorKind.Rows"/>): each its text, then its values.</summary>
        public List<string[]> Rows { get { return list.Items.Select(i => new[] { i.Text ?? "" }.Concat((string[])i.Tag).ToArray()).ToList(); } }

        /// <summary>
        /// Shows the editor of the rows of a list of columns (<paramref name="headers"/>: one per column); each row of
        /// <paramref name="rows"/> is its text then its values. <paramref name="done"/> gets them when it is closed with OK.
        /// </summary>
        public static ListEditor ShowRows(Figure figure, string message, string[] headers, IEnumerable<string[]> rows, Action<List<string[]>> done)
        {
            var editor = new ListEditor(ListEditorKind.Rows, new string[0]);
            int extra = Math.Max(0, headers.Length - 1);
            foreach (string[] r in rows)
                editor.list.Items.Add(new ListBoxItem(r.Length > 0 ? r[0] : "", r.Skip(1).Take(extra).ToArray()) { Tag = Enumerable.Range(1, extra).Select(k => k < r.Length ? r[k] ?? "" : "").ToArray() });
            editor.list.Columns.AddRange(headers.Select((h, k) => new DataGridColumn(h, k == 0 ? 0 : 90)));
            for (int k = 1; k < headers.Length; k++)
            {
                int column = k - 1;
                var box = new TextBox { Label = headers[k], PlaceholderText = headers[k] };
                box.TextChanged += (s, e) => editor.CellChanged(column, box.Text);
                editor.cells.Add(box);
                editor.view.CellsPanel.Children.Add(box);
            }
            editor.Build("Items", message, l => done(editor.Rows));
            editor.text.PlaceholderText = headers.Length > 0 ? headers[0] : "Text of the item";
            editor.text.Label = headers.Length > 0 ? headers[0] : null;
            editor.Dialog.Show(figure);
            if (editor.list.Items.Count > 0) editor.list.Select(editor.list.Items[0]);
            return editor;
        }

        // a value of the selected row typed
        private void CellChanged(int column, string value)
        {
            if (updating || Selected == null) return;
            var values = (string[])Selected.Tag;
            values[column] = value ?? "";
            Selected.Values = values.ToArray();
            list.Invalidate();
        }

        /// <summary>The items as they are now.</summary>
        public List<string> Items { get { return list.Items.Select(i => i.Text ?? "").ToList(); } }

        /// <summary>
        /// Shows the editor of <paramref name="items"/> in <paramref name="figure"/>; <paramref name="done"/> gets the items
        /// when it is closed with OK.
        /// </summary>
        public static ListEditor Show(Figure figure, string title, string message, ListEditorKind kind, IEnumerable<string> items, Action<List<string>> done)
        {
            var editor = new ListEditor(kind, items);
            editor.Build(title, message, done);
            editor.Dialog.Show(figure);
            if (editor.list.Items.Count > 0) editor.list.Select(editor.list.Items[0]);
            return editor;
        }

        private ListBoxItem Selected { get { return list.SelectedItem as ListBoxItem; } }

        private void Build(string title, string message, Action<List<string>> done)
        {
            view.AddButton.Click += (s, e) => Add();
            view.RemoveButton.Click += (s, e) => Remove();
            view.UpButton.Click += (s, e) => Shift(-1);
            view.DownButton.Click += (s, e) => Shift(1);
            // the editor of a text, or of a size
            text.IsVisible = kind != ListEditorKind.GridLengths;
            view.SizeRow.IsVisible = kind == ListEditorKind.GridLengths;
            view.ColumnPanel.IsVisible = kind == ListEditorKind.Columns;
            view.CellsPanel.IsVisible = kind == ListEditorKind.Rows;
            Dialog = new Dialog(title, message, "OK", "Cancel") { PreferredWidth = 480, Content = view };
            Dialog.Closed += (s, e) => { if (Dialog.Result == "OK") done(Items); };
            ShowSelected();
        }

        private void Add()
        {
            int n = list.Items.Count + 1;
            var item = new ListBoxItem(kind == ListEditorKind.Texts ? "Item " + n : kind == ListEditorKind.Columns ? "Column " + n : "*");
            if (kind == ListEditorKind.Columns) item.Tag = new ColumnSpec { Header = item.Text, Width = 100 };
            if (kind == ListEditorKind.Rows)
            {
                item.Text = "Item " + n;
                item.Tag = new string[cells.Count].Select(x => "").ToArray();
            }
            int at = Selected != null ? list.Items.IndexOf(Selected) + 1 : list.Items.Count;
            list.Items.Insert(at, item);
            list.Select(item);
            list.Invalidate();
            if (kind != ListEditorKind.GridLengths) { text.Focus(); text.SelectAll(); }
        }

        private void Remove()
        {
            ListBoxItem item = Selected;
            if (item == null) return;
            int at = list.Items.IndexOf(item);
            list.Items.Remove(item);
            if (list.Items.Count > 0) list.Select(list.Items[Math.Min(at, list.Items.Count - 1)]);
            list.Invalidate();
            ShowSelected();
        }

        private void Shift(int by)
        {
            ListBoxItem item = Selected;
            if (item == null) return;
            int at = list.Items.IndexOf(item), to = at + by;
            if (to < 0 || to >= list.Items.Count) return;
            list.Items.RemoveAt(at);
            list.Items.Insert(to, item);
            list.Select(item);
            list.Invalidate();
        }

        // the selected item in the editor below
        private void ShowSelected()
        {
            updating = true;
            try
            {
                ListBoxItem item = Selected;
                text.IsEnabled = item != null;
                sizeKind.IsEnabled = item != null;
                sizeValue.IsEnabled = item != null;
                foreach (Control c in new Control[] { view.ColumnWidth, view.ColumnMinWidth, view.AlignRight, view.ReadOnly, view.Resizable, view.ColumnVisible, view.ColumnType, view.ColumnBinding }) c.IsEnabled = item != null;
                foreach (TextBox c in cells) c.IsEnabled = item != null;
                if (item == null) { text.Text = ""; return; }
                if (kind == ListEditorKind.Texts) { text.Text = item.Text ?? ""; return; }
                if (kind == ListEditorKind.Rows)
                {
                    text.Text = item.Text ?? "";
                    var values = (string[])item.Tag;
                    for (int k = 0; k < cells.Count; k++) cells[k].Text = k < values.Length ? values[k] : "";
                    return;
                }
                if (kind == ListEditorKind.Columns)
                {
                    var c = (ColumnSpec)item.Tag;
                    text.Text = c.Header ?? "";
                    view.ColumnWidth.Value = c.Width;
                    view.ColumnMinWidth.Value = c.MinWidth;
                    view.AlignRight.IsChecked = c.AlignRight;
                    view.ReadOnly.IsChecked = c.IsReadOnly;
                    view.Resizable.IsChecked = c.CanUserResize;
                    view.ColumnVisible.IsChecked = c.IsVisible;
                    view.ColumnType.SelectedIndex = Math.Max(0, Array.IndexOf(ColumnSpec.Kinds, c.Kind ?? ""));
                    view.ColumnBinding.Text = c.BindingPath ?? "";
                    view.ThreeState.IsChecked = c.IsThreeState;
                    view.ListItems.Text = c.Options == null ? "" : string.Join(", ", c.Options);
                    view.ListDisplay.Text = c.DisplayPath ?? "";
                    view.NumberMinimum.Text = NumberText(c.Minimum);
                    view.NumberMaximum.Text = NumberText(c.Maximum);
                    view.NumberIncrement.Value = c.Increment;
                    view.NumberDecimals.Value = c.DecimalPlaces;
                    view.NumberUnit.Text = c.Unit ?? "";
                    view.ShowTime.IsChecked = c.ShowTime;
                    view.DateFormat.Text = c.DateFormat ?? "";
                    KindChanged();
                    return;
                }
                GridLength g;
                try { g = GridLength.Parse(item.Text ?? "*"); }
                catch (Exception) { g = new GridLength(1, GridUnitType.Star); }
                sizeKind.SelectedIndex = g.GridUnitType == GridUnitType.Auto ? 0 : g.GridUnitType == GridUnitType.Star ? 2 : 1;
                sizeValue.Value = g.GridUnitType == GridUnitType.Auto ? 1 : g.Value;
                sizeValue.IsEnabled = g.GridUnitType != GridUnitType.Auto;
            }
            finally { updating = false; }
        }

        private Func<IEnumerable<ColumnSpec>, List<ColumnSpec>> fromData;
        private bool optionsTyped;

        // Add from data: a column per property of the data not shown yet, of its type
        private void AddFromData()
        {
            if (fromData == null) return;
            List<ColumnSpec> made = fromData(Columns);
            foreach (ColumnSpec c in made) list.Items.Add(new ListBoxItem(c.Header) { Tag = c });
            if (made.Count > 0) list.Select(list.Items[list.Items.Count - made.Count]);
            list.Invalidate();
        }

        // the options of the type chosen shown, those of the others hidden
        private void KindChanged()
        {
            string k = KindChosen;
            view.CheckOptions.IsVisible = k == "CheckBox";
            view.ListOptions.IsVisible = k == "ComboBox";
            view.NumberOptions.IsVisible = k == "Numeric";
            view.DateOptions.IsVisible = k == "Date";
        }

        private string KindChosen
        {
            get { int i = view.ColumnType.SelectedIndex; return i >= 0 && i < ColumnSpec.Kinds.Length ? ColumnSpec.Kinds[i] : ""; }
        }

        private static string NumberText(double? v) { return v.HasValue ? v.Value.ToString("R", CultureInfo.CurrentCulture) : ""; }

        private static double? NumberOf(string text)
        {
            double v;
            bool read = double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out v) || double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
            return read && !double.IsNaN(v) && !double.IsInfinity(v) ? v : (double?)null;   // ∞: no limit
        }

        // the size of the selected row or column, written as in "Auto,120,2*"
        private void SizeChanged()
        {
            if (updating || Selected == null) return;
            double v = sizeValue.Value;
            string written;
            switch (sizeKind.SelectedIndex)
            {
                case 0: written = "Auto"; break;
                case 2: written = v == 1 ? "*" : v.ToString("R", CultureInfo.InvariantCulture) + "*"; break;
                default: written = v.ToString("R", CultureInfo.InvariantCulture); break;
            }
            sizeValue.IsEnabled = sizeKind.SelectedIndex != 0;
            Selected.Text = written;
            list.Invalidate();
        }

        // the editor of a column into the column selected
        private void ColumnChanged()
        {
            if (updating || Selected == null || kind != ListEditorKind.Columns) return;
            var c = (ColumnSpec)Selected.Tag;
            c.Width = (float)view.ColumnWidth.Value;
            c.MinWidth = (float)view.ColumnMinWidth.Value;
            c.AlignRight = view.AlignRight.IsChecked == true;
            c.IsReadOnly = view.ReadOnly.IsChecked == true;
            c.CanUserResize = view.Resizable.IsChecked == true;
            c.IsVisible = view.ColumnVisible.IsChecked == true;
            string kindNow = KindChosen;
            if (kindNow != c.Kind && (kindNow == "Numeric" || c.Kind == "Numeric"))
            {
                // a number aligns to the right by itself, the others to the left
                c.AlignRight = kindNow == "Numeric";
                updating = true;
                try { view.AlignRight.IsChecked = c.AlignRight; }
                finally { updating = false; }
            }
            c.Kind = kindNow;
            string path = (view.ColumnBinding.Text ?? "").Trim();
            c.BindingPath = path.Length > 0 ? path : null;
            c.IsThreeState = view.ThreeState.IsChecked == true;
            if (optionsTyped)
            {
                string options = view.ListItems.Text ?? "";
                c.Options = options.Trim().Length == 0 ? null : options.Split(',').Select(o => o.Trim()).Where(o => o.Length > 0).ToArray();
                optionsTyped = false;
            }
            string display = (view.ListDisplay.Text ?? "").Trim();
            c.DisplayPath = display.Length > 0 ? display : null;
            c.Minimum = NumberOf(view.NumberMinimum.Text);
            c.Maximum = NumberOf(view.NumberMaximum.Text);
            c.Increment = view.NumberIncrement.Value;
            c.DecimalPlaces = (int)Math.Round(view.NumberDecimals.Value);
            string unit = (view.NumberUnit.Text ?? "").Trim();
            c.Unit = unit.Length > 0 ? unit : null;
            c.ShowTime = view.ShowTime.IsChecked == true;
            string format = (view.DateFormat.Text ?? "").Trim();
            c.DateFormat = format.Length > 0 ? format : null;
        }

        /// <summary>For the self-test: the type of the column selected chosen (a kind of <see cref="ColumnSpec.Kinds"/>) and the property it shows.</summary>
        public void SetColumnKind(string kind, string bindingPath)
        {
            view.ColumnType.SelectedIndex = Math.Max(0, Array.IndexOf(ColumnSpec.Kinds, kind ?? ""));
            view.ColumnBinding.Text = bindingPath ?? "";
        }

        /// <summary>For the self-test: the options of a number column typed.</summary>
        public void SetNumberOptions(string minimum, string maximum, double increment, int decimals, string unit)
        {
            view.NumberMinimum.Text = minimum ?? "";
            view.NumberMaximum.Text = maximum ?? "";
            view.NumberIncrement.Value = increment;
            view.NumberDecimals.Value = decimals;
            view.NumberUnit.Text = unit ?? "";
        }

        /// <summary>For the self-test: Add from data, as its button does.</summary>
        public void PressFromData() { AddFromData(); }

        /// <summary>For the self-test: the switches and widths of the column selected, as typed and clicked.</summary>
        public void SetColumn(float width, float minWidth, bool alignRight, bool readOnly, bool resizable, bool visible)
        {
            view.ColumnWidth.Value = width;
            view.ColumnMinWidth.Value = minWidth;
            view.AlignRight.IsChecked = alignRight;
            view.ReadOnly.IsChecked = readOnly;
            view.Resizable.IsChecked = resizable;
            view.ColumnVisible.IsChecked = visible;
        }

        /// <summary>For the self-test: a value of the selected row typed (0: the column after the first).</summary>
        public void TypeCell(int column, string value) { cells[column].Text = value; }

        /// <summary>For the self-test: the item at <paramref name="index"/> selected, as a click does.</summary>
        public void SelectAt(int index) { if (index >= 0 && index < list.Items.Count) list.Select(list.Items[index]); }

        /// <summary>For the self-test: <see cref="Add"/>, <see cref="Remove"/> and <see cref="Shift"/> as their buttons do.</summary>
        public void Press(string button)
        {
            if (button == "Add") Add();
            else if (button == "Remove") Remove();
            else if (button == "Up") Shift(-1);
            else if (button == "Down") Shift(1);
        }

        /// <summary>For the self-test: the text of the selected item typed, or its size chosen ("Auto", "Pixels", "Star (*)", and a value).</summary>
        public void Type(string value, double size = 1)
        {
            if (kind != ListEditorKind.GridLengths) { text.Text = value; return; }
            sizeKind.SelectedIndex = Array.IndexOf(SizeKinds, value);
            sizeValue.Value = size;
            SizeChanged();
        }
    }
}
