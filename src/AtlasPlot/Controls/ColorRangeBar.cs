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

namespace AtlasPlot.Controls
{
    /// <summary>
    /// An interactive colorbar: the <see cref="Colormap"/> along a bar for the data from <see cref="Minimum"/> to
    /// <see cref="Maximum"/>, the colors spread between <see cref="LowerValue"/> and <see cref="UpperValue"/> (held at the end colors
    /// beyond them), as a heatmap with a manual range shows. Drag the handles to change the range, the part between
    /// them to move it; a double click resets it to the whole data. <see cref="RangeChanged"/> tells when it changes.
    /// </summary>
    public class ColorRangeBar : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        private enum Grab { None, Low, High, Both }

        private double low, high;
        private Grab grab = Grab.None, hover = Grab.None;
        private double grabValue, grabLow, grabHigh;
        private DateTime lastClick;

        /// <summary>A bar of Viridis from 0 to 1: set <see cref="Colormap"/>, <see cref="Minimum"/> and <see cref="Maximum"/> (in the designer, say).</summary>
        public ColorRangeBar() : this(new ScottPlot.Colormaps.Viridis(), 0, 1) { }

        /// <summary>A bar of <paramref name="colormap"/> for data from <paramref name="minimum"/> to <paramref name="maximum"/>.</summary>
        public ColorRangeBar(ScottPlot.IColormap colormap, double minimum, double maximum)
        {
            Colormap = colormap;
            Minimum = minimum;
            Maximum = maximum;
            low = minimum;
            high = maximum;
        }

        /// <summary>The colormap.</summary>
        public ScottPlot.IColormap Colormap { get { return colormapValue; } set { SetProperty(ref colormapValue, value); } }
        private ScottPlot.IColormap colormapValue;
        /// <summary>The smallest value of the data.</summary>
        public double Minimum { get { return minimumValue; } set { SetProperty(ref minimumValue, value); } }
        private double minimumValue;
        /// <summary>The largest value of the data.</summary>
        public double Maximum { get { return maximumValue; } set { SetProperty(ref maximumValue, value); } }
        private double maximumValue;
        /// <summary>Vertical (the default: the maximum at the top) or horizontal.</summary>
        public Orientation Orientation { get { return orientation; } set { SetProperty(ref orientation, value); } }
        private Orientation orientation = Orientation.Vertical;

        private bool IsVertical { get { return Orientation == Orientation.Vertical; } }
        /// <summary>How the values are shown.</summary>
        public string ValueFormat { get { return valueFormat; } set { SetProperty(ref valueFormat, value); } }
        private string valueFormat = "0.##";
        /// <summary>A title next to the bar (null: none).</summary>
        public string Label { get { return labelValue; } set { SetProperty(ref labelValue, value); } }
        private string labelValue;
        /// <summary>Thickness of the bar, in pixels.</summary>
        public float Thickness { get { return thickness; } set { SetProperty(ref thickness, value); } }
        private float thickness = 16;
        /// <summary>Text and handles.</summary>
        public Color InkColor { get { return inkColor; } set { SetProperty(ref inkColor, value); SetByHand("InkColor"); } }
        private Color inkColor = new Color(66, 66, 66);
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get { return fontSize; } set { SetProperty(ref fontSize, value); } }
        private float fontSize = 12;

        /// <summary>Raised when <see cref="LowerValue"/> or <see cref="UpperValue"/> changes.</summary>
        public event EventHandler RangeChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return IsVertical ? new ScottPlot.PixelSize(Thickness + 60, 240) : new ScottPlot.PixelSize(300, Thickness + 40); } }

        /// <summary>Where the colors start (the first color below it).</summary>
        public double LowerValue { get { return low; } set { SetRange(value, high); } }
        /// <summary>Where the colors end (the last color above it).</summary>
        public double UpperValue { get { return high; } set { SetRange(low, value); } }

        /// <summary>Sets both ends (kept in order and inside the data).</summary>
        public void SetRange(double from, double to)
        {
            double lo = Math.Max(Minimum, Math.Min(from, to)), hi = Math.Min(Maximum, Math.Max(from, to));
            double min = (Maximum - Minimum) * 0.005;
            if (hi - lo < min) { if (grab == Grab.Low) lo = hi - min; else hi = lo + min; }
            if (lo == low && hi == high) return;
            low = lo;
            high = hi;
            RaiseChanged(RangeChanged);
        }

        /// <summary>The whole data again.</summary>
        public void Reset() { SetRange(Minimum, Maximum); }

        private SKRect Bar(PixelRect r)
        {
            if (IsVertical)
            {
                float top = r.Top + (string.IsNullOrEmpty(Label) ? 8 : FontSize + 12), bottom = r.Bottom - 8;
                return new SKRect(r.Left + 4, top, r.Left + 4 + Thickness, Math.Max(top + 1, bottom));
            }
            float left = r.Left + 8, right = r.Right - 8, y = r.Top + (string.IsNullOrEmpty(Label) ? 4 : FontSize + 8);
            return new SKRect(left, y, Math.Max(left + 1, right), y + Thickness);
        }

        private float At(SKRect bar, double v)
        {
            double f = Maximum == Minimum ? 0 : (v - Minimum) / (Maximum - Minimum);
            return IsVertical ? bar.Bottom - (float)f * bar.Height : bar.Left + (float)f * bar.Width;
        }

        private double ValueAt(SKRect bar, Pixel p)
        {
            double f = IsVertical ? (bar.Bottom - p.Y) / bar.Height : (p.X - bar.Left) / bar.Width;
            return Minimum + Math.Max(0, Math.Min(1, f)) * (Maximum - Minimum);
        }

        private Grab GrabAt(Pixel p)
        {
            SKRect bar = Bar(LastRect);
            SKRect near = bar;
            near.Inflate(IsVertical ? 10 : 6, IsVertical ? 6 : 10);
            if (!near.Contains(p.X, p.Y)) return Grab.None;
            float along = IsVertical ? p.Y : p.X, lo = At(bar, low), hi = At(bar, high);
            if (Math.Abs(along - lo) <= 7) return Grab.Low;
            if (Math.Abs(along - hi) <= 7) return Grab.High;
            return (along - lo) * (along - hi) < 0 ? Grab.Both : Grab.None;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            var button = mouse as IMouseButtonAction;
            SKRect bar = Bar(LastRect);
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    grab = GrabAt(mouse.Pixel);
                    if (grab == Grab.None) return InputResult.None;
                    if (grab == Grab.Both && (action.DateTime - lastClick).TotalMilliseconds < 400) { Reset(); grab = Grab.None; return InputResult.Done; }
                    lastClick = action.DateTime;
                    grabValue = ValueAt(bar, mouse.Pixel);
                    grabLow = low;
                    grabHigh = high;
                    return InputResult.Primary;
                }
                if (grab == Grab.None) return InputResult.None;
                grab = Grab.None;
                return InputResult.Done;
            }
            if (grab != Grab.None)
            {
                if (mouse is MouseMove)
                {
                    double v = ValueAt(bar, mouse.Pixel), d = v - grabValue;
                    if (grab == Grab.Low) SetRange(Math.Min(v, high), high);
                    else if (grab == Grab.High) SetRange(low, Math.Max(v, low));
                    else
                    {
                        double w = grabHigh - grabLow, lo = Math.Max(Minimum, Math.Min(Maximum - w, grabLow + d));
                        SetRange(lo, lo + w);
                    }
                }
                return InputResult.Primary;
            }
            if (mouse is MouseMove)
            {
                Grab now = GrabAt(mouse.Pixel);
                if (now == hover) return now == Grab.None ? InputResult.None : InputResult.Consumed;
                hover = now;
                Invalidate();   // only its own look changed
                return InputResult.Consumed;
            }
            return InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = Grab.None; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            SKRect bar = Bar(rect);
            int steps = (int)Math.Max(2, IsVertical ? bar.Height : bar.Width);
            // the colors, spread between Low and High and held beyond
            for (int i = 0; i < steps; i++)
            {
                double v = Minimum + (Maximum - Minimum) * (i + 0.5) / steps;
                double f = high == low ? 0 : Math.Max(0, Math.Min(1, (v - low) / (high - low)));
                Color c = Colormap != null ? Colormap.GetColor(f) : new Color(128, 128, 128);
                using (var paint = new SKPaint { Color = ControlPainter.Sk(c) })
                {
                    if (IsVertical) canvas.DrawRect(new SKRect(bar.Left, bar.Bottom - (i + 1) * bar.Height / steps, bar.Right, bar.Bottom - i * bar.Height / steps + 0.5f), paint);
                    else canvas.DrawRect(new SKRect(bar.Left + i * bar.Width / steps, bar.Top, bar.Left + (i + 1) * bar.Width / steps + 0.5f, bar.Bottom), paint);
                }
            }
            using (SKPaint border = ControlPainter.Stroke(InkColor.WithAlpha(120), 1)) canvas.DrawRect(bar, border);
            using (SKPaint text = ControlPainter.Text(null, FontSize, false, InkColor))
            {
                if (!string.IsNullOrEmpty(Label))
                    ControlPainter.DrawTextMiddle(canvas, Label, rect.Left + 2, rect.Top + FontSize * 0.75f, text);
                foreach (var end in new[] { Grab.Low, Grab.High })
                {
                    double v = end == Grab.Low ? low : high;
                    float p = At(bar, v);
                    bool lit = (grab == end || hover == end || grab == Grab.Both || hover == Grab.Both) && !options.Vector;
                    using (SKPaint handle = ControlPainter.Fill(lit ? new Color(15, 108, 189) : InkColor, new Color(0, 0, 0, 50), 3, 1))
                    using (var path = new SKPath())
                    {
                        // a triangle pointing at the bar, and a line across it
                        if (IsVertical) { path.MoveTo(bar.Right + 1, p); path.LineTo(bar.Right + 9, p - 6); path.LineTo(bar.Right + 9, p + 6); }
                        else { path.MoveTo(p, bar.Bottom + 1); path.LineTo(p - 6, bar.Bottom + 9); path.LineTo(p + 6, bar.Bottom + 9); }
                        path.Close();
                        canvas.DrawPath(path, handle);
                    }
                    using (SKPaint line = ControlPainter.Stroke(new Color(255, 255, 255, 220), 2))
                    {
                        if (IsVertical) canvas.DrawLine(bar.Left, p, bar.Right, p, line); else canvas.DrawLine(p, bar.Top, p, bar.Bottom, line);
                    }
                    string label = v.ToString(ValueFormat, CultureInfo.CurrentCulture);
                    if (IsVertical) ControlPainter.DrawTextMiddle(canvas, label, bar.Right + 12, p, text);
                    else
                    {
                        text.TextAlign = SKTextAlign.Center;
                        ControlPainter.DrawTextMiddle(canvas, label, p, bar.Bottom + 9 + FontSize * 0.8f, text);
                        text.TextAlign = SKTextAlign.Left;
                    }
                }
            }
        }
    }

    /// <summary>
    /// A combo box of colormaps, each shown with its gradient (in the box and in its menu). <see cref="Colormap"/> is the
    /// chosen one; SelectionChanged tells when it changes.
    /// </summary>
    public class ColormapPicker : ComboBox
    {
        private readonly List<ScottPlot.IColormap> maps = new List<ScottPlot.IColormap>();

        /// <summary>A picker of <paramref name="colormaps"/> (default: Viridis, Turbo, Inferno, Magma, Plasma, Balance, Grayscale).</summary>
        public ColormapPicker(params ScottPlot.IColormap[] colormaps)
        {
            if (colormaps == null || colormaps.Length == 0)
                colormaps = new ScottPlot.IColormap[]
                {
                    new ScottPlot.Colormaps.Viridis(), new ScottPlot.Colormaps.Turbo(), new ScottPlot.Colormaps.Inferno(),
                    new ScottPlot.Colormaps.Magma(), new ScottPlot.Colormaps.Plasma(), new ScottPlot.Colormaps.Balance(),
                    new ScottPlot.Colormaps.Grayscale(),
                };
            foreach (ScottPlot.IColormap map in colormaps) { maps.Add(map); Items.Add(map.Name); }
            SelectedIndex = 0;
        }

        /// <summary>The colormaps, in the order of <see cref="ComboBox.Items"/>.</summary>
        public IReadOnlyList<ScottPlot.IColormap> Colormaps { get { return maps; } }

        /// <summary>The chosen colormap.</summary>
        public ScottPlot.IColormap Colormap { get { return SelectedIndex >= 0 ? maps[SelectedIndex] : null; } }

        internal static void DrawGradient(SKCanvas canvas, SKRect r, ScottPlot.IColormap map)
        {
            var colors = new SKColor[16];
            for (int i = 0; i < colors.Length; i++) colors[i] = ControlPainter.Sk(map.GetColor(i / (double)(colors.Length - 1)));
            using (var paint = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new SKPoint(r.Left, 0), new SKPoint(r.Right, 0), colors, SKShaderTileMode.Clamp) })
                canvas.DrawRoundRect(r, 3, 3, paint);
        }

        /// <inheritdoc/>
        protected override void OnOpening()
        {
            base.OnOpening();
            for (int i = 0; i < MenuItems.Count && i < maps.Count; i++)
            {
                ScottPlot.IColormap map = maps[i];
                MenuItems[i].Icon = (canvas, r) => DrawGradient(canvas, r, map);
                MenuItems[i].IconWidth = 56;
            }
        }

        /// <inheritdoc/>
        public override ScottPlot.PixelSize DesiredSize
        {
            get { ScottPlot.PixelSize s = base.DesiredSize; return new ScottPlot.PixelSize(s.Width + 64, s.Height); }
        }

        /// <inheritdoc/>
        protected override float TextIndent { get { return 64; } }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            base.Render(canvas, rect, options);
            if (Colormap != null)
                DrawGradient(canvas, SKRect.Create(rect.Left + Style.PaddingX, (rect.Top + rect.Bottom) / 2 - 7, 56, 14), Colormap);
        }
    }
}
