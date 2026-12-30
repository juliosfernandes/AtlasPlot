using System;
using System.Collections.Generic;
using System.Linq;
using Color = ScottPlot.Color;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A row of a <see cref="ListBox"/>, or a node of a <see cref="TreeView"/> (with <see cref="Items"/>): its text,
    /// an optional check box and color swatch, and the values of the other columns.
    /// </summary>
    public class ViewItem
    {
        /// <summary>An item showing <paramref name="text"/> (and <paramref name="values"/> in the other columns).</summary>
        public ViewItem(string text, params string[] values)
        {
            Text = text;
            Values = values ?? new string[0];
        }

        /// <summary>The text of the first column.</summary>
        public string Text
        {
            get { if (CellsStale && DataSource != null) DataSource.Fill(this); return text; }
            set { text = value; }
        }
        private string text;

        /// <summary>The texts of the other columns, in order.</summary>
        public string[] Values
        {
            get { if (CellsStale && DataSource != null) DataSource.Fill(this); return values; }
            set { values = value; }
        }
        private string[] values;

        // made of an object of an ItemsSource: the object, the source, the node above it, whether its texts are to be read
        // (when it is drawn) and whether its children are (when it opens)
        internal object DataItem;
        internal ItemsSourceView DataSource;
        internal ViewItem ParentItem;
        internal bool CellsStale;
        internal bool ChildrenPending;

        // the errors of its cells, by column: those of an edit the user made (a text refused, a rule of the property broken),
        // and those its object tells itself (INotifyDataErrorInfo), read with its texts
        internal Dictionary<int, string> EditErrors;
        internal Dictionary<int, string> SourceErrors;

        /// <summary>The message of the error of a cell (both kinds), or null.</summary>
        internal string CellError(int column)
        {
            string a = null, b = null;
            if (EditErrors != null) EditErrors.TryGetValue(column, out a);
            if (SourceErrors != null) SourceErrors.TryGetValue(column, out b);
            return a == null ? b : b == null || b == a ? a : a + "\n" + b;
        }

        internal bool HasCellErrors { get { return (EditErrors != null && EditErrors.Count > 0) || (SourceErrors != null && SourceErrors.Count > 0); } }

        // the columns whose edit error only tells of a text refused: the cell went back to its object's value, so nothing
        // is wrong there; shown until the next edit of the cell or Validate, never counted
        internal HashSet<int> EditNotices;

        internal bool IsNotice(int column) { return EditNotices != null && EditNotices.Contains(column); }

        /// <summary>True when one of its cells has an error that counts: a rule broken, or one its object tells.</summary>
        internal bool HasCountedCellErrors
        {
            get
            {
                if (SourceErrors != null && SourceErrors.Count > 0) return true;
                if (EditErrors == null) return false;
                foreach (int c in EditErrors.Keys) if (!IsNotice(c)) return true;
                return false;
            }
        }

        /// <summary>True when it has children, or may have (an object whose children are read when it opens).</summary>
        internal bool HasChildren { get { return Items.Count > 0 || ChildrenPending; } }

        internal void SetCells(string first, string[] others)
        {
            text = first;
            values = others ?? new string[0];
        }

        /// <summary>Something changed in a tree made of a source (children read, rows moved): the rows are made again.</summary>
        internal static void Changed() { System.Threading.Interlocked.Increment(ref structure); }

        /// <summary>Null: no check box. True or false: a check box, which a click flips.</summary>
        public bool? IsChecked { get; set; }

        /// <summary>A small square of this color before the text (null: none), such as a series' color in a legend.</summary>
        public Color? Swatch { get; set; }

        /// <summary>
        /// A picture before the text (null: none): an SVG, an image or a drawing (see <see cref="Icons.IconSource"/>),
        /// such as a file's type. It takes the row's text color where its SVG says <c>currentColor</c>.
        /// </summary>
        public Icons.IconSource Icon { get; set; }

        /// <summary>The picture while the item is expanded in a tree (null: <see cref="Icon"/>), such as an open folder.</summary>
        public Icons.IconSource ExpandedIcon { get; set; }

        /// <summary>Anything of yours: the plottable, the file... the item stands for.</summary>
        public object Tag { get; set; }

        /// <summary>False to show it grayed out; it cannot be selected or checked.</summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>The child nodes (in a <see cref="TreeView"/>).</summary>
        public List<ViewItem> Items { get; private set; } = new List<ViewItem>();

        /// <summary>True when its children are shown (in a <see cref="TreeView"/>).</summary>
        public bool IsExpanded
        {
            get { return isExpanded; }
            set
            {
                if (isExpanded == value) return;
                isExpanded = value;
                System.Threading.Interlocked.Increment(ref structure);
            }
        }
        private bool isExpanded;

        // counts the nodes opened, closed and added in any tree: one that sees the same number has the same rows
        internal static int Structure { get { return System.Threading.Volatile.Read(ref structure); } }
        private static int structure;

        /// <summary>True when it is selected.</summary>
        public bool IsSelected { get; internal set; }

        /// <summary>Adds a child and returns it.</summary>
        public ViewItem Add(ViewItem child)
        {
            Items.Add(child ?? throw new ArgumentNullException(nameof(child)));
            System.Threading.Interlocked.Increment(ref structure);
            return child;
        }

        /// <summary>Adds a child showing <paramref name="text"/> and returns it.</summary>
        public ViewItem Add(string text, params string[] values) { return Add(new ViewItem(text, values)); }

        /// <summary>
        /// A copy of the item and of its children, not selected (what a drop with Ctrl inserts). <see cref="Tag"/> and
        /// the icons are shared, not copied.
        /// </summary>
        public virtual ViewItem Clone()
        {
            if (CellsStale && DataSource != null) DataSource.Fill(this);
            var copy = (ViewItem)MemberwiseClone();
            copy.Values = Values == null ? null : (string[])Values.Clone();
            copy.DataItem = null;   // a copy is the application's: no longer a row of a source
            copy.DataSource = null;
            copy.ParentItem = null;
            copy.CellsStale = copy.ChildrenPending = false;
            copy.Items = Items.Select(child => child.Clone()).ToList();
            copy.IsSelected = false;
            return copy;
        }

        /// <inheritdoc/>
        public override string ToString() { return Text; }
    }

    /// <summary>An item of a <see cref="ListBox"/>.</summary>
    public class ListBoxItem : ViewItem
    {
        /// <summary>An item showing <paramref name="content"/> (and <paramref name="values"/> in the other columns).</summary>
        public ListBoxItem(string content = null, params string[] values) : base(content, values) { }

        /// <summary>The text (<see cref="ViewItem.Text"/>).</summary>
        public string Content { get { return Text; } set { Text = value; } }
    }

    /// <summary>A node of a <see cref="TreeView"/>.</summary>
    public class TreeViewItem : ViewItem
    {
        /// <summary>A node showing <paramref name="header"/> (and <paramref name="values"/> in the other columns).</summary>
        public TreeViewItem(string header = null, params string[] values) : base(header, values) { }

        /// <summary>The text (<see cref="ViewItem.Text"/>).</summary>
        public string Header { get { return Text; } set { Text = value; } }
    }

    /// <summary>Which headers a list, a tree or a grid shows (<see cref="ItemsControl.HeadersVisibility"/>).</summary>
    [System.Flags]
    public enum DataGridHeadersVisibility
    {
        /// <summary>No header.</summary>
        None = 0,
        /// <summary>The headers of the columns.</summary>
        Column = 1,
        /// <summary>The headers of the rows (there are none: as None).</summary>
        Row = 2,
        /// <summary>Both (the headers of the columns).</summary>
        All = 3,
    }

    /// <summary>A header clicked to sort the rows (<see cref="ItemsControl.Sorting"/>).</summary>
    public sealed class ColumnSortingEventArgs : EventArgs
    {
        /// <summary>The rows about to be sorted by <paramref name="column"/>, <paramref name="direction"/> (null: by none).</summary>
        public ColumnSortingEventArgs(DataGridColumn column, System.ComponentModel.ListSortDirection? direction)
        {
            Column = column;
            Direction = direction;
        }

        /// <summary>The column clicked.</summary>
        public DataGridColumn Column { get; private set; }

        /// <summary>The order asked: ascending, descending, or null (the rows as in <see cref="ItemsControl.Items"/>).</summary>
        public System.ComponentModel.ListSortDirection? Direction { get; private set; }

        /// <summary>True: the application sorted <see cref="ItemsControl.Items"/> itself; the control only shows the arrow.</summary>
        public bool Handled { get; set; }

        /// <summary>True for a Shift+click: the column sorts after those that sort already (see <see cref="ItemsControl.SortColumns"/>).</summary>
        public bool KeepsOthers { get; set; }
    }

    /// <summary>A column of a <see cref="ListBox"/> or a <see cref="TreeView"/>.</summary>
    public partial class DataGridColumn
    {
        /// <summary>A column titled <paramref name="header"/>, <paramref name="width"/> pixels wide (0: what is left).</summary>
        public DataGridColumn(string header, float width = 0, bool alignRight = false)
        {
            Header = header;
            Width = width;
            AlignRight = alignRight;
        }

        /// <summary>The title in the header.</summary>
        public string Header { get; set; }

        /// <summary>
        /// Where the column shows among the others (-1, the default: in the order of <see cref="ItemsControl.Columns"/>).
        /// The first column, which holds the tree, the icon and the check box, always shows first. The user changes it by
        /// dragging a header (<see cref="ItemsControl.CanUserReorderColumns"/>, <see cref="CanUserReorder"/>).
        /// </summary>
        public int DisplayIndex { get; set; } = -1;

        /// <summary>
        /// True (default): the column shows. The menu of the columns (<see cref="ItemsControl.ShowsColumnMenu"/>) hides and
        /// shows them; the first column always shows.
        /// </summary>
        public bool IsVisible { get; set; } = true;

        /// <summary>True (default): the user can drag the header to another place (when <see cref="ItemsControl.CanUserReorderColumns"/> lets them).</summary>
        public bool CanUserReorder { get; set; } = true;

        /// <summary>True (default): a click on the header sorts the rows by the column (when <see cref="ItemsControl.CanUserSortColumns"/> lets them).</summary>
        public bool CanUserSort { get; set; } = true;

        /// <summary>
        /// How the rows are sorted by this column (null: not by this one). A click on a header makes its column the only
        /// one sorting; a Shift+click adds it after the others (<see cref="ItemsControl.SortColumns"/>). The rows are sorted as shown; <see cref="ItemsControl.Items"/> keeps
        /// its order.
        /// </summary>
        public System.ComponentModel.ListSortDirection? SortDirection { get; set; }

        /// <summary>
        /// True (default): the user can drag the line at the column's right end in the header to change its width
        /// (when <see cref="ItemsControl.CanUserResizeColumns"/> lets them).
        /// </summary>
        public bool CanUserResize { get; set; } = true;

        /// <summary>
        /// The narrowest the column gets, in pixels: by the user's dragging, and when the view is too narrow for every
        /// column (a fixed one gives up room down to it, a filling one keeps it).
        /// </summary>
        public float MinWidth { get; set; } = 30;

        /// <summary>Width in pixels (0: the room the fixed columns leave, shared by the other such columns).</summary>
        public float Width { get; set; }

        /// <summary>True to align the texts to the right (numbers).</summary>
        public bool AlignRight { get; set; }

        /// <summary>True when a <see cref="DataGrid"/> does not edit this column.</summary>
        public bool IsReadOnly { get; set; }

        /// <summary>
        /// What the column shows of each object of <see cref="ItemsControl.ItemsSource"/>, as Avalonia's DataGridBoundColumn:
        /// <c>new DataGridColumn("Steps") { Binding = new Binding("Steps") }</c>, with its <c>StringFormat</c> and <c>Converter</c>.
        /// A cell is empty where the object has no such property; an edited cell of a <see cref="DataGrid"/> is written to the
        /// object (unless the binding goes one way or converts).
        /// </summary>
        public Binding Binding { get; set; }
    }

    /// <summary>When a scroll bar shows.</summary>
    public enum ScrollBarVisibility
    {
        /// <summary>Never: there is no scrolling that way, and what does not fit is cut.</summary>
        Disabled,
        /// <summary>While something does not fit.</summary>
        Auto,
        /// <summary>Never, but the wheel, a drag and the keys still scroll.</summary>
        Hidden,
    }

    /// <summary>What opens and closes the nodes of a <see cref="TreeView"/>.</summary>
    public enum TreeExpanderKind
    {
        /// <summary>An arrow: to the right when closed, down when open.</summary>
        Chevron,
        /// <summary>A small box: + when closed, − when open.</summary>
        PlusMinus,
    }

    /// <summary>Which items can be selected.</summary>
    public enum SelectionMode
    {
        /// <summary>None: clicks only check, expand and activate.</summary>
        None,
        /// <summary>One item at a time.</summary>
        Single,
        /// <summary>Several, with Ctrl (add or remove one), Shift (a range) and Ctrl + A (all).</summary>
        Multiple,
        /// <summary>Several, each click adding or removing one, with no key held: for a finger. Shift and Ctrl + A work too.</summary>
        Toggle,
        /// <summary>
        /// Several, as <see cref="Multiple"/>, but all on the same level of a tree (whatever their parents): Ctrl + click on
        /// a node of another level starts again from it, Shift takes the nodes of the range on the level where it began,
        /// and Ctrl + A those on the level of the current selection. In a list it is <see cref="Multiple"/>.
        /// </summary>
        MultipleSameLevel,
    }

    /// <summary>What a change of the selection of an <see cref="ItemsControl"/> added and removed.</summary>
    public class SelectionChangedEventArgs : EventArgs
    {
        /// <summary>A change that selected <paramref name="addedItems"/> and unselected <paramref name="removedItems"/>.</summary>
        public SelectionChangedEventArgs(IReadOnlyList<ViewItem> removedItems, IReadOnlyList<ViewItem> addedItems)
        {
            RemovedItems = removedItems;
            AddedItems = addedItems;
        }

        /// <summary>The items no longer selected.</summary>
        public IReadOnlyList<ViewItem> RemovedItems { get; private set; }

        /// <summary>The items selected now that were not.</summary>
        public IReadOnlyList<ViewItem> AddedItems { get; private set; }
    }

    /// <summary>An item of a list or a tree, in an event.</summary>
    public class ViewItemEventArgs : EventArgs
    {
        /// <summary>For <paramref name="item"/> (null: none, such as the mouse leaving the rows).</summary>
        public ViewItemEventArgs(ViewItem item) { Item = item; }

        /// <summary>The item.</summary>
        public ViewItem Item { get; private set; }
    }

    /// <summary>
    /// The look of a <see cref="ListBox"/> or <see cref="TreeView"/>. Presets: <see cref="Light"/>, <see cref="Dark"/>,
    /// <see cref="Frosted"/> and <see cref="FrostedDark"/> (frosted glass over the plot).
    /// </summary>
    public class ListStyle
    {
        /// <summary>Background.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Border (transparent: none).</summary>
        public Color BorderColor { get; set; } = new Color(224, 224, 224);
        /// <summary>Border width.</summary>
        public float BorderWidth { get; set; } = 1;
        /// <summary>Corner radius of the box.</summary>
        public float CornerRadius { get; set; } = 4;
        /// <summary>Corner radius of the highlight of a row.</summary>
        public float RowCornerRadius { get; set; } = 4;
        /// <summary>Height of a row.</summary>
        public float RowHeight { get; set; } = 28;
        /// <summary>Space between the box's edge and the rows.</summary>
        public float Inset { get; set; } = 4;
        /// <summary>Space before a row's content and between its parts.</summary>
        public float PaddingX { get; set; } = 8;
        /// <summary>Height of an item's icon, in pixels.</summary>
        public float IconSize { get; set; } = 16;
        /// <summary>Indent of each level of a tree.</summary>
        public float Indent { get; set; } = 16;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 13;
        /// <summary>Text of the first column.</summary>
        public Color TextColor { get; set; } = new Color(36, 36, 36);
        /// <summary>Text of the other columns.</summary>
        public Color SecondaryTextColor { get; set; } = new Color(97, 97, 97);
        /// <summary>Text of a disabled item.</summary>
        public Color DisabledTextColor { get; set; } = new Color(189, 189, 189);
        /// <summary>Highlight of the row under the mouse.</summary>
        public Color HoverFillColor { get; set; } = new Color(245, 245, 245);
        /// <summary>Highlight of a selected row.</summary>
        public Color SelectedFillColor { get; set; } = new Color(207, 228, 250);
        /// <summary>Text of a selected row.</summary>
        public Color SelectedTextColor { get; set; } = new Color(36, 36, 36);
        /// <summary>Check boxes when checked.</summary>
        public Color CheckColor { get; set; } = new Color(15, 108, 189);
        /// <summary>Border of an empty check box.</summary>
        public Color CheckBorderColor { get; set; } = new Color(97, 97, 97);
        /// <summary>The tree's expand arrows, or its + and − boxes (<see cref="TreeView.ExpanderKind"/>).</summary>
        public Color ExpanderColor { get; set; } = new Color(97, 97, 97);
        /// <summary>The lines that join the nodes of a tree (<see cref="TreeView.ShowLines"/>).</summary>
        public Color TreeLineColor { get; set; } = new Color(189, 189, 189);
        /// <summary>Background of the column headers.</summary>
        public Color HeaderFillColor { get; set; } = new Color(250, 250, 250);
        /// <summary>Text of the column headers.</summary>
        public Color HeaderTextColor { get; set; } = new Color(66, 66, 66);
        /// <summary>The short lines between two column headers (transparent: none).</summary>
        public Color HeaderSeparatorColor { get; set; } = new Color(209, 209, 209);
        /// <summary>Lines between rows (transparent: none).</summary>
        public Color GridLineColor { get; set; } = ScottPlot.Colors.Transparent;
        /// <summary>The scroll bar's thumb.</summary>
        public Color ScrollbarColor { get; set; } = new Color(0, 0, 0, 70);
        /// <summary>Shadow under the box (transparent: none).</summary>
        public Color ShadowColor { get; set; } = new Color(0, 0, 0, 0);
        /// <summary>Blur of the shadow.</summary>
        public float ShadowBlur { get; set; } = 10;
        /// <summary>Frosted glass: blur of what lies below (0: none), with a translucent <see cref="FillColor"/>.</summary>
        public float BackdropBlur { get; set; }

        /// <summary>A copy to change without touching this one.</summary>
        public ListStyle Clone() { return (ListStyle)MemberwiseClone(); }

        /// <summary>White, with a light blue selection.</summary>
        public static ListStyle Light() { return new ListStyle(); }

        /// <summary>Dark gray, with light text.</summary>
        public static ListStyle Dark()
        {
            return new ListStyle
            {
                FillColor = new Color(41, 41, 41), BorderColor = new Color(61, 61, 61), TextColor = new Color(245, 245, 245),
                SecondaryTextColor = new Color(173, 173, 173), DisabledTextColor = new Color(92, 92, 92),
                HoverFillColor = new Color(61, 61, 61), SelectedFillColor = new Color(14, 71, 117), SelectedTextColor = new Color(255, 255, 255),
                CheckColor = new Color(71, 158, 245), CheckBorderColor = new Color(92, 92, 92), ExpanderColor = new Color(173, 173, 173),
                TreeLineColor = new Color(92, 92, 92),
                HeaderFillColor = new Color(31, 31, 31), HeaderTextColor = new Color(214, 214, 214), ScrollbarColor = new Color(255, 255, 255, 80),
                HeaderSeparatorColor = new Color(102, 102, 102), ShadowColor = new Color(0, 0, 0, 80),
            };
        }

        /// <summary>Frosted glass: translucent white over the blurred plot.</summary>
        public static ListStyle Frosted()
        {
            return new ListStyle
            {
                FillColor = new Color(255, 255, 255, 140), BorderColor = new Color(255, 255, 255, 200), BackdropBlur = 14,
                HoverFillColor = new Color(0, 0, 0, 20), SelectedFillColor = new Color(15, 108, 189, 50), HeaderFillColor = new Color(255, 255, 255, 90),
                HeaderSeparatorColor = new Color(0, 0, 0, 40), TreeLineColor = new Color(0, 0, 0, 90),
            };
        }

        /// <summary>Dark frosted glass: translucent dark gray over the blurred plot.</summary>
        public static ListStyle FrostedDark()
        {
            ListStyle s = Dark();
            s.FillColor = new Color(31, 31, 31, 150);
            s.BorderColor = new Color(255, 255, 255, 40);
            s.HoverFillColor = new Color(255, 255, 255, 30);
            s.SelectedFillColor = new Color(71, 158, 245, 70);
            s.HeaderFillColor = new Color(0, 0, 0, 60);
            s.HeaderSeparatorColor = new Color(255, 255, 255, 50);
            s.TreeLineColor = new Color(255, 255, 255, 100);
            s.BackdropBlur = 14;
            return s;
        }
    }
}
