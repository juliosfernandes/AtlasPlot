using System;
using AtlasPlot.Interactivity;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>A cell edit of a <see cref="DataGrid"/>, which <see cref="Cancel"/> can refuse.</summary>
    public class CellEditEventArgs : EventArgs
    {
        /// <summary>The edit of <paramref name="item"/>'s <paramref name="column"/> from <paramref name="oldText"/> to <paramref name="newText"/>.</summary>
        public CellEditEventArgs(ViewItem item, int column, string oldText, string newText)
        {
            Item = item; Column = column; OldText = oldText; NewText = newText;
        }
        /// <summary>The row.</summary>
        public ViewItem Item { get; private set; }
        /// <summary>The column (0: the item's Text, 1 and on: its Values).</summary>
        public int Column { get; private set; }
        /// <summary>The text before.</summary>
        public string OldText { get; private set; }
        /// <summary>The text typed (a handler of CellEditEnding may change it).</summary>
        public string NewText { get; set; }
        /// <summary>Set to true in CellEditEnding to keep the old text.</summary>
        public bool Cancel { get; set; }
    }

    /// <summary>
    /// A <see cref="ListBox"/> whose cells can be edited, like a small spreadsheet: a double click on a cell (or
    /// Enter on a row: its first editable column) puts a text field over it; Enter or a click elsewhere keeps the text,
    /// which <see cref="CellEditEnding"/> may check or refuse first; <see cref="CellEditEnded"/> tells it changed. Columns
    /// with <see cref="DataGridColumn.IsReadOnly"/> are not edited.
    /// </summary>
    public class DataGrid : ListBox
    {
        private InPlaceEditor editor;
        private ViewItem editedItem;
        private int editedColumn;

        /// <summary>An empty grid with these columns.</summary>
        public DataGrid(params DataGridColumn[] columns)
        {
            Columns.AddRange(columns);
            Style = ListStyle.Light();
            Style.GridLineColor = new Color(240, 240, 240);
            LooksDefault();
        }

        /// <summary>True: the cells cannot be edited.</summary>
        public bool IsReadOnly { get { return isReadOnly; } set { SetProperty(ref isReadOnly, value); } }
        private bool isReadOnly;

        /// <summary>Raised before an edit is kept: change NewText, or set Cancel.</summary>
        public event EventHandler<CellEditEventArgs> CellEditEnding;

        /// <summary>Raised after an edit was kept.</summary>
        public event EventHandler<CellEditEventArgs> CellEditEnded;

        /// <summary>True while a cell is being edited.</summary>
        public bool IsEditing { get { return editor != null; } }

        private static string Get(ViewItem item, int column)
        {
            if (column == 0) return item.Text;
            return column - 1 < item.Values.Length ? item.Values[column - 1] : null;
        }

        private static void Put(ViewItem item, int column, string text)
        {
            if (column == 0) { item.Text = text; return; }
            if (column - 1 >= item.Values.Length)
            {
                var values = new string[column];
                Array.Copy(item.Values, values, item.Values.Length);
                item.Values = values;
            }
            item.Values[column - 1] = text;
        }

        private bool Editable(int column)
        {
            return !IsReadOnly && column >= 0 && (Columns.Count == 0 ? column == 0 : column < Columns.Count && !Columns[column].IsReadOnly);
        }

        /// <inheritdoc/>
        protected override void OnItemActivated(ViewItem item, int column)
        {
            if (column < 0) for (int c = 0; c < Math.Max(1, Columns.Count); c++) if (Editable(c)) { column = c; break; }
            if (item != null && item.IsEnabled && Editable(column)) BeginEdit(item, column);
            else base.OnItemActivated(item, column);
        }

        /// <summary>Starts editing <paramref name="item"/>'s cell in <paramref name="column"/>.</summary>
        public void BeginEdit(ViewItem item, int column)
        {
            if (Figure == null || !Editable(column)) return;
            EndEdit(true);
            ScrollIntoView(item, column < Columns.Count ? Columns[column] : null);
            PixelRect cell = VisibleCell(item, column);
            if (cell.Width < 4) return;
            var style = ControlStyle.Light();
            style.CornerRadius = 4;
            // the colors of the grid, whatever its look
            style.FillColor = Style.FillColor.WithAlpha((byte)255);
            style.TextColor = Style.TextColor;
            style.BorderColor = Style.BorderColor;
            style.PaddingX = Style.PaddingX + 2;
            style.ShadowColor = Color.FromARGB(0);
            style.FontName = Style.FontName;
            style.FontSize = Style.FontSize;
            editedItem = item;
            editedColumn = column;
            editor = new InPlaceEditor(this, Get(item, column) ?? "", true) { Style = style };
            editor.Cancelled += (s, e) => EndEdit(false);
            editor.Submitted += (s, e) => EndEdit(true);
            editor.LostFocus += (s, e) => EndEdit(true);
            Figure.Add(editor, new PixelPlacement(new PixelRect(cell.Left, cell.Right, cell.Bottom + 1, cell.Top - 1)));
            Figure.Layout(Figure.Input.Width, Figure.Input.Height);
            editor.Focus();
            editor.Select(0, editor.Text.Length);
        }

        /// <summary>Ends the editing and keeps the text, unless <see cref="CellEditEnding"/> refuses it.</summary>
        public void CommitEdit() { EndEdit(true); }

        /// <summary>Ends the editing and keeps the old text.</summary>
        public void CancelEdit() { EndEdit(false); }

        private void EndEdit(bool keep)
        {
            TextBox field = editor;
            if (field == null) return;
            editor = null;
            ViewItem item = editedItem;
            int column = editedColumn;
            if (field.IsFocused) { field.Unfocus(); Focus(); }   // Enter: the keyboard goes back to the grid
            if (field.Figure != null) field.Figure.Remove(field);
            if (!keep || item == null) return;
            string old = Get(item, column) ?? "";
            if (old == field.Text) return;
            var args = new CellEditEventArgs(item, column, old, field.Text);
            EventHandler<CellEditEventArgs> editing = CellEditEnding;
            if (editing != null) editing(this, args);
            if (args.Cancel) return;
            Put(item, column, args.NewText);
            if (item.DataSource != null) item.DataSource.Write(item, column, args.NewText);   // into the object; shown as it then has it
            EventHandler<CellEditEventArgs> edited = CellEditEnded;
            if (edited != null) edited(this, args);
        }

        /// <inheritdoc/>
        protected override void OnScrolled() { EndEdit(true); }
    }
}
