using System;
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
    /// <summary>The shape of a <see cref="Slider"/>'s thumb.</summary>
    public enum ThumbShape
    {
        /// <summary>A circle.</summary>
        Circle,
        /// <summary>A rounded square.</summary>
        Square,
        /// <summary>A narrow rounded bar across the track.</summary>
        Bar,
    }

    /// <summary>
    /// The look of a <see cref="Slider"/>. Presets: <see cref="Modern"/> (a white thumb ringed in the accent color),
    /// <see cref="Material"/> (a filled thumb with a halo while it is used), <see cref="Minimal"/> (a thin track and a
    /// small thumb), <see cref="Bar"/> (a thick track and a bar thumb) and <see cref="Dark"/>.
    /// </summary>
    public class SliderStyle
    {
        /// <summary>Thickness of the track, in pixels.</summary>
        public float TrackThickness { get; set; } = 4;
        /// <summary>The track beyond the value.</summary>
        public Color TrackColor { get { return trackColor ?? new Color(224, 224, 224); } set { trackColor = value; } }
        private Color? trackColor;
        /// <summary>The track up to the value.</summary>
        public Color FillColor { get { return fillColor ?? (isInk ? new Color(36, 36, 36) : new Color(15, 108, 189)); } set { fillColor = value; } }
        private Color? fillColor;
        /// <summary>Shape of the thumb.</summary>
        public ThumbShape ThumbShape { get; set; } = ThumbShape.Circle;
        /// <summary>Size of the thumb (its diameter; its height for a bar).</summary>
        public float ThumbSize { get; set; } = 20;
        /// <summary>Inside of the thumb.</summary>
        public Color ThumbColor { get { return thumbColor ?? (isInk ? new Color(36, 36, 36) : new Color(15, 108, 189)); } set { thumbColor = value; } }
        private Color? thumbColor;
        /// <summary>Ring of the thumb (transparent: none).</summary>
        public Color ThumbBorderColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Width of the ring.</summary>
        public float ThumbBorderWidth { get; set; } = 4;
        /// <summary>A thin line around the thumb (transparent: none).</summary>
        public Color ThumbOutlineColor { get; set; } = new Color(209, 209, 209);
        /// <summary>Shadow under the thumb (transparent: none).</summary>
        public Color ShadowColor { get; set; } = new Color(0, 0, 0, 0);
        /// <summary>Blur of the shadow.</summary>
        public float ShadowBlur { get; set; } = 4;
        /// <summary>A halo around the thumb under the mouse and while dragged (transparent: none).</summary>
        public Color HaloColor { get; set; } = new Color(0, 0, 0, 0);
        /// <summary>How much the thumb grows under the mouse and while dragged.</summary>
        public float HoverGrowth { get; set; } = 1;
        /// <summary>Tick marks (see <see cref="Slider.TickFrequency"/>).</summary>
        public Color TickColor { get { return tickColor ?? new Color(189, 189, 189); } set { tickColor = value; } }
        private Color? tickColor;
        /// <summary>The label.</summary>
        public Color LabelColor { get { return labelColor ?? new Color(36, 36, 36); } set { labelColor = value; } }
        private Color? labelColor;
        /// <summary>The value text.</summary>
        public Color ValueColor { get { return valueColor ?? new Color(66, 66, 66); } set { valueColor = value; } }
        private Color? valueColor;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 13;
        /// <summary>Opacity of a disabled slider.</summary>
        public float DisabledOpacity { get; set; } = 0.45f;

        /// <summary>A copy to change without touching this one.</summary>
        public SliderStyle Clone() { return (SliderStyle)MemberwiseClone(); }

        // the fill and the thumb are the color of the text, unless they are set (Minimal)
        private bool isInk;

        /// <summary>This style in a figure with <paramref name="theme"/> (or null): the colors nobody set are the theme's.</summary>
        internal SliderStyle In(Theme theme)
        {
            if (theme == null || (trackColor.HasValue && fillColor.HasValue && thumbColor.HasValue && tickColor.HasValue && labelColor.HasValue && valueColor.HasValue)) return this;
            SliderStyle s = Clone();
            s.trackColor = trackColor ?? theme.Border;
            s.fillColor = fillColor ?? (isInk ? theme.Text : theme.Accent);
            s.thumbColor = thumbColor ?? (isInk ? theme.Text : theme.Accent);
            s.tickColor = tickColor ?? (theme.IsDark ? new Color(117, 117, 117) : TickColor);
            s.labelColor = labelColor ?? theme.Text;
            s.valueColor = valueColor ?? theme.MutedText;
            return s;
        }

        /// <summary>The default look on a light background (<see cref="Modern"/>).</summary>
        public static SliderStyle Light() { return Fluent(); }

        /// <summary>A dot of <paramref name="color"/> in a white circle, as in Microsoft Office (the default).</summary>
        public static SliderStyle Fluent(Color? color = null)
        {
            Color c = color ?? new Color(15, 108, 189);
            return new SliderStyle { FillColor = c, ThumbColor = c };
        }

        /// <summary>A white thumb ringed in <paramref name="color"/> (default blue).</summary>
        public static SliderStyle Modern(Color? color = null)
        {
            Color c = color ?? new Color(15, 108, 189);
            return new SliderStyle
            {
                FillColor = c, ThumbSize = 18, ThumbColor = new Color(255, 255, 255), ThumbBorderColor = c, ThumbBorderWidth = 2, ThumbOutlineColor = Colors.Transparent,
                ShadowColor = new Color(0, 0, 0, 50), HaloColor = c.WithAlpha(30), HoverGrowth = 2,
            };
        }

        /// <summary>A thumb filled with <paramref name="color"/> and a halo while it is used (Material Design).</summary>
        public static SliderStyle Material(Color? color = null)
        {
            Color c = color ?? new Color(103, 80, 164);
            return new SliderStyle
            {
                TrackThickness = 4, TrackColor = c.WithAlpha(60), FillColor = c, ThumbSize = 20, ThumbColor = c,
                ThumbBorderColor = Colors.Transparent, ThumbOutlineColor = Colors.Transparent, ShadowColor = Colors.Transparent, HaloColor = c.WithAlpha(40), HoverGrowth = 0,
            };
        }

        /// <summary>A thin track and a small thumb, in <paramref name="color"/> (default: the color of the text).</summary>
        public static SliderStyle Minimal(Color? color = null)
        {
            return new SliderStyle
            {
                isInk = true, fillColor = color, thumbColor = color, TrackThickness = 2, ThumbSize = 12, ThumbBorderColor = Colors.Transparent, ThumbOutlineColor = Colors.Transparent,
                ShadowColor = Colors.Transparent, HaloColor = Colors.Transparent, HoverGrowth = 3,
            };
        }

        /// <summary>A thick rounded track and a bar thumb.</summary>
        public static SliderStyle Bar(Color? color = null)
        {
            Color c = color ?? new Color(234, 88, 12);
            return new SliderStyle
            {
                TrackThickness = 8, FillColor = c, ThumbShape = ThumbShape.Bar, ThumbSize = 24, ThumbColor = new Color(255, 255, 255),
                ThumbBorderColor = new Color(209, 209, 209), ThumbBorderWidth = 1, ThumbOutlineColor = Colors.Transparent, HaloColor = Colors.Transparent, HoverGrowth = 0,
            };
        }

        /// <summary>For dark backgrounds.</summary>
        public static SliderStyle Dark(Color? color = null)
        {
            Color c = color ?? new Color(71, 158, 245);
            return new SliderStyle
            {
                TrackColor = new Color(61, 61, 61), FillColor = c, ThumbColor = c, ThumbBorderColor = new Color(41, 41, 41),
                ThumbOutlineColor = new Color(102, 102, 102), LabelColor = new Color(245, 245, 245), ValueColor = new Color(173, 173, 173),
                TickColor = new Color(117, 117, 117),
            };
        }
    }

    /// <summary>
    /// A slider drawn in the figure: drag the thumb or click on the track to set <see cref="Value"/> between
    /// <see cref="Minimum"/> and <see cref="Maximum"/> (in steps of <see cref="TickFrequency"/>); the wheel and the arrow keys
    /// move it too while the mouse is over it. <see cref="ValueChanged"/> tells when it changes. Horizontal, the label
    /// is at the left and the value at the right; vertical, above and below. Its look is a <see cref="SliderStyle"/>.
    /// </summary>
    public class Slider : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                if (IsVertical) return new ScottPlot.PixelSize(Math.Max(40, Style.ThumbSize + 16), 160);
                float w = 160 + Style.ThumbSize;
                using (SKPaint p = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.LabelColor))
                {
                    if (!string.IsNullOrEmpty(Label)) w += p.MeasureText(Label) + 12;
                    if (ShowValue) w += Math.Max(p.MeasureText(Minimum.ToString(ValueFormat)), p.MeasureText(Maximum.ToString(ValueFormat))) + 12;
                }
                return new ScottPlot.PixelSize((float)Math.Ceiling(w), Math.Max(Style.ThumbSize + 10, 30));
            }
        }

        private double value;
        private bool dragging;
        private SKRect track;   // where the thumb's center runs, from the last drawing

        /// <summary>A slider labeled <paramref name="label"/> from <paramref name="minimum"/> to <paramref name="maximum"/>.</summary>
        public Slider(string label = null, double minimum = 0, double maximum = 100, double value = 0)
        {
            Label = label;
            Minimum = minimum;
            Maximum = maximum;
            this.value = Clamp(value);
        }

        /// <summary>The text before the slider (null: none).</summary>
        public string Label { get { return labelValue; } set { SetProperty(ref labelValue, value); } }
        private string labelValue;

        /// <summary>The smallest value.</summary>
        public double Minimum { get { return minimumValue; } set { SetProperty(ref minimumValue, value); } }
        private double minimumValue;

        /// <summary>The largest value.</summary>
        public double Maximum { get { return maximumValue; } set { SetProperty(ref maximumValue, value); } }
        private double maximumValue;

        /// <summary>The distance between two ticks (0: none): marks along the track (<see cref="TickPlacement"/>), and the values it keeps with <see cref="IsSnapToTickEnabled"/>.</summary>
        public double TickFrequency { get { return stepValue; } set { SetProperty(ref stepValue, value); } }
        private double stepValue;

        /// <summary>True: the value is always on a tick, <see cref="TickFrequency"/> apart from <see cref="Minimum"/>.</summary>
        public bool IsSnapToTickEnabled { get { return snaps; } set { if (SetProperty(ref snaps, value)) Value = this.value; } }
        private bool snaps;

        /// <summary>Where the marks of the ticks are drawn (none by default).</summary>
        public TickPlacement TickPlacement { get { return tickPlacement; } set { SetProperty(ref tickPlacement, value); } }
        private TickPlacement tickPlacement;

        /// <summary>What an arrow key or a turn of the wheel moves (0, the default: a tick when it snaps, else a hundredth of the range).</summary>
        public double SmallChange { get { return smallChange; } set { SetProperty(ref smallChange, value); } }
        private double smallChange;

        /// <summary>Shows the value after the slider.</summary>
        public bool ShowValue { get { return showValue; } set { SetProperty(ref showValue, value); } }
        private bool showValue = true;

        /// <summary>How the value is shown (a .NET format, "0.##" by default; "0%" shows 0.5 as 50%).</summary>
        public string ValueFormat { get { return valueFormat; } set { SetProperty(ref valueFormat, value); } }
        private string valueFormat = "0.##";

        /// <summary>Horizontal (the default) or vertical (the minimum at the bottom).</summary>
        public Orientation Orientation { get { return orientation; } set { SetProperty(ref orientation, value); } }
        private Orientation orientation;

        private bool IsVertical { get { return Orientation == Orientation.Vertical; } }

        /// <summary>The look.</summary>
        public SliderStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private SliderStyle style = SliderStyle.Light();


        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>True while the thumb is dragged.</summary>
        public bool IsDragging { get { return dragging; } }

        /// <summary>Raised when <see cref="Value"/> changes (from the mouse or from code).</summary>
        public event EventHandler ValueChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>The value, kept between <see cref="Minimum"/> and <see cref="Maximum"/> and on a tick with <see cref="IsSnapToTickEnabled"/>.</summary>
        public double Value
        {
            get { return value; }
            set
            {
                double v = Clamp(value);
                if (v == this.value) return;
                this.value = v;
                RaiseChanged(ValueChanged);
            }
        }

        private double Clamp(double v)
        {
            double lo = Math.Min(Minimum, Maximum), hi = Math.Max(Minimum, Maximum);
            if (double.IsNaN(v)) v = lo;
            if (IsSnapToTickEnabled && TickFrequency > 0) v = Minimum + Math.Round((v - Minimum) / TickFrequency) * TickFrequency;
            return Math.Max(lo, Math.Min(hi, v));
        }

        private double Fraction
        {
            get { return Maximum == Minimum ? 0 : (value - Minimum) / (Maximum - Minimum); }
        }

        private double ValueAt(Pixel pixel)
        {
            double f = IsVertical
                ? (track.Bottom - pixel.Y) / Math.Max(1, track.Height)
                : (pixel.X - track.Left) / Math.Max(1, track.Width);
            f = Math.Max(0, Math.Min(1, f));
            return Minimum + f * (Maximum - Minimum);
        }

        private double Nudge { get { return SmallChange > 0 ? SmallChange : IsSnapToTickEnabled && TickFrequency > 0 ? TickFrequency : (Maximum - Minimum) / 100; } }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            Layout(LastRect);
            var mouse = action as IMouseAction;
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    // the track and the thumb take the press; the label does not
                    SKRect hit = track;
                    hit.Inflate(Style.ThumbSize, Style.ThumbSize);
                    if (!hit.Contains(button.Pixel.X, button.Pixel.Y)) return InputResult.None;
                    dragging = true;
                    Value = ValueAt(button.Pixel);
                    return InputResult.Primary;
                }
                if (!dragging) return InputResult.None;
                dragging = false;
                return InputResult.Done;
            }
            if (dragging)
            {
                if (mouse is MouseMove) Value = ValueAt(mouse.Pixel);
                return InputResult.Primary;
            }
            if (action is MouseWheelUp) { Value += Nudge; return InputResult.Done; }
            if (action is MouseWheelDown) { Value -= Nudge; return InputResult.Done; }
            var key = action as KeyDown;
            if (key != null)
            {
                if (key.Key.Equals(Key.Right) || key.Key.Equals(Key.Up)) { Value += Nudge; return InputResult.Done; }
                if (key.Key.Equals(Key.Left) || key.Key.Equals(Key.Down)) { Value -= Nudge; return InputResult.Done; }
                if (key.Key.Equals(Key.Home)) { Value = Minimum; return InputResult.Done; }
                if (key.Key.Equals(Key.End)) { Value = Maximum; return InputResult.Done; }
            }
            return InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        private string ValueText { get { return value.ToString(ValueFormat, System.Globalization.CultureInfo.CurrentCulture); } }

        internal override float ErrorLabelRoom { get { return IsVertical ? 0 : LabelRoom(Label, Style.FontName, Style.FontSize); } }

        /// <summary>Places the track in <paramref name="rect"/>, after the label and before the value.</summary>
        private void Layout(PixelRect rect)
        {
            SliderStyle s = Style;
            float pad = s.ThumbSize / 2 + 2;
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.LabelColor))
            {
                if (IsVertical)
                {
                    float line = s.FontSize * 1.6f;
                    float top = rect.Top + (string.IsNullOrEmpty(Label) ? 0 : line) + pad;
                    float bottom = rect.Bottom - (ShowValue ? line : 0) - pad;
                    float x = (rect.Left + rect.Right) / 2;
                    track = new SKRect(x, top, x, Math.Max(top, bottom));
                }
                else
                {
                    float left = rect.Left + (string.IsNullOrEmpty(Label) ? 0 : text.MeasureText(Label) + 12) + pad;
                    // room for the widest value, so the track does not move as the value changes
                    float valueWidth = ShowValue
                        ? Math.Max(text.MeasureText(Minimum.ToString(ValueFormat)), text.MeasureText(Maximum.ToString(ValueFormat))) + 12
                        : 0;
                    float right = rect.Right - valueWidth - pad;
                    float y = (float)Math.Round((rect.Top + rect.Bottom) / 2);
                    track = new SKRect(left, y, Math.Max(left, right), y);
                }
            }
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            SliderStyle s = Style.In(AppliedTheme);
            Layout(rect);
            if (!IsEnabled) canvas.SaveLayer(new SKPaint { Color = new SKColor(255, 255, 255, (byte)(255 * s.DisabledOpacity)) });
            float f = (float)Fraction;
            float t = s.TrackThickness;
            SKPoint at = IsVertical ? new SKPoint(track.MidX, track.Bottom - f * track.Height) : new SKPoint(track.Left + f * track.Width, track.MidY);
            float half = s.ThumbSize / 2;

            // the track, rounded at its ends, filled up to the value
            SKRect whole = IsVertical
                ? new SKRect(track.MidX - t / 2, track.Top - t / 2, track.MidX + t / 2, track.Bottom + t / 2)
                : new SKRect(track.Left - t / 2, track.MidY - t / 2, track.Right + t / 2, track.MidY + t / 2);
            using (SKPaint paint = ControlPainter.Fill(s.TrackColor))
                canvas.DrawRoundRect(whole, t / 2, t / 2, paint);
            SKRect filled = IsVertical ? new SKRect(whole.Left, at.Y, whole.Right, whole.Bottom) : new SKRect(whole.Left, whole.Top, at.X, whole.Bottom);
            using (SKPaint paint = ControlPainter.Fill(s.FillColor))
                canvas.DrawRoundRect(filled, t / 2, t / 2, paint);

            double range = Math.Abs(Maximum - Minimum);
            if (TickPlacement != TickPlacement.None && TickFrequency > 0 && range / TickFrequency <= 1000)
                using (SKPaint tick = ControlPainter.Stroke(s.TickColor, 1))
                    for (int i = 0; i * TickFrequency <= range * (1 + 1e-9); i++)
                    {
                        float k = range > 0 ? (float)(i * TickFrequency / range) : 0;
                        bool before = TickPlacement != TickPlacement.BottomRight, after = TickPlacement != TickPlacement.TopLeft;
                        if (IsVertical)
                        {
                            float y = (float)Math.Round(track.Bottom - k * track.Height) + 0.5f;
                            if (after) canvas.DrawLine(track.MidX + half + 3, y, track.MidX + half + 7, y, tick);
                            if (before) canvas.DrawLine(track.MidX - half - 3, y, track.MidX - half - 7, y, tick);
                        }
                        else
                        {
                            float x = (float)Math.Round(track.Left + k * track.Width) + 0.5f;
                            if (after) canvas.DrawLine(x, track.MidY + half + 3, x, track.MidY + half + 7, tick);
                            if (before) canvas.DrawLine(x, track.MidY - half - 3, x, track.MidY - half - 7, tick);
                        }
                    }

            // the thumb
            bool active = (IsPointerOver || dragging) && IsEnabled && !options.Vector;
            float size = s.ThumbSize + (active ? s.HoverGrowth : 0);
            if (active && s.HaloColor.A > 0)
                using (SKPaint halo = ControlPainter.Fill(s.HaloColor))
                    canvas.DrawCircle(at.X, at.Y, s.ThumbSize * (dragging ? 1.05f : 0.95f), halo);
            SKRect thumb;
            float radius;
            if (s.ThumbShape == ThumbShape.Bar)
            {
                float thin = Math.Max(6, size / 3);
                thumb = IsVertical ? new SKRect(at.X - size / 2, at.Y - thin / 2, at.X + size / 2, at.Y + thin / 2)
                                   : new SKRect(at.X - thin / 2, at.Y - size / 2, at.X + thin / 2, at.Y + size / 2);
                radius = thin / 2;
            }
            else
            {
                thumb = new SKRect(at.X - size / 2, at.Y - size / 2, at.X + size / 2, at.Y + size / 2);
                radius = s.ThumbShape == ThumbShape.Circle ? size / 2 : size / 4;
            }
            using (SKPaint paint = ControlPainter.Fill(s.ThumbColor, s.ShadowColor, s.ShadowBlur, s.ShadowBlur / 3))
                canvas.DrawRoundRect(thumb, radius, radius, paint);
            if (s.ThumbBorderColor.A > 0 && s.ThumbBorderWidth > 0)
            {
                float i = s.ThumbBorderWidth / 2;
                using (SKPaint ring = ControlPainter.Stroke(s.ThumbBorderColor, s.ThumbBorderWidth))
                    canvas.DrawRoundRect(new SKRect(thumb.Left + i, thumb.Top + i, thumb.Right - i, thumb.Bottom - i), radius - i, radius - i, ring);
            }

            if (s.ThumbOutlineColor.A > 0)
                using (SKPaint line = ControlPainter.Stroke(s.ThumbOutlineColor, 1))
                    canvas.DrawRoundRect(new SKRect(thumb.Left + 0.5f, thumb.Top + 0.5f, thumb.Right - 0.5f, thumb.Bottom - 0.5f), radius - 0.5f, radius - 0.5f, line);

            // the label and the value
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.LabelColor))
            {
                if (IsVertical)
                {
                    text.TextAlign = SKTextAlign.Center;
                    float line = s.FontSize * 1.6f;
                    if (!string.IsNullOrEmpty(Label)) ControlPainter.DrawTextMiddle(canvas, Label, track.MidX, rect.Top + line / 2, text);
                    text.Color = ControlPainter.Sk(s.ValueColor);
                    if (ShowValue) ControlPainter.DrawTextMiddle(canvas, ValueText, track.MidX, rect.Bottom - line / 2, text);
                }
                else
                {
                    if (!string.IsNullOrEmpty(Label)) ControlPainter.DrawTextMiddle(canvas, Label, rect.Left, track.MidY, text);
                    text.Color = ControlPainter.Sk(s.ValueColor);
                    text.TextAlign = SKTextAlign.Right;
                    if (ShowValue) ControlPainter.DrawTextMiddle(canvas, ValueText, rect.Right, track.MidY, text);
                }
            }
            if (!IsEnabled) canvas.Restore();
        }
    }
}
