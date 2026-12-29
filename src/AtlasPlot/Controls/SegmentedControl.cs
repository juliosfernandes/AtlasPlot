using System;
using System.Linq;
using System.Collections.Generic;
using AtlasPlot.Animations;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// The look of a <see cref="SegmentedControl"/>. Presets: <see cref="Ios"/> (a white thumb on a gray track),
    /// <see cref="Accent"/> (a colored thumb), <see cref="Outline"/> (outlined segments with dividers) and
    /// <see cref="Dark"/>.
    /// </summary>
    public class SegmentedStyle
    {
        /// <summary>Background of the whole control.</summary>
        public Color TrackColor { get; set; } = new Color(240, 240, 240);
        /// <summary>The thumb behind the chosen segment.</summary>
        public Color ThumbColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Text of the segments.</summary>
        public Color TextColor { get; set; } = new Color(66, 66, 66);
        /// <summary>Text of the chosen segment.</summary>
        public Color SelectedTextColor { get; set; } = new Color(36, 36, 36);
        /// <summary>Highlight of the segment under the mouse.</summary>
        public Color HoverFillColor { get; set; } = new Color(0, 0, 0, 12);
        /// <summary>Border of the control (transparent: none).</summary>
        public Color BorderColor { get; set; } = Colors.Transparent;
        /// <summary>Lines between segments (transparent: none).</summary>
        public Color DividerColor { get; set; } = Colors.Transparent;
        /// <summary>Corner radius (a negative value: fully round).</summary>
        public float CornerRadius { get; set; } = 4;
        /// <summary>Space between the track's edge and the thumb.</summary>
        public float Padding { get; set; } = 2;
        /// <summary>Shadow of the thumb (transparent: none).</summary>
        public Color ThumbShadowColor { get; set; } = new Color(0, 0, 0, 40);
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 13;
        /// <summary>Bold text for the chosen segment.</summary>
        public bool SelectedBold { get; set; } = true;
        /// <summary>Time the thumb takes to slide, in seconds (0: no animation).</summary>
        public double AnimationSeconds { get; set; } = 0.18;

        /// <summary>A copy to change without touching this one.</summary>
        public SegmentedStyle Clone() { return (SegmentedStyle)MemberwiseClone(); }

        /// <summary>The default look on a light background: a white thumb on light gray, with small corners.</summary>
        public static SegmentedStyle Light() { return new SegmentedStyle(); }

        /// <summary>A white thumb on a gray track (as on iOS).</summary>
        public static SegmentedStyle Ios() { return new SegmentedStyle { TrackColor = new Color(229, 229, 234), CornerRadius = 9, Padding = 3 }; }

        /// <summary>A thumb of <paramref name="color"/> (default blue) with white text.</summary>
        public static SegmentedStyle Accent(Color? color = null)
        {
            return new SegmentedStyle
            {
                TrackColor = new Color(245, 245, 245), ThumbColor = color ?? new Color(15, 108, 189), SelectedTextColor = new Color(255, 255, 255),
                CornerRadius = -1,
            };
        }

        /// <summary>Outlined segments with dividers, the chosen one tinted with <paramref name="color"/> (Material).</summary>
        public static SegmentedStyle Outline(Color? color = null)
        {
            Color c = color ?? new Color(15, 108, 189);
            return new SegmentedStyle
            {
                TrackColor = new Color(255, 255, 255), ThumbColor = c.WithAlpha(30), SelectedTextColor = c, BorderColor = new Color(209, 209, 209),
                DividerColor = new Color(209, 209, 209), Padding = 0, ThumbShadowColor = Colors.Transparent,
            };
        }

        /// <summary>For dark backgrounds.</summary>
        public static SegmentedStyle Dark()
        {
            return new SegmentedStyle
            {
                TrackColor = new Color(41, 41, 41), ThumbColor = new Color(102, 102, 102), TextColor = new Color(173, 173, 173),
                SelectedTextColor = new Color(255, 255, 255), HoverFillColor = new Color(255, 255, 255, 18), ThumbShadowColor = new Color(0, 0, 0, 90),
            };
        }
    }

    /// <summary>
    /// A row of segments, one of them chosen, drawn in the figure (Pan | Zoom | Select): a click chooses a segment and
    /// the thumb slides to it; the Left and Right keys move it while the mouse is over it.
    /// <see cref="SelectionChanged"/> tells when the choice changes. Its look is a <see cref="SegmentedStyle"/>.
    /// </summary>
    public class SegmentedControl : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                float w = 2 * Style.Padding;
                using (SKPaint p = ControlPainter.Text(Style.FontName, Style.FontSize, Style.SelectedBold, Style.TextColor))
                    foreach (string s in Items) w += Math.Max(48, p.MeasureText(s ?? "") + 28);
                return new ScottPlot.PixelSize((float)Math.Ceiling(w), (float)Math.Ceiling(Style.FontSize * 2.4f));
            }
        }

        private int selected;
        private int hover = -1, pressed = -1;
        private double shown, from, startTime = double.NaN;
        private IFrameUpdate sliding;

        /// <summary>A control with the <paramref name="options"/>, the first one chosen.</summary>
        public SegmentedControl(params string[] options)
        {
            Items = new List<string>(options);
        }

        /// <summary>The texts of the segments.</summary>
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
        public SegmentedStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private SegmentedStyle style = SegmentedStyle.Light();


        /// <summary>Raised when the chosen segment changes (from a click or from code).</summary>
        public event EventHandler SelectionChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>The index of the chosen segment.</summary>
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = Math.Max(0, Math.Min(Items.Count - 1, value));
                if (v == selected) return;
                if (!applyingSource) wantedValue = null;
                from = Position;
                selected = v;
                Slide();
                RaiseChanged(SelectionChanged);
            }
        }

        /// <summary>The text of the chosen segment.</summary>
        public string SelectedItem { get { return selected >= 0 && selected < Items.Count ? Items[selected] : null; } }

        // where the thumb is drawn, in segments: sliding while a control runs frames, at its end when none does
        private double Position { get { return sliding != null && double.IsNaN(startTime) ? selected : sliding != null ? shown : selected; } }

        private void Slide()
        {
            if (Figure == null || Style.AnimationSeconds <= 0) { sliding = null; return; }
            startTime = double.NaN;
            shown = from;
            if (sliding != null) return;
            sliding = new FrameUpdate(time =>
            {
                if (double.IsNaN(startTime)) startTime = time;
                double t = Math.Min(1, (time - startTime) / Style.AnimationSeconds);
                shown = from + (selected - from) * (1 - Math.Pow(1 - t, 3));
                if (t < 1) return true;
                if (Figure != null) Figure.FrameUpdates.Remove(sliding);
                sliding = null;
                return false;
            });
            Figure.FrameUpdates.Add(sliding);
        }

        private float SegmentWidth(PixelRect r) { return Items.Count == 0 ? 0 : (r.Width - 2 * Style.Padding) / Items.Count; }

        private int SegmentAt(Pixel p)
        {
            PixelRect r = LastRect;
            if (!r.Contains(p) || Items.Count == 0) return -1;
            int i = (int)Math.Floor((p.X - r.Left - Style.Padding) / SegmentWidth(r));
            return Math.Max(0, Math.Min(Items.Count - 1, i));
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var mouse = action as IMouseAction;
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed) { pressed = SegmentAt(button.Pixel); return InputResult.Primary; }
                int at = SegmentAt(button.Pixel);
                if (pressed >= 0 && at == pressed) SelectedIndex = at;
                pressed = -1;
                return InputResult.Done;
            }
            if (pressed >= 0) return InputResult.Primary;
            if (mouse is MouseMove)
            {
                int at = SegmentAt(mouse.Pixel);
                if (at == hover) return InputResult.Consumed;
                hover = at;
                Invalidate();   // only its own look changed
                return InputResult.Consumed;
            }
            var key = action as KeyDown;
            if (key != null && (key.Key.Equals(Key.Left) || key.Key.Equals(Key.Right)))
            {
                SelectedIndex += key.Key.Equals(Key.Right) ? 1 : -1;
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
            SegmentedStyle s = Style;
            if (Items.Count == 0) return;
            var box = new SKRect(rect.Left + 0.5f, rect.Top + 0.5f, rect.Right - 0.5f, rect.Bottom - 0.5f);
            float radius = s.CornerRadius < 0 ? box.Height / 2 : s.CornerRadius;
            if (!IsEnabled) canvas.SaveLayer(new SKPaint { Color = new SKColor(255, 255, 255, 115) });
            using (SKPaint fill = ControlPainter.Fill(s.TrackColor)) canvas.DrawRoundRect(box, radius, radius, fill);

            float w = SegmentWidth(rect), pad = s.Padding;
            float inner = Math.Max(0, radius - pad);
            if (hover >= 0 && hover != selected && !options.Vector && IsEnabled)
                using (SKPaint fill = ControlPainter.Fill(s.HoverFillColor))
                    canvas.DrawRoundRect(SKRect.Create(box.Left + pad + hover * w, box.Top + pad, w, box.Height - 2 * pad), inner, inner, fill);

            // the thumb, possibly between two segments while it slides
            var thumb = SKRect.Create(box.Left + pad + (float)Position * w, box.Top + pad, w, box.Height - 2 * pad);
            using (var shape = new SKRoundRect(thumb, inner))
            {
                ControlPainter.DrawShadow(canvas, shape, s.ThumbShadowColor, 3, 1);
                using (SKPaint fill = ControlPainter.Fill(s.ThumbColor)) canvas.DrawRoundRect(shape, fill);
            }

            if (s.DividerColor.A > 0)
                using (var line = new SKPaint { Color = ControlPainter.Sk(s.DividerColor), StrokeWidth = 1 })
                    for (int i = 1; i < Items.Count; i++)
                    {
                        float x = (float)Math.Round(box.Left + pad + i * w) + 0.5f;
                        canvas.DrawLine(x, box.Top, x, box.Bottom, line);
                    }
            if (s.BorderColor.A > 0)
                using (SKPaint border = ControlPainter.Stroke(s.BorderColor, 1)) canvas.DrawRoundRect(box, radius, radius, border);

            for (int i = 0; i < Items.Count; i++)
            {
                bool chosen = i == selected;
                using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, chosen && s.SelectedBold, chosen ? s.SelectedTextColor : s.TextColor, SKTextAlign.Center))
                {
                    var cell = SKRect.Create(box.Left + pad + i * w, box.Top, w, box.Height);
                    canvas.Save();
                    canvas.ClipRect(cell);
                    ControlPainter.DrawTextMiddle(canvas, Items[i], cell.MidX, cell.MidY, text);
                    canvas.Restore();
                }
            }
            if (!IsEnabled) canvas.Restore();
        }
    }
}
