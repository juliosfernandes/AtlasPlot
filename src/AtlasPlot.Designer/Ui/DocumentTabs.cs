using System;
using System.Collections.Generic;
using AtlasPlot.Controls;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>A tab of <see cref="DocumentTabs"/>: a view open.</summary>
    public sealed class TabOfDocument
    {
        /// <summary>The name shown.</summary>
        public string Title { get; set; }

        /// <summary>Shown after the title, dimmer: the folder, when two tabs have the same title (null: nothing).</summary>
        public string Description { get; set; }

        /// <summary>Shown when the pointer rests on it: the path of the file.</summary>
        public string ToolTip { get; set; }

        /// <summary>Changed and not saved: a dot in place of the cross, until the pointer is over it.</summary>
        public bool IsDirty { get; set; }

        /// <summary>The icon before the name (null: none).</summary>
        public IconSource Icon { get; set; }
    }

    /// <summary>
    /// The tabs of the views open, as an editor of code shows its files: flat tabs in a strip, the one shown of the
    /// color of the page below with a line of the accent on its top, a cross on it and on the one under the pointer (a
    /// dot when changed and not saved), a middle click closing a tab, a drag putting it at another place, the wheel
    /// scrolling them when they do not fit, a right click opening the menu the view gives (<see cref="MenuOf"/>).
    /// </summary>
    public sealed class DocumentTabs : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        // as Visual Studio Code draws them: a tab 35 high and at least 120 wide, 10 of padding, an icon of 16 and 6 after
        // it, a label of 13, a box of 28 for the cross (20 when the pointer is on it), lines of 1
        private const float TabHeight = 35, PaddingX = 10, IconSize = 16, IconGap = 6, ActionsWidth = 28, CloseBox = 20, MinTabWidth = 120;
        private const float MoreWidth = 22, ToolbarPadding = 8, ScrollbarHeight = 3;
        private int hover = -1, hoverClose = -1, pressed = -1, pressedClose = -1, dropAt = -1;
        private bool dragging, inStrip, hoverMore;
        private float pressX, scroll;

        /// <summary>The tabs, left to right.</summary>
        public List<TabOfDocument> Tabs { get; } = new List<TabOfDocument>();

        /// <summary>The tab shown (-1: none).</summary>
        public int SelectedIndex { get { return selectedIndex; } set { selectedIndex = value; ShowSelected(); Invalidate(); } }
        private int selectedIndex = -1;

        /// <summary>A tab was clicked: show its view.</summary>
        public event EventHandler<int> TabClicked;

        /// <summary>The cross of a tab was clicked, or the tab with the middle button: close its view.</summary>
        public event EventHandler<int> CloseRequested;

        /// <summary>A tab was dragged to another place: the first index is where it was, the second where it goes now.</summary>
        public event EventHandler<Tuple<int, int>> TabMoved;

        /// <summary>The menu of a tab (right click): Close, Close others... Null: no menu.</summary>
        public Func<int, List<MenuItem>> MenuOf { get; set; }

        /// <summary>The menu of the button "More actions" at the right end of the strip (null: no button).</summary>
        public Func<List<MenuItem>> MoreActions { get; set; }

        /// <summary>
        /// What the button at the right end of the strip does when it is a play (a thin triangle, as the button Run of an
        /// editor of code); null: none. It takes the place of <see cref="MoreActions"/>.
        /// </summary>
        public Action Play { get; set; }

        /// <summary>The tip of <see cref="Play"/>.</summary>
        public string PlayToolTip { get; set; } = "Run"; 

        /// <summary>The radius of the top corners of the strip, to fit in a card with round corners (0: square).</summary>
        public float CornerRadius { get; set; }

        /// <summary>Lays the tabs out again and draws them: after <see cref="Tabs"/> changed.</summary>
        public void Refresh()
        {
            if (selectedIndex >= Tabs.Count) selectedIndex = Tabs.Count - 1;
            if (hover >= Tabs.Count) hover = hoverClose = -1;
            ShowSelected();
            Invalidate();
        }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(200, TabHeight); } }

        #region Look

        // the colors of Visual Studio Code's themes Dark Modern and Light Modern; the tab shown has the color of the page
        private static bool Dark { get { return Fluent.Dark; } }
        private static Color StripColor { get { return Dark ? new Color(0x18, 0x18, 0x18) : new Color(0xF8, 0xF8, 0xF8); } }
        private static Color TabColor { get { return StripColor; } }
        private static Color ActiveColor { get { return Fluent.Card; } }
        private static Color HoverTabColor { get { return Dark ? new Color(0x1F, 0x1F, 0x1F) : new Color(0xFF, 0xFF, 0xFF); } }
        private static Color LineColor { get { return Dark ? new Color(0x2B, 0x2B, 0x2B) : new Color(0xE5, 0xE5, 0xE5); } }
        private static Color AccentColor { get { return Dark ? new Color(0x00, 0x78, 0xD4) : new Color(0x00, 0x5F, 0xB8); } }
        private static Color ActiveText { get { return Dark ? new Color(0xFF, 0xFF, 0xFF) : new Color(0x3B, 0x3B, 0x3B); } }
        private static Color InactiveText { get { return Dark ? new Color(0x9D, 0x9D, 0x9D) : new Color(0x86, 0x86, 0x86); } }
        private static Color ActionHover { get { return Dark ? new Color(0x5A, 0x5D, 0x5E, 0x50) : new Color(0xB8, 0xB8, 0xB8, 0x50); } }
        private static Color SliderColor { get { return Dark ? new Color(0x79, 0x79, 0x79, 0x66) : new Color(0x64, 0x64, 0x64, 0x66); } }
        private static Color IconInk { get { return Dark ? new Color(0xCC, 0xCC, 0xCC) : new Color(0x3B, 0x3B, 0x3B); } }

        private static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        private static SKPaint TextPaint(Color color, bool italic = false)
        {
            return new SKPaint
            {
                IsAntialias = true,
                Color = Sk(color),
                TextSize = 13,
                Typeface = SKTypeface.FromFamilyName("Segoe UI", italic ? SKFontStyle.Italic : SKFontStyle.Normal),
                SubpixelText = true,
                LcdRenderText = true,
            };
        }

        #endregion

        #region Layout

        // the width of each tab: its icon, its name, the room of its cross
        private float[] Widths()
        {
            var widths = new float[Tabs.Count];
            using (SKPaint text = TextPaint(ActiveText))
                for (int i = 0; i < Tabs.Count; i++)
                {
                    float w = PaddingX + (Tabs[i].Icon != null ? IconSize + IconGap : 0) + text.MeasureText(Tabs[i].Title ?? "") + ActionsWidth;
                    if (!string.IsNullOrEmpty(Tabs[i].Description))
                        using (SKPaint small = TextPaint(InactiveText)) { small.TextSize = 12; w += 5 + small.MeasureText(Tabs[i].Description); }
                    widths[i] = Math.Max(MinTabWidth, (float)Math.Ceiling(w));
                }
            return widths;
        }

        private float TotalWidth() { float t = 0; foreach (float w in Widths()) t += w; return t; }

        // the width the tabs have: the strip without the toolbar at its right
        private bool HasButton { get { return MoreActions != null || Play != null; } }

        private float Room { get { return Math.Max(0, LastRect.Width - (HasButton ? MoreWidth + 2 * ToolbarPadding : 0)); } }

        private void ClampScroll()
        {
            float room = Room, total = TotalWidth();
            scroll = Math.Max(0, Math.Min(scroll, Math.Max(0, total - room)));
        }

        /// <summary>Where a tab is, in figure pixels (scrolled; may be out of sight).</summary>
        public PixelRect TabRect(int index)
        {
            float[] widths = Widths();
            float x = LastRect.Left - scroll;
            for (int i = 0; i < index && i < widths.Length; i++) x += widths[i];
            float w = index >= 0 && index < widths.Length ? widths[index] : 0;
            return new PixelRect(x, x + w, LastRect.Top + TabHeight, LastRect.Top);
        }

        /// <summary>Where the cross of a tab is, in figure pixels.</summary>
        public PixelRect CloseRect(int index)
        {
            PixelRect t = TabRect(index);
            float cx = t.Right - ActionsWidth / 2, cy = (t.Top + t.Bottom) / 2;
            return new PixelRect(cx - CloseBox / 2, cx + CloseBox / 2, cy + CloseBox / 2, cy - CloseBox / 2);
        }

        /// <summary>Where the button "More actions" is, in figure pixels (empty without <see cref="MoreActions"/>).</summary>
        public PixelRect MoreRect()
        {
            if (!HasButton) return default(PixelRect);
            float cx = LastRect.Right - ToolbarPadding - MoreWidth / 2, cy = LastRect.Top + TabHeight / 2;
            return new PixelRect(cx - MoreWidth / 2, cx + MoreWidth / 2, cy + MoreWidth / 2, cy - MoreWidth / 2);
        }

        private int TabAt(Pixel p)
        {
            if (p.Y < LastRect.Top || p.Y > LastRect.Top + TabHeight || p.X < LastRect.Left || p.X > LastRect.Left + Room) return -1;
            for (int i = 0; i < Tabs.Count; i++)
            {
                PixelRect r = TabRect(i);
                if (p.X >= r.Left && p.X < r.Right) return i;
            }
            return -1;
        }

        private static bool In(PixelRect r, Pixel p) { return p.X >= r.Left && p.X <= r.Right && p.Y >= r.Top && p.Y <= r.Bottom; }

        // the tab shown in sight
        private void ShowSelected()
        {
            if (selectedIndex < 0 || selectedIndex >= Tabs.Count || LastRect.Width <= 0) return;
            PixelRect r = TabRect(selectedIndex);
            if (r.Left < LastRect.Left) scroll -= LastRect.Left - r.Left;
            else if (r.Right > LastRect.Left + Room) scroll += r.Right - (LastRect.Left + Room);
            ClampScroll();
        }

        // where a tab dragged to p would go: before the tab whose middle is past it
        private int DropIndex(Pixel p)
        {
            for (int i = 0; i < Tabs.Count; i++)
            {
                PixelRect r = TabRect(i);
                if (p.X < (r.Left + r.Right) / 2) return i;
            }
            return Tabs.Count;
        }

        #endregion

        #region Input

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var mouse = action as IMouseAction;
            var button = action as IMouseButtonAction;
            if (action is MouseWheelUp || action is MouseWheelDown || action is MouseWheelLeft || action is MouseWheelRight)
            {
                if (mouse == null || TabAt(mouse.Pixel) < 0 && !(mouse.Pixel.Y >= LastRect.Top && mouse.Pixel.Y <= LastRect.Bottom)) return InputResult.None;
                scroll += (action is MouseWheelUp || action is MouseWheelLeft) ? -60 : 60;
                ClampScroll();
                Invalidate();
                return InputResult.Done;
            }
            if (action is MouseMove)
            {
                Pixel p = ((MouseMove)action).Pixel;
                if (pressed >= 0 && pressedClose < 0)
                {
                    if (!dragging && Math.Abs(p.X - pressX) > 6 && Tabs.Count > 1) dragging = true;
                    if (dragging)
                    {
                        int to = DropIndex(p);
                        if (to != dropAt) { dropAt = to; Invalidate(); }
                    }
                    return InputResult.Primary;
                }
                int h = TabAt(p), hc = h >= 0 && In(CloseRect(h), p) ? h : -1;
                bool strip = p.Y >= LastRect.Top && p.Y <= LastRect.Top + TabHeight && p.X >= LastRect.Left && p.X <= LastRect.Right;
                bool more = HasButton && In(MoreRect(), p);
                if (h != hover || hc != hoverClose || strip != inStrip || more != hoverMore)
                {
                    hover = h;
                    hoverClose = hc;
                    inStrip = strip;
                    hoverMore = more;
                    ToolTip = more ? (Play != null ? PlayToolTip : "More Actions...") : h >= 0 ? (hc >= 0 ? "Close (Ctrl+F4)" : Tabs[h].ToolTip) : null;
                    Invalidate();
                }
                return pressed >= 0 ? InputResult.Primary : InputResult.None;
            }
            if (button == null) return pressed >= 0 ? InputResult.Primary : InputResult.None;
            int at = TabAt(button.Pixel);
            if (button.Button == MouseButton.Right && button.IsPressed && at >= 0 && MenuOf != null && Figure != null)
            {
                List<MenuItem> items = MenuOf(at);
                if (items != null && items.Count > 0) ContextMenu.Show(Figure, items, new Pixel(button.Pixel.X, LastRect.Top + TabHeight));
                return InputResult.Done;
            }
            if (Play != null && button.Button == MouseButton.Left && button.IsPressed && In(MoreRect(), button.Pixel))
            {
                Play();
                return InputResult.Done;
            }
            if (MoreActions != null && button.Button == MouseButton.Left && button.IsPressed && In(MoreRect(), button.Pixel) && Figure != null)
            {
                List<MenuItem> items = MoreActions();
                PixelRect m = MoreRect();
                if (items != null && items.Count > 0) ContextMenu.Show(Figure, items, new Pixel(m.Left, m.Bottom + 4));
                return InputResult.Done;
            }
            if (button.Button == MouseButton.Middle)
            {
                if (!button.IsPressed && at >= 0) Raise(CloseRequested, at);
                return at >= 0 ? InputResult.Done : InputResult.None;
            }
            if (button.Button != MouseButton.Left) return InputResult.None;
            if (button.IsPressed)
            {
                if (at < 0) return InputResult.None;
                pressed = at;
                pressedClose = In(CloseRect(at), button.Pixel) ? at : -1;
                pressX = button.Pixel.X;
                dragging = false;
                dropAt = -1;
                // a tab is shown on the press, as an editor does; its cross acts on the release
                if (pressedClose < 0 && at != selectedIndex) Raise(TabClicked, at);
                Invalidate();
                return InputResult.Primary;
            }
            if (pressed < 0) return InputResult.None;
            int from = pressed, closing = pressedClose, to2 = dropAt;
            bool moved = dragging;
            pressed = pressedClose = dropAt = -1;
            dragging = false;
            Invalidate();
            if (closing >= 0) { if (at == closing && In(CloseRect(closing), button.Pixel)) Raise(CloseRequested, closing); }
            else if (moved && to2 >= 0 && to2 != from && to2 != from + 1)
            {
                int target = to2 > from ? to2 - 1 : to2;
                EventHandler<Tuple<int, int>> handler = TabMoved;
                if (handler != null) handler(this, Tuple.Create(from, target));
            }
            return InputResult.Done;
        }

        private void Raise(EventHandler<int> handler, int index) { if (handler != null) handler(this, index); }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e)
        {
            if (hover < 0 && hoverClose < 0 && !inStrip && !hoverMore) return;
            hover = hoverClose = -1;
            inStrip = hoverMore = false;
            Invalidate();
        }

        #endregion

        #region Drawing

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ClampScroll();
            var strip = new SKRect(rect.Left, rect.Top, rect.Right, rect.Top + TabHeight);
            canvas.Save();
            if (CornerRadius > 0)
                using (var round = new SKPath())
                {
                    // the top corners round as the card's, the bottom ones square
                    round.AddRoundRect(new SKRoundRect(new SKRect(strip.Left, strip.Top, strip.Right, strip.Bottom + CornerRadius + 1), CornerRadius, CornerRadius));
                    canvas.ClipPath(round, SKClipOperation.Intersect, true);
                }
            canvas.ClipRect(strip);
            using (var fill = new SKPaint { Color = Sk(StripColor) }) canvas.DrawRect(strip, fill);
            // the line under the strip, which the tab shown covers
            using (var line = new SKPaint { Color = Sk(LineColor) }) canvas.DrawRect(new SKRect(strip.Left, strip.Bottom - 1, strip.Right, strip.Bottom), line);

            canvas.Save();
            canvas.ClipRect(new SKRect(strip.Left, strip.Top, strip.Left + Room, strip.Bottom));
            for (int i = 0; i < Tabs.Count; i++) DrawTab(canvas, i, TabRect(i));
            // a tab dragged: where it would go
            if (dragging && dropAt >= 0)
            {
                float x = dropAt < Tabs.Count ? TabRect(dropAt).Left : TabRect(Tabs.Count - 1).Right;
                using (var mark = new SKPaint { Color = Sk(AccentColor) }) canvas.DrawRect(new SKRect(x - 1, strip.Top, x + 1, strip.Bottom), mark);
            }
            // the bar that scrolls the tabs: thin, while the pointer is on the strip and the tabs do not fit
            float total = TotalWidth(), room = Room;
            if (inStrip && total > room && room > 0)
            {
                float w = Math.Max(20, room * room / total), x = strip.Left + (room - w) * (scroll / (total - room));
                using (var slider = new SKPaint { Color = Sk(SliderColor) }) canvas.DrawRect(new SKRect(x, strip.Bottom - ScrollbarHeight, x + w, strip.Bottom), slider);
            }
            canvas.Restore();

            // the button at the right end: a play, thin, as the button Run of an editor of code; else three dots
            if (HasButton)
            {
                PixelRect m = MoreRect();
                var box = new SKRect(m.Left, m.Top, m.Right, m.Bottom);
                if (hoverMore) using (var back = new SKPaint { Color = Sk(ActionHover), IsAntialias = true }) canvas.DrawRoundRect(box, 5, 5, back);
                if (Play != null)
                    using (var pen = new SKPaint { Color = Sk(IconInk), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.1f, StrokeJoin = SKStrokeJoin.Round })
                    using (var path = new SKPath())
                    {
                        path.MoveTo(box.MidX - 3.5f, box.MidY - 5);
                        path.LineTo(box.MidX + 4.5f, box.MidY);
                        path.LineTo(box.MidX - 3.5f, box.MidY + 5);
                        path.Close();
                        canvas.DrawPath(path, pen);
                    }
                else
                    using (var dot = new SKPaint { Color = Sk(IconInk), IsAntialias = true })
                        for (int k = -1; k <= 1; k++) canvas.DrawCircle(box.MidX + k * 4.5f, box.MidY, 1.25f, dot);
            }
            canvas.Restore();
        }

        private void DrawTab(SKCanvas canvas, int i, PixelRect r)
        {
            TabOfDocument tab = Tabs[i];
            bool active = i == selectedIndex, over = i == hover;
            var box = new SKRect(r.Left, r.Top, r.Right, r.Bottom);
            // the tab shown covers the line under the strip; the others stop over it
            using (var fill = new SKPaint { Color = Sk(active ? ActiveColor : over ? HoverTabColor : TabColor) })
                canvas.DrawRect(active ? box : new SKRect(box.Left, box.Top, box.Right, box.Bottom - 1), fill);
            using (var line = new SKPaint { Color = Sk(LineColor) })
                canvas.DrawRect(new SKRect(box.Right - 1, box.Top, box.Right, active ? box.Bottom : box.Bottom - 1), line);
            if (active)
                using (var accent = new SKPaint { Color = Sk(AccentColor) }) canvas.DrawRect(new SKRect(box.Left, box.Top, box.Right - 1, box.Top + 1), accent);

            Color ink = active ? ActiveText : InactiveText;
            float x = box.Left + PaddingX;
            if (tab.Icon != null)
            {
                tab.Icon.Draw(canvas, new SKRect(x, box.MidY - IconSize / 2, x + IconSize, box.MidY + IconSize / 2), ink);
                x += IconSize + IconGap;
            }
            float labelEnd = box.Right - ActionsWidth;
            using (SKPaint text = TextPaint(ink))
            {
                SKFontMetrics metrics;
                text.GetFontMetrics(out metrics);
                float baseline = box.MidY - (metrics.Ascent + metrics.Descent) / 2;
                string title = Fit(tab.Title ?? "", text, labelEnd - x);
                canvas.DrawText(title, x, baseline, text);
                // the folder, smaller and dimmer, when two tabs have one name
                float after = x + text.MeasureText(title) + 5;
                if (!string.IsNullOrEmpty(tab.Description) && after < labelEnd - 12)
                    using (SKPaint small = TextPaint(ink))
                    {
                        small.TextSize = 12;
                        small.Color = small.Color.WithAlpha(178);
                        canvas.DrawText(Fit(tab.Description, small, labelEnd - after), after, baseline, small);
                    }
            }

            // the cross: on the tab shown and under the pointer; a dot when changed, until the pointer is on it
            PixelRect close = CloseRect(i);
            var c = new SKRect(close.Left, close.Top, close.Right, close.Bottom);
            bool overCross = hoverClose == i;
            if (overCross) using (var back = new SKPaint { Color = Sk(ActionHover), IsAntialias = true }) canvas.DrawRoundRect(c, 5, 5, back);
            Color mark = active ? IconInk : InactiveText;
            if (tab.IsDirty && !overCross)
                using (var dot = new SKPaint { Color = Sk(mark), IsAntialias = true }) canvas.DrawCircle(c.MidX, c.MidY, 4, dot);
            else if (active || over)
                using (var pen = new SKPaint { Color = Sk(mark), IsAntialias = true, StrokeWidth = 1.2f, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round })
                {
                    const float h = 4;
                    canvas.DrawLine(c.MidX - h, c.MidY - h, c.MidX + h, c.MidY + h, pen);
                    canvas.DrawLine(c.MidX - h, c.MidY + h, c.MidX + h, c.MidY - h, pen);
                }
        }

        // the text cut with "…" to fit in a width
        private static string Fit(string text, SKPaint paint, float width)
        {
            if (paint.MeasureText(text) <= width) return text;
            while (text.Length > 0 && paint.MeasureText(text + "…") > width) text = text.Substring(0, text.Length - 1);
            return text.Length == 0 ? "" : text + "…";
        }

        #endregion
    }
}
