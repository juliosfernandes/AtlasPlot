using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using PixelSize = ScottPlot.PixelSize;

namespace AtlasPlot.Controls
{
    /// <summary>The look of a <see cref="TabControl"/>.</summary>
    public class TabStyle
    {
        /// <summary>Background of the page and of the chosen tab.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Border of the page and of the chosen tab.</summary>
        public Color BorderColor { get; set; } = new Color(209, 209, 209);
        /// <summary>Text of the other tabs.</summary>
        public Color TextColor { get; set; } = new Color(66, 66, 66);
        /// <summary>Text of the chosen tab.</summary>
        public Color SelectedTextColor { get; set; } = new Color(36, 36, 36);
        /// <summary>Text of a tab that cannot be chosen.</summary>
        public Color DisabledTextColor { get; set; } = new Color(189, 189, 189);
        /// <summary>Background of the tab under the mouse.</summary>
        public Color HoverColor { get; set; } = new Color(0, 0, 0, 14);
        /// <summary>The line of the chosen tab, with <see cref="TabControl.UnderlinesTab"/>.</summary>
        public Color AccentColor { get; set; } = new Color(15, 108, 189);
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text size.</summary>
        public float FontSize { get; set; } = 13;
        /// <summary>Height of a tab.</summary>
        public float TabHeight { get; set; } = 30;
        /// <summary>Space at the left and at the right of the text of a tab.</summary>
        public float PaddingX { get; set; } = 12;
        /// <summary>Corner radius of the tabs and of the page; with <see cref="Flat"/>, of the top corners of the strip.</summary>
        public float CornerRadius { get; set; } = 4;
        /// <summary>
        /// False (the default): the tabs are boxes or underlined (<see cref="TabControl.UnderlinesTab"/>). True: as the tabs
        /// of an editor of code, square tabs side by side on a strip of <see cref="StripColor"/>, their text at the left, the
        /// chosen one of <see cref="FillColor"/> with a line of <see cref="AccentColor"/> along its edge away from the page.
        /// </summary>
        public bool Flat { get; set; }
        /// <summary>With <see cref="Flat"/>: the strip behind the tabs, and the tabs not chosen.</summary>
        public Color StripColor { get; set; } = new Color(248, 248, 248);
        /// <summary>The text of the chosen tab in bold (the default); false: as the others.</summary>
        public bool BoldSelected { get; set; } = true;
        /// <summary>The least width of a tab (0: as wide as its text).</summary>
        public float MinTabWidth { get; set; }

        /// <summary>A copy to change without touching this one.</summary>
        public TabStyle Clone() { return (TabStyle)MemberwiseClone(); }

        /// <summary>A white page.</summary>
        public static TabStyle Light() { return new TabStyle(); }

        /// <summary>
        /// The tabs of an editor of code (<see cref="Flat"/>), with the colors of Visual Studio Code's themes Dark Modern
        /// (<paramref name="dark"/>) or Light Modern: for documents open, each closable (<see cref="TabItem.CanClose"/>).
        /// </summary>
        public static TabStyle Documents(bool dark = false)
        {
            return dark
                ? new TabStyle
                {
                    Flat = true, BoldSelected = false, MinTabWidth = 120, TabHeight = 35, PaddingX = 10, CornerRadius = 0, FontName = "Segoe UI",
                    StripColor = new Color(0x18, 0x18, 0x18), FillColor = new Color(0x1F, 0x1F, 0x1F), BorderColor = new Color(0x2B, 0x2B, 0x2B),
                    TextColor = new Color(0x9D, 0x9D, 0x9D), SelectedTextColor = new Color(0xFF, 0xFF, 0xFF), DisabledTextColor = new Color(0x5A, 0x5A, 0x5A),
                    HoverColor = new Color(0xFF, 0xFF, 0xFF, 0x0A), AccentColor = new Color(0x00, 0x78, 0xD4),
                }
                : new TabStyle
                {
                    Flat = true, BoldSelected = false, MinTabWidth = 120, TabHeight = 35, PaddingX = 10, CornerRadius = 0, FontName = "Segoe UI",
                    StripColor = new Color(0xF8, 0xF8, 0xF8), FillColor = new Color(0xFF, 0xFF, 0xFF), BorderColor = new Color(0xE5, 0xE5, 0xE5),
                    TextColor = new Color(0x86, 0x86, 0x86), SelectedTextColor = new Color(0x3B, 0x3B, 0x3B), DisabledTextColor = new Color(0xBD, 0xBD, 0xBD),
                    HoverColor = new Color(0x00, 0x00, 0x00, 0x08), AccentColor = new Color(0x00, 0x5F, 0xB8),
                };
        }

        /// <summary>A dark page.</summary>
        public static TabStyle Dark()
        {
            return new TabStyle
            {
                FillColor = new Color(41, 41, 41), BorderColor = new Color(61, 61, 61), TextColor = new Color(214, 214, 214), SelectedTextColor = new Color(245, 245, 245),
                DisabledTextColor = new Color(92, 92, 92), HoverColor = new Color(255, 255, 255, 18), AccentColor = new Color(71, 158, 245),
                StripColor = new Color(31, 31, 31),
            };
        }
    }

    /// <summary>
    /// A page of a <see cref="TabControl"/> and its tab: the <see cref="Header"/> on the tab, and the <see cref="StackContainer.Content"/>
    /// (or several children stacked) on the page, which scrolls when they do not fit.
    /// </summary>
    public class TabItem : StackContainer
    {
        /// <summary>A page with <paramref name="header"/> on its tab and <paramref name="content"/> on it.</summary>
        public TabItem(string header = null, FigureElement content = null)
        {
            this.header = header;
            if (content != null) Content = content;
        }

        /// <summary>The text of the tab.</summary>
        public string Header { get { return header; } set { SetProperty(ref header, value); ChangedTab(); } }
        private string header;

        /// <summary>A picture before the text of the tab, or null.</summary>
        public IconSource Icon { get { return icon; } set { SetProperty(ref icon, value); ChangedTab(); } }
        private IconSource icon;

        /// <summary>False for a tab that is there but cannot be chosen.</summary>
        public bool IsEnabled { get { return enabled; } set { if (SetProperty(ref enabled, value)) RefreshErrorsAbove(); ChangedTab(); } }
        private bool enabled = true;

        /// <summary>
        /// True: its tab has a cross that closes it (on the chosen tab and the one under the mouse), as does a click with the
        /// middle button and the menu of the tab (<see cref="TabControl.CloseTab"/>).
        /// </summary>
        public bool CanClose { get { return canClose; } set { SetProperty(ref canClose, value); ChangedTab(); } }
        private bool canClose;

        /// <summary>Changed and not saved: a dot on its tab, where the cross is, until the mouse is over it.</summary>
        public bool IsModified { get { return modified; } set { SetProperty(ref modified, value); ChangedTab(); } }
        private bool modified;

        /// <summary>A short text shown when the mouse rests on its tab (null: none): the path of a file, say.</summary>
        public string ToolTip { get { return toolTip; } set { toolTip = value; } }
        private string toolTip;

        /// <summary>Shown after the header on its tab, smaller and dimmer (null: nothing): the folder of a file, when two have one name.</summary>
        public string Description { get { return description; } set { SetProperty(ref description, value); ChangedTab(); } }
        private string description;

        /// <summary>True for the page shown; setting it to true shows this one.</summary>
        public bool IsSelected
        {
            get { var tabs = Parent as TabControl; return tabs != null && tabs.SelectedItem == this; }
            set { var tabs = Parent as TabControl; if (value && tabs != null) tabs.SelectedItem = this; }
        }

        // the tab is drawn by the tab control
        private void ChangedTab() { if (Parent != null) Parent.Invalidate(); }

        /// <inheritdoc/>
        protected override bool CanScroll { get { return true; } }

        /// <inheritdoc/>
        protected override bool DrawsPanel { get { return false; } }
    }

    /// <summary>A tab about to close (<see cref="TabControl.TabClosing"/>): <see cref="CancelEventArgs.Cancel"/> keeps it.</summary>
    public class TabClosingEventArgs : CancelEventArgs
    {
        /// <summary>The page of <paramref name="item"/>.</summary>
        public TabClosingEventArgs(FigureElement item) { Item = item; }

        /// <summary>The page whose tab is closing.</summary>
        public FigureElement Item { get; private set; }
    }

    /// <summary>A tab dragged to another place (<see cref="TabControl.TabMoved"/>).</summary>
    public class TabMovedEventArgs : EventArgs
    {
        /// <summary><paramref name="item"/>, moved from <paramref name="oldIndex"/> to <paramref name="newIndex"/>.</summary>
        public TabMovedEventArgs(FigureElement item, int oldIndex, int newIndex) { Item = item; OldIndex = oldIndex; NewIndex = newIndex; }

        /// <summary>The page moved.</summary>
        public FigureElement Item { get; private set; }

        /// <summary>Where it was.</summary>
        public int OldIndex { get; private set; }

        /// <summary>Where it is now.</summary>
        public int NewIndex { get; private set; }
    }

    /// <summary>The menu of a tab about to open (<see cref="TabControl.TabMenuOpening"/>): change <see cref="Items"/>; none, no menu.</summary>
    public class TabMenuEventArgs : EventArgs
    {
        /// <summary>The menu of the tab of <paramref name="item"/>, with <paramref name="items"/>.</summary>
        public TabMenuEventArgs(FigureElement item, List<MenuItem> items) { Item = item; Items = items; }

        /// <summary>The page whose tab was clicked with the right button.</summary>
        public FigureElement Item { get; private set; }

        /// <summary>The items: Close, Close Others and Close All for a tab that can close; add yours, or take them out.</summary>
        public List<MenuItem> Items { get; private set; }
    }

    /// <summary>
    /// Pages one over the other, one shown at a time, chosen by the tabs along an edge (<see cref="TabStripPlacement"/>):
    /// <c>tabs.Items.Add(new TabItem("General", panel))</c>. A click on a tab shows its page; with the keyboard, the arrows,
    /// Home and End do. Tabs that do not fit scroll, with the wheel or the two arrows at their end. The first page is shown
    /// until another is chosen (<see cref="SelectedIndex"/>, <see cref="SelectedItem"/>); <see cref="SelectionChanged"/> tells of it.
    /// For documents, as an editor of code: <see cref="TabStyle.Documents"/>, <see cref="TabItem.CanClose"/> (a cross, the middle
    /// button, the menu of a tab), <see cref="TabItem.IsModified"/> (a dot) and <see cref="CanReorderTabs"/> (a drag). With a
    /// height of only <see cref="TabStyle.TabHeight"/>, it is the strip alone, its pages empty: the tabs of documents shown elsewhere.
    /// </summary>
    public class TabControl : Panel, IInputElement, IHoverable
    {
        private const float ArrowSize = 22, IconSize = 16, IconGap = 6, CloseRoom = 28, CloseBox = 20;
        private const int BackArrow = -2, NextArrow = -3;

        private FigureElement selected;
        private int selectedAt;            // where it was: what is chosen when it is taken out
        private int? wanted;               // an index chosen before the page was added
        private float offset;              // how far the tabs are scrolled
        private bool showSelected = true;  // the tabs scroll to the chosen one the next time they are placed
        private int hover = -1;            // a tab, or an arrow
        private int hoverClose = -1;       // the tab whose cross is under the mouse
        private int pressed = -1, pressedClose = -1, dropAt = -1;   // a tab pressed (its cross), and where a drag would put it
        private bool dragging;
        private Pixel pressedAt;

        /// <summary>Tabs with the <paramref name="pages"/>.</summary>
        public TabControl(params TabItem[] pages) { Children.AddRange(pages); }

        /// <summary>The pages (<see cref="TabItem"/>), in order: the same as <see cref="ContainerElement.Children"/>. Another element added is a page too, its name on the tab.</summary>
        public ElementCollection Items { get { return Children; } }

        /// <summary>The look.</summary>
        public TabStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private TabStyle style = TabStyle.Light();

        /// <summary>False (the default): the chosen tab is a box joined to the page. True: a line in the accent color marks it.</summary>
        public bool UnderlinesTab { get { return underlines; } set { SetProperty(ref underlines, value); } }
        private bool underlines;

        /// <summary>The edge the tabs are along: the top (default) or the bottom, or a column of them at the left or the right.</summary>
        public Dock TabStripPlacement { get { return placement; } set { SetProperty(ref placement, value); showSelected = true; } }
        private Dock placement = Dock.Top;

        /// <summary>True: a tab dragged along the strip goes where it is let go (<see cref="TabMoved"/>).</summary>
        public bool CanReorderTabs { get { return canReorder; } set { SetProperty(ref canReorder, value); } }
        private bool canReorder;

        /// <summary>Raised when another page is shown, by the user or from code.</summary>
        public event EventHandler SelectionChanged;

        /// <summary>Raised before a tab closes (its cross, the middle button, its menu, <see cref="CloseTab"/>): Cancel keeps it.</summary>
        public event EventHandler<TabClosingEventArgs> TabClosing;

        /// <summary>Raised after a tab closed: its page is out of <see cref="Items"/>.</summary>
        public event EventHandler<TabClosingEventArgs> TabClosed;

        /// <summary>Raised after a tab was dragged to another place (<see cref="CanReorderTabs"/>).</summary>
        public event EventHandler<TabMovedEventArgs> TabMoved;

        /// <summary>Raised when a tab is clicked with the right button, before its menu opens.</summary>
        public event EventHandler<TabMenuEventArgs> TabMenuOpening;

        /// <summary>
        /// Closes the tab of <paramref name="page"/>, as its cross does: <see cref="TabClosing"/> may keep it; else it is taken
        /// out of <see cref="Items"/> and <see cref="TabClosed"/> is raised. False when it stays.
        /// </summary>
        public bool CloseTab(FigureElement page)
        {
            if (page == null || !Children.Contains(page)) return false;
            var e = new TabClosingEventArgs(page);
            EventHandler<TabClosingEventArgs> closing = TabClosing;
            if (closing != null) closing(this, e);
            if (e.Cancel || !Children.Contains(page)) return false;
            Children.Remove(page);
            EventHandler<TabClosingEventArgs> closed = TabClosed;
            if (closed != null) closed(this, new TabClosingEventArgs(page));
            return true;
        }

        /// <summary>The page shown, or null when there is none.</summary>
        public FigureElement SelectedItem
        {
            get { return selected; }
            set
            {
                if (value == null || !Children.Contains(value)) return;
                wanted = null;
                Choose(value);
            }
        }

        /// <summary>The index of the page shown, or -1 when there is none. Set before the pages are added, it waits for its page.</summary>
        public int SelectedIndex
        {
            get { return selected == null ? -1 : Children.IndexOf(selected); }
            set
            {
                if (value < 0) return;
                if (value >= Children.Count) { wanted = value; return; }
                SelectedItem = Children[value];
            }
        }

        private void Choose(FigureElement page)
        {
            selectedAt = page == null ? 0 : Children.IndexOf(page);
            if (page == selected) return;
            selected = page;
            showSelected = true;
            RaiseChanged(SelectionChanged);
            if (Figure != null) Figure.Invalidate();   // another page is laid out
        }

        internal override void OnChildrenChanged()
        {
            base.OnChildrenChanged();
            if (wanted.HasValue && wanted.Value < Children.Count)
            {
                int index = wanted.Value;
                wanted = null;
                Choose(Children[index]);
            }
            else if (selected == null || !Children.Contains(selected)) Choose(Children.Count == 0 ? null : Children[Math.Min(selectedAt, Children.Count - 1)]);
            else selectedAt = Children.IndexOf(selected);
            hover = hoverClose = -1;
        }

        /// <inheritdoc/>
        protected internal override void OnAdded()
        {
            base.OnAdded();
            Figure.Tooltips().Set(this, TipNow);
        }

        // the tip of what is under the mouse: the cross of a tab, or the tab
        private string TipNow()
        {
            if (hoverClose >= 0) return Localization.Get("Close");
            var item = hover >= 0 && hover < Children.Count ? Children[hover] as TabItem : null;
            return item != null ? item.ToolTip : null;
        }

        /// <inheritdoc/>
        protected internal override bool ShowsChild(FigureElement child) { return child == selected; }

        internal override void Reveal(FigureElement child) { SelectedItem = child; }

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return true; } }

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        #region Layout

        private bool IsColumn { get { return placement == Dock.Left || placement == Dock.Right; } }

        internal static string HeaderOf(FigureElement page)
        {
            var item = page as TabItem;
            return (item != null ? item.Header : page.Name) ?? "";
        }

        private static bool CanChoose(FigureElement page)
        {
            var item = page as TabItem;
            return page.IsVisible && (item == null || item.IsEnabled);
        }

        // a tab with a cross or a dot keeps room for it at its end
        private static bool HasMark(FigureElement page)
        {
            var item = page as TabItem;
            return item != null && (item.CanClose || item.IsModified);
        }

        private float WidthOf(FigureElement page, SKPaint text, SKPaint small)
        {
            var item = page as TabItem;
            string header = HeaderOf(page);
            float icon = item == null || item.Icon == null ? 0 : IconSize + (header.Length > 0 ? IconGap : 0);
            float more = item != null && !string.IsNullOrEmpty(item.Description) ? 5 + small.MeasureText(item.Description) : 0;
            float w = text.MeasureText(header) + icon + more + 2 * Style.PaddingX + (HasMark(page) ? CloseRoom - Style.PaddingX : 0);
            return (float)Math.Ceiling(Math.Max(Style.MinTabWidth, w));
        }

        private float[] Widths()
        {
            // as wide as in bold, so that no tab moves when another is chosen
            using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, Style.BoldSelected, Style.TextColor))
            using (SKPaint small = ControlPainter.Text(Style.FontName, Style.FontSize - 1, false, Style.TextColor))
                return Children.Select(c => c.IsVisible ? WidthOf(c, text, small) : 0).ToArray();
        }

        // how thick the strip of tabs is
        private float Thickness(float[] widths) { return IsColumn ? (widths.Length == 0 ? 0 : widths.Max()) : Style.TabHeight; }

        /// <inheritdoc/>
        protected override PixelSize Measure()
        {
            float[] widths = Widths();
            float w = 0, h = 0, strip = Thickness(widths);
            foreach (FigureElement c in VisibleChildren) { PixelSize s = SizeOf(c); w = Math.Max(w, s.Width); h = Math.Max(h, s.Height); }
            return IsColumn ? new PixelSize(w + 2 + strip, Math.Max(h + 2, widths.Count(t => t > 0) * Style.TabHeight)) : new PixelSize(Math.Max(w + 2, widths.Sum()), h + 2 + strip);
        }

        private sealed class Tabs
        {
            public SKRect Strip, Page;      // the strip, and the page with its border
            public SKRect[] Rects;          // of each child's tab, scrolled (empty: hidden)
            public SKRect View;             // where the tabs are seen: the strip, less the arrows
            public SKRect Back, Next;       // the arrows (empty: everything fits)
            public float MaxOffset;
        }

        private Tabs Place(PixelRect rect)
        {
            float[] widths = Widths();
            float thick = Thickness(widths);
            var all = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            var t = new Tabs { Strip = all, Page = all, Rects = new SKRect[widths.Length] };
            switch (placement)
            {
                case Dock.Top: t.Strip.Bottom = t.Page.Top = Math.Min(all.Bottom, all.Top + thick); break;
                case Dock.Bottom: t.Strip.Top = t.Page.Bottom = Math.Max(all.Top, all.Bottom - thick); break;
                case Dock.Left: t.Strip.Right = t.Page.Left = Math.Min(all.Right, all.Left + thick); break;
                default: t.Strip.Left = t.Page.Right = Math.Max(all.Left, all.Right - thick); break;
            }
            float[] lengths = IsColumn ? widths.Select(w => w > 0 ? Style.TabHeight : 0).ToArray() : widths;
            float total = lengths.Sum(), room = IsColumn ? t.Strip.Height : t.Strip.Width;
            t.View = t.Strip;
            if (total > room + 0.5f)
            {
                room = Math.Max(0, room - 2 * ArrowSize);
                t.MaxOffset = Math.Max(0, total - room);
                if (IsColumn)
                {
                    t.View.Bottom = t.View.Top + room;
                    t.Back = SKRect.Create(t.Strip.Left, t.View.Bottom, t.Strip.Width, ArrowSize);
                    t.Next = SKRect.Create(t.Strip.Left, t.View.Bottom + ArrowSize, t.Strip.Width, ArrowSize);
                }
                else
                {
                    t.View.Right = t.View.Left + room;
                    t.Back = SKRect.Create(t.View.Right, t.Strip.Top, ArrowSize, t.Strip.Height);
                    t.Next = SKRect.Create(t.View.Right + ArrowSize, t.Strip.Top, ArrowSize, t.Strip.Height);
                }
            }
            int chosen = SelectedIndex;
            if (showSelected && chosen >= 0 && room > 0)
            {
                float start = lengths.Take(chosen).Sum();
                offset = Math.Min(start, Math.Max(offset, start + lengths[chosen] - room));
                showSelected = false;
            }
            offset = Math.Max(0, Math.Min(t.MaxOffset, offset));
            float at = (float)Math.Round((IsColumn ? t.View.Top : t.View.Left) - offset);
            for (int i = 0; i < lengths.Length; i++)
            {
                if (lengths[i] > 0) t.Rects[i] = IsColumn ? SKRect.Create(t.Strip.Left, at, t.Strip.Width, lengths[i]) : SKRect.Create(at, t.Strip.Top, lengths[i], t.Strip.Height);
                at += lengths[i];
            }
            return t;
        }

        /// <inheritdoc/>
        protected override void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place)
        {
            SKRect page = Place(rect).Page;
            foreach (FigureElement c in Children) place(c, Room(page.Left + 1, page.Top + 1, Math.Max(0, page.Width - 2), Math.Max(0, page.Height - 2)));
        }

        /// <summary>Where the cross of the tab of <paramref name="page"/> is, in figure pixels (empty: it has none, or is hidden).</summary>
        public PixelRect CloseRect(FigureElement page)
        {
            var item = page as TabItem;
            PixelRect t = TabRect(page);
            if (item == null || !item.CanClose || t.Width <= 0) return default(PixelRect);
            SKRect c = CloseOf(new SKRect(t.Left, t.Top, t.Right, t.Bottom));
            return new PixelRect(c.Left, c.Right, c.Bottom, c.Top);
        }

        // the box of the cross (or the dot) of a tab: at its end, in the middle of the room kept for it
        private static SKRect CloseOf(SKRect tab)
        {
            float cx = tab.Right - CloseRoom / 2, cy = tab.MidY;
            return new SKRect(cx - CloseBox / 2, cy - CloseBox / 2, cx + CloseBox / 2, cy + CloseBox / 2);
        }

        /// <summary>Where the tab of <paramref name="page"/> is, in figure pixels (empty: hidden, or not a page of this).</summary>
        public PixelRect TabRect(FigureElement page)
        {
            int index = Children.IndexOf(page);
            SKRect r = index < 0 ? SKRect.Empty : Place(LastRect).Rects[index];
            return new PixelRect(r.Left, r.Right, r.Bottom, r.Top);
        }

        internal override PixelRect FocusRing(PixelRect rect)
        {
            if (selected == null) return rect;
            PixelRect tab = TabRect(selected);
            return new PixelRect(tab.Left + 3, tab.Right - 3, tab.Bottom - 3, tab.Top + 3);
        }

        #endregion

        #region Input

        internal override bool HasOwnMenuAt(Pixel pixel) { return PartAt(pixel) >= 0; }

        private int PartAt(Pixel p)
        {
            Tabs t = Place(LastRect);
            if (t.Back.Contains(p.X, p.Y)) return BackArrow;
            if (t.Next.Contains(p.X, p.Y)) return NextArrow;
            return t.View.Contains(p.X, p.Y) ? Array.FindIndex(t.Rects, r => r.Contains(p.X, p.Y)) : -1;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var key = action as KeyDown;
            if (key != null) return OnKey(key.Key) ? InputResult.Done : InputResult.None;
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            var button = mouse as IMouseButtonAction;
            int part = PartAt(mouse.Pixel);
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    if (part >= 0 && CanChoose(Children[part]))
                    {
                        // the tab is chosen on the press, as an editor of code does; its cross acts on the release
                        pressed = part;
                        pressedClose = OnCross(part, mouse.Pixel) ? part : -1;
                        pressedAt = mouse.Pixel;
                        dragging = false;
                        dropAt = -1;
                        if (pressedClose < 0) SelectedItem = Children[part];
                        Invalidate();
                        return InputResult.Primary;
                    }
                    if (part == BackArrow || part == NextArrow) Scroll(part == NextArrow ? 1 : -1);
                    return InputResult.Done;
                }
                if (pressed < 0) return InputResult.Consumed;
                int from = pressed, closing = pressedClose, to = dropAt;
                bool moved = dragging;
                pressed = pressedClose = dropAt = -1;
                dragging = false;
                Invalidate();
                if (closing >= 0) { if (part == closing && OnCross(closing, mouse.Pixel)) CloseTab(Children[closing]); }
                else if (moved && to >= 0 && to != from && to != from + 1) MoveTab(from, to > from ? to - 1 : to);
                return InputResult.Done;
            }
            if (button != null && button.Button == MouseButton.Middle)
            {
                var item = part >= 0 ? Children[part] as TabItem : null;
                if (item == null || !item.CanClose) return InputResult.None;
                if (!button.IsPressed) CloseTab(item);
                return InputResult.Done;
            }
            if (button != null && button.Button == MouseButton.Right)
            {
                if (part < 0) return InputResult.None;
                if (button.IsPressed) OpenMenu(Children[part], mouse.Pixel);
                return InputResult.Done;
            }
            if (action is MouseWheelUp || action is MouseWheelDown)
            {
                Tabs t = Place(LastRect);
                if (t.MaxOffset <= 0 || !t.Strip.Contains(mouse.Pixel.X, mouse.Pixel.Y)) return InputResult.None;
                Scroll(action is MouseWheelDown ? 1 : -1);
                return InputResult.Done;
            }
            var move = mouse as MouseMove;
            if (move == null) return InputResult.None;
            if (pressed >= 0)
            {
                // a drag along the strip: where the tab would go
                if (pressedClose < 0 && canReorder && !dragging && Children.Count > 1 && Math.Abs(IsColumn ? move.Pixel.Y - pressedAt.Y : move.Pixel.X - pressedAt.X) > 6) dragging = true;
                if (dragging)
                {
                    int at = DropIndex(move.Pixel);
                    if (at != dropAt) { dropAt = at; Invalidate(); }
                }
                return InputResult.Primary;
            }
            int cross = part >= 0 && OnCross(part, move.Pixel) ? part : -1;
            if (part != hover || cross != hoverClose) { hover = part; hoverClose = cross; Invalidate(); }
            return InputResult.Consumed;
        }

        private bool OnCross(int index, Pixel p)
        {
            var item = Children[index] as TabItem;
            if (item == null || !item.CanClose) return false;
            SKRect c = CloseOf(Place(LastRect).Rects[index]);
            return c.Contains(p.X, p.Y);
        }

        // where a tab dragged to p goes: before the first tab whose middle is past it
        private int DropIndex(Pixel p)
        {
            SKRect[] rects = Place(LastRect).Rects;
            for (int i = 0; i < rects.Length; i++)
                if (!rects[i].IsEmpty && (IsColumn ? p.Y < rects[i].MidY : p.X < rects[i].MidX)) return i;
            return rects.Length;
        }

        private void MoveTab(int from, int to)
        {
            FigureElement page = Children[from];
            Children.Move(from, to);
            EventHandler<TabMovedEventArgs> handler = TabMoved;
            if (handler != null) handler(this, new TabMovedEventArgs(page, from, to));
        }

        // the menu of a tab: Close, Close Others, Close All for one that can close, then what the program adds
        private void OpenMenu(FigureElement page, Pixel at)
        {
            var items = new List<MenuItem>();
            var item = page as TabItem;
            if (item != null && item.CanClose)
            {
                items.Add(new MenuItem(Localization.Get("Close"), () => CloseTab(page)));
                items.Add(new MenuItem(Localization.Get("Close Others"), () => { foreach (FigureElement other in Children.Where(c => c != page && c is TabItem && ((TabItem)c).CanClose).ToList()) CloseTab(other); }));
                items.Add(new MenuItem(Localization.Get("Close All"), () => { foreach (FigureElement other in Children.Where(c => c is TabItem && ((TabItem)c).CanClose).ToList()) CloseTab(other); }));
            }
            var e = new TabMenuEventArgs(page, items);
            EventHandler<TabMenuEventArgs> handler = TabMenuOpening;
            if (handler != null) handler(this, e);
            if (e.Items.Count > 0 && Figure != null) ContextMenu.Show(Figure, e.Items, at);
        }

        private void Scroll(int direction)
        {
            offset += direction * (IsColumn ? Style.TabHeight : 80);   // clamped when the tabs are placed
            Invalidate();
        }

        private bool OnKey(Key key)
        {
            int direction = key.Equals(IsColumn ? Key.Up : Key.Left) ? -1 : key.Equals(IsColumn ? Key.Down : Key.Right) ? 1 : 0;
            int index = SelectedIndex;
            if (key.Equals(Key.Home)) { direction = 1; index = -1; }
            else if (key.Equals(Key.End)) { direction = -1; index = Children.Count; }
            if (direction == 0) return false;
            for (int i = index + direction; i >= 0 && i < Children.Count; i += direction)
                if (CanChoose(Children[i])) { SelectedItem = Children[i]; break; }
            return true;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = hoverClose = -1; Invalidate(); }

        #endregion

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            base.Render(canvas, rect, options);
            TabStyle s = Style;
            Tabs t = Place(rect);
            canvas.Save();
            if (s.Flat) DrawStrip(canvas, t);
            // only the strip (a height of only a tab): the tabs of documents shown elsewhere
            else if (t.Page.Width > 2 && t.Page.Height > 2) DrawPage(canvas, t.Page);
            SKRect seen = t.View;
            Reach(ref seen, 1);   // over the border of the page
            canvas.ClipRect(seen);
            for (int i = 0; i < t.Rects.Length; i++)
                if (!t.Rects[i].IsEmpty) DrawTab(canvas, t.Rects[i], i, hover == i && !options.Vector, options.Vector);
            if (dragging && dropAt >= 0) DrawDrop(canvas, t);
            canvas.Restore();
            if (t.MaxOffset > 0)
            {
                DrawArrow(canvas, t.Back, false, offset > 0, hover == BackArrow && !options.Vector);
                DrawArrow(canvas, t.Next, true, offset < t.MaxOffset, hover == NextArrow && !options.Vector);
            }
        }

        // the flat look: the strip, its top corners round (to fit a card), a line between it and the page, the page plain
        private void DrawStrip(SKCanvas canvas, Tabs t)
        {
            TabStyle s = Style;
            if (s.CornerRadius > 0)
                using (var round = new SKPath())
                {
                    var all = SKRect.Union(t.Strip, t.Page);
                    round.AddRoundRect(new SKRoundRect(all, s.CornerRadius, s.CornerRadius));
                    canvas.ClipPath(round, SKClipOperation.Intersect, true);
                }
            if (t.Page.Width > 0 && t.Page.Height > 0) using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRect(t.Page, fill);
            using (SKPaint fill = ControlPainter.Fill(s.StripColor)) canvas.DrawRect(t.Strip, fill);
            SKRect line = Edge(t.Strip, true, 1);
            using (SKPaint fill = ControlPainter.Fill(s.BorderColor)) canvas.DrawRect(line, fill);
        }

        // a band of a rectangle of the strip along its edge on the side of the page (or away from it)
        private SKRect Edge(SKRect r, bool towardPage, float width)
        {
            Dock side = towardPage ? placement : placement == Dock.Top ? Dock.Bottom : placement == Dock.Bottom ? Dock.Top : placement == Dock.Left ? Dock.Right : Dock.Left;
            switch (side)
            {
                case Dock.Top: return new SKRect(r.Left, r.Bottom - width, r.Right, r.Bottom);
                case Dock.Bottom: return new SKRect(r.Left, r.Top, r.Right, r.Top + width);
                case Dock.Left: return new SKRect(r.Right - width, r.Top, r.Right, r.Bottom);
                default: return new SKRect(r.Left, r.Top, r.Left + width, r.Bottom);
            }
        }

        // a tab dragged: a line where it would go
        private void DrawDrop(SKCanvas canvas, Tabs t)
        {
            SKRect at = SKRect.Empty;
            for (int i = dropAt; i < t.Rects.Length && at.IsEmpty; i++) if (!t.Rects[i].IsEmpty) at = t.Rects[i];
            bool after = at.IsEmpty;
            for (int i = t.Rects.Length - 1; after && i >= 0 && at.IsEmpty; i--) if (!t.Rects[i].IsEmpty) at = t.Rects[i];
            if (at.IsEmpty) return;
            float x = IsColumn ? 0 : after ? at.Right : at.Left, y = IsColumn ? (after ? at.Bottom : at.Top) : 0;
            SKRect mark = IsColumn ? new SKRect(at.Left, y - 1, at.Right, y + 1) : new SKRect(x - 1, at.Top, x + 1, at.Bottom);
            using (SKPaint fill = ControlPainter.Fill(Style.AccentColor)) canvas.DrawRect(mark, fill);
        }

        // makes a rectangle of the strip longer on the side of the page
        private void Reach(ref SKRect r, float by)
        {
            switch (placement)
            {
                case Dock.Top: r.Bottom += by; break;
                case Dock.Bottom: r.Top -= by; break;
                case Dock.Left: r.Right += by; break;
                default: r.Left -= by; break;
            }
        }

        private void DrawPage(SKCanvas canvas, SKRect page)
        {
            TabStyle s = Style;
            var box = new SKRect(page.Left + 0.5f, page.Top + 0.5f, page.Right - 0.5f, page.Bottom - 0.5f);
            using (SKPaint fill = ControlPainter.Fill(s.FillColor))
            using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1))
            using (var shape = new SKRoundRect())
            {
                // square where the first tab joins it
                var round = new SKPoint(s.CornerRadius, s.CornerRadius);
                shape.SetRectRadii(box, new[]
                {
                    SKPoint.Empty,
                    placement == Dock.Right ? SKPoint.Empty : round,
                    round,
                    placement == Dock.Bottom ? SKPoint.Empty : round,
                });
                canvas.DrawRoundRect(shape, fill);
                canvas.DrawRoundRect(shape, line);
            }
        }

        private void DrawTab(SKCanvas canvas, SKRect r, int index, bool over, bool vector)
        {
            TabStyle s = Style;
            FigureElement page = Children[index];
            bool chosen = page == selected, enabled = CanChoose(page);
            if (s.Flat)
            {
                // square tabs: the chosen one of the page's color over the line, a line of the accent on its outer edge
                SKRect body = chosen ? r : RemoveEdge(r);
                using (SKPaint fill = ControlPainter.Fill(chosen ? s.FillColor : s.StripColor)) canvas.DrawRect(body, fill);
                if (over && enabled && !chosen) using (SKPaint fill = ControlPainter.Fill(s.HoverColor)) canvas.DrawRect(body, fill);
                SKRect sep = IsColumn ? new SKRect(r.Left, r.Bottom - 1, r.Right, r.Bottom) : new SKRect(r.Right - 1, r.Top, r.Right, r.Bottom);
                using (SKPaint fill = ControlPainter.Fill(s.BorderColor)) canvas.DrawRect(chosen ? sep : RemoveEdge(sep), fill);
                if (chosen) using (SKPaint fill = ControlPainter.Fill(s.AccentColor)) canvas.DrawRect(Edge(r, false, 1), fill);
            }
            else if (chosen && !underlines)
            {
                // a box that goes on under the page: only what is on the strip is seen, over the border of the page
                SKRect seen = r;
                Reach(ref seen, 1);
                var box = new SKRect(r.Left + 0.5f, r.Top + 0.5f, r.Right - 0.5f, r.Bottom - 0.5f);
                Reach(ref box, s.CornerRadius + 4);
                canvas.Save();
                canvas.ClipRect(seen);
                using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(box, s.CornerRadius, s.CornerRadius, fill);
                using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1)) canvas.DrawRoundRect(box, s.CornerRadius, s.CornerRadius, line);
                canvas.Restore();
            }
            else if (over && enabled && !chosen)
                using (SKPaint fill = ControlPainter.Fill(s.HoverColor))
                    canvas.DrawRoundRect(new SKRect(r.Left + 2, r.Top + 2, r.Right - 2, r.Bottom - 2), s.CornerRadius, s.CornerRadius, fill);
            if (chosen && underlines && !s.Flat)
            {
                float inset = IsColumn ? 6 : s.PaddingX - 2;
                SKRect mark = placement == Dock.Top ? new SKRect(r.Left + inset, r.Bottom - 2, r.Right - inset, r.Bottom + 1)
                    : placement == Dock.Bottom ? new SKRect(r.Left + inset, r.Top - 1, r.Right - inset, r.Top + 2)
                    : placement == Dock.Left ? new SKRect(r.Right - 2, r.Top + inset, r.Right + 1, r.Bottom - inset)
                    : new SKRect(r.Left - 1, r.Top + inset, r.Left + 2, r.Bottom - inset);
                using (SKPaint fill = ControlPainter.Fill(s.AccentColor)) canvas.DrawRoundRect(mark, 1.5f, 1.5f, fill);
            }

            var item = page as TabItem;
            string header = HeaderOf(page);
            Color ink = !enabled ? s.DisabledTextColor : chosen ? s.SelectedTextColor : s.TextColor;
            bool mark2 = HasMark(page);
            float end = mark2 ? r.Right - CloseRoom : r.Right - s.PaddingX;
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, chosen && s.BoldSelected, ink))
            using (SKPaint small = ControlPainter.Text(s.FontName, s.FontSize - 1, false, ink.WithAlpha((byte)(ink.A * 0.7))))
            {
                float icon = item == null || item.Icon == null ? 0 : IconSize + (header.Length > 0 ? IconGap : 0);
                string description = item != null ? item.Description : null;
                float width = icon + text.MeasureText(header) + (string.IsNullOrEmpty(description) ? 0 : 5 + small.MeasureText(description));
                // at the left with a mark, flat or in a column; else in the middle
                float x = IsColumn || s.Flat || mark2 ? r.Left + s.PaddingX : r.MidX - width / 2;
                if (icon > 0) item.Icon.Draw(canvas, SKRect.Create((float)Math.Round(x), (float)Math.Round(r.MidY - IconSize / 2), IconSize, IconSize), ink, enabled);
                string shown = Fit(header, text, end - x - icon);
                ControlPainter.DrawTextMiddle(canvas, shown, x + icon, r.MidY, text);
                float after = x + icon + text.MeasureText(shown) + 5;
                if (!string.IsNullOrEmpty(description) && after < end - 12) ControlPainter.DrawTextMiddle(canvas, Fit(description, small, end - after), after, r.MidY, small);
            }
            if (!mark2) return;

            // the cross: on the chosen tab and the one under the mouse; a dot when changed, until the mouse is on it
            SKRect c = CloseOf(r);
            bool overCross = hoverClose == index && !vector;
            if (overCross) using (SKPaint fill = ControlPainter.Fill(s.HoverColor.WithAlpha((byte)Math.Min(255, s.HoverColor.A * 4)))) canvas.DrawRoundRect(c, 5, 5, fill);
            Color markInk = chosen ? s.SelectedTextColor : s.TextColor;
            if (item.IsModified && !overCross)
                using (SKPaint dot = ControlPainter.Fill(markInk)) canvas.DrawCircle(c.MidX, c.MidY, 4, dot);
            else if (item.CanClose && (chosen || over))
                using (SKPaint pen = ControlPainter.Stroke(markInk, 1.2f))
                {
                    pen.StrokeCap = SKStrokeCap.Round;
                    const float h = 4;
                    canvas.DrawLine(c.MidX - h, c.MidY - h, c.MidX + h, c.MidY + h, pen);
                    canvas.DrawLine(c.MidX - h, c.MidY + h, c.MidX + h, c.MidY - h, pen);
                }
        }

        // a rectangle of a tab without its band on the side of the page (the line under the strip shows there)
        private SKRect RemoveEdge(SKRect r)
        {
            SKRect band = Edge(r, true, 1);
            switch (placement)
            {
                case Dock.Top: return new SKRect(r.Left, r.Top, r.Right, band.Top);
                case Dock.Bottom: return new SKRect(r.Left, band.Bottom, r.Right, r.Bottom);
                case Dock.Left: return new SKRect(r.Left, r.Top, band.Left, r.Bottom);
                default: return new SKRect(band.Right, r.Top, r.Right, r.Bottom);
            }
        }

        // a text cut with "…" to fit in a width
        private static string Fit(string text, SKPaint paint, float width)
        {
            if (paint.MeasureText(text) <= width) return text;
            while (text.Length > 0 && paint.MeasureText(text + "…") > width) text = text.Substring(0, text.Length - 1);
            return text.Length == 0 ? "" : text + "…";
        }

        private void DrawArrow(SKCanvas canvas, SKRect r, bool next, bool enabled, bool over)
        {
            TabStyle s = Style;
            if (over && enabled)
                using (SKPaint fill = ControlPainter.Fill(s.HoverColor))
                    canvas.DrawRoundRect(new SKRect(r.Left + 2, r.Top + 3, r.Right - 2, r.Bottom - 3), s.CornerRadius, s.CornerRadius, fill);
            float d = next ? 1 : -1, x = r.MidX, y = r.MidY;
            using (SKPaint line = ControlPainter.Stroke(enabled ? s.TextColor : s.DisabledTextColor, 1.5f))
            using (var path = new SKPath())
            {
                if (IsColumn) { path.MoveTo(x - 4, y - 2 * d); path.LineTo(x, y + 2 * d); path.LineTo(x + 4, y - 2 * d); }
                else { path.MoveTo(x - 2 * d, y - 4); path.LineTo(x + 2 * d, y); path.LineTo(x - 2 * d, y + 4); }
                canvas.DrawPath(path, line);
            }
        }
    }
}
