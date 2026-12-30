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
    /// What opened a menu (a <see cref="Menu"/>, a <see cref="DropDownButton"/>): it sees the mouse outside the menu's
    /// panels first, to switch to another menu or close this one.
    /// </summary>
    internal interface IMenuOwner
    {
        /// <summary>Returns true when it handled <paramref name="action"/> (outside the panels of <paramref name="menu"/>).</summary>
        bool OnPointerOutside(ContextMenu menu, IMouseAction action);
    }

    /// <summary>
    /// A menu drawn in the figure: a panel of <see cref="MenuItem"/>s with check marks, shortcuts, separators and
    /// submenus, in the look of a <see cref="MenuStyle"/>. Open it with <see cref="Show(Figure, IEnumerable{MenuItem}, Pixel, MenuStyle)"/>; it closes when an item is
    /// chosen, on a click outside it, or with Escape. The arrow keys move through it, Enter chooses. One higher than the
    /// figure scrolls: with the wheel, the arrow keys, or dragging it. While it is open it
    /// takes the mouse and the keys of the whole figure. The context menu of the figure is one
    /// (<see cref="UserInputProcessor.DrawsContextMenus"/>).
    /// </summary>
    public class ContextMenu : FigureElement, ISkiaRenderable, IInputElement, IHoverable, IBackdropBlur, IPopup
    {
        private sealed class Level
        {
            public List<MenuItem> Items;
            public SKRect Rect;
            public float[] Tops;
            public int Hover = -1;
            public bool HasChecks;
            public float IconWidth;
            public float Full;     // the height it wants; more than its rectangle has: it scrolls
            public float Offset;   // how far it is scrolled

            public float MaxOffset { get { return Math.Max(0, Full - Rect.Height); } }

            public void ScrollTo(float offset) { Offset = Math.Max(0, Math.Min(MaxOffset, offset)); }
        }

        private readonly List<Level> levels = new List<Level>();
        private MenuItem pressedItem;
        private PixelRect arrangedFor;

        /// <summary>A menu with no items yet, for a page: they go inside it.</summary>
        public ContextMenu() : this(new MenuItem[0]) { }

        /// <summary>A menu of <paramref name="items"/> (not shown yet: see <see cref="Show(Figure, IEnumerable{MenuItem}, Pixel, MenuStyle)"/>).</summary>
        public ContextMenu(IEnumerable<MenuItem> items, MenuStyle style = null)
        {
            Items = new List<MenuItem>(items ?? Enumerable.Empty<MenuItem>());
            if (style != null) Style = style;
            Placement = PopupPlacement.Instance;   // it takes the whole figure, a ribbon too: a click anywhere else closes it
            IsExported = false;
        }

        /// <summary>The items.</summary>
        public List<MenuItem> Items { get; private set; }

        /// <summary>The look.</summary>
        public MenuStyle Style { get { return styleValue; } set { SetProperty(ref styleValue, value); SetByHand("Style"); } }
        private MenuStyle styleValue = MenuStyle.Light();

        /// <summary>Where the menu's top left corner goes, in figure pixels (it moves to stay in the figure).</summary>
        public Pixel Anchor { get { return anchorValue; } set { SetProperty(ref anchorValue, value); } }
        private Pixel anchorValue;

        /// <summary>
        /// When it opens below something (a button), the top of that thing: a menu with no room below opens above
        /// it, ending here. NaN: above the anchor.
        /// </summary>
        public float FlipTop { get { return flipTop; } set { SetProperty(ref flipTop, value); } }
        private float flipTop = float.NaN;

        /// <summary>
        /// The thing it opens from (a title, a button), in figure pixels: when set, the menu opens beside it toward
        /// <see cref="OpensToward"/>, or on the other side where there is no room, and <see cref="Anchor"/> is not used.
        /// </summary>
        public PixelRect? OpenedFrom { get { return openedFrom; } set { SetProperty(ref openedFrom, value); } }
        private PixelRect? openedFrom;

        /// <summary>The side of <see cref="OpenedFrom"/> it opens on (below by default; above for a bar at the bottom).</summary>
        public Dock OpensToward { get { return opensToward; } set { SetProperty(ref opensToward, value); } }
        private Dock opensToward = Dock.Bottom;

        /// <summary>True while it is shown.</summary>
        public bool IsOpen { get { return Figure != null; } }

        /// <summary>Raised when the menu closes (an item chosen or not).</summary>
        public event EventHandler Closed;

        internal IMenuOwner Owner { get; set; }

        float IBackdropBlur.BackdropBlur { get { return Style.BackdropBlur; } }

        IEnumerable<SKRoundRect> IBackdropBlur.BackdropShapes
        {
            get
            {
                Arrange();
                foreach (Level level in levels) yield return new SKRoundRect(level.Rect, Style.CornerRadius);
            }
        }

        bool IPopup.IsPopup { get { return true; } }

        Pixel IPopup.PopupAnchor
        {
            get { return OpenedFrom.HasValue ? new Pixel(OpenedFrom.Value.Left, OpenedFrom.Value.Top) : Anchor; }
        }

        SKRect IPopup.PopupBounds
        {
            get
            {
                Arrange();
                SKRect all = SKRect.Empty;
                foreach (Level level in levels) all = all.IsEmpty ? level.Rect : SKRect.Union(all, level.Rect);
                if (all.IsEmpty) return all;
                float shadow = ControlPainter.ShadowRoom(Style.ShadowColor, Style.ShadowBlur, Style.ShadowOffsetY);
                all.Inflate(shadow, shadow);
                return all;
            }
        }

        // the room the panels have: the figure, or the screen where the host shows popups outside the figure
        private PixelRect Room
        {
            get { return Figure != null && Figure.PopupArea != null ? Figure.PopupArea(((IPopup)this).PopupAnchor) : LastRect; }
        }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return PopupZIndex; } }

        /// <summary>
        /// Opens a menu of <paramref name="items"/> at <paramref name="at"/> in <paramref name="figure"/>, closing any
        /// other drawn menu. Returns it.
        /// </summary>
        public static ContextMenu Show(Figure figure, IEnumerable<MenuItem> items, Pixel at, MenuStyle style = null)
        {
            return Show(figure, items, at, style, null);
        }

        // opened by a control: drawn above it, even in a dialog
        internal static ContextMenu Show(Figure figure, IEnumerable<MenuItem> items, Pixel at, MenuStyle style, FigureElement opener)
        {
            var menu = new ContextMenu(items, style) { Anchor = at, Opener = opener };
            menu.Show(figure);
            return menu;
        }

        // opened by a control from one of its parts, beside it toward a side
        internal static ContextMenu Show(Figure figure, IEnumerable<MenuItem> items, SKRect from, Dock toward, MenuStyle style, FigureElement opener)
        {
            var menu = new ContextMenu(items, style)
            {
                Anchor = new Pixel(from.Left, from.Bottom), Opener = opener,
                OpenedFrom = new PixelRect(from.Left, from.Right, from.Bottom, from.Top), OpensToward = toward,
            };
            menu.Show(figure);
            return menu;
        }

        /// <summary>Opens this menu in <paramref name="figure"/> at <see cref="Anchor"/>, closing any other drawn menu.</summary>
        public void Show(Figure figure)
        {
            if (figure == null) throw new ArgumentNullException(nameof(figure));
            foreach (ContextMenu other in figure.Elements.OfType<ContextMenu>().ToArray()) other.Close();
            openings++;
            foreach (MenuItem item in Items) item.Attach(this);   // the items' bindings: their texts before the panel is measured
            levels.Clear();
            pressedItem = null;
            arrangedFor = default(PixelRect);
            figure.Add(this, PopupPlacement.Instance);
            figure.Layout(figure.Input.Width, figure.Input.Height);   // its rectangle is known at once (to place the panels)
            figure.InvalidateFrame();   // opened from code, it asks for the frame that shows it
        }

        /// <summary>
        /// Opens it for <paramref name="owner"/> (the element whose <see cref="FigureElement.ContextMenu"/> it is): at
        /// <paramref name="at"/>, or below the element when it was opened from the keyboard. Its items take the owner's
        /// data context; its look is the figure's context menus' unless set.
        /// </summary>
        internal void Open(FigureElement owner, Pixel at, bool fromKeyboard, PixelRect? near = null)
        {
            Figure figure = owner.Figure;
            if (figure == null) return;
            Close();   // open already: once more, for this owner
            if (!IsSetByHand("Style") && figure.Input != null) styleValue = figure.Input.ContextMenuStyle;
            Opener = owner;
            if (fromKeyboard)
            {
                PixelRect r = near ?? owner.LastRect;
                Anchor = new Pixel(r.Left, r.Bottom);
                OpenedFrom = r;
                OpensToward = Dock.Bottom;
            }
            else
            {
                Anchor = at;
                OpenedFrom = null;
            }
            Show(figure);
        }

        /// <summary>
        /// The element it was opened for, as Avalonia's PlacementTarget: the control whose <see cref="FigureElement.ContextMenu"/>
        /// it is (one menu may serve several), or the control that opened it otherwise; kept while a chosen item runs, null
        /// once the menu is done with.
        /// </summary>
        public FigureElement PlacementTarget { get { return Opener; } }

        /// <summary>Closes the menu.</summary>
        public void Close()
        {
            Figure figure = Figure;
            if (figure == null) return;
            figure.Remove(this);
            if (!choosing) Release();   // nor the control, nor its data, kept by a menu that stays
            levels.Clear();
            figure.InvalidateFrame();
            RaiseChanged(Closed);
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }   // being hoverable, it hides what is below from the mouse
        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { }

        #region Layout

        private void Arrange()
        {
            PixelRect area = Room;
            if (levels.Count > 0 && Same(area, arrangedFor)) return;
            arrangedFor = area;
            levels.Clear();
            if (Items.Count == 0) return;
            Level root = Measure(Items, area.Height);
            float w = root.Rect.Width, h = root.Rect.Height;
            float x = Anchor.X, y = Anchor.Y;
            if (OpenedFrom.HasValue) Beside(OpenedFrom.Value, area, w, h, out x, out y);
            else
            {
                if (x + w > area.Right) x = Math.Max(area.Left, x - w);
                if (y + h > area.Bottom)
                    y = Math.Max(area.Top, (float.IsNaN(FlipTop) ? y : FlipTop) - h);
            }
            root.Rect = SKRect.Create(x, y, w, h);
            levels.Add(root);
        }

        // beside the opener, toward OpensToward or on the other side where there is no room, and kept in the figure
        private void Beside(PixelRect from, PixelRect area, float w, float h, out float x, out float y)
        {
            switch (OpensToward)
            {
                case Dock.Top:
                    x = from.Left;
                    y = from.Top - 1 - h;
                    if (y < area.Top && from.Bottom + 1 + h <= area.Bottom) y = from.Bottom + 1;
                    break;
                case Dock.Right:
                    x = from.Right + 1;
                    y = from.Top;
                    if (x + w > area.Right && from.Left - 1 - w >= area.Left) x = from.Left - 1 - w;
                    break;
                case Dock.Left:
                    x = from.Left - 1 - w;
                    y = from.Top;
                    if (x < area.Left && from.Right + 1 + w <= area.Right) x = from.Right + 1;
                    break;
                default:
                    x = from.Left;
                    y = from.Bottom + 1;
                    if (y + h > area.Bottom && from.Top - 1 - h >= area.Top) y = from.Top - 1 - h;
                    break;
            }
            x = Math.Max(area.Left, Math.Min(x, area.Right - w));
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - h));
        }

        private static bool Same(PixelRect a, PixelRect b)
        {
            return a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;
        }

        private Level Measure(List<MenuItem> items, float room)
        {
            var level = new Level { Items = items, Tops = new float[items.Count + 1], HasChecks = items.Any(i => i != null && i.IsChecked.HasValue) };
            level.IconWidth = items.Where(i => i != null && i.Icon != null).Select(i => i.IconWidth > 0 ? i.IconWidth : Style.ItemHeight - 12).DefaultIfEmpty(0).Max();
            float width = 0, y = Style.Inset;
            bool arrows = items.Any(i => i != null && i.HasSubMenu);
            using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor))
            {
                for (int i = 0; i < items.Count; i++)
                {
                    level.Tops[i] = y;
                    MenuItem item = items[i];
                    if (item == null || item.IsSeparator) { y += Style.SeparatorHeight; continue; }
                    float w = text.MeasureText(item.Header);
                    if (!string.IsNullOrEmpty(item.InputGesture)) w += 28 + text.MeasureText(item.InputGesture);
                    width = Math.Max(width, w);
                    y += Style.ItemHeight;
                }
            }
            level.Tops[items.Count] = y;
            float left = (level.HasChecks ? Style.ItemHeight - 6 : 0) + (level.IconWidth > 0 ? level.IconWidth + 8 : 0);
            float right = arrows ? 18 : 0;
            float total = Math.Max(Style.MinWidth, width + left + right + 2 * Style.PaddingX + 2 * Style.Inset);
            level.Full = y + Style.Inset;
            level.Rect = SKRect.Create(0, 0, (float)Math.Ceiling(total), Math.Min(level.Full, Math.Max(Style.ItemHeight, room - 2)));
            return level;
        }

        private SKRect ItemRect(Level level, int i)
        {
            float y = level.Rect.Top - level.Offset, bottom = level.Tops[i] + (IsSeparator(level.Items[i]) ? Style.SeparatorHeight : Style.ItemHeight);
            return new SKRect(level.Rect.Left + Style.Inset, y + level.Tops[i], level.Rect.Right - Style.Inset, y + bottom);
        }

        private static bool IsSeparator(MenuItem item) { return item == null || item.IsSeparator; }

        private static bool CanUse(MenuItem item) { return item != null && !item.IsSeparator && item.IsEnabled; }

        /// <summary>The level and item under <paramref name="pixel"/>: level -1 outside every panel, item -1 on a panel's edge or a separator.</summary>
        private void Find(Pixel pixel, out int level, out int item)
        {
            for (int k = levels.Count - 1; k >= 0; k--)
            {
                Level l = levels[k];
                if (!l.Rect.Contains(pixel.X, pixel.Y)) continue;
                level = k;
                for (int i = 0; i < l.Items.Count; i++)
                    if (!IsSeparator(l.Items[i]) && ItemRect(l, i).Contains(pixel.X, pixel.Y)) { item = i; return; }
                item = -1;
                return;
            }
            level = -1;
            item = -1;
        }

        /// <summary>Points level <paramref name="k"/> at item <paramref name="i"/>, opening its submenu (closing deeper ones).</summary>
        private void Point(int k, int i)
        {
            Level l = levels[k];
            bool same = l.Hover == i && levels.Count > k + 1;
            l.Hover = i;
            if (same) return;
            if (levels.Count > k + 1) levels.RemoveRange(k + 1, levels.Count - k - 1);
            MenuItem item = i >= 0 ? l.Items[i] : null;
            if (item == null || !item.IsEnabled || !item.HasSubMenu) return;
            Level sub = Measure(item.Items, arrangedFor.Height);
            SKRect row = ItemRect(l, i);
            float w = sub.Rect.Width, h = sub.Rect.Height;
            float x = l.Rect.Right - 2;
            if (x + w > arrangedFor.Right) x = Math.Max(arrangedFor.Left, l.Rect.Left - w + 2);
            float y = row.Top - Style.Inset;
            if (y + h > arrangedFor.Bottom) y = Math.Max(arrangedFor.Top, arrangedFor.Bottom - h);
            sub.Rect = SKRect.Create(x, y, w, h);
            levels.Add(sub);
        }

        #endregion

        #region Input

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            Arrange();
            if (levels.Count == 0) { Close(); return InputResult.Done; }

            var key = action as KeyDown;
            if (key != null) return OnKey(input, key.Key);
            if (action is IKeyboardAction) return InputResult.Consumed;

            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;   // the mouse leaving the figure: nothing to do
            int k, i;
            Find(mouse.Pixel, out k, out i);
            if (k < 0 && Owner != null && Owner.OnPointerOutside(this, mouse)) return InputResult.Done;

            var button = mouse as IMouseButtonAction;
            if (button == null)
            {
                if (!(mouse is MouseMove))
                {
                    // the wheel
                    if (k >= 0) Scroll(k, mouse is MouseWheelUp ? -2 * Style.ItemHeight : 2 * Style.ItemHeight);
                    return InputResult.Consumed;
                }
                if (dragged != null)
                {
                    // held and moved: a list that scrolls follows the finger, and nothing is chosen
                    float moved = mouse.Pixel.Y - dragFrom;
                    if (pressedItem != null && Math.Abs(moved) < 6) return InputResult.Consumed;
                    pressedItem = null;
                    dragged.ScrollTo(dragOffset - moved);
                    dragged.Hover = -1;
                    Invalidate();
                    return InputResult.Consumed;
                }
                if (Hover(k, i)) Invalidate();   // only the menu changed
                return InputResult.Consumed;
            }
            if (button.IsPressed)
            {
                if (k < 0) { Close(); return InputResult.Done; }   // a click outside closes it, and goes nowhere else
                pressedItem = i >= 0 ? levels[k].Items[i] : null;
                dragged = levels[k].MaxOffset > 0 ? levels[k] : null;
                dragFrom = mouse.Pixel.Y;
                dragOffset = levels[k].Offset;
                return InputResult.Consumed;
            }
            dragged = null;
            // released: chosen when pressed and released on the same item
            MenuItem released = k >= 0 && i >= 0 ? levels[k].Items[i] : null;
            bool chosen = released != null && released == pressedItem;
            pressedItem = null;
            if (!chosen) return InputResult.Consumed;
            if (released.HasSubMenu) { Point(k, i); return InputResult.Done; }   // a submenu: opens on a click too (touch)
            Choose(input, released);
            return InputResult.Done;
        }

        private Level dragged;
        private float dragFrom, dragOffset;

        private void Scroll(int k, float by)
        {
            Level l = levels[k];
            float before = l.Offset;
            l.ScrollTo(before + by);
            if (l.Offset == before) return;
            l.Hover = -1;
            if (levels.Count > k + 1) levels.RemoveRange(k + 1, levels.Count - k - 1);
            Invalidate();
        }

        // scrolls so that the highlighted item is seen
        private void Reveal(Level l)
        {
            if (l.Hover < 0 || l.MaxOffset <= 0) return;
            float top = l.Tops[l.Hover], bottom = top + Style.ItemHeight, edge = Style.ItemHeight;
            if (top - edge < l.Offset) l.ScrollTo(top - edge);
            else if (bottom + edge > l.Offset + l.Rect.Height) l.ScrollTo(bottom + edge - l.Rect.Height);
        }

        private bool Hover(int k, int i)
        {
            if (k < 0)
            {
                // outside: the deepest panel forgets its highlight; the items that opened submenus keep theirs
                Level last = levels[levels.Count - 1];
                if (last.Hover < 0) return false;
                last.Hover = -1;
                return true;
            }
            Level l = levels[k];
            if (l.Hover == i && levels.Count == k + 1 + (OpensSubmenu(l, i) ? 1 : 0)) return false;
            if (i < 0)
            {
                // on a separator or the panel's edge: keep an open submenu, just drop deeper highlights
                if (levels.Count > k + 1) return false;
                l.Hover = -1;
                return true;
            }
            Point(k, i);
            return true;
        }

        private static bool OpensSubmenu(Level l, int i)
        {
            return i >= 0 && l.Items[i] != null && l.Items[i].IsEnabled && l.Items[i].HasSubMenu;
        }

        private InputResult OnKey(UserInputProcessor input, Key key)
        {
            Level deepest = levels[levels.Count - 1];
            if (key.Equals(AtlasPlot.Interactivity.Key.Escape))
            {
                if (levels.Count > 1) levels.RemoveAt(levels.Count - 1);
                else Close();
            }
            else if (key.Equals(AtlasPlot.Interactivity.Key.Down) || key.Equals(AtlasPlot.Interactivity.Key.Up))
            {
                int step = key.Equals(AtlasPlot.Interactivity.Key.Down) ? 1 : -1, n = deepest.Items.Count;
                int i = deepest.Hover;
                for (int tries = 0; tries < n; tries++)
                {
                    i = ((i < 0 && step < 0 ? n : i) + step + n) % n;
                    if (CanUse(deepest.Items[i])) break;
                }
                deepest.Hover = i;
                Reveal(deepest);
            }
            else if (key.Equals(AtlasPlot.Interactivity.Key.Right))
            {
                int k = levels.Count - 1;
                if (OpensSubmenu(deepest, deepest.Hover))
                {
                    Point(k, deepest.Hover);
                    Level sub = levels[levels.Count - 1];
                    sub.Hover = sub.Items.FindIndex(CanUse);
                }
            }
            else if (key.Equals(AtlasPlot.Interactivity.Key.Left))
            {
                if (levels.Count > 1) levels.RemoveAt(levels.Count - 1);
            }
            else if (key.Equals(AtlasPlot.Interactivity.Key.Enter) || key.Equals(AtlasPlot.Interactivity.Key.Space))
            {
                int i = deepest.Hover;
                if (i >= 0 && CanUse(deepest.Items[i]))
                {
                    if (OpensSubmenu(deepest, i)) return OnKey(input, AtlasPlot.Interactivity.Key.Right);
                    Choose(input, deepest.Items[i]);
                }
            }
            return InputResult.Done;
        }

        private void Choose(UserInputProcessor input, MenuItem item)
        {
            if (!CanUse(item)) return;
            if (item.StaysOpenOnClick)
            {
                // a check box of a list: flipped, its action run now, the menu still open
                if (item.IsChecked.HasValue) item.IsChecked = !item.IsChecked.Value;
                Action now = item.Action;
                if (now != null) now();
                Invalidate();
                return;
            }
            // closed, but its items keep their bindings, data context and control until the action ends (later, when the
            // control defers it): only then is all that let go
            choosing = true;
            try { Close(); }
            finally { choosing = false; }
            if (item.IsChecked.HasValue) item.IsChecked = !item.IsChecked.Value;
            Action run = item.Action;
            int opened = openings;
            input.RunMenuAction(() =>
            {
                try { if (run != null) run(); }
                finally { if (opened == openings && Figure == null) Release(); }
            });
        }

        private bool choosing;   // closing to run an item: what the items read is kept until it ran
        private int openings;    // counts the openings: an action of an earlier one does not let go of a newer one

        // the menu closed and done with: the items' bindings and the control that opened it let go
        private void Release()
        {
            foreach (MenuItem item in Items) item.Detach();
            Opener = null;
        }

        /// <summary>Highlights the checked item, or the first one that can be chosen.</summary>
        internal void PointAtChecked()
        {
            Arrange();
            if (levels.Count == 0) return;
            Level root = levels[0];
            int at = root.Items.FindIndex(i => CanUse(i) && i.IsChecked == true);
            root.Hover = at >= 0 ? at : root.Items.FindIndex(CanUse);
            Reveal(root);
        }

        /// <summary>Highlights the item at <paramref name="pixel"/> (opening its submenu) as if the mouse were there: for tests and recipes.</summary>
        public void PointAt(Pixel pixel)
        {
            Arrange();
            int k, i;
            Find(pixel, out k, out i);
            Hover(k, i);
        }

        /// <summary>The rectangle of the item showing <paramref name="text"/> in the open panels (empty when not shown): for tests and recipes.</summary>
        public PixelRect ItemRect(string text)
        {
            Arrange();
            foreach (Level l in levels)
                for (int i = 0; i < l.Items.Count; i++)
                    if (l.Items[i] != null && l.Items[i].Header == text)
                    {
                        SKRect r = ItemRect(l, i);
                        return new PixelRect(r.Left, r.Right, r.Bottom, r.Top);
                    }
            return default(PixelRect);
        }

        /// <summary>The rectangle of <paramref name="item"/> in the open panels (empty when not shown): for the designer.</summary>
        internal PixelRect ItemRect(MenuItem item)
        {
            Arrange();
            foreach (Level l in levels)
                for (int i = 0; i < l.Items.Count; i++)
                    if (l.Items[i] == item)
                    {
                        SKRect r = ItemRect(l, i);
                        return new PixelRect(r.Left, r.Right, r.Bottom, r.Top);
                    }
            return default(PixelRect);
        }

        /// <summary>The rectangle of its first panel (empty when closed): for the designer.</summary>
        internal PixelRect PanelRect
        {
            get
            {
                Arrange();
                if (levels.Count == 0) return default(PixelRect);
                SKRect r = levels[0].Rect;
                return new PixelRect(r.Left, r.Right, r.Bottom, r.Top);
            }
        }

        #endregion

        #region Drawing

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            Arrange();
            foreach (Level level in levels) DrawLevel(canvas, level);
        }

        private void DrawLevel(SKCanvas canvas, Level level)
        {
            MenuStyle s = Style;
            SKRect panel = level.Rect;
            using (var shape = new SKRoundRect(panel, s.CornerRadius))
                ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, s.ShadowBlur, s.ShadowOffsetY);
            using (SKPaint fill = ControlPainter.Fill(s.FillColor))
                canvas.DrawRoundRect(panel, s.CornerRadius, s.CornerRadius, fill);
            if (s.BorderWidth > 0 && s.BorderColor.A > 0)
            {
                float inset = s.BorderWidth / 2;
                using (SKPaint border = ControlPainter.Stroke(s.BorderColor, s.BorderWidth))
                    canvas.DrawRoundRect(new SKRect(panel.Left + inset, panel.Top + inset, panel.Right - inset, panel.Bottom - inset), s.CornerRadius, s.CornerRadius, border);
            }

            bool scrolls = level.MaxOffset > 0;
            if (scrolls)
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(panel.Left, panel.Top + 1, panel.Right, panel.Bottom - 1));
            }
            float checkColumn = level.HasChecks ? s.ItemHeight - 6 : 0;
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor))
            using (SKPaint shortcut = ControlPainter.Text(s.FontName, s.FontSize, false, s.ShortcutColor, SKTextAlign.Right))
            {
                for (int i = 0; i < level.Items.Count; i++)
                {
                    MenuItem item = level.Items[i];
                    SKRect row = ItemRect(level, i);
                    if (row.Bottom < panel.Top || row.Top > panel.Bottom) continue;
                    if (IsSeparator(item))
                    {
                        float y = (float)Math.Round(row.MidY) + 0.5f;
                        using (var line = new SKPaint { Color = ControlPainter.Sk(s.SeparatorColor), StrokeWidth = 1, IsAntialias = false })
                            canvas.DrawLine(row.Left + 4, y, row.Right - 4, y, line);
                        continue;
                    }
                    bool hot = level.Hover == i && item.IsEnabled;
                    if (hot)
                        using (SKPaint highlight = ControlPainter.Fill(s.HoverFillColor))
                            canvas.DrawRoundRect(row, s.ItemCornerRadius, s.ItemCornerRadius, highlight);
                    Color color = !item.IsEnabled ? s.DisabledTextColor : hot ? s.HoverTextColor : s.TextColor;
                    text.Color = ControlPainter.Sk(color);
                    float x = row.Left + s.PaddingX;
                    if (item.ShowsCheckBox)
                    {
                        float size = Math.Min(16, row.Height - 8);
                        var box = SKRect.Create(x - 2, row.MidY - size / 2, size, size);
                        bool on = item.IsChecked == true || item.IsIndeterminate;
                        Color accent = item.IsEnabled ? s.CheckColor : s.DisabledTextColor;
                        if (on) using (SKPaint fill = ControlPainter.Fill(accent)) canvas.DrawRoundRect(box, 3, 3, fill);
                        else using (SKPaint line = ControlPainter.Stroke(item.IsEnabled ? s.TextColor : s.DisabledTextColor, 1)) canvas.DrawRoundRect(SKRect.Inflate(box, -0.5f, -0.5f), 3, 3, line);
                        if (item.IsChecked == true) ControlPainter.DrawCheck(canvas, SKRect.Inflate(box, -2, -2), new Color(255, 255, 255), 2);
                        else if (item.IsIndeterminate)
                            using (SKPaint dash = ControlPainter.Stroke(new Color(255, 255, 255), 2)) canvas.DrawLine(box.Left + 4, box.MidY, box.Right - 4, box.MidY, dash);
                    }
                    else if (item.IsChecked == true)
                    {
                        float size = Math.Min(16, row.Height - 8);
                        var box = SKRect.Create(x - 2, row.MidY - size / 2, size, size);
                        ControlPainter.DrawCheck(canvas, box, hot ? s.HoverTextColor : item.IsEnabled ? s.CheckColor : s.DisabledTextColor, 2);
                    }
                    float textX = x + checkColumn;
                    if (level.IconWidth > 0)
                    {
                        if (item.Icon != null)
                        {
                            float iw = item.IconWidth > 0 ? item.IconWidth : s.ItemHeight - 12;
                            var icon = SKRect.Create(textX, row.MidY - (s.ItemHeight - 12) / 2, iw, s.ItemHeight - 12);
                            canvas.Save();
                            canvas.ClipRect(icon);
                            if (item.IsEnabled || item.IconSource == null) item.Icon(canvas, icon);
                            else item.IconSource.Draw(canvas, icon, s.DisabledTextColor, false);
                            canvas.Restore();
                        }
                        textX += level.IconWidth + 8;
                    }
                    ControlPainter.DrawTextMiddle(canvas, item.Header, textX, row.MidY, text);
                    Color secondary = !item.IsEnabled ? s.DisabledTextColor : hot ? s.HoverTextColor : s.ShortcutColor;
                    shortcut.Color = ControlPainter.Sk(secondary);
                    if (item.HasSubMenu)
                    {
                        // a chevron for a submenu
                        float cx = row.Right - s.PaddingX + 2, cy = row.MidY;
                        using (SKPaint arrow = ControlPainter.Stroke(secondary, 1.6f))
                        using (var path = new SKPath())
                        {
                            path.MoveTo(cx - 3, cy - 4);
                            path.LineTo(cx + 1, cy);
                            path.LineTo(cx - 3, cy + 4);
                            canvas.DrawPath(path, arrow);
                        }
                    }
                    else if (!string.IsNullOrEmpty(item.InputGesture))
                        ControlPainter.DrawTextMiddle(canvas, item.InputGesture, row.Right - s.PaddingX, row.MidY, shortcut);
                }
            }
            if (!scrolls) return;
            // a thumb, as in a panel that scrolls
            float length = Math.Max(20, panel.Height * panel.Height / level.Full), at = (panel.Height - 8 - length) * level.Offset / level.MaxOffset;
            using (SKPaint thumb = ControlPainter.Fill(s.ShortcutColor.WithAlpha(140)))
                canvas.DrawRoundRect(SKRect.Create(panel.Right - 7, panel.Top + 4 + at, 4, length), 2, 2, thumb);
            canvas.Restore();
        }

        #endregion
    }
}
