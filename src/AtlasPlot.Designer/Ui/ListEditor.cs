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
            foreach (CheckBox box in new[] { view.AlignRight, view.ReadOnly, view.Resizable, view.ColumnVisible }) box.IsCheckedChanged += (s, e) => ColumnChanged();
            list.SelectionChanged += (s, e) => ShowSelected();
            text.TextChanged += (s, e) =>
            {
                if (updating || Selected == null) return;
                Selected.Text = text.Text ?? "";
                var column = Selected.Tag as ColumnSpec;
                if (column != null) column.Header = Selected.Text;
                list.Invalidate();
            };
            sizeKind.SelectionChanged += (s, e) => SizeChanged();
            sizeValue.ValueChanged += (s, e) => SizeChanged();
        }

        /// <summary>The dialog shown.</summary>
        public Dialog Dialog { get; private set; }

        /// <summary>The columns as they are now (<see cref="ListEditorKind.Columns"/>).</summary>
        public List<ColumnSpec> Columns { get { return list.Items.Select(i => ((ColumnSpec)i.Tag).Clone()).ToList(); } }

        /// <summary>Shows the editor of the columns of a list; <paramref name="done"/> gets them when it is closed with OK.</summary>
        public static ListEditor ShowColumns(Figure figure, string message, IEnumerable<ColumnSpec> columns, Action<List<ColumnSpec>> done)
        {
            var editor = new ListEditor(ListEditorKind.Columns, new string[0]);
            foreach (ColumnSpec c in columns) editor.list.Items.Add(new ListBoxItem(c.Header) { Tag = c.Clone() });
            editor.Build("Columns", message, l => done(editor.Columns));
            editor.text.PlaceholderText = "Header";
            editor.Dialog.Show(figure);
            if (editor.list.Items.Count > 0) editor.list.Select(editor.list.Items[0]);
            return editor;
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
            Dialog = new Dialog(title, message, "OK", "Cancel") { PreferredWidth = 480, Content = view };
            Dialog.Closed += (s, e) => { if (Dialog.Result == "OK") done(Items); };
            ShowSelected();
        }

        private void Add()
        {
            int n = list.Items.Count + 1;
            var item = new ListBoxItem(kind == ListEditorKind.Texts ? "Item " + n : kind == ListEditorKind.Columns ? "Column " + n : "*");
            if (kind == ListEditorKind.Columns) item.Tag = new ColumnSpec { Header = item.Text, Width = 100 };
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
                foreach (Control c in new Control[] { view.ColumnWidth, view.ColumnMinWidth, view.AlignRight, view.ReadOnly, view.Resizable, view.ColumnVisible }) c.IsEnabled = item != null;
                if (item == null) { text.Text = ""; return; }
                if (kind == ListEditorKind.Texts) { text.Text = item.Text ?? ""; return; }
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
        }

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
