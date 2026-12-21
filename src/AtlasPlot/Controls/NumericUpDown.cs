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
    /// A number with − and + buttons, drawn in the figure. The buttons step it by <see cref="Increment"/>; the wheel and
    /// the Up and Down keys too, while the mouse is over it; dragging the number sideways changes it continuously.
    /// <see cref="ValueChanged"/> tells when it changes. Its look is a <see cref="ControlStyle"/>.
    /// </summary>
    public class NumericUpDown : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                float w = 120;
                if (!string.IsNullOrEmpty(Label))
                    using (SKPaint p = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor)) w += p.MeasureText(Label) + 12;
                return new ScottPlot.PixelSize((float)Math.Ceiling(w), (float)Math.Ceiling(Style.FontSize + 2 * Style.PaddingY + 6));
            }
        }

        private double value;
        private int pressed = -2;    // -1 minus, 1 plus, 0 the number, -2 nothing
        private int hover = -2;
        private Pixel pressPixel;
        private double pressValue;
        private bool dragged;

        /// <summary>A box labeled <paramref name="label"/> holding <paramref name="value"/>.</summary>
        public NumericUpDown(string label = null, double value = 0, double minimum = double.NegativeInfinity, double maximum = double.PositiveInfinity, double step = 1)
        {
            Label = label;
            Minimum = minimum;
            Maximum = maximum;
            Increment = step;
            this.value = Clamp(value);
        }

        /// <summary>The text before the box (null: none).</summary>
        public string Label { get { return labelValue; } set { SetProperty(ref labelValue, value); } }
        private string labelValue;
        /// <summary>The smallest value.</summary>
        public double Minimum { get { return minimumValue; } set { SetProperty(ref minimumValue, value); } }
        private double minimumValue;
        /// <summary>The largest value.</summary>
        public double Maximum { get { return maximumValue; } set { SetProperty(ref maximumValue, value); } }
        private double maximumValue;
        /// <summary>How much a click on − or + changes it.</summary>
        public double Increment { get { return stepValue; } set { SetProperty(ref stepValue, value); } }
        private double stepValue;
        /// <summary>How the value is shown (a .NET format).</summary>
        public string FormatString { get { return valueFormat; } set { SetProperty(ref valueFormat, value); } }
        private string valueFormat = "0.##";
        /// <summary>A text after the number ("°", " px").</summary>
        public string Unit { get { return unit; } set { SetProperty(ref unit, value); } }
        private string unit;
        /// <summary>The look of the box.</summary>
        public ControlStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private ControlStyle style = ControlStyle.Light();
        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return ControlPainter.ShadowRoom(Style); } }
        /// <summary>Color of the label.</summary>
        public Color LabelColor { get { return labelColor; } set { SetProperty(ref labelColor, value); SetByHand("LabelColor"); } }
        private Color labelColor = new Color(17, 24, 39);
        /// <summary>Raised when the value changes (from the mouse or from code).</summary>
        public event EventHandler ValueChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>The value, kept between <see cref="Minimum"/> and <see cref="Maximum"/>.</summary>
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
            if (double.IsNaN(v)) v = 0;
            // a value that is a whole number of steps stays so (0.1 + 0.2 shows 0.3)
            if (Increment > 0) v = Math.Round(v / Increment * 1e6) / 1e6 * Increment;
            return Math.Max(Minimum, Math.Min(Maximum, v));
        }

        private SKRect Box(PixelRect rect)
        {
            float left = rect.Left;
            if (!string.IsNullOrEmpty(Label))
                using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, false, LabelColor))
                    left += text.MeasureText(Label) + 12;
            return new SKRect(left, rect.Top, rect.Right, rect.Bottom);
        }

        private float ButtonWidth(SKRect box) { return Math.Min(box.Height, box.Width / 3); }

        private int PartAt(Pixel p)
        {
            SKRect box = Box(LastRect);
            if (!box.Contains(p.X, p.Y)) return -2;
            float b = ButtonWidth(box);
            return p.X < box.Left + b ? -1 : p.X > box.Right - b ? 1 : 0;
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
                    pressed = PartAt(button.Pixel);
                    if (pressed == -2) return InputResult.None;
                    pressPixel = button.Pixel;
                    pressValue = value;
                    dragged = false;
                    return InputResult.Primary;
                }
                if (pressed == -2) return InputResult.None;
                if (pressed != 0 && PartAt(button.Pixel) == pressed) Value += pressed * Increment;
                pressed = -2;
                return InputResult.Done;
            }
            if (pressed != -2)
            {
                // dragging the number sideways: a step every 6 pixels
                if (pressed == 0 && mouse is MouseMove)
                {
                    float dx = mouse.Pixel.X - pressPixel.X;
                    if (Math.Abs(dx) > 3) dragged = true;
                    if (dragged) Value = pressValue + Math.Round(dx / 6) * (Increment > 0 ? Increment : 1);
                }
                return InputResult.Primary;
            }
            if (action is MouseWheelUp) { Value += Increment; return InputResult.Done; }
            if (action is MouseWheelDown) { Value -= Increment; return InputResult.Done; }
            var key = action as KeyDown;
            if (key != null && (key.Key.Equals(Key.Up) || key.Key.Equals(Key.Right))) { Value += Increment; return InputResult.Done; }
            if (key != null && (key.Key.Equals(Key.Down) || key.Key.Equals(Key.Left))) { Value -= Increment; return InputResult.Done; }
            if (mouse is MouseMove)
            {
                int at = PartAt(mouse.Pixel);
                if (at == hover) return InputResult.Consumed;
                hover = at;
                Invalidate();   // only its own look changed
                return InputResult.Consumed;
            }
            return InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -2; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlStyle s = Style;
            SKRect box = Box(rect);
            if (!string.IsNullOrEmpty(Label))
                using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, IsEnabled ? LabelColor : s.DisabledTextColor))
                    ControlPainter.DrawTextMiddle(canvas, Label, rect.Left, box.MidY, text);
            ControlPainter.Draw(canvas, new PixelRect(box.Left, box.Right, box.Bottom, box.Top), s, IsEnabled ? ControlState.Normal : ControlState.Disabled, null);

            float b = ButtonWidth(box);
            Color ink = IsEnabled ? s.TextColor : s.DisabledTextColor;
            for (int side = -1; side <= 1; side += 2)
            {
                var part = side < 0 ? new SKRect(box.Left + 3, box.Top + 3, box.Left + b - 1, box.Bottom - 3) : new SKRect(box.Right - b + 1, box.Top + 3, box.Right - 3, box.Bottom - 3);
                bool down = pressed == side, over = hover == side && !options.Vector;
                if (IsEnabled && (down || over))
                    using (SKPaint fill = ControlPainter.Fill(down ? s.PressedFillColor : s.HoverFillColor))
                        canvas.DrawRoundRect(part, Math.Max(2, s.CornerRadius - 3), Math.Max(2, s.CornerRadius - 3), fill);
                bool limit = side < 0 ? value <= Minimum : value >= Maximum;
                using (SKPaint stroke = ControlPainter.Stroke(limit ? s.DisabledTextColor : ink, 1.6f))
                {
                    canvas.DrawLine(part.MidX - 4.5f, part.MidY, part.MidX + 4.5f, part.MidY, stroke);
                    if (side > 0) canvas.DrawLine(part.MidX, part.MidY - 4.5f, part.MidX, part.MidY + 4.5f, stroke);
                }
            }
            using (var line = new SKPaint { Color = ControlPainter.Sk(s.BorderColor), StrokeWidth = 1 })
            {
                canvas.DrawLine((float)Math.Round(box.Left + b) + 0.5f, box.Top + 6, (float)Math.Round(box.Left + b) + 0.5f, box.Bottom - 6, line);
                canvas.DrawLine((float)Math.Round(box.Right - b) - 0.5f, box.Top + 6, (float)Math.Round(box.Right - b) - 0.5f, box.Bottom - 6, line);
            }
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, true, ink, SKTextAlign.Center))
                ControlPainter.DrawTextMiddle(canvas, value.ToString(FormatString) + (Unit ?? ""), box.MidX, box.MidY, text);
        }
    }
}
