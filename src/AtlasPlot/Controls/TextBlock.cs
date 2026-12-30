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
        public string Text { get { return textValue; } set { if (SetProperty(ref textValue, value)) Stale(); } }
        private string textValue;
        /// <summary>Font family (null: the default font).</summary>
        public string FontFamily { get { return fontName; } set { if (SetProperty(ref fontName, value)) Stale(); } }
        private string fontName;
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get { return fontSize; } set { if (SetProperty(ref fontSize, value)) Stale(); } }
        private float fontSize = 13;
        /// <summary>How heavy the text is (normal by default).</summary>
        public FontWeight FontWeight { get { return fontWeight; } set { if (SetProperty(ref fontWeight, value)) Stale(); } }
        private FontWeight fontWeight = FontWeight.Normal;

        private bool Bold { get { return FontWeight >= FontWeight.Bold; } }
        /// <summary>Text color.</summary>
        public Color Foreground { get { return textColor; } set { if (SetProperty(ref textColor, value)) Stale(); SetByHand("TextColor"); } }
        private Color textColor = new Color(66, 66, 66);
        /// <summary>Where the text sits across its rectangle (left by default); it is in the middle down it.</summary>
        public TextAlignment TextAlignment { get { return alignment; } set { if (SetProperty(ref alignment, value)) Stale(); } }
        private TextAlignment alignment;

        /// <summary>What it does when its room is narrower than the text (it goes on, by default); wrapped, the last line that fits ends with "…".</summary>
        public TextTrimming TextTrimming { get { return trimming; } set { if (SetProperty(ref trimming, value)) Stale(); } }
        private TextTrimming trimming;

        /// <summary>Whether a line longer than its room goes on in the next one (no, by default), breaking between words.</summary>
        public TextWrapping TextWrapping { get { return wrapping; } set { if (SetProperty(ref wrapping, value)) Stale(); } }
        private TextWrapping wrapping = TextWrapping.NoWrap;

        /// <summary>The height of each line, in pixels (NaN, the default: as its largest text needs).</summary>
        public float LineHeight { get { return lineHeight; } set { if (SetProperty(ref lineHeight, value)) Stale(); } }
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

        private bool HasInlines { get { return snapshot.HasInlines; } }

        // laid out as formatted text: its inlines, or a text that wraps or has a height of line
        private bool Formatted { get { return HasInlines || wrapping == TextWrapping.Wrap || !float.IsNaN(lineHeight); } }

        /// <summary>Its text, as a reader hears it: <see cref="Text"/>, or that of the inlines.</summary>
        internal string PlainText { get { InlineSnapshot now = snapshot; return now.HasInlines ? now.Text : textValue; } }

        // ---------------------------------------------------------------- the text of the inlines
        //
        // A figure may be drawn on another thread than the one that changes its text (Avalonia's render thread). So the
        // thread that changes the inlines reads them, into a snapshot that is never changed, and whoever draws, measures or
        // hit-tests reads only the snapshot; a change only makes the layouts old (a number goes up), and a layout is disposed
        // by the last one who used it, never while it is in use.

        // the inlines as they were at their last change: pieces with what they set themselves, their links, their text
        private sealed class InlineSnapshot
        {
            public static readonly InlineSnapshot Empty = new InlineSnapshot();
            public bool HasInlines;
            public readonly List<RawPiece> Pieces = new List<RawPiece>();
            public Hyperlink[] Links = new Hyperlink[0];
            public string Text = "";
        }

        // a piece with only what it and its spans set (null: the TextBlock's, read when it is laid out)
        private sealed class RawPiece
        {
            public string Text, Family;
            public float? Size;
            public bool? Bold;
            public bool Italic, Under, Strike, LinkColor, Visited;
            public Color? Fore, Back;
            public Hyperlink Link;

            public RawPiece Inner(Inline i)
            {
                var hyperlink = i as Hyperlink;
                var inner = new RawPiece
                {
                    Family = i.FontFamily ?? Family,
                    Size = i.FontSize ?? Size,
                    Bold = i.FontWeight.HasValue ? i.FontWeight.Value >= FontWeight.Bold : Bold,
                    Italic = i.FontStyle.HasValue ? i.FontStyle.Value == FontStyle.Italic : Italic,
                    Fore = i.Foreground ?? Fore,
                    Back = i.Background ?? Back,
                    Under = Under || (i.TextDecorations.HasValue && (i.TextDecorations.Value & TextDecorations.Underline) != 0),
                    Strike = Strike || (i.TextDecorations.HasValue && (i.TextDecorations.Value & TextDecorations.Strikethrough) != 0),
                    LinkColor = i.Foreground.HasValue ? false : LinkColor,
                    Link = hyperlink ?? Link,
                    Visited = hyperlink != null ? hyperlink.IsVisited : Visited,
                };
                if (hyperlink != null)
                {
                    // a link: the theme's color (toward purple once visited) unless it has its own, and underlined
                    if (!i.Foreground.HasValue) { inner.Fore = null; inner.LinkColor = true; }
                    inner.Under = true;
                }
                return inner;
            }
        }

        private volatile InlineSnapshot snapshot = InlineSnapshot.Empty;

        private static InlineSnapshot Snap(InlineCollection collection)
        {
            if (collection == null || collection.Count == 0) return InlineSnapshot.Empty;
            var made = new InlineSnapshot { HasInlines = true, Text = collection.Text };
            var links = new List<Hyperlink>();
            Snap(collection, new RawPiece(), made.Pieces, links);
            made.Links = links.ToArray();
            return made;
        }

        private static void Snap(IEnumerable<Inline> items, RawPiece outer, List<RawPiece> pieces, List<Hyperlink> links)
        {
            foreach (Inline i in items)
            {
                RawPiece look = outer.Inner(i);
                var hyperlink = i as Hyperlink;
                if (hyperlink != null) links.Add(hyperlink);
                var run = i as Run;
                if (run != null) { look.Text = run.Text ?? ""; pieces.Add(look); continue; }
                if (i is LineBreak) { look.Text = "\n"; pieces.Add(look); continue; }
                var span = i as Span;
                if (span != null) Snap(span.Inlines, look, pieces, links);
            }
        }

        private void InlinesChanged()
        {
            Rebind();
            snapshot = Snap(inlines);
            Stale();
            if (Figure != null) Figure.Invalidate();
        }

        // the last layouts, the latest first (measured at its natural width, at the width of the room, drawn): each is
        // shaped once a frame at most; one in use (Users) is disposed by the last who used it
        private sealed class Laidout
        {
            public float Width, Height;
            public int Version;
            public Color Link;
            public RichTextLayout Layout;
            public int Users;
            public bool Retired;
        }

        private readonly List<Laidout> layouts = new List<Laidout>();
        private readonly object layoutsLock = new object();
        private int version;
        private const int KeptLayouts = 4;

        // its layouts are old: made again when it is next drawn or measured
        private void Stale()
        {
            System.Threading.Interlocked.Increment(ref version);
            Invalidate();
        }

        /// <summary>A layout in use: disposed, when it is old, once the last that uses it lets it go.</summary>
        private struct LayoutLease : IDisposable
        {
            private readonly TextBlock owner;
            private readonly Laidout entry;

            internal LayoutLease(TextBlock owner, Laidout entry) { this.owner = owner; this.entry = entry; }

            public RichTextLayout Layout { get { return entry.Layout; } }

            public void Dispose() { if (owner != null) owner.Release(entry); }
        }

        private void Release(Laidout entry)
        {
            lock (layoutsLock)
            {
                entry.Users--;
                if (entry.Users == 0 && entry.Retired) entry.Layout.Dispose();
            }
        }

        // no longer kept: disposed now if nobody uses it, else by the last who does
        private static void Retire(Laidout entry)
        {
            entry.Retired = true;
            if (entry.Users == 0) entry.Layout.Dispose();
        }

        // the run bindings, read from the data context of the TextBlock, and the bindings of the runs they were made from
        private List<BindingExpression> runBindings;
        private List<object> runBound;
        private bool rebinding;

        // made again only when the runs or their bindings are others: a value written by a binding changes neither
        private void Rebind()
        {
            if (rebinding) return;   // on the thread that changed the inlines, as Snap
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

        // the pieces in their looks, everything resolved: the snapshot's, with what the TextBlock and the theme give
        private List<TextPiece> Pieces(InlineSnapshot now, out TextLook empty)
        {
            Theme theme = Figure != null ? Figure.Theme : null;
            bool dark = theme != null && theme.IsDark;
            Color link = theme != null ? theme.Link : HyperlinkButton.DefaultLink(dark);
            var top = new TextLook { Family = FontFamily, Size = FontSize, Bold = Bold, Fore = Foreground };
            empty = top;
            var pieces = new List<TextPiece>();
            if (!now.HasInlines) { pieces.Add(new TextPiece { Text = textValue ?? "", Look = top }); return pieces; }
            foreach (RawPiece r in now.Pieces)
                pieces.Add(new TextPiece
                {
                    Text = r.Text,
                    Look = new TextLook
                    {
                        Family = r.Family ?? top.Family,
                        Size = r.Size ?? top.Size,
                        Bold = r.Bold ?? top.Bold,
                        Italic = r.Italic,
                        Fore = r.Fore ?? (r.LinkColor ? (r.Visited ? HyperlinkButton.VisitedColor(link, dark) : link) : top.Fore),
                        Back = r.Back,
                        Under = r.Under,
                        Strike = r.Strike,
                        Link = r.Link,
                    },
                });
            return pieces;
        }

        // its text laid out in width (and height, for an ellipsis): a layout kept, else made; let go of it when done
        private LayoutLease Laid(float width, float height)
        {
            bool wrap = wrapping == TextWrapping.Wrap;
            bool cut = trimming != TextTrimming.None;
            float w = wrap || cut ? width : float.PositiveInfinity;
            float h = wrap && cut ? height : float.PositiveInfinity;
            Theme theme = Figure != null ? Figure.Theme : null;
            Color linkNow = theme != null ? theme.Link : HyperlinkButton.DefaultLink(false);
            int now = System.Threading.Volatile.Read(ref version);
            lock (layoutsLock)
            {
                for (int i = layouts.Count - 1; i >= 0; i--)
                    if (layouts[i].Version != now || !layouts[i].Link.Equals(linkNow)) { Retire(layouts[i]); layouts.RemoveAt(i); }
                for (int i = 0; i < layouts.Count; i++)
                {
                    Laidout l = layouts[i];
                    if (!SameRoom(l.Width, w) || !SameRoom(l.Height, h)) continue;
                    if (i > 0) { layouts.RemoveAt(i); layouts.Insert(0, l); }
                    l.Users++;
                    return new LayoutLease(this, l);
                }
                TextLook empty;
                List<TextPiece> pieces = Pieces(snapshot, out empty);
                var made = new Laidout { Width = w, Height = h, Version = now, Link = linkNow, Layout = new RichTextLayout(pieces, empty, w, wrap, lineHeight, cut, h), Users = 1 };
                layouts.Insert(0, made);
                while (layouts.Count > KeptLayouts) { Retire(layouts[layouts.Count - 1]); layouts.RemoveAt(layouts.Count - 1); }
                return new LayoutLease(this, made);
            }
        }

        /// <summary>A layout and where its lines and links go across a width (for a test).</summary>
        internal sealed class PlacedLayout
        {
            public RichTextLayout Layout;
            public RichTextLayout.Placement Placement;
            public List<RichTextLayout.Line> Lines { get { return Layout.Lines; } }
            public float Width { get { return Layout.Width; } }
            public float Height { get { return Layout.Height; } }
            public bool Trimmed { get { return Layout.Trimmed; } }
            public List<RichTextLayout.LinkArea> LinkAreas { get { return Placement.LinkAreas; } }
            public float LeftOf(RichTextLayout.Line line) { return Placement.Lefts[Layout.Lines.IndexOf(line)]; }
        }

        /// <summary>Its formatted text laid out in <paramref name="width"/> (and <paramref name="height"/>, for an ellipsis), aligned.</summary>
        internal PlacedLayout LayoutFor(float width, float height)
        {
            using (LayoutLease laid = Laid(width, height))
                return new PlacedLayout { Layout = laid.Layout, Placement = laid.Layout.Align(width, alignment) };
        }

        /// <summary>True when it is laid out as formatted text (inlines, wrapping, a height of line), not as one line of Text.</summary>
        internal bool IsFormatted { get { return Formatted; } }

        /// <summary>The layouts it keeps, and those let go of but still in use (for a test).</summary>
        internal int KeptLayoutCount { get { lock (layoutsLock) return layouts.Count; } }

        private static bool SameRoom(float a, float b) { return (float.IsInfinity(a) && float.IsInfinity(b)) || Math.Abs(a - b) < 0.5f; }

        /// <summary>The width its height was measured for, when it wraps: laid out at another, the figure lays out once more.</summary>
        internal float MeasuredWidth { get; private set; } = float.NaN;

        /// <summary>True when a layout at <paramref name="width"/> would give it another height than the one it asked for.</summary>
        internal bool WantsAnotherHeight(float width)
        {
            float measured = MeasuredWidth;
            if (!Formatted || wrapping != TextWrapping.Wrap || float.IsNaN(measured) || Math.Abs(measured - width) <= 0.5f) return false;
            using (LayoutLease now = Laid(Math.Max(1, width - 2), float.PositiveInfinity))
            using (LayoutLease then = Laid(Math.Max(1, measured - 2), float.PositiveInfinity))
                return Math.Abs(now.Layout.Height - then.Layout.Height) > 0.5f;
        }

        // ---------------------------------------------------------------- one line of text, as always

        // the longest start of the text that fits, with an ellipsis
        private string Fitted(SKPaint p, string text, float width)
        {
            if (TextTrimming == TextTrimming.None || p.MeasureText(text) <= width) return text;
            int n = (int)p.BreakText(text, Math.Max(0, width - p.MeasureText("…")));
            return text.Substring(0, Math.Min(n, text.Length)).TrimEnd() + "…";
        }

        // ---------------------------------------------------------------- links

        // in the order of the text: Tab goes through them so (the snapshot's, so read on any thread)
        private Hyperlink[] Links { get { return snapshot.Links; } }

        /// <summary>Its links, in the order of the text.</summary>
        internal IReadOnlyList<Hyperlink> LinkList { get { return Links; } }

        private int focusedLink, hoverLink = -1, pressedLink = -1;

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return Links.Length > 0; } }

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return Links.Length > 0; } }

        internal override int FocusParts { get { return Math.Max(1, Links.Length); } }

        internal override int FocusPart { get { return focusedLink; } set { focusedLink = Math.Max(0, Math.Min(Math.Max(0, Links.Length - 1), value)); Invalidate(); } }

        /// <summary>The areas of the links where they were last drawn, in the figure's pixels (a link on two lines has two).</summary>
        internal List<KeyValuePair<Hyperlink, SKRect>> LinkRects
        {
            get
            {
                // laid out again where it was last placed (a link visited, a text changed since it was drawn)
                var found = new List<KeyValuePair<Hyperlink, SKRect>>();
                PixelRect last = LastRect;
                if (Links.Length == 0 || last.Width <= 0) return found;
                using (Arranged arranged = Arrange(last)) arranged.AddLinkRects(found);
                return found;
            }
        }

        private int LinkAt(ScottPlot.Pixel pixel)
        {
            foreach (KeyValuePair<Hyperlink, SKRect> r in LinkRects)
                if (r.Value.Contains(pixel.X, pixel.Y)) return Array.IndexOf(Links, r.Key);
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
            Hyperlink[] links = Links;
            if (links.Length == 0 || !IsEnabled) return InputResult.None;
            var key = action as KeyDown;
            if (key != null)
            {
                if (!IsFocused || !key.Key.Equals(Key.Enter)) return InputResult.None;
                Open(links[Math.Min(focusedLink, links.Length - 1)]);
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
                if (was == at && at < links.Length) Open(links[at]);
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
            Hyperlink[] links = Links;
            if (links.Length == 0) return rect;
            Hyperlink focused = links[Math.Min(focusedLink, links.Length - 1)];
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
                float width, naturalHeight;
                using (LayoutLease natural = Laid(float.PositiveInfinity, float.PositiveInfinity))
                {
                    width = natural.Layout.Width + 2;
                    naturalHeight = natural.Layout.Height;
                }
                if (wrapping != TextWrapping.Wrap) return new ScottPlot.PixelSize((float)Math.Ceiling(width), (float)Math.Ceiling(naturalHeight + pad));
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
                using (LayoutLease wrapped = Laid(Math.Max(1, w - 2), float.PositiveInfinity))
                    return new ScottPlot.PixelSize((float)Math.Ceiling(float.IsNaN(Width) ? Math.Min(width, Math.Max(w, 1)) : width), (float)Math.Ceiling(wrapped.Layout.Height + pad));
            }
        }

        // a layout in a rectangle: aligned across it, and its top left corner (nothing kept in fields: the mouse and the
        // render thread may arrange it at once)
        private struct Arranged : IDisposable
        {
            public LayoutLease Lease;
            public RichTextLayout.Placement Placement;
            public float X, Y;

            public void AddLinkRects(List<KeyValuePair<Hyperlink, SKRect>> found)
            {
                foreach (RichTextLayout.LinkArea a in Placement.LinkAreas)
                {
                    SKRect r = a.Rect;
                    r.Offset(X, Y);
                    found.Add(new KeyValuePair<Hyperlink, SKRect>(a.Link, r));
                }
            }

            public void Dispose() { Lease.Dispose(); }
        }

        private Arranged Arrange(PixelRect rect)
        {
            float width = Math.Max(1, rect.Width - 2);
            LayoutLease lease = Laid(width, rect.Height);
            RichTextLayout laid = lease.Layout;
            // at the top or the bottom when it is told so; else in the middle down its room, as one line is
            float spare = Math.Max(0, rect.Height - laid.Height);
            return new Arranged
            {
                Lease = lease,
                Placement = laid.Align(width, alignment),
                X = rect.Left + 1,
                Y = rect.Top + (VerticalAlignment == VerticalAlignment.Top ? 0 : VerticalAlignment == VerticalAlignment.Bottom ? spare : spare / 2),
            };
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (!Formatted)
            {
                string text = Text;
                if (string.IsNullOrEmpty(text)) return;
                SKTextAlign align = TextAlignment == TextAlignment.Left ? SKTextAlign.Left : TextAlignment == TextAlignment.Right ? SKTextAlign.Right : SKTextAlign.Center;
                float x = align == SKTextAlign.Left ? rect.Left : align == SKTextAlign.Right ? rect.Right : (rect.Left + rect.Right) / 2;
                float y = (rect.Top + rect.Bottom) / 2;
                using (SKPaint p = ControlPainter.Text(FontFamily, FontSize, Bold, Foreground, align))
                    ControlPainter.DrawTextMiddle(canvas, Fitted(p, text, rect.Width), x, y, p);
                return;
            }
            using (Arranged arranged = Arrange(rect))
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(rect.Left - 2, rect.Top - 2, rect.Right + 2, rect.Bottom + 2));
                arranged.Lease.Layout.Draw(canvas, arranged.X, arranged.Y, arranged.Placement);
                // the link under the mouse: a light fill, as a button
                Hyperlink[] links = Links;
                int hover = hoverLink;
                if (hover >= 0 && hover < links.Length && !options.Vector)
                {
                    var rects = new List<KeyValuePair<Hyperlink, SKRect>>();
                    arranged.AddLinkRects(rects);
                    using (SKPaint fill = ControlPainter.Fill(Figure != null && Figure.Theme != null && Figure.Theme.IsDark ? new Color(255, 255, 255, 18) : new Color(0, 0, 0, 12)))
                        foreach (KeyValuePair<Hyperlink, SKRect> r in rects)
                            if (r.Key == links[hover]) canvas.DrawRoundRect(r.Value, 3, 3, fill);
                }
                canvas.Restore();
            }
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
