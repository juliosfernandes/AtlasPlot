using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AtlasPlot.Controls;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>What a <see cref="ListEditor"/> edits.</summary>
    public enum ListEditorKind
    {
        /// <summary>Texts: the items of a list.</summary>
        Texts,
        /// <summary>Sizes of rows or columns: Auto, pixels or a share of what is left (*).</summary>
        GridLengths,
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
            list.SelectionChanged += (s, e) => ShowSelected();
            text.TextChanged += (s, e) => { if (!updating && Selected != null) { Selected.Text = text.Text ?? ""; list.Invalidate(); } };
            sizeKind.SelectionChanged += (s, e) => SizeChanged();
            sizeValue.ValueChanged += (s, e) => SizeChanged();
        }

        /// <summary>The dialog shown.</summary>
        public Dialog Dialog { get; private set; }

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
            text.IsVisible = kind == ListEditorKind.Texts;
            view.SizeRow.IsVisible = kind == ListEditorKind.GridLengths;
            Dialog = new Dialog(title, message, "OK", "Cancel") { PreferredWidth = 480, Content = view };
            Dialog.Closed += (s, e) => { if (Dialog.Result == "OK") done(Items); };
            ShowSelected();
        }

        private void Add()
        {
            int n = list.Items.Count + 1;
            var item = new ListBoxItem(kind == ListEditorKind.Texts ? "Item " + n : "*");
            int at = Selected != null ? list.Items.IndexOf(Selected) + 1 : list.Items.Count;
            list.Items.Insert(at, item);
            list.Select(item);
            list.Invalidate();
            if (kind == ListEditorKind.Texts) { text.Focus(); text.SelectAll(); }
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
                if (item == null) { text.Text = ""; return; }
                if (kind == ListEditorKind.Texts) { text.Text = item.Text ?? ""; return; }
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
            if (kind == ListEditorKind.Texts) { text.Text = value; return; }
            sizeKind.SelectedIndex = Array.IndexOf(SizeKinds, value);
            sizeValue.Value = size;
            SizeChanged();
        }
    }
}
