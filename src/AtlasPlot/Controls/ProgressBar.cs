using System;
using AtlasPlot.Animations;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>The shape of a <see cref="ProgressBar"/>.</summary>
    public enum ProgressKind
    {
        /// <summary>A horizontal bar.</summary>
        Bar,
        /// <summary>A ring that fills clockwise (a spinner when indeterminate).</summary>
        Ring,
    }

    /// <summary>The look of a <see cref="ProgressBar"/>. Presets: <see cref="Light"/> (with an accent color) and <see cref="Dark"/>.</summary>
    public class ProgressStyle
    {
        /// <summary>Bar or ring.</summary>
        public ProgressKind Kind { get; set; } = ProgressKind.Bar;
        /// <summary>Thickness of the bar or the ring, in pixels.</summary>
        public float Thickness { get; set; } = 4;
        /// <summary>The part still to go.</summary>
        public Color TrackColor { get { return trackColor ?? new Color(224, 224, 224); } set { trackColor = value; } }
        private Color? trackColor;
        /// <summary>The part done.</summary>
        public Color FillColor { get; set; } = new Color(15, 108, 189);
        /// <summary>A second color the fill fades to along the bar (null: one color).</summary>
        public Color? FillEndColor { get; set; }
        /// <summary>The label and the percentage.</summary>
        public Color TextColor { get { return textColor ?? new Color(66, 66, 66); } set { textColor = value; } }
        private Color? textColor;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 12;

        /// <summary>A copy to change without touching this one.</summary>
        public ProgressStyle Clone() { return (ProgressStyle)MemberwiseClone(); }

        /// <summary>This style in a figure with <paramref name="theme"/> (or null): the colors nobody set are the theme's.</summary>
        internal ProgressStyle In(Theme theme)
        {
            if (theme == null || (trackColor.HasValue && textColor.HasValue)) return this;
            ProgressStyle s = Clone();
            s.trackColor = trackColor ?? theme.Border;
            s.textColor = textColor ?? theme.MutedText;
            return s;
        }

        /// <summary>A gray track filled with <paramref name="color"/> (default blue).</summary>
        public static ProgressStyle Light(Color? color = null) { return new ProgressStyle { FillColor = color ?? new Color(15, 108, 189) }; }

        /// <summary>For dark backgrounds.</summary>
        public static ProgressStyle Dark(Color? color = null)
        {
            return new ProgressStyle { TrackColor = new Color(61, 61, 61), FillColor = color ?? new Color(71, 158, 245), TextColor = new Color(214, 214, 214) };
        }

        /// <summary>A ring, <paramref name="thickness"/> pixels thick.</summary>
        public static ProgressStyle Ring(Color? color = null, float thickness = 5)
        {
            return new ProgressStyle { Kind = ProgressKind.Ring, Thickness = thickness, FillColor = color ?? new Color(15, 108, 189) };
        }
    }

    /// <summary>
    /// Progress drawn in the figure: a bar or a ring filled to <see cref="Value"/> (from <see cref="Minimum"/> to <see cref="Maximum"/>: 0 to 100), with a label and the
    /// percentage. When <see cref="IsIndeterminate"/> (the end is not known) a segment runs along the bar, or the ring
    /// spins, while a control shows the figure.
    /// </summary>
    public class ProgressBar : Control, ISkiaRenderable, IDesiredSize
    {
        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                if (Style.Kind == ProgressKind.Ring) return new ScottPlot.PixelSize(72, 72 + (string.IsNullOrEmpty(Label) ? 0 : Style.FontSize + 6));
                return new ScottPlot.PixelSize(220, Math.Max(Style.Thickness, Style.FontSize * 1.6f) + 4);
            }
        }

        private double value;
        private IFrameUpdate spinning;
        private double phase;

        /// <summary>A bar labeled <paramref name="label"/> (null: none) at <paramref name="value"/>.</summary>
        public ProgressBar(string label = null, double value = 0)
        {
            Label = label;
            Value = value;
        }

        /// <summary>The text before the bar, or under the ring (null: none).</summary>
        public string Label { get { return labelValue; } set { SetProperty(ref labelValue, value); } }
        private string labelValue;

        /// <summary>The value of a task not begun.</summary>
        public double Minimum { get { return minimum; } set { if (SetProperty(ref minimum, value)) Value = this.value; } }
        private double minimum;

        /// <summary>The value of a task done (100 by default).</summary>
        public double Maximum { get { return maximum; } set { if (SetProperty(ref maximum, value)) Value = this.value; } }
        private double maximum = 100;

        // how much is done, 0 to 1
        private double Done { get { return maximum > minimum ? (value - minimum) / (maximum - minimum) : 0; } }

        /// <summary>Shows the percentage after the bar, or in the ring.</summary>
        public bool ShowProgressText { get { return showPercent; } set { SetProperty(ref showPercent, value); } }
        private bool showPercent = true;

        /// <summary>The look.</summary>
        public ProgressStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private ProgressStyle style = ProgressStyle.Light();

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return false; } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>How much is done, 0 to 1.</summary>
        public double Value
        {
            get { return value; }
            set { SetProperty(ref this.value, double.IsNaN(value) ? Minimum : Math.Max(Minimum, Math.Min(Maximum, value))); }
        }

        /// <summary>True when the end is not known: a moving segment (or a spinning ring) instead of a fill.</summary>
        public bool IsIndeterminate
        {
            get { return spinning != null || wantsSpin; }
            set
            {
                wantsSpin = value;
                Invalidate();
                if (!value && spinning != null)
                {
                    if (Figure != null) Figure.FrameUpdates.Remove(spinning);
                    spinning = null;
                }
            }
        }

        private bool wantsSpin;

        private void EnsureSpinning()
        {
            if (!wantsSpin || spinning != null || Figure == null) return;
            double start = double.NaN;
            spinning = new FrameUpdate(time =>
            {
                if (double.IsNaN(start)) start = time;
                phase = (time - start) / 1.4 % 1;   // one sweep every 1.4 s
                return wantsSpin && IsVisible && Figure != null;
            });
            Figure.FrameUpdates.Add(spinning);
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            EnsureSpinning();
            ProgressStyle s = Style.In(AppliedTheme);
            double p = phase;
            if (wantsSpin && spinning == null) p = 0.3;   // no control drawing frames: a still pose
            if (s.Kind == ProgressKind.Ring) DrawRing(canvas, rect, s, p);
            else DrawBar(canvas, rect, s, p);
        }

        private string Percent { get { return Math.Round(Done * 100) + "%"; } }

        private SKShader Gradient(ProgressStyle s, float left, float right)
        {
            if (!s.FillEndColor.HasValue) return null;
            return SKShader.CreateLinearGradient(new SKPoint(left, 0), new SKPoint(right, 0),
                new[] { ControlPainter.Sk(s.FillColor), ControlPainter.Sk(s.FillEndColor.Value) }, SKShaderTileMode.Clamp);
        }

        private void DrawBar(SKCanvas canvas, PixelRect rect, ProgressStyle s, double p)
        {
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor))
            {
                float left = rect.Left, right = rect.Right, mid = (rect.Top + rect.Bottom) / 2;
                if (!string.IsNullOrEmpty(Label))
                {
                    ControlPainter.DrawTextMiddle(canvas, Label, left, mid, text);
                    left += text.MeasureText(Label) + 10;
                }
                if (ShowProgressText && !wantsSpin)
                {
                    text.TextAlign = SKTextAlign.Right;
                    ControlPainter.DrawTextMiddle(canvas, Percent, right, mid, text);
                    right -= text.MeasureText("100%") + 10;
                }
                float t = s.Thickness;
                var track = new SKRect(left, mid - t / 2, Math.Max(left, right), mid + t / 2);
                using (SKPaint paint = ControlPainter.Fill(s.TrackColor)) canvas.DrawRoundRect(track, t / 2, t / 2, paint);
                SKRect fill;
                if (wantsSpin)
                {
                    // a segment a third as long, running from left to right
                    float w = track.Width / 3, x = track.Left - w + (float)p * (track.Width + w);
                    fill = new SKRect(Math.Max(track.Left, x), track.Top, Math.Min(track.Right, x + w), track.Bottom);
                }
                else fill = new SKRect(track.Left, track.Top, track.Left + (float)Done * track.Width, track.Bottom);
                if (fill.Width <= 0) return;
                using (SKPaint paint = ControlPainter.Fill(s.FillColor))
                {
                    paint.Shader = Gradient(s, track.Left, track.Right);
                    canvas.DrawRoundRect(fill, t / 2, t / 2, paint);
                }
            }
        }

        private void DrawRing(SKCanvas canvas, PixelRect rect, ProgressStyle s, double p)
        {
            float labelHeight = string.IsNullOrEmpty(Label) ? 0 : s.FontSize + 6;
            float size = Math.Min(rect.Width, rect.Height - labelHeight) - s.Thickness;
            if (size <= 0) return;
            float cx = (rect.Left + rect.Right) / 2, cy = rect.Top + (rect.Height - labelHeight) / 2;
            var oval = new SKRect(cx - size / 2, cy - size / 2, cx + size / 2, cy + size / 2);
            using (SKPaint track = ControlPainter.Stroke(s.TrackColor, s.Thickness)) canvas.DrawOval(oval, track);
            using (SKPaint arc = ControlPainter.Stroke(s.FillColor, s.Thickness))
            {
                arc.Shader = s.FillEndColor.HasValue
                    ? SKShader.CreateSweepGradient(new SKPoint(cx, cy), new[] { ControlPainter.Sk(s.FillColor), ControlPainter.Sk(s.FillEndColor.Value) }, null)
                    : null;
                if (wantsSpin) canvas.DrawArc(oval, (float)(p * 360) - 90, 100, false, arc);
                else if (Done > 0) canvas.DrawArc(oval, -90, (float)(Done * 360), false, arc);
            }
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, true, s.TextColor, SKTextAlign.Center))
            {
                if (ShowProgressText && !wantsSpin) ControlPainter.DrawTextMiddle(canvas, Percent, cx, cy, text);
                text.FakeBoldText = false;
                if (labelHeight > 0) ControlPainter.DrawTextMiddle(canvas, Label, cx, rect.Bottom - labelHeight / 2, text);
            }
        }
    }
}
