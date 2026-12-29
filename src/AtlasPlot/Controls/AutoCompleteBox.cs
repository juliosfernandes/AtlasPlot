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
    /// <summary>A suggestion chosen in a <see cref="AutoCompleteBox"/>.</summary>
    public class SuggestionEventArgs : EventArgs
    {
        /// <summary>For <paramref name="suggestion"/>.</summary>
        public SuggestionEventArgs(string suggestion) { Suggestion = suggestion; }
        /// <summary>The suggestion.</summary>
        public string Suggestion { get; private set; }
    }

    /// <summary>
    /// A text field with a magnifier that suggests as it is typed in (autocomplete): the <see cref="ItemsSource"/> that
    /// contain the text, or what <see cref="SuggestionProvider"/> returns, in a list below it. ↑ and ↓ move through the
    /// list, Enter or a click chooses (<see cref="SelectionChanged"/>), Escape closes the list. A × clears the text.
    /// </summary>
    public class AutoCompleteBox : TextBox
    {
        private readonly SuggestionList list;
        private List<string> suggestions = new List<string>();
        private int highlighted = -1;
        private bool listOpen;
        // the editing ended with the mouse on the list: a native text box loses the keyboard as the press on the
        // figure begins, before the figure hears of it; the list stays for that press to choose
        private bool awaitingClick;

        /// <summary>A search box showing <paramref name="placeholder"/> while empty.</summary>
        public AutoCompleteBox(string placeholder = "Search…") : base(null)
        {
            PlaceholderText = Localization.Get(placeholder);
            list = new SuggestionList(this);
            TextChanged += (sender, e) => Update();
            GotFocus += (sender, e) => { awaitingClick = false; Update(); };
            LostFocus += (sender, e) =>
            {
                awaitingClick = listOpen && list.IsPointerOver;
                if (!awaitingClick) listOpen = false;
                Invalidate();
            };
        }

        /// <summary>The texts suggested from (those containing what is typed, case ignored).</summary>
        public List<string> ItemsSource { get; } = new List<string>();

        /// <summary>Gives the suggestions for a text instead of <see cref="ItemsSource"/> (null: use the items).</summary>
        public Func<string, IEnumerable<string>> SuggestionProvider { get { return suggestionProvider; } set { SetProperty(ref suggestionProvider, value); } }
        private Func<string, IEnumerable<string>> suggestionProvider;

        /// <summary>The most suggestions shown.</summary>
        public int MaxSuggestions { get { return maxSuggestions; } set { SetProperty(ref maxSuggestions, value); } }
        private int maxSuggestions = 8;

        /// <summary>The look of the list.</summary>
        public MenuStyle ListStyle { get { return listStyle; } set { SetProperty(ref listStyle, value); SetByHand("ListStyle"); } }
        private MenuStyle listStyle = MenuStyle.Light();

        /// <summary>Raised when a suggestion is chosen (its text is then the box's).</summary>
        public event EventHandler<SuggestionEventArgs> SelectionChanged;

        /// <summary>The suggestions shown now.</summary>
        public IReadOnlyList<string> Suggestions { get { return suggestions; } }

        /// <summary>True while the list of suggestions shows.</summary>
        public bool IsDropDownOpen { get { return listOpen && (IsFocused || awaitingClick) && suggestions.Count > 0; } }

        /// <inheritdoc/>
        protected override float TextIndentLeft { get { return 20; } }

        /// <inheritdoc/>
        protected override float TextIndentRight { get { return (string.IsNullOrEmpty(Text) ? 0 : 18) + base.TextIndentRight; } }

        private void Update()
        {
            string text = Text ?? "";
            IEnumerable<string> found = SuggestionProvider != null
                ? SuggestionProvider(text) ?? Enumerable.Empty<string>()
                : text.Length == 0 ? Enumerable.Empty<string>() : ItemsSource.Where(i => i != null && i.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0);
            suggestions = found.Where(s => !string.Equals(s, text, StringComparison.CurrentCulture)).Take(MaxSuggestions).ToList();
            highlighted = -1;
            listOpen = suggestions.Count > 0;
            if (Figure != null && list.Figure == null) Figure.Add(list, list.Placement);
        }

        // a press on the suggestions keeps the editing: the click chooses one when it is released
        internal override bool KeepsFocusAt(Pixel pixel)
        {
            return base.KeepsFocusAt(pixel) || (IsDropDownOpen && list.Figure != null && list.LastRect.Contains(pixel));
        }

        /// <summary>Takes <paramref name="suggestion"/>: the box's text, the list closed, editing ended.</summary>
        public void Choose(string suggestion)
        {
            Text = suggestion;
            listOpen = awaitingClick = false;
            Unfocus();
            Invalidate();
            EventHandler<SuggestionEventArgs> handler = SelectionChanged;
            if (handler != null) handler(this, new SuggestionEventArgs(suggestion));
        }

        // the list closes without a choice (a press beside it after the editing ended)
        private void CloseList()
        {
            listOpen = awaitingClick = false;
            Invalidate();
        }

        /// <inheritdoc/>
        protected override bool HandleKey(Key key)
        {
            if (!IsDropDownOpen) return false;
            if (key.Equals(Key.Down)) { highlighted = (highlighted + 1) % suggestions.Count; return true; }
            if (key.Equals(Key.Up)) { highlighted = highlighted <= 0 ? suggestions.Count - 1 : highlighted - 1; return true; }
            if (key.Equals(Key.Escape)) { listOpen = false; return true; }
            if (key.Equals(Key.Enter) && highlighted >= 0) { Choose(suggestions[highlighted]); return true; }
            return false;
        }

        private SKRect ClearButton(SKRect box) { return SKRect.Create(box.Right - Style.PaddingX * 0.75f - 16, box.MidY - 8, 16, 16); }

        /// <inheritdoc/>
        protected override void DrawAdornments(SKCanvas canvas, SKRect box, SkiaRenderOptions options)
        {
            Color ink = IsEnabled ? Style.TextColor.WithAlpha(150) : Style.DisabledTextColor;
            float x = box.Left + Style.PaddingX * 0.75f + 6, y = box.MidY - 1;
            using (SKPaint glass = ControlPainter.Stroke(ink, 1.6f))
            {
                canvas.DrawCircle(x, y, 5, glass);
                canvas.DrawLine(x + 3.7f, y + 3.7f, x + 7.5f, y + 7.5f, glass);
            }
            if (string.IsNullOrEmpty(Text)) return;
            SKRect c = ClearButton(box);
            using (SKPaint fill = ControlPainter.Fill(ink.WithAlpha(60))) canvas.DrawCircle(c.MidX, c.MidY, 8, fill);
            using (SKPaint cross = ControlPainter.Stroke(new Color(255, 255, 255), 1.5f))
            {
                canvas.DrawLine(c.MidX - 3, c.MidY - 3, c.MidX + 3, c.MidY + 3, cross);
                canvas.DrawLine(c.MidX - 3, c.MidY + 3, c.MidX + 3, c.MidY - 3, cross);
            }
        }

        /// <summary>Clears the text when its × is clicked (returns true then).</summary>
        internal bool ClearAt(Pixel p)
        {
            PixelRect r = LastRect;
            if (string.IsNullOrEmpty(Text) || !ClearButton(new SKRect(r.Left, r.Top, r.Right, r.Bottom)).Contains(p.X, p.Y)) return false;
            Text = "";
            return true;
        }

        /// <summary>The list of suggestions, below the box.</summary>
        private sealed class SuggestionList : FigureElement, ISkiaRenderable, IInputElement, IHoverable, IPointerWatcher, IPopup
        {
            private readonly AutoCompleteBox box;
            private int hover = -1;

            /// <summary>True while the mouse is over the list.</summary>
            public bool IsPointerOver { get; private set; }

            protected internal override float InkOverflow
            {
                get { return ControlPainter.ShadowRoom(box.ListStyle.ShadowColor, box.ListStyle.ShadowBlur, box.ListStyle.ShadowOffsetY); }
            }

            public SuggestionList(AutoCompleteBox box)
            {
                this.box = box;
                Opener = box;
                Placement = new BelowPlacement(box);
            }

            public override bool IsHitTestVisible { get { return box.IsDropDownOpen; } }
            protected override int DefaultZIndex { get { return box.ZIndex >= 1000 ? box.ZIndex + 1 : 1000; } }   // above a dialog it sits in

            bool IPopup.IsPopup { get { return true; } }
            Pixel IPopup.PopupAnchor { get { return new Pixel(box.LastRect.Left, box.LastRect.Top); } }
            SKRect IPopup.PopupBounds { get { return box.IsDropDownOpen ? PopupPlacement.Bounds(LastRect, InkOverflow) : SKRect.Empty; } }
            void IPopup.Close() { if (box.IsDropDownOpen) box.CloseList(); }

            private sealed class BelowPlacement : Placement
            {
                private readonly AutoCompleteBox box;
                public BelowPlacement(AutoCompleteBox box) { this.box = box; }
                public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
                {
                    PixelRect r = rectOf(box);
                    float h = box.IsDropDownOpen ? box.suggestions.Count * box.ListStyle.ItemHeight + 2 * box.ListStyle.Inset : 0;
                    float y = r.Bottom + 4;
                    // on the screen, above the box where the room ends below it
                    if (h > 0 && box.Figure != null && box.Figure.PopupArea != null && y + h > PopupPlacement.Room(box.Figure, new Pixel(r.Left, r.Top)).Bottom) y = r.Top - 4 - h;
                    return new PixelRect(r.Left, r.Right, y + h, y);
                }
            }

            private int RowAt(Pixel p)
            {
                PixelRect r = LastRect;
                if (!r.Contains(p)) return -1;
                int i = (int)((p.Y - r.Top - box.ListStyle.Inset) / box.ListStyle.ItemHeight);
                return i >= 0 && i < box.suggestions.Count ? i : -1;
            }

            bool IPointerWatcher.Watch(UserInputProcessor input, IUserAction action)
            {
                // a click on the box's × clears it (before the box handles the click)
                var button = action as IMouseButtonAction;
                if (button == null || !button.IsPressed || box.Figure == null) return false;
                if (box.ClearAt(button.Pixel)) return true;
                // the editing ended, waiting for a press on the list: a press elsewhere closes it
                if (box.awaitingClick && !LastRect.Contains(button.Pixel)) { box.CloseList(); return true; }
                return false;
            }

            InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
            {
                if (!box.IsDropDownOpen) return InputResult.None;
                var mouse = action as IMouseAction;
                if (mouse == null) return InputResult.None;
                int at = RowAt(mouse.Pixel);
                var button = mouse as IMouseButtonAction;
                if (button != null && button.Button == MouseButton.Left)
                {
                    if (!button.IsPressed && at >= 0) box.Choose(box.suggestions[at]);
                    else if (!button.IsPressed && box.awaitingClick) box.CloseList();   // released beside the rows
                    return InputResult.Done;
                }
                if (mouse is MouseMove && at != hover) { hover = at; box.highlighted = at; return InputResult.Done; }
                return InputResult.Consumed;
            }

            void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }
            void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; hover = -1; }

            public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
            {
                if (!box.IsDropDownOpen || rect.Height < 2) return;
                MenuStyle s = box.ListStyle;
                var panel = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
                using (var shape = new SKRoundRect(panel, s.CornerRadius))
                {
                    ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, s.ShadowBlur, s.ShadowOffsetY);
                    using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(shape, fill);
                    if (s.BorderWidth > 0) using (SKPaint border = ControlPainter.Stroke(s.BorderColor, s.BorderWidth)) canvas.DrawRoundRect(shape, border);
                }
                using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor))
                using (SKPaint bold = ControlPainter.Text(s.FontName, s.FontSize, true, s.TextColor))
                    for (int i = 0; i < box.suggestions.Count; i++)
                    {
                        var row = SKRect.Create(panel.Left + s.Inset, panel.Top + s.Inset + i * s.ItemHeight, panel.Width - 2 * s.Inset, s.ItemHeight);
                        bool hot = i == box.highlighted;
                        if (hot) using (SKPaint h = ControlPainter.Fill(s.HoverFillColor)) canvas.DrawRoundRect(row, s.ItemCornerRadius, s.ItemCornerRadius, h);
                        // the part that matches what is typed, in bold
                        string item = box.suggestions[i], typed = box.Text ?? "";
                        int at = typed.Length == 0 ? -1 : item.IndexOf(typed, StringComparison.CurrentCultureIgnoreCase);
                        Color ink = hot ? s.HoverTextColor : s.TextColor;
                        text.Color = bold.Color = ControlPainter.Sk(ink);
                        float x = row.Left + s.PaddingX;
                        if (at < 0) { ControlPainter.DrawTextMiddle(canvas, item, x, row.MidY, text); continue; }
                        string a = item.Substring(0, at), m = item.Substring(at, typed.Length), z = item.Substring(at + typed.Length);
                        ControlPainter.DrawTextMiddle(canvas, a, x, row.MidY, text); x += text.MeasureText(a);
                        ControlPainter.DrawTextMiddle(canvas, m, x, row.MidY, bold); x += bold.MeasureText(m);
                        ControlPainter.DrawTextMiddle(canvas, z, x, row.MidY, text);
                    }
            }
        }
    }
}
