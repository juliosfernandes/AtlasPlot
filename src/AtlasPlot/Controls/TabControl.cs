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
        /// <summary>Corner radius of the tabs and of the page.</summary>
        public float CornerRadius { get; set; } = 4;

        /// <summary>A copy to change without touching this one.</summary>
        public TabStyle Clone() { return (TabStyle)MemberwiseClone(); }

        /// <summary>A white page.</summary>
        public static TabStyle Light() { return new TabStyle(); }

        /// <summary>A dark page.</summary>
        public static TabStyle Dark()
        {
            return new TabStyle
            {
                FillColor = new Color(41, 41, 41), BorderColor = new Color(61, 61, 61), TextColor = new Color(214, 214, 214), SelectedTextColor = new Color(245, 245, 245),
                DisabledTextColor = new Color(92, 92, 92), HoverColor = new Color(255, 255, 255, 18), AccentColor = new Color(71, 158, 245),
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
        public bool IsEnabled { get { return enabled; } set { SetProperty(ref enabled, value); ChangedTab(); } }
        private bool enabled = true;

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

    /// <summary>
    /// Pages one over the other, one shown at a time, chosen by the tabs along an edge (<see cref="TabStripPlacement"/>):
    /// <c>tabs.Items.Add(new TabItem("General", panel))</c>. A click on a tab shows its page; with the keyboard, the arrows,
    /// Home and End do. Tabs that do not fit scroll, with the wheel or the two arrows at their end. The first page is shown
    /// until another is chosen (<see cref="SelectedIndex"/>, <see cref="SelectedItem"/>); <see cref="SelectionChanged"/> tells of it.
    /// </summary>
    public class TabControl : Panel, IInputElement, IHoverable
    {
        private const float ArrowSize = 22, IconSize = 16, IconGap = 6;
        private const int BackArrow = -2, NextArrow = -3;

        private FigureElement selected;
        private int selectedAt;            // where it was: what is chosen when it is taken out
        private int? wanted;               // an index chosen before the page was added
        private float offset;              // how far the tabs are scrolled
        private bool showSelected = true;  // the tabs scroll to the chosen one the next time they are placed
        private int hover = -1;            // a tab, or an arrow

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

        /// <summary>Raised when another page is shown, by the user or from code.</summary>
        public event EventHandler SelectionChanged;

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
            if (wanted.HasValue && wanted.Value < Children.Count)
            {
                int index = wanted.Value;
                wanted = null;
                Choose(Children[index]);
            }
            else if (selected == null || !Children.Contains(selected)) Choose(Children.Count == 0 ? null : Children[Math.Min(selectedAt, Children.Count - 1)]);
            else selectedAt = Children.IndexOf(selected);
            hover = -1;
        }

        /// <inheritdoc/>
        protected internal override bool ShowsChild(FigureElement child) { return child == selected; }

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

        private float WidthOf(FigureElement page, SKPaint text)
        {
            var item = page as TabItem;
            string header = HeaderOf(page);
            float icon = item == null || item.Icon == null ? 0 : IconSize + (header.Length > 0 ? IconGap : 0);
            return (float)Math.Ceiling(text.MeasureText(header) + icon + 2 * Style.PaddingX);
        }

        private float[] Widths()
        {
            // as wide as in bold, so that no tab moves when another is chosen
            using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, true, Style.TextColor))
                return Children.Select(c => c.IsVisible ? WidthOf(c, text) : 0).ToArray();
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
            foreach (FigureElement c in Children) place(c, Room(page.Left + 1, page.Top + 1, page.Width - 2, page.Height - 2));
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
                if (!button.IsPressed) return InputResult.Consumed;
                if (part >= 0 && CanChoose(Children[part])) SelectedItem = Children[part];
                else if (part == BackArrow || part == NextArrow) Scroll(part == NextArrow ? 1 : -1);
                return InputResult.Done;
            }
            if (action is MouseWheelUp || action is MouseWheelDown)
            {
                Tabs t = Place(LastRect);
                if (t.MaxOffset <= 0 || !t.Strip.Contains(mouse.Pixel.X, mouse.Pixel.Y)) return InputResult.None;
                Scroll(action is MouseWheelDown ? 1 : -1);
                return InputResult.Done;
            }
            if (mouse is MouseMove && part != hover) { hover = part; Invalidate(); }
            return mouse is MouseMove ? InputResult.Consumed : InputResult.None;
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

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -1; Invalidate(); }

        #endregion

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            base.Render(canvas, rect, options);
            TabStyle s = Style;
            Tabs t = Place(rect);
            DrawPage(canvas, t.Page);
            canvas.Save();
            SKRect seen = t.View;
            Reach(ref seen, 1);   // over the border of the page
            canvas.ClipRect(seen);
            for (int i = 0; i < t.Rects.Length; i++)
                if (!t.Rects[i].IsEmpty) DrawTab(canvas, t.Rects[i], Children[i], hover == i && !options.Vector);
            canvas.Restore();
            if (t.MaxOffset > 0)
            {
                DrawArrow(canvas, t.Back, false, offset > 0, hover == BackArrow && !options.Vector);
                DrawArrow(canvas, t.Next, true, offset < t.MaxOffset, hover == NextArrow && !options.Vector);
            }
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

        private void DrawTab(SKCanvas canvas, SKRect r, FigureElement page, bool over)
        {
            TabStyle s = Style;
            bool chosen = page == selected, enabled = CanChoose(page);
            if (chosen && !underlines)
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
            if (chosen && underlines)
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
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, chosen, ink))
            {
                float icon = item == null || item.Icon == null ? 0 : IconSize + (header.Length > 0 ? IconGap : 0);
                float x = IsColumn ? r.Left + s.PaddingX : r.MidX - (icon + text.MeasureText(header)) / 2;
                if (icon > 0) item.Icon.Draw(canvas, SKRect.Create((float)Math.Round(x), (float)Math.Round(r.MidY - IconSize / 2), IconSize, IconSize), ink, enabled);
                ControlPainter.DrawTextMiddle(canvas, header, x + icon, r.MidY, text);
            }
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
