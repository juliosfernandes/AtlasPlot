using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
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
        public bool IsEditing { get { return editor != null || calendar != null || choices != null; } }

        private static string Get(ViewItem item, int column) { return ValueOf(item, column); }

        private bool Editable(int column)
        {
            return !IsReadOnly && column >= 0 && (Columns.Count == 0 ? column == 0 : column < Columns.Count && !Columns[column].IsReadOnly);
        }

        internal override bool CanEditCell(int column) { return !IsReadOnly && base.CanEditCell(column); }

        internal override bool ClearsCells { get { return true; } }

        /// <inheritdoc/>
        protected override void OnItemActivated(ViewItem item, int column)
        {
            // Enter: the first column that edits (a check box changes with a click or Space, not here)
            if (column < 0) for (int c = 0; c < Math.Max(1, Columns.Count); c++) if (Editable(c) && !(c < Columns.Count && Columns[c].IsCheckBox)) { column = c; break; }
            if (item != null && item.IsEnabled && Editable(column) && !(column < Columns.Count && Columns[column].IsCheckBox)) BeginEdit(item, column);
            else base.OnItemActivated(item, column);
        }

        /// <summary>
        /// Starts editing <paramref name="item"/>'s cell in <paramref name="column"/>, as its column's type edits: a text field (a
        /// number with ↑ and ↓ a step), the calendar of a date, the options of a list; a check box changes at once.
        /// </summary>
        public void BeginEdit(ViewItem item, int column)
        {
            if (Figure == null || !Editable(column) || item == null) return;
            EndEdit(true);
            DataGridColumn type = column < Columns.Count ? Columns[column] : null;
            if (type != null && type.IsCheckBox) { ToggleCheckCell(item, column); return; }
            ScrollIntoView(item, type);
            PixelRect cell = VisibleCell(item, column);
            if (cell.Width < 4) return;
            editedItem = item;
            editedColumn = column;
            currentColumn = column;
            ForgetNotice(item, column);   // what the last edit was told goes with this one
            var date = type as DataGridDateColumn;
            if (date != null) { EditDate(item, column, date, cell); return; }
            var list = type as DataGridComboBoxColumn;
            if (list != null) { EditChoice(item, column, list, cell); return; }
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
            var number = type as DataGridNumericColumn;
            editedText = number != null ? number.EditText(Get(item, column)) : Get(item, column) ?? "";
            editor = new InPlaceEditor(this, editedText, true) { Style = style };
            if (number != null) editor.Step = direction => StepNumber(number, direction);   // as a NumericUpDown: ↑ and ↓
            editor.ErrorDisplay = ErrorDisplay.Tip;   // a text refused: the field shows why, in a tip, and stays
            InPlaceEditor typing = editor;
            editor.TextChanged += (s, e) => DataValidationErrors.ClearErrors(typing);   // typed again: the message waits for the next Enter
            editor.Cancelled += (s, e) => EndEdit(false);
            editor.Submitted += (s, e) => Submit();
            editor.Committing = () =>
            {
                // a shortcut while typing in the cell: the object takes the text now, the cell stays open
                if (editor != typing || editedItem == null || typing.Text == editedText) return;
                if (CommitCell(editedItem, editedColumn, typing.Text)) editedText = typing.Text;
            };
            editor.LostFocus += (s, e) => EndEdit(true);
            Figure.Add(editor, new PixelPlacement(new PixelRect(cell.Left, cell.Right, cell.Bottom + 1, cell.Top - 1)));
            Figure.Layout(Figure.Input.Width, Figure.Input.Height);
            editor.Focus();
            editor.Select(0, editor.Text.Length);
        }

        private string editedText;   // what the text field began with
        private Calendar calendar;
        private ContextMenu choices;

        // ↑ and ↓ in a number's field: a step from what is typed, within the column's range
        private void StepNumber(DataGridNumericColumn number, int direction)
        {
            if (editor == null) return;
            double now;
            if (!number.TryNumber(editor.Text, out now)) number.TryNumber(editedText, out now);
            double next = number.Limit(now + direction * number.Increment);
            editor.Text = next.ToString("G12", System.Globalization.CultureInfo.CurrentCulture);
            editor.Select(0, editor.Text.Length);
        }

        // a date: the calendar of a CalendarDatePicker beside the cell; a day clicked (with no time) or Enter keeps it, Escape
        // keeps the old one, Tab keeps it and goes on, a click elsewhere keeps it
        private void EditDate(ViewItem item, int column, DataGridDateColumn type, PixelRect cell)
        {
            // the object's own date (the text may leave out the day or the time), else the cell's text
            DateTime d;
            object own = item.DataSource != null ? type.ValueOf(item.DataItem) : null;
            DateTime? start = own is DateTime ? (DateTime)own : own is DateTimeOffset ? ((DateTimeOffset)own).LocalDateTime
                : type.TryDate(Get(item, column), out d) ? d : (DateTime?)null;
            var panel = new Calendar(start) { ShowTime = type.ShowTime, DisplayDateStart = type.DisplayDateStart, DisplayDateEnd = type.DisplayDateEnd, Opener = this };
            calendar = panel;
            bool done = false;
            Action<bool> finish = keep =>
            {
                if (done) return;
                done = true;
                if (calendar == panel) calendar = null;
                editedItem = null;
                Figure figure = panel.Figure;
                if (panel.IsFocused && figure != null) figure.Input.KeyboardFocus = Figure == figure ? this : null;
                if (figure != null) { figure.Remove(panel); figure.InvalidateFrame(); }
                if (keep && panel.SelectedDate.HasValue && panel.SelectedDate != start)
                {
                    // the date itself, not its text read back: a format that leaves out the day or the year loses nothing
                    // a day clicked keeps the time the object had (the calendar keeps it), shown or not
                    DateTime chosen = panel.SelectedDate.Value;
                    CommitCell(item, column, type.Format(chosen), chosen);
                }
                Redraw();
            };
            panel.Dismiss = () => finish(true);
            panel.DayChosen += (s, e) => { if (!type.ShowTime) finish(true); };
            panel.CloseRequested += (s, e) => finish(false);
            panel.LostFocus += (s, e) => finish(true);
            panel.BeforeKey = key =>
            {
                if (key.Equals(Key.Enter)) { finish(true); return true; }
                if (key.Equals(Key.Delete) && type.AcceptsEmpty(item.DataItem)) { panel.SelectedDate = null; finish(false); CommitCell(item, column, ""); Redraw(); return true; }   // no date
                if (key.Name == "Tab") { Figure f = Figure; finish(true); if (f != null) f.Input.MoveFocus((f.Input.Keys.Modifiers & Modifiers.Shift) == 0); return true; }
                return false;
            };
            Figure.Add(panel, new PixelPlacement(PopupPlacement.Beside(Figure, cell, panel.DesiredSize, false)));
            Figure.Input.KeyboardFocus = panel;
            Figure.Layout(Figure.Input.Width, Figure.Input.Height);
            Figure.InvalidateFrame();
        }

        // an option: the column's options in a menu below the cell, the one chosen checked; Escape or a click elsewhere keeps it
        private void EditChoice(ViewItem item, int column, DataGridComboBoxColumn type, PixelRect cell)
        {
            string now = Get(item, column) ?? "";
            bool fromSource = item.DataSource != null;
            object chosen = fromSource ? type.ValueOf(item.DataItem) : null;
            List<object> options = type.Options(item.DataItem);
            if (options.Count == 0 && type.ItemsSource == null) { editedItem = null; return; }
            // the option chosen is found by its object (two options may have the same text), by its text in rows of your own
            Func<object, bool> isChosen = o => fromSource ? Equals(o, chosen) : type.Display(o) == now;
            var items = options.Select(o =>
            {
                string text = type.Display(o);
                bool on = isChosen(o);
                return new MenuItem(text, () => { editedItem = null; if (!on) CommitCell(item, column, text, o); Redraw(); }) { IsChecked = on };
            }).ToList();
            // an empty option where the cell can be empty: none chosen
            if (type.AcceptsEmpty(item.DataItem))
            {
                bool empty = fromSource ? chosen == null : now.Length == 0;
                items.Insert(0, new MenuItem(Localization.Get("(none)"), () => { editedItem = null; if (!empty) CommitCell(item, column, ""); Redraw(); }) { IsChecked = empty });
            }
            MenuStyle look = MenuStyle.Light().Clone();
            look.MinWidth = cell.Width;
            var menu = new ContextMenu(items, look)
            {
                Anchor = new Pixel(cell.Left, cell.Bottom + 2),
                FlipTop = cell.Top - 2,
                Opener = this,
            };
            choices = menu;
            menu.Closed += (s, e) => { if (choices == menu) { choices = null; editedItem = null; } };
            menu.Show(Figure);
            menu.PointAtChecked();
        }

        internal override bool CommitCell(ViewItem item, int column, string text) { return CommitCell(item, column, text, null); }

        // a cell edit kept unless CellEditEnding refuses it, then written (an option chosen: its object, whatever its text)
        private bool CommitCell(ViewItem item, int column, string text, object option)
        {
            string old = Get(item, column) ?? "";
            var args = new CellEditEventArgs(item, column, old, text);
            EventHandler<CellEditEventArgs> editing = CellEditEnding;
            if (editing != null) editing(this, args);
            if (args.Cancel) return false;
            bool kept = option != null && args.NewText == text ? CommitOption(item, column, text, option) : base.CommitCell(item, column, args.NewText);
            if (!kept) return false;   // refused by the column: the cell keeps what it had
            EventHandler<CellEditEventArgs> edited = CellEditEnded;
            if (edited != null) edited(this, args);
            return true;
        }

        private bool CommitOption(ViewItem item, int column, string text, object option) { return WriteCell(item, column, text, option); }

        // Enter in a cell's field: kept, or, refused, the field stays with the message of why (Escape: the object's value;
        // Tab or a click elsewhere: the cell keeps its value and its error says so)
        private void Submit()
        {
            TextBox field = editor;
            ViewItem item = editedItem;
            int column = editedColumn;
            if (field == null || item == null) { EndEdit(true); return; }
            SetEditError(item, column, null);   // what an earlier try said is not what this one says
            if (field.Text != editedText && !CommitCell(item, column, field.Text) && item.EditErrors != null && item.EditErrors.ContainsKey(column))
            {
                DataValidationErrors.SetErrors(field, new object[] { item.EditErrors[column] });
                field.SelectAll();
                return;
            }
            editedText = field.Text;   // kept: nothing more to write as it closes
            EndEdit(true);
        }

        /// <summary>Ends the editing and keeps the text, unless <see cref="CellEditEnding"/> refuses it.</summary>
        public void CommitEdit() { EndEdit(true); }

        /// <summary>Ends the editing and keeps the old text.</summary>
        public void CancelEdit() { EndEdit(false); }

        private void EndEdit(bool keep)
        {
            if (calendar != null) { Calendar panel = calendar; calendar = null; if (panel.Dismiss != null && keep) panel.Dismiss(); else if (panel.Figure != null) panel.Figure.Remove(panel); }
            if (choices != null) { ContextMenu menu = choices; choices = null; menu.Close(); }
            TextBox field = editor;
            if (field == null) return;
            editor = null;
            ViewItem item = editedItem;
            int column = editedColumn;
            editedItem = null;
            if (field.IsFocused) { field.Unfocus(); Focus(); }   // Enter: the keyboard goes back to the grid
            if (field.Figure != null) field.Figure.Remove(field);
            if (!keep && item != null) { SetEditError(item, column, null); return; }   // Escape: the object's value, no error
            if (!keep || item == null || field.Text == editedText) return;
            CommitCell(item, column, field.Text);   // refused (not a number): the cell keeps what it had, and its error says so
        }

        /// <inheritdoc/>
        protected override void OnScrolled() { EndEdit(true); }
    }
}
