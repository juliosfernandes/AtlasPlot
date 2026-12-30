using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using AtlasPlot.Interactivity;
using Color = ScottPlot.Color;

namespace AtlasPlot.Controls.Documents
{
    /// <summary>
    /// A piece of the formatted text of a <see cref="TextBlock"/> (its <see cref="TextBlock.Inlines"/>), as in Avalonia: a
    /// <see cref="Run"/> of text, a <see cref="Span"/> of other pieces (<see cref="Bold"/>, <see cref="Italic"/>,
    /// <see cref="Underline"/>, a <see cref="Hyperlink"/>), a <see cref="LineBreak"/>. What a piece does not set comes from
    /// the span it is in, and at the top from the TextBlock (which follows the theme).
    /// </summary>
    public abstract class Inline
    {
        private string fontFamily;
        private float? fontSize;
        private FontWeight? fontWeight;
        private FontStyle? fontStyle;
        private Color? foreground, background;
        private TextDecorations? decorations;

        /// <summary>Font family (null: that of the span or the TextBlock).</summary>
        public string FontFamily { get { return fontFamily; } set { if (Equals(fontFamily, value)) return; fontFamily = value; OnChanged(); } }

        /// <summary>Text size in pixels (null: that of the span or the TextBlock).</summary>
        public float? FontSize { get { return fontSize; } set { if (Equals(fontSize, value)) return; fontSize = value; OnChanged(); } }

        /// <summary>How heavy the text is (null: as the span or the TextBlock).</summary>
        public FontWeight? FontWeight { get { return fontWeight; } set { if (Equals(fontWeight, value)) return; fontWeight = value; OnChanged(); } }

        /// <summary>Upright or italic (null: as the span or the TextBlock).</summary>
        public FontStyle? FontStyle { get { return fontStyle; } set { if (Equals(fontStyle, value)) return; fontStyle = value; OnChanged(); } }

        /// <summary>Text color (null: that of the span or the TextBlock).</summary>
        public Color? Foreground { get { return foreground; } set { if (Equals(foreground, value)) return; foreground = value; OnChanged(); } }

        /// <summary>A color behind the text (null: that of the span, else none).</summary>
        public Color? Background { get { return background; } set { if (Equals(background, value)) return; background = value; OnChanged(); } }

        /// <summary>Lines under or through the text, added to those of the span (null: as the span).</summary>
        public TextDecorations? TextDecorations { get { return decorations; } set { if (Equals(decorations, value)) return; decorations = value; OnChanged(); } }

        /// <summary>The span it is in (null: at the top, or in no TextBlock).</summary>
        public Span Parent { get; internal set; }

        /// <summary>The collection it is in (null: none).</summary>
        internal InlineCollection Collection { get; set; }

        /// <summary>Something changed that changes how the text looks or where it goes.</summary>
        internal event Action Changed;

        internal void OnChanged()
        {
            Action changed = Changed;
            if (changed != null) changed();
        }

        /// <summary>Its text, as a reader hears it.</summary>
        internal abstract void AppendText(System.Text.StringBuilder text);

        /// <summary>Its text (a line break as a new line).</summary>
        internal string PlainText
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                AppendText(sb);
                return sb.ToString();
            }
        }
    }

    /// <summary>A run of text, all of it in one style (Avalonia's Run).</summary>
    public class Run : Inline
    {
        private string text;
        private List<KeyValuePair<string, Binding>> bindings;

        /// <summary>A run with no text.</summary>
        public Run() { }

        /// <summary>A run showing <paramref name="text"/>.</summary>
        public Run(string text) { this.text = text; }

        /// <summary>The text.</summary>
        public string Text { get { return text; } set { if (text == value) return; text = value; OnChanged(); } }

        /// <summary>
        /// Ties a property of the run ("Text", "Foreground"…) to a value of the data context of its TextBlock, as a binding of a
        /// control: <c>run.Bind("Text", new Binding("Name"))</c>. It is read while the run is in a TextBlock; the values go one way.
        /// </summary>
        public void Bind(string property, Binding binding)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (GetType().GetProperty(property ?? "") == null) throw new ArgumentException("Run has no property " + property, nameof(property));
            if (bindings == null) bindings = new List<KeyValuePair<string, Binding>>();
            bindings.RemoveAll(b => b.Key == property);
            bindings.Add(new KeyValuePair<string, Binding>(property, binding));
            OnChanged();   // the TextBlock binds it again
        }

        /// <summary>The bindings made with <see cref="Bind"/>: each property and its binding.</summary>
        public IReadOnlyList<KeyValuePair<string, Binding>> Bindings
        {
            get { return (IReadOnlyList<KeyValuePair<string, Binding>>)bindings ?? new KeyValuePair<string, Binding>[0]; }
        }

        internal override void AppendText(System.Text.StringBuilder sb) { sb.Append(text); }
    }

    /// <summary>A line break: the text goes on in the next line (Avalonia's LineBreak).</summary>
    public class LineBreak : Inline
    {
        internal override void AppendText(System.Text.StringBuilder sb) { sb.Append('\n'); }
    }

    /// <summary>Pieces of text kept together, which give them what they do not set themselves (Avalonia's Span).</summary>
    public class Span : Inline
    {
        /// <summary>An empty span.</summary>
        public Span() { Inlines = new InlineCollection(this); }

        /// <summary>A span of <paramref name="inline"/>, as WPF's.</summary>
        public Span(Inline inline) : this(new[] { inline }) { }

        /// <summary>A span of <paramref name="inlines"/>.</summary>
        public Span(params Inline[] inlines) : this() { foreach (Inline i in inlines) Inlines.Add(i); }

        /// <summary>The pieces in it.</summary>
        public InlineCollection Inlines { get; private set; }

        internal override void AppendText(System.Text.StringBuilder sb) { foreach (Inline i in Inlines) i.AppendText(sb); }
    }

    /// <summary>Bold text (Avalonia's Bold).</summary>
    public class Bold : Span
    {
        /// <summary>Bold <paramref name="inline"/>, as WPF's.</summary>
        public Bold(Inline inline) : this(new[] { inline }) { }

        /// <summary>Bold <paramref name="inlines"/>.</summary>
        public Bold(params Inline[] inlines) : base(inlines) { FontWeight = Controls.FontWeight.Bold; }
    }

    /// <summary>Italic text (Avalonia's Italic).</summary>
    public class Italic : Span
    {
        /// <summary>Italic <paramref name="inline"/>, as WPF's.</summary>
        public Italic(Inline inline) : this(new[] { inline }) { }

        /// <summary>Italic <paramref name="inlines"/>.</summary>
        public Italic(params Inline[] inlines) : base(inlines) { FontStyle = Controls.FontStyle.Italic; }
    }

    /// <summary>Underlined text (Avalonia's Underline).</summary>
    public class Underline : Span
    {
        /// <summary>Underlined <paramref name="inline"/>, as WPF's.</summary>
        public Underline(Inline inline) : this(new[] { inline }) { }

        /// <summary>Underlined <paramref name="inlines"/>.</summary>
        public Underline(params Inline[] inlines) : base(inlines) { TextDecorations = Controls.TextDecorations.Underline; }
    }

    /// <summary>
    /// A link in the text, as WPF's Hyperlink: drawn in the theme's <see cref="Theme.Link"/> color and underlined (toward purple
    /// once <see cref="IsVisited"/>). A click, or Enter once Tab came to it, raises <see cref="Click"/> and opens
    /// <see cref="NavigateUri"/> with the rules of <see cref="HyperlinkButton"/>: only an http, https or mailto address opens.
    /// It may break across lines.
    /// </summary>
    public class Hyperlink : Span
    {
        private Uri navigateUri;
        private bool isVisited;

        /// <summary>A link of <paramref name="inline"/>, opening nothing yet, as WPF's.</summary>
        public Hyperlink(Inline inline) : this(new[] { inline }) { }

        /// <summary>A link of <paramref name="inlines"/>, opening nothing yet.</summary>
        public Hyperlink(params Inline[] inlines) : base(inlines) { }

        /// <summary>The address it opens: http, https or mailto (any other only raises Click); null: none.</summary>
        public Uri NavigateUri { get { return navigateUri; } set { if (Equals(navigateUri, value)) return; navigateUri = value; OnChanged(); } }

        /// <summary>True once its address was opened (or set from code): drawn in the color of a link already visited.</summary>
        public bool IsVisited { get { return isVisited; } set { if (isVisited == value) return; isVisited = value; OnChanged(); } }

        /// <summary>Raised when it is clicked, or Enter is pressed on it, before its address opens.</summary>
        public event EventHandler Click;

        internal void RaiseClick()
        {
            EventHandler handler = Click;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// The pieces of a <see cref="TextBlock"/> or a <see cref="Span"/>, as Avalonia's InlineCollection: <c>Add("text")</c> adds
    /// a <see cref="Run"/>. A piece belongs to one collection at a time.
    /// </summary>
    public class InlineCollection : Collection<Inline>
    {
        private readonly Span owner;

        /// <summary>An empty collection, for <see cref="TextBlock.Inlines"/>.</summary>
        public InlineCollection() { }

        internal InlineCollection(Span owner) { this.owner = owner; }

        /// <summary>Something in it changed: a piece added or removed, or one of its own changed.</summary>
        internal event Action Changed;

        /// <summary>Adds a <see cref="Run"/> of <paramref name="text"/>.</summary>
        public void Add(string text) { Add(new Run(text)); }

        /// <summary>Its text, as a reader hears it (a line break as a new line).</summary>
        public string Text
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                foreach (Inline i in this) i.AppendText(sb);
                return sb.ToString();
            }
        }

        /// <inheritdoc/>
        protected override void InsertItem(int index, Inline item)
        {
            Accept(item, null);
            base.InsertItem(index, item);
            Adopt(item);
            Raise();
        }

        /// <inheritdoc/>
        protected override void SetItem(int index, Inline item)
        {
            Accept(item, this[index]);
            Release(this[index]);
            base.SetItem(index, item);
            Adopt(item);
            Raise();
        }

        /// <inheritdoc/>
        protected override void RemoveItem(int index)
        {
            Release(this[index]);
            base.RemoveItem(index);
            Raise();
        }

        /// <inheritdoc/>
        protected override void ClearItems()
        {
            foreach (Inline i in this) Release(i);
            base.ClearItems();
            Raise();
        }

        // an inline it may hold: one in no other collection (or the one it replaces), and not the span it is in, nor one that
        // holds that span (a span in itself would be drawn forever)
        private void Accept(Inline item, Inline replaced)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (item.Collection != null && !ReferenceEquals(item, replaced)) throw new InvalidOperationException("The inline is already in a collection: remove it from there first.");
            for (Span span = owner; span != null; span = span.Parent)
                if (ReferenceEquals(span, item)) throw new InvalidOperationException("A span cannot hold itself, nor a span that holds it.");
        }

        private void Adopt(Inline item)
        {
            item.Collection = this;
            item.Parent = owner;
            item.Changed += Raise;
            var span = item as Span;
            if (span != null) span.Inlines.Changed += Raise;
        }

        private void Release(Inline item)
        {
            item.Collection = null;
            item.Parent = null;
            item.Changed -= Raise;
            var span = item as Span;
            if (span != null) span.Inlines.Changed -= Raise;
        }

        private void Raise()
        {
            Action changed = Changed;
            if (changed != null) changed();
        }
    }
}
