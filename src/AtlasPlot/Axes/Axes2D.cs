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
            Plot.FigureBackground.Color = ScottPlot.Colors.Transparent;
            Plot.DataBackground.Color = ScottPlot.Colors.White;
            // ScottPlot clears the whole canvas before drawing when its background is transparent; in a figure that
            // would erase the axes drawn before this one
            Plot.RenderManager.ClearCanvasBeforeEachRender = false;
            ApplyDefaultStyle(Plot);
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

            foreach (ScottPlot.IAxis axis in new ScottPlot.IAxis[] { plot.Axes.Bottom, plot.Axes.Left })
            {
                var numeric = axis.TickGenerator as ScottPlot.TickGenerators.NumericAutomatic;
                if (numeric != null) numeric.MinorTickGenerator = new ScottPlot.TickGenerators.EvenlySpacedMinorTickGenerator(10);

                // a negative length draws the tick marks inward, into the data area
                axis.MajorTickStyle.Length = -MajorTickLength;
                // no minor tick marks: the minor positions only place the minor grid lines
                axis.MinorTickStyle.Length = 0;
                axis.MinorTickStyle.Color = ScottPlot.Colors.Transparent;
            }

            // ScottPlot places tick labels past the tick's end: with inward ticks, move them back outside the frame
            plot.Axes.Bottom.TickLabelStyle.OffsetY = MajorTickLength + 2;
            plot.Axes.Left.TickLabelStyle.OffsetX = -MajorTickLength;
            // the bottom axis measures its height with the (now negative) tick length: give the axis label that room back
            var bottom = plot.Axes.Bottom as ScottPlot.AxisPanels.AxisBase;
            if (bottom != null)
            {
                ScottPlot.PixelPadding padding = bottom.PaddingBetweenTickAndAxisLabels;
                padding.Top += 2 * MajorTickLength + 2;
                bottom.PaddingBetweenTickAndAxisLabels = padding;
            }
        }

        /// <summary>The ScottPlot plot that holds this axes' content: add plottables, set labels and limits on it.</summary>
        public ScottPlot.Plot Plot { get; private set; }

        /// <inheritdoc/>
        public override CoordinateSystem CoordinateSystem { get { return CoordinateSystem.Cartesian2D; } }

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
            // ScottPlot moves the limits, the opposite way to the content, and its Y axis points up
            Plot.Axes.Pan(new ScottPlot.PixelOffset(-dx, dy));
            PushLimits();
        }

        /// <inheritdoc/>
        public void Zoom(double factor, Pixel center)
        {
            EnsureLaidOut();
            Plot.Axes.Zoom(center, factor, factor);
            PushLimits();
        }

        /// <inheritdoc/>
        public void ZoomTo(PixelRect rectangle)
        {
            EnsureLaidOut();
            ScottPlot.Coordinates a = Plot.GetCoordinates(rectangle.Left, rectangle.Bottom);
            ScottPlot.Coordinates b = Plot.GetCoordinates(rectangle.Right, rectangle.Top);
            Plot.Axes.SetLimits(a.X, b.X, a.Y, b.Y);
            PushLimits();
        }

        /// <summary>
        /// Adds a plottable (any ScottPlot plottable, or an AtlasPlot one such as <see cref="Plottables.Scatter2D"/>)
        /// and returns it. Plottables that implement the AtlasPlot capabilities (<see cref="ISelectable"/>,
        /// <see cref="ISelectableRegion"/>, <see cref="IHighlightable"/>) take part in selection and highlighting.
        /// </summary>
        public T Add<T>(T plottable) where T : ScottPlot.IPlottable
        {
            Plot.Add.Plottable(plottable);
            return plottable;
        }

        /// <summary>
        /// Adds AtlasPlot's <see cref="Plottables.Scatter2D"/>: points (and a line) that can be selected, highlighted
        /// and dragged, which ScottPlot's own scatter cannot. Same as <c>Add(new Scatter2D(xs, ys))</c>.
        /// </summary>
        public Plottables.Scatter2D AddScatter2D(double[] xs, double[] ys)
        {
            return Add(new Plottables.Scatter2D(xs, ys));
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
        /// PowerPoint. Made on first use, over the axes in the figure.
        /// </summary>
        public Shapes.ShapeLayer Shapes
        {
            get
            {
                if (shapes == null)
                {
                    if (Figure == null) throw new InvalidOperationException("add the axes to a figure before using its shapes");
                    shapes = Figure.Add(new Shapes.ShapeLayer(this));
                }
                return shapes;
            }
        }

        private Shapes.ShapeLayer shapes;

        /// <summary>Distance, in pixels, within which a click or the mouse reaches a point.</summary>
        public float HitTolerance { get; set; } = 8;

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
            Plot.Axes.AutoScale();
            if (SharedX != null) InitializeLink(SharedX, true);
            if (SharedY != null) InitializeLink(SharedY, false);
        }
    }
}
