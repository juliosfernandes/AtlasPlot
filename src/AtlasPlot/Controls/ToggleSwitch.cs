using System;
using AtlasPlot.Animations;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>What a <see cref="ToggleSwitch"/> looks like: a sliding switch or a check box.</summary>
    public enum ToggleKind
    {
        /// <summary>A track with a knob that slides from one end to the other.</summary>
        Switch,
        /// <summary>A box that shows a check mark when on.</summary>
        Checkbox,
    }

    /// <summary>
    /// The look of a <see cref="ToggleSwitch"/>. The presets are different designs: <see cref="Ios"/> (a round
    /// green switch), <see cref="Material"/> (a thin track and a large knob), <see cref="Fluent"/> (an outlined track
    /// whose knob grows under the mouse), <see cref="Square"/>, <see cref="Labeled"/> (ON / OFF in the track) and
    /// <see cref="Checkbox"/>. Each can be changed further.
    /// </summary>
    public class ToggleStyle
    {
        /// <summary>Switch or check box.</summary>
        public ToggleKind Kind { get; set; } = ToggleKind.Switch;
        /// <summary>Width of the switch, in pixels.</summary>
        public float Width { get; set; } = 44;
        /// <summary>Height of the switch (the size of a check box).</summary>
        public float Height { get; set; } = 26;
        /// <summary>Height of the track (smaller than <see cref="Height"/>: a knob that overflows it).</summary>
        public float TrackHeight { get; set; } = 26;
        /// <summary>Corner radius of the track or the box (a negative value: fully round).</summary>
        public float CornerRadius { get; set; } = -1;
        /// <summary>Diameter of the knob when off.</summary>
        public float KnobSize { get; set; } = 22;
        /// <summary>Diameter of the knob when on (NaN: <see cref="KnobSize"/>).</summary>
        public float KnobSizeOn { get; set; } = float.NaN;
        /// <summary>How much the knob grows under the mouse.</summary>
        public float KnobHoverGrowth { get; set; }
        /// <summary>Corner radius of the knob (a negative value: round).</summary>
        public float KnobCornerRadius { get; set; } = -1;
        /// <summary>Track (or box) when on.</summary>
        public Color TrackOnColor { get; set; } = new Color(52, 199, 89);
        /// <summary>Track (or box) when off.</summary>
        public Color TrackOffColor { get; set; } = new Color(229, 229, 234);
        /// <summary>Border of the track when off.</summary>
        public Color BorderOffColor { get; set; } = Colors.Transparent;
        /// <summary>Border of the track when on.</summary>
        public Color BorderOnColor { get; set; } = Colors.Transparent;
        /// <summary>Border width.</summary>
        public float BorderWidth { get; set; } = 1;
        /// <summary>Knob when off.</summary>
        public Color KnobOffColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Knob (or check mark) when on.</summary>
        public Color KnobOnColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Shadow of the knob (transparent: none).</summary>
        public Color KnobShadowColor { get; set; } = new Color(0, 0, 0, 60);
        /// <summary>Blur of the knob's shadow.</summary>
        public float KnobShadowBlur { get; set; } = 3;
        /// <summary>A halo around the knob under the mouse (transparent: none).</summary>
        public Color HaloColor { get; set; } = Colors.Transparent;
        /// <summary>Darkens (or lightens) the track under the mouse.</summary>
        public Color HoverOverlay { get; set; } = new Color(0, 0, 0, 12);
        /// <summary>Text in the track when on (null: none).</summary>
        public string OnText { get; set; }
        /// <summary>Text in the track when off (null: none).</summary>
        public string OffText { get; set; }
        /// <summary>Color of the text in the track when on.</summary>
        public Color OnTextColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Color of the text in the track when off.</summary>
        public Color OffTextColor { get; set; } = new Color(97, 97, 97);
        /// <summary>Color of the label beside it.</summary>
        public Color LabelColor { get { return labelColor ?? new Color(36, 36, 36); } set { labelColor = value; } }
        private Color? labelColor;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Size of the label, in pixels.</summary>
        public float FontSize { get; set; } = 13;
        /// <summary>Space between the switch and its label.</summary>
        public float LabelGap { get; set; } = 10;
        /// <summary>Opacity of a disabled toggle.</summary>
        public float DisabledOpacity { get; set; } = 0.45f;
        /// <summary>Time the knob takes to slide, in seconds (0: no animation).</summary>
        public double AnimationSeconds { get; set; } = 0.16;

        /// <summary>A copy to change without touching this one.</summary>
        public ToggleStyle Clone() { return (ToggleStyle)MemberwiseClone(); }

        /// <summary>This style in a figure with <paramref name="theme"/> (or null): the label nobody gave a color is the theme's.</summary>
        internal ToggleStyle In(Theme theme)
        {
            if (theme == null || labelColor.HasValue) return this;
            ToggleStyle s = Clone();
            s.labelColor = theme.Text;
            return s;
        }

        /// <summary>The default look on a light background (<see cref="Fluent"/>).</summary>
        public static ToggleStyle Light() { return Fluent(); }

        /// <summary>The default look on a dark background.</summary>
        public static ToggleStyle Dark()
        {
            ToggleStyle s = Fluent(new Color(71, 158, 245));
            s.TrackOffColor = new Color(41, 41, 41);
            s.BorderOffColor = s.KnobOffColor = new Color(173, 173, 173);
            s.KnobOnColor = new Color(31, 31, 31);
            s.LabelColor = new Color(245, 245, 245);
            s.OffTextColor = new Color(214, 214, 214);
            s.HoverOverlay = new Color(255, 255, 255, 18);
            return s;
        }

        /// <summary>A round switch, green when on, with a white knob that fills the track (as on iOS).</summary>
        public static ToggleStyle Ios(Color? onColor = null)
        {
            return new ToggleStyle { TrackOnColor = onColor ?? new Color(52, 199, 89) };
        }

        /// <summary>A thin track with a knob that overflows it, filled with <paramref name="color"/> when on (Material Design).</summary>
        public static ToggleStyle Material(Color? color = null)
        {
            Color c = color ?? new Color(15, 108, 189);
            return new ToggleStyle
            {
                Width = 36, Height = 22, TrackHeight = 14, KnobSize = 20,
                TrackOnColor = c.WithAlpha(110), TrackOffColor = new Color(189, 189, 189),
                KnobOnColor = c, KnobOffColor = new Color(250, 250, 250), KnobShadowColor = new Color(0, 0, 0, 80),
                HaloColor = c.WithAlpha(36), HoverOverlay = Colors.Transparent,
            };
        }

        /// <summary>An outlined track and a small knob that grows under the mouse; filled with <paramref name="color"/> when on (Fluent: Microsoft Office, Windows 11).</summary>
        public static ToggleStyle Fluent(Color? color = null)
        {
            return new ToggleStyle
            {
                Width = 40, Height = 20, TrackHeight = 20, KnobSize = 12, KnobHoverGrowth = 2,
                TrackOnColor = color ?? new Color(15, 108, 189), TrackOffColor = new Color(255, 255, 255),
                BorderOffColor = new Color(97, 97, 97), BorderOnColor = Colors.Transparent,
                KnobOffColor = new Color(97, 97, 97), KnobOnColor = new Color(255, 255, 255),
                KnobShadowColor = Colors.Transparent, HoverOverlay = new Color(0, 0, 0, 10),
            };
        }

        /// <summary>A switch with square corners and a square knob.</summary>
        public static ToggleStyle Square(Color? color = null)
        {
            return new ToggleStyle
            {
                Width = 46, Height = 24, TrackHeight = 24, KnobSize = 18, CornerRadius = 4, KnobCornerRadius = 3,
                TrackOnColor = color ?? new Color(15, 108, 189), TrackOffColor = new Color(209, 209, 209),
            };
        }

        /// <summary>A wider switch that says ON or OFF in its track.</summary>
        public static ToggleStyle Labeled(Color? color = null)
        {
            return new ToggleStyle
            {
                Width = 62, Height = 26, TrackHeight = 26, KnobSize = 20, TrackOnColor = color ?? new Color(15, 108, 189),
                TrackOffColor = new Color(224, 224, 224), OnText = "ON", OffText = "OFF",
            };
        }

        /// <summary>A check box, filled with <paramref name="color"/> and checked when on.</summary>
        public static ToggleStyle Checkbox(Color? color = null)
        {
            return new ToggleStyle
            {
                Kind = ToggleKind.Checkbox, Width = 16, Height = 16, CornerRadius = 2,
                TrackOnColor = color ?? new Color(15, 108, 189), TrackOffColor = new Color(255, 255, 255),
                BorderOffColor = new Color(97, 97, 97), BorderOnColor = Colors.Transparent, BorderWidth = 1,
                KnobOnColor = new Color(255, 255, 255), KnobShadowColor = Colors.Transparent,
            };
        }
    }

    /// <summary>
    /// An on/off control drawn in the figure: a switch or a check box with a label beside it. A click (or a tap) on
    /// it or its label flips <see cref="IsChecked"/> and raises <see cref="IsCheckedChanged"/>; the knob slides. Its look is a
    /// <see cref="ToggleStyle"/> (<see cref="ToggleStyle.Fluent"/> by default).
    /// </summary>
    public class ToggleSwitch : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                float w = Style.Kind == ToggleKind.Checkbox ? Style.Height : Style.Width;
                if (!string.IsNullOrEmpty(Content))
                    using (SKPaint p = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.LabelColor)) w += Style.LabelGap + p.MeasureText(Content);
                return new ScottPlot.PixelSize((float)Math.Ceiling(w + 4), Math.Max(Style.Height, Style.FontSize * 1.6f) + 4);
            }
        }

        private bool isOn;
        private double shown;            // where the knob is drawn, 0 (off) to 1 (on)
        private double from;             // where it started sliding
        private double startTime = double.NaN;
        private IFrameUpdate sliding;

        /// <summary>A switch labeled <paramref name="label"/>.</summary>
        public ToggleSwitch(string label = null, bool isOn = false)
        {
            Content = label;
            this.isOn = isOn;
            shown = isOn ? 1 : 0;
        }

        /// <summary>The label beside it (null: none).</summary>
        public string Content { get { return labelValue; } set { SetProperty(ref labelValue, value); } }
        private string labelValue;

        /// <summary>The look.</summary>
        public ToggleStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private ToggleStyle style = ToggleStyle.Light();


        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>True while it is held down.</summary>
        public bool IsPressed { get; private set; }

        /// <summary>Raised when <see cref="IsChecked"/> changes (from a click or from code).</summary>
        public event EventHandler IsCheckedChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>On or off (null counts as off). Setting it slides the knob (while a control shows the figure) and raises <see cref="IsCheckedChanged"/>.</summary>
        public bool? IsChecked
        {
            get { return isOn; }
            set
            {
                if ((value == true) == isOn) return;
                isOn = value == true;
                Slide();
                RaiseChanged(IsCheckedChanged);
            }
        }

        private void Slide()
        {
            double target = isOn ? 1 : 0;
            if (Figure == null || Style.AnimationSeconds <= 0) { shown = target; return; }
            from = shown;
            startTime = double.NaN;   // the first frame starts the clock
            if (sliding != null) return;
            sliding = new FrameUpdate(time =>
            {
                if (double.IsNaN(startTime)) startTime = time;
                double t = Math.Min(1, (time - startTime) / Style.AnimationSeconds);
                double eased = 1 - Math.Pow(1 - t, 3);
                shown = from + ((isOn ? 1 : 0) - from) * eased;
                if (t < 1) return true;
                if (Figure != null) Figure.FrameUpdates.Remove(sliding);
                sliding = null;
                return false;
            });
            Figure.FrameUpdates.Add(sliding);
        }

        /// <summary>Where the knob is drawn: sliding while a control runs frames, at its end when none does (an image being saved).</summary>
        private double KnobPosition
        {
            get { return sliding != null && double.IsNaN(startTime) ? (isOn ? 1 : 0) : shown; }
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var key = action as KeyDown;
            if (key != null)
            {
                if (!IsFocused || !IsEnabled || !key.Key.Equals(Key.Space)) return InputResult.None;
                IsChecked = !isOn;
                return InputResult.Done;
            }
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left && IsEnabled)
            {
                if (button.IsPressed) { IsPressed = true; return InputResult.Primary; }
                if (!IsPressed) return InputResult.None;
                IsPressed = false;
                if (LastRect.Contains(button.Pixel)) IsChecked = !isOn;
                return InputResult.Done;
            }
            return IsPressed ? InputResult.Primary : InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ToggleStyle s = Style.In(AppliedTheme);
            double p = KnobPosition;
            bool hover = IsPointerOver && IsEnabled && !options.Vector;
            float h = s.Height;
            float w = s.Kind == ToggleKind.Checkbox ? s.Height : s.Width;
            float top = (float)Math.Round((rect.Top + rect.Bottom - h) / 2);
            float left = (float)Math.Round(rect.Left + Math.Max(s.KnobSize, s.Height) * 0.1f);
            var box = SKRect.Create(left, top, w, h);

            if (!IsEnabled) canvas.SaveLayer(new SKPaint { Color = new SKColor(255, 255, 255, (byte)(255 * s.DisabledOpacity)) });
            if (s.Kind == ToggleKind.Checkbox) DrawCheckbox(canvas, box, s, p, hover);
            else DrawSwitch(canvas, box, s, p, hover);

            if (!string.IsNullOrEmpty(Content))
                using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.LabelColor))
                    ControlPainter.DrawTextMiddle(canvas, Content, box.Right + s.LabelGap, box.MidY, text);
            if (!IsEnabled) canvas.Restore();
        }

        private static Color Mix(Color a, Color b, double t)
        {
            Func<byte, byte, byte> m = (x, y) => (byte)Math.Round(x + (y - x) * t);
            return new Color(m(a.R, b.R), m(a.G, b.G), m(a.B, b.B), m(a.A, b.A));
        }

        private static void DrawSwitch(SKCanvas canvas, SKRect box, ToggleStyle s, double p, bool hover)
        {
            float th = Math.Min(s.TrackHeight, box.Height);
            var track = new SKRect(box.Left, box.MidY - th / 2, box.Right, box.MidY + th / 2);
            float radius = s.CornerRadius < 0 ? th / 2 : s.CornerRadius;
            using (SKPaint fill = ControlPainter.Fill(Mix(s.TrackOffColor, s.TrackOnColor, p)))
                canvas.DrawRoundRect(track, radius, radius, fill);
            if (hover && s.HoverOverlay.A > 0)
                using (SKPaint overlay = ControlPainter.Fill(s.HoverOverlay))
                    canvas.DrawRoundRect(track, radius, radius, overlay);
            Color border = Mix(s.BorderOffColor, s.BorderOnColor, p);
            if (border.A > 0 && s.BorderWidth > 0)
            {
                float i = s.BorderWidth / 2;
                using (SKPaint stroke = ControlPainter.Stroke(border, s.BorderWidth))
                    canvas.DrawRoundRect(new SKRect(track.Left + i, track.Top + i, track.Right - i, track.Bottom - i), radius - i, radius - i, stroke);
            }

            // the text in the track, on the side the knob leaves free
            if (!string.IsNullOrEmpty(s.OnText) || !string.IsNullOrEmpty(s.OffText))
                using (SKPaint text = ControlPainter.Text(s.FontName, Math.Max(8, th * 0.42f), true, s.OnTextColor, SKTextAlign.Center))
                {
                    float free = box.Width - box.Height;
                    if (p > 0.5 && !string.IsNullOrEmpty(s.OnText))
                    {
                        text.Color = ControlPainter.Sk(s.OnTextColor.WithAlpha((byte)(255 * (p - 0.5) * 2)));
                        ControlPainter.DrawTextMiddle(canvas, s.OnText, box.Left + 2 + free / 2 + box.Height * 0.15f, box.MidY, text);
                    }
                    else if (p <= 0.5 && !string.IsNullOrEmpty(s.OffText))
                    {
                        text.Color = ControlPainter.Sk(s.OffTextColor.WithAlpha((byte)(255 * (0.5 - p) * 2)));
                        ControlPainter.DrawTextMiddle(canvas, s.OffText, box.Right - 2 - free / 2 - box.Height * 0.15f, box.MidY, text);
                    }
                }

            float on = float.IsNaN(s.KnobSizeOn) ? s.KnobSize : s.KnobSizeOn;
            float d = (float)(s.KnobSize + (on - s.KnobSize) * p) + (hover ? s.KnobHoverGrowth : 0);
            float x0 = box.Left + box.Height / 2, x1 = box.Right - box.Height / 2;
            float cx = (float)(x0 + (x1 - x0) * p), cy = box.MidY;
            if (hover && s.HaloColor.A > 0)
                using (SKPaint halo = ControlPainter.Fill(s.HaloColor))
                    canvas.DrawCircle(cx, cy, d * 0.95f, halo);
            var knob = new SKRect(cx - d / 2, cy - d / 2, cx + d / 2, cy + d / 2);
            float kr = s.KnobCornerRadius < 0 ? d / 2 : s.KnobCornerRadius;
            using (SKPaint fill = ControlPainter.Fill(Mix(s.KnobOffColor, s.KnobOnColor, p), s.KnobShadowColor, s.KnobShadowBlur, s.KnobShadowBlur / 3))
                canvas.DrawRoundRect(knob, kr, kr, fill);
        }

        private static void DrawCheckbox(SKCanvas canvas, SKRect box, ToggleStyle s, double p, bool hover)
        {
            float radius = s.CornerRadius < 0 ? box.Width / 2 : s.CornerRadius;
            using (SKPaint fill = ControlPainter.Fill(Mix(s.TrackOffColor, s.TrackOnColor, p)))
                canvas.DrawRoundRect(box, radius, radius, fill);
            if (hover && s.HoverOverlay.A > 0)
                using (SKPaint overlay = ControlPainter.Fill(s.HoverOverlay))
                    canvas.DrawRoundRect(box, radius, radius, overlay);
            Color border = Mix(s.BorderOffColor, s.BorderOnColor, p);
            if (border.A > 0 && s.BorderWidth > 0)
            {
                float i = s.BorderWidth / 2;
                using (SKPaint stroke = ControlPainter.Stroke(border, s.BorderWidth))
                    canvas.DrawRoundRect(new SKRect(box.Left + i, box.Top + i, box.Right - i, box.Bottom - i), radius - i, radius - i, stroke);
            }
            if (p > 0.05)
            {
                // the check mark grows in from the middle
                float k = (float)p;
                var mark = new SKRect(box.MidX - box.Width * k / 2, box.MidY - box.Height * k / 2, box.MidX + box.Width * k / 2, box.MidY + box.Height * k / 2);
                ControlPainter.DrawCheck(canvas, mark, s.KnobOnColor, Math.Max(1.5f, box.Width / 9));
            }
        }
    }

    /// <summary>
    /// A box to check, with a text beside it: a <see cref="ToggleSwitch"/> that looks like a check box
    /// (<see cref="ToggleStyle.Checkbox"/>).
    /// </summary>
    public class CheckBox : ToggleSwitch
    {
        /// <summary>A check box showing <paramref name="content"/>.</summary>
        public CheckBox(string content = null, bool isChecked = false) : base(content, isChecked)
        {
            Style = ToggleStyle.Checkbox();
            LooksDefault();
        }
    }
}
