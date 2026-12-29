using System;
using System.Linq;
using AtlasPlot.Skia;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>
    /// A 2D Cartesian axes, drawn by <a href="https://scottplot.net">ScottPlot</a> 5. Its content is built with
    /// ScottPlot's API on <see cref="Plot"/> (<c>axes.Plot.Add.Scatter(xs, ys)</c>); AtlasPlot places it in the figure,
    /// draws it in z-order with the other axes and exports it to PNG and SVG.
    /// </summary>
    /// <remarks>
    /// The figure area of the ScottPlot plot (around the data, where tick labels and titles go) is transparent, so the
    /// figure background shows through; the data area is white, so an inset hides what is under it.
    /// </remarks>
    public class Axes2D : Axes, ISkiaRenderable, IPannable, IZoomable, IZoomToRectangle, IAutoScalable
    {
        /// <summary>An empty 2D axes, in the AtlasPlot style; build its content on <see cref="Plot"/>.</summary>
        public Axes2D()
        {
            NativeSkia.EnsureLoaded();   // ScottPlot touches SkiaSharp (fonts) as soon as a plot is created
            Plot = new ScottPlot.Plot();
            Plot.Add.Palette = AtlasPalette.ForNewPlot();
            UseScaledAxes();
            Plot.FigureBackground.Color = ScottPlot.Colors.Transparent;
            Plot.DataBackground.Color = ScottPlot.Colors.White;
            // ScottPlot clears the whole canvas before drawing when its background is transparent; in a figure that
            // would erase the axes drawn before this one
            Plot.RenderManager.ClearCanvasBeforeEachRender = false;
            // a plottable that throws is left out, with a note, and the others are drawn
            int drawing = Plot.RenderManager.RenderActions.FindIndex(a => a is ScottPlot.Rendering.RenderActions.RenderPlottables);
            if (drawing >= 0) Plot.RenderManager.RenderActions[drawing] = new RenderPlottables(this);
            ApplyDefaultStyle(Plot);
        }

        /// <summary>ScottPlot's step that draws the plottables, each on its own: one that throws does not take the others with it.</summary>
        private sealed class RenderPlottables : ScottPlot.IRenderAction
        {
            private readonly Axes2D axes;
            public RenderPlottables(Axes2D axes) { this.axes = axes; }

            public void Render(ScottPlot.RenderPack rp)
            {
                float y = rp.DataRect.Top + 18;
                foreach (ScottPlot.IPlottable p in rp.Plot.PlottableList.Where(x => x.IsVisible).ToArray())
                {
                    p.Axes.DataRect = rp.DataRect;
                    int saved = rp.Canvas.Save();
                    Figure figure = axes.Figure;
                    try
                    {
                        if (!(p is ScottPlot.IPlottableGL)) rp.Canvas.ClipRect(new SKRect(rp.DataRect.Left, rp.DataRect.Top, rp.DataRect.Right, rp.DataRect.Bottom));
                        p.Render(rp);
                        rp.Canvas.RestoreToCount(saved);
                        if (figure != null) figure.OnRendered(p);
                    }
                    catch (Exception e) when (figure != null)
                    {
                        rp.Canvas.RestoreToCount(saved);
                        figure.OnRenderFailed(axes, p, e);
                        using (var ink = new SKPaint { IsAntialias = true, Color = new SKColor(200, 40, 40), TextSize = 13 })
                            rp.Canvas.DrawText(SkiaBackend.FailureNote(p, e), rp.DataRect.Left + 10, y, ink);
                        y += 18;
                    }
                }
            }
        }

        // ScottPlot's four axes, replaced by ones that can be logarithmic
        private void UseScaledAxes()
        {
            ScottPlot.AxisManager axes = Plot.Axes;
            foreach (ScottPlot.IAxis axis in axes.GetAxes().ToArray()) axes.Remove(axis);
            axes.AddXAxis(new ScaledBottomAxis());
            axes.AddYAxis(new ScaledLeftAxis());
            axes.AddXAxis(new ScaledTopAxis());
            axes.AddYAxis(new ScaledRightAxis());
            axes.DefaultGrid.XAxis = axes.Bottom;
            axes.DefaultGrid.YAxis = axes.Left;
        }

        /// <summary>
        /// The scale of the bottom axis: <see cref="AxisScaleType.Log10"/> gives each power of ten the same room, as
        /// <see cref="Plot3D.IAxis3D.Scale"/> in 3D. The data stay as they are: limits, pixels and labels are in their units,
        /// and what is zero or less is not drawn. For what places each of its points (scatters, lines, bars, markers,
        /// texts, shapes); a heatmap or an image is stretched evenly between its corners all the same.
        /// The axes that share their X limits (<see cref="ShareX"/>) take the scale too.
        /// </summary>
        public AxisScaleType XScale
        {
            get { return GetScale(Plot.Axes.Bottom); }
            set
            {
                SetScale(Plot.Axes.Bottom, value);
                if (SharedX != null) foreach (Axes2D m in SharedX.Members) if (m != this) m.SetScale(m.Plot.Axes.Bottom, value);
            }
        }

        /// <summary>The scale of the left axis: see <see cref="XScale"/>.</summary>
        public AxisScaleType YScale
        {
            get { return GetScale(Plot.Axes.Left); }
            set
            {
                SetScale(Plot.Axes.Left, value);
                if (SharedY != null) foreach (Axes2D m in SharedY.Members) if (m != this) m.SetScale(m.Plot.Axes.Left, value);
            }
        }

        /// <summary>The scale of an axis of <see cref="Plot"/>.</summary>
        public static AxisScaleType GetScale(ScottPlot.IAxis axis)
        {
            return AxisScale.IsLogarithmic(axis) ? AxisScaleType.Log10 : AxisScaleType.Linear;
        }

        /// <summary>
        /// Sets the scale of one of the four axes a plot is made with: <c>axes.SetScale(axes.Plot.Axes.Right, AxisScaleType.Log10)</c>
        /// for a second Y axis. An axis added to <see cref="Plot"/> (one of dates, a third Y axis) is linear.
        /// Limits not above zero are fitted to the data again.
        /// </summary>
        public void SetScale(ScottPlot.IAxis axis, AxisScaleType scale)
        {
            if (axis == null) throw new ArgumentNullException(nameof(axis));
            var scaled = axis as IScaledAxis;
            if (scaled == null)
            {
                if (scale == AxisScaleType.Linear) return;
                throw new NotSupportedException("only the four axes a plot is made with (Left, Right, Bottom, Top) can be logarithmic, not a " + axis.GetType().Name + " added to it");
            }
            if (scaled.Scaling.Type == scale) return;
            lock (Plot.Sync)
            {
                scaled.Scaling.Type = scale;
                if (scale == AxisScaleType.Log10)
                {
                    FollowScales();
                    if (axis.Range.HasBeenSet && !(axis.Min > 0 && axis.Max > 0)) axis.Range.Reset();   // fitted at the next frame
                }
            }
            Invalidate();
        }

        // the scaler of the plot knows of the logarithmic axes: also one set since (Plot.Axes.Margins makes another)
        private void FollowScales()
        {
            if (!(Plot.Axes.AutoScaler is ScaledAutoScaler) && Plot.Axes.GetAxes().Any(AxisScale.IsLogarithmic))
                Plot.Axes.AutoScaler = new ScaledAutoScaler(Plot, Plot.Axes.AutoScaler);
        }

        private const float MajorTickLength = 6;

        /// <summary>
        /// AtlasPlot's look for 2D axes: major tick marks inside the data area, no minor tick marks, a light gray
        /// major grid and a very light minor grid with ten divisions per major step.
        /// </summary>
        private static void ApplyDefaultStyle(ScottPlot.Plot plot)
        {
            plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#D4D4D4");
            plot.Grid.MajorLineWidth = 1;
            plot.Grid.MinorLineColor = ScottPlot.Color.FromHex("#EFEFEF");
            plot.Grid.MinorLineWidth = 1;

        }

        private readonly System.Collections.Generic.HashSet<ScottPlot.IAxis> styled = new System.Collections.Generic.HashSet<ScottPlot.IAxis>();

        // every axis gets the same look, the left and bottom ones and the right, top and added ones alike, the first time
        // it is drawn (so axes added later, as a right axis for a second Y scale, get it too)
        private void StyleAxes()
        {
            FollowScales();
            foreach (ScottPlot.IAxis axis in Plot.Axes.GetAxes())
                if (styled.Add(axis)) StyleAxis(axis);
            if (theme != null) TintAxes();
        }

        private Theme theme;
        private ScottPlot.Color lastInk = ScottPlot.Colors.Black;

        internal override void ApplyTheme(Theme theme)
        {
            this.theme = theme;
            ScottPlot.IPalette palette = AtlasPalette.For(Plot.Add.Palette, theme.Surface);
            if (palette != Plot.Add.Palette)
            {
                new PaletteSwap(Plot.Add.Palette, palette).Apply(Plot.GetPlottables());
                Plot.Add.Palette = palette;
            }
            Tint("data", Plot.DataBackground.Color, ScottPlot.Colors.White, theme.Surface, c => Plot.DataBackground.Color = c);
            Tint("major", Plot.Grid.MajorLineColor, ScottPlot.Color.FromHex("#D4D4D4"), theme.MajorGrid, c => Plot.Grid.MajorLineColor = c);
            Tint("minor", Plot.Grid.XAxisStyle.MinorLineStyle.Color, ScottPlot.Color.FromHex("#EFEFEF"), theme.MinorGrid, c => Plot.Grid.MinorLineColor = c);
            ScottPlot.Legend legend = Plot.Legend;
            Tint("legend", legend.BackgroundColor, ScottPlot.Colors.White, theme.Surface, c => legend.BackgroundColor = c);
            Tint("legend line", legend.OutlineColor, ScottPlot.Colors.Black, theme.Border, c => legend.OutlineColor = c);
            Tint("legend text", legend.FontColor ?? ScottPlot.Colors.Black, ScottPlot.Colors.Black, theme.Text, c => legend.FontColor = c);
            TintAxes();
        }

        /// <summary>The frame, ticks and labels in the theme's text color, those of axes added since too: whatever is still black, or has the last theme's color.</summary>
        internal virtual void TintAxes()
        {
            ScottPlot.Color ink = theme.Text;
            Retint(Plot.Axes.Title.Label, ink);
            foreach (ScottPlot.IAxis axis in Plot.Axes.GetAxes()) RetintAxis(axis, ink);
            // the axis of a colorbar is its own, not one of the plot's
            foreach (ScottPlot.Panels.ColorBar bar in Plot.Axes.GetPanels().OfType<ScottPlot.Panels.ColorBar>())
            {
                Retint(bar.LabelStyle, ink);
                RetintAxis(bar.Axis, ink);
            }
            TintMore(ink);
            lastInk = ink;
        }

        private void RetintAxis(ScottPlot.IAxis axis, ScottPlot.Color ink)
        {
            Retint(axis.Label, ink);
            Retint(axis.TickLabelStyle, ink);
            if (IsInk(axis.FrameLineStyle.Color)) axis.FrameLineStyle.Color = ink.WithAlpha(axis.FrameLineStyle.Color.A);
            if (IsInk(axis.MajorTickStyle.Color)) axis.MajorTickStyle.Color = ink.WithAlpha(axis.MajorTickStyle.Color.A);
            if (IsInk(axis.MinorTickStyle.Color)) axis.MinorTickStyle.Color = ink.WithAlpha(axis.MinorTickStyle.Color.A);
        }

        /// <summary>What a kind of axes draws besides, in <paramref name="ink"/>.</summary>
        internal virtual void TintMore(ScottPlot.Color ink) { }

        internal void Retint(ScottPlot.LabelStyle label, ScottPlot.Color ink)
        {
            if (IsInk(label.ForeColor)) label.ForeColor = ink.WithAlpha(label.ForeColor.A);
        }

        /// <summary>Black or the last theme's text color, whatever its opacity.</summary>
        internal bool IsInk(ScottPlot.Color c)
        {
            return c.A > 0 && ((c.R == 0 && c.G == 0 && c.B == 0) || (c.R == lastInk.R && c.G == lastInk.G && c.B == lastInk.B));
        }

        private static void StyleAxis(ScottPlot.IAxis axis)
        {
            var numeric = axis.TickGenerator as ScottPlot.TickGenerators.NumericAutomatic;
            if (numeric != null && numeric.MinorTickGenerator is ScottPlot.TickGenerators.EvenlySpacedMinorTickGenerator)   // not one that was chosen, as that of a logarithmic axis
                numeric.MinorTickGenerator = new ScottPlot.TickGenerators.EvenlySpacedMinorTickGenerator(10);

            // a negative length draws the tick marks inward, into the data area
            axis.MajorTickStyle.Length = -MajorTickLength;
            // no minor tick marks: the minor positions only place the minor grid lines
            axis.MinorTickStyle.Length = 0;
            axis.MinorTickStyle.Color = ScottPlot.Colors.Transparent;

            // ScottPlot places tick labels past the tick's end: with inward ticks, move them back outside the frame
            switch (axis.Edge)
            {
                case ScottPlot.Edge.Bottom: axis.TickLabelStyle.OffsetY = MajorTickLength + 2; break;
                case ScottPlot.Edge.Top: axis.TickLabelStyle.OffsetY = -(MajorTickLength + 2); break;
                case ScottPlot.Edge.Left: axis.TickLabelStyle.OffsetX = -MajorTickLength; break;
                case ScottPlot.Edge.Right: axis.TickLabelStyle.OffsetX = MajorTickLength; break;
            }
            // a horizontal axis measures its height with the (now negative) tick length: give its label that room back
            var horizontal = axis as ScottPlot.AxisPanels.AxisBase;
            if (horizontal != null && (axis.Edge == ScottPlot.Edge.Bottom || axis.Edge == ScottPlot.Edge.Top))
            {
                ScottPlot.PixelPadding padding = horizontal.PaddingBetweenTickAndAxisLabels;
                if (axis.Edge == ScottPlot.Edge.Bottom) padding.Top += 2 * MajorTickLength + 2;
                else padding.Bottom += 2 * MajorTickLength + 2;
                horizontal.PaddingBetweenTickAndAxisLabels = padding;
            }
        }

        /// <summary>The ScottPlot plot that holds this axes' content: add plottables, set labels and limits on it.</summary>
        public ScottPlot.Plot Plot { get; private set; }

        /// <inheritdoc/>
        public override CoordinateSystem CoordinateSystem { get { return CoordinateSystem.Cartesian2D; } }

        internal override long ViewStamp
        {
            get
            {
                long s = 17;
                foreach (ScottPlot.IAxis axis in Plot.Axes.GetAxes()) s = Stamp(Stamp(s, axis.Min), axis.Max);
                return s;
            }
        }

        /// <summary>The axes whose X limits this one shares (null if none): see <see cref="ShareX"/>.</summary>
        public AxesLink<Axes2D> SharedX { get; private set; }

        /// <summary>The axes whose Y limits this one shares (null if none): see <see cref="ShareY"/>.</summary>
        public AxesLink<Axes2D> SharedY { get; private set; }

        /// <summary>
        /// Shares the X limits with <paramref name="other"/> (and the axes either already shares with), like
        /// matplotlib's <c>sharex</c>: they start from the range of all their data, and panning or zooming one moves all.
        /// </summary>
        public void ShareX(Axes2D other)
        {
            AxesLink<Axes2D> link = AxesLink<Axes2D>.Merge(SharedX, other.SharedX, this, other);
            foreach (Axes2D m in link.Members) m.SharedX = link;
        }

        /// <summary>Shares the Y limits with <paramref name="other"/>, like matplotlib's <c>sharey</c>.</summary>
        public void ShareY(Axes2D other)
        {
            AxesLink<Axes2D> link = AxesLink<Axes2D>.Merge(SharedY, other.SharedY, this, other);
            foreach (Axes2D m in link.Members) m.SharedY = link;
        }

        // a shared group starts from the range of all its members' data
        private static void InitializeLink(AxesLink<Axes2D> link, bool x)
        {
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (Axes2D m in link.Members)
            {
                m.Plot.Axes.AutoScale();
                ScottPlot.IAxis axis = x ? (ScottPlot.IAxis)m.Plot.Axes.Bottom : m.Plot.Axes.Left;
                min = System.Math.Min(min, axis.Min);
                max = System.Math.Max(max, axis.Max);
            }
            if (min < max) CopyLimits(link, null, x, min, max);
            link.Initialized = true;
        }

        private static void CopyLimits(AxesLink<Axes2D> link, Axes2D except, bool x, double min, double max)
        {
            foreach (Axes2D m in link.Members)
            {
                if (m == except) continue;
                ScottPlot.IAxis axis = x ? (ScottPlot.IAxis)m.Plot.Axes.Bottom : m.Plot.Axes.Left;
                axis.Min = min;
                axis.Max = max;
            }
        }

        // after this axes moved its view: the axes that share its limits follow
        private void PushLimits()
        {
            if (SharedX != null) CopyLimits(SharedX, this, true, Plot.Axes.Bottom.Min, Plot.Axes.Bottom.Max);
            if (SharedY != null) CopyLimits(SharedY, this, false, Plot.Axes.Left.Min, Plot.Axes.Left.Max);
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            StyleAxes();
            if (SharedX != null && !SharedX.Initialized) InitializeLink(SharedX, true);
            if (SharedY != null && !SharedY.Initialized) InitializeLink(SharedY, false);
            canvas.Save();
            Plot.Render(canvas, new ScottPlot.PixelRect(rect.Left, rect.Right, rect.Bottom, rect.Top));
            canvas.Restore();
        }

        // ScottPlot maps pixels to coordinates with its last render: lay the plot out (without drawing) if it has none
        private static bool Close(float a, float b) { return System.Math.Abs(a - b) < 0.5f; }

        // pixel conversions need a layout at the current rectangle: compute one (without drawing) if the last render was elsewhere
        /// <summary>The data area if the axes were laid out in <paramref name="rect"/> (laid out without drawing when needed).</summary>
        internal PixelRect DataAreaIn(PixelRect rect)
        {
            if (rect.Width < 1 || rect.Height < 1) return rect;
            var last = Plot.RenderManager.LastRender;
            if (!(last.Count > 0 && Close(last.FigureRect.Left, rect.Left) && Close(last.FigureRect.Top, rect.Top)
                  && Close(last.FigureRect.Right, rect.Right) && Close(last.FigureRect.Bottom, rect.Bottom)))
                using (var canvas = new SKNoDrawCanvas((int)rect.Right + 1, (int)rect.Bottom + 1))
                    Render(canvas, rect, new SkiaRenderOptions());
            ScottPlot.PixelRect d = Plot.RenderManager.LastRender.DataRect;
            return new PixelRect(d.Left, d.Right, d.Bottom, d.Top);
        }

        internal void EnsureLaidOut()
        {
            if (LastRect.Width < 1 || LastRect.Height < 1) return;
            var last = Plot.RenderManager.LastRender;
            if (last.Count > 0 && Close(last.FigureRect.Left, LastRect.Left) && Close(last.FigureRect.Top, LastRect.Top)
                && Close(last.FigureRect.Right, LastRect.Right) && Close(last.FigureRect.Bottom, LastRect.Bottom)) return;
            using (var canvas = new SKNoDrawCanvas((int)LastRect.Right + 1, (int)LastRect.Bottom + 1))
                Render(canvas, LastRect, new SkiaRenderOptions());
        }

        /// <inheritdoc/>
        public void Pan(float dx, float dy)
        {
            EnsureLaidOut();
            if (Plot.Axes.GetAxes().Any(AxisScale.IsLogarithmic))
            {
                ScottPlot.PixelRect data = Plot.RenderManager.LastRender.DataRect;
                foreach (ScottPlot.IXAxis x in Plot.Axes.GetXAxes()) AxisScale.Move(x, x.GetCoordinate(data.Left, data), x.GetCoordinate(data.Left + dx, data));
                foreach (ScottPlot.IYAxis y in Plot.Axes.GetYAxes()) AxisScale.Move(y, y.GetCoordinate(data.Top, data), y.GetCoordinate(data.Top + dy, data));
            }
            // ScottPlot moves the limits, the opposite way to the content, and its Y axis points up
            else Plot.Axes.Pan(new ScottPlot.PixelOffset(-dx, dy));
            PushLimits();
        }

        /// <summary>
        /// Pans a drag that began at <paramref name="start"/>: begun on an axis (its tick labels or its label), only that
        /// axis moves, along its own direction; begun anywhere else, every axis does, as <see cref="Pan(float, float)"/>.
        /// </summary>
        public void Pan(float dx, float dy, Pixel start)
        {
            EnsureLaidOut();
            AxesPartHit part = PartAt(start);
            if (!part.IsAxis || part.Axis == null) { Pan(dx, dy); return; }
            ScottPlot.IAxis axis = part.Axis;
            ScottPlot.PixelRect data = Plot.RenderManager.LastRender.DataRect;
            bool horizontal = axis.Edge == ScottPlot.Edge.Bottom || axis.Edge == ScottPlot.Edge.Top;
            float from = horizontal ? start.X : start.Y, to = from + (horizontal ? dx : dy);
            AxisScale.Move(axis, axis.GetCoordinate(from, data), axis.GetCoordinate(to, data));
            PushLimits();
        }

        /// <inheritdoc/>
        public void Zoom(double factor, Pixel center)
        {
            EnsureLaidOut();
            // over an axis (its tick labels or its label), only that axis zooms
            AxesPartHit part = PartAt(center);
            if (part.IsAxis && part.Axis != null && factor > 0)
            {
                ScottPlot.IAxis axis = part.Axis;
                ScottPlot.PixelRect data = Plot.RenderManager.LastRender.DataRect;
                bool horizontal = axis.Edge == ScottPlot.Edge.Bottom || axis.Edge == ScottPlot.Edge.Top;
                AxisScale.Zoom(axis, factor, axis.GetCoordinate(horizontal ? center.X : center.Y, data));
            }
            else if (factor > 0 && Plot.Axes.GetAxes().Any(AxisScale.IsLogarithmic))
            {
                ScottPlot.PixelRect data = Plot.RenderManager.LastRender.DataRect;
                foreach (ScottPlot.IXAxis x in Plot.Axes.GetXAxes()) AxisScale.Zoom(x, factor, x.GetCoordinate(center.X, data));
                foreach (ScottPlot.IYAxis y in Plot.Axes.GetYAxes()) AxisScale.Zoom(y, factor, y.GetCoordinate(center.Y, data));
            }
            else Plot.Axes.Zoom(center, factor, factor);
            PushLimits();
        }

        /// <inheritdoc/>
        public override AxesPartHit PartAt(Pixel pixel)
        {
            PixelRect r = LastRect;
            if (!r.Contains(pixel)) return new AxesPartHit(this, AxesPart.None);
            EnsureLaidOut();
            ScottPlot.PixelRect d = Plot.RenderManager.LastRender.DataRect;
            if (pixel.X >= d.Left && pixel.X <= d.Right && pixel.Y >= d.Top && pixel.Y <= d.Bottom)
                return new AxesPartHit(this, AxesPart.DataArea);
            ScottPlot.IAxis axis = null;
            try { axis = Plot.GetAxis(pixel); } catch (Exception) { }
            if (axis != null)
            {
                // the label is the outer band of the axis, as thick as its text
                string label = axis.Label != null ? axis.Label.Text : null;
                float band = string.IsNullOrEmpty(label) ? 0 : axis.Label.FontSize + 8;
                float outer;
                switch (axis.Edge)
                {
                    case ScottPlot.Edge.Left: outer = pixel.X - r.Left; break;
                    case ScottPlot.Edge.Right: outer = r.Right - pixel.X; break;
                    case ScottPlot.Edge.Top: outer = pixel.Y - r.Top; break;
                    default: outer = r.Bottom - pixel.Y; break;
                }
                bool sharedEdge = Plot.Axes.GetAxes(axis.Edge).Count() > 1;
                return new AxesPartHit(this, band > 0 && outer <= band && !sharedEdge ? AxesPart.AxisLabel : AxesPart.TickLabels, axis);
            }
            if (pixel.Y < d.Top && pixel.X >= d.Left && pixel.X <= d.Right) return new AxesPartHit(this, AxesPart.Title);
            return new AxesPartHit(this, AxesPart.Margin);
        }

        /// <summary>
        /// Keeps the grid lines of the left and right Y axes on the same lines, as MATLAB's <c>plotyy</c>: when the axes
        /// scale themselves to their data, both get nice limits with the same number of intervals (3 to 10), each a nice
        /// step (1, 2, 2.5 or 5 × a power of ten), chosen to waste the least room; a zoom to a rectangle aligns them again
        /// around what it shows. The minor grid stays, between the aligned lines. Off by default.
        /// </summary>
        public bool AlignYAxes
        {
            get { return Plot.Axes.AutoScaler is AlignedAutoScaler; }
            set
            {
                bool aligned = AlignYAxes;
                if (value && !aligned) Plot.Axes.AutoScaler = new AlignedAutoScaler(Plot.Axes.AutoScaler);
                else if (!value && aligned)
                {
                    var scaler = (AlignedAutoScaler)Plot.Axes.AutoScaler;
                    Plot.Axes.AutoScaler = scaler.Inner;
                    scaler.Release(Plot);
                }
                Invalidate();
            }
        }

        /// <inheritdoc/>
        public void ZoomTo(PixelRect rectangle)
        {
            EnsureLaidOut();
            // every axis shows what the rectangle covers on it (a right Y axis too)
            foreach (ScottPlot.IXAxis x in Plot.Axes.GetXAxes())
            {
                ScottPlot.Coordinates a = Plot.GetCoordinates(rectangle.Left, rectangle.Bottom, x, Plot.Axes.Left);
                ScottPlot.Coordinates b = Plot.GetCoordinates(rectangle.Right, rectangle.Top, x, Plot.Axes.Left);
                x.Min = a.X;
                x.Max = b.X;
            }
            foreach (ScottPlot.IYAxis y in Plot.Axes.GetYAxes())
            {
                ScottPlot.Coordinates a = Plot.GetCoordinates(rectangle.Left, rectangle.Bottom, Plot.Axes.Bottom, y);
                ScottPlot.Coordinates b = Plot.GetCoordinates(rectangle.Right, rectangle.Top, Plot.Axes.Bottom, y);
                y.Min = a.Y;
                y.Max = b.Y;
            }
            // aligned Y axes stay aligned: nice limits around what was chosen, the same number of intervals
            var aligned = Plot.Axes.AutoScaler as AlignedAutoScaler;
            if (aligned != null) aligned.AlignLimits(Plot);
            PushLimits();
        }

        /// <summary>
        /// Adds a plottable (any ScottPlot plottable, or an AtlasPlot one such as <see cref="Plottables.Scatter2D"/>)
        /// and returns it. Plottables that implement the AtlasPlot capabilities (<see cref="ISelectable"/>,
        /// <see cref="ISelectableRegion"/>, <see cref="IHighlightable"/>) take part in selection and highlighting.
        /// </summary>
        public T Add<T>(T plottable) where T : ScottPlot.IPlottable
        {
            lock (Plot.Sync) Plot.Add.Plottable(plottable);   // a frame may be being drawn on another thread
            return plottable;
        }

        /// <summary>
        /// The same as <c>axes.Plot.Add.Scatter2D(xs, ys)</c> (<see cref="PlottableAdderExtensions.Scatter2D(ScottPlot.PlottableAdder, double[], double[])"/>), the way every other plottable is added.
        /// </summary>
        [Obsolete("Use axes.Plot.Add.Scatter2D(xs, ys), as for every other plottable.")]
        public Plottables.Scatter2D AddScatter2D(double[] xs, double[] ys)
        {
            return Plot.Add.Scatter2D(xs, ys);
        }

        /// <summary>The figure pixel where the data point (<paramref name="x"/>, <paramref name="y"/>) is drawn.</summary>
        public Pixel GetPixel(double x, double y)
        {
            EnsureLaidOut();
            ScottPlot.Pixel p = Plot.GetPixel(new ScottPlot.Coordinates(x, y));
            return new Pixel(p.X, p.Y);
        }

        /// <summary>The data coordinates under the figure pixel <paramref name="pixel"/>.</summary>
        public ScottPlot.Coordinates GetCoordinates(Pixel pixel)
        {
            EnsureLaidOut();
            return Plot.GetCoordinates(pixel);
        }

        /// <summary>
        /// The shapes of the axes (lines, rectangles, ellipses, text boxes...) and their editing with the mouse, as in
        /// PowerPoint. Made on first use, over the axes in the figure (so tools that read every property, such as a
        /// property grid, are told to leave it alone).
        /// </summary>
        [System.ComponentModel.Browsable(false)]
        public Shapes.ShapeLayer Shapes
        {
            get
            {
                if (shapes == null)
                {
                    var layer = new Shapes.ShapeLayer(this);
                    shapes = AddHosted(layer, layer.Placement);
                }
                return shapes;
            }
        }

        private Shapes.ShapeLayer shapes;

        /// <summary>Distance, in pixels, within which a click or the mouse reaches a point.</summary>
        public float HitTolerance { get { return hitTolerance; } set { SetProperty(ref hitTolerance, value); } }
        private float hitTolerance = 8;

        // topmost first: the last plottable added is drawn on top, so it gets the mouse first
        private System.Collections.Generic.IEnumerable<T> Capable<T>() where T : class
        {
            return Plot.GetPlottables().Reverse().OfType<T>().Where(p => ((ScottPlot.IPlottable)p).IsVisible);
        }

        private static bool Takes(object plottable, HitTestPurpose purpose)
        {
            switch (purpose)
            {
                case HitTestPurpose.Select: return plottable is ISelectable;
                case HitTestPurpose.Drag: return plottable is IDraggable;
                case HitTestPurpose.Highlight: return plottable is IHighlightable;
                case HitTestPurpose.Click: return plottable is IClickable;
                case HitTestPurpose.Hover: return plottable is IHoverable;
                default: return true;
            }
        }

        /// <inheritdoc/>
        public override HitTestResult HitTest(Pixel pixel, HitTestPurpose purpose = HitTestPurpose.Any)
        {
            if (float.IsNaN(pixel.X) || !LastRect.Contains(pixel)) return null;
            EnsureLaidOut();
            HitTestResult best = null;
            foreach (IHitTestable p in Capable<IHitTestable>())
            {
                if (!Takes(p, purpose)) continue;
                HitTestResult hit = p.HitTest(pixel, HitTolerance);
                if (hit != null && hit.IsBetterThan(best)) best = hit;   // nearest; on a tie the topmost, seen first
            }
            if (best != null) best.Pixel = pixel;
            return best;
        }

        /// <inheritdoc/>
        public override void Select(HitTestResult hit, bool add)
        {
            var target = hit == null ? null : hit.Plottable as ISelectable;
            if (!add) foreach (ISelectable s in Capable<ISelectable>()) if (s != target) s.ClearSelection();
            if (target != null) target.Select(hit, add);
        }

        /// <inheritdoc/>
        public override void ClearSelection()
        {
            foreach (ISelectable s in Capable<ISelectable>()) s.ClearSelection();
        }

        /// <inheritdoc/>
        public override void SelectRegion(PixelRect rectangle, bool deselect)
        {
            EnsureLaidOut();
            foreach (ISelectableRegion s in Capable<ISelectableRegion>()) s.SelectRegion(rectangle, deselect);
        }

        /// <inheritdoc/>
        public override void PreviewSelectRegion(PixelRect rectangle, bool deselect)
        {
            EnsureLaidOut();
            foreach (ISelectionPreview s in Capable<ISelectionPreview>()) s.PreviewRegion(rectangle, deselect);
        }

        /// <inheritdoc/>
        public override void EndSelectionPreview()
        {
            foreach (ISelectionPreview s in Capable<ISelectionPreview>()) s.EndPreview();
        }

        private IDraggable dragged;

        /// <inheritdoc/>
        public override bool BeginDrag(HitTestResult hit)
        {
            dragged = null;
            var d = hit == null ? null : hit.Plottable as IDraggable;
            if (d == null || !d.BeginDrag(hit)) return false;
            dragged = d;
            return true;
        }

        /// <inheritdoc/>
        public override void DragTo(Pixel pixel)
        {
            if (dragged != null) dragged.DragTo(pixel);
        }

        /// <inheritdoc/>
        public override void EndDrag()
        {
            if (dragged != null) dragged.EndDrag();
            dragged = null;
        }

        /// <inheritdoc/>
        public override bool Hover(HitTestResult hit)
        {
            bool changed = false;
            foreach (IHighlightable h in Capable<IHighlightable>())
            {
                HitTestResult mine = hit != null && hit.Plottable == h ? hit : null;
                if (!SameItem(h.Highlight, mine)) changed = true;
                h.Highlight = mine;
            }
            return changed;
        }

        private static bool SameItem(HitTestResult a, HitTestResult b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Plottable == b.Plottable && a.Index == b.Index && a.Kind == b.Kind && Equals(a.Tag, b.Tag);
        }

        /// <inheritdoc/>
        public void AutoScale()
        {
            FollowScales();
            Plot.Axes.AutoScale();
            if (SharedX != null) InitializeLink(SharedX, true);
            if (SharedY != null) InitializeLink(SharedY, false);
        }

        /// <summary>
        /// Autoscales from <paramref name="pixel"/> (a middle click, the A key): over an axis (its tick labels or its
        /// label), that axis only fits its data; anywhere else, every axis does, as <see cref="AutoScale()"/>.
        /// </summary>
        public void AutoScale(Pixel pixel)
        {
            EnsureLaidOut();
            AxesPartHit part = PartAt(pixel);
            if (!part.IsAxis || part.Axis == null) { AutoScale(); return; }
            FollowScales();
            var x = part.Axis as ScottPlot.IXAxis;
            var y = part.Axis as ScottPlot.IYAxis;
            if (x != null) Plot.Axes.AutoScaleX(x);
            else if (y != null) Plot.Axes.AutoScaleY(y);
            PushLimits();
        }
    }
}
