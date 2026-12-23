using System;
using System.Collections.Generic;
using System.Globalization;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using AtlasPlot.Xml;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A rotary knob, as on audio and lab equipment: an arc of 270° filled up to <see cref="Value"/>, between
    /// <see cref="Minimum"/> and <see cref="Maximum"/> in steps of <see cref="Step"/>. Drag it up or down (or around),
    /// or use the wheel and the arrow keys over it; a double click goes back to <see cref="DefaultValue"/>.
    /// <see cref="ValueChanged"/> tells when it changes.
    /// </summary>
    public class Knob : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        private double value;
        private bool dragging, hover;
        private float pressY;
        private double pressValue;
        private DateTime lastClick;

        /// <summary>A knob labeled <paramref name="label"/> from <paramref name="minimum"/> to <paramref name="maximum"/>.</summary>
        public Knob(string label = null, double minimum = 0, double maximum = 1, double value = 0)
        {
            Label = label;
            Minimum = minimum;
            Maximum = maximum;
            DefaultValue = value;
            this.value = Clamp(value);
        }

        /// <summary>The text under the knob (null: none).</summary>
        public string Label { get { return labelValue; } set { SetProperty(ref labelValue, value); } }
        private string labelValue;
        /// <summary>The smallest value.</summary>
        public double Minimum { get { return minimumValue; } set { SetProperty(ref minimumValue, value); } }
        private double minimumValue;
        /// <summary>The largest value.</summary>
        public double Maximum { get { return maximumValue; } set { SetProperty(ref maximumValue, value); } }
        private double maximumValue;
        /// <summary>Values go in steps of this size (0: any value).</summary>
        public double Step { get { return stepValue; } set { SetProperty(ref stepValue, value); } }
        private double stepValue;
        /// <summary>The value a double click sets.</summary>
        public double DefaultValue { get { return defaultValue; } set { SetProperty(ref defaultValue, value); } }
        private double defaultValue;
        /// <summary>How the value is shown in the knob (a .NET format).</summary>
        public string ValueFormat { get { return valueFormat; } set { SetProperty(ref valueFormat, value); } }
        private string valueFormat = "0.##";
        /// <summary>A text after the value ("%", " dB").</summary>
        public string Unit { get { return unit; } set { SetProperty(ref unit, value); } }
        private string unit;
        /// <summary>Pixels of drag for the whole range.</summary>
        public float DragDistance { get { return dragDistance; } set { SetProperty(ref dragDistance, value); } }
        private float dragDistance = 200;
        /// <summary>The arc's track.</summary>
        public Color TrackColor { get { return trackColor; } set { SetProperty(ref trackColor, value); SetByHand("TrackColor"); } }
        private Color trackColor = new Color(229, 231, 235);
        /// <summary>The arc up to the value.</summary>
        public Color FillColor { get { return fillColor; } set { SetProperty(ref fillColor, value); SetByHand("FillColor"); } }
        private Color fillColor = new Color(37, 99, 235);
        /// <summary>The knob's face.</summary>
        public Color KnobColor { get { return knobColor; } set { SetProperty(ref knobColor, value); SetByHand("KnobColor"); } }
        private Color knobColor = new Color(255, 255, 255);
        /// <summary>Text and the knob's mark.</summary>
        public Color TextColor { get { return textColor; } set { SetProperty(ref textColor, value); SetByHand("TextColor"); } }
        private Color textColor = new Color(31, 41, 55);
        /// <summary>Thickness of the arc.</summary>
        public float Thickness { get { return thickness; } set { SetProperty(ref thickness, value); } }
        private float thickness = 6;
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get { return fontSize; } set { SetProperty(ref fontSize, value); } }
        private float fontSize = 12;

        /// <summary>Raised when the value changes.</summary>
        public event EventHandler ValueChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(84, 84 + (string.IsNullOrEmpty(Label) ? 0 : FontSize + 8)); } }

        /// <summary>The value, kept between the limits and on a step.</summary>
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
            if (double.IsNaN(v)) v = Minimum;
            if (Step > 0) v = Minimum + Math.Round((v - Minimum) / Step) * Step;
            return Math.Max(Math.Min(Minimum, Maximum), Math.Min(Math.Max(Minimum, Maximum), v));
        }

        private double Nudge { get { return Step > 0 ? Step : (Maximum - Minimum) / 100; } }

        private void Dial(PixelRect r, out SKPoint c, out float radius)
        {
            float labelH = string.IsNullOrEmpty(Label) ? 0 : FontSize + 8;
            float size = Math.Min(r.Width, r.Height - labelH);
            radius = size / 2 - Thickness / 2 - 2;
            c = new SKPoint((r.Left + r.Right) / 2, r.Top + (r.Height - labelH) / 2);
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
                    if ((action.DateTime - lastClick).TotalMilliseconds < 400) { Value = DefaultValue; lastClick = default(DateTime); return InputResult.Done; }
                    lastClick = action.DateTime;
                    dragging = true;
                    pressY = button.Pixel.Y;
                    pressValue = value;
                    return InputResult.Primary;
                }
                if (!dragging) return InputResult.None;
                dragging = false;
                return InputResult.Done;
            }
            if (dragging)
            {
                if (mouse is MouseMove) Value = pressValue + (pressY - mouse.Pixel.Y) / DragDistance * (Maximum - Minimum);   // up: more
                return InputResult.Primary;
            }
            if (action is MouseWheelUp) { Value += Nudge; return InputResult.Done; }
            if (action is MouseWheelDown) { Value -= Nudge; return InputResult.Done; }
            var key = action as KeyDown;
            if (key != null && (key.Key.Equals(Key.Up) || key.Key.Equals(Key.Right))) { Value += Nudge; return InputResult.Done; }
            if (key != null && (key.Key.Equals(Key.Down) || key.Key.Equals(Key.Left))) { Value -= Nudge; return InputResult.Done; }
            return mouse is MouseMove ? InputResult.Consumed : InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { hover = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = false; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            SKPoint c;
            float radius;
            Dial(rect, out c, out radius);
            if (radius < 4) return;
            if (!IsEnabled) canvas.SaveLayer(new SKPaint { Color = new SKColor(255, 255, 255, 115) });
            var oval = new SKRect(c.X - radius, c.Y - radius, c.X + radius, c.Y + radius);
            double f = Maximum == Minimum ? 0 : (value - Minimum) / (Maximum - Minimum);
            using (SKPaint track = ControlPainter.Stroke(TrackColor, Thickness)) canvas.DrawArc(oval, 135, 270, false, track);
            using (SKPaint fill = ControlPainter.Stroke(FillColor, Thickness)) if (f > 0) canvas.DrawArc(oval, 135, (float)(270 * f), false, fill);
            // the knob, with a mark pointing at the value
            float face = radius - Thickness - 4;
            bool lit = (hover || dragging) && !options.Vector;
            using (SKPaint knob = ControlPainter.Fill(KnobColor, new Color(0, 0, 0, (byte)(lit ? 70 : 45)), lit ? 8 : 6, 2)) canvas.DrawCircle(c, face, knob);
            double a = (135 + 270 * f) * Math.PI / 180;
            using (SKPaint mark = ControlPainter.Stroke(FillColor, 3))
                canvas.DrawLine(c.X + (float)Math.Cos(a) * face * 0.45f, c.Y + (float)Math.Sin(a) * face * 0.45f,
                                c.X + (float)Math.Cos(a) * face * 0.85f, c.Y + (float)Math.Sin(a) * face * 0.85f, mark);
            using (SKPaint text = ControlPainter.Text(null, FontSize, true, TextColor, SKTextAlign.Center))
            {
                ControlPainter.DrawTextMiddle(canvas, value.ToString(ValueFormat, CultureInfo.CurrentCulture) + (Unit ?? ""), c.X, c.Y + face * 0.05f, text);
                if (!string.IsNullOrEmpty(Label))
                {
                    text.FakeBoldText = false;
                    text.Typeface = ScottPlot.Fonts.GetTypeface(ScottPlot.Fonts.Default, false, false);
                    ControlPainter.DrawTextMiddle(canvas, Label, c.X, rect.Bottom - (FontSize + 8) / 2, text);
                }
            }
            if (!IsEnabled) canvas.Restore();
        }
    }

    /// <summary>A colored band of a <see cref="Gauge"/>, from one value to another.</summary>
    public class GaugeZone
    {
        /// <summary>A band of <paramref name="color"/> from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public GaugeZone(double from, double to, Color color) { From = from; To = to; Color = color; }
        /// <summary>Where it starts.</summary>
        public double From { get; set; }
        /// <summary>Where it ends.</summary>
        public double To { get; set; }
        /// <summary>Its color.</summary>
        public Color Color { get; set; }
    }

    /// <summary>
    /// A dial that shows a value (it takes no input): an arc from <see cref="Minimum"/> to <see cref="Maximum"/> with
    /// colored <see cref="Zones"/> (green, amber, red), a needle at <see cref="Value"/>, the value in figures and ticks.
    /// <see cref="ShowNeedle"/> false fills the arc up to the value instead.
    /// </summary>
    public class Gauge : Control, ISkiaRenderable, IDesiredSize
    {
        /// <summary>A gauge labeled <paramref name="label"/> from <paramref name="minimum"/> to <paramref name="maximum"/>.</summary>
        public Gauge(string label = null, double minimum = 0, double maximum = 100, double value = 0)
        {
            Label = label; Minimum = minimum; Maximum = maximum; Value = value;
        }

        /// <summary>The text under the value (null: none).</summary>
        public string Label { get { return labelValue; } set { SetProperty(ref labelValue, value); } }
        private string labelValue;
        /// <summary>The start of the dial.</summary>
        public double Minimum { get { return minimumValue; } set { SetProperty(ref minimumValue, value); } }
        private double minimumValue;
        /// <summary>The end of the dial.</summary>
        public double Maximum { get { return maximumValue; } set { SetProperty(ref maximumValue, value); } }
        private double maximumValue;
        /// <summary>The value shown (kept on the dial when drawn).</summary>
        public double Value { get { return valueValue; } set { SetProperty(ref valueValue, value); } }
        private double valueValue;
        /// <summary>How the value is shown.</summary>
        public string ValueFormat { get { return valueFormat; } set { SetProperty(ref valueFormat, value); } }
        private string valueFormat = "0.#";
        /// <summary>A text after the value.</summary>
        public string Unit { get { return unit; } set { SetProperty(ref unit, value); } }
        private string unit;
        /// <summary>Colored bands of the dial.</summary>
        [Content]
        public List<GaugeZone> Zones { get; } = new List<GaugeZone>();
        /// <summary>Number of major ticks (0: none).</summary>
        public int TickCount { get { return tickCount; } set { SetProperty(ref tickCount, value); } }
        private int tickCount = 6;
        /// <summary>True: a needle. False: the arc filled up to the value.</summary>
        public bool ShowNeedle { get { return showNeedle; } set { SetProperty(ref showNeedle, value); } }
        private bool showNeedle = true;
        /// <summary>The dial's track.</summary>
        public Color TrackColor { get { return trackColor; } set { SetProperty(ref trackColor, value); SetByHand("TrackColor"); } }
        private Color trackColor = new Color(229, 231, 235);
        /// <summary>The needle, or the filled arc.</summary>
        public Color NeedleColor { get { return needleColor; } set { SetProperty(ref needleColor, value); SetByHand("NeedleColor"); } }
        private Color needleColor = new Color(31, 41, 55);
        /// <summary>Text and ticks.</summary>
        public Color TextColor { get { return textColor; } set { SetProperty(ref textColor, value); SetByHand("TextColor"); } }
        private Color textColor = new Color(55, 65, 81);
        /// <summary>Thickness of the arc.</summary>
        public float Thickness { get { return thickness; } set { SetProperty(ref thickness, value); } }
        private float thickness = 12;

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return false; } }
        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }
        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(180, 140); } }

        private float Angle(double v)
        {
            double f = Maximum == Minimum ? 0 : Math.Max(0, Math.Min(1, (v - Minimum) / (Maximum - Minimum)));
            return (float)(150 + 240 * f);
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            float radius = Math.Min(rect.Width / 2, rect.Height * 0.62f) - Thickness / 2 - 2;
            if (radius < 8) return;
            var c = new SKPoint((rect.Left + rect.Right) / 2, rect.Top + radius + Thickness / 2 + 4);
            var oval = new SKRect(c.X - radius, c.Y - radius, c.X + radius, c.Y + radius);
            using (SKPaint track = ControlPainter.Stroke(TrackColor, Thickness)) { track.StrokeCap = SKStrokeCap.Butt; canvas.DrawArc(oval, 150, 240, false, track); }
            foreach (GaugeZone z in Zones)
                using (SKPaint band = ControlPainter.Stroke(z.Color, Thickness))
                {
                    band.StrokeCap = SKStrokeCap.Butt;
                    float a = Angle(z.From), b = Angle(z.To);
                    canvas.DrawArc(oval, a, b - a, false, band);
                }
            if (!ShowNeedle)
                using (SKPaint fill = ControlPainter.Stroke(NeedleColor, Thickness * 0.6f)) canvas.DrawArc(oval, 150, Angle(Value) - 150, false, fill);
            using (SKPaint tick = ControlPainter.Stroke(TextColor, 1.2f))
            using (SKPaint label = ControlPainter.Text(null, Math.Max(8, radius * 0.16f), false, TextColor, SKTextAlign.Center))
                for (int i = 0; TickCount > 1 && i < TickCount; i++)
                {
                    double v = Minimum + (Maximum - Minimum) * i / (TickCount - 1);
                    double a = Angle(v) * Math.PI / 180;
                    float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                    float r0 = radius - Thickness / 2 - 2, r1 = r0 - 6, rl = r1 - label.TextSize * 0.9f;
                    canvas.DrawLine(c.X + cos * r0, c.Y + sin * r0, c.X + cos * r1, c.Y + sin * r1, tick);
                    ControlPainter.DrawTextMiddle(canvas, v.ToString("0.##", CultureInfo.CurrentCulture), c.X + cos * rl, c.Y + sin * rl, label);
                }
            if (ShowNeedle)
            {
                double a = Angle(Value) * Math.PI / 180;
                float len = radius - Thickness / 2 - 4;
                using (var needle = new SKPath())
                using (SKPaint fill = ControlPainter.Fill(NeedleColor, new Color(0, 0, 0, 50), 3, 1))
                {
                    float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                    needle.MoveTo(c.X + cos * len, c.Y + sin * len);
                    needle.LineTo(c.X - sin * 4, c.Y + cos * 4);
                    needle.LineTo(c.X - cos * 10, c.Y - sin * 10);
                    needle.LineTo(c.X + sin * 4, c.Y - cos * 4);
                    needle.Close();
                    canvas.DrawPath(needle, fill);
                    canvas.DrawCircle(c, 6, fill);
                }
            }
            using (SKPaint text = ControlPainter.Text(null, Math.Max(10, radius * 0.26f), true, TextColor, SKTextAlign.Center))
            {
                float y = c.Y + radius * 0.45f;
                ControlPainter.DrawTextMiddle(canvas, Value.ToString(ValueFormat, CultureInfo.CurrentCulture) + (Unit ?? ""), c.X, y, text);
                if (!string.IsNullOrEmpty(Label))
                    using (SKPaint small = ControlPainter.Text(null, Math.Max(9, radius * 0.15f), false, TextColor, SKTextAlign.Center))
                        ControlPainter.DrawTextMiddle(canvas, Label, c.X, y + text.TextSize * 0.95f, small);
            }
        }
    }
}
