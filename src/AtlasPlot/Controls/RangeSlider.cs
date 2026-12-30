using System;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A slider with two thumbs that sets a range, <see cref="LowerValue"/> to <see cref="UpperValue"/>, between
    /// <see cref="Minimum"/> and <see cref="Maximum"/> (such as the limits of an axis or a time window). Drag a thumb,
    /// or drag the part between them to move the whole range; a click on the track moves the nearest thumb there.
    /// <see cref="RangeChanged"/> tells when it changes. Its look is a <see cref="SliderStyle"/>.
    /// </summary>
    public class RangeSlider : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                float w = 160 + Style.ThumbSize;
                using (SKPaint p = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.LabelColor))
                {
                    if (!string.IsNullOrEmpty(Label)) w += p.MeasureText(Label) + 12;
                    if (ShowValue) w += p.MeasureText(Maximum.ToString(ValueFormat) + " – " + Maximum.ToString(ValueFormat)) + 12;
                }
                return new ScottPlot.PixelSize((float)Math.Ceiling(w), Math.Max(Style.ThumbSize + 10, 30));
            }
        }

        private int focusPart;   // the thumb the keys move: 0 lower, 1 upper

        internal override int FocusParts { get { return 2; } }

        internal override int FocusPart { get { return focusPart; } set { focusPart = value; } }

        internal override PixelRect FocusRing(PixelRect rect)
        {
            Layout(rect);
            float x = X(focusPart == 0 ? lower : upper), r = Style.ThumbSize / 2 + 2;
            return new PixelRect(x - r, x + r, track.MidY + r, track.MidY - r);
        }

        private bool OnKey(Key key)
        {
            int sign = key.Equals(Key.Right) || key.Equals(Key.Up) ? 1 : key.Equals(Key.Left) || key.Equals(Key.Down) ? -1 : 0;
            if (sign == 0) return false;
            double by = sign * (Step > 0 ? Step : (Maximum - Minimum) / 100);
            if (focusPart == 0) SetRange(Math.Min(lower + by, upper), upper);
            else SetRange(lower, Math.Max(upper + by, lower));
            return true;
        }

        private double lower, upper;
        private int dragging = -1;   // 0 lower, 1 upper, 2 both
        private double grabLower, grabUpper, grabValue;
        private SKRect track;

        /// <summary>A range slider labeled <paramref name="label"/> from <paramref name="minimum"/> to <paramref name="maximum"/>, the whole range chosen.</summary>
        public RangeSlider(string label = null, double minimum = 0, double maximum = 1)
        {
            Label = label;
            Minimum = minimum;
            Maximum = maximum;
            lower = minimum;
            upper = maximum;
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
        /// <summary>Values go in steps of this size from <see cref="Minimum"/> (0: any value).</summary>
        public double Step { get { return stepValue; } set { SetProperty(ref stepValue, value); } }
        private double stepValue;
        /// <summary>The smallest range allowed.</summary>
        public double MinimumRange { get { return minimumRange; } set { SetProperty(ref minimumRange, value); } }
        private double minimumRange;
        /// <summary>Shows the range after the slider.</summary>
        public bool ShowValue { get { return showValue; } set { SetProperty(ref showValue, value); } }
        private bool showValue = true;
        /// <summary>How the values are shown (a .NET format).</summary>
        public string ValueFormat { get { return valueFormat; } set { SetProperty(ref valueFormat, value); } }
        private string valueFormat = "0.##";
        /// <summary>The look.</summary>
        public SliderStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private SliderStyle style = SliderStyle.Light();
        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }
        /// <summary>Raised when the range changes (from the mouse or from code).</summary>
        public event EventHandler RangeChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>The start of the range.</summary>
        public double LowerValue { get { return lower; } set { SetRange(value, upper); } }

        /// <summary>The end of the range.</summary>
        public double UpperValue { get { return upper; } set { SetRange(lower, value); } }

        /// <summary>Sets both ends at once (kept in order, inside the limits, on a step).</summary>
        public void SetRange(double from, double to)
        {
            double lo = Snap(Math.Min(from, to)), hi = Snap(Math.Max(from, to));
            if (hi - lo < MinimumRange)
            {
                if (from != lower) lo = Math.Max(Minimum, hi - MinimumRange);
                else hi = Math.Min(Maximum, lo + MinimumRange);
            }
            if (lo == lower && hi == upper) return;
            lower = lo;
            upper = hi;
            RaiseChanged(RangeChanged);
        }

        private double Snap(double v)
        {
            if (double.IsNaN(v)) v = Minimum;
            if (Step > 0) v = Minimum + Math.Round((v - Minimum) / Step) * Step;
            return Math.Max(Math.Min(Minimum, Maximum), Math.Min(Math.Max(Minimum, Maximum), v));
        }

        private float X(double v) { return Maximum == Minimum ? track.Left : track.Left + (float)((v - Minimum) / (Maximum - Minimum)) * track.Width; }

        private double ValueAt(Pixel p)
        {
            double f = Math.Max(0, Math.Min(1, (p.X - track.Left) / Math.Max(1, track.Width)));
            return Minimum + f * (Maximum - Minimum);
        }

        private string RangeText { get { return lower.ToString(ValueFormat) + " – " + upper.ToString(ValueFormat); } }

        internal override float ErrorLabelRoom { get { return LabelRoom(Label, Style.FontName, Style.FontSize); } }

        private void Layout(PixelRect rect)
        {
            SliderStyle s = Style;
            float pad = s.ThumbSize / 2 + 2;
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.LabelColor))
            {
                float left = rect.Left + (string.IsNullOrEmpty(Label) ? 0 : text.MeasureText(Label) + 12) + pad;
                float valueWidth = ShowValue ? text.MeasureText(Maximum.ToString(ValueFormat) + " – " + Maximum.ToString(ValueFormat)) + 12 : 0;
                float right = rect.Right - valueWidth - pad;
                float y = (float)Math.Round((rect.Top + rect.Bottom) / 2);
                track = new SKRect(left, y, Math.Max(left, right), y);
            }
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var key = action as KeyDown;
            if (key != null) return IsFocused && OnKey(key.Key) ? InputResult.Done : InputResult.None;
            Layout(LastRect);
            var mouse = action as IMouseAction;
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    float x = button.Pixel.X, lx = X(lower), ux = X(upper), r = Style.ThumbSize / 2 + 3;
                    if (Math.Abs(button.Pixel.Y - track.MidY) > Style.ThumbSize) return InputResult.None;
                    if (x < track.Left - r || x > track.Right + r) return InputResult.None;
                    if (Math.Abs(x - lx) <= r && Math.Abs(x - lx) <= Math.Abs(x - ux)) dragging = 0;
                    else if (Math.Abs(x - ux) <= r) dragging = 1;
                    else if (x > lx && x < ux) dragging = 2;   // between the thumbs: the whole range moves
                    else
                    {
                        // on the track outside: the nearest thumb jumps there
                        dragging = Math.Abs(x - lx) < Math.Abs(x - ux) ? 0 : 1;
                        if (dragging == 0) SetRange(ValueAt(button.Pixel), upper); else SetRange(lower, ValueAt(button.Pixel));
                    }
                    if (dragging < 2) focusPart = dragging;
                    grabLower = lower;
                    grabUpper = upper;
                    grabValue = ValueAt(button.Pixel);
                    return InputResult.Primary;
                }
                if (dragging < 0) return InputResult.None;
                dragging = -1;
                return InputResult.Done;
            }
            if (dragging >= 0)
            {
                if (mouse is MouseMove)
                {
                    double v = ValueAt(mouse.Pixel);
                    if (dragging == 0) SetRange(Math.Min(v, upper), upper);
                    else if (dragging == 1) SetRange(lower, Math.Max(v, lower));
                    else
                    {
                        double width = grabUpper - grabLower;
                        double lo = Math.Max(Minimum, Math.Min(Maximum - width, grabLower + v - grabValue));
                        SetRange(lo, lo + width);
                    }
                }
                return InputResult.Primary;
            }
            if (mouse is MouseMove) return InputResult.Consumed;
            return InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            SliderStyle s = Style.In(AppliedTheme);
            Layout(rect);
            if (!IsEnabled) canvas.SaveLayer(new SKPaint { Color = new SKColor(255, 255, 255, (byte)(255 * s.DisabledOpacity)) });
            float t = s.TrackThickness;
            var whole = new SKRect(track.Left - t / 2, track.MidY - t / 2, track.Right + t / 2, track.MidY + t / 2);
            using (SKPaint paint = ControlPainter.Fill(s.TrackColor)) canvas.DrawRoundRect(whole, t / 2, t / 2, paint);
            float lx = X(lower), ux = X(upper);
            using (SKPaint paint = ControlPainter.Fill(s.FillColor))
                canvas.DrawRoundRect(new SKRect(lx, whole.Top, ux, whole.Bottom), t / 2, t / 2, paint);
            bool active = (IsPointerOver || dragging >= 0) && IsEnabled && !options.Vector;
            DrawThumb(canvas, s, lx, track.MidY, active && dragging != 1);
            DrawThumb(canvas, s, ux, track.MidY, active && dragging != 0);
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.LabelColor))
            {
                if (!string.IsNullOrEmpty(Label)) ControlPainter.DrawTextMiddle(canvas, Label, rect.Left, track.MidY, text);
                text.Color = ControlPainter.Sk(s.ValueColor);
                text.TextAlign = SKTextAlign.Right;
                if (ShowValue) ControlPainter.DrawTextMiddle(canvas, RangeText, rect.Right, track.MidY, text);
            }
            if (!IsEnabled) canvas.Restore();
        }

        private static void DrawThumb(SKCanvas canvas, SliderStyle s, float x, float y, bool active)
        {
            float size = s.ThumbSize + (active ? s.HoverGrowth : 0);
            if (active && s.HaloColor.A > 0)
                using (SKPaint halo = ControlPainter.Fill(s.HaloColor)) canvas.DrawCircle(x, y, s.ThumbSize * 0.95f, halo);
            SKRect thumb;
            float radius;
            if (s.ThumbShape == ThumbShape.Bar)
            {
                float thin = Math.Max(6, size / 3);
                thumb = new SKRect(x - thin / 2, y - size / 2, x + thin / 2, y + size / 2);
                radius = thin / 2;
            }
            else
            {
                thumb = new SKRect(x - size / 2, y - size / 2, x + size / 2, y + size / 2);
                radius = s.ThumbShape == ThumbShape.Circle ? size / 2 : size / 4;
            }
            using (SKPaint paint = ControlPainter.Fill(s.ThumbColor, s.ShadowColor, s.ShadowBlur, s.ShadowBlur / 3))
                canvas.DrawRoundRect(thumb, radius, radius, paint);
            if (s.ThumbOutlineColor.A > 0)
                using (SKPaint line = ControlPainter.Stroke(s.ThumbOutlineColor, 1)) canvas.DrawRoundRect(thumb, radius, radius, line);
            if (s.ThumbBorderColor.A > 0 && s.ThumbBorderWidth > 0)
            {
                float i = s.ThumbBorderWidth / 2;
                using (SKPaint ring = ControlPainter.Stroke(s.ThumbBorderColor, s.ThumbBorderWidth))
                    canvas.DrawRoundRect(new SKRect(thumb.Left + i, thumb.Top + i, thumb.Right - i, thumb.Bottom - i), radius - i, radius - i, ring);
            }
        }
    }
}
