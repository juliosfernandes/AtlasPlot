using System;
using System.Linq;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>The look of a <see cref="RadioGroup"/>. Presets: <see cref="Light"/> (with an accent color) and <see cref="Dark"/>.</summary>
    public class RadioStyle
    {
        /// <summary>Diameter of a circle, in pixels.</summary>
        public float Size { get; set; } = 16;
        /// <summary>The ring and the dot of the chosen option.</summary>
        public Color AccentColor { get; set; } = new Color(15, 108, 189);
        /// <summary>The ring of the other options.</summary>
        public Color BorderColor { get; set; } = new Color(97, 97, 97);
        /// <summary>Inside of the circles.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255);
        /// <summary>A halo around the circle under the mouse.</summary>
        public Color HoverColor { get; set; } = new Color(15, 108, 189, 28);
        /// <summary>The labels.</summary>
        public Color LabelColor { get { return labelColor ?? new Color(36, 36, 36); } set { labelColor = value; } }
        private Color? labelColor;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 13;
        /// <summary>Height of each option (horizontal: the gap after each one).</summary>
        public float RowHeight { get; set; } = 28;
        /// <summary>Space between a circle and its label.</summary>
        public float LabelGap { get; set; } = 8;

        /// <summary>A copy to change without touching this one.</summary>
        public RadioStyle Clone() { return (RadioStyle)MemberwiseClone(); }

        /// <summary>This style in a figure with <paramref name="theme"/> (or null): the label nobody gave a color is the theme's.</summary>
        internal RadioStyle In(Theme theme)
        {
            if (theme == null || labelColor.HasValue) return this;
            RadioStyle s = Clone();
            s.labelColor = theme.Text;
            return s;
        }

        /// <summary>White circles, the chosen one with a dot of <paramref name="accent"/> (default blue).</summary>
        public static RadioStyle Light(Color? accent = null)
        {
            Color c = accent ?? new Color(15, 108, 189);
            return new RadioStyle { AccentColor = c, HoverColor = c.WithAlpha(28) };
        }

        /// <summary>For dark backgrounds.</summary>
        public static RadioStyle Dark(Color? accent = null)
        {
            Color c = accent ?? new Color(71, 158, 245);
            return new RadioStyle
            {
                AccentColor = c, HoverColor = c.WithAlpha(40), BorderColor = new Color(92, 92, 92),
                FillColor = new Color(41, 41, 41), LabelColor = new Color(245, 245, 245),
            };
        }
    }

    /// <summary>
    /// Radio buttons drawn in the figure: options of which one is chosen, one below the other (or side by side with
    /// <see cref="Orientation"/>). A click on a circle or its label chooses it; the Up and Down keys move the choice
    /// while the mouse is over it. <see cref="SelectionChanged"/> tells when the choice changes.
    /// </summary>
    public class RadioGroup : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                using (SKPaint p = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.LabelColor))
                {
                    float widest = 0, all = 0;
                    foreach (string o in Items) { float w = Style.Size + Style.LabelGap + p.MeasureText(o ?? ""); widest = Math.Max(widest, w); all += w + Style.RowHeight; }
                    return IsHorizontal
                        ? new ScottPlot.PixelSize((float)Math.Ceiling(all), Style.RowHeight)
                        : new ScottPlot.PixelSize((float)Math.Ceiling(widest + 4), Style.RowHeight * Math.Max(1, Items.Count));
                }
            }
        }

        private int selected, hover = -1, pressed = -1;
        private readonly List<SKRect> hitRects = new List<SKRect>();

        /// <summary>A group of <paramref name="options"/>, the first one chosen.</summary>
        public RadioGroup(params string[] options)
        {
            Items = new List<string>(options);
        }

        /// <summary>The options.</summary>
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
                if (i >= 0) SelectedIndex = i;   // one that is not there leaves the choice as it is (one is always chosen)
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
            int target = index >= 0 ? index : Math.Max(0, Math.Min(selected, texts.Count - 1));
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
        private bool applyingSource;

        #endregion

        /// <summary>The look.</summary>
        public RadioStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private RadioStyle style = RadioStyle.Light();

        /// <summary>Vertical (the default: one below the other) or horizontal (side by side).</summary>
        public Orientation Orientation { get { return orientation; } set { SetProperty(ref orientation, value); } }
        private Orientation orientation = Orientation.Vertical;

        private bool IsHorizontal { get { return Orientation == Orientation.Horizontal; } }


        /// <summary>Raised when the choice changes (from a click or from code).</summary>
        public event EventHandler SelectionChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>The index of the chosen option.</summary>
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = Math.Max(0, Math.Min(Items.Count - 1, value));
                if (v == selected) return;
                if (!applyingSource) wantedValue = null;
                selected = v;
                RaiseChanged(SelectionChanged);
            }
        }

        /// <summary>The chosen option.</summary>
        public string SelectedItem { get { return selected >= 0 && selected < Items.Count ? Items[selected] : null; } }

        private void Arrange(PixelRect rect)
        {
            hitRects.Clear();
            RadioStyle s = Style;
            float x = rect.Left + 2, y = rect.Top;
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.LabelColor))
                foreach (string option in Items)
                {
                    float w = s.Size + s.LabelGap + text.MeasureText(option ?? "");
                    if (IsHorizontal)
                    {
                        hitRects.Add(new SKRect(x, rect.Top, x + w, rect.Bottom));
                        x += w + s.RowHeight;
                    }
                    else
                    {
                        hitRects.Add(new SKRect(x, y, x + w, y + s.RowHeight));
                        y += s.RowHeight;
                    }
                }
        }

        private int OptionAt(Pixel p)
        {
            Arrange(LastRect);
            for (int i = 0; i < hitRects.Count; i++) if (hitRects[i].Contains(p.X, p.Y)) return i;
            return -1;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var mouse = action as IMouseAction;
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    pressed = OptionAt(button.Pixel);
                    return pressed >= 0 ? InputResult.Primary : InputResult.None;
                }
                if (pressed >= 0 && OptionAt(button.Pixel) == pressed) SelectedIndex = pressed;
                pressed = -1;
                return InputResult.Done;
            }
            if (pressed >= 0) return InputResult.Primary;
            if (mouse is MouseMove)
            {
                int at = OptionAt(mouse.Pixel);
                if (at == hover) return InputResult.None;
                hover = at;
                Invalidate();   // only its own look changed
                return InputResult.None;
            }
            var key = action as KeyDown;
            if (key != null && (key.Key.Equals(Key.Up) || key.Key.Equals(Key.Down) || key.Key.Equals(Key.Left) || key.Key.Equals(Key.Right)))
            {
                SelectedIndex += key.Key.Equals(Key.Down) || key.Key.Equals(Key.Right) ? 1 : -1;
                return InputResult.Done;
            }
            return InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -1; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (choices != null) { choices.ApplyPending(); choices.Check(Items.Count); }   // a change on another thread with nobody to post it to
            RadioStyle s = Style.In(AppliedTheme);
            Arrange(rect);
            if (!IsEnabled) canvas.SaveLayer(new SKPaint { Color = new SKColor(255, 255, 255, 115) });
            for (int i = 0; i < Items.Count; i++)
            {
                SKRect hit = hitRects[i];
                RadioButton.DrawChoice(canvas, s, hit.Left, IsHorizontal ? (rect.Top + rect.Bottom) / 2 : hit.MidY, Items[i], i == selected,
                    i == hover && IsEnabled && !options.Vector);
            }
            if (!IsEnabled) canvas.Restore();
        }
    }
}
