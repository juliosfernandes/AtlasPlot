using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Icons;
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
    /// Office's ribbon, drawn in the figure: tabs of groups of buttons, galleries and controls. Dock it
    /// (<c>figure.Add(ribbon, DockPlacement.Top)</c>) so the axes take the rest. When the figure is narrow its groups
    /// shrink, large buttons first, then fold into one button each that opens the group below. A double click on a
    /// tab (or the arrow at the right) minimizes it to its tabs. Docked along the bottom it is the same ribbon upside
    /// down: the tabs under the groups, the popups above. Docked on the left or right side it becomes a rail of tabs
    /// (<see cref="RibbonTab.Icon"/> above each title) beside a panel of the selected tab's groups, one below the
    /// other; groups with no room fold into their header, which opens them beside the panel, and a minimized ribbon
    /// is only its rail, a tab opening its panel over the figure. Alt shows key tips; the shortcuts of its commands
    /// (<see cref="FigureCommand.Shortcut"/>) work anywhere in the figure. Any control of the figure can sit in a group
    /// (<see cref="RibbonGroup.AddControl"/>).
    /// </summary>
    public class Ribbon : ContainerElement, ISkiaRenderable, IDesiredSize, IActionFilter
    {
        private enum PopupKind { None, Group, Body, Gallery }

        private enum HitKind { None, Tab, File, QuickAccess, Minimize, Item, ItemArrow, GalleryTile, GalleryArrow, Launcher, Folded, PopupTile, Background, Overflow }

        private sealed class ItemBox
        {
            public RibbonItem Item;
            public SKRect Rect;
            public RibbonItemSize Size;
            public bool Folded;   // a gallery shown as a button
            public int Visible;   // the gallery items shown in the ribbon
            public bool Column;   // a gallery in a column: its items one below the other, the arrow under them
            public float TileHeight;   // the height of an item of a column
            public int Columns;   // of a list
        }

        private sealed class GroupLayout
        {
            public RibbonGroup Group;
            public SKRect Rect;
            public bool Folded;
            public SKRect Launcher;
            public readonly List<ItemBox> Items = new List<ItemBox>();
        }

        private sealed class Arrangement
        {
            public PixelRect Bounds;
            public SKRect File;
            public readonly List<KeyValuePair<RibbonTab, SKRect>> Tabs = new List<KeyValuePair<RibbonTab, SKRect>>();
            public readonly List<KeyValuePair<FigureCommand, SKRect>> QuickAccess = new List<KeyValuePair<FigureCommand, SKRect>>();
            public SKRect Minimize;
            public List<GroupLayout> Groups = new List<GroupLayout>();
            public SKRect Popup;
            public List<GroupLayout> PopupGroups = new List<GroupLayout>();
            public readonly List<RibbonGroup> Overflow = new List<RibbonGroup>();   // groups with no room, behind the » button
            public SKRect OverflowButton;
            public readonly List<SKRect> PopupTiles = new List<SKRect>();
            public readonly List<KeyValuePair<string, SKRect>> PopupHeadings = new List<KeyValuePair<string, SKRect>>();   // the categories of a gallery
            public SKRect TabRow;   // the row of tabs, or the rail on a side
            public SKRect Body;     // where the groups are (empty when minimized)
        }

        private struct Hit
        {
            public HitKind Kind;
            public object Target;
            public int Index;

            public bool Same(Hit other) { return Kind == other.Kind && Target == other.Target && Index == other.Index; }
        }

        private sealed class KeyTipTarget
        {
            public string Tip;
            public SKPoint At;
            public Action Act;
            public bool Opens;   // keeps the key tips (a tab, a folded group)
            public bool Before;   // ends at At, where a text with no icon begins, instead of being centered there
        }

        private int selectedIndex;
        private bool isMinimized;
        private PopupKind popup;
        private object popupOwner;   // the group, or the gallery
        private Arrangement arranged;
        private Hit hover, pressed;
        private RibbonTab lastTabClicked;
        private DateTime lastTabClickTime;
        private int keyTipLevel;
        private string typed = "";
        private List<KeyTipTarget> keyTips = new List<KeyTipTarget>();
        private bool altAlone;

        /// <summary>The tabs, left to right.</summary>
        public List<RibbonTab> Tabs { get; } = new List<RibbonTab>();

        /// <summary>The look.</summary>
        public RibbonStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private RibbonStyle style = RibbonStyle.Light();

        /// <summary>The look of the drop-down menus and the application menu.</summary>
        public MenuStyle MenuStyle { get { return menuStyle; } set { SetProperty(ref menuStyle, value); SetByHand("MenuStyle"); } }
        private MenuStyle menuStyle = MenuStyle.Light();

        /// <summary>The text of the application button at the left of the tabs.</summary>
        public string ApplicationMenuText { get { return applicationMenuText; } set { SetProperty(ref applicationMenuText, value); } }
        private string applicationMenuText = Localization.Get("File");

        /// <summary>The menu the application button opens; empty for no application button.</summary>
        public List<MenuItem> ApplicationMenu { get; } = new List<MenuItem>();

        /// <summary>Commands shown as small buttons at the right of the tabs, always at hand (Office's quick access toolbar).</summary>
        public List<FigureCommand> QuickAccess { get; } = new List<FigureCommand>();

        /// <summary>Whether the shortcuts of the commands in the ribbon run them (default true).</summary>
        public bool BindsShortcuts { get { return bindsShortcuts; } set { SetProperty(ref bindsShortcuts, value); } }
        private bool bindsShortcuts = true;

        /// <summary>
        /// The side it is docked on, in the figure (<see cref="DockPlacement"/>) or in a panel
        /// (<see cref="ContainerElement.Add{T}(T, Dock, float)"/>); <see cref="Dock.Top"/> otherwise.
        /// </summary>
        public Dock Side { get { return Placement.DockSide(); } }

        private bool IsVertical { get { Dock side = Side; return side == Dock.Left || side == Dock.Right; } }

        /// <summary>The width of the rail of tabs of a ribbon on a side, or its most with <see cref="AutoSize"/> (64).</summary>
        public float RailWidth { get { return railWidth; } set { SetProperty(ref railWidth, value); } }
        private float railWidth = 64;

        /// <summary>
        /// True (the default) for a ribbon on a side as wide as its content: the panel takes the width of the widest
        /// group of its tabs (at most <see cref="PanelWidth"/>, and at most 45% of the figure), and a rail of tabs
        /// without icons the width of their titles (at most <see cref="RailWidth"/>). False: those widths exactly.
        /// </summary>
        public bool AutoSize { get { return autoSize; } set { SetProperty(ref autoSize, value); } }

        /// <summary>
        /// True to draw the groups that have no item visible, with their title (false: they are left out, as in Office). A
        /// designer shows them, so items can be dropped in a new group.
        /// </summary>
        public bool ShowsEmptyGroups { get { return showsEmptyGroups; } set { SetProperty(ref showsEmptyGroups, value); arranged = null; } }
        private bool showsEmptyGroups;
        private bool autoSize = true;

        /// <summary>The width of the panel of groups of a ribbon on a side, or its most with <see cref="AutoSize"/> (188).</summary>
        public float PanelWidth { get { return panelWidth; } set { SetProperty(ref panelWidth, value); } }
        private float panelWidth = 188;

        /// <summary>Raised when another tab is selected.</summary>
        public event EventHandler SelectionChanged;

        /// <summary>Raised when the ribbon is minimized or restored.</summary>
        public event EventHandler MinimizedChanged;

        /// <summary>The selected tab's index among <see cref="Tabs"/>.</summary>
        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                if (value < 0 || value >= Tabs.Count || value == selectedIndex) return;
                selectedIndex = value;
                ClosePopup();
                arranged = null;
                RaiseChanged(SelectionChanged);
            }
        }

        /// <summary>The selected tab, or null.</summary>
        public RibbonTab SelectedTab
        {
            get { return selectedIndex >= 0 && selectedIndex < Tabs.Count ? Tabs[selectedIndex] : null; }
            set { int i = Tabs.IndexOf(value); if (i >= 0) SelectedIndex = i; }
        }

        /// <summary>
        /// True to show only the tabs: a click on a tab opens its groups over the figure until something is chosen.
        /// </summary>
        public bool IsMinimized
        {
            get { return isMinimized; }
            set
            {
                if (isMinimized == value) return;
                isMinimized = value;
                ClosePopup();
                RaiseChanged(MinimizedChanged);
            }
        }

        /// <summary>Whether the key tips show (Alt or F10 shows them; Esc or a click hides them).</summary>
        public bool ShowKeyTips
        {
            get { return keyTipLevel > 0; }
            set { SetKeyTips(value ? 1 : 0); Invalidate(); }
        }

        /// <summary>Height of the content under the tabs.</summary>
        public float BodyHeight { get { return 3 + ContentHeight + 2 + HeaderHeight + 2; } }

        private float ContentHeight { get { return 3 * Style.RowHeight + 4; } }

        private float HeaderHeight { get { return Style.FontSize + 6; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                if (IsVertical) return new ScottPlot.PixelSize(SideRailWidth() + (isMinimized ? 0 : SidePanelWidth()) + 1, 400);
                return new ScottPlot.PixelSize(600, Style.TabHeight + (isMinimized ? 1 : BodyHeight + 1));
            }
        }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return popup != PopupKind.None ? 900 : 100; } }

        /// <inheritdoc/>
        protected internal override float InkOverflow
        {
            get
            {
                if (popup == PopupKind.None || Figure == null) return 0;
                // read before the ribbon is drawn: the popup reaches out of its rectangle
                SKRect p = Arranged(LastRect).Popup;
                PixelRect r = LastRect;
                return Math.Max(Math.Max(0, Math.Max(p.Bottom - r.Bottom, r.Top - p.Top)), Math.Max(p.Right - r.Right, r.Left - p.Left)) + 16;
            }
        }

        /// <summary>Adds a tab; returns it to add groups to.</summary>
        public RibbonTab AddTab(string header, RibbonContextualGroup contextual = null)
        {
            var tab = new RibbonTab(header) { Owner = this, Contextual = contextual };
            Tabs.Add(tab);
            return tab;
        }

        /// <summary>
        /// Where a part of the ribbon is drawn: a <see cref="RibbonTab"/> (its title), or a <see cref="RibbonGroup"/> or a
        /// <see cref="RibbonItem"/> of the tab shown. Empty when it is not shown (another tab, folded, behind ») or not laid
        /// out yet. A designer draws its selection with it.
        /// </summary>
        public PixelRect PartRect(object part)
        {
            if (part == null || LastRect.Width <= 0) return default(PixelRect);
            Arrangement a = Arranged(LastRect);
            foreach (KeyValuePair<RibbonTab, SKRect> t in a.Tabs) if (t.Key == part) return Px(t.Value);
            foreach (GroupLayout g in a.Groups)
            {
                if (g.Group == part) return Px(g.Rect);
                foreach (ItemBox i in g.Items) if (i.Item == part) return Px(i.Rect);
            }
            return default(PixelRect);
        }

        /// <summary>
        /// The part of the ribbon at <paramref name="pixel"/>: an item, else its group, of the tab shown, or the title of a
        /// tab; null over anything else.
        /// </summary>
        public object PartAt(Pixel pixel)
        {
            if (LastRect.Width <= 0) return null;
            Arrangement a = Arranged(LastRect);
            foreach (KeyValuePair<RibbonTab, SKRect> t in a.Tabs) if (t.Value.Contains(pixel.X, pixel.Y)) return t.Key;
            foreach (GroupLayout g in a.Groups)
            {
                foreach (ItemBox i in g.Items) if (i.Rect.Contains(pixel.X, pixel.Y)) return i.Item;
                if (g.Rect.Contains(pixel.X, pixel.Y)) return g.Group;
            }
            return null;
        }

        private static PixelRect Px(SKRect r) { return new PixelRect(r.Left, r.Right, r.Bottom, r.Top); }

        /// <summary>
        /// Takes in the controls of groups and tabs added to the lists by hand (the Add methods do it themselves).
        /// </summary>
        public void Refresh()
        {
            foreach (RibbonTab tab in Tabs)
            {
                tab.Owner = this;
                foreach (RibbonGroup group in tab.Groups)
                {
                    group.Owner = this;
                    foreach (RibbonControl control in group.Items.OfType<RibbonControl>()) Host(control.Element);
                }
            }
            arranged = null;
        }

        internal void Host(FigureElement element)
        {
            if (!Children.Contains(element)) Add(element);
        }

        /// <inheritdoc/>
        protected internal override void OnAdded()
        {
            Refresh();
            Tooltips tips = Figure.Tooltips();
            tips.Providers.Add(TooltipAt);
        }

        /// <summary>Whether a popup is open: a folded group, a gallery's grid, or a minimized ribbon's tab.</summary>
        public bool IsPopupOpen { get { return popup != PopupKind.None; } }

        /// <summary>Opens <paramref name="group"/> below the ribbon, as a click on it does when it is folded.</summary>
        public void OpenGroup(RibbonGroup group)
        {
            if (group == null) return;
            popup = PopupKind.Group;
            popupOwner = group;
            arranged = null;
            RedrawPopup();
        }

        /// <summary>Opens the grid of all the items of <paramref name="gallery"/>, as its arrow does.</summary>
        public void OpenGallery(RibbonGallery gallery)
        {
            if (gallery == null) return;
            // from a group that is a popup itself (of a minimized ribbon, or folded), which closes: where the gallery was
            galleryAt = null;
            if (Figure != null)
            {
                ItemBox box = Arranged(LastRect).PopupGroups.SelectMany(g => g.Items).FirstOrDefault(b => b.Item == gallery);
                if (box != null) galleryAt = box.Rect;
            }
            popup = PopupKind.Gallery;
            popupOwner = gallery;
            arranged = null;
            RedrawPopup();
        }

        private SKRect? galleryAt;

        /// <summary>Closes the open popup (a folded group, a gallery, a minimized ribbon's tab), if any.</summary>
        public void ClosePopup()
        {
            if (popup == PopupKind.None) return;
            popup = PopupKind.None;
            popupOwner = null;
            arranged = null;
            RedrawPopup();
        }

        // what a popup covers is outside the ribbon's rectangle: the whole figure is drawn again
        private void RedrawPopup()
        {
            if (Figure != null) Figure.Invalidate();
        }

        // ---------------------------------------------------------------- layout

        private Arrangement Arranged(PixelRect bounds)
        {
            if (arranged != null && arranged.Bounds.Equals(bounds)) return arranged;
            using (SKPaint paint = TextPaint(Style.TextColor))
                arranged = Arrange(bounds, paint);
            return arranged;
        }

        private static SKRect Sk(PixelRect r) { return new SKRect(r.Left, r.Top, r.Right, r.Bottom); }

        private Arrangement Arrange(PixelRect bounds, SKPaint paint)
        {
            if (IsVertical) return ArrangeSide(bounds, paint);
            var a = new Arrangement { Bounds = bounds };
            SKRect r = Sk(bounds);
            // along the bottom the tab row is under the groups, and the popups open above
            bool up = Side == Dock.Bottom;
            float tabTop = up ? r.Bottom - Style.TabHeight : r.Top, tabBottom = tabTop + Style.TabHeight;
            a.TabRow = new SKRect(r.Left, tabTop, r.Right, tabBottom);
            float x = r.Left + 4;
            if (ApplicationMenu.Count > 0)
            {
                float w = paint.MeasureText(ApplicationMenuText) + 24;
                a.File = up ? new SKRect(x, tabTop, x + w, tabBottom - 2) : new SKRect(x, tabTop + 2, x + w, tabBottom);
                x += w + 4;
            }
            foreach (RibbonTab tab in Tabs)
            {
                if (!tab.IsShown) continue;
                float w = paint.MeasureText(tab.Header ?? "") + 22;
                a.Tabs.Add(new KeyValuePair<RibbonTab, SKRect>(tab, up ? new SKRect(x, tabTop - 1, x + w, tabBottom - 2) : new SKRect(x, tabTop + 2, x + w, tabBottom + 1)));
                x += w + 2;
            }
            float right = r.Right - 4;
            float s = Style.TabHeight - 6;
            a.Minimize = new SKRect(right - s, tabTop + 3, right, tabTop + 3 + s);
            right -= s + 6;
            for (int i = QuickAccess.Count - 1; i >= 0; i--)
            {
                a.QuickAccess.Insert(0, new KeyValuePair<FigureCommand, SKRect>(QuickAccess[i], new SKRect(right - s, tabTop + 3, right, tabTop + 3 + s)));
                right -= s + 2;
            }

            RibbonTab selected = ShownSelectedTab();
            if (!isMinimized && selected != null)
            {
                a.Body = up ? new SKRect(r.Left, tabTop - BodyHeight, r.Right, tabTop) : new SKRect(r.Left, tabBottom, r.Right, tabBottom + BodyHeight);
                a.Groups = LayoutGroups(selected, a.Body, paint, a);
            }

            // the popup beside the ribbon (below it, or above one along the bottom) or the item it opens from; a
            // minimized ribbon is only its tab row, whatever height it was given
            SKRect shown = Shown(r);
            Func<float, SKRect> strip = (h) => up ? new SKRect(r.Left, shown.Top - h, r.Right, shown.Top) : new SKRect(r.Left, shown.Bottom, r.Right, shown.Bottom + h);
            if (popup == PopupKind.Body && selected != null)
            {
                a.Popup = strip(BodyHeight);
                a.PopupGroups = LayoutGroups(selected, a.Popup, paint, a);
            }
            else if (popup == PopupKind.Group)
            {
                var group = (RibbonGroup)popupOwner;
                GroupLayout folded = a.Groups.FirstOrDefault(g => g.Group == group);
                float width = GroupWidth(group, 0, paint);
                float left = folded != null ? folded.Rect.Left
                    : a.Overflow.Contains(group) ? a.OverflowButton.Right - width : r.Left;   // opened from the » button
                left = Math.Max(r.Left, Math.Min(left, r.Right - width));
                SKRect band = strip(BodyHeight);
                a.Popup = new SKRect(left, band.Top, left + width, band.Bottom);
                a.PopupGroups = new List<GroupLayout> { PlaceGroup(group, 0, left, a.Popup, paint) };
            }
            else if (popup == PopupKind.Gallery)
            {
                var gallery = (RibbonGallery)popupOwner;
                ItemBox box = a.Groups.SelectMany(g => g.Items).FirstOrDefault(b => b.Item == gallery);
                float width, height;
                PlaceGallery(a, gallery, r.Width, out width, out height);
                // of a group that is folded or not shown: a place on the edge of the ribbon
                SKRect edge = strip(0);
                GroupLayout folded = box == null ? a.Groups.FirstOrDefault(g => g.Group.Items.Contains(gallery)) : null;
                if (box == null && galleryAt == null && isMinimized && selected != null)
                {
                    // opened by code with its groups hidden: where it would be among them
                    box = LayoutGroups(selected, strip(BodyHeight), paint, new Arrangement { Bounds = bounds }).SelectMany(g => g.Items).FirstOrDefault(b => b.Item == gallery);
                }
                SKRect from = box != null ? box.Rect : galleryAt ?? (folded != null ? new SKRect(folded.Rect.Left, edge.Top, folded.Rect.Right, edge.Bottom) : new SKRect(r.Left, edge.Top, r.Left, edge.Bottom));
                float left = from.Left, top;   // grows upward from a ribbon along the bottom
                switch (gallery.PopupPlacement)
                {
                    case GalleryPlacement.BesideGallery: top = up ? from.Top - 2 - height : from.Bottom + 2; break;
                    case GalleryPlacement.BesideRibbon: top = up ? edge.Top - height : edge.Bottom; break;
                    default: top = up ? from.Bottom - height : from.Top; break;
                }
                left += gallery.PopupHorizontalOffset;
                top += gallery.PopupVerticalOffset;
                left = Math.Max(r.Left, Math.Min(left, r.Right - width));
                a.Popup = new SKRect(left, top, left + width, top + height);
                MoveGallery(a, left, top);
            }
            return a;
        }

        // the items of an open gallery from its corner, each category under its heading, and the size of it all
        private void PlaceGallery(Arrangement a, RibbonGallery gallery, float room, out float width, out float height)
        {
            float w = Math.Max(1, gallery.ItemWidth), h = gallery.IsList ? Style.RowHeight + 2 : ContentHeight, y = 4;
            int columns = Math.Max(1, Math.Min(gallery.PopupColumns, (int)((room - 8) / w)));
            width = columns * w + 8;
            var tiles = new SKRect[gallery.Items.Count];
            foreach (IGrouping<string, int> category in Enumerable.Range(0, tiles.Length).GroupBy(i => gallery.Items[i].Category ?? "").OrderBy(g => g.Key.Length > 0))
            {
                if (category.Key.Length > 0)
                {
                    if (y > 4) y += 5;
                    float heading = Style.FontSize + 12;
                    a.PopupHeadings.Add(new KeyValuePair<string, SKRect>(category.Key, new SKRect(4, y, width - 4, y + heading)));
                    y += heading;
                }
                int n = 0;
                foreach (int i in category)
                {
                    float left = 4 + n % columns * w, top = y + n / columns * h;
                    tiles[i] = new SKRect(left, top, left + w, top + h);
                    n++;
                }
                y += (n + columns - 1) / columns * h;
            }
            if (tiles.Length == 0) y += h;
            a.PopupTiles.AddRange(tiles);
            height = y + 4;
        }

        private static void MoveGallery(Arrangement a, float x, float y)
        {
            for (int i = 0; i < a.PopupTiles.Count; i++) a.PopupTiles[i] = Moved(a.PopupTiles[i], x, y);
            for (int i = 0; i < a.PopupHeadings.Count; i++)
                a.PopupHeadings[i] = new KeyValuePair<string, SKRect>(a.PopupHeadings[i].Key, Moved(a.PopupHeadings[i].Value, x, y));
        }

        private static SKRect Moved(SKRect r, float x, float y) { return new SKRect(r.Left + x, r.Top + y, r.Right + x, r.Bottom + y); }

        // where the item number `i` of those a gallery shows in the ribbon is
        private static SKRect TileRect(ItemBox box, RibbonGallery gallery, int i)
        {
            SKRect br = box.Rect;
            if (box.Column) return new SKRect(br.Left + 1, br.Top + 1 + i * box.TileHeight, br.Right - 1, br.Top + 1 + (i + 1) * box.TileHeight);
            if (box.Columns <= 0) return new SKRect(br.Left + 1 + i * gallery.ItemWidth, br.Top + 1, br.Left + 1 + (i + 1) * gallery.ItemWidth, br.Bottom - 1);
            float x = br.Left + 1 + i % box.Columns * gallery.ItemWidth, y = br.Top + 1 + i / box.Columns * box.TileHeight;
            return new SKRect(x, y, x + gallery.ItemWidth, y + box.TileHeight);
        }

        // the lines of a list that fit in a ribbon along the top
        private int ListRows(RibbonGallery gallery)
        {
            return Math.Max(1, Math.Min(gallery.ListRows, (int)((ContentHeight - 2) / (Style.SmallIconSize + 4))));
        }

        // a ribbon on a side: the rail of tabs on the outer edge, the panel of groups beside it; the popups open toward
        // the figure
        private Arrangement ArrangeSide(PixelRect bounds, SKPaint paint)
        {
            var a = new Arrangement { Bounds = bounds };
            SKRect r = Sk(bounds);
            bool left = Side == Dock.Left;
            float railW = Math.Min(SideRailWidth(), r.Width);
            SKRect rail = left ? new SKRect(r.Left, r.Top, r.Left + railW, r.Bottom) : new SKRect(r.Right - railW, r.Top, r.Right, r.Bottom);
            a.TabRow = rail;
            float y = rail.Top + 4;
            if (ApplicationMenu.Count > 0)
            {
                a.File = new SKRect(rail.Left + 5, y, rail.Right - 5, y + Style.TabHeight - 2);
                y = a.File.Bottom + 6;
            }
            float tabH = Tabs.Any(t => t.IsShown && t.Icon != null) ? 6 + RailIconSize + 4 + Style.FontSize + 6 : Style.TabHeight + 6;
            foreach (RibbonTab tab in Tabs)
            {
                if (!tab.IsShown) continue;
                a.Tabs.Add(new KeyValuePair<RibbonTab, SKRect>(tab, new SKRect(rail.Left + 4, y, rail.Right - 4, y + tabH)));
                y += tabH + 2;
            }
            float s = Style.TabHeight - 6;
            float bottom = rail.Bottom - 4;
            a.Minimize = new SKRect(rail.MidX - s / 2, bottom - s, rail.MidX + s / 2, bottom);
            bottom -= s + 6;
            for (int i = QuickAccess.Count - 1; i >= 0; i--)
            {
                a.QuickAccess.Insert(0, new KeyValuePair<FigureCommand, SKRect>(QuickAccess[i], new SKRect(rail.MidX - s / 2, bottom - s, rail.MidX + s / 2, bottom)));
                bottom -= s + 2;
            }

            RibbonTab selected = ShownSelectedTab();
            float panelW = SidePanelWidth();
            if (!isMinimized && selected != null)
            {
                a.Body = left ? new SKRect(rail.Right, r.Top, r.Right, r.Bottom) : new SKRect(r.Left, r.Top, rail.Left, r.Bottom);
                a.Groups = LayoutSideGroups(selected, a.Body, paint, a);
            }
            // a popup beside the rail (a minimized ribbon's panel), beside the panel (a folded group) or below a gallery
            SKRect inner = isMinimized || a.Body.Width <= 0 ? rail : (left ? new SKRect(rail.Left, r.Top, a.Body.Right, r.Bottom) : new SKRect(a.Body.Left, r.Top, rail.Right, r.Bottom));
            Func<float, float, SKRect> beside = (top, h) =>
            {
                top = Math.Max(r.Top, Math.Min(top, r.Bottom - h));
                return left ? new SKRect(inner.Right + 1, top, inner.Right + 1 + panelW, top + h) : new SKRect(inner.Left - 1 - panelW, top, inner.Left - 1, top + h);
            };
            if (popup == PopupKind.Body && selected != null)
            {
                a.Popup = beside(r.Top, r.Height);
                a.PopupGroups = LayoutSideGroups(selected, a.Popup, paint, a);
            }
            else if (popup == PopupKind.Group)
            {
                var group = (RibbonGroup)popupOwner;
                GroupLayout folded = a.Groups.FirstOrDefault(g => g.Group == group);
                float h = PlaceSideGroup(group, 0, 0, panelW, paint).Rect.Height;
                float top = folded != null ? folded.Rect.Top : a.Overflow.Contains(group) ? a.OverflowButton.Bottom - h : r.Top;
                a.Popup = beside(top, Math.Min(h, r.Height));
                a.PopupGroups = new List<GroupLayout> { PlaceSideGroup(group, a.Popup.Left, a.Popup.Top, panelW, paint) };
            }
            else if (popup == PopupKind.Gallery)
            {
                var gallery = (RibbonGallery)popupOwner;
                ItemBox box = a.Groups.SelectMany(g => g.Items).FirstOrDefault(b => b.Item == gallery);
                float width, height;
                // it grows over the figure, not only over the panel
                PlaceGallery(a, gallery, Figure != null && Figure.LastWidth > 0 ? Figure.LastWidth : r.Width, out width, out height);
                SKRect from = box != null ? box.Rect : galleryAt ?? a.Body;
                // below the gallery, growing toward the figure; above it where there is no room below
                float x = left ? from.Left : from.Right - width;
                float top = from.Top + height <= r.Bottom ? from.Top : Math.Max(r.Top, from.Bottom - height);
                if (gallery.PopupPlacement == GalleryPlacement.BesideGallery)
                    top = from.Bottom + 2 + height <= r.Bottom || from.Top - 2 - height < r.Top ? from.Bottom + 2 : from.Top - 2 - height;
                else if (gallery.PopupPlacement == GalleryPlacement.BesideRibbon)
                    x = left ? inner.Right + 1 : inner.Left - 1 - width;
                x += gallery.PopupHorizontalOffset;
                top += gallery.PopupVerticalOffset;
                a.Popup = new SKRect(x, top, x + width, top + height);
                MoveGallery(a, x, top);
            }
            return a;
        }

        private float FoldedSideHeight { get { return Style.RowHeight + 8; } }

        // the rail's width: RailWidth, or with AutoSize and no tab icons the widest title (or the File button)
        private float SideRailWidth()
        {
            if (!AutoSize || Tabs.Any(t => t.IsShown && t.Icon != null)) return RailWidth;
            float widest = 0;
            using (SKPaint paint = TextPaint(Style.TextColor, Style.FontSize - 1))
            {
                foreach (RibbonTab tab in Tabs)
                    if (tab.IsShown) widest = Math.Max(widest, paint.MeasureText(tab.Header ?? ""));
                if (ApplicationMenu.Count > 0) widest = Math.Max(widest, paint.MeasureText(ApplicationMenuText) + 6);
            }
            return Math.Max(40, Math.Min(RailWidth, (float)Math.Ceiling(widest) + 22));
        }

        // the panel's width: PanelWidth, or with AutoSize the widest group of the shown tabs (the same for every tab,
        // so the axes beside it do not move when the tab changes), at most PanelWidth and 45% of the figure
        private float SidePanelWidth()
        {
            if (!AutoSize) return Math.Max(80, PanelWidth);
            float widest = 0;
            using (SKPaint paint = TextPaint(Style.TextColor))
                foreach (RibbonTab tab in Tabs)
                {
                    if (!tab.IsShown) continue;
                    foreach (RibbonGroup group in tab.Groups) widest = Math.Max(widest, SideGroupWidth(group, paint));
                }
            float most = Math.Max(80, PanelWidth);
            if (Figure != null && Figure.LastWidth > 0) most = Math.Min(most, Math.Max(80, 0.45f * Figure.LastWidth - SideRailWidth()));
            return Math.Max(80, Math.Min(most, (float)Math.Ceiling(widest)));
        }

        // the width a group needs in a side panel: its header, its widest row item, and each run of buttons that stand
        // side by side (large and small buttons, galleries)
        private float SideGroupWidth(RibbonGroup group, SKPaint paint)
        {
            float widest = paint.MeasureText(group.Header ?? "") + 14 + (group.Launcher != null ? HeaderHeight : 0);
            float run = 0;
            foreach (RibbonItem item in group.Items)
            {
                if (!item.IsVisible) continue;
                RibbonItemSize size; bool folded; int visible;
                float w = ItemWidth(item, 0, paint, out size, out folded, out visible);
                var gallery = item as RibbonGallery;
                bool row = gallery != null && !gallery.IsList && gallery.Orientation == Orientation.Horizontal;
                bool beside = (item is RibbonButton && size != RibbonItemSize.Medium) || (gallery != null && !row);
                if (gallery != null && gallery.VisibleItems > 0)
                    w = row ? Math.Min(gallery.Items.Count, gallery.VisibleItems) * gallery.ItemWidth + 18 : gallery.ItemWidth + 2;
                if (beside) { run += (run > 0 ? 2 : 0) + w; widest = Math.Max(widest, run); }
                else
                {
                    run = 0;
                    if (!(item is RibbonSeparator)) widest = Math.Max(widest, w);
                }
            }
            return widest + 12;   // the group's margins
        }

        // a gallery item in a side panel's column, and the arrow under the column
        private float SideTileHeight { get { return Math.Max(36, (float)Math.Round(ContentHeight * 0.7f)); } }

        private const float ColumnArrowHeight = 14;

        // the groups one below the other; with no room, groups fold into their header (the highest
        // ReductionPriority first, then from the bottom), and the ones that still have none go behind a » button
        private List<GroupLayout> LayoutSideGroups(RibbonTab tab, SKRect panel, SKPaint paint, Arrangement a)
        {
            List<RibbonGroup> groups = tab.Groups.Where(g => showsEmptyGroups || g.Items.Any(i => i.IsVisible)).ToList();
            float[] full = groups.Select(g => PlaceSideGroup(g, 0, 0, panel.Width, paint).Rect.Height).ToArray();
            var folded = new bool[groups.Count];
            Func<float> total = () =>
            {
                float t = 2;
                for (int i = 0; i < groups.Count; i++) t += (folded[i] ? FoldedSideHeight : full[i]) + 1;
                return t;
            };
            float available = panel.Height - 4;
            foreach (int i in Enumerable.Range(0, groups.Count).OrderByDescending(i => groups[i].ReductionPriority).ThenByDescending(i => i))
            {
                if (total() <= available) break;
                folded[i] = true;
            }
            int shown = groups.Count;
            if (total() > available)
            {
                float room = available - OverflowWidth, used = 2;
                shown = 0;
                while (shown < groups.Count && used + FoldedSideHeight + 1 <= room) { used += FoldedSideHeight + 1; shown++; }
            }
            var result = new List<GroupLayout>();
            float y = panel.Top + 2;
            for (int i = 0; i < shown; i++)
            {
                GroupLayout g;
                if (folded[i])
                {
                    g = new GroupLayout { Group = groups[i], Folded = true, Rect = new SKRect(panel.Left, y, panel.Right, y + FoldedSideHeight) };
                }
                else g = PlaceSideGroup(groups[i], panel.Left, y, panel.Width, paint);
                result.Add(g);
                y = g.Rect.Bottom + 1;
            }
            if (shown < groups.Count)
            {
                a.Overflow.AddRange(groups.Skip(shown));
                a.OverflowButton = new SKRect(panel.Left + 4, y + 2, panel.Right - 4, y + OverflowWidth - 2);
            }
            return result;
        }

        // a group in a side panel: its header on top, then its items in rows: large and small buttons side by side,
        // medium buttons, galleries and controls each on a row of their own
        private GroupLayout PlaceSideGroup(RibbonGroup group, float x0, float y0, float width, SKPaint paint)
        {
            var g = new GroupLayout { Group = group };
            float left = x0 + 6, right = x0 + width - 6;
            float x = left, y = y0 + HeaderHeight + 2, rowH = 0;
            Action newLine = () => { if (x > left) { y += rowH + 2; x = left; rowH = 0; } };
            Action<ItemBox, float, float> put = (box, w, h) =>
            {
                if (x + w > right && x > left) newLine();
                box.Rect = new SKRect(x, y, Math.Min(right, x + w), y + h);
                g.Items.Add(box);
                x += w + 2;
                rowH = Math.Max(rowH, h);
            };
            foreach (RibbonItem item in group.Items)
            {
                if (!item.IsVisible) continue;
                RibbonItemSize size; bool folded; int visible;
                float w = ItemWidth(item, 0, paint, out size, out folded, out visible);
                var box = new ItemBox { Item = item, Size = size };
                var button = item as RibbonButton;
                var gallery = item as RibbonGallery;
                if (item is RibbonSeparator)
                {
                    newLine();
                    box.Rect = new SKRect(left, y, right, y + 5);
                    g.Items.Add(box);
                    y += 7;
                }
                else if (button != null && size == RibbonItemSize.Large)
                    put(box, w, Style.LargeIconSize + Style.FontSize + 14 + (button.HasMenu ? 8 : 0));
                else if (button != null && size == RibbonItemSize.Small)
                    put(box, w, Style.RowHeight);
                else if (gallery != null && !gallery.IsList && gallery.Orientation == Orientation.Horizontal)
                {
                    // a row as wide as the panel lets it be, on a row of its own
                    newLine();
                    box.Visible = Math.Max(0, Math.Min(Math.Min(gallery.Items.Count, Math.Max(1, gallery.VisibleItems)), (int)((right - left - 18) / Math.Max(1, gallery.ItemWidth))));
                    box.Folded = box.Visible < 1;
                    box.Size = RibbonItemSize.Large;
                    if (box.Folded) put(box, w, Style.LargeIconSize + Style.FontSize + 22);
                    else put(box, box.Visible * gallery.ItemWidth + 18, ContentHeight);
                    newLine();
                }
                else if (gallery != null)
                {
                    // a column of its first items (at most three) with the arrow under them, beside the other buttons
                    box.Visible = Math.Min(gallery.Items.Count, Math.Max(1, Math.Min(3, gallery.VisibleItems)));
                    box.Folded = gallery.VisibleItems <= 0;
                    box.Size = RibbonItemSize.Large;
                    if (box.Folded) put(box, w, Style.LargeIconSize + Style.FontSize + 22);
                    else
                    {
                        box.Column = true;
                        box.TileHeight = gallery.IsList ? Style.RowHeight + 2 : SideTileHeight;
                        put(box, gallery.ItemWidth + 2, box.Visible * box.TileHeight + 2 + ColumnArrowHeight);
                    }
                }
                else
                {
                    // a medium button or a control: the whole row
                    newLine();
                    put(box, right - left, RowsHeight(RowsOf(item)));
                    newLine();
                }
            }
            newLine();
            g.Rect = new SKRect(x0, y0, x0 + width, y + 4);
            if (group.Launcher != null)
            {
                float s = HeaderHeight - 4;
                g.Launcher = new SKRect(g.Rect.Right - s - 4, y0 + 3, g.Rect.Right - 4, y0 + 3 + s);
            }
            return g;
        }

        // what is drawn: the tab row (or rail) of a minimized ribbon, else the whole rectangle
        private SKRect Shown(SKRect r)
        {
            if (!isMinimized) return r;
            switch (Side)
            {
                case Dock.Bottom: return new SKRect(r.Left, Math.Max(r.Top, r.Bottom - Style.TabHeight - 1), r.Right, r.Bottom);
                case Dock.Left: return new SKRect(r.Left, r.Top, Math.Min(r.Right, r.Left + SideRailWidth() + 1), r.Bottom);
                case Dock.Right: return new SKRect(Math.Max(r.Left, r.Right - SideRailWidth() - 1), r.Top, r.Right, r.Bottom);
                default: return new SKRect(r.Left, r.Top, r.Right, Math.Min(r.Bottom, r.Top + Style.TabHeight + 1));
            }
        }

        private RibbonTab ShownSelectedTab()
        {
            RibbonTab tab = SelectedTab;
            if (tab != null && tab.IsShown) return tab;
            return Tabs.FirstOrDefault(t => t.IsShown);
        }

        // groups shrink one step at a time, all of them before any takes the next step: the highest
        // ReductionPriority first, then from the right
        // when even folded they have no room, the groups on the right go behind a » button that lists them
        private List<GroupLayout> LayoutGroups(RibbonTab tab, SKRect body, SKPaint paint, Arrangement a)
        {
            List<RibbonGroup> groups = tab.Groups.Where(g => showsEmptyGroups || g.Items.Any(i => i.IsVisible)).ToList();
            var levels = new int[groups.Count];
            Func<float> total = () =>
            {
                float t = 2;
                for (int i = 0; i < groups.Count; i++) t += GroupWidth(groups[i], levels[i], paint) + 1;
                return t;
            };
            float available = body.Width - 4;
            for (int level = 1; level <= 3 && total() > available; level++)
            {
                IEnumerable<int> order = Enumerable.Range(0, groups.Count)
                    .OrderByDescending(i => groups[i].ReductionPriority).ThenByDescending(i => i);
                foreach (int i in order)
                {
                    if (total() <= available) break;
                    levels[i] = level;
                }
            }
            int shown = groups.Count;
            if (total() > available)
            {
                float room = available - OverflowWidth;
                float used = 2;
                shown = 0;
                while (shown < groups.Count && used + GroupWidth(groups[shown], levels[shown], paint) + 1 <= room)
                {
                    used += GroupWidth(groups[shown], levels[shown], paint) + 1;
                    shown++;
                }
            }
            var result = new List<GroupLayout>();
            float x = body.Left + 2;
            for (int i = 0; i < shown; i++)
            {
                GroupLayout g = PlaceGroup(groups[i], levels[i], x, body, paint);
                result.Add(g);
                x = g.Rect.Right + 1;
            }
            if (shown < groups.Count)
            {
                a.Overflow.AddRange(groups.Skip(shown));
                a.OverflowButton = new SKRect(x + 2, body.Top + 3, x + OverflowWidth - 2, body.Bottom - 3);
            }
            return result;
        }

        private const float OverflowWidth = 24;

        private static RibbonItemSize SizeAt(RibbonButton button, int level)
        {
            RibbonItemSize size = button.Size;
            if (level >= 1 && size == RibbonItemSize.Large) size = RibbonItemSize.Medium;
            if (level >= 2 && size == RibbonItemSize.Medium && button.Icon != null) size = RibbonItemSize.Small;
            return size;
        }

        private float ItemWidth(RibbonItem item, int level, SKPaint paint, out RibbonItemSize size, out bool folded, out int visible)
        {
            size = RibbonItemSize.Medium;
            folded = false;
            visible = 0;
            var button = item as RibbonButton;
            if (button != null)
            {
                size = SizeAt(button, level);
                float arrow = button.HasMenu ? 12 : 0;
                if (size == RibbonItemSize.Large) return Math.Max(Style.LargeIconSize, paint.MeasureText(button.Text)) + 14;
                if (size == RibbonItemSize.Small) return Style.SmallIconSize + 8 + arrow;
                return (button.Icon != null ? Style.SmallIconSize + 6 : 2) + paint.MeasureText(button.Text) + 10 + arrow;
            }
            var gallery = item as RibbonGallery;
            if (gallery != null)
            {
                size = RibbonItemSize.Large;
                if (level >= 2 || gallery.VisibleItems <= 0)
                {
                    folded = true;
                    return Math.Max(Style.LargeIconSize, paint.MeasureText(gallery.Text)) + 14;
                }
                if (gallery.Orientation == Orientation.Vertical)
                {
                    visible = Math.Min(gallery.Items.Count, 2);   // two short items fit the height of the groups
                    return gallery.ItemWidth + 2;
                }
                if (gallery.IsList)
                {
                    // lines in columns; with less room, fewer columns
                    int rows = ListRows(gallery), columns = Math.Max(1, (Math.Min(gallery.Items.Count, gallery.VisibleItems) + rows - 1) / rows);
                    if (level == 1) columns = Math.Max(1, columns / 2);
                    visible = Math.Min(gallery.Items.Count, columns * rows);
                    return columns * gallery.ItemWidth + 18;
                }
                visible = Math.Min(gallery.Items.Count, level == 1 ? Math.Max(2, (gallery.VisibleItems + 1) / 2) : gallery.VisibleItems);
                return visible * gallery.ItemWidth + 18;
            }
            var control = item as RibbonControl;
            if (control != null)
            {
                float label = string.IsNullOrEmpty(control.Text) ? 0 : paint.MeasureText(control.Text) + 6;
                float w = control.Width;
                var desired = control.Element as IDesiredSize;
                if (w <= 0 && desired != null) w = desired.DesiredSize.Width;
                if (w <= 0) w = 120;
                return label + w + 4;
            }
            size = RibbonItemSize.Large;   // a separator takes a column
            return 9;
        }

        private static bool TakesColumn(RibbonItem item, RibbonItemSize size)
        {
            return item is RibbonSeparator || item is RibbonGallery || (item is RibbonButton && size == RibbonItemSize.Large) || RowsOf(item) == 3;
        }

        // the rows of a column an item takes, and their height
        private static int RowsOf(RibbonItem item)
        {
            var control = item as RibbonControl;
            return control != null ? control.Rows : 1;
        }

        private float RowsHeight(int rows) { return rows * Style.RowHeight + (rows - 1) * 2; }

        private float FoldedWidth(RibbonGroup group, SKPaint paint)
        {
            return Math.Max(Style.LargeIconSize, paint.MeasureText(group.Header ?? "")) + 16;
        }

        private float GroupWidth(RibbonGroup group, int level, SKPaint paint)
        {
            if (level >= 3) return FoldedWidth(group, paint);
            float width = 0, column = 0;
            int stacked = 0;
            foreach (RibbonItem item in group.Items)
            {
                if (!item.IsVisible) continue;
                RibbonItemSize size; bool folded; int visible;
                float w = ItemWidth(item, level, paint, out size, out folded, out visible);
                if (TakesColumn(item, size))
                {
                    if (stacked > 0) { width += column + 2; column = 0; stacked = 0; }
                    width += w + 2;
                }
                else
                {
                    int rows = RowsOf(item);
                    if (stacked + rows > 3) { width += column + 2; column = 0; stacked = 0; }
                    column = Math.Max(column, w);
                    stacked += rows;
                    if (stacked == 3) { width += column + 2; column = 0; stacked = 0; }
                }
            }
            if (stacked > 0) width += column + 2;
            float header = paint.MeasureText(group.Header ?? "") + 12 + (group.Launcher != null ? 16 : 0);
            return Math.Max(Math.Max(width + 10, header), group.Items.Any(i => i.IsVisible) ? 0 : 56);   // an empty group shown: room to drop in
        }

        private GroupLayout PlaceGroup(RibbonGroup group, int level, float x, SKRect body, SKPaint paint)
        {
            var g = new GroupLayout { Group = group, Folded = level >= 3 };
            float top = body.Top + 3;
            if (g.Folded)
            {
                g.Rect = new SKRect(x, body.Top, x + FoldedWidth(group, paint), body.Bottom);
                return g;
            }
            float width = GroupWidth(group, level, paint);
            g.Rect = new SKRect(x, body.Top, x + width, body.Bottom);
            float cx = x + 5, column = 0;
            var stack = new List<ItemBox>();
            Action flush = () =>
            {
                float y = top;
                foreach (ItemBox box in stack)
                {
                    float h = RowsHeight(RowsOf(box.Item));
                    box.Rect = new SKRect(cx, y, cx + column, y + h);
                    y += h + 2;
                    g.Items.Add(box);
                }
                if (stack.Count > 0) cx += column + 2;
                stack.Clear();
                column = 0;
            };
            foreach (RibbonItem item in group.Items)
            {
                if (!item.IsVisible) continue;
                RibbonItemSize size; bool folded; int visible;
                float w = ItemWidth(item, level, paint, out size, out folded, out visible);
                var box = new ItemBox { Item = item, Size = size, Folded = folded, Visible = visible };
                var columnGallery = item as RibbonGallery;
                if (columnGallery != null && !folded && columnGallery.Orientation == Orientation.Vertical && visible > 0)
                {
                    box.Column = true;
                    box.TileHeight = (ContentHeight - 2 - ColumnArrowHeight) / visible;
                }
                else if (columnGallery != null && !folded && columnGallery.IsList)
                {
                    box.Columns = Math.Max(1, (int)Math.Round((w - 18) / Math.Max(1, columnGallery.ItemWidth)));
                    box.TileHeight = (ContentHeight - 2) / ListRows(columnGallery);
                }
                if (TakesColumn(item, size))
                {
                    flush();
                    box.Rect = new SKRect(cx, top, cx + w, top + ContentHeight);
                    g.Items.Add(box);
                    cx += w + 2;
                }
                else
                {
                    if (stack.Sum(b => RowsOf(b.Item)) + RowsOf(item) > 3) flush();
                    column = Math.Max(column, w);
                    stack.Add(box);
                    if (stack.Sum(b => RowsOf(b.Item)) == 3) flush();
                }
            }
            flush();
            if (group.Launcher != null)
            {
                float s = HeaderHeight - 4;
                g.Launcher = new SKRect(g.Rect.Right - s - 3, body.Bottom - s - 3, g.Rect.Right - 3, body.Bottom - 3);
            }
            return g;
        }

        // ---------------------------------------------------------------- the children (controls in groups)

        private ItemBox BoxOf(Arrangement a, FigureElement element)
        {
            foreach (GroupLayout g in a.PopupGroups.Concat(a.Groups))
                foreach (ItemBox box in g.Items)
                {
                    var control = box.Item as RibbonControl;
                    if (control != null && control.Element == element) return box;
                }
            return null;
        }

        /// <inheritdoc/>
        protected internal override PixelRect ChildRect(FigureElement child, PixelRect rect)
        {
            Arrangement a = Arranged(rect);
            ItemBox box = BoxOf(a, child);
            if (box == null) return new PixelRect(rect.Left, rect.Left, rect.Top, rect.Top);
            var control = (RibbonControl)box.Item;
            float label = 0;
            if (!string.IsNullOrEmpty(control.Text))
                using (SKPaint paint = TextPaint(Style.TextColor)) label = paint.MeasureText(control.Text) + 6;
            return new PixelRect(box.Rect.Left + 2 + label, box.Rect.Right - 2, box.Rect.Bottom, box.Rect.Top);
        }

        /// <inheritdoc/>
        protected internal override bool ShowsChild(FigureElement child)
        {
            if (arranged == null) return false;
            ItemBox box = BoxOf(arranged, child);
            if (box == null) return false;
            // a control under an open popup (a gallery's grid over the next group) is hidden while it is open
            if (popup != PopupKind.None && !arranged.PopupGroups.Any(g => g.Items.Contains(box)) && arranged.Popup.IntersectsWith(box.Rect)) return false;
            return true;
        }

        /// <inheritdoc/>
        protected internal override PixelRect Viewport(PixelRect rect)
        {
            if (popup == PopupKind.None) return rect;
            SKRect p = Arranged(rect).Popup;
            return new PixelRect(Math.Min(rect.Left, p.Left), Math.Max(rect.Right, p.Right), Math.Max(rect.Bottom, p.Bottom), Math.Min(rect.Top, p.Top));
        }

        // ---------------------------------------------------------------- hit tests

        private Hit HitTest(Pixel pixel)
        {
            var none = new Hit { Kind = HitKind.None };
            if (Figure == null) return none;
            Arrangement a = Arranged(LastRect);
            float x = pixel.X, y = pixel.Y;
            if (popup != PopupKind.None && a.Popup.Contains(x, y))
            {
                var opened = popupOwner as RibbonGallery;
                for (int i = 0; opened != null && i < Math.Min(a.PopupTiles.Count, opened.Items.Count); i++)
                    if (a.PopupTiles[i].Contains(x, y)) return new Hit { Kind = HitKind.PopupTile, Target = popupOwner, Index = i };
                if (popup == PopupKind.Body && a.Overflow.Count > 0 && a.OverflowButton.Contains(x, y)) return new Hit { Kind = HitKind.Overflow };
                Hit inGroups = HitGroups(a.PopupGroups, x, y);
                return inGroups.Kind != HitKind.None ? inGroups : new Hit { Kind = HitKind.Background };
            }
            if (!Shown(Sk(LastRect)).Contains(x, y)) return none;   // below a minimized ribbon: what is there
            if (a.File.Contains(x, y)) return new Hit { Kind = HitKind.File };
            foreach (KeyValuePair<RibbonTab, SKRect> t in a.Tabs)
                if (t.Value.Contains(x, y)) return new Hit { Kind = HitKind.Tab, Target = t.Key };
            foreach (KeyValuePair<FigureCommand, SKRect> q in a.QuickAccess)
                if (q.Value.Contains(x, y)) return new Hit { Kind = HitKind.QuickAccess, Target = q.Key };
            if (a.Minimize.Contains(x, y)) return new Hit { Kind = HitKind.Minimize };
            if (!isMinimized && a.Overflow.Count > 0 && a.OverflowButton.Contains(x, y)) return new Hit { Kind = HitKind.Overflow };
            Hit hit = HitGroups(a.Groups, x, y);
            return hit.Kind != HitKind.None ? hit : new Hit { Kind = HitKind.Background };
        }

        private Hit HitGroups(List<GroupLayout> groups, float x, float y)
        {
            foreach (GroupLayout g in groups)
            {
                if (!g.Rect.Contains(x, y)) continue;
                if (g.Folded) return new Hit { Kind = HitKind.Folded, Target = g.Group };
                if (g.Group.Launcher != null && g.Launcher.Contains(x, y)) return new Hit { Kind = HitKind.Launcher, Target = g.Group };
                foreach (ItemBox box in g.Items)
                {
                    if (!box.Rect.Contains(x, y) || box.Item is RibbonSeparator || box.Item is RibbonControl) continue;
                    var gallery = box.Item as RibbonGallery;
                    if (gallery != null)
                    {
                        if (box.Column ? y >= box.Rect.Bottom - ColumnArrowHeight : box.Folded || x >= box.Rect.Right - 16) return new Hit { Kind = HitKind.GalleryArrow, Target = gallery };
                        int first = GalleryFirst(gallery, box.Visible);
                        for (int i = 0; i < box.Visible && first + i < gallery.Items.Count; i++)
                            if (TileRect(box, gallery, i).Contains(x, y)) return new Hit { Kind = HitKind.GalleryTile, Target = gallery, Index = first + i };
                        return new Hit { Kind = HitKind.Background };
                    }
                    var button = (RibbonButton)box.Item;
                    if (button.Kind == RibbonButtonKind.Split && InArrow(box, x, y)) return new Hit { Kind = HitKind.ItemArrow, Target = button };
                    return new Hit { Kind = HitKind.Item, Target = button };
                }
                return new Hit { Kind = HitKind.Background };
            }
            return new Hit { Kind = HitKind.None };
        }

        private bool InArrow(ItemBox box, float x, float y)
        {
            if (box.Size == RibbonItemSize.Large) return y >= box.Rect.Top + Style.LargeIconSize + 8;
            return x >= box.Rect.Right - 12;
        }

        private string TooltipAt(Pixel pixel)
        {
            if (Figure == null || !IsVisible || keyTipLevel > 0) return null;
            Hit hit = HitTest(pixel);
            switch (hit.Kind)
            {
                case HitKind.Item:
                case HitKind.ItemArrow:
                    return ((RibbonItem)hit.Target).ToolTipText;
                case HitKind.GalleryTile:
                case HitKind.PopupTile:
                    return ((RibbonGallery)hit.Target).Items[hit.Index].ToolTipText;
                case HitKind.GalleryArrow:
                    return ((RibbonGallery)hit.Target).ToolTipText;
                case HitKind.QuickAccess:
                    var command = (FigureCommand)hit.Target;
                    return string.IsNullOrEmpty(command.Shortcut) ? command.Text : command.Text + " (" + command.Shortcut + ")";
                case HitKind.Launcher:
                    return ((RibbonGroup)hit.Target).Header + "…";
                case HitKind.Folded:
                    return ((RibbonGroup)hit.Target).Header;
                case HitKind.Overflow:
                    return string.Join(", ", Arranged(LastRect).Overflow.Select(g => g.Header));
                case HitKind.Minimize:
                    return Localization.Get(isMinimized ? "Show the ribbon" : "Minimize the ribbon");
                default:
                    return null;
            }
        }

        // ---------------------------------------------------------------- input

        InputResult IActionFilter.Filter(UserInputProcessor input, IUserAction action)
        {
            if (Figure == null) return InputResult.None;
            // an open menu (the File menu, a dropdown) takes the mouse and the keys, over the ribbon too: a click
            // outside it (on File again, on a tab) closes it
            if (Figure.Elements.OfType<ContextMenu>().Any())
            {
                bool had = hover.Kind != HitKind.None;
                hover = default(Hit);
                pressed = default(Hit);
                return had ? InputResult.Redraw : InputResult.None;
            }
            if (action is IKeyboardAction) return OnKey(input, action);
            if (action is MouseLeave)
            {
                bool had = hover.Kind != HitKind.None;
                hover = default(Hit);
                return had ? InputResult.Redraw : InputResult.None;
            }
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            Pixel pixel = mouse.Pixel;
            Arranged(LastRect);
            bool inside = Shown(Sk(LastRect)).Contains(pixel.X, pixel.Y) || (popup != PopupKind.None && arranged.Popup.Contains(pixel.X, pixel.Y));
            var button = action as IMouseButtonAction;

            // what is above the ribbon has the mouse there: the panel of a color picker or a calendar opened from it, a dialog
            FigureElement under = Figure.ElementAt(pixel);
            if (under != null && under != this && under.ZIndex > ZIndex && !Holds(under))
            {
                bool changed = hover.Kind != HitKind.None;
                hover = default(Hit);
                if (button != null && button.IsPressed)
                {
                    pressed = default(Hit);
                    if (keyTipLevel > 0) SetKeyTips(0);
                    if (popup != PopupKind.None && !OpenedFromHere(under)) { ClosePopup(); changed = true; }
                }
                return changed ? InputResult.Redraw : InputResult.None;
            }

            // the controls in the groups take their own input
            if (!inside) under = null;
            if (under != null && under != this && Holds(under))
            {
                if (button != null && button.IsPressed && keyTipLevel > 0) SetKeyTips(0);
                bool had = hover.Kind != HitKind.None;
                hover = default(Hit);
                return had ? InputResult.Redraw : InputResult.None;
            }

            if (action is MouseMove)
            {
                Hit h = inside ? HitTest(pixel) : default(Hit);
                bool changed = !h.Same(hover);
                hover = h;
                if (changed) Invalidate();
                return inside ? InputResult.Consumed : InputResult.None;
            }
            if (action is MouseWheelUp || action is MouseWheelDown)
            {
                if (!inside) return InputResult.None;
                // the wheel steps through the tabs over a tab row, but not over a side panel (it may hold sliders)
                if (popup == PopupKind.None && (!IsVertical || arranged.TabRow.Contains(pixel.X, pixel.Y))) StepTab(action is MouseWheelUp ? -1 : 1);
                return InputResult.Done;
            }
            if (button == null) return InputResult.None;
            if (button.IsPressed)
            {
                if (keyTipLevel > 0) SetKeyTips(0);
                // a click outside the popup closes it, and does nothing else: outside the ribbon, or on the ribbon beside an
                // opened gallery or group (a minimized ribbon's tab row still switches tabs)
                bool outsidePopup = popup != PopupKind.None && !arranged.Popup.Contains(pixel.X, pixel.Y)
                    && (!inside || (popup != PopupKind.Body && popup != PopupKind.None));
                if (!inside || outsidePopup)
                {
                    if (popup == PopupKind.None) return InputResult.None;
                    ClosePopup();
                    return InputResult.Done;
                }
                pressed = button.Button == MouseButton.Left ? HitTest(pixel) : default(Hit);
                rightPressed = button.Button == MouseButton.Right ? HitTest(pixel) : default(Hit);
                return InputResult.Done;
            }
            if (button.Button == MouseButton.Right && rightPressed.Kind != HitKind.None)
            {
                Hit at = rightPressed;
                rightPressed = default(Hit);
                if ((at.Kind == HitKind.GalleryTile || at.Kind == HitKind.PopupTile) && HitTest(pixel).Same(at) && CanUse(at)) OpenItemMenu((RibbonGallery)at.Target, at.Index, pixel);
                return InputResult.Done;
            }
            if (pressed.Kind == HitKind.None) return inside ? InputResult.Done : InputResult.None;
            Hit released = HitTest(pixel);
            Hit was = pressed;
            pressed = default(Hit);
            if (released.Same(was)) Activate(input, was);
            return InputResult.Done;
        }

        // a panel opened by a control of the ribbon, or by one in such a panel
        private bool OpenedFromHere(FigureElement element)
        {
            for (FigureElement e = element; e != null; e = e.Opener == e ? null : e.Opener) if (Holds(e)) return true;
            return false;
        }

        // a control of a group, or one in a panel of a group, however deep
        private bool Holds(FigureElement element)
        {
            for (FigureElement e = element; e != null; e = e.Parent) if (e.Parent == this) return true;
            return false;
        }

        private void StepTab(int step)
        {
            List<int> shown = Enumerable.Range(0, Tabs.Count).Where(i => Tabs[i].IsShown).ToList();
            if (shown.Count == 0) return;
            int at = shown.IndexOf(Tabs.IndexOf(ShownSelectedTab()));
            SelectedIndex = shown[Math.Max(0, Math.Min(shown.Count - 1, at + step))];
        }

        // whether what is under the mouse takes a click: not an item that is disabled
        private static bool CanUse(Hit hit)
        {
            if (hit.Kind == HitKind.GalleryTile || hit.Kind == HitKind.PopupTile) return ((RibbonGallery)hit.Target).CanUse(hit.Index);
            var item = hit.Target as RibbonItem;
            return item == null || item.IsEnabled;
        }

        private void Activate(UserInputProcessor input, Hit hit)
        {
            arranged = null;
            if (!CanUse(hit)) return;
            switch (hit.Kind)
            {
                case HitKind.Tab:
                    var tab = (RibbonTab)hit.Target;
                    bool twice = tab == lastTabClicked && (DateTime.Now - lastTabClickTime).TotalMilliseconds < input.DoubleClickMilliseconds;
                    lastTabClicked = tab;
                    lastTabClickTime = DateTime.Now;
                    if (twice) { IsMinimized = !IsMinimized; lastTabClicked = null; return; }
                    if (isMinimized && popup == PopupKind.Body && tab == ShownSelectedTab()) { ClosePopup(); return; }
                    SelectedTab = tab;
                    if (isMinimized) { popup = PopupKind.Body; popupOwner = tab; }
                    return;
                case HitKind.File:
                    OpenApplicationMenu();
                    return;
                case HitKind.QuickAccess:
                    ((FigureCommand)hit.Target).Run();
                    return;
                case HitKind.Minimize:
                    IsMinimized = !IsMinimized;
                    return;
                case HitKind.Item:
                    var button = (RibbonButton)hit.Target;
                    if (button.Kind == RibbonButtonKind.DropDown) { OpenMenu(button); return; }
                    ClosePopup();
                    input.RunMenuAction(button.PerformClick);
                    return;
                case HitKind.ItemArrow:
                    OpenMenu((RibbonButton)hit.Target);
                    return;
                case HitKind.GalleryTile:
                    if (RunTile(input, hit)) return;
                    ((RibbonGallery)hit.Target).SelectedIndex = hit.Index;
                    if (popup != PopupKind.Group) ClosePopup();
                    return;
                case HitKind.GalleryArrow:
                    OpenGallery((RibbonGallery)hit.Target);
                    return;
                case HitKind.PopupTile:
                    if (RunTile(input, hit)) return;
                    var gallery = (RibbonGallery)hit.Target;
                    ClosePopup();
                    gallery.SelectedIndex = hit.Index;
                    return;
                case HitKind.Launcher:
                    var group = (RibbonGroup)hit.Target;
                    ClosePopup();
                    input.RunMenuAction(group.Launcher);
                    return;
                case HitKind.Overflow:
                    OpenOverflow();
                    return;
                case HitKind.Folded:
                    if (popup == PopupKind.Group && popupOwner == hit.Target) { ClosePopup(); return; }
                    popup = PopupKind.Group;
                    popupOwner = hit.Target;
                    return;
            }
        }

        private Hit rightPressed;

        // the context menu of a gallery's item; an open gallery closes with it
        private void OpenItemMenu(RibbonGallery gallery, int index, Pixel at)
        {
            List<MenuItem> items = gallery.MenuOf(gallery.Items[index]);
            if (items.Count == 0) return;
            ContextMenu menu = ContextMenu.Show(Figure, items, new SKRect(at.X, at.Y, at.X, at.Y), Dock.Bottom, MenuStyle, this);
            if (menu != null) menu.Closed += (sender, e) =>
            {
                arranged = null;   // the choice may have changed the items
                if (popup == PopupKind.Gallery) ClosePopup();
            };
        }

        // a gallery's item that is a button runs, and is not selected; false for one to choose
        private bool RunTile(UserInputProcessor input, Hit hit)
        {
            RibbonGalleryItem item = ((RibbonGallery)hit.Target).Items[hit.Index];
            if (!item.IsButton) return false;
            ClosePopup();
            input.RunMenuAction(item.PerformClick);
            return true;
        }

        private void OpenMenu(RibbonButton button)
        {
            Arrangement a = Arranged(LastRect);
            ItemBox box = a.PopupGroups.Concat(a.Groups).SelectMany(g => g.Items).FirstOrDefault(b => b.Item == button);
            if (box == null || button.Items.Count == 0) return;
            ContextMenu.Show(Figure, button.Items, box.Rect, Side == Dock.Bottom ? Dock.Top : Dock.Bottom, MenuStyle, this);
        }

        /// <summary>
        /// Opens the menu of the groups that have no room even folded (the » button at the end of the groups), if any:
        /// a choice opens its group below the ribbon.
        /// </summary>
        public void OpenOverflow()
        {
            Arrangement a = Arranged(LastRect);
            if (a.Overflow.Count == 0) return;
            var items = a.Overflow.Select(g =>
            {
                RibbonGroup group = g;
                var item = new MenuItem(group.Header ?? "", () => OpenGroup(group));
                IconSource icon = group.Icon ?? group.Items.Select(i => i.Icon).FirstOrDefault(i => i != null);
                if (icon != null) item.SetIcon(icon, MenuStyle.TextColor);
                return item;
            }).ToList();
            SKRect b = a.OverflowButton;
            if (popup == PopupKind.Group) ClosePopup();
            ContextMenu.Show(Figure, items, b, Side == Dock.Bottom ? Dock.Top : Dock.Bottom, MenuStyle, this);
        }

        private void OpenApplicationMenu()
        {
            Arrangement a = Arranged(LastRect);
            ClosePopup();
            ContextMenu.Show(Figure, ApplicationMenu, a.File, Outward(), MenuStyle, this);
        }

        // the direction away from the ribbon, toward the figure
        private Dock Outward()
        {
            switch (Side)
            {
                case Dock.Bottom: return Dock.Top;
                case Dock.Left: return Dock.Right;
                case Dock.Right: return Dock.Left;
                default: return Dock.Bottom;
            }
        }

        // the commands heard: one that can run again, or changes its text, draws the ribbon
        private readonly HashSet<FigureCommand> heard = new HashSet<FigureCommand>();

        // at each frame: the commands and items it has now
        private void HearItems()
        {
            var now = new HashSet<FigureCommand>(Commands().Where(c => c != null));
            foreach (FigureCommand c in heard) if (!now.Contains(c)) c.Changed -= OnCommandChanged;
            foreach (FigureCommand c in now) if (!heard.Contains(c)) c.Changed += OnCommandChanged;
            heard.Clear();
            heard.UnionWith(now);
            foreach (RibbonTab tab in Tabs)
                foreach (RibbonGroup group in tab.Groups)
                    foreach (RibbonItem item in group.Items)
                    {
                        item.Owner = this;
                        var gallery = item as RibbonGallery;
                        if (gallery != null) foreach (RibbonGalleryItem tile in gallery.Items) tile.Owner = this;
                    }
        }

        private void OnCommandChanged(object sender, EventArgs e)
        {
            if (Figure != null) { RedrawItems(); return; }
            // out of its figure: it hears them again when it is drawn in another
            foreach (FigureCommand c in heard) c.Changed -= OnCommandChanged;
            heard.Clear();
        }

        /// <summary>Draws the ribbon again after an item of it changed, and the popup that may show it.</summary>
        internal void RedrawItems()
        {
            arranged = null;
            Invalidate();
            if (popup != PopupKind.None) RedrawPopup();
        }

        internal IEnumerable<FigureCommand> Commands()
        {
            foreach (FigureCommand c in QuickAccess) yield return c;
            foreach (MenuItem m in ApplicationMenu) if (m.Command != null) yield return m.Command;
            foreach (RibbonTab tab in Tabs)
            {
                if (!tab.IsShown) continue;
                foreach (RibbonGroup group in tab.Groups)
                    foreach (RibbonItem item in group.Items)
                    {
                        if (item.Command != null) yield return item.Command;
                        var button = item as RibbonButton;
                        if (button != null)
                            foreach (MenuItem m in button.Items) if (m.Command != null) yield return m.Command;
                    }
            }
        }

        /// <summary>
        /// A key pressed with Alt was taken before the ribbon saw it (a shortcut of the window): the Alt let go next shows
        /// no key tips, as for any key pressed with it.
        /// </summary>
        internal void KeyTakenWithAlt() { altAlone = false; }

        private InputResult OnKey(UserInputProcessor input, IUserAction action)
        {
            var down = action as KeyDown;
            var up = action as KeyUp;
            if (up != null)
            {
                if (up.Key.Equals(Key.Alt) && altAlone)
                {
                    altAlone = false;
                    SetKeyTips(keyTipLevel > 0 ? 0 : 1);
                    return InputResult.Done;
                }
                return InputResult.None;
            }
            if (down == null) return InputResult.None;
            Key key = down.Key;
            if (key.Equals(Key.Alt)) { altAlone = true; return InputResult.None; }
            altAlone = false;

            if (keyTipLevel > 0)
            {
                if (key.Equals(Key.Escape))
                {
                    if (keyTipLevel == 2 && popup != PopupKind.None) { ClosePopup(); SetKeyTips(1); }
                    else SetKeyTips(keyTipLevel - 1);
                    return InputResult.Done;
                }
                if (key.Name.Length == 1 && char.IsLetterOrDigit(key.Name[0]))
                {
                    typed += key.Name.ToUpperInvariant();
                    List<KeyTipTarget> matches = keyTips.Where(t => t.Tip.StartsWith(typed, StringComparison.Ordinal)).ToList();
                    KeyTipTarget exact = matches.FirstOrDefault(t => t.Tip == typed);
                    if (exact != null)
                    {
                        typed = "";
                        if (!exact.Opens) SetKeyTips(0);
                        exact.Act();
                    }
                    else if (matches.Count == 0) typed = "";
                    return InputResult.Done;
                }
                SetKeyTips(0);
                return InputResult.Redraw;
            }
            if (key.Name == "F10" && input.Keys.Modifiers == Modifiers.None) { SetKeyTips(1); return InputResult.Done; }   // Shift+F10: a context menu
            if (key.Equals(Key.Escape) && popup != PopupKind.None) { ClosePopup(); return InputResult.Done; }
            if (BindsShortcuts && !key.IsModifier)
            {
                Modifiers modifiers = input.Keys.Modifiers;
                foreach (FigureCommand command in Commands())
                    if (command.Matches(key, modifiers))
                    {
                        command.Run();
                        return InputResult.Done;
                    }
            }
            return InputResult.None;
        }

        // ---------------------------------------------------------------- key tips

        private void SetKeyTips(int level)
        {
            Invalidate();   // a press elsewhere closes them, and may redraw nothing else
            keyTipLevel = Math.Max(0, Math.Min(2, level));
            typed = "";
            keyTips = new List<KeyTipTarget>();
            if (keyTipLevel == 0 || Figure == null) return;
            arranged = null;
            Arrangement a = Arranged(LastRect);
            var used = new HashSet<string>();
            if (keyTipLevel == 1)
            {
                bool up = Side == Dock.Bottom;
                if (ApplicationMenu.Count > 0) AddTip("F", ApplicationMenuText, new SKPoint(a.File.MidX, up ? a.File.Top : a.File.Bottom), OpenApplicationMenu, false, used);
                foreach (KeyValuePair<RibbonTab, SKRect> t in a.Tabs)
                {
                    RibbonTab tab = t.Key;
                    AddTip(tab.KeyTip, tab.Header, new SKPoint(t.Value.MidX, up ? t.Value.Top : t.Value.Bottom), () =>
                    {
                        SelectedTab = tab;
                        if (isMinimized) { popup = PopupKind.Body; popupOwner = tab; }
                        SetKeyTips(2);
                    }, true, used);
                }
                for (int i = 0; i < a.QuickAccess.Count && i < 9; i++)
                {
                    FigureCommand command = a.QuickAccess[i].Key;
                    SKRect q = a.QuickAccess[i].Value;
                    AddTip((i + 1).ToString(), null, new SKPoint(q.MidX, up ? q.Top : q.Bottom), () => command.Run(), false, used);
                }
                return;
            }
            List<GroupLayout> groups = popup == PopupKind.Group || popup == PopupKind.Body ? a.PopupGroups : a.Groups;
            if (popup != PopupKind.Group && a.Overflow.Count > 0)
                AddTip(null, Localization.Get("More"), new SKPoint(a.OverflowButton.MidX, a.OverflowButton.Bottom - HeaderHeight), () => OpenOverflow(), false, used);
            foreach (GroupLayout g in groups)
            {
                if (g.Folded)
                {
                    RibbonGroup group = g.Group;
                    AddTip(group.KeyTip, group.Header, new SKPoint(g.Rect.MidX, g.Rect.Bottom - HeaderHeight), () =>
                    {
                        popup = PopupKind.Group;
                        popupOwner = group;
                        SetKeyTips(2);
                    }, true, used);
                    continue;
                }
                foreach (ItemBox box in g.Items)
                {
                    RibbonItem item = box.Item;
                    if (item is RibbonSeparator || item is RibbonControl || !item.IsEnabled) continue;
                    SKPoint at = box.Size == RibbonItemSize.Large && !(item is RibbonGallery && !box.Folded)
                        ? new SKPoint(box.Rect.MidX, LargeKeyTipY(box.Rect))
                        : new SKPoint(box.Rect.Left + 9, box.Rect.Bottom - 1);
                    var button = item as RibbonButton;
                    // over the icon; with none, before the text and not over it
                    bool before = button != null && box.Size == RibbonItemSize.Medium && button.Icon == null;
                    if (before) at = new SKPoint(box.Rect.Left + 5, box.Rect.MidY);
                    var gallery = item as RibbonGallery;
                    Action act = button != null
                        ? (button.HasMenu ? (Action)(() => OpenMenu(button)) : () => { ClosePopup(); button.PerformClick(); })
                        : () => OpenGallery(gallery);
                    AddTip(item.KeyTip, item.Text, at, act, false, used, before);
                }
            }
        }

        // the middle of the key tip of a large button: between its text and the title of the group; where there is no room
        // for that (along a side, with nothing under the button), over the bottom edge
        private float LargeKeyTipY(SKRect button)
        {
            float half = (Style.FontSize + 4) / 2;
            float textBottom = button.Top + 8 + Style.LargeIconSize + Style.FontSize * 1.25f;
            return Math.Min(button.Bottom, Math.Max(textBottom, button.Bottom + 2 - 2 * half) + half);
        }

        private void AddTip(string tip, string text, SKPoint at, Action act, bool opens, HashSet<string> used, bool before = false)
        {
            if (string.IsNullOrEmpty(tip))
            {
                string letters = new string((text ?? "").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
                tip = letters.Select(c => c.ToString()).FirstOrDefault(c => !used.Contains(c));
                for (int n = 1; tip == null && n < 100; n++)
                {
                    string candidate = (letters.Length > 0 ? letters[0].ToString() : "Y") + n;
                    if (!used.Contains(candidate)) tip = candidate;
                }
            }
            tip = tip.ToUpperInvariant();
            used.Add(tip);
            keyTips.Add(new KeyTipTarget { Tip = tip, At = at, Act = () => { arranged = null; act(); }, Opens = opens, Before = before });
        }

        /// <summary>The key tips shown and where each is drawn.</summary>
        internal List<KeyValuePair<string, SKRect>> KeyTipRects()
        {
            RibbonStyle s = Style;
            float least = LastRect.Left + 1, h = s.FontSize + 4;
            using (SKPaint text = KeyTipPaint())
                return keyTips.Where(t => t.Tip.StartsWith(typed, StringComparison.Ordinal)).Select(t =>
                {
                    float w = text.MeasureText(t.Tip) + (t.Before ? 4 : 8);
                    float left = t.Before ? Math.Max(least, t.At.X - w) : t.At.X - w / 2;
                    return new KeyValuePair<string, SKRect>(t.Tip, SKRect.Create(left, t.At.Y - h / 2, w, h));
                }).ToList();
        }

        private SKPaint KeyTipPaint()
        {
            SKPaint text = TextPaint(Style.KeyTipTextColor, Style.FontSize - 1, SKTextAlign.Center);
            text.FakeBoldText = true;
            return text;
        }

        // ---------------------------------------------------------------- drawing

        private SKPaint TextPaint(Color color, float size = 0, SKTextAlign align = SKTextAlign.Left)
        {
            return ControlPainter.Text(Style.FontName, size > 0 ? size : Style.FontSize, false, color, align);
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            HearItems();
            arranged = null;
            Arrangement a = Arranged(rect);
            bool live = !options.Vector;
            RibbonStyle s = Style;
            if (IsVertical) DrawRail(canvas, a, live);
            else DrawTabRow(canvas, a, live);

            DrawGroups(canvas, a.Groups, live);
            if (!isMinimized) DrawOverflow(canvas, a, live);

            if (popup != PopupKind.None && a.Popup.Width > 0)
            {
                var shape = new SKRoundRect(a.Popup, 6);
                ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, 10, 3);
                using (SKPaint fill = ControlPainter.Fill(s.BodyColor)) canvas.DrawRoundRect(shape, fill);
                using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1)) canvas.DrawRoundRect(shape, line);
                if (popup == PopupKind.Gallery)
                {
                    var gallery = (RibbonGallery)popupOwner;
                    foreach (KeyValuePair<string, SKRect> heading in a.PopupHeadings)
                    {
                        SKRect h = heading.Value;
                        if (h.Top > a.Popup.Top + 5)
                            using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1)) canvas.DrawLine(a.Popup.Left + 1, h.Top - 2, a.Popup.Right - 1, h.Top - 2, line);
                        using (SKPaint p = TextPaint(s.TextColor))
                        {
                            p.FakeBoldText = true;
                            ControlPainter.DrawTextMiddle(canvas, Fit(heading.Key, h.Width - 12, p), h.Left + 6, h.MidY, p);
                        }
                    }
                    for (int i = 0; i < Math.Min(a.PopupTiles.Count, gallery.Items.Count); i++)
                        DrawTile(canvas, gallery, i, a.PopupTiles[i], live && hover.Kind == HitKind.PopupTile && hover.Index == i);
                }
                else
                {
                    DrawGroups(canvas, a.PopupGroups, live);
                    if (popup == PopupKind.Body) DrawOverflow(canvas, a, live);
                }
            }

            if (keyTipLevel > 0)
                using (SKPaint fill = ControlPainter.Fill(s.KeyTipColor))
                using (SKPaint text = KeyTipPaint())
                    foreach (KeyValuePair<string, SKRect> tip in KeyTipRects())
                    {
                        canvas.DrawRoundRect(new SKRoundRect(tip.Value, 3), fill);
                        ControlPainter.DrawTextMiddle(canvas, tip.Key, tip.Value.MidX, tip.Value.MidY, text);
                    }
        }

        // the tab row with the application button, the tabs, the quick access buttons and the minimize arrow, and the
        // body under it (over it along the bottom)
        private void DrawTabRow(SKCanvas canvas, Arrangement a, bool live)
        {
            RibbonStyle s = Style;
            SKRect row = a.TabRow;
            bool up = Side == Dock.Bottom;
            float tabTop = row.Top, tabBottom = row.Bottom;
            float edge = up ? tabTop : tabBottom;   // the edge between the tabs and the body

            using (SKPaint fill = ControlPainter.Fill(s.TabRowColor)) canvas.DrawRect(row, fill);
            if (!isMinimized)
                using (SKPaint fill = ControlPainter.Fill(s.BodyColor)) canvas.DrawRect(a.Body, fill);
            using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1))
            {
                canvas.DrawLine(row.Left, up ? edge - 0.5f : edge + 0.5f, row.Right, up ? edge - 0.5f : edge + 0.5f, line);
                if (!isMinimized)
                {
                    float far = up ? a.Body.Top + 0.5f : a.Body.Bottom - 0.5f;
                    canvas.DrawLine(row.Left, far, row.Right, far, line);
                }
            }

            if (ApplicationMenu.Count > 0)
            {
                bool over = live && hover.Kind == HitKind.File;
                using (SKPaint fill = ControlPainter.Fill(over ? Lighten(s.AccentColor) : s.AccentColor))
                    canvas.DrawRoundRect(new SKRoundRect(a.File, s.CornerRadius), fill);
                using (SKPaint text = TextPaint(s.AccentTextColor, 0, SKTextAlign.Center))
                    ControlPainter.DrawTextMiddle(canvas, ApplicationMenuText, a.File.MidX, a.File.MidY, text);
            }
            RibbonTab selected = ShownSelectedTab();
            foreach (KeyValuePair<RibbonTab, SKRect> t in a.Tabs)
            {
                RibbonTab tab = t.Key;
                SKRect tr = t.Value;
                bool isSelected = tab == selected && (!isMinimized || popup == PopupKind.Body);
                // the outer edge of the tab (its top, or its bottom along the bottom) and the tab joined to the body
                float outer = up ? tr.Bottom : tr.Top;
                SKRect joined = up ? new SKRect(tr.Left, edge - 1, tr.Right, tr.Bottom) : new SKRect(tr.Left, tr.Top, tr.Right, edge + 1);
                if (tab.Contextual != null)
                    using (SKPaint band = ControlPainter.Fill(tab.Contextual.Color.WithAlpha((byte)40)))
                        canvas.DrawRect(up ? new SKRect(tr.Left, edge, tr.Right, tr.Bottom + 2) : new SKRect(tr.Left, tr.Top - 2, tr.Right, edge), band);
                bool overTab = live && hover.Kind == HitKind.Tab && hover.Target == tab;
                // the outer corners are round, but under the band of a contextual group
                float round = tab.Contextual != null ? 0 : Math.Min(s.CornerRadius, tr.Width / 2);
                if (isSelected)
                {
                    using (SKPath shape = TabShape(joined, up, round))
                    using (SKPaint fill = ControlPainter.Fill(s.BodyColor)) canvas.DrawPath(shape, fill);
                    float e = up ? edge - 0.5f : edge + 0.5f, o = up ? outer - 0.5f : outer + 0.5f;
                    using (SKPath shape = TabShape(new SKRect(tr.Left + 0.5f, Math.Min(e, o), tr.Right - 0.5f, Math.Max(e, o)), up, round))
                    using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1)) canvas.DrawPath(shape, line);
                }
                else if (overTab)
                    using (SKPath shape = TabShape(up ? new SKRect(tr.Left, edge, tr.Right, tr.Bottom) : new SKRect(tr.Left, tr.Top, tr.Right, edge), up, round))
                    using (SKPaint fill = ControlPainter.Fill(s.HoverColor.A == 255 ? s.HoverColor.WithAlpha((byte)110) : s.HoverColor))
                        canvas.DrawPath(shape, fill);
                if (tab.Contextual != null)
                    using (SKPaint band = ControlPainter.Fill(tab.Contextual.Color))
                        canvas.DrawRect(up ? new SKRect(tr.Left, tr.Bottom - 1, tr.Right, tr.Bottom + 2) : new SKRect(tr.Left, tr.Top - 2, tr.Right, tr.Top + 1), band);
                Color textColor = isSelected ? (tab.Contextual != null ? tab.Contextual.Color : s.SelectedTabTextColor) : s.TabTextColor;
                using (SKPaint text = TextPaint(textColor, 0, SKTextAlign.Center))
                    ControlPainter.DrawTextMiddle(canvas, tab.Header ?? "", tr.MidX, (tabTop + tabBottom) / 2, text);
            }
            DrawQuickAccess(canvas, a, live);
            if (live && hover.Kind == HitKind.Minimize) Highlight(canvas, a.Minimize, s.HoverColor);
            // the arrow points where the body goes when it is minimized: up for a ribbon on top
            Chevron(canvas, a.Minimize.MidX, a.Minimize.MidY, up ? isMinimized : !isMinimized, s.TabTextColor);
        }

        // a tab, open at its edge with the body, with its two outer corners round
        private static SKPath TabShape(SKRect r, bool up, float round)
        {
            float e = up ? r.Top : r.Bottom, o = up ? r.Bottom : r.Top, inner = up ? o - round : o + round;
            var path = new SKPath();
            path.MoveTo(r.Left, e);
            path.LineTo(r.Left, inner);
            path.QuadTo(r.Left, o, r.Left + round, o);
            path.LineTo(r.Right - round, o);
            path.QuadTo(r.Right, o, r.Right, inner);
            path.LineTo(r.Right, e);
            return path;
        }

        private void DrawQuickAccess(SKCanvas canvas, Arrangement a, bool live)
        {
            RibbonStyle s = Style;
            foreach (KeyValuePair<FigureCommand, SKRect> q in a.QuickAccess)
            {
                FigureCommand command = q.Key;
                bool over = live && hover.Kind == HitKind.QuickAccess && hover.Target == command;
                if (over || command.IsChecked == true) Highlight(canvas, q.Value, over && pressed.Kind == HitKind.QuickAccess ? s.PressedColor : over ? s.HoverColor : s.CheckedColor);
                Color c = command.CanExecute ? s.TabTextColor : s.DisabledTextColor;
                if (command.Icon != null) command.Icon.Draw(canvas, Inset(q.Value, (q.Value.Height - s.SmallIconSize) / 2), c, command.CanExecute);
                else using (SKPaint text = TextPaint(c, s.FontSize - 1, SKTextAlign.Center)) ControlPainter.DrawTextMiddle(canvas, (command.Text ?? "?").Substring(0, 1), q.Value.MidX, q.Value.MidY, text);
            }
        }

        // the rail of a ribbon on a side: the application button, the tabs (icon over title), the quick access
        // buttons and the minimize arrow; and the panel of groups beside it
        private void DrawRail(SKCanvas canvas, Arrangement a, bool live)
        {
            RibbonStyle s = Style;
            SKRect rail = a.TabRow;
            bool left = Side == Dock.Left;
            using (SKPaint fill = ControlPainter.Fill(s.TabRowColor)) canvas.DrawRect(rail, fill);
            if (!isMinimized)
                using (SKPaint fill = ControlPainter.Fill(s.BodyColor)) canvas.DrawRect(a.Body, fill);
            using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1))
            {
                float inner = left ? rail.Right - 0.5f : rail.Left + 0.5f;
                canvas.DrawLine(inner, rail.Top, inner, rail.Bottom, line);
                if (!isMinimized)
                {
                    float far = left ? a.Body.Right - 0.5f : a.Body.Left + 0.5f;
                    canvas.DrawLine(far, rail.Top, far, rail.Bottom, line);
                }
            }
            if (ApplicationMenu.Count > 0)
            {
                bool over = live && hover.Kind == HitKind.File;
                using (SKPaint fill = ControlPainter.Fill(over ? Lighten(s.AccentColor) : s.AccentColor))
                    canvas.DrawRoundRect(new SKRoundRect(a.File, s.CornerRadius), fill);
                using (SKPaint text = TextPaint(s.AccentTextColor, 0, SKTextAlign.Center))
                    ControlPainter.DrawTextMiddle(canvas, Fit(ApplicationMenuText, a.File.Width - 6, text), a.File.MidX, a.File.MidY, text);
            }
            RibbonTab selected = ShownSelectedTab();
            foreach (KeyValuePair<RibbonTab, SKRect> t in a.Tabs)
            {
                RibbonTab tab = t.Key;
                SKRect tr = t.Value;
                bool isSelected = tab == selected && (!isMinimized || popup == PopupKind.Body);
                bool over = live && hover.Kind == HitKind.Tab && hover.Target == tab;
                if (isSelected) Highlight(canvas, tr, s.CheckedColor);
                else if (over) Highlight(canvas, tr, s.HoverColor);
                Color mark = tab.Contextual != null ? tab.Contextual.Color : s.AccentColor;
                if (isSelected || tab.Contextual != null)
                    using (SKPaint bar = ControlPainter.Fill(isSelected ? mark : mark.WithAlpha((byte)120)))
                    {
                        // a bar on the edge toward the panel
                        float x0 = left ? tr.Right - 3 : tr.Left;
                        canvas.DrawRoundRect(new SKRoundRect(new SKRect(x0, tr.Top + 6, x0 + 3, tr.Bottom - 6), 1.5f), bar);
                    }
                Color textColor = isSelected ? (tab.Contextual != null ? tab.Contextual.Color : s.SelectedTabTextColor) : s.TabTextColor;
                float L = RailIconSize;
                if (tab.Icon != null)
                {
                    tab.Icon.Draw(canvas, new SKRect(tr.MidX - L / 2, tr.Top + 6, tr.MidX + L / 2, tr.Top + 6 + L), textColor);
                    using (SKPaint text = TextPaint(textColor, s.FontSize - 1.5f, SKTextAlign.Center))
                        canvas.DrawText(Fit(tab.Header ?? "", tr.Width - 6, text), tr.MidX, tr.Bottom - 7, text);
                }
                else
                    using (SKPaint text = TextPaint(textColor, s.FontSize - 1, SKTextAlign.Center))
                        ControlPainter.DrawTextMiddle(canvas, Fit(tab.Header ?? "", tr.Width - 6, text), tr.MidX, tr.MidY, text);
            }
            DrawQuickAccess(canvas, a, live);
            if (live && hover.Kind == HitKind.Minimize) Highlight(canvas, a.Minimize, s.HoverColor);
            // the arrow points where the panel goes when it is minimized
            SideChevron(canvas, a.Minimize.MidX, a.Minimize.MidY, left != isMinimized, s.TabTextColor);
        }

        private float RailIconSize { get { return Math.Min(24, Style.LargeIconSize); } }

        private static void SideChevron(SKCanvas canvas, float cx, float cy, bool pointsLeft, Color color)
        {
            using (SKPaint line = ControlPainter.Stroke(color, 1.4f))
            using (var path = new SKPath())
            {
                float d = pointsLeft ? 2 : -2;
                path.MoveTo(cx + d, cy - 4);
                path.LineTo(cx - d, cy);
                path.LineTo(cx + d, cy + 4);
                line.StrokeCap = SKStrokeCap.Round;
                line.StrokeJoin = SKStrokeJoin.Round;
                canvas.DrawPath(path, line);
            }
        }

        private static Color Lighten(Color c)
        {
            return new Color((byte)(c.R + (255 - c.R) / 6), (byte)(c.G + (255 - c.G) / 6), (byte)(c.B + (255 - c.B) / 6), c.A);
        }

        private static SKRect Inset(SKRect r, float d) { return new SKRect(r.Left + d, r.Top + d, r.Right - d, r.Bottom - d); }

        private void Highlight(SKCanvas canvas, SKRect rect, Color color)
        {
            using (SKPaint fill = ControlPainter.Fill(color)) canvas.DrawRoundRect(new SKRoundRect(rect, Style.CornerRadius), fill);
        }

        // the » button of the groups with no room
        private void DrawOverflow(SKCanvas canvas, Arrangement a, bool live)
        {
            if (a.Overflow.Count == 0) return;
            SKRect b = a.OverflowButton;
            bool over = live && hover.Kind == HitKind.Overflow;
            if (over) Highlight(canvas, b, pressed.Kind == HitKind.Overflow ? Style.PressedColor : Style.HoverColor);
            using (SKPaint line = ControlPainter.Stroke(Style.TextColor, 1.4f))
            using (var path = new SKPath())
            {
                line.StrokeCap = SKStrokeCap.Round;
                line.StrokeJoin = SKStrokeJoin.Round;
                float cx = b.MidX, cy = b.MidY;
                for (int k = 0; k < 2; k++)
                {
                    float x0 = cx - 4 + 4 * k;
                    path.MoveTo(x0, cy - 4);
                    path.LineTo(x0 + 3.5f, cy);
                    path.LineTo(x0, cy + 4);
                }
                canvas.DrawPath(path, line);
            }
        }

        private static void Chevron(SKCanvas canvas, float cx, float cy, bool up, Color color)
        {
            using (SKPaint line = ControlPainter.Stroke(color, 1.4f))
            using (var path = new SKPath())
            {
                float d = up ? -2 : 2;
                path.MoveTo(cx - 4, cy - d);
                path.LineTo(cx, cy + d);
                path.LineTo(cx + 4, cy - d);
                line.StrokeCap = SKStrokeCap.Round;
                line.StrokeJoin = SKStrokeJoin.Round;
                canvas.DrawPath(path, line);
            }
        }

        private static void Arrow(SKCanvas canvas, float cx, float cy, Color color)
        {
            using (SKPaint fill = ControlPainter.Fill(color))
            using (var path = new SKPath())
            {
                path.MoveTo(cx - 3, cy - 1.5f);
                path.LineTo(cx + 3, cy - 1.5f);
                path.LineTo(cx, cy + 1.5f);
                path.Close();
                canvas.DrawPath(path, fill);
            }
        }

        private void DrawGroups(SKCanvas canvas, List<GroupLayout> groups, bool live)
        {
            if (IsVertical) { DrawSideGroups(canvas, groups, live); return; }
            RibbonStyle s = Style;
            foreach (GroupLayout g in groups)
            {
                SKRect gr = g.Rect;
                using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1))
                    canvas.DrawLine(gr.Right + 0.5f, gr.Top + 4, gr.Right + 0.5f, gr.Bottom - 4, line);
                if (g.Folded)
                {
                    bool open = popup == PopupKind.Group && popupOwner == g.Group;
                    bool over = live && hover.Kind == HitKind.Folded && hover.Target == g.Group;
                    var face = new SKRect(gr.Left + 2, gr.Top + 3, gr.Right - 2, gr.Bottom - 3);
                    if (open || over) Highlight(canvas, face, open ? s.PressedColor : s.HoverColor);
                    IconSource icon = g.Group.Icon ?? g.Group.Items.Select(i => i.Icon).FirstOrDefault(i => i != null);
                    float L = s.LargeIconSize;
                    if (icon != null) icon.Draw(canvas, new SKRect(face.MidX - L / 2, face.Top + 6, face.MidX + L / 2, face.Top + 6 + L), s.TextColor);
                    using (SKPaint text = TextPaint(s.TextColor, 0, SKTextAlign.Center))
                        canvas.DrawText(g.Group.Header ?? "", face.MidX, face.Top + 10 + L + s.FontSize, text);
                    Arrow(canvas, face.MidX, face.Top + 18 + L + s.FontSize, s.TextColor);
                    continue;
                }
                foreach (ItemBox box in g.Items) DrawItem(canvas, box, live);
                using (SKPaint text = TextPaint(s.GroupHeaderColor, s.FontSize - 1, SKTextAlign.Center))
                    ControlPainter.DrawTextMiddle(canvas, g.Group.Header ?? "", (gr.Left + (g.Group.Launcher != null ? gr.Right - 14 : gr.Right)) / 2, gr.Bottom - HeaderHeight / 2 - 2, text);
                if (g.Group.Launcher != null) DrawLauncher(canvas, g, live);
            }
        }

        private void DrawLauncher(SKCanvas canvas, GroupLayout g, bool live)
        {
            RibbonStyle s = Style;
            SKRect l = g.Launcher;
            if (live && hover.Kind == HitKind.Launcher && hover.Target == g.Group) Highlight(canvas, l, s.HoverColor);
            using (SKPaint line = ControlPainter.Stroke(s.GroupHeaderColor, 1))
            {
                float m = 3.5f;
                canvas.DrawLine(l.Left + m, l.Top + m, l.Right - m, l.Top + m, line);
                canvas.DrawLine(l.Left + m, l.Top + m, l.Left + m, l.Bottom - m, line);
                canvas.DrawLine(l.MidX - 1, l.MidY - 1, l.Right - m, l.Bottom - m, line);
                canvas.DrawLine(l.Right - m - 3, l.Bottom - m, l.Right - m, l.Bottom - m, line);
                canvas.DrawLine(l.Right - m, l.Bottom - m - 3, l.Right - m, l.Bottom - m, line);
            }
        }

        // the groups of a side panel: a header on top of each (or the folded group's whole row), a line under it
        private void DrawSideGroups(SKCanvas canvas, List<GroupLayout> groups, bool live)
        {
            RibbonStyle s = Style;
            foreach (GroupLayout g in groups)
            {
                SKRect gr = g.Rect;
                using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1))
                    canvas.DrawLine(gr.Left + 6, gr.Bottom + 0.5f, gr.Right - 6, gr.Bottom + 0.5f, line);
                if (g.Folded)
                {
                    bool open = popup == PopupKind.Group && popupOwner == g.Group;
                    bool over = live && hover.Kind == HitKind.Folded && hover.Target == g.Group;
                    var face = new SKRect(gr.Left + 3, gr.Top + 3, gr.Right - 3, gr.Bottom - 3);
                    if (open || over) Highlight(canvas, face, open ? s.PressedColor : s.HoverColor);
                    IconSource icon = g.Group.Icon ?? g.Group.Items.Select(i => i.Icon).FirstOrDefault(i => i != null);
                    float S = s.SmallIconSize, x = face.Left + 6;
                    if (icon != null) { icon.Draw(canvas, new SKRect(x, face.MidY - S / 2, x + S, face.MidY + S / 2), s.TextColor); x += S + 6; }
                    using (SKPaint text = TextPaint(s.TextColor)) ControlPainter.DrawTextMiddle(canvas, g.Group.Header ?? "", x, face.MidY, text);
                    SideChevron(canvas, face.Right - 9, face.MidY, Side == Dock.Right, s.TextColor);
                    continue;
                }
                using (SKPaint text = TextPaint(s.GroupHeaderColor, s.FontSize - 1))
                    ControlPainter.DrawTextMiddle(canvas, g.Group.Header ?? "", gr.Left + 7, gr.Top + HeaderHeight / 2 + 1, text);
                foreach (ItemBox box in g.Items) DrawItem(canvas, box, live);
                if (g.Group.Launcher != null) DrawLauncher(canvas, g, live);
            }
        }

        private void DrawItem(SKCanvas canvas, ItemBox box, bool live)
        {
            RibbonStyle s = Style;
            SKRect br = box.Rect;
            RibbonItem item = box.Item;
            Color text = item.IsEnabled ? s.TextColor : s.DisabledTextColor;
            if (item is RibbonSeparator)
            {
                using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1))
                {
                    if (br.Width > br.Height) canvas.DrawLine(br.Left + 2, br.MidY, br.Right - 2, br.MidY, line);   // in a side panel
                    else canvas.DrawLine(br.MidX, br.Top + 2, br.MidX, br.Bottom - 2, line);
                }
                return;
            }
            var control = item as RibbonControl;
            if (control != null)
            {
                if (!string.IsNullOrEmpty(control.Text))
                    using (SKPaint p = TextPaint(text)) ControlPainter.DrawTextMiddle(canvas, control.Text, br.Left + 2, br.MidY, p);
                return;
            }
            var gallery = item as RibbonGallery;
            if (gallery != null && box.Column)
            {
                using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1)) canvas.DrawRoundRect(new SKRoundRect(br, s.CornerRadius), line);
                int first = GalleryFirst(gallery, box.Visible);
                for (int i = 0; i < box.Visible && first + i < gallery.Items.Count; i++)
                {
                    SKRect tile = TileRect(box, gallery, i);
                    DrawTile(canvas, gallery, first + i, tile, live && hover.Kind == HitKind.GalleryTile && hover.Target == gallery && hover.Index == first + i);
                }
                var arrow = new SKRect(br.Left + 1, br.Bottom - ColumnArrowHeight, br.Right - 1, br.Bottom - 1);
                if (live && gallery.IsEnabled && hover.Kind == HitKind.GalleryArrow && hover.Target == gallery) Highlight(canvas, arrow, s.HoverColor);
                using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1)) canvas.DrawLine(arrow.Left + 2, arrow.Top, arrow.Right - 2, arrow.Top, line);
                Arrow(canvas, arrow.MidX, arrow.MidY, text);
                return;
            }
            if (gallery != null && !box.Folded)
            {
                using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1)) canvas.DrawRoundRect(new SKRoundRect(br, s.CornerRadius), line);
                int first = GalleryFirst(gallery, box.Visible);
                for (int i = 0; i < box.Visible && first + i < gallery.Items.Count; i++)
                {
                    SKRect tile = TileRect(box, gallery, i);
                    DrawTile(canvas, gallery, first + i, tile, live && hover.Kind == HitKind.GalleryTile && hover.Target == gallery && hover.Index == first + i);
                }
                var arrow = new SKRect(br.Right - 16, br.Top + 1, br.Right - 1, br.Bottom - 1);
                if (live && gallery.IsEnabled && hover.Kind == HitKind.GalleryArrow && hover.Target == gallery) Highlight(canvas, arrow, s.HoverColor);
                using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1)) canvas.DrawLine(arrow.Left, arrow.Top + 2, arrow.Left, arrow.Bottom - 2, line);
                Arrow(canvas, arrow.MidX, arrow.Bottom - 10, text);
                return;
            }

            var button = item as RibbonButton;
            bool over = live && hover.Target == item && (hover.Kind == HitKind.Item || hover.Kind == HitKind.ItemArrow || hover.Kind == HitKind.GalleryArrow);
            bool down = over && pressed.Target == item;
            bool isChecked = button != null && button.IsToggle && button.IsChecked;
            if (item.IsEnabled)
            {
                if (down) Highlight(canvas, br, s.PressedColor);
                else if (isChecked)
                {
                    bool tints = s.HoverColor.A < 255;   // a translucent hover color goes over the checked one
                    Highlight(canvas, br, over && !tints ? s.PressedColor : s.CheckedColor);
                    if (over && tints) Highlight(canvas, br, s.HoverColor);
                }
                else if (over) Highlight(canvas, br, s.HoverColor);
                if (over && button != null && button.Kind == RibbonButtonKind.Split)
                    using (SKPaint line = ControlPainter.Stroke(s.PressedColor, 1))
                    {
                        if (box.Size == RibbonItemSize.Large) { float y = br.Top + s.LargeIconSize + 8; canvas.DrawLine(br.Left + 2, y, br.Right - 2, y, line); }
                        else canvas.DrawLine(br.Right - 12, br.Top + 2, br.Right - 12, br.Bottom - 2, line);
                    }
            }
            bool hasArrow = button != null ? button.HasMenu : box.Folded;
            IconSource icon = item.Icon;
            float L = s.LargeIconSize, S = s.SmallIconSize;
            if (box.Size == RibbonItemSize.Large)
            {
                if (icon != null) icon.Draw(canvas, new SKRect(br.MidX - L / 2, br.Top + 4, br.MidX + L / 2, br.Top + 4 + L), text, item.IsEnabled);
                using (SKPaint p = TextPaint(text, 0, SKTextAlign.Center))
                    canvas.DrawText(item.Text, br.MidX, br.Top + 8 + L + s.FontSize, p);
                if (hasArrow) Arrow(canvas, br.MidX, br.Top + 16 + L + s.FontSize, text);
                return;
            }
            float x = br.Left + 4;
            if (icon != null)
            {
                icon.Draw(canvas, new SKRect(x, br.MidY - S / 2, x + S, br.MidY + S / 2), text, item.IsEnabled);
                x += S + 4;
            }
            if (box.Size == RibbonItemSize.Medium)
                using (SKPaint p = TextPaint(text))
                {
                    float tx = x + (icon != null ? 0 : 2);
                    ControlPainter.DrawTextMiddle(canvas, Fit(item.Text ?? "", br.Right - tx - (hasArrow ? 12 : 4), p), tx, br.MidY, p);
                }
            if (hasArrow) Arrow(canvas, br.Right - 6, br.MidY, text);
        }

        // the first item the row in the ribbon shows: the row of `visible` items that holds the selected one, so the
        // choice stays in sight when the grid closes
        private static int GalleryFirst(RibbonGallery gallery, int visible)
        {
            int selected = gallery.SelectedIndex, count = gallery.Items.Count;
            if (visible <= 0 || selected < visible || count <= visible) return 0;
            return Math.Max(0, Math.Min(count - visible, selected / visible * visible));
        }

        private void DrawTile(SKCanvas canvas, RibbonGallery gallery, int index, SKRect tile, bool over)
        {
            RibbonStyle s = Style;
            RibbonGalleryItem item = gallery.Items[index];
            bool enabled = gallery.CanUse(index);
            Color ink = enabled ? s.TextColor : s.DisabledTextColor;
            var face = Inset(tile, 1.5f);
            if (index == gallery.SelectedIndex)
            {
                Highlight(canvas, face, s.CheckedColor);
                using (SKPaint line = ControlPainter.Stroke(s.AccentColor, 1)) canvas.DrawRoundRect(new SKRoundRect(face, s.CornerRadius), line);
            }
            else if (over && enabled) Highlight(canvas, face, s.HoverColor);
            if (gallery.IsList)
            {
                float side = Math.Min(s.SmallIconSize, face.Height - 2), x = face.Left + 4;
                if (item.Icon != null || item.Draw != null)
                {
                    DrawPicture(canvas, item, SKRect.Create(x, face.MidY - side / 2, side, side), ink, enabled);
                    x += side + 6;
                }
                using (SKPaint p = TextPaint(ink)) ControlPainter.DrawTextMiddle(canvas, Fit(item.Text ?? "", face.Right - 4 - x, p), x, face.MidY, p);
                return;
            }
            float captionH = s.FontSize + 4;
            var picture = new SKRect(face.Left + 5, face.Top + 4, face.Right - 5, face.Bottom - captionH - 2);
            DrawPicture(canvas, item, picture, ink, enabled);
            using (SKPaint p = TextPaint(ink, s.FontSize - 1.5f, SKTextAlign.Center))
                canvas.DrawText(Fit(item.Text ?? "", face.Width - 4, p), face.MidX, face.Bottom - 5, p);
        }

        private static void DrawPicture(SKCanvas canvas, RibbonGalleryItem item, SKRect picture, Color ink, bool enabled)
        {
            if (item.Icon != null) item.Icon.Draw(canvas, picture, ink, enabled);
            else if (item.Draw != null && !enabled)
            {
                // what code draws has any colors: it is drawn apart, and shown in the grays of a disabled icon
                const int scale = 2;
                int w = (int)Math.Ceiling(picture.Width * scale), h = (int)Math.Ceiling(picture.Height * scale);
                if (w <= 0 || h <= 0) return;
                using (SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul)))
                {
                    surface.Canvas.Clear(SKColors.Transparent);
                    surface.Canvas.Scale(scale);
                    surface.Canvas.Translate(-picture.Left, -picture.Top);
                    item.Draw(surface.Canvas, picture);
                    using (SKImage own = surface.Snapshot())
                    using (SKImage gray = IconSource.Disabled(own, IconSource.DisabledBlack(ink)))
                    using (var paint = new SKPaint { FilterQuality = SKFilterQuality.Medium })
                        canvas.DrawImage(gray, picture, paint);
                }
            }
            else if (item.Draw != null)
            {
                canvas.Save();
                canvas.ClipRect(picture);
                item.Draw(canvas, picture);
                canvas.Restore();
            }
        }

        private static string Fit(string text, float width, SKPaint paint)
        {
            if (paint.MeasureText(text) <= width) return text;
            while (text.Length > 1 && paint.MeasureText(text + "…") > width) text = text.Substring(0, text.Length - 1);
            return text + "…";
        }
    }
}
