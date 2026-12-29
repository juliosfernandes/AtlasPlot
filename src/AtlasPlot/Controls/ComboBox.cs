using System;
using System.Linq;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A drop-down choice drawn in the figure: a box showing the chosen option, which opens a menu of
    /// <see cref="Items"/> below it (the chosen one checked). <see cref="SelectionChanged"/> tells when the choice
    /// changes. The box looks the way <see cref="Button.Style"/> says, the menu the way <see cref="DropDownButton.MenuStyle"/> says.
    /// </summary>
    public class ComboBox : DropDownButton
    {
        private int selected = -1;

        /// <summary>A box of <paramref name="options"/>, the first one chosen (none when there are none).</summary>
        public ComboBox(params string[] options) : base("")
        {
            Items = new List<string>(options);
            selected = Items.Count > 0 ? 0 : -1;
            MenuMatchesWidth = true;
        }

        /// <summary>The options, in order.</summary>
        public List<string> Items { get; private set; }

        #region ItemsSource

        private ChoiceSource choices;
        private Binding displayMember;
        private bool listensToAttach;

        /// <summary>
        /// The objects it offers, as Avalonia's ItemsSource: an option per object, its text from <see cref="DisplayMemberBinding"/>
        /// (null: its ToString()). A live collection (<c>INotifyCollectionChanged</c>) and objects that say a property
        /// changed are followed, the object chosen staying chosen; a change on another thread is shown on the thread of the
        /// figure. The object chosen is <see cref="SelectedValue"/>. <see cref="Items"/> holds the texts made of it: options of
        /// your own and an ItemsSource do not go together.
        /// </summary>
        public System.Collections.IEnumerable ItemsSource
        {
            get { return choices != null ? choices.Source : null; }
            set
            {
                if (ReferenceEquals(value, ItemsSource)) return;
                if (value != null && choices == null && Items.Count > 0)
                    throw new InvalidOperationException("Items has options of its own: Items and ItemsSource do not go together (clear Items first)");
                if (!listensToAttach)
                {
                    listensToAttach = true;
                    AttachedChanged += (s, e) =>
                    {
                        if (choices == null) return;
                        if (Figure != null) choices.Attach(); else choices.Detach();
                    };
                }
                if (choices != null) choices.Detach();
                Items.Clear();
                choices = value == null ? null : new ChoiceSource(this, value, () => displayMember, () => SelectedIndex, ShowChoices);
                if (choices != null)
                {
                    choices.Build();
                    if (Figure != null) choices.Attach();
                }
                RaisePropertyChanged(nameof(ItemsSource));
                Invalidate();
            }
        }

        /// <summary>What an option shows of its object of <see cref="ItemsSource"/>, as Avalonia's DisplayMemberBinding (null: the object's ToString()).</summary>
        public Binding DisplayMemberBinding
        {
            get { return displayMember; }
            set { displayMember = value; if (choices != null) choices.Build(); RaisePropertyChanged(nameof(DisplayMemberBinding)); Invalidate(); }
        }

        /// <summary>The object of <see cref="ItemsSource"/> chosen (without one: the text chosen); setting it chooses that object. A binding to it goes both ways.</summary>
        public object SelectedValue
        {
            get
            {
                int i = SelectedIndex;
                if (choices == null) return SelectedItem;
                return i >= 0 && i < choices.Objects.Count ? choices.Objects[i] : null;
            }
            set
            {
                int i = IndexOfValue(value);
                SelectedIndex = i;
                wantedValue = i < 0 && value != null ? value : null;   // chosen when its object comes (a binding made before ItemsSource)
            }
        }

        // the texts of the source, the object chosen still chosen; when it is gone, SelectionChanged says what is chosen now
        private void ShowChoices(List<string> texts, int index, bool chosenGone)
        {
            Items.Clear();
            Items.AddRange(texts);
            if (index < 0 && wantedValue != null)
            {
                int w = IndexOfValue(wantedValue);
                if (w >= 0) { index = w; wantedValue = null; }
            }
            int target = index;
            applyingSource = true;
            try
            {
                if (target != selected) SelectedIndex = target;
                else if (chosenGone) RaiseChanged(SelectionChanged);
            }
            finally { applyingSource = false; }
            Invalidate();
        }

        // the index of an object of ItemsSource (without one: of a text), or -1
        private int IndexOfValue(object value)
        {
            if (value == null) return -1;
            if (choices == null) return Items.IndexOf(value as string);
            for (int k = 0; k < choices.Objects.Count; k++) if (Equals(choices.Objects[k], value)) return k;
            return -1;
        }

        private object wantedValue;

        internal void ItemsSourceApplyPendingForTests() { if (choices != null) choices.ApplyPending(); }
        private bool applyingSource;

        #endregion

        /// <summary>Shown when nothing is chosen.</summary>
        public string PlaceholderText { get { return placeholder; } set { SetProperty(ref placeholder, value); } }
        private string placeholder = Localization.Get("Choose…");

        /// <summary>Raised when the choice changes (from the menu or from code).</summary>
        public event EventHandler SelectionChanged;

        /// <summary>The index of the chosen option (-1: none).</summary>
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = value < -1 || value >= Items.Count ? -1 : value;
                if (v == selected) return;
                if (!applyingSource) wantedValue = null;
                selected = v;
                RaiseChanged(SelectionChanged);
            }
        }

        /// <summary>The chosen option (null: none); setting it chooses that option.</summary>
        public string SelectedItem
        {
            get { return selected >= 0 && selected < Items.Count ? Items[selected] : null; }
            set { SelectedIndex = value == null ? -1 : Items.IndexOf(value); }
        }

        /// <inheritdoc/>
        public override ScottPlot.PixelSize DesiredSize
        {
            get
            {
                // the longest option, so the box does not change size with the choice
                float widest = 0;
                foreach (string o in Items) widest = Math.Max(widest, ControlPainter.Measure(o, Style).Width);
                widest = Math.Max(widest, ControlPainter.Measure(PlaceholderText, Style).Width);
                return new ScottPlot.PixelSize((float)Math.Ceiling(widest + 16), (float)Math.Ceiling(ControlPainter.Measure("Ag", Style).Height));
            }
        }

        /// <summary>Room before the text in the box, for a picture a subclass draws there.</summary>
        protected virtual float TextIndent { get { return 0; } }

        /// <inheritdoc/>
        protected override InputResult OnKey(Key key)
        {
            if (IsDropDownOpen || Items.Count == 0 || !(key.Equals(Key.Up) || key.Equals(Key.Down))) return base.OnKey(key);
            SelectedIndex = Math.Max(0, Math.Min(Items.Count - 1, selected + (key.Equals(Key.Down) ? 1 : -1)));
            return InputResult.Done;
        }

        /// <inheritdoc/>
        protected override void OnOpening()
        {
            MenuItems.Clear();
            for (int i = 0; i < Items.Count; i++)
            {
                int index = i;
                MenuItems.Add(new MenuItem(Items[i], () => SelectedIndex = index) { IsChecked = i == selected });
            }
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (choices != null) { choices.ApplyPending(); choices.Check(Items.Count); }   // a change on another thread with nobody to post it to
            ControlState state = ControlPainter.StateOf(IsEnabled, IsPressed || IsDropDownOpen, IsPointerOver && !options.Vector);
            ControlPainter.DrawField(canvas, rect, Style, state);
            string text = SelectedItem ?? PlaceholderText;
            Color color = !IsEnabled || SelectedItem == null ? Style.DisabledTextColor : Style.TextColor;
            float midY = (rect.Top + rect.Bottom) / 2;
            using (SKPaint paint = ControlPainter.Text(Style.FontName, Style.FontSize, Style.Bold, color))
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(rect.Left, rect.Top, rect.Right - Style.PaddingX - 12, rect.Bottom));
                ControlPainter.DrawTextMiddle(canvas, text, rect.Left + Style.PaddingX + TextIndent, midY, paint);
                canvas.Restore();
            }
            float cx = rect.Right - Style.PaddingX + 2;
            using (SKPaint paint = ControlPainter.Stroke(IsEnabled ? Style.TextColor : Style.DisabledTextColor, 1.3f))
            using (var path = new SKPath())
            {
                bool up = IsDropDownOpen;
                path.MoveTo(cx - 4, up ? midY + 2 : midY - 2);
                path.LineTo(cx, up ? midY - 2 : midY + 2);
                path.LineTo(cx + 4, up ? midY + 2 : midY - 2);
                canvas.DrawPath(path, paint);
            }
        }
    }
}
