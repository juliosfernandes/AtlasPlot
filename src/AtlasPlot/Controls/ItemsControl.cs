using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using AtlasPlot.Xml;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// What <see cref="ListBox"/> and <see cref="TreeView"/> share: rows of <see cref="ViewItem"/>s drawn in the figure,
    /// only the visible ones (a list may hold many thousands), optional columns with a header, check boxes, color
    /// swatches, selection, a scroll bar. The wheel, a drag on the rows (a finger) or the scroll bar scroll it; the
    /// arrow keys, Space and Enter work while the mouse is over it; a double click activates an item.
    /// </summary>
    public abstract partial class ItemsControl : Control, ISkiaRenderable, IInputElement, IHoverable, IBackdropBlur
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        private struct Row
        {
            public ViewItem Item;
            public int Depth;
            public int Parent;      // the row of its parent, or -1
            public bool IsLast;     // no sibling after it
        }

        private readonly List<Row> rows = new List<Row>();
        private float offset;
        private int hover = -1, focus = -1;
        private ViewItem anchor;            // where a range starts
        private bool focusShown;            // the keys moved the current row: it is outlined
        private bool pressed, scrolling, thumbDrag;
        private int resizing = -1;          // the column whose right end is dragged, or -1
        private float resizeFrom;           // where the drag began
        private float[] resizeWidths;       // the widths the columns had then
        private bool overGrip;              // the resize cursor is ours to take back
        private Pixel pressPixel;
        private float pressOffset;
        private ViewItem lastClicked;
        private DateTime lastClickTime;

        /// <summary>The items (the top level of a tree).</summary>
        [Content]
        public List<ViewItem> Items { get; } = new List<ViewItem>();

        /// <summary>The columns. None: one column, without a header.</summary>
        public List<DataGridColumn> Columns { get; } = new List<DataGridColumn>();

        /// <summary>The look.</summary>
        public ListStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private ListStyle style = ListStyle.Light();
        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return ControlPainter.ShadowRoom(Style.ShadowColor, Style.ShadowBlur, 2); } }

        /// <summary>Which items can be selected: none, one, or several (<see cref="SelectionMode.Multiple"/>, <see cref="SelectionMode.MultipleSameLevel"/>, <see cref="SelectionMode.Toggle"/>). Going back to one keeps the first, and to one level those on the first's.</summary>
        public SelectionMode SelectionMode
        {
            get { return selectionMode; }
            set
            {
                SetProperty(ref selectionMode, value);
                if (value == SelectionMode.Single && SelectedItems.Skip(1).Any()) SelectedItems = new[] { SelectedItem };
                else if (value == SelectionMode.MultipleSameLevel) ChangeSelection(() => { });
            }
        }
        private SelectionMode selectionMode = SelectionMode.Single;

        /// <summary>
        /// True: the selected rows are highlighted only while the control has the keyboard focus; what is selected does not
        /// change. False (default, unlike in Windows Forms): they stay highlighted when the focus goes elsewhere.
        /// </summary>
        public bool HideSelection { get { return hideSelection; } set { SetProperty(ref hideSelection, value); } }
        private bool hideSelection;

        /// <summary>
        /// True: the selection is never emptied, neither by the user (Ctrl + click on the only selected item) nor by code
        /// (<see cref="UnselectAll"/>): the item that was selected stays. Setting it selects the first enabled item when
        /// none is. Default: false.
        /// </summary>
        public bool AlwaysSelected
        {
            get { return alwaysSelected; }
            set
            {
                SetProperty(ref alwaysSelected, value);
                if (!value || selectionMode == SelectionMode.None || SelectedItem != null) return;
                ViewItem first = AllItems.FirstOrDefault(i => i.IsEnabled);
                if (first != null) Select(first);
            }
        }
        private bool alwaysSelected;

        // the highlight of a selected row shows
        private bool ShowsSelection { get { return !hideSelection || IsFocused; } }

        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>Raised once when the selection changes, by the user or by code, with what it added and removed.</summary>
        public event EventHandler<SelectionChangedEventArgs> SelectionChanged;

        /// <summary>Raised when a check box is flipped (by a click or Space).</summary>
        public event EventHandler<ViewItemEventArgs> ItemChecked;

        /// <summary>Raised on a double click or Enter on an item.</summary>
        public event EventHandler<ViewItemEventArgs> ItemActivated;

        /// <summary>Raised when the mouse comes over another item (null: it left the rows).</summary>
        public event EventHandler<ViewItemEventArgs> ItemHovered;

        /// <summary>The item under the mouse, or null.</summary>
        public ViewItem HoveredItem { get { return hover >= 0 && hover < rows.Count ? rows[hover].Item : null; } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>True for a tree: children shown under their parent, with expand arrows.</summary>
        protected abstract bool IsTree { get; }

        // how a tree draws its nodes (see TreeView)
        internal virtual TreeExpanderKind Expander { get { return TreeExpanderKind.Chevron; } }
        internal virtual bool DrawsTreeLines { get { return false; } }

        /// <summary>How far the rows are scrolled, in pixels.</summary>
        public float ScrollOffset
        {
            get { return offset; }
            set { offset = value; Clamp(); Invalidate(); }
        }

        /// <summary>Every item, children included (depth first).</summary>
        public IEnumerable<ViewItem> AllItems
        {
            get
            {
                var stack = new Stack<ViewItem>(Enumerable.Reverse(Items));
                while (stack.Count > 0)
                {
                    ViewItem item = stack.Pop();
                    yield return item;
                    if (IsTree) for (int i = item.Items.Count - 1; i >= 0; i--) stack.Push(item.Items[i]);
                }
            }
        }

        /// <summary>The selected items, in the order of the rows; setting it selects those and no others (null: none).</summary>
        public IEnumerable<ViewItem> SelectedItems
        {
            get { return AllItems.Where(i => i.IsSelected); }
            set
            {
                var wanted = new HashSet<ViewItem>(value ?? new ViewItem[0]);
                if (selectionMode == SelectionMode.Single && wanted.Count > 1) wanted = new HashSet<ViewItem> { AllItems.FirstOrDefault(wanted.Contains) };
                ChangeSelection(() => { foreach (ViewItem item in AllItems) item.IsSelected = wanted.Contains(item); });
            }
        }

        private bool IsMultiple { get { return selectionMode != SelectionMode.None && selectionMode != SelectionMode.Single; } }

        /// <summary>Selects <paramref name="item"/>: alone, or added to the selection where several can be selected.</summary>
        public void Select(ViewItem item, bool add = false)
        {
            if (item == null) return;
            ChangeSelection(() =>
            {
                if (!add || !IsMultiple) ClearSelection(item);
                item.IsSelected = true;
            }, item);
            anchor = item;
        }

        /// <summary>Takes <paramref name="item"/> out of the selection.</summary>
        public void Unselect(ViewItem item)
        {
            if (item != null) ChangeSelection(() => item.IsSelected = false);
        }

        /// <summary>
        /// Selects the rows from <paramref name="from"/> to <paramref name="to"/>, both included, in either order: alone, or added to the
        /// selection. It needs a mode in which several can be selected; disabled items are left out, and with
        /// <see cref="SelectionMode.MultipleSameLevel"/> those on another level than <paramref name="from"/>.
        /// </summary>
        public void SelectRange(ViewItem from, ViewItem to, bool add = false)
        {
            if (!IsMultiple) return;
            RefreshRows();
            int a = IndexOf(from), b = IndexOf(to);
            if (a < 0 || b < 0) return;
            ChangeSelection(() =>
            {
                if (!add) ClearSelection(null);
                for (int k = Math.Min(a, b); k <= Math.Max(a, b); k++)
                    if (rows[k].Item.IsEnabled && (selectionMode != SelectionMode.MultipleSameLevel || rows[k].Depth == rows[a].Depth)) rows[k].Item.IsSelected = true;
            }, from);
        }

        /// <summary>Selects every row that is enabled, as Ctrl + A does (in a tree, those of the open nodes; with <see cref="SelectionMode.MultipleSameLevel"/>, those on the level of the selection), where several can be selected.</summary>
        public void SelectAll()
        {
            RefreshRows();
            if (!IsMultiple || rows.Count == 0) return;
            int first = 0;
            if (selectionMode == SelectionMode.MultipleSameLevel)
            {
                int current = rows.FindIndex(r => r.Item.IsSelected);
                if (current >= 0) first = rows.FindIndex(r => r.Depth == rows[current].Depth);
            }
            SelectRange(rows[first].Item, rows[rows.Count - 1].Item);
        }

        /// <summary>Selects nothing.</summary>
        public void UnselectAll() { ChangeSelection(() => ClearSelection(null)); }

        // unselects what is not on the level of an item (null: of the first selected one)
        private void KeepLevelOf(ViewItem lead)
        {
            List<ViewItem> selected = SelectedItems.ToList();
            if (selected.Count < 2) return;
            var level = new HashSet<ViewItem>(Items);
            while (level.Count > 0 && !level.Contains(lead ?? selected[0])) level = new HashSet<ViewItem>(level.SelectMany(i => i.Items));
            foreach (ViewItem item in selected) if (!level.Contains(item)) item.IsSelected = false;
        }

        // runs a change, and tells once what it added and removed; with MultipleSameLevel, the level of the lead stays
        private bool ChangeSelection(Action change, ViewItem lead = null)
        {
            var before = new HashSet<ViewItem>(SelectedItems);
            change();
            if (IsTree && selectionMode == SelectionMode.MultipleSameLevel) KeepLevelOf(lead);
            List<ViewItem> after = SelectedItems.ToList();
            if (alwaysSelected && after.Count == 0 && before.Count > 0)
            {
                // it would be empty: the first one that was selected stays
                ViewItem kept = AllItems.FirstOrDefault(before.Contains);
                if (kept != null) { kept.IsSelected = true; after.Add(kept); }
            }
            List<ViewItem> added = after.Where(i => !before.Contains(i)).ToList();
            before.ExceptWith(after);
            if (added.Count == 0 && before.Count == 0) return false;
            Invalidate();
            EventHandler<SelectionChangedEventArgs> handler = SelectionChanged;
            if (handler != null)
            {
                handler(this, new SelectionChangedEventArgs(before.ToList(), added));
                if (Figure != null) Figure.Invalidate();   // the application may have changed anything
            }
            return true;
        }

        /// <summary>
        /// True (default): the user changes a column's width by dragging the line at its right end in the header (each
        /// <see cref="DataGridColumn.CanUserResize"/> may still say no): the line follows the pointer, the next column giving or
        /// taking the room (with no filling column, the columns after it move along). False: the columns keep the widths
        /// given.
        /// </summary>
        public bool CanUserResizeColumns { get { return canResizeColumns; } set { SetProperty(ref canResizeColumns, value); } }
        private bool canResizeColumns = true;

        /// <summary>A column's width was changed by the user (dragging its line in the header).</summary>
        public event EventHandler ColumnResized;

        /// <summary>
        /// The first selected item, or null; setting it selects only that item (null: none) and shows it, as
        /// <see cref="ScrollIntoView"/> does.
        /// </summary>
        public ViewItem SelectedItem
        {
            get { return SelectedItems.FirstOrDefault(); }
            set
            {
                RefreshRows();
                ScrollIntoView(value);   // first: a node in a closed parent has no row before
                focus = IndexOf(value);
                anchor = value;
                ChangeSelection(() =>
                {
                    ClearSelection(value);
                    if (value != null) value.IsSelected = true;
                });
                Invalidate();
            }
        }

        /// <summary>Flips <paramref name="item"/>'s check box from code (raises <see cref="ItemChecked"/>).</summary>
        public void SetChecked(ViewItem item, bool isChecked)
        {
            if (item == null || item.IsChecked == isChecked) return;
            item.IsChecked = isChecked;
            EventHandler<ViewItemEventArgs> handler = ItemChecked;
            if (handler != null) handler(this, new ViewItemEventArgs(item));
        }

        private ViewItem toShow;

        /// <summary>
        /// Makes <paramref name="item"/> visible (<c>EnsureVisible</c> in Windows Forms): its closed parents are expanded, from
        /// the top down, each raising <see cref="TreeView.ItemExpanded"/>, and the rows scroll as little as needed. The
        /// selection does not change.
        /// </summary>
        public void ScrollIntoView(ViewItem item)
        {
            if (item == null) return;
            float before = offset;
            bool opened = false;
            if (IsTree)
                foreach (ViewItem parent in PathTo(item).Where(p => p != item && !p.IsExpanded))
                {
                    parent.IsExpanded = opened = true;
                    OnExpandedChanged(parent);
                }
            RefreshRows();
            ScrollToRow(item);
            if (opened || offset != before || toShow != null) Invalidate();
        }

        // scrolls to the row of an item whose parents are open
        private void ScrollToRow(ViewItem item)
        {
            toShow = null;
            int row = IndexOf(item);
            if (row < 0) return;
            SKRect content = Content(LastRect);
            // not laid out yet: when it is first drawn, its height known
            if (content.Height <= 0) { toShow = item; return; }
            float h = Style.RowHeight, top = row * h;
            if (top < offset) offset = top;
            else if (top + h > offset + content.Height) offset = top + h - content.Height;
            Clamp();
        }

        /// <summary>Where <paramref name="item"/>'s row is, in figure pixels (empty when it is not shown): for tests and recipes.</summary>
        public PixelRect ItemRect(ViewItem item)
        {
            RefreshRows();
            int i = IndexOf(item);
            if (i < 0) return default(PixelRect);
            SKRect r = RowRect(Content(LastRect), i);
            return new PixelRect(r.Left, r.Right, r.Bottom, r.Top);
        }

        #region Rows and geometry

        private void RefreshRows()
        {
            rows.Clear();
            for (int i = 0; i < Items.Count; i++) AddRows(Items[i], 0, -1, i == Items.Count - 1);
            if (hover >= rows.Count) hover = -1;
            if (focus >= rows.Count) focus = rows.Count - 1;
            Clamp();
        }

        private void AddRows(ViewItem item, int depth, int parent, bool isLast)
        {
            int row = rows.Count;
            rows.Add(new Row { Item = item, Depth = depth, Parent = parent, IsLast = isLast });
            if (IsTree && item.IsExpanded)
                for (int i = 0; i < item.Items.Count; i++) AddRows(item.Items[i], depth + 1, row, i == item.Items.Count - 1);
        }

        private int IndexOf(ViewItem item) { return item == null ? -1 : rows.FindIndex(r => r.Item == item); }

        private List<ViewItem> PathTo(ViewItem item)
        {
            var path = new List<ViewItem>();
            Func<ViewItem, bool> find = null;
            find = node =>
            {
                path.Add(node);
                if (node == item) return true;
                foreach (ViewItem child in node.Items) if (find(child)) return true;
                path.RemoveAt(path.Count - 1);
                return false;
            };
            foreach (ViewItem root in Items) if (find(root)) return path;
            return path;
        }

        private float HeaderHeight { get { return Columns.Count > 0 ? Style.RowHeight : 0; } }

        private SKRect Box(PixelRect rect) { return new SKRect(rect.Left + 0.5f, rect.Top + 0.5f, rect.Right - 0.5f, rect.Bottom - 0.5f); }

        /// <summary>Where the rows go (without the header, the inset and the scroll bar's room).</summary>
        private SKRect Content(PixelRect rect)
        {
            SKRect box = Box(rect);
            float top = box.Top + Style.Inset + HeaderHeight;
            var content = new SKRect(box.Left + Style.Inset, top, box.Right - Style.Inset, Math.Max(top, box.Bottom - Style.Inset));
            if (TotalHeight > content.Height) content.Right -= 8;   // room for the scroll bar
            return content;
        }

        private float TotalHeight { get { return rows.Count * Style.RowHeight; } }

        private void Clamp()
        {
            SKRect content = Content(LastRect);
            float max = Math.Max(0, TotalHeight - content.Height);
            offset = Math.Max(0, Math.Min(max, offset));
        }

        private int RowAt(Pixel p)
        {
            SKRect content = Content(LastRect);
            if (!content.Contains(p.X, p.Y)) return -1;
            int i = (int)Math.Floor((p.Y - content.Top + offset) / Style.RowHeight);
            return i >= 0 && i < rows.Count ? i : -1;
        }

        private SKRect RowRect(SKRect content, int i)
        {
            float top = content.Top + i * Style.RowHeight - offset;
            return new SKRect(content.Left, top, content.Right, top + Style.RowHeight);
        }

        /// <summary>Left and right of each column in <paramref name="content"/>.</summary>
        private float[] ColumnEdges(SKRect content)
        {
            if (Columns.Count == 0) return new[] { content.Left, content.Right };
            int fills = Columns.Count(c => c.Width <= 0);
            float fillMin = Columns.Where(c => c.Width <= 0).Sum(c => Math.Max(30, c.MinWidth));
            var widths = Columns.Select(c => c.Width > 0 ? c.Width : 0f).ToArray();
            // too narrow (a phone): the fixed columns give up room, each down to its MinWidth, so the filling ones keep
            // theirs (the names, beside their icons)
            float excess = widths.Sum() - (content.Width - fillMin);
            float slack = Columns.Where(c => c.Width > 0).Sum(c => Math.Max(0, c.Width - c.MinWidth));
            if (fills > 0 && excess > 0 && slack > 0)
            {
                float share = Math.Min(1, excess / slack);
                for (int c = 0; c < Columns.Count; c++)
                    if (Columns[c].Width > 0) widths[c] -= Math.Max(0, Columns[c].Width - Columns[c].MinWidth) * share;
            }
            float fill = fills == 0 ? 0 : (content.Width - widths.Sum()) / fills;
            var edges = new float[Columns.Count + 1];
            edges[0] = content.Left;
            for (int c = 0; c < Columns.Count; c++)
            {
                float w = Columns[c].Width > 0 ? widths[c] : Math.Max(Math.Max(30, Columns[c].MinWidth), fill);
                edges[c + 1] = edges[c] + w;
            }
            return edges;
        }

        /// <summary>The parts of the first cell of row <paramref name="i"/>: the expand arrow, the check box, and where the swatch and text begin.</summary>
        private void Parts(SKRect row, int i, out SKRect expander, out SKRect check, out float textLeft)
        {
            ListStyle s = Style;
            ViewItem item = rows[i].Item;
            float x = row.Left + s.PaddingX + rows[i].Depth * s.Indent;
            expander = SKRect.Empty;
            if (IsTree)
            {
                expander = new SKRect(x - 4, row.Top, x + 14, row.Bottom);
                x += 16;
            }
            check = SKRect.Empty;
            if (item.IsChecked.HasValue)
            {
                float size = Math.Min(16, s.RowHeight - 10);
                check = SKRect.Create(x, row.MidY - size / 2, size, size);
                x += size + s.PaddingX * 0.75f;
            }
            if (item.Swatch.HasValue) x += 12 + s.PaddingX * 0.75f;
            if (item.Icon != null || item.ExpandedIcon != null) x += s.IconSize + s.PaddingX * 0.6f;
            textLeft = x;
        }

        private SKRect Thumb(PixelRect rect)
        {
            SKRect content = Content(rect);
            float total = TotalHeight;
            if (total <= content.Height) return SKRect.Empty;
            float height = Math.Max(24, content.Height * content.Height / total);
            float top = content.Top + (content.Height - height) * offset / (total - content.Height);
            float x = Box(rect).Right - Style.Inset - 6;
            return new SKRect(x, top, x + 5, top + height);
        }

        #endregion

        #region Input

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            float before = offset;
            InputResult result = ExecuteCore(input, action);
            if (offset != before) OnScrolled();
            return result;
        }

        /// <summary>The rows scrolled (a subclass ends what it placed over a cell).</summary>
        protected virtual void OnScrolled() { }

        /// <summary>The column at <paramref name="x"/> (figure pixels), or 0.</summary>
        private int ColumnAt(float x)
        {
            float[] edges = ColumnEdges(Content(LastRect));
            for (int c = 0; c + 1 < edges.Length; c++) if (x >= edges[c] && x < edges[c + 1]) return c;
            return 0;
        }

        /// <summary>Where the cell of <paramref name="item"/> in <paramref name="column"/> is, in figure pixels (empty when not shown).</summary>
        public PixelRect CellRect(ViewItem item, int column)
        {
            RefreshRows();
            int i = IndexOf(item);
            if (i < 0) return default(PixelRect);
            SKRect content = Content(LastRect);
            SKRect row = RowRect(content, i);
            float[] edges = ColumnEdges(content);
            column = Math.Max(0, Math.Min(edges.Length - 2, column));
            float left = edges[column];
            if (column == 0)
            {
                SKRect expander, check;
                Parts(row, i, out expander, out check, out left);
                left -= Style.PaddingX * 0.5f;
            }
            return new PixelRect(left, edges[column + 1], row.Bottom, row.Top);
        }

        // the column whose right end (in the header) is under the pixel and can be dragged, or -1
        private int GripAt(Pixel pixel)
        {
            if (!CanUserResizeColumns || Columns.Count < 2) return -1;
            SKRect box = Box(LastRect), content = Content(LastRect);
            if (pixel.Y < box.Top || pixel.Y > content.Top) return -1;
            float[] edges = ColumnEdges(content);
            for (int c = 0; c + 1 < Columns.Count; c++)
                if (Math.Abs(pixel.X - edges[c + 1]) <= 4 && Resizable(c)) return c;
            return -1;
        }

        // a fixed column changes its own width (a filling one gives or takes the room); a filling one changes by the
        // next one taking or giving the room
        private bool Resizable(int c)
        {
            if (!Columns[c].CanUserResize) return false;
            return Columns[c].Width > 0 || (c + 1 < Columns.Count && Columns[c + 1].Width > 0 && Columns[c + 1].CanUserResize);
        }

        // the dragged line follows the pointer: the column on its left grows by what the one on its right gives (a
        // filling column's width follows by itself); with no filling column, the columns after it move along
        private void Resize(float dx)
        {
            int c = resizing;
            float[] w = resizeWidths;
            DataGridColumn left = Columns[c], right = Columns[c + 1];
            bool anyFill = Columns.Any(k => k.Width <= 0);
            bool rightGives = right.Width <= 0 || right.CanUserResize;
            if (left.Width <= 0)
            {
                dx = Math.Max(Math.Min(dx, w[c + 1] - right.MinWidth), left.MinWidth - w[c]);
                right.Width = w[c + 1] - dx;
            }
            else if (!anyFill || !rightGives)
            {
                // no room to take on the right: this column alone changes (a filling one, if any, gives the room)
                int fill = Columns.FindIndex(k => k.Width <= 0);
                if (fill >= 0) dx = Math.Min(dx, w[fill] - Math.Max(30, Columns[fill].MinWidth));
                left.Width = Math.Max(left.MinWidth, w[c] + dx);
            }
            else
            {
                dx = Math.Max(Math.Min(dx, w[c + 1] - Math.Max(30, right.MinWidth)), left.MinWidth - w[c]);
                left.Width = w[c] + dx;
                if (right.Width > 0) right.Width = w[c + 1] - dx;
            }
        }

        private InputResult ExecuteCore(UserInputProcessor input, IUserAction action)
        {
            RefreshRows();
            var mouse = action as IMouseAction;
            var button = mouse as IMouseButtonAction;

            // the line between two columns in the header: a drag changes their widths
            if (resizing >= 0)
            {
                if (mouse is MouseMove) { Resize(mouse.Pixel.X - resizeFrom); return InputResult.Primary; }
                if (button != null && button.Button == MouseButton.Left && !button.IsPressed)
                {
                    resizing = -1;
                    EventHandler resized = ColumnResized;
                    if (resized != null) resized(this, EventArgs.Empty);
                    return InputResult.Done;
                }
                return InputResult.Primary;
            }
            if (mouse != null && !pressed)
            {
                int grip = GripAt(mouse.Pixel);
                if (grip >= 0 && button != null && button.Button == MouseButton.Left && button.IsPressed)
                {
                    resizing = grip;
                    resizeFrom = mouse.Pixel.X;
                    float[] edges = ColumnEdges(Content(LastRect));
                    resizeWidths = Enumerable.Range(0, Columns.Count).Select(k => edges[k + 1] - edges[k]).ToArray();
                    return InputResult.Primary;
                }
                if (grip >= 0 && mouse is MouseMove) { input.Cursor = FigureCursor.SizeWE; overGrip = true; }
                else if (overGrip) { input.Cursor = FigureCursor.Default; overGrip = false; }
            }

            if (action is MouseWheelUp || action is MouseWheelDown)
            {
                offset += (action is MouseWheelUp ? -3 : 3) * Style.RowHeight;
                Clamp();
                return InputResult.Done;   // the plot below does not zoom
            }

            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    pressed = true;
                    scrolling = false;
                    pressPixel = button.Pixel;
                    pressOffset = offset;
                    pressRow = RowAt(button.Pixel);
                    SKRect thumb = Thumb(LastRect);
                    thumbDrag = !thumb.IsEmpty && button.Pixel.X >= thumb.Left - 4;
                    if (thumbDrag && !thumb.Contains(thumb.MidX, button.Pixel.Y))
                    {
                        // a press on the bar beside the thumb: the thumb jumps there
                        SKRect content = Content(LastRect);
                        offset = (button.Pixel.Y - content.Top) / content.Height * TotalHeight - content.Height / 2;
                        Clamp();
                        pressOffset = offset;
                    }
                    return InputResult.Primary;
                }
                if (!pressed) return InputResult.None;
                pressed = false;
                if (!thumbDrag && !scrolling) Click(input, button.Pixel, action.DateTime);
                thumbDrag = scrolling = false;
                return InputResult.Done;
            }

            if (pressed)
            {
                if (mouse is MouseMove)
                {
                    float dy = mouse.Pixel.Y - pressPixel.Y;
                    SKRect content = Content(LastRect);
                    if (thumbDrag)
                        offset = pressOffset + dy * TotalHeight / Math.Max(1, content.Height);
                    else
                    {
                        // with the mouse, a drag on a row may take the rows away (CanDragItems)
                        if (!scrolling && TryStartItemDrag(input, mouse.Pixel)) return InputResult.Done;
                        // a drag on the rows scrolls them, as a finger does
                        if (!scrolling && Math.Abs(dy) > 6 && TotalHeight > content.Height) { scrolling = true; SetHover(-1); }
                        if (scrolling) offset = pressOffset - dy;
                    }
                    Clamp();
                }
                return InputResult.Primary;
            }

            if (mouse is MouseMove)
            {
                int at = RowAt(mouse.Pixel);
                if (!SetHover(at)) return InputResult.Consumed;
                // with a handler of ItemHovered, your code may have changed anything
                if (ItemHovered != null) return InputResult.Done;
                Invalidate();
                return InputResult.Consumed;
            }

            var key = action as KeyDown;
            if (key != null && rows.Count > 0) return OnKey(input, key.Key);
            return InputResult.None;
        }

        private bool SetHover(int row)
        {
            if (row == hover) return false;
            hover = row;
            EventHandler<ViewItemEventArgs> handler = ItemHovered;
            if (handler == null) return true;
            handler(this, new ViewItemEventArgs(HoveredItem));
            // your code may have changed anything (a plot's lines, as an interactive legend does): the whole figure
            if (Figure != null) Figure.Invalidate();
            return true;
        }

        private void Click(UserInputProcessor input, Pixel pixel, DateTime time)
        {
            int i = RowAt(pixel);
            if (i < 0) return;
            ViewItem item = rows[i].Item;
            SKRect expander, check;
            float textLeft;
            Parts(RowRect(Content(LastRect), i), i, out expander, out check, out textLeft);
            if (IsTree && item.Items.Count > 0 && expander.Contains(pixel.X, pixel.Y))
            {
                Toggle(item);
                return;
            }
            if (!item.IsEnabled) return;
            SKRect hit = check;
            hit.Inflate(4, 4);
            if (item.IsChecked.HasValue && hit.Contains(pixel.X, pixel.Y))
            {
                SetChecked(item, !item.IsChecked.Value);
                return;
            }
            focusShown = false;
            Select(i, input.Keys.Modifiers);
            bool twice = item == lastClicked && (time - lastClickTime).TotalMilliseconds < 450;
            lastClicked = twice ? null : item;
            lastClickTime = time;
            if (twice) OnItemActivated(item, ColumnAt(pixel.X));
        }

        private void Toggle(ViewItem item)
        {
            item.IsExpanded = !item.IsExpanded;
            OnExpandedChanged(item);
            RefreshRows();
        }

        /// <summary>Called when a node is expanded or collapsed (by the user, or to show a node in it).</summary>
        protected virtual void OnExpandedChanged(ViewItem item) { }

        /// <summary>
        /// A double click (in <paramref name="column"/>) or Enter (column -1) on <paramref name="item"/>: raises
        /// <see cref="ItemActivated"/>; a subclass may do more (a grid edits the cell).
        /// </summary>
        protected virtual void OnItemActivated(ViewItem item, int column) { Activate(item); }

        private void Activate(ViewItem item)
        {
            EventHandler<ViewItemEventArgs> handler = ItemActivated;
            if (handler != null) handler(this, new ViewItemEventArgs(item));
            else if (IsTree && item.Items.Count > 0) Toggle(item);   // a double click opens a node, unless the application says otherwise
        }

        private void ClearSelection(ViewItem except)
        {
            foreach (ViewItem item in AllItems) if (item != except) item.IsSelected = false;
        }

        // a click on a row, or an arrow key to it, with the keys held
        private void Select(int row, Modifiers modifiers)
        {
            ViewItem item = rows[row].Item;
            focus = row;
            if (SelectionMode == SelectionMode.None || !item.IsEnabled) return;
            bool shift = (modifiers & Modifiers.Shift) != 0, ctrl = (modifiers & Modifiers.Control) != 0;
            if (IsMultiple && shift && IndexOf(anchor) >= 0) SelectRange(anchor, item, ctrl || SelectionMode == SelectionMode.Toggle);   // the range starts where it did
            else if (IsMultiple && (ctrl || SelectionMode == SelectionMode.Toggle)) Flip(item);
            else Select(item);
        }

        private void Flip(ViewItem item)
        {
            ChangeSelection(() => item.IsSelected = !item.IsSelected, item.IsSelected ? null : item);
            anchor = item;
        }

        private InputResult OnKey(UserInputProcessor input, Key key)
        {
            int row = focus < 0 ? 0 : focus;
            ViewItem item = rows[row].Item;
            Modifiers held = input.Keys.Modifiers;
            bool ctrl = (held & Modifiers.Control) != 0;
            if (IsMultiple && ctrl && key.Equals(Key.Character('A'))) { SelectAll(); return InputResult.Done; }
            if (key.Equals(Key.Down) || key.Equals(Key.Up) || key.Equals(Key.Home) || key.Equals(Key.End))
            {
                int next = key.Equals(Key.Home) ? 0 : key.Equals(Key.End) ? rows.Count - 1 : Math.Max(0, Math.Min(rows.Count - 1, focus < 0 ? 0 : row + (key.Equals(Key.Down) ? 1 : -1)));
                // Ctrl, and any arrow in the Toggle mode, moves the current row and leaves the selection: Space changes it
                if (IsMultiple && (held & Modifiers.Shift) == 0 && (ctrl || SelectionMode == SelectionMode.Toggle)) { focus = next; Invalidate(); }
                else Select(next, held & Modifiers.Shift);
                focusShown = true;
                ScrollIntoView(rows[next].Item);
                return InputResult.Done;
            }
            if (IsTree && key.Equals(Key.Right) && item.Items.Count > 0 && !item.IsExpanded) { Toggle(item); return InputResult.Done; }
            if (IsTree && key.Equals(Key.Left))
            {
                if (item.IsExpanded && item.Items.Count > 0) Toggle(item);
                else
                {
                    // to the parent
                    for (int k = row - 1; k >= 0; k--)
                        if (rows[k].Depth < rows[row].Depth) { Select(k, Modifiers.None); ScrollIntoView(rows[k].Item); break; }
                }
                return InputResult.Done;
            }
            if (key.Equals(Key.Space) && IsMultiple && item.IsEnabled && (ctrl || !item.IsChecked.HasValue)) { focus = row; Flip(item); return InputResult.Done; }
            if (key.Equals(Key.Space) && item.IsChecked.HasValue && item.IsEnabled) { SetChecked(item, !item.IsChecked.Value); return InputResult.Done; }
            if (key.Equals(Key.Enter)) { OnItemActivated(item, -1); return InputResult.Done; }
            return InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e)
        {
            IsPointerOver = false;
            SetHover(-1);
            // the resize cursor goes with the pointer (not during a resize: the drag keeps it)
            if (overGrip && resizing < 0 && Figure != null) { Figure.Input.Cursor = FigureCursor.Default; overGrip = false; }
        }

        float IBackdropBlur.BackdropBlur { get { return Style.BackdropBlur; } }

        IEnumerable<SKRoundRect> IBackdropBlur.BackdropShapes
        {
            get { yield return new SKRoundRect(Box(LastRect), Style.CornerRadius); }
        }

        #endregion

        #region Drawing

        /// <inheritdoc/>
        public virtual void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            RefreshRows();
            if (toShow != null) ScrollToRow(toShow);
            ListStyle s = Style;
            SKRect box = Box(rect);
            using (var shape = new SKRoundRect(box, s.CornerRadius))
            {
                ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, s.ShadowBlur, 2);
                using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(shape, fill);
                canvas.Save();
                canvas.ClipRoundRect(shape, SKClipOperation.Intersect, true);

                SKRect content = Content(rect);
                float[] edges = ColumnEdges(content);
                if (Columns.Count > 0) DrawHeader(canvas, box, content, edges);

                canvas.Save();
                canvas.ClipRect(new SKRect(box.Left, content.Top, box.Right, content.Bottom));
                int first = Math.Max(0, (int)Math.Floor(offset / s.RowHeight));
                int last = Math.Min(rows.Count - 1, (int)Math.Ceiling((offset + content.Height) / s.RowHeight));
                using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor))
                    for (int i = first; i <= last; i++) DrawRow(canvas, content, edges, i, text, options);
                DrawDrop(canvas, content);
                canvas.Restore();

                SKRect thumb = Thumb(rect);
                if (!thumb.IsEmpty)
                    using (SKPaint bar = ControlPainter.Fill(s.ScrollbarColor))
                        canvas.DrawRoundRect(thumb, thumb.Width / 2, thumb.Width / 2, bar);
                canvas.Restore();

                if (s.BorderColor.A > 0 && s.BorderWidth > 0)
                    using (SKPaint border = ControlPainter.Stroke(s.BorderColor, s.BorderWidth))
                        canvas.DrawRoundRect(shape, border);
            }
        }

        private void DrawHeader(SKCanvas canvas, SKRect box, SKRect content, float[] edges)
        {
            ListStyle s = Style;
            var band = new SKRect(box.Left, box.Top, box.Right, content.Top);
            using (SKPaint fill = ControlPainter.Fill(s.HeaderFillColor)) canvas.DrawRect(band, fill);
            using (var line = new SKPaint { Color = ControlPainter.Sk(s.BorderColor), StrokeWidth = 1 })
                canvas.DrawLine(box.Left, (float)Math.Round(content.Top) - 0.5f, box.Right, (float)Math.Round(content.Top) - 0.5f, line);
            // a short line between two headers, where a drag resizes them (the rows have none)
            if (s.HeaderSeparatorColor.A > 0 && Columns.Count > 1)
                using (var line = new SKPaint { Color = ControlPainter.Sk(s.HeaderSeparatorColor), StrokeWidth = 1, IsAntialias = false })
                {
                    float inset = Math.Max(4, (content.Top - band.Top) * 0.25f);
                    for (int c = 0; c + 1 < Columns.Count; c++)
                    {
                        float x = (float)Math.Round(edges[c + 1]) - 0.5f;
                        canvas.DrawLine(x, band.Top + inset, x, content.Top - inset, line);
                    }
                }
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize - 1, true, s.HeaderTextColor))
                for (int c = 0; c < Columns.Count; c++)
                    DrawCell(canvas, Columns[c].Header, edges[c] + s.PaddingX, edges[c + 1] - s.PaddingX, (band.Top + s.Inset + content.Top) / 2, Columns[c].AlignRight, text);
        }

        private static void DrawCell(SKCanvas canvas, string value, float left, float right, float midY, bool alignRight, SKPaint text)
        {
            if (string.IsNullOrEmpty(value) || right <= left) return;
            // too long for the cell: cut, with an ellipsis
            if (text.MeasureText(value) > right - left)
            {
                const string dots = "…";
                int n = value.Length;
                while (n > 0 && text.MeasureText(value.Substring(0, n) + dots) > right - left) n--;
                value = n > 0 ? value.Substring(0, n).TrimEnd() + dots : "";
                if (value.Length == 0) return;
            }
            canvas.Save();
            canvas.ClipRect(new SKRect(left, midY - 100, right, midY + 100));
            text.TextAlign = alignRight ? SKTextAlign.Right : SKTextAlign.Left;
            ControlPainter.DrawTextMiddle(canvas, value, alignRight ? right : left, midY, text);
            text.TextAlign = SKTextAlign.Left;
            canvas.Restore();
        }

        // the middle of the expander of a node at a depth, on a pixel's center
        private float ExpanderX(SKRect row, int depth)
        {
            return (float)Math.Floor(row.Left + Style.PaddingX + depth * Style.Indent + 5) + 0.5f;
        }

        // the part in row i of the lines that join the nodes: its own branch, and the lines of its ancestors going on below
        private void DrawTreeLines(SKCanvas canvas, SKRect row, int i)
        {
            Row node = rows[i];
            // past the row's ends, where the row's clip cuts them: the lines of two rows meet without a gap
            float top = row.Top - 1, bottom = row.Bottom + 1, middle = (float)Math.Floor(row.MidY) + 0.5f;
            float x = ExpanderX(row, node.Depth);
            // the lines stop at the expander
            float gap = node.Item.Items.Count == 0 ? 0 : Expander == TreeExpanderKind.PlusMinus ? 4.5f : 7;
            using (var line = new SKPaint { Color = ControlPainter.Sk(Style.TreeLineColor), StrokeWidth = 1 })
            {
                if (i > 0) canvas.DrawLine(x, top, x, gap > 0 ? middle - gap : middle + 0.5f, line);
                if (!node.IsLast) canvas.DrawLine(x, gap > 0 ? middle + gap : middle + 0.5f, x, bottom, line);
                float end = row.Left + Style.PaddingX + node.Depth * Style.Indent + 14;
                if (end > x + gap) canvas.DrawLine(x + (gap > 0 ? gap : 0.5f), middle, end, middle, line);
                for (int k = node.Parent; k >= 0; k = rows[k].Parent)
                {
                    if (rows[k].IsLast) continue;
                    float above = ExpanderX(row, rows[k].Depth);
                    canvas.DrawLine(above, top, above, bottom, line);
                }
            }
        }

        private void DrawRow(SKCanvas canvas, SKRect content, float[] edges, int i, SKPaint text, SkiaRenderOptions options)
        {
            ListStyle s = Style;
            ViewItem item = rows[i].Item;
            SKRect row = RowRect(content, i);
            bool selected = item.IsSelected && ShowsSelection;
            if (selected)
                using (SKPaint fill = ControlPainter.Fill(s.SelectedFillColor)) canvas.DrawRoundRect(row, s.RowCornerRadius, s.RowCornerRadius, fill);
            else if (i == hover && item.IsEnabled && !options.Vector)
                using (SKPaint fill = ControlPainter.Fill(s.HoverFillColor)) canvas.DrawRoundRect(row, s.RowCornerRadius, s.RowCornerRadius, fill);
            if (i == focus && focusShown && IsMultiple && IsFocused && !options.Vector)
            {
                SKRect current = row;
                current.Inflate(-1, -1);
                using (SKPaint line = ControlPainter.Stroke(s.CheckColor, 1)) canvas.DrawRoundRect(current, s.RowCornerRadius, s.RowCornerRadius, line);
            }
            if (s.GridLineColor.A > 0)
                using (var line = new SKPaint { Color = ControlPainter.Sk(s.GridLineColor), StrokeWidth = 1 })
                    canvas.DrawLine(row.Left, (float)Math.Round(row.Bottom) - 0.5f, row.Right, (float)Math.Round(row.Bottom) - 0.5f, line);

            SKRect expander, check;
            float x;
            Parts(row, i, out expander, out check, out x);
            // the first cell's parts stay in the first column, however narrow
            canvas.Save();
            canvas.ClipRect(new SKRect(row.Left, row.Top, Columns.Count > 1 ? edges[1] : row.Right, row.Bottom));
            if (IsTree && DrawsTreeLines && s.TreeLineColor.A > 0) DrawTreeLines(canvas, row, i);
            if (IsTree && item.Items.Count > 0 && Expander == TreeExpanderKind.PlusMinus)
                using (SKPaint line = ControlPainter.Stroke(s.ExpanderColor, 1))
                {
                    // on the pixels' centers, so the thin lines are sharp
                    float cx = ExpanderX(row, rows[i].Depth), cy = (float)Math.Floor(row.MidY) + 0.5f;
                    canvas.DrawRect(new SKRect(cx - 4, cy - 4, cx + 4, cy + 4), line);
                    line.StrokeCap = SKStrokeCap.Butt;
                    canvas.DrawLine(cx - 2.5f, cy, cx + 2.5f, cy, line);
                    if (!item.IsExpanded) canvas.DrawLine(cx, cy - 2.5f, cx, cy + 2.5f, line);
                }
            else if (IsTree && item.Items.Count > 0)
                using (SKPaint arrow = ControlPainter.Stroke(s.ExpanderColor, 1.6f))
                using (var path = new SKPath())
                {
                    float cx = expander.Left + 9, cy = row.MidY;
                    if (item.IsExpanded) { path.MoveTo(cx - 4, cy - 2); path.LineTo(cx, cy + 2); path.LineTo(cx + 4, cy - 2); }
                    else { path.MoveTo(cx - 2, cy - 4); path.LineTo(cx + 2, cy); path.LineTo(cx - 2, cy + 4); }
                    canvas.DrawPath(path, arrow);
                }
            if (item.IsChecked.HasValue)
            {
                bool on = item.IsChecked.Value;
                Color boxColor = !item.IsEnabled ? s.DisabledTextColor : s.CheckColor;
                if (on)
                {
                    using (SKPaint fill = ControlPainter.Fill(boxColor)) canvas.DrawRoundRect(check, 3, 3, fill);
                    ControlPainter.DrawCheck(canvas, check, new Color(255, 255, 255), 1.8f);
                }
                else
                {
                    SKRect inner = check;
                    inner.Inflate(-0.75f, -0.75f);
                    using (SKPaint border = ControlPainter.Stroke(s.CheckBorderColor, 1.5f)) canvas.DrawRoundRect(inner, 3, 3, border);
                }
            }
            if (item.Swatch.HasValue)
            {
                float left = x - 12 - s.PaddingX * 0.75f;
                using (SKPaint fill = ControlPainter.Fill(item.Swatch.Value))
                    canvas.DrawRoundRect(SKRect.Create(left, row.MidY - 6, 12, 12), 3, 3, fill);
            }

            Color main = !item.IsEnabled ? s.DisabledTextColor : selected ? s.SelectedTextColor : s.TextColor;
            Icons.IconSource icon = item.IsExpanded && item.ExpandedIcon != null ? item.ExpandedIcon : item.Icon ?? item.ExpandedIcon;
            if (icon != null)
                icon.Draw(canvas, SKRect.Create(x - s.IconSize - s.PaddingX * 0.6f, row.MidY - s.IconSize / 2, s.IconSize, s.IconSize), main, item.IsEnabled);
            text.Color = ControlPainter.Sk(main);
            DrawCell(canvas, item.Text, x, edges[1] - s.PaddingX, row.MidY, false, text);
            canvas.Restore();
            text.Color = ControlPainter.Sk(!item.IsEnabled ? s.DisabledTextColor : selected ? s.SelectedTextColor : s.SecondaryTextColor);
            for (int c = 1; c < Columns.Count; c++)
            {
                string value = c - 1 < item.Values.Length ? item.Values[c - 1] : null;
                DrawCell(canvas, value, edges[c] + s.PaddingX, edges[c + 1] - s.PaddingX, row.MidY, Columns[c].AlignRight, text);
            }
        }

        #endregion
    }

    /// <summary>
    /// A list drawn in the figure (see <see cref="ItemsControl"/>): rows of <see cref="ViewItem"/>s with optional columns,
    /// check boxes and color swatches, such as a legend whose check boxes show and hide the series.
    /// </summary>
    public class ListBox : ItemsControl
    {
        /// <summary>An empty list.</summary>
        public ListBox() { }

        /// <summary>A list of <paramref name="items"/>.</summary>
        public ListBox(IEnumerable<ViewItem> items) { Items.AddRange(items); }

        /// <inheritdoc/>
        protected override bool IsTree { get { return false; } }

        /// <summary>The place of the first selected item, or -1; setting it selects that item alone (-1: none).</summary>
        public int SelectedIndex
        {
            get { return Items.FindIndex(i => i.IsSelected); }
            set { SelectedItem = value >= 0 && value < Items.Count ? Items[value] : null; }
        }

        /// <summary>The places of the selected items, in order; setting it selects those and no others (null: none).</summary>
        public IReadOnlyList<int> SelectedIndexes
        {
            get { return Enumerable.Range(0, Items.Count).Where(i => Items[i].IsSelected).ToList(); }
            set { SelectedItems = value == null ? null : value.Where(i => i >= 0 && i < Items.Count).Select(i => Items[i]); }
        }

        /// <summary>Adds an item showing <paramref name="text"/> (and <paramref name="values"/> in the other columns); returns it.</summary>
        public ViewItem Add(string text, params string[] values)
        {
            var item = new ViewItem(text, values);
            Items.Add(item);
            Invalidate();
            return item;
        }
    }

    /// <summary>
    /// A tree drawn in the figure (see <see cref="ItemsControl"/>): <see cref="ViewItem"/>s with
    /// <see cref="ViewItem.Items"/>, opened and closed by their arrow (or + and − box, see <see cref="ExpanderKind"/>), a double click or the Left and Right keys.
    /// With <see cref="ItemsControl.Columns"/> it is a tree with columns (a tree list).
    /// </summary>
    public class TreeView : ItemsControl
    {
        /// <summary>
        /// Raised when a node is expanded or collapsed by the user, by <see cref="Expand"/>, or to show a node in it
        /// (<see cref="ItemsControl.ScrollIntoView"/>).
        /// </summary>
        public event EventHandler<ViewItemEventArgs> ItemExpanded;

        /// <inheritdoc/>
        protected override bool IsTree { get { return true; } }

        /// <summary>What opens and closes a node: an arrow (default), or a box with + and −.</summary>
        public TreeExpanderKind ExpanderKind { get { return expanderKind; } set { SetProperty(ref expanderKind, value); } }
        private TreeExpanderKind expanderKind = TreeExpanderKind.Chevron;

        /// <summary>
        /// True to draw the lines that join each node to its parent and siblings, in <see cref="ListStyle.TreeLineColor"/>.
        /// Default: false.
        /// </summary>
        public bool ShowLines { get { return showLines; } set { SetProperty(ref showLines, value); } }
        private bool showLines;

        internal override TreeExpanderKind Expander { get { return expanderKind; } }
        internal override bool DrawsTreeLines { get { return showLines; } }

        /// <summary>Adds a top-level node showing <paramref name="text"/>; returns it.</summary>
        public ViewItem Add(string text, params string[] values)
        {
            var item = new ViewItem(text, values);
            Items.Add(item);
            Invalidate();
            return item;
        }

        /// <summary>Expands (or collapses) <paramref name="item"/> as a click on its arrow does: <see cref="ItemExpanded"/> is raised.</summary>
        public void Expand(ViewItem item, bool expand = true)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (item.IsExpanded == expand) return;
            item.IsExpanded = expand;
            OnExpandedChanged(item);
            Invalidate();
        }

        /// <summary>Expands every node (or collapses them).</summary>
        public void ExpandAll(bool expand = true)
        {
            foreach (ViewItem item in AllItems) if (item.Items.Count > 0) item.IsExpanded = expand;
        }

        /// <inheritdoc/>
        protected override void OnExpandedChanged(ViewItem item)
        {
            EventHandler<ViewItemEventArgs> handler = ItemExpanded;
            if (handler != null) handler(this, new ViewItemEventArgs(item));
        }
    }
}
