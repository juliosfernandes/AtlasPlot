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
        private const float TabHeight = 35, PaddingX = 10, IconSize = 16, CloseSize = 20, MinTabWidth = 90, MaxTabWidth = 240;
        private int hover = -1, hoverClose = -1, pressed = -1, pressedClose = -1, dropAt = -1;
        private bool dragging;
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

        private static bool Dark { get { return Fluent.Dark; } }
        private static Color StripColor { get { return Dark ? new Color(37, 37, 38) : new Color(236, 236, 236); } }
        private static Color TabColor { get { return Dark ? new Color(45, 45, 45) : new Color(243, 243, 243); } }
        private static Color ActiveColor { get { return Fluent.Card; } }
        private static Color HoverTabColor { get { return Dark ? new Color(50, 50, 51) : new Color(232, 232, 232); } }
        private static Color LineColor { get { return Dark ? new Color(30, 30, 30) : new Color(222, 222, 222); } }
        private static Color ActiveText { get { return Dark ? new Color(255, 255, 255) : new Color(51, 51, 51); } }
        private static Color InactiveText { get { return Dark ? new Color(150, 150, 150) : new Color(112, 112, 112); } }

        private static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        private static SKPaint TextPaint(Color color, bool italic = false)
        {
            return new SKPaint
            {
                IsAntialias = true,
                Color = Sk(color),
                TextSize = 13,
                Typeface = SKTypeface.FromFamilyName("Segoe UI", italic ? SKFontStyle.Italic : SKFontStyle.Normal),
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
                    float w = PaddingX + (Tabs[i].Icon != null ? IconSize + 6 : 0) + text.MeasureText(Tabs[i].Title ?? "") + 6 + CloseSize + 6;
                    if (!string.IsNullOrEmpty(Tabs[i].Description)) w += 6 + text.MeasureText(Tabs[i].Description) * 0.9f;
                    widths[i] = Math.Max(MinTabWidth, Math.Min(MaxTabWidth + 80, (float)Math.Ceiling(w)));
                }
            return widths;
        }

        private float TotalWidth() { float t = 0; foreach (float w in Widths()) t += w; return t; }

        private void ClampScroll()
        {
            float room = LastRect.Width, total = TotalWidth();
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
            float cx = t.Right - 6 - CloseSize / 2, cy = (t.Top + t.Bottom) / 2;
            return new PixelRect(cx - CloseSize / 2, cx + CloseSize / 2, cy + CloseSize / 2, cy - CloseSize / 2);
        }

        private int TabAt(Pixel p)
        {
            if (p.Y < LastRect.Top || p.Y > LastRect.Top + TabHeight || p.X < LastRect.Left || p.X > LastRect.Right) return -1;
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
            else if (r.Right > LastRect.Right) scroll += r.Right - LastRect.Right;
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
                if (h != hover || hc != hoverClose)
                {
                    hover = h;
                    hoverClose = hc;
                    ToolTip = h >= 0 ? (hc >= 0 ? "Close" : Tabs[h].ToolTip) : null;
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
            if (hover < 0 && hoverClose < 0) return;
            hover = hoverClose = -1;
            Invalidate();
        }

        #endregion

        #region Drawing

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ClampScroll();
            var strip = new SKRect(rect.Left, rect.Top, rect.Right, rect.Top + TabHeight);
            using (var fill = new SKPaint { Color = Sk(StripColor) }) canvas.DrawRect(strip, fill);
            canvas.Save();
            canvas.ClipRect(strip);
            float[] widths = Widths();
            for (int i = 0; i < Tabs.Count; i++) DrawTab(canvas, i, TabRect(i));
            // the line under the strip, but under the tab shown
            using (var line = new SKPaint { Color = Sk(LineColor), StrokeWidth = 1 })
            {
                float y = strip.Bottom - 0.5f;
                if (selectedIndex >= 0 && selectedIndex < Tabs.Count)
                {
                    PixelRect s = TabRect(selectedIndex);
                    canvas.DrawLine(strip.Left, y, s.Left, y, line);
                    canvas.DrawLine(s.Right, y, strip.Right, y, line);
                }
                else canvas.DrawLine(strip.Left, y, strip.Right, y, line);
            }
            // a tab dragged: where it would go
            if (dragging && dropAt >= 0)
            {
                float x = dropAt < Tabs.Count ? TabRect(dropAt).Left : TabRect(Tabs.Count - 1).Right;
                using (var mark = new SKPaint { Color = Sk(Fluent.Brand), StrokeWidth = 2 }) canvas.DrawLine(x, strip.Top + 4, x, strip.Bottom - 4, mark);
            }
            canvas.Restore();
        }

        private void DrawTab(SKCanvas canvas, int i, PixelRect r)
        {
            TabOfDocument tab = Tabs[i];
            bool active = i == selectedIndex, over = i == hover;
            var box = new SKRect(r.Left, r.Top, r.Right, r.Bottom);
            using (var fill = new SKPaint { Color = Sk(active ? ActiveColor : over ? HoverTabColor : TabColor) }) canvas.DrawRect(box, fill);
            if (active)
                using (var accent = new SKPaint { Color = Sk(Fluent.Brand) }) canvas.DrawRect(new SKRect(box.Left, box.Top, box.Right, box.Top + 2), accent);
            using (var line = new SKPaint { Color = Sk(LineColor), StrokeWidth = 1 })
                canvas.DrawLine(box.Right - 0.5f, box.Top, box.Right - 0.5f, box.Bottom, line);

            Color ink = active ? ActiveText : InactiveText;
            float x = box.Left + PaddingX;
            if (tab.Icon != null)
            {
                tab.Icon.Draw(canvas, new SKRect(x, box.MidY - IconSize / 2, x + IconSize, box.MidY + IconSize / 2), ink);
                x += IconSize + 6;
            }
            PixelRect close = CloseRect(i);
            using (SKPaint text = TextPaint(ink))
            {
                string title = tab.Title ?? "";
                float room = close.Left - 4 - x;
                while (title.Length > 1 && text.MeasureText(title) > room) title = title.Substring(0, title.Length - 2) + "…";
                SKRect bounds = new SKRect();
                text.MeasureText("Ag", ref bounds);
                canvas.DrawText(title, x, box.MidY - bounds.MidY, text);
                // the folder, dimmer, where there is room
                float after = x + text.MeasureText(title) + 6;
                if (!string.IsNullOrEmpty(tab.Description) && after < close.Left - 20)
                    using (SKPaint dim = TextPaint(InactiveText))
                    {
                        dim.TextSize = 12;
                        dim.Color = dim.Color.WithAlpha(190);
                        string d = tab.Description;
                        while (d.Length > 1 && dim.MeasureText(d) > close.Left - 4 - after) d = d.Substring(0, d.Length - 2) + "…";
                        canvas.DrawText(d, after, box.MidY - bounds.MidY, dim);
                    }
            }

            // the cross: on the tab shown and under the pointer; a dot when changed, until the pointer is over it
            bool showCross = active || over, overCross = hoverClose == i;
            var c = new SKRect(close.Left, close.Top, close.Right, close.Bottom);
            if (overCross)
                using (var back = new SKPaint { Color = Sk(Dark ? new Color(255, 255, 255, 30) : new Color(0, 0, 0, 25)), IsAntialias = true })
                    canvas.DrawRoundRect(c, 4, 4, back);
            if (tab.IsDirty && !overCross)
                using (var dot = new SKPaint { Color = Sk(ink), IsAntialias = true }) canvas.DrawCircle(c.MidX, c.MidY, 4, dot);
            else if (showCross)
                using (var pen = new SKPaint { Color = Sk(ink), IsAntialias = true, StrokeWidth = 1.3f, Style = SKPaintStyle.Stroke })
                {
                    const float h = 4;
                    canvas.DrawLine(c.MidX - h, c.MidY - h, c.MidX + h, c.MidY + h, pen);
                    canvas.DrawLine(c.MidX - h, c.MidY + h, c.MidX + h, c.MidY - h, pen);
                }
        }

        #endregion
    }
}
