using System;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Widgets
{
    /// <summary>The look of a <see cref="RadioGroup"/>. Presets: <see cref="Light"/> (with an accent color) and <see cref="Dark"/>.</summary>
    public class RadioStyle
    {
        /// <summary>Diameter of a circle, in pixels.</summary>
        public float Size { get; set; } = 18;
        /// <summary>The ring and the dot of the chosen option.</summary>
        public Color AccentColor { get; set; } = new Color(37, 99, 235);
        /// <summary>The ring of the other options.</summary>
        public Color BorderColor { get; set; } = new Color(156, 163, 175);
        /// <summary>Inside of the circles.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255);
        /// <summary>A halo around the circle under the mouse.</summary>
        public Color HoverColor { get; set; } = new Color(37, 99, 235, 28);
        /// <summary>The labels.</summary>
        public Color LabelColor { get; set; } = new Color(17, 24, 39);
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

        /// <summary>White circles, the chosen one with a dot of <paramref name="accent"/> (default blue).</summary>
        public static RadioStyle Light(Color? accent = null)
        {
            Color c = accent ?? new Color(37, 99, 235);
            return new RadioStyle { AccentColor = c, HoverColor = c.WithAlpha(28) };
        }

        /// <summary>For dark backgrounds.</summary>
        public static RadioStyle Dark(Color? accent = null)
        {
            Color c = accent ?? new Color(96, 165, 250);
            return new RadioStyle
            {
                AccentColor = c, HoverColor = c.WithAlpha(40), BorderColor = new Color(107, 114, 128),
                FillColor = new Color(31, 41, 55), LabelColor = new Color(243, 244, 246),
            };
        }
    }

    /// <summary>
    /// Radio buttons drawn in the figure: options of which one is chosen, one below the other (or side by side with
    /// <see cref="Orientation"/>). A click on a circle or its label chooses it; the Up and Down keys move the choice
    /// while the mouse is over it. <see cref="SelectionChanged"/> tells when the choice changes.
    /// </summary>
    public class RadioGroup : Widget, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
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
                    foreach (string o in Options) { float w = Style.Size + Style.LabelGap + p.MeasureText(o ?? ""); widest = Math.Max(widest, w); all += w + Style.RowHeight; }
                    return IsHorizontal
                        ? new ScottPlot.PixelSize((float)Math.Ceiling(all), Style.RowHeight)
                        : new ScottPlot.PixelSize((float)Math.Ceiling(widest + 4), Style.RowHeight * Math.Max(1, Options.Count));
                }
            }
        }

        private int selected, hover = -1, pressed = -1;
        private readonly List<SKRect> hitRects = new List<SKRect>();

        /// <summary>A group of <paramref name="options"/>, the first one chosen.</summary>
        public RadioGroup(params string[] options)
        {
            Options = new List<string>(options);
        }

        /// <summary>The options.</summary>
        public List<string> Options { get; private set; }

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
        protected override int DefaultZOrder { get { return 100; } }

        /// <summary>The index of the chosen option.</summary>
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = Math.Max(0, Math.Min(Options.Count - 1, value));
                if (v == selected) return;
                selected = v;
                RaiseChanged(SelectionChanged);
            }
        }

        /// <summary>The chosen option.</summary>
        public string SelectedOption { get { return selected >= 0 && selected < Options.Count ? Options[selected] : null; } }

        private void Arrange(PixelRect rect)
        {
            hitRects.Clear();
            RadioStyle s = Style;
            float x = rect.Left + 2, y = rect.Top;
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.LabelColor))
                foreach (string option in Options)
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
            RadioStyle s = Style;
            Arrange(rect);
            if (!IsEnabled) canvas.SaveLayer(new SKPaint { Color = new SKColor(255, 255, 255, 115) });
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.LabelColor))
                for (int i = 0; i < Options.Count; i++)
                {
                    SKRect hit = hitRects[i];
                    float r = s.Size / 2, cx = hit.Left + r, cy = IsHorizontal ? (rect.Top + rect.Bottom) / 2 : hit.MidY;
                    bool chosen = i == selected;
                    if (i == hover && IsEnabled && !options.Vector)
                        using (SKPaint halo = ControlPainter.Fill(s.HoverColor)) canvas.DrawCircle(cx, cy, r * 1.6f, halo);
                    using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawCircle(cx, cy, r, fill);
                    using (SKPaint ring = ControlPainter.Stroke(chosen ? s.AccentColor : s.BorderColor, chosen ? 2 : 1.5f))
                        canvas.DrawCircle(cx, cy, r - 1, ring);
                    if (chosen)
                        using (SKPaint dot = ControlPainter.Fill(s.AccentColor)) canvas.DrawCircle(cx, cy, r * 0.45f, dot);
                    ControlPainter.DrawTextMiddle(canvas, Options[i], hit.Left + s.Size + s.LabelGap, cy, text);
                }
            if (!IsEnabled) canvas.Restore();
        }
    }
}
