using System;
using System.Collections.Generic;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using SkiaSharp;
using Color = ScottPlot.Color;

namespace AtlasPlot.Controls
{
    /// <summary>How much room a ribbon item takes.</summary>
    public enum RibbonItemSize
    {
        /// <summary>A tall button: a large icon over its text.</summary>
        Large,
        /// <summary>A row: a small icon beside its text (three rows fit in a group).</summary>
        Medium,
        /// <summary>A row with the small icon only (its text in the tooltip).</summary>
        Small,
    }

    /// <summary>What a <see cref="RibbonButton"/> does when clicked.</summary>
    public enum RibbonButtonKind
    {
        /// <summary>Runs its command or raises <see cref="RibbonButton.Click"/>.</summary>
        Button,
        /// <summary>Flips <see cref="RibbonButton.IsChecked"/>, then runs.</summary>
        Toggle,
        /// <summary>Opens a menu of <see cref="RibbonButton.Items"/>.</summary>
        DropDown,
        /// <summary>Runs on its main part; its arrow opens a menu of <see cref="RibbonButton.Items"/>.</summary>
        Split,
    }

    /// <summary>Something in a <see cref="RibbonGroup"/>: a button, a gallery, a control or a separator.</summary>
    public abstract class RibbonItem
    {
        private string text;
        private IconSource icon;
        private bool isEnabled = true;

        /// <summary>The text shown (with a <see cref="Command"/> and no text, the command's).</summary>
        public string Text { get { return text ?? (Command != null ? Command.Text : null) ?? ""; } set { text = value; } }

        /// <summary>The picture shown (with a <see cref="Command"/> and no icon, the command's), or null.</summary>
        public IconSource Icon { get { return icon ?? (Command != null ? Command.Icon : null); } set { icon = value; } }

        /// <summary>A longer description for the tooltip (with a <see cref="Command"/>, its description by default).</summary>
        public string ToolTip { get; set; }

        /// <summary>The letters that choose it after Alt (null: chosen from its text).</summary>
        public string KeyTip { get; set; }

        /// <summary>The command it shows and runs, or null.</summary>
        public FigureCommand Command { get; set; }

        /// <summary>False to gray it out (also while its command cannot run).</summary>
        public bool IsEnabled
        {
            get { return isEnabled && (Command == null || Command.CanExecute); }
            set
            {
                if (isEnabled == value) return;
                isEnabled = value;
                if (Owner != null) Owner.RedrawItems();
            }
        }

        /// <summary>The ribbon that last drew it, to draw it again.</summary>
        internal Ribbon Owner { get; set; }

        /// <summary>False to leave it out of its group.</summary>
        public bool IsVisible { get; set; } = true;

        /// <summary>Anything to keep with it.</summary>
        public object Tag { get; set; }

        internal string ToolTipText
        {
            get
            {
                string title = Text;
                string shortcut = Command != null ? Command.Shortcut : null;
                if (!string.IsNullOrEmpty(shortcut)) title += " (" + shortcut + ")";
                string more = ToolTip ?? (Command != null ? Command.Description : null);
                return string.IsNullOrEmpty(more) ? title : title + "\n" + more;
            }
        }
    }

    /// <summary>A button of a ribbon: large, medium or small; plain, toggle, drop-down or split.</summary>
    public class RibbonButton : RibbonItem
    {
        private bool isChecked;

        /// <summary>A button with no text yet, for a page.</summary>
        public RibbonButton() : this("") { }

        /// <summary>A button showing <paramref name="text"/> and <paramref name="icon"/>.</summary>
        public RibbonButton(string text, IconSource icon = null, RibbonItemSize size = RibbonItemSize.Large)
        {
            Text = text;
            Icon = icon;
            Size = size;
        }

        /// <summary>A button for <paramref name="command"/> (a toggle if the command has a checked state).</summary>
        public RibbonButton(FigureCommand command, RibbonItemSize size = RibbonItemSize.Large)
        {
            Command = command;
            Size = size;
            if (command != null && command.IsChecked.HasValue) Kind = RibbonButtonKind.Toggle;
        }

        /// <summary>The size it takes when there is room; a narrow ribbon makes it smaller.</summary>
        public RibbonItemSize Size { get; set; }

        /// <summary>What a click does.</summary>
        public RibbonButtonKind Kind { get; set; }

        /// <summary>Whether a toggle is on (with a <see cref="RibbonItem.Command"/> that has a checked state, the command's).</summary>
        public bool IsChecked
        {
            get { return Command != null && Command.IsChecked.HasValue ? Command.IsChecked.Value : isChecked; }
            set { if (Command != null && Command.IsChecked.HasValue) Command.IsChecked = value; else isChecked = value; }
        }

        /// <summary>The menu of a drop-down or split button.</summary>
        public List<MenuItem> Items { get; } = new List<MenuItem>();

        /// <summary>Raised when clicked (after a toggle flips and the command runs).</summary>
        public event EventHandler Click;

        internal bool HasMenu { get { return Kind == RibbonButtonKind.DropDown || Kind == RibbonButtonKind.Split; } }

        internal bool IsToggle { get { return Kind == RibbonButtonKind.Toggle || (Command != null && Command.IsChecked.HasValue); } }

        /// <summary>Clicks the button from code: flips a toggle, runs the command, raises <see cref="Click"/>.</summary>
        public void PerformClick()
        {
            if (!IsEnabled) return;
            if (Command != null) Command.Run(false);
            else if (Kind == RibbonButtonKind.Toggle) isChecked = !isChecked;
            EventHandler handler = Click;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }

    /// <summary>An item of a <see cref="RibbonGallery"/>: a picture with a caption.</summary>
    public class RibbonGalleryItem
    {
        /// <summary>An item captioned <paramref name="text"/> showing <paramref name="icon"/>.</summary>
        public RibbonGalleryItem(string text, IconSource icon = null)
        {
            Text = text;
            Icon = icon;
        }

        /// <summary>The caption.</summary>
        public string Text { get; set; }

        /// <summary>The picture, or null.</summary>
        public IconSource Icon { get; set; }

        /// <summary>A picture drawn by code into the given square (a colormap, a line style), used without an icon.</summary>
        public Action<SKCanvas, SKRect> Draw { get; set; }

        /// <summary>False to gray it out: a click or a right click on it does nothing (as in a gallery that is disabled).</summary>
        public bool IsEnabled
        {
            get { return isEnabled; }
            set
            {
                if (isEnabled == value) return;
                isEnabled = value;
                if (Owner != null) Owner.RedrawItems();
            }
        }
        private bool isEnabled = true;

        /// <summary>The ribbon that last drew it, to draw it again.</summary>
        internal Ribbon Owner { get; set; }

        /// <summary>
        /// What a click runs, or null. An item with it (or with a <see cref="Click"/> handler) is a button: a click runs it
        /// and leaves the selection of the gallery as it was.
        /// </summary>
        public Action OnClick { get; set; }

        /// <summary>Raised when the item is clicked, before <see cref="OnClick"/> runs.</summary>
        public event EventHandler Click;

        /// <summary>The heading it goes under in the open gallery (null: none). Items with the same one are together.</summary>
        public string Category { get; set; }

        /// <summary>
        /// What a right click (or a finger held) on the item offers: add to it. For a menu made when it opens, or the same for
        /// every item, see <see cref="RibbonGallery.ItemMenuOpening"/>.
        /// </summary>
        public List<MenuItem> ContextMenu { get; } = new List<MenuItem>();

        /// <summary>True when the item is a button rather than a choice.</summary>
        internal bool IsButton { get { return OnClick != null || Click != null; } }

        /// <summary>Clicks the item from code: raises <see cref="Click"/> and runs <see cref="OnClick"/>.</summary>
        public void PerformClick()
        {
            if (!IsEnabled) return;
            EventHandler handler = Click;
            if (handler != null) handler(this, EventArgs.Empty);
            if (OnClick != null) OnClick();
        }

        /// <summary>A longer description for the tooltip, shown under the caption (null: the caption alone).</summary>
        public string ToolTip { get; set; }

        /// <summary>Anything to keep with it.</summary>
        public object Tag { get; set; }

        internal string ToolTipText
        {
            get { return string.IsNullOrEmpty(ToolTip) ? Text : string.IsNullOrEmpty(Text) ? ToolTip : Text + "\n" + ToolTip; }
        }
    }

    /// <summary>How the items of a <see cref="RibbonGallery"/> look.</summary>
    public enum GalleryLayout
    {
        /// <summary>A picture over its caption, each a tile as high as the ribbon.</summary>
        Tiles,
        /// <summary>A small icon and a name in a line, in columns, as the scripts and templates of Office.</summary>
        List,
    }

    /// <summary>Where a <see cref="RibbonGallery"/> opens all its items.</summary>
    public enum GalleryPlacement
    {
        /// <summary>Over the gallery, from its corner, as Office does: the first items stay where they were.</summary>
        Over,
        /// <summary>Below the gallery (above it in a ribbon along the bottom), which stays in sight; the mouse is on no item.</summary>
        BesideGallery,
        /// <summary>Beside the whole ribbon: below it, above one along the bottom, next to the panel of one on a side.</summary>
        BesideRibbon,
    }

    /// <summary>The context menu of an item of a gallery, about to open.</summary>
    public class GalleryMenuEventArgs : EventArgs
    {
        internal GalleryMenuEventArgs(RibbonGalleryItem item)
        {
            Item = item;
            Items = new List<MenuItem>(item.ContextMenu);
        }

        /// <summary>The item clicked.</summary>
        public RibbonGalleryItem Item { get; private set; }

        /// <summary>What the menu will offer: the item's own <see cref="RibbonGalleryItem.ContextMenu"/>, and what is added here.</summary>
        public List<MenuItem> Items { get; private set; }
    }

    /// <summary>
    /// A row of pictures to choose from (styles, colormaps, shapes), as Office's in-ribbon galleries: a row of items
    /// shows in the ribbon (the row that holds the selected one), and the arrow at its right opens all of them in a grid.
    /// </summary>
    public class RibbonGallery : RibbonItem
    {
        private int selectedIndex = -1;

        /// <summary>A gallery with no text yet, for a page: its items go inside it.</summary>
        public RibbonGallery() : this("") { }

        /// <summary>A gallery named <paramref name="text"/> (shown when the ribbon is too narrow for its row).</summary>
        public RibbonGallery(string text, IconSource icon = null)
        {
            Text = text;
            Icon = icon;
        }

        /// <summary>The items.</summary>
        public List<RibbonGalleryItem> Items { get; } = new List<RibbonGalleryItem>();

        /// <summary>The selected item's index, or -1.</summary>
        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                if (value < -1 || value >= Items.Count || value == selectedIndex) return;
                selectedIndex = value;
                EventHandler handler = SelectionChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        /// <summary>The selected item, or null.</summary>
        public RibbonGalleryItem SelectedItem { get { return selectedIndex >= 0 && selectedIndex < Items.Count ? Items[selectedIndex] : null; } }

        /// <summary>Raised when the selection changes.</summary>
        public event EventHandler SelectionChanged;

        /// <summary>Raised before the context menu of an item opens, to add to it; it does not open with nothing in it.</summary>
        public event EventHandler<GalleryMenuEventArgs> ItemMenuOpening;

        /// <summary>What a right click on <paramref name="item"/> offers now.</summary>
        internal List<MenuItem> MenuOf(RibbonGalleryItem item)
        {
            var e = new GalleryMenuEventArgs(item);
            EventHandler<GalleryMenuEventArgs> handler = ItemMenuOpening;
            if (handler != null) handler(this, e);
            return e.Items;
        }

        /// <summary>How its items look: pictures over their captions (the default), or lines of an icon and a name.</summary>
        public GalleryLayout ItemLayout { get; set; }

        internal bool CanUse(int index) { return IsEnabled && index >= 0 && index < Items.Count && Items[index].IsEnabled; }

        internal bool IsList { get { return ItemLayout == GalleryLayout.List; } }

        /// <summary>Lines of a <see cref="GalleryLayout.List"/> in a ribbon along the top or bottom (2 by default, 3 fit).</summary>
        public int ListRows { get; set; } = 2;

        /// <summary>How many items show in the ribbon when there is room (4 by default, 6 in a list).</summary>
        public int VisibleItems { get { return visibleItems ?? (IsList ? 6 : 4); } set { visibleItems = value; } }
        private int? visibleItems;

        /// <summary>
        /// How its items stand in the ribbon: <see cref="Controls.Orientation.Horizontal"/> in a row with the arrow at
        /// its right, <see cref="Controls.Orientation.Vertical"/> in a column with the arrow under it; null (the
        /// default) for a row along the top or bottom and a column on a side, where a row would widen the panel.
        /// </summary>
        public Orientation? Orientation { get; set; }

        /// <summary>Columns of the grid that opens with all the items (5 by default, 3 in a list; fewer where they do not fit).</summary>
        public int PopupColumns { get { return popupColumns ?? (IsList ? 3 : 5); } set { popupColumns = value; } }
        private int? popupColumns;

        /// <summary>Where all the items open: over the gallery (the default), beside it, or beside the ribbon.</summary>
        public GalleryPlacement PopupPlacement { get; set; }

        /// <summary>Moves what opens to the right (negative: to the left) of its <see cref="PopupPlacement"/>, in pixels. It stays inside the ribbon's width.</summary>
        public float PopupHorizontalOffset { get; set; }

        /// <summary>Moves what opens down (negative: up) from its <see cref="PopupPlacement"/>, in pixels.</summary>
        public float PopupVerticalOffset { get; set; }

        /// <summary>Width of an item, in pixels (58 by default, 150 in a list).</summary>
        public float ItemWidth { get { return itemWidth ?? (IsList ? 150 : 58); } set { itemWidth = value; } }
        private float? itemWidth;

        /// <summary>Adds an item; returns it.</summary>
        public RibbonGalleryItem Add(string text, IconSource icon = null)
        {
            var item = new RibbonGalleryItem(text, icon);
            Items.Add(item);
            return item;
        }

        /// <summary>Adds an item drawn by <paramref name="draw"/>; returns it.</summary>
        public RibbonGalleryItem Add(string text, Action<SKCanvas, SKRect> draw)
        {
            var item = new RibbonGalleryItem(text) { Draw = draw };
            Items.Add(item);
            return item;
        }
    }

    /// <summary>
    /// Any control of the figure placed in a ribbon group (a combo box, a numeric box, a color picker, a check box),
    /// one row high or more (<see cref="Rows"/>), with an optional label before it.
    /// </summary>
    public class RibbonControl : RibbonItem
    {
        /// <summary>Holds <paramref name="element"/>, <paramref name="width"/> pixels wide (0: its desired width).</summary>
        public RibbonControl(FigureElement element, float width = 0, string label = null)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            Element = element;
            Width = width;
            Text = label;
        }

        /// <summary>The control.</summary>
        public FigureElement Element { get; private set; }

        /// <summary>Width of the control in pixels (0: its desired width, or 120).</summary>
        public float Width { get; set; }

        /// <summary>How many rows of the group it takes, 1 to 3 (1 by default); with 3 it is as high as a large button.</summary>
        public int Rows { get { return rows; } set { rows = Math.Max(1, Math.Min(3, value)); } }
        private int rows = 1;
    }

    /// <summary>A vertical line between items of a group.</summary>
    public class RibbonSeparator : RibbonItem { }

    /// <summary>A block of a ribbon tab: items over a title, as Office's groups ("Clipboard", "Font").</summary>
    public class RibbonGroup
    {
        internal Ribbon Owner;

        /// <summary>A group with no title yet (set <see cref="Header"/>), as a designer makes it.</summary>
        public RibbonGroup() : this("") { }

        /// <summary>A group titled <paramref name="header"/>.</summary>
        public RibbonGroup(string header, IconSource icon = null)
        {
            Header = header;
            Icon = icon;
        }

        /// <summary>The title under the items.</summary>
        public string Header { get; set; }

        /// <summary>The picture of the group when the ribbon is too narrow and it folds into one button (null: its first item's).</summary>
        public IconSource Icon { get; set; }

        /// <summary>The letters that open it after Alt when it is folded (null: chosen from its header).</summary>
        public string KeyTip { get; set; }

        /// <summary>The items, in order.</summary>
        public List<RibbonItem> Items { get; } = new List<RibbonItem>();

        /// <summary>
        /// What the small arrow at the bottom right of the group does (Office's dialog launcher: "more options"), or
        /// null for no arrow.
        /// </summary>
        public Action Launcher { get; set; }

        /// <summary>
        /// The order groups fold in when the ribbon is narrow: higher folds first; equal ones fold from the right.
        /// </summary>
        public int ReductionPriority { get; set; }

        /// <summary>Adds <paramref name="item"/>; returns it.</summary>
        public T Add<T>(T item) where T : RibbonItem
        {
            Items.Add(item);
            var control = item as RibbonControl;
            if (control != null && Owner != null) Owner.Host(control.Element);
            return item;
        }

        /// <summary>Adds a large button for <paramref name="command"/>.</summary>
        public RibbonButton AddLarge(FigureCommand command) { return Add(new RibbonButton(command, RibbonItemSize.Large)); }

        /// <summary>Adds a large button.</summary>
        public RibbonButton AddLarge(string text, IconSource icon = null) { return Add(new RibbonButton(text, icon, RibbonItemSize.Large)); }

        /// <summary>Adds a medium button (icon and text in a row) for <paramref name="command"/>.</summary>
        public RibbonButton AddMedium(FigureCommand command) { return Add(new RibbonButton(command, RibbonItemSize.Medium)); }

        /// <summary>Adds a medium button.</summary>
        public RibbonButton AddMedium(string text, IconSource icon = null) { return Add(new RibbonButton(text, icon, RibbonItemSize.Medium)); }

        /// <summary>Adds small buttons (icon only) for <paramref name="commands"/>, stacked three to a column.</summary>
        public void AddSmall(params FigureCommand[] commands)
        {
            foreach (FigureCommand c in commands) Add(new RibbonButton(c, RibbonItemSize.Small));
        }

        /// <summary>Adds a drop-down button that opens <paramref name="items"/>.</summary>
        public RibbonButton AddDropDown(string text, IconSource icon, RibbonItemSize size, params MenuItem[] items)
        {
            var button = Add(new RibbonButton(text, icon, size) { Kind = RibbonButtonKind.DropDown });
            button.Items.AddRange(items);
            return button;
        }

        /// <summary>Adds a split button: <paramref name="command"/> on its main part, <paramref name="items"/> under its arrow.</summary>
        public RibbonButton AddSplit(FigureCommand command, RibbonItemSize size, params MenuItem[] items)
        {
            var button = Add(new RibbonButton(command, size) { Kind = RibbonButtonKind.Split });
            button.Items.AddRange(items);
            return button;
        }

        /// <summary>Adds a gallery; returns it to add items to.</summary>
        public RibbonGallery AddGallery(string text, IconSource icon = null) { return Add(new RibbonGallery(text, icon)); }

        /// <summary>
        /// Adds a control of the figure, <paramref name="rows"/> rows high (1 to 3: a group has three), with an optional
        /// label; returns the control. A panel (a Grid, a StackPanel) of three rows holds a layout of your own.
        /// </summary>
        public T AddControl<T>(T element, float width = 0, string label = null, int rows = 1) where T : FigureElement
        {
            Add(new RibbonControl(element, width, label) { Rows = rows });
            return element;
        }

        /// <summary>Adds a separator line.</summary>
        public void AddSeparator() { Add(new RibbonSeparator()); }
    }

    /// <summary>A set of tabs shown only in some situations (Office's "Picture Tools" when a picture is selected).</summary>
    public class RibbonContextualGroup
    {
        /// <summary>A contextual set titled <paramref name="header"/>, tinted with <paramref name="color"/>.</summary>
        public RibbonContextualGroup(string header, Color color)
        {
            Header = header;
            Color = color;
        }

        /// <summary>The title.</summary>
        public string Header { get; set; }

        /// <summary>The tint of its tabs.</summary>
        public Color Color { get; set; }

        /// <summary>Whether its tabs show (set it when the situation starts and ends).</summary>
        public bool IsVisible { get; set; }
    }

    /// <summary>A tab of a ribbon: groups of items.</summary>
    public class RibbonTab
    {
        internal Ribbon Owner;

        /// <summary>A tab with no title yet (set <see cref="Header"/>), as a designer makes it.</summary>
        public RibbonTab() : this("") { }

        /// <summary>A tab titled <paramref name="header"/>.</summary>
        public RibbonTab(string header, IconSource icon = null) { Header = header; Icon = icon; }

        /// <summary>The title.</summary>
        public string Header { get; set; }

        /// <summary>The letters that select it after Alt (null: chosen from its header).</summary>
        public string KeyTip { get; set; }

        /// <summary>The icon above its title when the ribbon stands on a side (optional).</summary>
        public IconSource Icon { get; set; }

        /// <summary>False to hide it.</summary>
        public bool IsVisible { get; set; } = true;

        /// <summary>The contextual set it belongs to (shown only while that set is), or null.</summary>
        public RibbonContextualGroup Contextual { get; set; }

        /// <summary>The groups, left to right.</summary>
        public List<RibbonGroup> Groups { get; } = new List<RibbonGroup>();

        internal bool IsShown { get { return IsVisible && (Contextual == null || Contextual.IsVisible); } }

        /// <summary>Adds a group; returns it to add items to.</summary>
        public RibbonGroup AddGroup(string header, IconSource icon = null)
        {
            var group = new RibbonGroup(header, icon) { Owner = Owner };
            Groups.Add(group);
            return group;
        }
    }
}
