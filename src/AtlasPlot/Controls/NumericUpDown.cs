using System;
using System.Globalization;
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
    /// A number with an arrow up and one down, drawn in the figure. The arrows step it by <see cref="Increment"/>; the wheel and
    /// the Up and Down keys too, while the mouse is over it; dragging the number sideways changes it continuously. A click on
    /// the number, or typing while it has the keyboard, edits it as a text: Enter or a click elsewhere keeps what was typed, if it is
    /// a number, and Escape does not. The decimal separator is the current culture's or a point.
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
        private InPlaceEditor editor;
        private string editedText;   // what the editor began with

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
        /// <summary>How much a click on an arrow changes it.</summary>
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
        private Color labelColor = new Color(36, 36, 36);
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

        /// <summary>True while the number is being typed.</summary>
        public bool IsEditing { get { return editor != null; } }

        /// <summary>Starts editing the number as a text, all of it selected.</summary>
        public void BeginEdit() { BeginEdit(null); }

        /// <summary>Ends the editing and takes the number typed; what is not a number leaves the value as it was.</summary>
        public void CommitEdit() { EndEdit(true); }

        /// <summary>Ends the editing and keeps the value.</summary>
        public void CancelEdit() { EndEdit(false); }

        private void BeginEdit(string typed)
        {
            if (Figure == null || !IsEnabled || editor != null) return;
            ControlStyle look = Style.Clone();
            look.CornerRadius = 0;
            editedText = EditText;
            var field = new InPlaceEditor(this, typed ?? editedText, false) { Style = look };
            field.Submitted += (s, e) => EndEdit(true);
            field.LostFocus += (s, e) => EndEdit(true);
            field.Cancelled += (s, e) => EndEdit(false);
            field.Step = StepTyped;
            editor = field;
            Figure.Add(field, new InPlaceEditor.PartPlacement(this, NumberRect));
            Figure.Layout(Figure.Input.Width, Figure.Input.Height);
            field.Focus();
            if (typed == null) field.SelectAll(); else field.CaretIndex = typed.Length;
            Invalidate();
        }

        private void EndEdit(bool keep)
        {
            InPlaceEditor field = editor;
            if (field == null) return;
            editor = null;
            if (field.IsFocused) { field.Unfocus(); Focus(); }   // Enter, Escape: the keyboard goes back to the control
            if (field.Figure != null) field.Figure.Remove(field);
            Invalidate();
            double typed;
            if (keep && field.Text != editedText && TryRead(field.Text, out typed)) Value = typed;
        }

        // ↑ and ↓ while the number is typed: a step from what is there
        private void StepTyped(int direction)
        {
            EndEdit(true);
            Value += direction * Increment;
            BeginEdit();   // a new field: a native box shows the text it began with
        }

        private bool ShowsPercent { get { return FormatString != null && (FormatString.IndexOf('%') >= 0 || FormatString.StartsWith("P", StringComparison.OrdinalIgnoreCase)); } }

        // the number to edit: all its digits, as the culture writes them, without the unit
        private string EditText { get { return (ShowsPercent ? value * 100 : value).ToString("G12", CultureInfo.CurrentCulture); } }

        private bool TryRead(string text, out double number)
        {
            text = text.Trim();
            string end = (Unit ?? "").Trim();
            if (end.Length > 0 && text.EndsWith(end, StringComparison.CurrentCultureIgnoreCase)) text = text.Substring(0, text.Length - end.Length).Trim();
            if (ShowsPercent) text = text.TrimEnd('%', ' ');
            // a point is a decimal point in every culture, before it is one that groups digits
            bool read = double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out number)
                || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                || double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out number);
            if (ShowsPercent) number /= 100;
            return read && !double.IsNaN(number) && !double.IsInfinity(number);
        }

        private float TextInset { get { return Math.Min(Style.PaddingX, 10); } }

        // where the number is edited: the box without its arrows, its text over the number drawn
        private PixelRect NumberRect(PixelRect rect)
        {
            SKRect box = Box(rect);
            float left = box.Left + TextInset - Style.PaddingX * 0.75f;
            return new PixelRect(left, Math.Max(left + 1, box.Right - ButtonWidth(box)), box.Bottom, box.Top);
        }

        /// <summary>Where a tap edits the number, in figure pixels.</summary>
        internal PixelRect EditRect { get { return NumberRect(LastRect); } }

        private double Clamp(double v)
        {
            if (double.IsNaN(v)) v = 0;
            // a value that is a whole number of steps stays so (0.1 + 0.2 shows 0.3)
            if (Increment > 0) v = Math.Round(v / Increment * 1e6) / 1e6 * Increment;
            return Math.Max(Minimum, Math.Min(Maximum, v));
        }

        internal override float ErrorLabelRoom { get { return LabelRoom(Label, Style.FontName, Style.FontSize); } }

        private SKRect Box(PixelRect rect)
        {
            float left = rect.Left;
            if (!string.IsNullOrEmpty(Label))
                using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, false, LabelColor))
                    left += text.MeasureText(Label) + 12;
            return new SKRect(left, rect.Top, rect.Right, rect.Bottom);
        }

        // the arrows, one over the other at the right end
        private static float ButtonWidth(SKRect box) { return Math.Min(24, box.Width / 3); }

        private int PartAt(Pixel p)
        {
            SKRect box = Box(LastRect);
            if (!box.Contains(p.X, p.Y)) return -2;
            if (p.X <= box.Right - ButtonWidth(box)) return 0;
            return p.Y < box.MidY ? 1 : -1;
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
                int part = pressed;
                pressed = -2;
                if (PartAt(button.Pixel) == part)
                {
                    if (part != 0) Value += part * Increment;
                    else if (!dragged) BeginEdit();
                }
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
            var typed = action as TextInput;
            if (typed != null && typed.Text.Length > 0 && StartsNumber(typed.Text[0])) { BeginEdit(typed.Text); return InputResult.Done; }
            var key = action as KeyDown;
            if (key != null && key.Key.Name.Length == 1 && StartsNumber(key.Key.Name[0])) return InputResult.Consumed;   // its text comes next: no shortcut of the figure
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

        private static bool StartsNumber(char c)
        {
            return char.IsDigit(c) || c == '-' || c == '.' || CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator.IndexOf(c) >= 0;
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
            ControlPainter.DrawField(canvas, new PixelRect(box.Left, box.Right, box.Bottom, box.Top), s, IsEnabled ? ControlState.Normal : ControlState.Disabled,
                editor != null && !options.Vector ? editor.FocusColor : (Color?)null);

            float b = ButtonWidth(box);
            Color ink = IsEnabled ? s.TextColor : s.DisabledTextColor;
            for (int side = -1; side <= 1; side += 2)
            {
                var part = side > 0 ? new SKRect(box.Right - b, box.Top + 2, box.Right - 2, box.MidY) : new SKRect(box.Right - b, box.MidY, box.Right - 2, box.Bottom - 2);
                bool down = pressed == side, over = hover == side && !options.Vector;
                if (IsEnabled && (down || over))
                    using (SKPaint fill = ControlPainter.Fill(down ? s.PressedFillColor : s.HoverFillColor))
                        canvas.DrawRoundRect(part, 2, 2, fill);
                bool limit = side < 0 ? value <= Minimum : value >= Maximum;
                using (SKPaint stroke = ControlPainter.Stroke(limit ? s.DisabledTextColor : ink, 1.2f))
                using (var arrow = new SKPath())
                {
                    float y = part.MidY + side * 1.5f;
                    arrow.MoveTo(part.MidX - 3, y);
                    arrow.LineTo(part.MidX, y - side * 3);
                    arrow.LineTo(part.MidX + 3, y);
                    canvas.DrawPath(arrow, stroke);
                }
            }
            if (editor != null) return;   // its field shows the number
            string shown = value.ToString(FormatString) + (Unit ?? "");
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, s.Bold, ink))
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(box.Left + 1, box.Top, box.Right - b, box.Bottom));
                ControlPainter.DrawTextMiddle(canvas, shown, box.Left + TextInset, box.MidY, text);
                canvas.Restore();
            }
        }
    }
}
