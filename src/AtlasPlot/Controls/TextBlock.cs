using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Controls.Documents;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// Text drawn in the figure, such as the label of a row in a <see cref="TableLayout"/> form: a line of <see cref="Text"/>,
    /// or formatted text in <see cref="Inlines"/> (runs in bold, italic, colors and sizes, links), on one line or wrapped
    /// (<see cref="TextWrapping"/>). Its desired size is its text's. It takes the mouse and the keyboard only for its links:
    /// Tab goes through each, Enter or a click opens it.
    /// </summary>
    public class TextBlock : Control, ISkiaRenderable, IDesiredSize, IInputElement, IHoverable
    {
        /// <summary>A label showing <paramref name="text"/>.</summary>
        public TextBlock(string text = null) { Text = text; }

        /// <summary>The text (when <see cref="Inlines"/> holds nothing).</summary>
        public string Text { get { return textValue; } set { if (SetProperty(ref textValue, value)) Reflow(); } }
        private string textValue;
        /// <summary>Font family (null: the default font).</summary>
        public string FontFamily { get { return fontName; } set { if (SetProperty(ref fontName, value)) Reflow(); } }
        private string fontName;
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get { return fontSize; } set { if (SetProperty(ref fontSize, value)) Reflow(); } }
        private float fontSize = 13;
        /// <summary>How heavy the text is (normal by default).</summary>
        public FontWeight FontWeight { get { return fontWeight; } set { if (SetProperty(ref fontWeight, value)) Reflow(); } }
        private FontWeight fontWeight = FontWeight.Normal;

        private bool Bold { get { return FontWeight >= FontWeight.Bold; } }
        /// <summary>Text color.</summary>
        public Color Foreground { get { return textColor; } set { if (SetProperty(ref textColor, value)) Reflow(); SetByHand("TextColor"); } }
        private Color textColor = new Color(66, 66, 66);
        /// <summary>Where the text sits across its rectangle (left by default); it is in the middle down it.</summary>
        public TextAlignment TextAlignment { get { return alignment; } set { if (SetProperty(ref alignment, value)) Reflow(); } }
        private TextAlignment alignment;

        /// <summary>What it does when its room is narrower than the text (it goes on, by default); wrapped, the last line that fits ends with "…".</summary>
        public TextTrimming TextTrimming { get { return trimming; } set { if (SetProperty(ref trimming, value)) Reflow(); } }
        private TextTrimming trimming;

        /// <summary>Whether a line longer than its room goes on in the next one (no, by default), breaking between words.</summary>
        public TextWrapping TextWrapping { get { return wrapping; } set { if (SetProperty(ref wrapping, value)) Reflow(); } }
        private TextWrapping wrapping = TextWrapping.NoWrap;

        /// <summary>The height of each line, in pixels (NaN, the default: as its largest text needs).</summary>
        public float LineHeight { get { return lineHeight; } set { if (SetProperty(ref lineHeight, value)) Reflow(); } }
        private float lineHeight = float.NaN;

        /// <summary>
        /// The formatted text, as Avalonia's Inlines: <see cref="Run"/>, <see cref="Bold"/>, <see cref="Italic"/>,
        /// <see cref="Underline"/>, <see cref="Span"/>, <see cref="LineBreak"/> and <see cref="Hyperlink"/>. When it holds
        /// something, it is shown instead of <see cref="Text"/>. What a piece does not set comes from the TextBlock.
        /// </summary>
        public InlineCollection Inlines
        {
            get
            {
                if (inlines == null) Follow(new InlineCollection());
                return inlines;
            }
            set
            {
                if (ReferenceEquals(value, inlines)) return;
                Follow(value ?? new InlineCollection());
                RaisePropertyChanged(nameof(Inlines));
                InlinesChanged();
            }
        }
        private InlineCollection inlines;

        private void Follow(InlineCollection collection)
        {
            if (inlines != null) inlines.Changed -= InlinesChanged;
            inlines = collection;
            inlines.Changed += InlinesChanged;
        }

        /// <summary>Raised when a link of <see cref="Inlines"/> is clicked or opened with Enter, before its address opens.</summary>
        public event EventHandler<LinkClickedEventArgs> LinkClicked;

        private bool HasInlines { get { return inlines != null && inlines.Count > 0; } }

        // laid out as formatted text: its inlines, or a text that wraps or has a height of line
        private bool Formatted { get { return HasInlines || wrapping == TextWrapping.Wrap || !float.IsNaN(lineHeight); } }

        /// <summary>Its text, as a reader hears it: <see cref="Text"/>, or that of the inlines.</summary>
        internal string PlainText { get { return HasInlines ? inlines.Text : textValue; } }

        // ---------------------------------------------------------------- the text of the inlines

        private void InlinesChanged()
        {
            Rebind();
            Reflow();
            if (Figure != null) Figure.Invalidate();
        }

        // the last layouts, the latest first (measured at its natural width, at the width of the room, drawn): each is
        // shaped once a frame at most
        private sealed class Laidout { public float Width, Height; public RichTextLayout Layout; }
        private readonly List<Laidout> layouts = new List<Laidout>();
        private Color layoutLink;   // the color of links it was laid out with: another theme, laid out again
        private const int KeptLayouts = 4;

        private void Reflow()
        {
            foreach (Laidout l in layouts) l.Layout.Dispose();
            layouts.Clear();
            links = null;
            Invalidate();
        }

        // the run bindings, read from the data context of the TextBlock, and the bindings of the runs they were made from
        private List<BindingExpression> runBindings;
        private List<object> runBound;
        private bool rebinding;

        // made again only when the runs or their bindings are others: a value written by a binding changes neither
        private void Rebind()
        {
            if (rebinding) return;
            var wanted = new List<object>();
            if (HasInlines)
                foreach (Run run in Runs(inlines))
                    foreach (KeyValuePair<string, Binding> b in run.Bindings) { wanted.Add(run); wanted.Add(b.Key); wanted.Add(b.Value); }
            if (runBound != null ? Same(runBound, wanted) : wanted.Count == 0) return;
            rebinding = true;
            try
            {
                if (runBindings != null) foreach (BindingExpression b in runBindings) b.Dispose();
                runBindings = null;
                runBound = wanted.Count == 0 ? null : wanted;
                var made = new List<BindingExpression>();
                for (int i = 0; i < wanted.Count; i += 3)
                {
                    Run target = (Run)wanted[i];
                    System.Reflection.PropertyInfo p = target.GetType().GetProperty((string)wanted[i + 1]);
                    Binding binding = ((Binding)wanted[i + 2]).Copy();
                    if (binding.Mode != BindingMode.OneTime) binding.Mode = BindingMode.OneWay;
                    made.Add(new BindingExpression(this, binding, p.PropertyType, () => p.GetValue(target, null), v => { p.SetValue(target, v, null); }, null));
                }
                if (made.Count > 0) runBindings = made;
            }
            finally { rebinding = false; }
        }

        private static bool Same(List<object> a, List<object> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (!Equals(a[i], b[i])) return false;
            return true;
        }

        private static IEnumerable<Run> Runs(IEnumerable<Inline> items)
        {
            foreach (Inline i in items)
            {
                var run = i as Run;
                if (run != null) { yield return run; continue; }
                var span = i as Span;
                if (span != null) foreach (Run r in Runs(span.Inlines)) yield return r;
            }
        }

        // the inlines as pieces of text in their looks, everything resolved
        private List<TextPiece> Pieces(out TextLook empty)
        {
            Theme theme = Figure != null ? Figure.Theme : null;
            bool dark = theme != null && theme.IsDark;
            Color link = theme != null ? theme.Link : HyperlinkButton.DefaultLink(dark);
            var top = new TextLook { Family = FontFamily, Size = FontSize, Bold = Bold, Fore = Foreground };
            empty = top;
            var pieces = new List<TextPiece>();
            if (!HasInlines) { pieces.Add(new TextPiece { Text = textValue ?? "", Look = top }); return pieces; }
            Add(pieces, inlines, top, link, dark, false);
            return pieces;
        }

        private static void Add(List<TextPiece> pieces, IEnumerable<Inline> items, TextLook outer, Color link, bool dark, bool colored)
        {
            foreach (Inline i in items)
            {
                var hyperlink = i as Hyperlink;
                var look = new TextLook
                {
                    Family = i.FontFamily ?? outer.Family,
                    Size = i.FontSize ?? outer.Size,
                    Bold = i.FontWeight.HasValue ? i.FontWeight.Value >= FontWeight.Bold : outer.Bold,
                    Italic = i.FontStyle.HasValue ? i.FontStyle.Value == FontStyle.Italic : outer.Italic,
                    Fore = i.Foreground ?? outer.Fore,
                    Back = i.Background ?? outer.Back,
                    Under = outer.Under || (i.TextDecorations.HasValue && (i.TextDecorations.Value & TextDecorations.Underline) != 0),
                    Strike = outer.Strike || (i.TextDecorations.HasValue && (i.TextDecorations.Value & TextDecorations.Strikethrough) != 0),
                    Link = hyperlink ?? outer.Link,
                };
                bool ownColor = colored || i.Foreground.HasValue;
                if (hyperlink != null)
                {
                    // a link: the theme's color (toward purple once visited) unless it has its own, and underlined
                    if (!i.Foreground.HasValue) look.Fore = hyperlink.IsVisited ? HyperlinkButton.VisitedColor(link, dark) : link;
                    look.Under = true;
                    ownColor = i.Foreground.HasValue;
                }
                var run = i as Run;
                if (run != null) { pieces.Add(new TextPiece { Text = run.Text ?? "", Look = look }); continue; }
                if (i is LineBreak) { pieces.Add(new TextPiece { Text = "\n", Look = look }); continue; }
                var span = i as Span;
                if (span != null) Add(pieces, span.Inlines, look, link, dark, ownColor);
            }
        }

        private RichTextLayout Laid(float width, float height)
        {
            bool wrap = wrapping == TextWrapping.Wrap;
            bool cut = trimming != TextTrimming.None;
            float w = wrap || cut ? width : float.PositiveInfinity;
            float h = wrap && cut ? height : float.PositiveInfinity;
            Theme theme = Figure != null ? Figure.Theme : null;
            Color linkNow = theme != null ? theme.Link : HyperlinkButton.DefaultLink(false);
            if (!linkNow.Equals(layoutLink)) { foreach (Laidout l in layouts) l.Layout.Dispose(); layouts.Clear(); layoutLink = linkNow; }
            for (int i = 0; i < layouts.Count; i++)
            {
                Laidout l = layouts[i];
                if (!SameRoom(l.Width, w) || !SameRoom(l.Height, h)) continue;
                if (i > 0) { layouts.RemoveAt(i); layouts.Insert(0, l); }
                return l.Layout;
            }
            TextLook empty;
            List<TextPiece> pieces = Pieces(out empty);
            var made = new Laidout { Width = w, Height = h, Layout = new RichTextLayout(pieces, empty, w, wrap, lineHeight, cut, h) };
            layouts.Insert(0, made);
            while (layouts.Count > KeptLayouts) { layouts[layouts.Count - 1].Layout.Dispose(); layouts.RemoveAt(layouts.Count - 1); }
            return made.Layout;
        }

        /// <summary>Its formatted text laid out in <paramref name="width"/> (and <paramref name="height"/>, for an ellipsis), aligned.</summary>
        internal RichTextLayout LayoutFor(float width, float height)
        {
            RichTextLayout laid = Laid(width, height);
            laid.Align(width, alignment);
            return laid;
        }

        /// <summary>True when it is laid out as formatted text (inlines, wrapping, a height of line), not as one line of Text.</summary>
        internal bool IsFormatted { get { return Formatted; } }

        private static bool SameRoom(float a, float b) { return (float.IsInfinity(a) && float.IsInfinity(b)) || Math.Abs(a - b) < 0.5f; }

        /// <summary>The width its height was measured for, when it wraps: laid out at another, the figure lays out once more.</summary>
        internal float MeasuredWidth { get; private set; } = float.NaN;

        /// <summary>True when a layout at <paramref name="width"/> would give it another height than the one it asked for.</summary>
        internal bool WantsAnotherHeight(float width)
        {
            return Formatted && wrapping == TextWrapping.Wrap && !float.IsNaN(MeasuredWidth) && Math.Abs(MeasuredWidth - width) > 0.5f
                && Math.Abs(Laid(Math.Max(1, width - 2), float.PositiveInfinity).Height - Laid(Math.Max(1, MeasuredWidth - 2), float.PositiveInfinity).Height) > 0.5f;
        }

        // ---------------------------------------------------------------- one line of text, as always

        // the longest start of the text that fits, with an ellipsis
        private string Fitted(SKPaint p, float width)
        {
            if (TextTrimming == TextTrimming.None || p.MeasureText(Text) <= width) return Text;
            int n = (int)p.BreakText(Text, Math.Max(0, width - p.MeasureText("…")));
            return Text.Substring(0, Math.Min(n, Text.Length)).TrimEnd() + "…";
        }

        // ---------------------------------------------------------------- links

        private List<Hyperlink> links;   // in the order of the text: Tab goes through them so

        private List<Hyperlink> Links
        {
            get
            {
                if (links != null) return links;
                links = new List<Hyperlink>();
                if (HasInlines) Collect(inlines, links);
                return links;
            }
        }

        private static void Collect(IEnumerable<Inline> items, List<Hyperlink> found)
        {
            foreach (Inline i in items)
            {
                var h = i as Hyperlink;
                if (h != null) { found.Add(h); continue; }
                var span = i as Span;
                if (span != null) Collect(span.Inlines, found);
            }
        }

        /// <summary>Its links, in the order of the text.</summary>
        internal IReadOnlyList<Hyperlink> LinkList { get { return Links; } }

        private int focusedLink, hoverLink = -1, pressedLink = -1;
        private float originX, originY;   // where the layout was last drawn

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return Links.Count > 0; } }

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return Links.Count > 0; } }

        internal override int FocusParts { get { return Math.Max(1, Links.Count); } }

        internal override int FocusPart { get { return focusedLink; } set { focusedLink = Math.Max(0, Math.Min(Math.Max(0, Links.Count - 1), value)); Invalidate(); } }

        /// <summary>The areas of the links where they were last drawn, in the figure's pixels (a link on two lines has two).</summary>
        internal IEnumerable<KeyValuePair<Hyperlink, SKRect>> LinkRects
        {
            get
            {
                // laid out again where it was last placed (a link visited, a text changed since it was drawn)
                if (Links.Count == 0 || LastRect.Width <= 0) yield break;
                RichTextLayout laid = Arrange(LastRect);
                foreach (RichTextLayout.LinkArea a in laid.LinkAreas)
                {
                    SKRect r = a.Rect;
                    r.Offset(originX, originY);
                    yield return new KeyValuePair<Hyperlink, SKRect>(a.Link, r);
                }
            }
        }

        private int LinkAt(ScottPlot.Pixel pixel)
        {
            foreach (KeyValuePair<Hyperlink, SKRect> r in LinkRects)
                if (r.Value.Contains(pixel.X, pixel.Y)) return Links.IndexOf(r.Key);
            return -1;
        }

        /// <summary>Opens a link as a click does: <see cref="LinkClicked"/> and its Click, then its address (http, https, mailto).</summary>
        internal void Open(Hyperlink link)
        {
            if (link == null || !IsEnabled) return;
            EventHandler<LinkClickedEventArgs> handler = LinkClicked;
            if (handler != null) handler(this, new LinkClickedEventArgs(link));
            link.RaiseClick();
            Uri uri = link.NavigateUri;
            if (HyperlinkButton.Opens(uri) && Figure != null && Figure.LaunchUri(uri)) link.IsVisited = true;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (Links.Count == 0 || !IsEnabled) return InputResult.None;
            var key = action as KeyDown;
            if (key != null)
            {
                if (!IsFocused || !key.Key.Equals(Key.Enter)) return InputResult.None;
                Open(Links[Math.Min(focusedLink, Links.Count - 1)]);
                return InputResult.Done;
            }
            var move = action as IMouseAction;
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                int at = LinkAt(button.Pixel);
                if (button.IsPressed)
                {
                    pressedLink = at;
                    if (at < 0) return InputResult.None;
                    focusedLink = at;
                    return InputResult.Primary;
                }
                int was = pressedLink;
                pressedLink = -1;
                if (was < 0) return InputResult.None;
                if (was == at) Open(Links[at]);
                return InputResult.Done;
            }
            if (move != null && !(action is IMouseButtonAction))
            {
                int at = LinkAt(move.Pixel);
                if (at != hoverLink) { hoverLink = at; Invalidate(); return InputResult.Redraw; }
            }
            return pressedLink >= 0 ? InputResult.Held : InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e)
        {
            if (hoverLink < 0) return;
            hoverLink = -1;
            Invalidate();
        }

        internal override PixelRect FocusRing(PixelRect rect)
        {
            if (Links.Count == 0) return rect;
            Hyperlink focused = Links[Math.Min(focusedLink, Links.Count - 1)];
            foreach (KeyValuePair<Hyperlink, SKRect> r in LinkRects)
                if (r.Key == focused) return new PixelRect(r.Value.Left, r.Value.Right, r.Value.Bottom, r.Value.Top);
            return rect;
        }

        // ---------------------------------------------------------------- size and drawing

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                if (!Formatted)
                    using (SKPaint p = ControlPainter.Text(FontFamily, FontSize, Bold, Foreground))
                        return new ScottPlot.PixelSize((float)Math.Ceiling(p.MeasureText(Text ?? "") + 2), (float)Math.Ceiling(FontSize * 1.6f));
                float pad = FontSize * 0.35f;
                RichTextLayout natural = Laid(float.PositiveInfinity, float.PositiveInfinity);
                float width = natural.Width + 2;
                if (wrapping == TextWrapping.Wrap)
                {
                    // the height at the width it will have: its own; else the room it was given when it stretches, its natural
                    // width when that fits in the room, else the room; within MinWidth and MaxWidth
                    float w;
                    if (!float.IsNaN(Width)) w = Width;
                    else
                    {
                        w = float.IsNaN(OfferedWidth) ? width : HorizontalAlignment == HorizontalAlignment.Stretch ? OfferedWidth : Math.Min(width, OfferedWidth);
                        w = Math.Max(Math.Min(w, MaxWidth), float.IsNaN(MinWidth) ? 0 : MinWidth);
                    }
                    MeasuredWidth = w;
                    return new ScottPlot.PixelSize((float)Math.Ceiling(float.IsNaN(Width) ? Math.Min(width, Math.Max(w, 1)) : width), (float)Math.Ceiling(Laid(Math.Max(1, w - 2), float.PositiveInfinity).Height + pad));
                }
                return new ScottPlot.PixelSize((float)Math.Ceiling(width), (float)Math.Ceiling(natural.Height + pad));
            }
        }

        // laid out in rect, aligned, and where its top left corner is
        private RichTextLayout Arrange(PixelRect rect)
        {
            RichTextLayout laid = Laid(Math.Max(1, rect.Width - 2), rect.Height);
            laid.Align(Math.Max(1, rect.Width - 2), alignment);
            originX = rect.Left + 1;
            // at the top or the bottom when it is told so; else in the middle down its room, as one line is
            float spare = Math.Max(0, rect.Height - laid.Height);
            originY = rect.Top + (VerticalAlignment == VerticalAlignment.Top ? 0 : VerticalAlignment == VerticalAlignment.Bottom ? spare : spare / 2);
            return laid;
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (!Formatted)
            {
                if (string.IsNullOrEmpty(Text)) return;
                SKTextAlign align = TextAlignment == TextAlignment.Left ? SKTextAlign.Left : TextAlignment == TextAlignment.Right ? SKTextAlign.Right : SKTextAlign.Center;
                float x = align == SKTextAlign.Left ? rect.Left : align == SKTextAlign.Right ? rect.Right : (rect.Left + rect.Right) / 2;
                float y = (rect.Top + rect.Bottom) / 2;
                using (SKPaint p = ControlPainter.Text(FontFamily, FontSize, Bold, Foreground, align))
                    ControlPainter.DrawTextMiddle(canvas, Fitted(p, rect.Width), x, y, p);
                return;
            }
            RichTextLayout laid = Arrange(rect);
            canvas.Save();
            canvas.ClipRect(new SKRect(rect.Left - 2, rect.Top - 2, rect.Right + 2, rect.Bottom + 2));
            laid.Draw(canvas, originX, originY);
            // the link under the mouse: a light fill, as a button
            if (hoverLink >= 0 && hoverLink < Links.Count && !options.Vector)
                using (SKPaint fill = ControlPainter.Fill(Figure != null && Figure.Theme != null && Figure.Theme.IsDark ? new Color(255, 255, 255, 18) : new Color(0, 0, 0, 12)))
                    foreach (KeyValuePair<Hyperlink, SKRect> r in LinkRects)
                        if (r.Key == Links[hoverLink]) canvas.DrawRoundRect(r.Value, 3, 3, fill);
            canvas.Restore();
        }
    }

    /// <summary>Which link of a <see cref="TextBlock"/> was clicked (<see cref="TextBlock.LinkClicked"/>).</summary>
    public sealed class LinkClickedEventArgs : EventArgs
    {
        /// <summary>For <paramref name="link"/>.</summary>
        public LinkClickedEventArgs(Hyperlink link) { Link = link; }

        /// <summary>The link.</summary>
        public Hyperlink Link { get; private set; }

        /// <summary>Its address (null: none).</summary>
        public Uri NavigateUri { get { return Link.NavigateUri; } }
    }
}
