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

namespace AtlasPlot.Controls
{
    /// <summary>
    /// What <see cref="ListBox"/> and <see cref="TreeView"/> share: rows of <see cref="ViewItem"/>s drawn in the figure,
    /// only the visible ones (a list may hold many thousands), optional columns with a header, check boxes, color
    /// swatches, selection, scroll bars. The wheel (sideways with Shift), a drag on the rows (a finger) or the scroll bars
    /// scroll it; the arrow keys, Space and Enter work while the mouse is over it; a double click activates an item.
    /// </summary>
    /// <remarks>
    /// A tree keeps the list of its open nodes from one frame to the next. <see cref="ViewItem.Add(ViewItem)"/>,
    /// <see cref="ViewItem.IsExpanded"/> and the members of the control tell it that the list changed; after changing
    /// <see cref="ViewItem.Items"/> directly, call <see cref="FigureElement.Invalidate"/>.
    /// </remarks>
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

        private readonly List<Row> rows = new List<Row>();   // the open nodes of a tree; a list reads its Items
        private bool rowsStale = true;
        private int builtCount, builtStructure, builtContent;   // what the rows were made from
        private double offset, offsetX;     // double: with a million rows, a float no longer holds a pixel
        private float widest;               // with no columns: the widest row seen
        private bool widestStale = true;
        private bool panX, thumbX;          // the drag under way is sideways; it is on the horizontal bar
        private double pressOffsetX;
        private int hover = -1, focus = -1;
        private ViewItem anchor;            // where a range starts
        private bool focusShown;            // the keys moved the current row: it is outlined
        private bool pressed, scrolling, thumbDrag;
        private int resizing = -1;          // the column whose right end is dragged, or -1
        private float resizeFrom;           // where the drag began
        private float[] resizeWidths;       // the widths the columns had then
        private bool overGrip;              // the resize cursor is ours to take back
        private int headerPress = -1;       // the column whose header was pressed (as shown), or -1
        private float headerPressX;
        private bool reordering;            // a header dragged to another place
        private int reorderTo = -1;         // where it would go (as shown)
        private int lastGrip = -1;          // the line pressed last, and when: a second press soon fits the column
        private DateTime lastGripTime;
        private string builtSort = "";      // the sort the rows were made with
        private bool sortedByApplication;   // Sorting was handled: the arrow shows, Items is in the order wanted
        private readonly List<DataGridColumn> sortOrder = new List<DataGridColumn>();   // the columns sorting, first first
        private bool shiftAtPress;          // Shift was down when the header was pressed: one more column sorts
        private Dictionary<DataGridColumn, float> givenWidths;   // the widths before the user changed them, for Restore
        private Pixel pressPixel;
        private double pressOffset;
        private ViewItem lastClicked;
        private DateTime lastClickTime;

        /// <summary>The items (the top level of a tree).</summary>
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
        public ViewItem HoveredItem { get { return hover >= 0 && hover < RowCount ? RowOf(hover).Item : null; } }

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
            get { return (float)offset; }
            set { offset = value; EnsureRows(); Redraw(); }
        }

        /// <summary>How far the columns are scrolled to the left, in pixels (0 when they all fit).</summary>
        public float HorizontalScrollOffset
        {
            get { return (float)offsetX; }
            set { offsetX = value; EnsureRows(); Redraw(); }
        }

        /// <summary>
        /// Auto (default): columns that do not fit, down to their <see cref="DataGridColumn.MinWidth"/>, scroll sideways, and so do
        /// rows wider than a control without columns. Disabled: what does not fit is cut, the texts with an ellipsis.
        /// </summary>
        public ScrollBarVisibility HorizontalScrollBarVisibility { get { return horizontalBar; } set { SetProperty(ref horizontalBar, value); } }
        private ScrollBarVisibility horizontalBar = ScrollBarVisibility.Auto;

        /// <summary>
        /// How many of the first columns stay in place while the others scroll sideways. Default: 0. Those that would leave
        /// less than 60 pixels to the others scroll with them.
        /// </summary>
        public int FrozenColumnCount { get { return frozenColumns; } set { SetProperty(ref frozenColumns, Math.Max(0, value)); } }
        private int frozenColumns;

        #region ItemsSource

        private ItemsSourceView dataView;
        private Binding displayMember;
        private bool listensToAttach;
        private int checkedCount = -1;

        /// <summary>
        /// The objects it shows, as Avalonia's ItemsSource: any collection, a row per object (a node per object in a tree, its
        /// children at <see cref="TreeView.ChildrenPath"/>). Each column shows its <see cref="DataGridColumn.Binding"/>; with no
        /// columns, <see cref="DisplayMemberBinding"/> or the object's ToString(). An <c>ObservableCollection</c> (any
        /// <c>INotifyCollectionChanged</c>) inserts, removes, moves and replaces only the rows it changed, and an object that
        /// raises <c>INotifyPropertyChanged</c> is read again when its row is drawn: the selection, the scrolling, the order and
        /// the open branches stay. The texts of a row are read when it is first drawn, so a hundred thousand rows open at once.
        /// A collection changed on another thread is shown as it is then on the thread of the figure (posted to its
        /// <c>SynchronizationContext</c>, or at the next frame); the rows never change on another thread.
        /// <see cref="ItemsControl.SelectedItem"/> stays the row: the object is <see cref="SelectedValue"/>. <see cref="Items"/>
        /// holds the rows made of it; items of your own and an ItemsSource do not go together.
        /// </summary>
        public System.Collections.IEnumerable ItemsSource
        {
            get { return dataView != null ? dataView.Source : null; }
            set
            {
                if (ReferenceEquals(value, ItemsSource)) return;
                if (value != null && Items.Any(i => dataView == null || i.DataSource != dataView))
                    throw new InvalidOperationException("Items has items of its own: Items and ItemsSource do not go together (clear Items first)");
                if (!listensToAttach)
                {
                    listensToAttach = true;
                    AttachedChanged += (s, e) =>
                    {
                        if (dataView == null) return;
                        if (Figure != null) dataView.Attach(); else dataView.Detach();
                    };
                }
                if (dataView != null) dataView.Detach();
                var before = Items.ToList();
                Items.Clear();
                if (before.Any(i => i.IsSelected)) ItemsGone(before);
                if (errorRows.Count > 0) { errorRows.Clear(); CellErrorsChanged(); }   // the rows of the old source, and their errors, are gone
                dataView = value == null ? null : new ItemsSourceView(this, value);
                if (dataView != null)
                {
                    dataView.Build();
                    if (Figure != null) dataView.Attach();
                    SelectWanted();
                }
                checkedCount = -1;
                RaisePropertyChanged(nameof(ItemsSource));
                Invalidate();
            }
        }

        /// <summary>What the rows of an <see cref="ItemsSource"/> show when there are no columns (or in the first one, when its column has no binding), as Avalonia's DisplayMemberBinding. Null: the object's ToString().</summary>
        public Binding DisplayMemberBinding
        {
            get { return displayMember; }
            set { displayMember = value; RefreshItemsSource(); RaisePropertyChanged(nameof(DisplayMemberBinding)); }
        }

        /// <summary>
        /// The object of the selected row (its first, with several): of the <see cref="ItemsSource"/>, or the
        /// <see cref="ViewItem.Tag"/> of an item of your own. Setting it selects the row of that object (null, or one not shown:
        /// none). A binding to it goes both ways.
        /// </summary>
        public object SelectedValue
        {
            get
            {
                ViewItem item = SelectedItem;
                return item == null ? null : item.DataSource != null ? item.DataItem : item.Tag;
            }
            set
            {
                if (Equals(SelectedValue, value) && (value != null || SelectedItem == null)) return;
                ViewItem found = ItemOfValue(value);
                SelectedItem = found;
                wantedValue = found == null && value != null ? value : null;   // selected when its row comes (a binding made before ItemsSource)
            }
        }

        /// <summary>
        /// Reads the <see cref="ItemsSource"/> again: the objects a collection gained or lost without saying so (a
        /// <c>List</c>), and the texts of every row (after its objects changed without saying so, or a column's binding did).
        /// </summary>
        public void RefreshItemsSource()
        {
            if (dataView != null) dataView.Refresh();
            Invalidate();
        }

        private object wantedValue;
        private bool applyingWanted;
        private ViewItem focusBeforeSource;

        // the row of an object (of the source, or the Tag of an item of the application), among the rows read
        private ViewItem ItemOfValue(object value)
        {
            return value == null ? null : AllItems.FirstOrDefault(i => Equals(i.DataSource != null ? i.DataItem : i.Tag, value));
        }

        // the source is about to change its rows: the keyboard stays on the row it is on, wherever that row goes
        internal void SourceRowsChanging()
        {
            if (focusBeforeSource == null && focus >= 0 && focus < RowCount) focusBeforeSource = RowOf(focus).Item;
            rowsStale = sourceChanged = true;
        }

        private bool sourceChanged;

        // a SelectedValue whose row was not there: selected once it is
        private void SelectWanted()
        {
            if (wantedValue == null) return;
            ViewItem found = ItemOfValue(wantedValue);
            if (found == null) return;
            wantedValue = null;
            applyingWanted = true;
            try { SelectedItem = found; }
            finally { applyingWanted = false; }
        }

        // a new row for an object of the source
        internal ViewItem MakeItem() { return IsTree ? (ViewItem)new TreeViewItem() : new ListBoxItem(); }

        // where the children of an object are (a tree's ChildrenPath)
        internal virtual string ChildrenPathOrNull { get { return null; } }

        internal IEnumerable<ViewItem> AllItemsMade() { return AllItems.Where(i => i.DataSource != null).ToList(); }

        // rows taken out by the source: no longer selected, nor the anchor of a range
        internal void ItemsGone(List<ViewItem> gone)
        {
            var all = new HashSet<ViewItem>(gone.SelectMany(g => new[] { g }.Concat(Descendants(g))));
            if (anchor != null && all.Contains(anchor)) anchor = null;
            if (all.Any(i => i.IsSelected)) ChangeSelection(() => { foreach (ViewItem i in all) if (i.IsSelected) Mark(i, false); });
            rowsStale = selectionStale = widestStale = true;
            if (errorRows.Count > 0 && errorRows.RemoveWhere(all.Contains) > 0) CellErrorsChanged();   // their errors went with them
        }

        private static IEnumerable<ViewItem> Descendants(ViewItem item)
        {
            foreach (ViewItem child in item.Items)
            {
                yield return child;
                foreach (ViewItem d in Descendants(child)) yield return d;
            }
        }

        // for tests: the rows as shown, in their order
        internal List<ViewItem> ShownItemsForTests() { EnsureRows(); return Enumerable.Range(0, RowCount).Select(i => RowOf(i).Item).ToList(); }

        // for tests: what the rows would do before the next frame
        internal void ItemsSourceApplyPendingForTests() { SyncSource(); }

        internal PixelRect CellRectForTests(ViewItem item, int column) { return VisibleCell(item, column); }

        // the rows are those of the source: a change from another thread first; items of the application are refused
        private void SyncSource()
        {
            if (dataView == null) return;
            dataView.ApplyPending();
            if (sourceChanged) { sourceChanged = false; SelectWanted(); }   // the rows changed since the last frame
            if (checkedCount == Items.Count) return;
            if (Items.Any(i => i.DataSource != dataView))
                throw new InvalidOperationException("Items has items of its own while ItemsSource is set: Items and ItemsSource do not go together");
            checkedCount = Items.Count;
        }

        #endregion

        /// <summary>Every item, children included (depth first).</summary>
        public IEnumerable<ViewItem> AllItems
        {
            get { foreach (KeyValuePair<ViewItem, int> place in Walk()) yield return place.Key; }
        }

        // every item and its level, depth first
        private IEnumerable<KeyValuePair<ViewItem, int>> Walk()
        {
            if (!IsTree)
            {
                for (int i = 0; i < Items.Count; i++) yield return new KeyValuePair<ViewItem, int>(Items[i], 0);
                yield break;
            }
            // the lists being walked, and the place in each
            var lists = new List<List<ViewItem>> { Items };
            var places = new List<int> { 0 };
            while (lists.Count > 0)
            {
                int level = lists.Count - 1, at = places[level];
                if (at >= lists[level].Count) { lists.RemoveAt(level); places.RemoveAt(level); continue; }
                places[level] = at + 1;
                ViewItem item = lists[level][at];
                yield return new KeyValuePair<ViewItem, int>(item, level);
                if (item.Items.Count > 0) { lists.Add(item.Items); places.Add(0); }
            }
        }

        // where some items are, in the order of the rows, with their levels; those not here are left out
        private List<KeyValuePair<ViewItem, int>> Locate(HashSet<ViewItem> wanted)
        {
            var found = new List<KeyValuePair<ViewItem, int>>();
            if (wanted.Count == 0) return found;
            foreach (KeyValuePair<ViewItem, int> place in Walk())
                if (wanted.Contains(place.Key))
                {
                    found.Add(place);
                    if (found.Count == wanted.Count) break;
                }
            return found;
        }

        // ---- the selection: the items whose IsSelected is true, so a click does not look at every item ----

        private HashSet<ViewItem> selected = new HashSet<ViewItem>();
        private IReadOnlyList<ViewItem> ordered;    // the same in the order of the rows; null: to be made
        private bool selectionStale = true;
        private int selectionCount, selectionContent;

        private HashSet<ViewItem> Selection()
        {
            int content = ContentVersion;
            if (selectionStale || selectionCount != Items.Count || selectionContent != content)
            {
                List<ViewItem> found = AllItems.Where(i => i.IsSelected).ToList();
                selected = new HashSet<ViewItem>(found);
                ordered = found.AsReadOnly();
                selectionStale = false;
                selectionCount = Items.Count;
                selectionContent = content;
            }
            return selected;
        }

        private IReadOnlyList<ViewItem> OrderedSelection()
        {
            Selection();
            if (ordered == null)
                ordered = (selected.Count < 2 ? selected.ToList() : Locate(selected).Select(p => p.Key).ToList()).AsReadOnly();
            return ordered;
        }

        private void Mark(ViewItem item, bool isSelected)
        {
            Selection();
            item.IsSelected = isSelected;
            if (isSelected ? selected.Add(item) : selected.Remove(item)) ordered = null;
        }

        /// <summary>The selected items, in the order of the rows; setting it selects those and no others (null: none).</summary>
        public IEnumerable<ViewItem> SelectedItems
        {
            get { return OrderedSelection(); }
            set
            {
                List<ViewItem> wanted = Locate(new HashSet<ViewItem>(value ?? new ViewItem[0])).Select(p => p.Key).ToList();
                if (selectionMode == SelectionMode.Single && wanted.Count > 1) wanted.RemoveRange(1, wanted.Count - 1);
                ChangeSelection(() =>
                {
                    ClearSelection(null);
                    foreach (ViewItem item in wanted) Mark(item, true);
                });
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
                Mark(item, true);
            }, item);
            anchor = item;
        }

        /// <summary>Takes <paramref name="item"/> out of the selection.</summary>
        public void Unselect(ViewItem item)
        {
            if (item != null) ChangeSelection(() => Mark(item, false));
        }

        /// <summary>
        /// Selects the rows from <paramref name="from"/> to <paramref name="to"/>, both included, in either order: alone, or added to the
        /// selection. It needs a mode in which several can be selected; disabled items are left out, and with
        /// <see cref="SelectionMode.MultipleSameLevel"/> those on another level than <paramref name="from"/>.
        /// </summary>
        public void SelectRange(ViewItem from, ViewItem to, bool add = false)
        {
            if (!IsMultiple) return;
            int a = FindRow(from), b = FindRow(to);
            if (a < 0 || b < 0) return;
            SelectRows(a, b, add);
        }

        // from row a to row b, on the level of a
        private void SelectRows(int a, int b, bool add)
        {
            ViewItem lead = RowOf(a).Item;
            int level = RowOf(a).Depth;
            ChangeSelection(() =>
            {
                if (!add) ClearSelection(null);
                for (int k = Math.Min(a, b); k <= Math.Max(a, b); k++)
                {
                    Row row = RowOf(k);
                    if (row.Item.IsEnabled && (selectionMode != SelectionMode.MultipleSameLevel || row.Depth == level)) Mark(row.Item, true);
                }
            }, lead);
        }

        /// <summary>Selects every row that is enabled, as Ctrl + A does (in a tree, those of the open nodes; with <see cref="SelectionMode.MultipleSameLevel"/>, those on the level of the selection), where several can be selected.</summary>
        public void SelectAll()
        {
            rowsStale = true;
            EnsureRows();
            if (!IsMultiple || RowCount == 0) return;
            int first = 0;
            if (IsTree && selectionMode == SelectionMode.MultipleSameLevel)
            {
                int current = rows.FindIndex(r => r.Item.IsSelected);
                if (current >= 0) first = rows.FindIndex(r => r.Depth == rows[current].Depth);
            }
            SelectRows(first, RowCount - 1, false);
        }

        /// <summary>Selects nothing.</summary>
        public void UnselectAll() { ChangeSelection(() => ClearSelection(null)); }

        // unselects what is not on the level of an item (null: of the first selected one)
        private void KeepLevelOf(ViewItem lead)
        {
            if (Selection().Count < 2) return;
            var wanted = new HashSet<ViewItem>(selected);
            if (lead != null) wanted.Add(lead);
            List<KeyValuePair<ViewItem, int>> places = Locate(wanted);
            if (places.Count == 0) return;
            int at = Math.Max(0, places.FindIndex(p => p.Key == lead));
            foreach (KeyValuePair<ViewItem, int> place in places)
                if (place.Value != places[at].Value) Mark(place.Key, false);
        }

        // runs a change, and tells once what it added and removed; with MultipleSameLevel, the level of the lead stays
        private bool ChangeSelection(Action change, ViewItem lead = null)
        {
            IReadOnlyList<ViewItem> before = OrderedSelection();
            var was = new HashSet<ViewItem>(before);
            change();
            if (IsTree && selectionMode == SelectionMode.MultipleSameLevel) KeepLevelOf(lead);
            // it would be empty: the first one that was selected stays
            if (alwaysSelected && Selection().Count == 0 && before.Count > 0) Mark(before[0], true);
            List<ViewItem> removed = before.Where(i => !Selection().Contains(i)).ToList();
            if (removed.Count == 0 && Selection().Count == before.Count) return false;
            if (!applyingWanted) wantedValue = null;   // chosen otherwise since
            Redraw();
            EventHandler<SelectionChangedEventArgs> handler = SelectionChanged;
            if (handler != null)
            {
                handler(this, new SelectionChangedEventArgs(removed, OrderedSelection().Where(i => !was.Contains(i)).ToList()));
                if (Figure != null) Figure.InvalidateFrame();   // the application may have changed anything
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
        /// True (default): the user drags a header to put its column at another place (each
        /// <see cref="DataGridColumn.CanUserReorder"/> may still say no); the first column stays first.
        /// </summary>
        public bool CanUserReorderColumns { get { return canReorderColumns; } set { SetProperty(ref canReorderColumns, value); } }
        private bool canReorderColumns = true;

        /// <summary>
        /// True (default): a click on a header sorts the rows by its column, ascending, then descending, then not (each
        /// <see cref="DataGridColumn.CanUserSort"/> may still say no). <see cref="Sorting"/> tells it first.
        /// </summary>
        public bool CanUserSortColumns { get { return canSortColumns; } set { SetProperty(ref canSortColumns, value); } }
        private bool canSortColumns = true;

        /// <summary>
        /// True (default): with two columns or more, a small button at the right end of the header (and a right click on
        /// the header) opens the menu of the columns: each shown or hidden, the columns fitted to their content, the
        /// columns as they were given.
        /// </summary>
        public bool ShowsColumnMenu { get { return showsColumnMenu; } set { SetProperty(ref showsColumnMenu, value); } }
        private bool showsColumnMenu = true;

        /// <summary>
        /// Whether the headers of the columns show (<see cref="DataGridHeadersVisibility.Column"/> or All, the default) or
        /// not (None): a list of several columns with no header, as a list of commands with their shortcuts at the right.
        /// There are no headers of rows.
        /// </summary>
        public DataGridHeadersVisibility HeadersVisibility { get { return headersVisibility; } set { SetProperty(ref headersVisibility, value); } }
        private DataGridHeadersVisibility headersVisibility = DataGridHeadersVisibility.All;

        /// <summary>The user dragged a header to another place: <see cref="DataGridColumn.DisplayIndex"/> changed.</summary>
        public event EventHandler ColumnReordered;

        /// <summary>
        /// The user clicked a header to sort the rows (before they are sorted): <see cref="ColumnSortingEventArgs.Handled"/>
        /// set to true sorts them by the application (its own order of <see cref="Items"/>), the arrow still showing.
        /// </summary>
        public event EventHandler<ColumnSortingEventArgs> Sorting;

        /// <summary>A column was shown or hidden from the menu of the columns.</summary>
        public event EventHandler ColumnVisibilityChanged;

        /// <summary>
        /// Sorts the rows by <paramref name="column"/> (null direction: by none), as shown: <see cref="Items"/> keeps its
        /// order, and so do the children of each node of a tree, sorted under their parent. The other columns stop sorting.
        /// </summary>
        public void SortBy(DataGridColumn column, System.ComponentModel.ListSortDirection? direction)
        {
            SortBy(column, direction, false);
        }

        /// <summary>
        /// Sorts the rows by <paramref name="column"/>; with <paramref name="keepOthers"/>, after the columns that sort
        /// already (rows equal by those are ordered by this one, as a Shift+click on a header does), and a null direction
        /// takes only this column out of the sort.
        /// </summary>
        public void SortBy(DataGridColumn column, System.ComponentModel.ListSortDirection? direction, bool keepOthers)
        {
            List<DataGridColumn> order = SortColumns.ToList();
            if (!keepOthers)
            {
                foreach (DataGridColumn c in Columns) if (c != column) c.SortDirection = null;
                order.Clear();
            }
            order.Remove(column);
            if (column != null)
            {
                column.SortDirection = direction;
                if (direction.HasValue) order.Add(column);
            }
            sortOrder.Clear();
            sortOrder.AddRange(order);
            sortedByApplication = false;
            rowsStale = true;
            Redraw();
        }

        /// <summary>
        /// Which items show (null, the default: all). In a tree a node shows when it matches or one of the nodes under it
        /// does: the nodes above a match open while the filter is on (their <see cref="ViewItem.IsExpanded"/> is kept), and
        /// under a node that matches its children show as usual. <see cref="Items"/> is not changed. When what the filter
        /// looks at changes, <see cref="RefreshFilter"/> applies it again.
        /// </summary>
        public Func<ViewItem, bool> Filter
        {
            get { return filter; }
            set { filter = value; filterText = null; RefreshFilter(); }
        }
        private Func<ViewItem, bool> filter;

        /// <summary>
        /// Shows only the items with a cell (their text or a value) that contains this text, the case ignored (null or empty:
        /// all): the usual search box of a list, <c>search.TextChanged += (s, e) =&gt; list.FilterText = search.Text;</c>.
        /// It sets <see cref="Filter"/>.
        /// </summary>
        public string FilterText
        {
            get { return filterText; }
            set
            {
                string text = string.IsNullOrEmpty(value) ? null : value;
                // each cell as its column's type reads it: 12 finds 12.00 m, "true" the checked boxes
                filter = text == null ? null : (Func<ViewItem, bool>)(item => Enumerable.Range(0, item.Values.Length + 1).Any(c =>
                    c < Columns.Count ? Columns[c].Matches(ValueOf(item, c), text) : (ValueOf(item, c) ?? "").IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0));
                filterText = text;
                RefreshFilter();
            }
        }
        private string filterText;

        /// <summary>Applies <see cref="Filter"/> again, after what it looks at changed.</summary>
        public void RefreshFilter()
        {
            FilterVersion++;
            rowsStale = true;
            Redraw();
        }

        private int FilterVersion;

        /// <summary>
        /// The columns the rows are sorted by, the first first (each with its <see cref="DataGridColumn.SortDirection"/>):
        /// a click on a header makes it the only one, a Shift+click adds it after the others.
        /// </summary>
        public IReadOnlyList<DataGridColumn> SortColumns
        {
            get
            {
                var order = sortOrder.Where(c => Columns.Contains(c) && c.SortDirection.HasValue).ToList();
                order.AddRange(Columns.Where(c => c.SortDirection.HasValue && !order.Contains(c)));
                return order;
            }
        }

        /// <summary>Makes a column as wide as its widest text in the rows and in its header.</summary>
        public void FitColumn(DataGridColumn column)
        {
            int k = Columns.IndexOf(column);
            if (k < 0) return;
            Remember();
            EnsureRows();
            ListStyle s = Style;
            float widest = 0;
            using (SKPaint header = ControlPainter.Text(s.FontName, s.FontSize - 1, true, s.HeaderTextColor))
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor))
            {
                widest = header.MeasureText(column.Header ?? "") + 2 * s.PaddingX + (column.SortDirection.HasValue ? 12 : 0);
                for (int i = 0; i < RowCount; i++)
                {
                    float w = k == 0 ? RowWidth(i, text) : text.MeasureText(ValueOf(RowOf(i).Item, k) ?? "") + 2 * s.PaddingX;
                    widest = Math.Max(widest, w);
                }
            }
            column.Width = (float)Math.Ceiling(Math.Max(column.MinWidth, widest + 2));
            Redraw();
            EventHandler resized = ColumnResized;
            if (resized != null) resized(this, EventArgs.Empty);
            OnColumnLayoutChanged();
        }

        /// <summary>Puts the columns back as they were given: their widths, their order, all shown, not sorting.</summary>
        public void ResetColumns()
        {
            foreach (DataGridColumn c in Columns)
            {
                c.DisplayIndex = -1;
                c.IsVisible = true;
                c.SortDirection = null;
                sortedByApplication = false;
                sortOrder.Clear();
                float w;
                if (givenWidths != null && givenWidths.TryGetValue(c, out w)) c.Width = w;
            }
            givenWidths = null;
            rowsStale = true;
            Redraw();
            OnColumnLayoutChanged();
        }

        /// <summary>
        /// The user changed the columns: a width, the order, those shown, the sort, or put them back. Write
        /// <see cref="SaveColumnLayout"/> into the settings of the application here.
        /// </summary>
        public event EventHandler ColumnLayoutChanged;

        private void OnColumnLayoutChanged()
        {
            EventHandler changed = ColumnLayoutChanged;
            if (changed != null) changed(this, EventArgs.Empty);
        }

        /// <summary>
        /// The columns as the user left them, as one line of text to keep in the settings of the application: for each
        /// column its header, width, place, whether it shows, and its sort. <see cref="RestoreColumnLayout"/> reads it.
        /// </summary>
        public string SaveColumnLayout()
        {
            var parts = new List<string> { "1" };
            List<DataGridColumn> sorting = SortColumns.ToList();
            foreach (DataGridColumn c in Columns)
            {
                int place = sorting.IndexOf(c);
                string sort = place < 0 ? "" : (c.SortDirection == System.ComponentModel.ListSortDirection.Descending ? "D" : "A") + (place + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                parts.Add(Uri.EscapeDataString(c.Header ?? "") + ":" + c.Width.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ":"
                    + c.DisplayIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + (c.IsVisible ? "1" : "0") + ":" + sort);
            }
            return string.Join(";", parts);
        }

        /// <summary>
        /// Puts the columns as <see cref="SaveColumnLayout"/> wrote them: each found by its header (columns added since keep
        /// what they have, those gone are passed over). False, and nothing changed, when the text is not such a line.
        /// </summary>
        public bool RestoreColumnLayout(string layout)
        {
            if (string.IsNullOrEmpty(layout)) return false;
            string[] parts = layout.Split(';');
            if (parts[0] != "1") return false;
            var read = new List<KeyValuePair<DataGridColumn, string[]>>();
            var used = new HashSet<DataGridColumn>();
            for (int i = 1; i < parts.Length; i++)
            {
                string[] f = parts[i].Split(':');
                float width;
                int display;
                if (f.Length != 5 || !float.TryParse(f[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out width)
                    || !int.TryParse(f[2], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out display)) return false;
                string header;
                try { header = Uri.UnescapeDataString(f[0]); }
                catch (UriFormatException) { return false; }
                DataGridColumn column = Columns.FirstOrDefault(c => (c.Header ?? "") == header && !used.Contains(c));
                if (column == null) continue;
                used.Add(column);
                read.Add(new KeyValuePair<DataGridColumn, string[]>(column, f));
            }
            Remember();
            var sorting = new SortedDictionary<int, DataGridColumn>();
            foreach (DataGridColumn c in Columns) c.SortDirection = null;
            foreach (KeyValuePair<DataGridColumn, string[]> r in read)
            {
                string[] f = r.Value;
                DataGridColumn c = r.Key;
                c.Width = float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture);
                c.DisplayIndex = int.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture);
                c.IsVisible = f[3] != "0";
                int place;
                if (f[4].Length > 1 && int.TryParse(f[4].Substring(1), out place))
                {
                    c.SortDirection = f[4][0] == 'D' ? System.ComponentModel.ListSortDirection.Descending : System.ComponentModel.ListSortDirection.Ascending;
                    sorting[place] = c;
                }
            }
            sortOrder.Clear();
            sortOrder.AddRange(sorting.Values);
            sortedByApplication = false;
            rowsStale = true;
            Redraw();
            return true;
        }

        // the widths given, kept before the user changes one, for ResetColumns
        private void Remember()
        {
            if (givenWidths != null) return;
            givenWidths = new Dictionary<DataGridColumn, float>();
            foreach (DataGridColumn c in Columns) givenWidths[c] = c.Width;
        }

        /// <summary>
        /// The menu of the columns, opened at <paramref name="at"/> (figure pixels): each column shown or hidden (the first
        /// always shows), the columns fitted to their content, the columns as they were given.
        /// </summary>
        public void OpenColumnMenu(Pixel at)
        {
            Figure figure = Figure;
            if (figure == null || Columns.Count == 0) return;
            var items = new List<MenuItem>();
            for (int k = 0; k < Columns.Count; k++)
            {
                DataGridColumn column = Columns[k];
                bool first = k == 0;
                items.Add(new MenuItem(string.IsNullOrEmpty(column.Header) ? Localization.Format("Column {0}", k + 1) : column.Header, () =>
                {
                    column.IsVisible = !column.IsVisible;
                    Redraw();
                    EventHandler changed = ColumnVisibilityChanged;
                    if (changed != null) changed(this, EventArgs.Empty);
                    OnColumnLayoutChanged();
                }) { IsChecked = column.IsVisible || first, IsEnabled = !first });
            }
            items.Add(MenuItem.Separator());
            items.Add(new MenuItem(Localization.Get("Fit the columns to their content"), () => { foreach (int k in Shown()) FitColumn(Columns[k]); }));
            items.Add(new MenuItem(Localization.Get("Restore the columns"), ResetColumns));
            ContextMenu.Show(figure, items, at);
        }

        // the columns as shown: the first first (it holds the tree, the icon, the check box), the others by DisplayIndex,
        // those hidden left out
        private int[] Shown()
        {
            if (Columns.Count == 0) return new int[0];
            return new[] { 0 }.Concat(Enumerable.Range(1, Columns.Count - 1).Where(i => Columns[i].IsVisible)
                .OrderBy(i => Columns[i].DisplayIndex < 0 ? i : Columns[i].DisplayIndex).ThenBy(i => i)).ToArray();
        }

        private DataGridColumn[] ShownColumns() { return Shown().Select(i => Columns[i]).ToArray(); }

        // a column of Columns as shown (-1: hidden), and back
        private int DisplayOf(int column) { return Columns.Count == 0 ? column : Array.IndexOf(Shown(), column); }

        private int ColumnOf(int shown)
        {
            int[] order = Shown();
            return order.Length == 0 ? shown : order[Math.Max(0, Math.Min(order.Length - 1, shown))];
        }

        // the text of an item in a column of Columns (0: its own text)
        internal static string ValueOf(ViewItem item, int column)
        {
            if (column == 0) return item.Text;
            return column - 1 < item.Values.Length ? item.Values[column - 1] : null;
        }

        // the columns the rows are sorted by (of Columns), the first first; none when the application sorts
        private int[] SortKeys { get { return sortedByApplication ? new int[0] : SortColumns.Select(c => Columns.IndexOf(c)).ToArray(); } }

        // the rows are made one by one (a tree, sorted, filtered), not read from Items as they are
        private bool UsesRows { get { return IsTree || SortKeys.Length > 0 || Filter != null; } }

        // what a cell sorts by: the value of its type (the object's own value for a source, else its text read as the type)
        private CellKey SortKey(ViewItem item, int k)
        {
            DataGridColumn column = k < Columns.Count ? Columns[k] : null;
            bool fromSource = item.DataSource != null;
            object raw = fromSource ? item.DataSource.RawValue(item, k) : null;
            if (column == null) return fromSource ? CellKey.Of(raw) : new CellKey(ValueOf(item, k));
            object value = column.SortValue(fromSource ? null : ValueOf(item, k), raw, fromSource);
            return value is string ? new CellKey((string)value) : CellKey.Of(value);
        }

        // items in the order the sort asks: blanks, then numbers, then texts
        private IEnumerable<ViewItem> Sorted(IList<ViewItem> items)
        {
            int[] keys = SortKeys;
            if (keys.Length == 0) return items;
            bool[] down = keys.Select(k => Columns[k].SortDirection == System.ComponentModel.ListSortDirection.Descending).ToArray();
            foreach (int k in keys) Columns[k].BeginSort();   // what a column looks up for each row, made once
            // the objects of a source by the values of their properties, the others by their texts
            var keyed = items.Select((item, i) => new { item, i, key = keys.Select(k => SortKey(item, k)).ToArray() }).ToList();
            keyed.Sort((p, q) =>
            {
                for (int k = 0; k < keys.Length; k++)
                {
                    int c = p.key[k].CompareTo(q.key[k]);
                    if (c != 0) return down[k] ? -c : c;
                }
                return p.i.CompareTo(q.i);
            });
            return keyed.Select(p => p.item);
        }

        /// <summary>
        /// The first selected item, or null; setting it selects only that item (null: none) and shows it, as
        /// <see cref="ScrollIntoView(ViewItem)"/> does.
        /// </summary>
        public ViewItem SelectedItem
        {
            get { return OrderedSelection().FirstOrDefault(); }
            set
            {
                ScrollIntoView(value);   // first: a node in a closed parent has no row before
                focus = value == null ? -1 : FindRow(value);
                if (focus < 0) value = null;   // not in here
                anchor = value;
                ChangeSelection(() =>
                {
                    ClearSelection(value);
                    if (value != null) Mark(value, true);
                });
                Redraw();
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

        private ViewItem toShow;            // to scroll to once the size is known
        private DataGridColumn toShowColumn;

        /// <summary>
        /// Makes <paramref name="item"/> visible (<c>EnsureVisible</c> in Windows Forms): its closed parents are expanded, from
        /// the top down, each raising <see cref="TreeView.ItemExpanded"/>, and the rows scroll as little as needed. The
        /// selection does not change.
        /// </summary>
        public void ScrollIntoView(ViewItem item)
        {
            if (item == null) return;
            double before = offset, beforeX = offsetX;
            bool opened = false;
            int row = FindRow(item);
            if (row < 0 && IsTree)
            {
                foreach (ViewItem parent in PathTo(item).Where(p => p != item && !p.IsExpanded))
                {
                    parent.IsExpanded = opened = true;
                    OnExpandedChanged(parent);
                }
                rowsStale = true;
                EnsureRows();
                row = IndexOf(item);
            }
            toShow = null;
            if (row >= 0) ScrollToRow(row);
            if (opened || offset != before || offsetX != beforeX || toShow != null) Redraw();
        }

        /// <summary>Makes the cell of <paramref name="item"/> in <paramref name="column"/> visible, scrolling sideways too (a null item: only the column).</summary>
        public void ScrollIntoView(ViewItem item, DataGridColumn column)
        {
            ScrollIntoView(item);
            int c = DisplayOf(Columns.IndexOf(column));
            if (c < 0) return;
            double before = offsetX;
            if (Measure(LastRect).Content.Width <= 0) toShowColumn = column;
            else ScrollToColumn(c);
            if (offsetX != before || toShowColumn != null) Redraw();
        }

        private void ScrollToColumn(int c)
        {
            toShowColumn = null;
            ColumnLayout columns = Arrange(Measure(LastRect));
            if (c < columns.Frozen) return;
            float left = columns.Left(c) - columns.FrozenRight, right = columns.Right(c) - columns.ViewRight;
            if (left < 0) offsetX += left;
            else if (right > 0) offsetX += Math.Min(right, left);
            Clamp();
        }

        // scrolls to a row as little as needed
        private void ScrollToRow(int row)
        {
            SKRect content = Measure(LastRect).Content;
            // not laid out yet: when it is first drawn, its height known
            if (content.Height <= 0) { toShow = RowOf(row).Item; return; }
            if (Columns.Count == 0 && HasHorizontalScroll)
            {
                // the node too, when it starts or ends out of sight
                using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor))
                {
                    float start = RowOf(row).Depth * Style.Indent, end = RowWidth(row, text);
                    widest = Math.Max(widest, end);
                    content = Measure(LastRect).Content;
                    if (start < offsetX) offsetX = start;
                    else if (end > offsetX + content.Width) offsetX = Math.Min(start, end - content.Width);
                }
            }
            double h = Style.RowHeight, top = row * h;
            if (top < offset) offset = top;
            else if (top + h > offset + content.Height) offset = top + h - content.Height;
            Clamp();
        }

        /// <summary>Where <paramref name="item"/>'s row is, in figure pixels (empty when it is not shown): for tests and recipes.</summary>
        public PixelRect ItemRect(ViewItem item)
        {
            int i = FindRow(item);
            if (i < 0) return default(PixelRect);
            SKRect r = RowRect(Measure(LastRect).Content, i);
            return new PixelRect(r.Left, r.Right, r.Bottom, r.Top);
        }

        #region Rows and geometry

        /// <summary>Redraws it; its items are the same (<see cref="FigureElement.Invalidate"/> says they may have changed).</summary>
        private protected void Redraw()
        {
            Figure figure = Figure;
            if (figure != null) figure.Invalidate(this);
        }

        internal override void OnInvalidating() { rowsStale = selectionStale = widestStale = true; }

        // changes when the application says that anything in the figure may have changed
        private int ContentVersion { get { Figure figure = Figure; return figure == null ? -1 : figure.ContentVersion; } }

        private int RowCount { get { return UsesRows ? rows.Count : Items.Count; } }

        private Row RowOf(int i)
        {
            return UsesRows ? rows[i] : new Row { Item = Items[i], Parent = -1, IsLast = i == Items.Count - 1 };
        }

        /// <summary>An item was added at the end of <see cref="Items"/>, and nothing else changed.</summary>
        private protected void OnItemAppended()
        {
            rowsStale = true;
            if (selectionCount == Items.Count - 1) selectionCount++;
            else selectionStale = true;
            Redraw();
        }

        // the rows of a tree are made again only when something changed
        private void EnsureRows()
        {
            SyncSource();
            int structure = ViewItem.Structure, content = ContentVersion;
            // rows of your own taken out of Items: their errors went with them
            if (errorRows.Count > 0 && structure != errorsStructure)
            {
                errorsStructure = structure;
                var still = new HashSet<ViewItem>(AllItems);
                if (errorRows.RemoveWhere(i => !still.Contains(i)) > 0) CellErrorsChanged();
            }
            string sort = string.Join(",", SortKeys.Select(k => k + ":" + Columns[k].SortDirection)) + "|" + FilterVersion;
            if (UsesRows && (rowsStale || builtCount != Items.Count || builtStructure != structure || builtContent != content || builtSort != sort))
            {
                rowsStale = false;
                builtSort = sort;
                builtCount = Items.Count;
                builtStructure = structure;
                builtContent = content;
                widestStale = true;
                rows.Clear();
                shows = Filter == null ? null : new Dictionary<ViewItem, bool>();
                List<ViewItem> top = Sorted(Items.Where(Shows).ToList()).ToList();
                for (int i = 0; i < top.Count; i++) AddRows(top[i], 0, -1, i == top.Count - 1, false);
                shows = null;
            }
            if (focusBeforeSource != null)
            {
                int at = UsesRows ? rows.FindIndex(r => r.Item == focusBeforeSource) : Items.IndexOf(focusBeforeSource);
                if (at >= 0) focus = at;
                focusBeforeSource = null;
            }
            if (hover >= RowCount) hover = -1;
            if (focus >= RowCount) focus = RowCount - 1;
            Clamp();
        }

        // a row for the item, then for its children when it is open; filtered, a node above a match opens, and under a
        // node that matches (inMatch) the children show as usual
        private void AddRows(ViewItem item, int depth, int parent, bool isLast, bool inMatch)
        {
            int row = rows.Count;
            rows.Add(new Row { Item = item, Depth = depth, Parent = parent, IsLast = isLast });
            if (!IsTree) return;
            bool matched = inMatch || Filter == null || Filter(item);
            if (item.IsExpanded && item.ChildrenPending && item.DataSource != null) item.DataSource.LoadChildren(item);   // read as it opens
            if (!item.IsExpanded && matched) return;
            List<ViewItem> children = Sorted(matched ? item.Items : item.Items.Where(Shows).ToList()).ToList();
            for (int i = 0; i < children.Count; i++) AddRows(children[i], depth + 1, row, i == children.Count - 1, matched);
        }

        private Dictionary<ViewItem, bool> shows;   // while the rows are made with a filter: whether each node shows

        // the item matches the filter, or (in a tree) one under it does
        private bool Shows(ViewItem item)
        {
            if (Filter == null) return true;
            bool known;
            if (shows != null && shows.TryGetValue(item, out known)) return known;
            // a node of a source not read yet: read, to find what is under it (a cycle stops where it comes back)
            if (IsTree && item.ChildrenPending && item.DataSource != null) item.DataSource.LoadChildren(item);
            bool result = Filter(item) || (IsTree && item.Items.Any(Shows));
            if (shows != null) shows[item] = result;
            return result;
        }

        private int IndexOf(ViewItem item)
        {
            if (item == null) return -1;
            if (!UsesRows) return Items.IndexOf(item);
            for (int i = 0; i < rows.Count; i++) if (rows[i].Item == item) return i;
            return -1;
        }

        // the row of an item, also when it was just put into its parent's Items
        private int FindRow(ViewItem item)
        {
            EnsureRows();
            int row = IndexOf(item);
            if (row >= 0 || item == null || !UsesRows) return row;
            rowsStale = true;
            EnsureRows();
            return IndexOf(item);
        }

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

        private float HeaderHeight { get { return Columns.Count > 0 && (HeadersVisibility & DataGridHeadersVisibility.Column) != 0 ? Style.RowHeight : 0; } }

        private SKRect Box(PixelRect rect) { return new SKRect(rect.Left + 0.5f, rect.Top + 0.5f, rect.Right - 0.5f, rect.Bottom - 0.5f); }

        private const float BarRoom = 8;    // what a scroll bar takes from the rows

        // where the rows go, and what does not fit there
        private struct Viewport
        {
            public SKRect Content;          // without the header, the inset and the scroll bars
            public float[] Widths;          // of the columns
            public float Total;             // their sum
            public bool HasBarX;            // the horizontal bar is shown
            public float MaxX;              // how far the columns scroll
        }

        private bool HasHorizontalScroll { get { return horizontalBar != ScrollBarVisibility.Disabled; } }

        private Viewport Measure(PixelRect rect)
        {
            SKRect box = Box(rect);
            float top = box.Top + Style.Inset + HeaderHeight;
            var content = new SKRect(box.Left + Style.Inset, top, box.Right - Style.Inset, Math.Max(top, box.Bottom - Style.Inset));
            bool tall = TotalHeight > content.Height;
            if (tall) content.Right -= BarRoom;
            var view = new Viewport();
            view.Widths = ColumnWidths(content.Width, out view.Total);
            if (HasHorizontalScroll && content.Width > 0 && view.Total > content.Width + 0.5f)
            {
                if (horizontalBar == ScrollBarVisibility.Auto)
                {
                    view.HasBarX = true;
                    content.Bottom = Math.Max(top, content.Bottom - BarRoom);
                    if (!tall && TotalHeight > content.Height)
                    {
                        content.Right -= BarRoom;
                        view.Widths = ColumnWidths(content.Width, out view.Total);
                    }
                }
                view.MaxX = Math.Max(0, view.Total - content.Width);
            }
            view.Content = content;
            return view;
        }

        private double TotalHeight { get { return RowCount * (double)Style.RowHeight; } }

        private void Clamp()
        {
            Viewport view = Measure(LastRect);
            offset = Math.Max(0, Math.Min(Math.Max(0, TotalHeight - view.Content.Height), offset));
            offsetX = Math.Max(0, view.Content.Width > 0 ? Math.Min(view.MaxX, offsetX) : offsetX);
        }

        /// <summary>
        /// A right click at <paramref name="p"/> before a context menu opens: the row under it becomes the current one and is
        /// selected, unless it is in the selection already (several stay selected); outside the rows nothing changes.
        /// </summary>
        internal void SelectForMenu(Pixel p)
        {
            int i = RowAt(p);
            if (i < 0) return;
            ViewItem item = RowOf(i).Item;
            focus = i;
            if (!item.IsSelected) Select(item);
            Invalidate();
        }

        /// <summary>Where a context menu opened from the keyboard goes: below the current row (or the first selected), else below the list.</summary>
        internal PixelRect MenuAnchor
        {
            get
            {
                int i = focus >= 0 && focus < RowCount ? focus : -1;
                for (int k = 0; i < 0 && k < RowCount; k++) if (RowOf(k).Item.IsSelected) i = k;
                if (i < 0) return LastRect;
                SKRect content = Measure(LastRect).Content, r = RowRect(content, i);
                if (r.Bottom < content.Top || r.Top > content.Bottom) return LastRect;   // scrolled out of sight
                return new PixelRect(r.Left, r.Right, r.Bottom, r.Top);
            }
        }

        private int RowAt(Pixel p)
        {
            SKRect content = Measure(LastRect).Content;
            if (!content.Contains(p.X, p.Y)) return -1;
            int i = (int)Math.Floor((p.Y - content.Top + offset) / Style.RowHeight);
            return i >= 0 && i < RowCount ? i : -1;
        }

        private SKRect RowRect(SKRect content, int i)
        {
            float top = (float)(content.Top + i * (double)Style.RowHeight - offset);
            return new SKRect(content.Left, top, content.Right, top + Style.RowHeight);
        }

        // the widths of the columns in a view, and their sum
        private float[] ColumnWidths(float width, out float total)
        {
            DataGridColumn[] shown = ShownColumns();
            int count = shown.Length;
            if (count == 0)
            {
                total = HasHorizontalScroll ? Math.Max(width, widest) : width;
                return new[] { total };
            }
            var widths = new float[count];
            int fills = 0;
            float fixedSum = 0, fillMin = 0, slack = 0;
            for (int c = 0; c < count; c++)
            {
                DataGridColumn column = shown[c];
                if (column.Width > 0)
                {
                    widths[c] = column.Width;
                    fixedSum += column.Width;
                    slack += Math.Max(0, column.Width - column.MinWidth);
                }
                else { fills++; fillMin += Math.Max(30, column.MinWidth); }
            }
            // too narrow (a phone): the fixed columns give up room, each down to its MinWidth, so the filling ones keep
            // theirs (the names, beside their icons)
            float excess = fixedSum - (width - fillMin);
            if (fills > 0 && excess > 0 && slack > 0)
            {
                float share = Math.Min(1, excess / slack);
                fixedSum = 0;
                for (int c = 0; c < count; c++)
                    if (shown[c].Width > 0)
                    {
                        widths[c] -= Math.Max(0, shown[c].Width - shown[c].MinWidth) * share;
                        fixedSum += widths[c];
                    }
            }
            float fill = fills == 0 ? 0 : (width - fixedSum) / fills;
            total = 0;
            for (int c = 0; c < count; c++)
            {
                if (shown[c].Width <= 0) widths[c] = Math.Max(Math.Max(30, shown[c].MinWidth), fill);
                total += widths[c];
            }
            return widths;
        }

        // where the columns are, scrolled: the frozen ones at the left, the others from FrozenRight to ViewRight
        private struct ColumnLayout
        {
            public float[] Edges;           // not scrolled: the left of each column, and the right of the last
            public int Frozen;
            public float FrozenRight, ViewRight, Shift;

            public int Count { get { return Edges.Length - 1; } }
            public float Left(int c) { return c < Frozen ? Edges[c] : Edges[c] - Shift; }
            public float Right(int c) { return c < Frozen ? Edges[c + 1] : Edges[c + 1] - Shift; }

            // the first scrolled column that shows
            public int First
            {
                get
                {
                    int low = Frozen, high = Count;
                    while (low < high)
                    {
                        int middle = (low + high) / 2;
                        if (Right(middle) <= FrozenRight) low = middle + 1; else high = middle;
                    }
                    return low;
                }
            }
        }

        private ColumnLayout Arrange(Viewport view)
        {
            var edges = new float[view.Widths.Length + 1];
            edges[0] = view.Content.Left;
            for (int c = 0; c < view.Widths.Length; c++) edges[c + 1] = edges[c] + view.Widths[c];
            var columns = new ColumnLayout { Edges = edges, FrozenRight = view.Content.Left, ViewRight = view.Content.Right };
            if (view.MaxX <= 0) return columns;
            columns.Frozen = Math.Min(frozenColumns, edges.Length - 1);
            while (columns.Frozen > 0 && edges[columns.Frozen] > view.Content.Right - 60) columns.Frozen--;
            columns.FrozenRight = edges[columns.Frozen];
            columns.Shift = (float)Math.Min(view.MaxX, offsetX);
            return columns;
        }

        // the first cell of a row, which holds the arrow, the check box, the icon...
        private static SKRect FirstCell(ColumnLayout columns, SKRect row)
        {
            return new SKRect(columns.Left(0), row.Top, columns.Right(0), row.Bottom);
        }

        // the room a row takes in a control without columns
        private float RowWidth(int i, SKPaint text)
        {
            SKRect expander, check;
            float left;
            Parts(new SKRect(0, 0, 0, Style.RowHeight), i, out expander, out check, out left);
            string value = RowOf(i).Item.Text;
            return left + (string.IsNullOrEmpty(value) ? 0 : text.MeasureText(value)) + Style.PaddingX;
        }

        /// <summary>The parts of the first cell (<paramref name="row"/>) of row <paramref name="i"/>: the expand arrow, the check box, and where the swatch and text begin.</summary>
        private void Parts(SKRect row, int i, out SKRect expander, out SKRect check, out float textLeft)
        {
            ListStyle s = Style;
            ViewItem item = RowOf(i).Item;
            float x = row.Left + s.PaddingX + RowOf(i).Depth * s.Indent;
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

        private SKRect Thumb(PixelRect rect, Viewport view)
        {
            SKRect content = view.Content;
            double total = TotalHeight;
            if (total <= content.Height) return SKRect.Empty;
            float height = (float)Math.Max(24, content.Height * content.Height / total);
            float top = (float)(content.Top + (content.Height - height) * offset / (total - content.Height));
            float x = Box(rect).Right - Style.Inset - 6;
            return new SKRect(x, top, x + 5, top + height);
        }

        private SKRect ThumbX(PixelRect rect, Viewport view)
        {
            if (!view.HasBarX || view.MaxX <= 0) return SKRect.Empty;
            SKRect content = view.Content;
            float width = Math.Min(content.Width, Math.Max(24, content.Width * content.Width / view.Total));
            float left = (float)(content.Left + (content.Width - width) * Math.Min(1, offsetX / view.MaxX));
            float y = Box(rect).Bottom - Style.Inset - 6;
            return new SKRect(left, y, left + width, y + 5);
        }

        #endregion

        #region Input

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            double before = offset, beforeX = offsetX;
            InputResult result = ExecuteCore(input, action);
            if (offset != before || offsetX != beforeX) OnScrolled();
            return result;
        }

        /// <summary>The rows scrolled (a subclass ends what it placed over a cell).</summary>
        protected virtual void OnScrolled() { }

        /// <summary>The column at <paramref name="x"/> (figure pixels), or 0.</summary>
        private int ColumnAt(float x)
        {
            ColumnLayout columns = Arrange(Measure(LastRect));
            int first = x < columns.FrozenRight ? 0 : columns.First, end = x < columns.FrozenRight ? columns.Frozen : columns.Count;
            for (int c = first; c < end; c++) if (x >= columns.Left(c) && x < columns.Right(c)) return c;
            return 0;
        }

        /// <summary>Where the cell of <paramref name="item"/> in <paramref name="column"/> is, in figure pixels (empty when not shown).</summary>
        public PixelRect CellRect(ViewItem item, int column)
        {
            int i = FindRow(item);
            if (i < 0) return default(PixelRect);
            column = DisplayOf(column);
            if (column < 0) return default(PixelRect);   // a column hidden
            Viewport view = Measure(LastRect);
            ColumnLayout columns = Arrange(view);
            SKRect row = RowRect(view.Content, i);
            column = Math.Max(0, Math.Min(columns.Count - 1, column));
            float left = columns.Left(column);
            if (column == 0)
            {
                SKRect expander, check;
                Parts(FirstCell(columns, row), i, out expander, out check, out left);
                left -= Style.PaddingX * 0.5f;
            }
            return new PixelRect(left, columns.Right(column), row.Bottom, row.Top);
        }

        /// <summary>
        /// Where the header of <paramref name="column"/> is, in figure pixels, scrolled as shown (empty when the column is
        /// hidden or not one of <see cref="Columns"/>, or the headers are hidden). Its right edge is the line a drag resizes.
        /// </summary>
        public PixelRect ColumnHeaderRect(DataGridColumn column)
        {
            int c = DisplayOf(Columns.IndexOf(column));
            if (c < 0 || HeaderHeight <= 0) return default(PixelRect);
            Viewport view = Measure(LastRect);
            ColumnLayout columns = Arrange(view);
            if (c >= columns.Count) return default(PixelRect);
            return new PixelRect(columns.Left(c), columns.Right(c), view.Content.Top, Box(LastRect).Top);
        }

        /// <summary>The part of a cell that is in sight sideways.</summary>
        private protected PixelRect VisibleCell(ViewItem item, int column)
        {
            PixelRect cell = CellRect(item, column);
            ColumnLayout columns = Arrange(Measure(LastRect));
            float left = Math.Max(cell.Left, DisplayOf(column) < columns.Frozen ? columns.Edges[0] : columns.FrozenRight);
            return new PixelRect(left, Math.Max(left, Math.Min(cell.Right, columns.ViewRight)), cell.Bottom, cell.Top);
        }

        // the column whose right end (in the header) is under the pixel and can be dragged, or -1
        private int GripAt(Pixel pixel)
        {
            if (!CanUserResizeColumns || Shown().Length < 2) return -1;
            SKRect box = Box(LastRect);
            Viewport view = Measure(LastRect);
            if (pixel.Y < box.Top || pixel.Y > view.Content.Top) return -1;
            ColumnLayout columns = Arrange(view);
            for (int c = 0; c < columns.Frozen; c++) if (OnGrip(columns, c, pixel.X)) return c;
            if (columns.Frozen > 0 && pixel.X < columns.FrozenRight) return -1;
            for (int c = columns.First; c < columns.Count && columns.Left(c) <= pixel.X; c++) if (OnGrip(columns, c, pixel.X)) return c;
            return -1;
        }

        private bool OnGrip(ColumnLayout columns, int c, float x)
        {
            return c + 1 < columns.Count && Math.Abs(x - columns.Right(c)) <= 4 && Resizable(c);
        }

        // a fixed column changes its own width (a filling one gives or takes the room); a filling one changes by the
        // next one taking or giving the room
        private bool Resizable(int c)
        {
            DataGridColumn[] shown = ShownColumns();
            if (!shown[c].CanUserResize) return false;
            return shown[c].Width > 0 || (c + 1 < shown.Length && shown[c + 1].Width > 0 && shown[c + 1].CanUserResize);
        }

        // the dragged line follows the pointer: the column on its left grows by what the one on its right gives (a
        // filling column's width follows by itself); with no filling column, the columns after it move along
        private void Resize(float dx)
        {
            int c = resizing;
            float[] w = resizeWidths;
            DataGridColumn[] shown = ShownColumns();
            DataGridColumn left = shown[c], right = shown[c + 1];
            bool anyFill = shown.Any(k => k.Width <= 0);
            bool rightGives = right.Width <= 0 || right.CanUserResize;
            if (left.Width <= 0)
            {
                dx = Math.Max(Math.Min(dx, w[c + 1] - right.MinWidth), left.MinWidth - w[c]);
                right.Width = w[c + 1] - dx;
            }
            else if (!anyFill || !rightGives)
            {
                // no room to take on the right: this column alone changes (a filling one, if any, gives the room)
                int fill = Array.FindIndex(shown, k => k.Width <= 0);
                if (fill >= 0) dx = Math.Min(dx, w[fill] - Math.Max(30, shown[fill].MinWidth));
                left.Width = Math.Max(left.MinWidth, w[c] + dx);
            }
            else
            {
                dx = Math.Max(Math.Min(dx, w[c + 1] - Math.Max(30, right.MinWidth)), left.MinWidth - w[c]);
                left.Width = w[c] + dx;
                if (right.Width > 0) right.Width = w[c + 1] - dx;
            }
        }

        // the small button at the right end of the header that opens the menu of the columns (empty: none)
        private SKRect ColumnMenuButton()
        {
            if (!ShowsColumnMenu || Columns.Count < 2) return SKRect.Empty;
            SKRect box = Box(LastRect);
            float bottom = Measure(LastRect).Content.Top;
            if (bottom - box.Top < 8) return SKRect.Empty;
            float h = bottom - box.Top;
            return new SKRect(box.Right - Style.Inset - h, box.Top, box.Right - Style.Inset, bottom);
        }

        internal override bool HasOwnMenuAt(Pixel pixel) { return ShowsColumnMenu && InHeader(pixel); }

        private bool InHeader(Pixel p)
        {
            if (HeaderHeight <= 0) return false;
            SKRect box = Box(LastRect);
            return p.X >= box.Left && p.X <= box.Right && p.Y >= box.Top && p.Y < Measure(LastRect).Content.Top;
        }

        private InputResult HeaderInput(UserInputProcessor input, IUserAction action, IMouseAction mouse, IMouseButtonAction button)
        {
            if (headerPress >= 0)
            {
                if (mouse is MouseMove)
                {
                    DataGridColumn column = ShownColumns()[headerPress];
                    if (!reordering && Math.Abs(mouse.Pixel.X - headerPressX) > 6 && headerPress > 0 && CanUserReorderColumns && column.CanUserReorder) reordering = true;
                    if (reordering)
                    {
                        ColumnLayout columns = Arrange(Measure(LastRect));
                        int to = 1;
                        for (int c = 1; c < columns.Count; c++) if (mouse.Pixel.X > (columns.Left(c) + columns.Right(c)) / 2) to = c + 1;
                        if (to != reorderTo) { reorderTo = to; Redraw(); }
                    }
                    return InputResult.Primary;
                }
                if (button != null && button.Button == MouseButton.Left && !button.IsPressed)
                {
                    int pressedColumn = headerPress;
                    headerPress = -1;
                    if (reordering)
                    {
                        reordering = false;
                        MoveColumn(pressedColumn, reorderTo);
                        reorderTo = -1;
                    }
                    else ClickHeader(pressedColumn, shiftAtPress);
                    return InputResult.Done;
                }
                return InputResult.Primary;
            }
            if (button == null || !button.IsPressed || !InHeader(button.Pixel)) return InputResult.None;
            SKRect menu = ColumnMenuButton();
            if (ShowsColumnMenu && (button.Button == MouseButton.Right || (button.Button == MouseButton.Left && menu.Contains(button.Pixel.X, button.Pixel.Y))))
            {
                OpenColumnMenu(new Pixel(button.Pixel.X, Measure(LastRect).Content.Top));
                return InputResult.Done;
            }
            if (button.Button != MouseButton.Left) return InputResult.None;
            headerPress = ColumnAt(button.Pixel.X);
            headerPressX = button.Pixel.X;
            shiftAtPress = (input.Keys.Modifiers & Modifiers.Shift) != 0;
            return InputResult.Primary;
        }

        // a click on a header (as shown): the rows sorted by its column, ascending, descending, then not; with Shift, the
        // column added to those sorting (or its direction changed, or taken out)
        private void ClickHeader(int shown, bool add)
        {
            DataGridColumn column = ShownColumns()[shown];
            if (!CanUserSortColumns || !column.CanUserSort) return;
            // a click alone on one of several sorting starts again from this one, ascending
            bool alone = !add && SortColumns.Count > 1;
            System.ComponentModel.ListSortDirection? next = column.SortDirection == null || alone ? System.ComponentModel.ListSortDirection.Ascending
                : column.SortDirection == System.ComponentModel.ListSortDirection.Ascending ? System.ComponentModel.ListSortDirection.Descending : (System.ComponentModel.ListSortDirection?)null;
            var e = new ColumnSortingEventArgs(column, next) { KeepsOthers = add };
            EventHandler<ColumnSortingEventArgs> sorting = Sorting;
            if (sorting != null) sorting(this, e);
            SortBy(column, next, add);
            if (e.Handled)
            {
                sortedByApplication = true;   // the arrows show; the application sorted Items itself
                rowsStale = true;
            }
            OnColumnLayoutChanged();
        }

        // a column (as shown) put at another place among those shown: the first stays first
        private void MoveColumn(int from, int to)
        {
            List<int> order = Shown().ToList();
            if (from <= 0 || from >= order.Count || to < 1) return;
            int moved = order[from];
            order.RemoveAt(from);
            if (to > from) to--;
            to = Math.Max(1, Math.Min(order.Count, to));
            order.Insert(to, moved);
            for (int k = 0; k < order.Count; k++) Columns[order[k]].DisplayIndex = k;
            Redraw();
            EventHandler reordered = ColumnReordered;
            if (reordered != null) reordered(this, EventArgs.Empty);
            OnColumnLayoutChanged();
        }

        private InputResult ExecuteCore(UserInputProcessor input, IUserAction action)
        {
            EnsureRows();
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
                    OnColumnLayoutChanged();
                    return InputResult.Done;
                }
                return InputResult.Primary;
            }
            if (mouse != null && !pressed)
            {
                int grip = GripAt(mouse.Pixel);
                if (grip >= 0 && button != null && button.Button == MouseButton.Left && button.IsPressed)
                {
                    // a second press soon on the same line: the column fits its content
                    bool twiceOnGrip = grip == lastGrip && (action.DateTime - lastGripTime).TotalMilliseconds < 450;
                    lastGrip = twiceOnGrip ? -1 : grip;
                    lastGripTime = action.DateTime;
                    if (twiceOnGrip) { FitColumn(ShownColumns()[grip]); return InputResult.Done; }
                    Remember();
                    resizing = grip;
                    resizeFrom = mouse.Pixel.X;
                    resizeWidths = Measure(LastRect).Widths;
                    return InputResult.Primary;
                }
                if (grip >= 0 && mouse is MouseMove) { input.Cursor = FigureCursor.SizeWE; overGrip = true; }
                else if (overGrip) { input.Cursor = FigureCursor.Default; overGrip = false; }
            }

            // the header: a press on a header sorts by its column or drags it to another place; the small button and a
            // right click open the menu of the columns
            InputResult header = HeaderInput(input, action, mouse, button);
            if (header.Handled) return header;

            bool turnedLeft = action is MouseWheelLeft, turnedRight = action is MouseWheelRight;
            if ((action is MouseWheelUp || action is MouseWheelDown) && (input.Keys.Modifiers & Modifiers.Shift) != 0)
            {
                turnedLeft = action is MouseWheelUp;
                turnedRight = !turnedLeft;
            }
            if ((turnedLeft || turnedRight) && Measure(LastRect).MaxX > 0)
            {
                offsetX += turnedLeft ? -60 : 60;
                Clamp();
                return InputResult.Done;
            }
            if (action is MouseWheelLeft || action is MouseWheelRight) return InputResult.None;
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
                    pressOffsetX = offsetX;
                    pressRow = RowAt(button.Pixel);
                    Viewport view = Measure(LastRect);
                    SKRect content = view.Content, thumb = Thumb(LastRect, view), bar = ThumbX(LastRect, view);
                    thumbDrag = !thumb.IsEmpty && button.Pixel.X >= thumb.Left - 4 && button.Pixel.Y <= content.Bottom;
                    thumbX = !thumbDrag && !bar.IsEmpty && button.Pixel.Y >= bar.Top - 4;
                    // a press on the bar beside the thumb: the thumb jumps there
                    if (thumbDrag && !thumb.Contains(thumb.MidX, button.Pixel.Y))
                        offset = (button.Pixel.Y - content.Top - thumb.Height / 2) / Math.Max(1, content.Height - thumb.Height) * (TotalHeight - content.Height);
                    if (thumbX && !bar.Contains(button.Pixel.X, bar.MidY))
                        offsetX = (button.Pixel.X - content.Left - bar.Width / 2) / Math.Max(1, content.Width - bar.Width) * view.MaxX;
                    Clamp();
                    pressOffset = offset;
                    pressOffsetX = offsetX;
                    return InputResult.Primary;
                }
                if (!pressed) return InputResult.None;
                pressed = false;
                if (!thumbDrag && !thumbX && !scrolling) Click(input, button.Pixel, action.DateTime);
                thumbDrag = thumbX = scrolling = false;
                return InputResult.Done;
            }

            if (pressed)
            {
                if (mouse is MouseMove)
                {
                    float dx = mouse.Pixel.X - pressPixel.X, dy = mouse.Pixel.Y - pressPixel.Y;
                    Viewport view = Measure(LastRect);
                    SKRect content = view.Content;
                    if (thumbDrag)
                        offset = pressOffset + dy * (TotalHeight - content.Height) / Math.Max(1, content.Height - Thumb(LastRect, view).Height);
                    else if (thumbX)
                        offsetX = pressOffsetX + dx * view.MaxX / Math.Max(1, content.Width - ThumbX(LastRect, view).Width);
                    else
                    {
                        // with the mouse, a drag on a row may take the rows away (CanDragItems)
                        if (!scrolling && TryStartItemDrag(input, mouse.Pixel)) return InputResult.Done;
                        // a drag on the rows scrolls them, as a finger does, the way it began: up and down, or sideways
                        if (!scrolling)
                        {
                            bool down = Math.Abs(dy) > 6 && TotalHeight > content.Height, side = Math.Abs(dx) > 6 && view.MaxX > 0;
                            if (down || side) { scrolling = true; panX = side && (!down || Math.Abs(dx) > Math.Abs(dy)); SetHover(-1); }
                        }
                        if (scrolling && panX) offsetX = pressOffsetX - dx;
                        else if (scrolling) offset = pressOffset - dy;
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
                Redraw();
                return InputResult.Consumed;
            }

            var key = action as KeyDown;
            if (key != null && RowCount > 0) return OnKey(input, key.Key);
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
            if (Figure != null) Figure.InvalidateFrame();
            return true;
        }

        private void Click(UserInputProcessor input, Pixel pixel, DateTime time)
        {
            int i = RowAt(pixel);
            if (i < 0) return;
            ViewItem item = RowOf(i).Item;
            SKRect expander, check;
            float textLeft;
            Viewport view = Measure(LastRect);
            ColumnLayout columns = Arrange(view);
            Parts(FirstCell(columns, RowRect(view.Content, i)), i, out expander, out check, out textLeft);
            bool inFirst = ColumnAt(pixel.X) == 0;   // the parts may reach under the next column, or out of sight
            if (inFirst && IsTree && item.HasChildren && expander.Contains(pixel.X, pixel.Y))
            {
                Toggle(item);
                return;
            }
            if (!item.IsEnabled) return;
            SKRect hit = check;
            hit.Inflate(4, 4);
            if (inFirst && item.IsChecked.HasValue && hit.Contains(pixel.X, pixel.Y))
            {
                SetChecked(item, !item.IsChecked.Value);
                return;
            }
            int at = ColumnAt(pixel.X), cell = ColumnOf(at);
            if (at >= 0 && cell < Columns.Count && Columns[cell].IsCheckBox)
            {
                SKRect box = at == 0 ? FirstCheckBox(textLeft, RowRect(view.Content, i)) : CheckBoxOf(columns.Left(at), columns.Right(at), RowRect(view.Content, i));
                box.Inflate(5, 5);
                if (box.Contains(pixel.X, pixel.Y) && CanEditCell(cell))
                {
                    // one click: the box changes, and the row is the current one (as Avalonia's)
                    focusShown = false;
                    if (!item.IsSelected) Select(i, Modifiers.None);
                    currentColumn = cell;
                    ToggleCheckCell(item, cell);
                    lastClicked = null;
                    return;
                }
            }
            if (at >= 0) currentColumn = cell;
            focusShown = false;
            Select(i, input.Keys.Modifiers);
            bool twice = item == lastClicked && (time - lastClickTime).TotalMilliseconds < 450;
            lastClicked = twice ? null : item;
            lastClickTime = time;
            if (twice) OnItemActivated(item, ColumnOf(ColumnAt(pixel.X)));
        }

        private void Toggle(ViewItem item)
        {
            item.IsExpanded = !item.IsExpanded;
            OnExpandedChanged(item);
            rowsStale = true;
            EnsureRows();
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
            else if (IsTree && item.HasChildren) Toggle(item);   // a double click opens a node, unless the application says otherwise
        }

        private void ClearSelection(ViewItem except)
        {
            foreach (ViewItem item in Selection().ToList()) if (item != except) Mark(item, false);
        }

        // a click on a row, or an arrow key to it, with the keys held
        private void Select(int row, Modifiers modifiers)
        {
            ViewItem item = RowOf(row).Item;
            focus = row;
            if (SelectionMode == SelectionMode.None || !item.IsEnabled) return;
            bool shift = (modifiers & Modifiers.Shift) != 0, ctrl = (modifiers & Modifiers.Control) != 0;
            int from = IsMultiple && shift ? IndexOf(anchor) : -1;
            if (from >= 0) SelectRows(from, row, ctrl || SelectionMode == SelectionMode.Toggle);   // the range starts where it did
            else if (IsMultiple && (ctrl || SelectionMode == SelectionMode.Toggle)) Flip(item);
            else Select(item);
        }

        private void Flip(ViewItem item)
        {
            ChangeSelection(() => Mark(item, !item.IsSelected), item.IsSelected ? null : item);
            anchor = item;
        }

        private InputResult OnKey(UserInputProcessor input, Key key)
        {
            int row = focus < 0 ? 0 : focus;
            ViewItem item = RowOf(row).Item;
            Modifiers held = input.Keys.Modifiers;
            bool ctrl = (held & Modifiers.Control) != 0;
            if (IsMultiple && ctrl && key.Equals(Key.Character('A'))) { SelectAll(); return InputResult.Done; }
            if (key.Equals(Key.Down) || key.Equals(Key.Up) || key.Equals(Key.Home) || key.Equals(Key.End))
            {
                int next = key.Equals(Key.Home) ? 0 : key.Equals(Key.End) ? RowCount - 1 : Math.Max(0, Math.Min(RowCount - 1, focus < 0 ? 0 : row + (key.Equals(Key.Down) ? 1 : -1)));
                // Ctrl, and any arrow in the Toggle mode, moves the current row and leaves the selection: Space changes it
                if (IsMultiple && (held & Modifiers.Shift) == 0 && (ctrl || SelectionMode == SelectionMode.Toggle)) { focus = next; Redraw(); }
                else Select(next, held & Modifiers.Shift);
                focusShown = true;
                if (next < RowCount) ScrollToRow(next);
                return InputResult.Done;
            }
            if (IsTree && key.Equals(Key.Right) && item.HasChildren && !item.IsExpanded) { Toggle(item); return InputResult.Done; }
            if (IsTree && key.Equals(Key.Left))
            {
                if (item.IsExpanded && item.HasChildren) Toggle(item);
                else
                {
                    // to the parent
                    int up = rows[row].Parent;
                    if (up >= 0) { Select(up, Modifiers.None); if (up < RowCount) ScrollToRow(up); }
                }
                return InputResult.Done;
            }
            if (!IsTree && (key.Equals(Key.Left) || key.Equals(Key.Right)) && Measure(LastRect).MaxX > 0)
            {
                offsetX += key.Equals(Key.Left) ? -60 : 60;
                Clamp();
                return InputResult.Done;
            }
            if (ctrl && key.Equals(Key.Character('C')) && SelectedItems.Any()) { CopySelection(input); return InputResult.Done; }
            if (key.Equals(Key.Delete) && ClearsCells && item.IsEnabled && CanClearCell(item, currentColumn)) { CommitCell(item, currentColumn, ""); Redraw(); return InputResult.Done; }
            int box = CheckColumnFor(item);
            if (key.Equals(Key.Space) && !ctrl && box >= 0) { focus = row; ToggleCheckCell(item, box); return InputResult.Done; }
            if (key.Equals(Key.Space) && IsMultiple && item.IsEnabled && (ctrl || !item.IsChecked.HasValue)) { focus = row; Flip(item); return InputResult.Done; }
            if (key.Equals(Key.Space) && item.IsChecked.HasValue && item.IsEnabled) { SetChecked(item, !item.IsChecked.Value); return InputResult.Done; }
            if (key.Equals(Key.Enter)) { OnItemActivated(item, -1); return InputResult.Done; }
            return InputResult.None;
        }

        #region Cells of a type

        internal int currentColumn = -1;   // the column last clicked or edited: Space changes its check box, Delete empties it

        /// <summary>True for a list whose cells the user edits (a grid): Delete empties the current cell of a number, a date or a list.</summary>
        internal virtual bool ClearsCells { get { return false; } }

        // Delete on the current cell: a number, a date or an option that can be empty, not empty yet
        private bool CanClearCell(ViewItem item, int column)
        {
            if (column < 0 || column >= Columns.Count || !CanEditCell(column)) return false;
            DataGridColumn type = Columns[column];
            if (!(type is DataGridNumericColumn || type is DataGridDateColumn || type is DataGridComboBoxColumn)) return false;
            return type.AcceptsEmpty(item.DataItem) && !string.IsNullOrEmpty(ValueOf(item, column));
        }

        /// <summary>True when the user may change the cells of <paramref name="column"/> (of Columns): it is not read-only.</summary>
        internal virtual bool CanEditCell(int column)
        {
            return column >= 0 && column < Columns.Count && !Columns[column].IsReadOnly;
        }

        // the check box column Space changes on a row: the one last clicked, else the first that can change; -1 when none
        private int CheckColumnFor(ViewItem item)
        {
            if (item == null || !item.IsEnabled) return -1;
            if (currentColumn >= 0 && currentColumn < Columns.Count && Columns[currentColumn].IsCheckBox && CanEditCell(currentColumn) && Shown().Contains(currentColumn)) return currentColumn;
            foreach (int c in Shown()) if (c < Columns.Count && Columns[c].IsCheckBox && CanEditCell(c)) return c;
            return -1;
        }

        /// <summary>The check box of a cell changed by the user: the next state, kept as a cell edit (and written to the object).</summary>
        internal void ToggleCheckCell(ViewItem item, int column)
        {
            var check = Columns[column] as DataGridCheckBoxColumn;
            if (check == null || !item.IsEnabled || !CanEditCell(column)) return;
            bool? next = check.Next(DataGridCheckBoxColumn.StateOf(ValueOf(item, column)), item.DataItem);
            CommitCell(item, column, DataGridCheckBoxColumn.TextOf(next));
            Redraw();
        }

        /// <summary>
        /// A cell changed by the user to <paramref name="text"/> (as its column reads it): kept, and written to the object of a
        /// source (which then shows what it has: a value it refused goes back). False when the column refuses the text.
        /// A grid raises its CellEditEnding and CellEditEnded around it.
        /// </summary>
        internal virtual bool CommitCell(ViewItem item, int column, string text)
        {
            DataGridColumn type = column < Columns.Count ? Columns[column] : null;
            object value = text;
            string shown = text;
            string before = ValueOf(item, column) ?? "";
            if (type != null && !type.TryRead(text, out value, out shown))
            {
                SetEditError(item, column, DataValidationErrors.Kept(NotA(type, item), before), true);   // the cell keeps its value, and says so
                return false;
            }
            // empty: written as null where the property takes it; a property of a value type refuses it (the cell keeps its value)
            if (type != null && value == null && !(type is DataGridCheckBoxColumn) && !type.AcceptsEmpty(item.DataItem))
            {
                SetEditError(item, column, DataValidationErrors.Kept(Localization.Get("A value is needed"), before), true);
                return false;
            }
            var number = type as DataGridNumericColumn;
            if (number != null && value is double && item.DataItem != null && IsWhole(number.PropertyType(item.DataItem)))
            {
                // a whole number's property: the number rounded as the column rounds (2.5 is 3), not as a conversion would
                value = Math.Round((double)value, MidpointRounding.AwayFromZero);
                shown = number.Format((double)value);
            }
            return WriteCell(item, column, shown, type == null || type.GetType() == typeof(DataGridColumn) || type is DataGridTextColumn ? (object)text : value);
        }

        /// <summary>
        /// A cell's new text kept and its value written to the object: a value the object refuses shows its own again, with a
        /// message that says why and what it keeps; a value taken may still break a rule of the property (its message).
        /// </summary>
        internal bool WriteCell(ViewItem item, int column, string shown, object value)
        {
            string before = ValueOf(item, column) ?? "";
            PutCell(item, column, shown);
            if (item.DataSource == null) { SetEditError(item, column, null); return true; }
            string why;
            if (!item.DataSource.Write(item, column, value, out why))
            {
                if (why == null) { SetEditError(item, column, null); return true; }   // nothing to write there (a one-way binding): shown again as it is
                string kept = column < Columns.Count && item.DataItem != null && Columns[column].Binding != null ? Columns[column].CellText(item.DataItem) : before;
                SetEditError(item, column, DataValidationErrors.Kept(why, kept), true);
                return false;
            }
            SetEditError(item, column, item.DataSource.RuleError(item, column));   // taken: the rules of the property (data annotations)
            return true;
        }

        // why a text is not a value of the column: "Not a number", "Not a date"...
        private static string NotA(DataGridColumn type, ViewItem item)
        {
            if (type is DataGridNumericColumn) return DataValidationErrors.NotA(item.DataItem != null && IsWhole(type.PropertyType(item.DataItem)) ? typeof(int) : typeof(double));
            if (type is DataGridDateColumn) return DataValidationErrors.NotA(typeof(DateTime));
            if (type is DataGridComboBoxColumn) return Localization.Get("Not one of the options");
            return DataValidationErrors.NotA(item.DataItem != null ? type.PropertyType(item.DataItem) : null);
        }

        #region Errors of cells

        private readonly HashSet<ViewItem> errorRows = new HashSet<ViewItem>();   // the rows with an error now (drawn or not)
        private int errorsStructure = -1;
        private int cellErrorRows { get { return errorRows.Count; } }

        /// <summary>
        /// The error of an edit of a cell (null: none), shown with a border, an icon and a tip. A notice tells of a text refused
        /// (the cell went back to the object's value): shown, but not an error of the list (<see cref="ViewItem.EditNotices"/>).
        /// </summary>
        internal void SetEditError(ViewItem item, int column, string message, bool notice = false)
        {
            if (string.IsNullOrEmpty(message))
            {
                if (item.EditNotices != null) item.EditNotices.Remove(column);
                if (item.EditErrors == null || !item.EditErrors.Remove(column)) return;
            }
            else
            {
                if (item.EditErrors == null) item.EditErrors = new Dictionary<int, string>();
                string had;
                if (item.EditErrors.TryGetValue(column, out had) && had == message && item.IsNotice(column) == notice) return;
                item.EditErrors[column] = message;
                if (notice) (item.EditNotices ?? (item.EditNotices = new HashSet<int>())).Add(column);
                else if (item.EditNotices != null) item.EditNotices.Remove(column);
            }
            CellErrorsChanged(item);
        }

        // the notice of a cell goes with its next edit
        internal void ForgetNotice(ViewItem item, int column)
        {
            if (item != null && item.IsNotice(column)) SetEditError(item, column, null);
        }

        // a value of the object changed: the errors of edits of that property (all of them, for a change of any) are no longer true
        internal void ForgetEditErrors(ViewItem item, string property)
        {
            if (item.EditErrors == null || item.EditErrors.Count == 0) return;
            List<int> gone = item.EditErrors.Keys.Where(c => string.IsNullOrEmpty(property) || (c < Columns.Count && Columns[c].Binding != null && Columns[c].Binding.Path == property)).ToList();
            foreach (int c in gone)
            {
                bool rule = !item.IsNotice(c);
                item.EditErrors.Remove(c);
                if (item.EditNotices != null) item.EditNotices.Remove(c);
                // a rule broken stays while the new value still breaks it
                string still = rule && item.DataSource != null ? item.DataSource.RuleError(item, c) : null;
                if (!string.IsNullOrEmpty(still)) item.EditErrors[c] = still;
            }
            if (gone.Count > 0) CellErrorsChanged(item);
        }

        // the errors of a row changed: counted, drawn, and the figure and the containers told (on the thread that shows the
        // figure: an object read on a render thread tells it there)
        internal void CellErrorsChanged(ViewItem item)
        {
            Figure figure = Figure;
            if (figure != null && !figure.OnShowingThread) { figure.PostToShowingThread(() => CellErrorsChanged(item)); return; }
            bool had = errorRows.Contains(item), has = item.HasCellErrors;
            if (has) errorRows.Add(item); else errorRows.Remove(item);
            if (had == has && !has) return;
            CellErrorsChanged();
        }

        internal void CellErrorsChanged()
        {
            Figure figure = Figure;
            if (figure != null && !figure.OnShowingThread) { figure.PostToShowingThread(CellErrorsChanged); return; }
            OnErrorsChanged();
            Redraw();
        }

        // the rows whose errors count (a notice of a text refused does not)
        private bool HasCountedRows { get { foreach (ViewItem i in errorRows) if (i.HasCountedCellErrors) return true; return false; } }

        internal override bool HasShownErrors { get { return base.HasShownErrors || HasCountedRows; } }

        internal override bool HasAnyErrors { get { return base.HasAnyErrors || HasCountedRows; } }

        internal override bool HasNotices { get { return errorRows.Count > 0; } }

        /// <summary>
        /// Checks every row (those not drawn and those the filter hides too; the children of a node not opened yet are not read)
        /// in its bound columns: the data annotations of each property, or what its object tells (INotifyDataErrorInfo). The
        /// notices of texts refused go. The first cell with an error, in the order of the rows, becomes the current one.
        /// </summary>
        internal override void ValidateNow()
        {
            base.ValidateNow();
            foreach (ViewItem item in errorRows.ToList())
                if (item.EditNotices != null) foreach (int c in item.EditNotices.ToList()) SetEditError(item, c, null);
            var checkedColumns = new List<int>();
            for (int c = 0; c < Columns.Count; c++)
                if (Columns[c].Binding != null && !string.IsNullOrEmpty(Columns[c].Binding.Path)) checkedColumns.Add(c);
            if (checkedColumns.Count == 0) return;
            var stack = new Stack<List<ViewItem>>();
            stack.Push(Items);
            while (stack.Count > 0)
                foreach (ViewItem item in stack.Pop())
                {
                    if (item.DataSource != null) item.DataSource.CheckRow(item, checkedColumns);
                    if (!item.ChildrenPending && item.Items.Count > 0) stack.Push(item.Items);
                }
            GoToFirstCellError();
        }

        // the first row with an error, as the rows show, becomes the current one at its first column with an error
        private void GoToFirstCellError()
        {
            ViewItem first = null;
            int best = int.MaxValue;
            foreach (ViewItem item in errorRows)
            {
                if (!item.HasCountedCellErrors) continue;
                int row = FindRow(item);
                if (row < 0 && IsTree && first == null) { first = item; continue; }   // in a closed node: opened if nothing shows
                if (row >= 0 && row < best) { best = row; first = item; }
            }
            if (first == null) return;
            int column = -1;
            foreach (int c in Shown()) if (first.CellError(c) != null && !first.IsNotice(c)) { column = c; break; }
            if (column < 0) return;
            ScrollIntoView(first, Columns[column]);
            int at = FindRow(first);
            if (at < 0) return;   // hidden by the filter: the list has the keyboard, the row stays hidden
            focus = at;
            currentColumn = column;
            Redraw();
        }

        /// <summary>The messages of the error of the current cell (the row with the keyboard, its column last used), for a reader.</summary>
        internal List<string> FocusedCellErrors()
        {
            var shown = ValidationOrNull == null ? new List<string>() : ValidationOrNull.Shown;
            if (focus < 0 || focus >= RowCount) return shown;
            ViewItem item = RowOf(focus).Item;
            string message = CurrentCellError(item);
            if (message != null) shown.AddRange(message.Split('\n'));
            return shown;
        }

        private string CurrentCellError(ViewItem item)
        {
            if (!item.HasCellErrors) return null;
            if (currentColumn >= 0 && item.CellError(currentColumn) != null) return item.CellError(currentColumn);
            foreach (int c in Shown()) if (item.CellError(c) != null) return item.CellError(c);
            return item.CellError(0);
        }

        /// <summary>
        /// The tip of a cell with an error: the one under the pointer, else (with the keyboard) the current cell. Its rectangle
        /// (the cell, which the tip leaves uncovered), its messages and what tells it apart from another.
        /// </summary>
        internal bool CellErrorTip(bool keyboard, ScottPlot.Pixel mouse, out PixelRect cell, out List<string> messages, out object key)
        {
            cell = default(PixelRect);
            messages = null;
            key = null;
            if (errorRows.Count == 0) return false;
            ViewItem item = null;
            int column = -1;
            if (!keyboard)
            {
                int row = RowAt(mouse);
                if (row >= 0)
                {
                    item = RowOf(row).Item;
                    int at = ColumnAt(mouse.X);
                    column = at < 0 ? -1 : ColumnOf(at);
                    if (column < 0 || item.CellError(column) == null) item = null;
                }
            }
            if (item == null && IsFocused && focus >= 0 && focus < RowCount)
            {
                item = RowOf(focus).Item;
                column = -1;
                if (currentColumn >= 0 && item.CellError(currentColumn) != null) column = currentColumn;
                else foreach (int c in Shown()) if (item.CellError(c) != null) { column = c; break; }
            }
            if (item == null || column < 0 || item.CellError(column) == null) return false;
            cell = VisibleCell(item, column);
            if (cell.Width < 2) return false;
            messages = item.CellError(column).Split('\n').ToList();
            key = new KeyValuePair<ViewItem, int>(item, column);
            return true;
        }

        // the border and the icon of a cell with an error: the icon at the left of a text at the right, else at the right
        private void DrawCellError(SKCanvas canvas, SKRect cell, bool textAtRight)
        {
            Color red = ValidationPainter.ErrorColor(Figure);
            SKRect border = cell;
            border.Inflate(-1.5f, -1.5f);
            using (SKPaint line = ControlPainter.Stroke(red, 1.5f)) canvas.DrawRoundRect(border, 4, 4, line);
            var box = new PixelRect(cell.Left, cell.Right, cell.Bottom, cell.Top);
            ValidationPainter.DrawIcon(canvas, ValidationPainter.IconRect(box, textAtRight), red);
        }

        internal override string ErrorFontName { get { return Style.FontName; } }

        #endregion

        private static bool IsWhole(Type type)
        {
            if (type == null) return false;
            switch (Type.GetTypeCode(Nullable.GetUnderlyingType(type) ?? type))
            {
                case TypeCode.Byte: case TypeCode.SByte: case TypeCode.Int16: case TypeCode.UInt16:
                case TypeCode.Int32: case TypeCode.UInt32: case TypeCode.Int64: case TypeCode.UInt64: return true;
                default: return false;
            }
        }

        internal static void PutCell(ViewItem item, int column, string text)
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

        // Ctrl+C: the selected rows as text, a line each, the shown columns separated by tabs (a check box as True, False or "")
        private void CopySelection(UserInputProcessor input)
        {
            int[] order = Columns.Count == 0 ? new[] { 0 } : Shown();
            var selected = new HashSet<ViewItem>(SelectedItems);
            IEnumerable<ViewItem> inOrder = Enumerable.Range(0, RowCount).Select(r => RowOf(r).Item).Where(selected.Contains);
            string text = string.Join(Environment.NewLine, inOrder.Select(item => string.Join("\t", order.Select(c => (ValueOf(item, c) ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace("\r", "")))));
            input.Clipboard.SetText(text);
        }

        /// <summary>What the screen reader says of a row: each shown cell with its column's title, kind and value.</summary>
        internal string SpokenRow(ViewItem item)
        {
            if (Columns.Count == 0) return null;
            return string.Join(", ", Shown().Select(c => new { c, text = ValueOf(item, c) })
                .Where(x => Columns[x.c].IsCheckBox || !string.IsNullOrEmpty(x.text))
                .Select(x => (string.IsNullOrEmpty(Columns[x.c].Header) ? "" : Columns[x.c].Header + ": ") + Columns[x.c].Spoken(x.text)));
        }

        #endregion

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
            EnsureRows();
            if (toShow != null) { int row = IndexOf(toShow); toShow = null; if (row >= 0) ScrollToRow(row); }
            if (toShowColumn != null) ScrollToColumn(Math.Max(0, DisplayOf(Columns.IndexOf(toShowColumn))));
            ListStyle s = Style;
            SKRect box = Box(rect);
            using (var shape = new SKRoundRect(box, s.CornerRadius))
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor))
            {
                if (Columns.Count == 0 && HasHorizontalScroll) MeasureRows(box, text);
                ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, s.ShadowBlur, 2);
                using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(shape, fill);
                canvas.Save();
                canvas.ClipRoundRect(shape, SKClipOperation.Intersect, true);

                Viewport view = Measure(rect);
                SKRect content = view.Content;
                ColumnLayout columns = Arrange(view);
                if (HeaderHeight > 0) DrawHeader(canvas, box, content, columns);

                canvas.Save();
                canvas.ClipRect(new SKRect(box.Left, content.Top, box.Right, content.Bottom));
                int first = Math.Max(0, (int)Math.Floor(offset / s.RowHeight));
                int last = Math.Min(RowCount - 1, (int)Math.Ceiling((offset + content.Height) / s.RowHeight));
                for (int i = first; i <= last; i++) DrawRowBack(canvas, content, i, options);
                float middle = Middle(text);
                // the columns that scroll, only those in sight, then the frozen ones
                canvas.Save();
                if (view.MaxX > 0) canvas.ClipRect(new SKRect(columns.FrozenRight, content.Top, content.Right, content.Bottom));
                float end = view.MaxX > 0 ? content.Right : box.Right;
                for (int i = first; i <= last; i++) DrawCells(canvas, RowRect(content, i), columns, i, columns.First, columns.Count, end, text, middle);
                canvas.Restore();
                if (columns.Frozen > 0)
                {
                    canvas.Save();
                    canvas.ClipRect(new SKRect(content.Left, content.Top, columns.FrozenRight, content.Bottom));
                    for (int i = first; i <= last; i++) DrawCells(canvas, RowRect(content, i), columns, i, 0, columns.Frozen, end, text, middle);
                    canvas.Restore();
                }
                DrawDrop(canvas, content, columns);
                canvas.Restore();

                if (columns.Frozen > 0 && columns.Shift > 0)
                    using (var line = new SKPaint { Color = ControlPainter.Sk(s.HeaderSeparatorColor), StrokeWidth = 1 })
                    {
                        float x = (float)Math.Round(columns.FrozenRight) - 0.5f;
                        canvas.DrawLine(x, box.Top, x, content.Bottom, line);
                    }

                using (SKPaint bar = ControlPainter.Fill(s.ScrollbarColor))
                    foreach (SKRect thumb in new[] { Thumb(rect, view), ThumbX(rect, view) })
                        if (!thumb.IsEmpty) canvas.DrawRoundRect(thumb, 2.5f, 2.5f, bar);
                canvas.Restore();

                if (s.BorderColor.A > 0 && s.BorderWidth > 0)
                    using (SKPaint border = ControlPainter.Stroke(s.BorderColor, s.BorderWidth))
                        canvas.DrawRoundRect(shape, border);
            }
        }

        // with no columns, the widest row seen says how far they scroll: measuring every row would take too long
        private void MeasureRows(SKRect box, SKPaint text)
        {
            if (widestStale) widest = 0;
            widestStale = false;
            int first = Math.Max(0, (int)Math.Floor(offset / Style.RowHeight));
            int last = Math.Min(RowCount - 1, first + (int)Math.Ceiling(box.Height / Style.RowHeight));
            for (int i = first; i <= last; i++) widest = Math.Max(widest, RowWidth(i, text));
            Clamp();
        }

        private void DrawHeader(SKCanvas canvas, SKRect box, SKRect content, ColumnLayout columns)
        {
            ListStyle s = Style;
            var band = new SKRect(box.Left, box.Top, box.Right, content.Top);
            using (SKPaint fill = ControlPainter.Fill(s.HeaderFillColor)) canvas.DrawRect(band, fill);
            using (var line = new SKPaint { Color = ControlPainter.Sk(s.BorderColor), StrokeWidth = 1 })
                canvas.DrawLine(box.Left, (float)Math.Round(content.Top) - 0.5f, box.Right, (float)Math.Round(content.Top) - 0.5f, line);
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize - 1, true, s.HeaderTextColor))
            {
                canvas.Save();
                if (columns.Frozen > 0 || columns.Shift > 0) canvas.ClipRect(new SKRect(columns.FrozenRight, band.Top, columns.ViewRight, band.Bottom));
                DrawHeaders(canvas, band, content.Top, columns, columns.First, columns.Count, box.Right, text);
                canvas.Restore();
                if (columns.Frozen > 0) DrawHeaders(canvas, band, content.Top, columns, 0, columns.Frozen, box.Right, text);
            }
            // the small button of the menu of the columns
            SKRect menu = ColumnMenuButton();
            if (!menu.IsEmpty)
            {
                using (SKPaint fill = ControlPainter.Fill(s.HeaderFillColor)) canvas.DrawRect(new SKRect(menu.Left, menu.Top + 1, menu.Right - 1, menu.Bottom - 1), fill);
                using (SKPaint dot = ControlPainter.Fill(s.HeaderTextColor))
                    for (int k = -1; k <= 1; k++) canvas.DrawCircle(menu.MidX + k * 4, menu.MidY, 1.4f, dot);
            }
            // a header dragged: where it would go
            if (reordering && reorderTo >= 1)
            {
                float x = reorderTo < columns.Count ? columns.Left(reorderTo) : columns.Right(columns.Count - 1);
                using (SKPaint line = ControlPainter.Stroke(s.CheckColor, 2)) canvas.DrawLine(x, box.Top, x, box.Bottom, line);
            }
        }

        private void DrawHeaders(SKCanvas canvas, SKRect band, float bottom, ColumnLayout columns, int from, int to, float end, SKPaint text)
        {
            ListStyle s = Style;
            DataGridColumn[] shownColumns = ShownColumns();
            List<DataGridColumn> sortColumns = SortColumns.ToList();
            SKRect menuButton = ColumnMenuButton();
            float menuLeft = menuButton.IsEmpty ? float.MaxValue : menuButton.Left;
            float middle = Middle(text), y = (band.Top + s.Inset + bottom) / 2, inset = Math.Max(4, (bottom - band.Top) * 0.25f);
            using (var line = new SKPaint { Color = ControlPainter.Sk(s.HeaderSeparatorColor), StrokeWidth = 1, IsAntialias = false })
                for (int c = from; c < to && columns.Left(c) < end; c++)
                {
                    DataGridColumn column = shownColumns[c];
                    // the text and the arrow stop before the button of the menu, where it is over the header
                    float right = Math.Min(columns.Right(c), menuLeft) - s.PaddingX;
                    if (column.SortDirection.HasValue)
                    {
                        // the arrow of the sort, at the right of the header; with several columns sorting, its place among them
                        float ax = right - 4, ay = y;
                        right -= 10;
                        int place = sortColumns.Count > 1 ? sortColumns.IndexOf(column) + 1 : 0;
                        if (place > 0)
                            using (SKPaint small = ControlPainter.Text(s.FontName, Math.Max(7, s.FontSize - 4), true, s.HeaderTextColor))
                            {
                                string number = place.ToString(System.Globalization.CultureInfo.InvariantCulture);
                                float w = small.MeasureText(number);
                                canvas.DrawText(number, right - w + 1, ay + 4, small);
                                right -= w + 2;
                            }
                        bool up = column.SortDirection == System.ComponentModel.ListSortDirection.Ascending;
                        using (var arrow = new SKPath())
                        using (SKPaint fill = ControlPainter.Fill(s.HeaderTextColor))
                        {
                            arrow.MoveTo(ax - 4, up ? ay + 2 : ay - 2);
                            arrow.LineTo(ax + 4, up ? ay + 2 : ay - 2);
                            arrow.LineTo(ax, up ? ay - 3 : ay + 3);
                            arrow.Close();
                            canvas.DrawPath(arrow, fill);
                        }
                    }
                    DrawCell(canvas, column.Header, columns.Left(c) + s.PaddingX, right, y + middle, column.AlignRight, text);
                    // a short line between two headers, where a drag resizes them (the rows have none)
                    if (s.HeaderSeparatorColor.A == 0 || c + 1 == shownColumns.Length) continue;
                    float x = (float)Math.Round(columns.Right(c)) - 0.5f;
                    canvas.DrawLine(x, band.Top + inset, x, bottom - inset, line);
                }
        }

        // from the middle of a line of text down to its baseline
        private static float Middle(SKPaint text)
        {
            SKFontMetrics m = text.FontMetrics;
            return -(m.Ascent + m.Descent) / 2;
        }

        private static void DrawCell(SKCanvas canvas, string value, float left, float right, float baseline, bool alignRight, SKPaint text)
        {
            if (string.IsNullOrEmpty(value) || right <= left) return;
            float width = text.MeasureText(value);
            if (width > right - left)
            {
                // too long for the cell: cut, with an ellipsis
                const string dots = "…";
                int low = 0, high = value.Length - 1;
                while (low < high)
                {
                    int n = (low + high + 1) / 2;
                    if (text.MeasureText(value.Substring(0, n) + dots) > right - left) high = n - 1; else low = n;
                }
                value = low > 0 && text.MeasureText(value.Substring(0, low) + dots) <= right - left ? value.Substring(0, low).TrimEnd() + dots : "";
                if (value.Length == 0) return;
                if (alignRight) width = text.MeasureText(value);
            }
            canvas.DrawText(value, alignRight ? right - width : left, baseline, text);
        }

        // the middle of the expander of a node at a depth, on a pixel's center
        private float ExpanderX(SKRect cell, int depth)
        {
            return (float)Math.Floor(cell.Left + Style.PaddingX + depth * Style.Indent + 5) + 0.5f;
        }

        // the part in row i of the lines that join the nodes: its own branch, and the lines of its ancestors going on below
        private void DrawTreeLines(SKCanvas canvas, SKRect row, int i)
        {
            Row node = rows[i];
            // past the row's ends, where the row's clip cuts them: the lines of two rows meet without a gap
            float top = row.Top - 1, bottom = row.Bottom + 1, middle = (float)Math.Floor(row.MidY) + 0.5f;
            float x = ExpanderX(row, node.Depth);
            // the lines stop at the expander
            float gap = !node.Item.HasChildren ? 0 : Expander == TreeExpanderKind.PlusMinus ? 4.5f : 7;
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

        // the highlight of a row, and the line under it
        private void DrawRowBack(SKCanvas canvas, SKRect content, int i, SkiaRenderOptions options)
        {
            ListStyle s = Style;
            ViewItem item = RowOf(i).Item;
            SKRect row = RowRect(content, i);
            if (item.IsSelected && ShowsSelection)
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
        }

        // the cells of a row in the columns from one to another, up to an x
        private void DrawCells(SKCanvas canvas, SKRect row, ColumnLayout columns, int i, int from, int to, float end, SKPaint text, float middle)
        {
            ListStyle s = Style;
            ViewItem item = RowOf(i).Item;
            bool selected = item.IsSelected && ShowsSelection;
            if (from == 0 && to > 0) DrawFirstCell(canvas, FirstCell(columns, row), i, selected, text, middle);
            if (from == 0 && to > 0 && item.HasCellErrors && item.CellError(0) != null) DrawCellError(canvas, FirstCell(columns, row), Columns.Count > 0 && Columns[0].AlignRight);
            text.Color = ControlPainter.Sk(!item.IsEnabled ? s.DisabledTextColor : selected ? s.SelectedTextColor : s.SecondaryTextColor);
            int[] order = Shown();
            for (int c = Math.Max(1, from); c < to && c < order.Length && columns.Left(c) < end; c++)
            {
                DataGridColumn column = Columns[order[c]];
                bool wrong = item.HasCellErrors && item.CellError(order[c]) != null;
                float inLeft = wrong && column.AlignRight ? 20 : 0, inRight = wrong && !column.AlignRight ? 20 : 0;   // the text keeps clear of the icon
                if (column.IsCheckBox) DrawCheckCell(canvas, CheckBoxOf(columns.Left(c), columns.Right(c), row), DataGridCheckBoxColumn.StateOf(ValueOf(item, order[c])), item.IsEnabled && CanEditCell(order[c]));
                else DrawCell(canvas, ValueOf(item, order[c]), columns.Left(c) + s.PaddingX + inLeft, columns.Right(c) - s.PaddingX - inRight, row.MidY + middle, column.AlignRight, text);
                if (wrong) DrawCellError(canvas, new SKRect(columns.Left(c), row.Top, Math.Min(columns.Right(c), end), row.Bottom), column.AlignRight);
            }
        }

        // the box of a first column of check boxes: where its text would start (after the tree's parts)
        private static SKRect FirstCheckBox(float x, SKRect row)
        {
            return SKRect.Create((float)Math.Round(x), (float)Math.Round(row.MidY - 7), 14, 14);
        }

        // the box of a check box column's cell: in the middle of the cell
        private static SKRect CheckBoxOf(float left, float right, SKRect row)
        {
            const float size = 14;
            float x = (float)Math.Round((left + right) / 2 - size / 2), y = (float)Math.Round(row.MidY - size / 2);
            return SKRect.Create(x, y, size, size);
        }

        // a check box of a cell: checked, not checked, or neither (a dash)
        private void DrawCheckCell(SKCanvas canvas, SKRect box, bool? state, bool enabled)
        {
            ListStyle s = Style;
            Color color = enabled ? s.CheckColor : s.DisabledTextColor;
            if (state == true)
            {
                using (SKPaint fill = ControlPainter.Fill(color)) canvas.DrawRoundRect(box, 3, 3, fill);
                ControlPainter.DrawCheck(canvas, box, new Color(255, 255, 255), 1.8f);
                return;
            }
            SKRect inner = box;
            inner.Inflate(-0.75f, -0.75f);
            using (SKPaint border = ControlPainter.Stroke(enabled ? s.CheckBorderColor : s.DisabledTextColor, 1.5f)) canvas.DrawRoundRect(inner, 3, 3, border);
            if (state == null)
                using (SKPaint dash = ControlPainter.Stroke(color, 2)) canvas.DrawLine(box.Left + 4, box.MidY, box.Right - 4, box.MidY, dash);
        }

        private void DrawFirstCell(SKCanvas canvas, SKRect row, int i, bool selected, SKPaint text, float middle)
        {
            ListStyle s = Style;
            ViewItem item = RowOf(i).Item;
            SKRect expander, check;
            float x;
            Parts(row, i, out expander, out check, out x);
            // the first cell's parts stay in the first column, however narrow
            canvas.Save();
            canvas.ClipRect(row);
            if (IsTree && DrawsTreeLines && s.TreeLineColor.A > 0) DrawTreeLines(canvas, row, i);
            if (IsTree && item.HasChildren && Expander == TreeExpanderKind.PlusMinus)
                using (SKPaint line = ControlPainter.Stroke(s.ExpanderColor, 1))
                {
                    // on the pixels' centers, so the thin lines are sharp
                    float cx = ExpanderX(row, rows[i].Depth), cy = (float)Math.Floor(row.MidY) + 0.5f;
                    canvas.DrawRect(new SKRect(cx - 4, cy - 4, cx + 4, cy + 4), line);
                    line.StrokeCap = SKStrokeCap.Butt;
                    canvas.DrawLine(cx - 2.5f, cy, cx + 2.5f, cy, line);
                    if (!item.IsExpanded) canvas.DrawLine(cx, cy - 2.5f, cx, cy + 2.5f, line);
                }
            else if (IsTree && item.HasChildren)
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
            if (Columns.Count > 0 && Columns[0].IsCheckBox) DrawCheckCell(canvas, FirstCheckBox(x, row), DataGridCheckBoxColumn.StateOf(item.Text), item.IsEnabled && CanEditCell(0));   // a first column of check boxes
            else DrawCell(canvas, item.Text, x, row.Right - s.PaddingX, row.MidY + middle, Columns.Count > 0 && Columns[0].AlignRight, text);
            canvas.Restore();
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
            OnItemAppended();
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
        /// (<see cref="ItemsControl.ScrollIntoView(ViewItem)"/>).
        /// </summary>
        public event EventHandler<ViewItemEventArgs> ItemExpanded;

        /// <inheritdoc/>
        protected override bool IsTree { get { return true; } }

        /// <summary>
        /// Where the children of each object of <see cref="ItemsControl.ItemsSource"/> are: the name (or dotted path) of a
        /// property that holds a collection, such as "Children". They are read when their node opens; an object that is
        /// above itself shows no children there, so a cycle in the data does not go on for ever. The columns are the same at
        /// every level, a cell empty where a class has no such property.
        /// </summary>
        public string ChildrenPath
        {
            get { return childrenPath; }
            set
            {
                if (childrenPath == value) return;
                childrenPath = value;
                System.Collections.IEnumerable source = ItemsSource;
                if (source != null) { ItemsSource = null; ItemsSource = source; }   // the nodes made again
                RaisePropertyChanged(nameof(ChildrenPath));
            }
        }
        private string childrenPath;

        internal override string ChildrenPathOrNull { get { return childrenPath; } }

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
            OnItemAppended();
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
            // the branches of an ItemsSource read on the way down (a branch whose object is above it has no children)
            bool more = expand;
            while (more)
            {
                more = false;
                foreach (ViewItem item in AllItems.Where(i => i.ChildrenPending && i.DataSource != null).ToList()) { item.DataSource.LoadChildren(item); more = true; }
            }
            foreach (ViewItem item in AllItems) if (item.HasChildren) item.IsExpanded = expand;
            Redraw();
        }

        /// <inheritdoc/>
        protected override void OnExpandedChanged(ViewItem item)
        {
            EventHandler<ViewItemEventArgs> handler = ItemExpanded;
            if (handler != null) handler(this, new ViewItemEventArgs(item));
        }
    }
}
