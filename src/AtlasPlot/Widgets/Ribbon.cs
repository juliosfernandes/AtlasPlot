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

namespace AtlasPlot.Widgets
{
    /// <summary>
    /// Office's ribbon, drawn in the figure: tabs of groups of buttons, galleries and controls. Dock it along the top
    /// (<c>figure.Add(ribbon, DockPlacement.Top)</c>) so the axes take the rest. When the figure is narrow its groups
    /// shrink, large buttons first, then fold into one button each that opens the group below. A double click on a
    /// tab (or the arrow at the right) minimizes it to its tabs. Alt shows key tips; the shortcuts of its commands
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
        public RibbonStyle Style { get; set; } = RibbonStyle.Light();

        /// <summary>The look of the drop-down menus and the application menu.</summary>
        public MenuStyle MenuStyle { get; set; } = MenuStyle.Light();

        /// <summary>The text of the application button at the left of the tabs.</summary>
        public string ApplicationMenuText { get; set; } = "File";

        /// <summary>The menu the application button opens; empty for no application button.</summary>
        public List<FigureMenuItem> ApplicationMenu { get; } = new List<FigureMenuItem>();

        /// <summary>Commands shown as small buttons at the right of the tabs, always at hand (Office's quick access toolbar).</summary>
        public List<FigureCommand> QuickAccess { get; } = new List<FigureCommand>();

        /// <summary>Whether the shortcuts of the commands in the ribbon run them (default true).</summary>
        public bool BindsShortcuts { get; set; } = true;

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
                EventHandler handler = SelectionChanged;
                if (handler != null) handler(this, EventArgs.Empty);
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
                EventHandler handler = MinimizedChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        /// <summary>Whether the key tips show (Alt or F10 shows them; Esc or a click hides them).</summary>
        public bool ShowKeyTips
        {
            get { return keyTipLevel > 0; }
            set { SetKeyTips(value ? 1 : 0); }
        }

        /// <summary>Height of the content under the tabs.</summary>
        public float BodyHeight { get { return 3 + ContentHeight + 2 + HeaderHeight + 2; } }

        private float ContentHeight { get { return 3 * Style.RowHeight + 4; } }

        private float HeaderHeight { get { return Style.FontSize + 6; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get { return new ScottPlot.PixelSize(600, Style.TabHeight + (isMinimized ? 1 : BodyHeight + 1)); }
        }

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return popup != PopupKind.None ? 900 : 100; } }

        /// <inheritdoc/>
        protected internal override float InkOverflow
        {
            get
            {
                if (popup == PopupKind.None || Figure == null) return 0;
                // read before the ribbon is drawn: the popup reaches below its rectangle
                return Math.Max(0, Arranged(LastRect).Popup.Bottom - LastRect.Bottom) + 16;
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
        }

        /// <summary>Opens the grid of all the items of <paramref name="gallery"/>, as its arrow does.</summary>
        public void OpenGallery(RibbonGallery gallery)
        {
            if (gallery == null) return;
            popup = PopupKind.Gallery;
            popupOwner = gallery;
            arranged = null;
        }

        /// <summary>Closes the open popup (a folded group, a gallery, a minimized ribbon's tab), if any.</summary>
        public void ClosePopup()
        {
            popup = PopupKind.None;
            popupOwner = null;
            arranged = null;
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
            var a = new Arrangement { Bounds = bounds };
            SKRect r = Sk(bounds);
            float tabBottom = r.Top + Style.TabHeight;
            float x = r.Left + 4;
            if (ApplicationMenu.Count > 0)
            {
                float w = paint.MeasureText(ApplicationMenuText) + 24;
                a.File = new SKRect(x, r.Top + 2, x + w, tabBottom);
                x += w + 4;
            }
            foreach (RibbonTab tab in Tabs)
            {
                if (!tab.IsShown) continue;
                float w = paint.MeasureText(tab.Header ?? "") + 22;
                a.Tabs.Add(new KeyValuePair<RibbonTab, SKRect>(tab, new SKRect(x, r.Top + 2, x + w, tabBottom + 1)));
                x += w + 2;
            }
            float right = r.Right - 4;
            float s = Style.TabHeight - 6;
            a.Minimize = new SKRect(right - s, r.Top + 3, right, r.Top + 3 + s);
            right -= s + 6;
            for (int i = QuickAccess.Count - 1; i >= 0; i--)
            {
                a.QuickAccess.Insert(0, new KeyValuePair<FigureCommand, SKRect>(QuickAccess[i], new SKRect(right - s, r.Top + 3, right, r.Top + 3 + s)));
                right -= s + 2;
            }

            RibbonTab selected = ShownSelectedTab();
            if (!isMinimized && selected != null)
                a.Groups = LayoutGroups(selected, new SKRect(r.Left, tabBottom, r.Right, tabBottom + BodyHeight), paint, a);

            // the popup under the ribbon or the item it opens from; a minimized ribbon is only its tab row, whatever
            // height it was given
            float bottom = ShownBottom(r);
            if (popup == PopupKind.Body && selected != null)
            {
                a.Popup = new SKRect(r.Left, bottom, r.Right, bottom + BodyHeight);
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
                a.Popup = new SKRect(left, bottom, left + width, bottom + BodyHeight);
                a.PopupGroups = new List<GroupLayout> { PlaceGroup(group, 0, left, a.Popup, paint) };
            }
            else if (popup == PopupKind.Gallery)
            {
                var gallery = (RibbonGallery)popupOwner;
                ItemBox box = a.Groups.SelectMany(g => g.Items).FirstOrDefault(b => b.Item == gallery);
                float tileH = ContentHeight;
                int columns = Math.Max(1, gallery.PopupColumns);
                int rows = Math.Max(1, (gallery.Items.Count + columns - 1) / columns);
                float width = columns * gallery.ItemWidth + 8, height = rows * tileH + 8;
                float left = box != null ? box.Rect.Left : r.Left, top = box != null ? box.Rect.Top : r.Bottom;
                left = Math.Max(r.Left, Math.Min(left, r.Right - width));
                a.Popup = new SKRect(left, top, left + width, top + height);
                for (int i = 0; i < gallery.Items.Count; i++)
                {
                    float tx = left + 4 + (i % columns) * gallery.ItemWidth, ty = top + 4 + (i / columns) * tileH;
                    a.PopupTiles.Add(new SKRect(tx, ty, tx + gallery.ItemWidth, ty + tileH));
                }
            }
            return a;
        }

        // the bottom of what is drawn: the tab row of a minimized ribbon, else the whole rectangle
        private float ShownBottom(SKRect r)
        {
            return isMinimized ? Math.Min(r.Bottom, r.Top + Style.TabHeight + 1) : r.Bottom;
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
            List<RibbonGroup> groups = tab.Groups.Where(g => g.Items.Any(i => i.IsVisible)).ToList();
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
            return item is RibbonSeparator || item is RibbonGallery || (item is RibbonButton && size == RibbonItemSize.Large);
        }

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
                    column = Math.Max(column, w);
                    if (++stacked == 3) { width += column + 2; column = 0; stacked = 0; }
                }
            }
            if (stacked > 0) width += column + 2;
            float header = paint.MeasureText(group.Header ?? "") + 12 + (group.Launcher != null ? 16 : 0);
            return Math.Max(width + 10, header);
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
                for (int i = 0; i < stack.Count; i++)
                {
                    float y = top + i * (Style.RowHeight + 2);
                    stack[i].Rect = new SKRect(cx, y, cx + column, y + Style.RowHeight);
                    g.Items.Add(stack[i]);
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
                if (TakesColumn(item, size))
                {
                    flush();
                    box.Rect = new SKRect(cx, top, cx + w, top + ContentHeight);
                    g.Items.Add(box);
                    cx += w + 2;
                }
                else
                {
                    column = Math.Max(column, w);
                    stack.Add(box);
                    if (stack.Count == 3) flush();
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
            return arranged != null && BoxOf(arranged, child) != null;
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
                for (int i = 0; i < a.PopupTiles.Count; i++)
                    if (a.PopupTiles[i].Contains(x, y)) return new Hit { Kind = HitKind.PopupTile, Target = popupOwner, Index = i };
                if (popup == PopupKind.Body && a.Overflow.Count > 0 && a.OverflowButton.Contains(x, y)) return new Hit { Kind = HitKind.Overflow };
                Hit inGroups = HitGroups(a.PopupGroups, x, y);
                return inGroups.Kind != HitKind.None ? inGroups : new Hit { Kind = HitKind.Background };
            }
            if (!LastRect.Contains(pixel) || y > ShownBottom(Sk(LastRect))) return none;   // below a minimized ribbon: what is there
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
                        if (box.Folded || x >= box.Rect.Right - 16) return new Hit { Kind = HitKind.GalleryArrow, Target = gallery };
                        int i = (int)((x - box.Rect.Left - 1) / gallery.ItemWidth), first = GalleryFirst(gallery, box.Visible);
                        return i < box.Visible && first + i < gallery.Items.Count
                            ? new Hit { Kind = HitKind.GalleryTile, Target = gallery, Index = first + i } : new Hit { Kind = HitKind.Background };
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
                    return ((RibbonGallery)hit.Target).Items[hit.Index].Text;
                case HitKind.GalleryArrow:
                    return ((RibbonGallery)hit.Target).ToolTipText;
                case HitKind.PopupTile:
                    return null;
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
                    return isMinimized ? "Show the ribbon" : "Minimize the ribbon";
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
            if (Figure.Elements.OfType<PopupMenu>().Any())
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
            bool inside = (LastRect.Contains(pixel) && pixel.Y <= ShownBottom(Sk(LastRect))) || (popup != PopupKind.None && arranged.Popup.Contains(pixel.X, pixel.Y));
            var button = action as IMouseButtonAction;

            // the controls in the groups take their own input
            FigureElement under = inside ? Figure.ElementAt(pixel) : null;
            if (under != null && under != this && Children.Contains(under))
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
                if (!inside) return changed ? InputResult.Redraw : InputResult.None;
                return changed ? InputResult.Done : InputResult.Consumed;
            }
            if (action is MouseWheelUp || action is MouseWheelDown)
            {
                if (!inside) return InputResult.None;
                if (popup == PopupKind.None) StepTab(action is MouseWheelUp ? -1 : 1);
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
                return InputResult.Done;
            }
            if (pressed.Kind == HitKind.None) return inside ? InputResult.Done : InputResult.None;
            Hit released = HitTest(pixel);
            Hit was = pressed;
            pressed = default(Hit);
            if (released.Same(was)) Activate(input, was);
            return InputResult.Done;
        }

        private void StepTab(int step)
        {
            List<int> shown = Enumerable.Range(0, Tabs.Count).Where(i => Tabs[i].IsShown).ToList();
            if (shown.Count == 0) return;
            int at = shown.IndexOf(Tabs.IndexOf(ShownSelectedTab()));
            SelectedIndex = shown[Math.Max(0, Math.Min(shown.Count - 1, at + step))];
        }

        private void Activate(UserInputProcessor input, Hit hit)
        {
            arranged = null;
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
                    ((RibbonGallery)hit.Target).SelectedIndex = hit.Index;
                    if (popup != PopupKind.Group) ClosePopup();
                    return;
                case HitKind.GalleryArrow:
                    popup = PopupKind.Gallery;
                    popupOwner = hit.Target;
                    return;
                case HitKind.PopupTile:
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

        private void OpenMenu(RibbonButton button)
        {
            Arrangement a = Arranged(LastRect);
            ItemBox box = a.PopupGroups.Concat(a.Groups).SelectMany(g => g.Items).FirstOrDefault(b => b.Item == button);
            if (box == null || button.Items.Count == 0) return;
            PopupMenu.Show(Figure, button.Items, new Pixel(box.Rect.Left, box.Rect.Bottom + 1), MenuStyle, this);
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
                var item = new FigureMenuItem(group.Header ?? "", () => OpenGroup(group));
                IconSource icon = group.Icon ?? group.Items.Select(i => i.Icon).FirstOrDefault(i => i != null);
                if (icon != null) item.SetIcon(icon, MenuStyle.TextColor);
                return item;
            }).ToList();
            SKRect b = a.OverflowButton;
            if (popup == PopupKind.Group) ClosePopup();
            PopupMenu.Show(Figure, items, new Pixel(b.Left, b.Bottom + 1), MenuStyle, this);
        }

        private void OpenApplicationMenu()
        {
            Arrangement a = Arranged(LastRect);
            ClosePopup();
            PopupMenu.Show(Figure, ApplicationMenu, new Pixel(a.File.Left, a.File.Bottom + 1), MenuStyle, this);
        }

        private IEnumerable<FigureCommand> Commands()
        {
            foreach (FigureCommand c in QuickAccess) yield return c;
            foreach (FigureMenuItem m in ApplicationMenu) if (m.Command != null) yield return m.Command;
            foreach (RibbonTab tab in Tabs)
            {
                if (!tab.IsShown) continue;
                foreach (RibbonGroup group in tab.Groups)
                    foreach (RibbonItem item in group.Items)
                    {
                        if (item.Command != null) yield return item.Command;
                        var button = item as RibbonButton;
                        if (button != null)
                            foreach (FigureMenuItem m in button.Items) if (m.Command != null) yield return m.Command;
                    }
            }
        }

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
            if (key.Name == "F10") { SetKeyTips(1); return InputResult.Done; }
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
            keyTipLevel = Math.Max(0, Math.Min(2, level));
            typed = "";
            keyTips = new List<KeyTipTarget>();
            if (keyTipLevel == 0 || Figure == null) return;
            arranged = null;
            Arrangement a = Arranged(LastRect);
            var used = new HashSet<string>();
            if (keyTipLevel == 1)
            {
                if (ApplicationMenu.Count > 0) AddTip("F", ApplicationMenuText, new SKPoint(a.File.MidX, a.File.Bottom), OpenApplicationMenu, false, used);
                foreach (KeyValuePair<RibbonTab, SKRect> t in a.Tabs)
                {
                    RibbonTab tab = t.Key;
                    AddTip(tab.KeyTip, tab.Header, new SKPoint(t.Value.MidX, t.Value.Bottom), () =>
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
                    AddTip((i + 1).ToString(), null, new SKPoint(q.MidX, q.Bottom), () => command.Run(), false, used);
                }
                return;
            }
            List<GroupLayout> groups = popup == PopupKind.Group || popup == PopupKind.Body ? a.PopupGroups : a.Groups;
            if (popup != PopupKind.Group && a.Overflow.Count > 0)
                AddTip(null, "More", new SKPoint(a.OverflowButton.MidX, a.OverflowButton.Bottom - HeaderHeight), () => OpenOverflow(), false, used);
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
                        ? new SKPoint(box.Rect.MidX, box.Rect.Bottom)
                        : new SKPoint(box.Rect.Left + 9, box.Rect.Bottom - 1);
                    var button = item as RibbonButton;
                    var gallery = item as RibbonGallery;
                    Action act = button != null
                        ? (button.HasMenu ? (Action)(() => OpenMenu(button)) : () => { ClosePopup(); button.PerformClick(); })
                        : () => { popup = PopupKind.Gallery; popupOwner = gallery; arranged = null; };
                    AddTip(item.KeyTip, item.Text, at, act, false, used);
                }
            }
        }

        private void AddTip(string tip, string text, SKPoint at, Action act, bool opens, HashSet<string> used)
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
            keyTips.Add(new KeyTipTarget { Tip = tip, At = at, Act = () => { arranged = null; act(); }, Opens = opens });
        }

        // ---------------------------------------------------------------- drawing

        private SKPaint TextPaint(Color color, float size = 0, SKTextAlign align = SKTextAlign.Left)
        {
            return ControlPainter.Text(Style.FontName, size > 0 ? size : Style.FontSize, false, color, align);
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            arranged = null;
            Arrangement a = Arranged(rect);
            SKRect r = Sk(rect);
            RibbonStyle s = Style;
            float tabBottom = r.Top + s.TabHeight;
            bool live = !options.Vector;

            using (SKPaint fill = ControlPainter.Fill(s.TabRowColor)) canvas.DrawRect(new SKRect(r.Left, r.Top, r.Right, tabBottom), fill);
            if (!isMinimized)
                using (SKPaint fill = ControlPainter.Fill(s.BodyColor)) canvas.DrawRect(new SKRect(r.Left, tabBottom, r.Right, r.Bottom), fill);
            using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1))
            {
                canvas.DrawLine(r.Left, tabBottom + 0.5f, r.Right, tabBottom + 0.5f, line);
                if (!isMinimized) canvas.DrawLine(r.Left, r.Bottom - 0.5f, r.Right, r.Bottom - 0.5f, line);
            }

            // the application button, the tabs, the quick access buttons and the minimize arrow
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
                if (tab.Contextual != null)
                    using (SKPaint band = ControlPainter.Fill(tab.Contextual.Color.WithAlpha((byte)40)))
                        canvas.DrawRect(new SKRect(tr.Left, tr.Top - 2, tr.Right, tabBottom), band);
                if (isSelected)
                {
                    using (SKPaint fill = ControlPainter.Fill(s.BodyColor)) canvas.DrawRect(new SKRect(tr.Left, tr.Top, tr.Right, tabBottom + 1), fill);
                    using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1))
                    using (var path = new SKPath())
                    {
                        path.MoveTo(tr.Left + 0.5f, tabBottom + 0.5f);
                        path.LineTo(tr.Left + 0.5f, tr.Top + 0.5f);
                        path.LineTo(tr.Right - 0.5f, tr.Top + 0.5f);
                        path.LineTo(tr.Right - 0.5f, tabBottom + 0.5f);
                        canvas.DrawPath(path, line);
                    }
                }
                else if (live && hover.Kind == HitKind.Tab && hover.Target == tab)
                    using (SKPaint fill = ControlPainter.Fill(s.HoverColor.WithAlpha((byte)110))) canvas.DrawRect(new SKRect(tr.Left, tr.Top, tr.Right, tabBottom), fill);
                if (tab.Contextual != null)
                    using (SKPaint band = ControlPainter.Fill(tab.Contextual.Color)) canvas.DrawRect(new SKRect(tr.Left, tr.Top - 2, tr.Right, tr.Top + 1), band);
                Color textColor = isSelected ? (tab.Contextual != null ? tab.Contextual.Color : s.SelectedTabTextColor) : s.TabTextColor;
                using (SKPaint text = TextPaint(textColor, 0, SKTextAlign.Center))
                    ControlPainter.DrawTextMiddle(canvas, tab.Header ?? "", tr.MidX, (tr.Top + tabBottom) / 2, text);
            }
            foreach (KeyValuePair<FigureCommand, SKRect> q in a.QuickAccess)
            {
                FigureCommand command = q.Key;
                bool over = live && hover.Kind == HitKind.QuickAccess && hover.Target == command;
                if (over || command.IsChecked == true) Highlight(canvas, q.Value, over && pressed.Kind == HitKind.QuickAccess ? s.PressedColor : over ? s.HoverColor : s.CheckedColor);
                Color c = command.CanExecute ? s.TabTextColor : s.DisabledTextColor;
                if (command.Icon != null) command.Icon.Draw(canvas, Inset(q.Value, (q.Value.Height - s.SmallIconSize) / 2), c);
                else using (SKPaint text = TextPaint(c, s.FontSize - 1, SKTextAlign.Center)) ControlPainter.DrawTextMiddle(canvas, (command.Text ?? "?").Substring(0, 1), q.Value.MidX, q.Value.MidY, text);
            }
            if (live && hover.Kind == HitKind.Minimize) Highlight(canvas, a.Minimize, s.HoverColor);
            Chevron(canvas, a.Minimize.MidX, a.Minimize.MidY, !isMinimized, s.TabTextColor);

            DrawGroups(canvas, a.Groups, live);
            if (!isMinimized) DrawOverflow(canvas, a, live);

            if (popup != PopupKind.None && a.Popup.Width > 0)
            {
                var shape = new SKRoundRect(a.Popup, 3);
                ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, 10, 3);
                using (SKPaint fill = ControlPainter.Fill(s.BodyColor)) canvas.DrawRoundRect(shape, fill);
                using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1)) canvas.DrawRoundRect(shape, line);
                if (popup == PopupKind.Gallery)
                {
                    var gallery = (RibbonGallery)popupOwner;
                    for (int i = 0; i < a.PopupTiles.Count; i++)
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
                using (SKPaint text = TextPaint(s.KeyTipTextColor, s.FontSize - 1, SKTextAlign.Center))
                {
                    text.FakeBoldText = true;
                    foreach (KeyTipTarget t in keyTips)
                    {
                        if (!t.Tip.StartsWith(typed, StringComparison.Ordinal)) continue;
                        float w = text.MeasureText(t.Tip) + 8, h = s.FontSize + 4;
                        var box = new SKRect(t.At.X - w / 2, t.At.Y - h / 2, t.At.X + w / 2, t.At.Y + h / 2);
                        canvas.DrawRoundRect(new SKRoundRect(box, 3), fill);
                        ControlPainter.DrawTextMiddle(canvas, t.Tip, box.MidX, box.MidY, text);
                    }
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
                if (g.Group.Launcher != null)
                {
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
                using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1)) canvas.DrawLine(br.MidX, br.Top + 2, br.MidX, br.Bottom - 2, line);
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
            if (gallery != null && !box.Folded)
            {
                using (SKPaint line = ControlPainter.Stroke(s.SeparatorColor, 1)) canvas.DrawRoundRect(new SKRoundRect(br, s.CornerRadius), line);
                int first = GalleryFirst(gallery, box.Visible);
                for (int i = 0; i < box.Visible && first + i < gallery.Items.Count; i++)
                {
                    var tile = new SKRect(br.Left + 1 + i * gallery.ItemWidth, br.Top + 1, br.Left + 1 + (i + 1) * gallery.ItemWidth, br.Bottom - 1);
                    DrawTile(canvas, gallery, first + i, tile, live && hover.Kind == HitKind.GalleryTile && hover.Target == gallery && hover.Index == first + i);
                }
                var arrow = new SKRect(br.Right - 16, br.Top + 1, br.Right - 1, br.Bottom - 1);
                if (live && hover.Kind == HitKind.GalleryArrow && hover.Target == gallery) Highlight(canvas, arrow, s.HoverColor);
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
                else if (isChecked) Highlight(canvas, br, over ? s.PressedColor : s.CheckedColor);
                else if (over) Highlight(canvas, br, s.HoverColor);
                if (isChecked)
                    using (SKPaint line = ControlPainter.Stroke(s.AccentColor.WithAlpha((byte)150), 1))
                        canvas.DrawRoundRect(new SKRoundRect(Inset(br, 0.5f), s.CornerRadius), line);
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
                if (icon != null) icon.Draw(canvas, new SKRect(br.MidX - L / 2, br.Top + 4, br.MidX + L / 2, br.Top + 4 + L), text);
                using (SKPaint p = TextPaint(text, 0, SKTextAlign.Center))
                    canvas.DrawText(item.Text, br.MidX, br.Top + 8 + L + s.FontSize, p);
                if (hasArrow) Arrow(canvas, br.MidX, br.Top + 16 + L + s.FontSize, text);
                return;
            }
            float x = br.Left + 4;
            if (icon != null)
            {
                icon.Draw(canvas, new SKRect(x, br.MidY - S / 2, x + S, br.MidY + S / 2), text);
                x += S + 4;
            }
            if (box.Size == RibbonItemSize.Medium)
                using (SKPaint p = TextPaint(text)) ControlPainter.DrawTextMiddle(canvas, item.Text, x + (icon != null ? 0 : 2), br.MidY, p);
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
            var face = Inset(tile, 1.5f);
            if (index == gallery.SelectedIndex)
            {
                Highlight(canvas, face, s.CheckedColor);
                using (SKPaint line = ControlPainter.Stroke(s.AccentColor, 1)) canvas.DrawRoundRect(new SKRoundRect(face, s.CornerRadius), line);
            }
            else if (over) Highlight(canvas, face, s.HoverColor);
            float captionH = s.FontSize + 4;
            var picture = new SKRect(face.Left + 5, face.Top + 4, face.Right - 5, face.Bottom - captionH - 2);
            if (item.Icon != null) item.Icon.Draw(canvas, picture, s.TextColor);
            else if (item.Draw != null)
            {
                canvas.Save();
                canvas.ClipRect(picture);
                item.Draw(canvas, picture);
                canvas.Restore();
            }
            using (SKPaint p = TextPaint(s.TextColor, s.FontSize - 1.5f, SKTextAlign.Center))
                canvas.DrawText(Fit(item.Text ?? "", face.Width - 4, p), face.MidX, face.Bottom - 5, p);
        }

        private static string Fit(string text, float width, SKPaint paint)
        {
            if (paint.MeasureText(text) <= width) return text;
            while (text.Length > 1 && paint.MeasureText(text + "…") > width) text = text.Substring(0, text.Length - 1);
            return text + "…";
        }
    }
}
