using System.Collections.Generic;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using Colormap = ScottPlot.Colormap;
using LineStyle = ScottPlot.LineStyle;
using MarkerStyle = ScottPlot.MarkerStyle;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Plottables that draw something after the axes panels, in screen space and without depth testing
    /// (like ScottPlot's IRenderLast). Called by the RenderPlottablesLast action.
    /// </summary>
    public interface IRenderLast
    {
        /// <summary>Draws in screen space, after everything else.</summary>
        void RenderLast(RenderPack rp);
    }

    /// <summary>
    /// Objects that "compile" their geometry into GPU buffers (the modern equivalent of display lists).
    /// The PrepareGpuResources action calls <see cref="Prepare"/> for visible plottables that are not prepared,
    /// before anything is drawn; afterwards Render only binds buffers and sets uniforms, so camera
    /// changes (pan, rotate, zoom) cost no CPU geometry work. Call the object's Invalidate method
    /// after changing its data so it is prepared again on the next frame.
    /// </summary>
    public interface IPreparable
    {
        /// <summary>True once the geometry is built and not invalidated since.</summary>
        bool IsPrepared { get; }

        /// <summary>Builds the geometry (and GPU buffers, on GPU backends) for the next renders.</summary>
        void Prepare(RenderPack rp);
    }

    /// <summary>
    /// Part of the axis box drawn by the RenderPanels action (like ScottPlot's IPanel). Axes implement it.
    /// </summary>
    public interface IPanel3D
    {
        /// <summary>False to hide the panel.</summary>
        bool IsVisible { get; set; }

        /// <summary>Draws the panel for the given axes, whose scene is already set.</summary>
        void Render(RenderPack rp, IAxes3D axes, AxesLayout3D layout);
    }

    /// <summary>Back panes and grid lines (like ScottPlot's IGrid).</summary>
    public interface IGrid3D
    {
        /// <summary>False to hide the grid.</summary>
        bool IsVisible { get; set; }

        /// <summary>If true it is drawn by RenderGridsBelowPlottables, otherwise by RenderGridsAbovePlottables.</summary>
        bool IsBeneathPlottables { get; set; }

        /// <summary>Draws the grid.</summary>
        void Render(RenderPack rp);
    }

    /// <summary>
    /// Plottables that adjust axis limits at render time, before ticks are calculated (like ScottPlot's
    /// IManagesAxisLimits; e.g. streaming data that keeps the latest window in view).
    /// </summary>
    public interface IManagesAxisLimits
    {
        /// <summary>Sets the axis limits of <paramref name="plot"/> for this frame.</summary>
        void UpdateAxisLimits(Plot plot);
    }

    /// <summary>A rule applied to the axes just before each render (like ScottPlot's IAxisRule).</summary>
    public interface IAxisRule
    {
        /// <summary>Applies the rule to the axes of the frame being rendered.</summary>
        void Apply(RenderPack rp);
    }

    /// <summary>Decides new axis limits when auto-scaling (like ScottPlot's IAutoScaler).</summary>
    public interface IAutoScaler
    {
        /// <summary>Fits <paramref name="axes"/> to <paramref name="plottables"/>. If <paramref name="onlyUnset"/>, axes with a real range are kept.</summary>
        void AutoScale(IEnumerable<IPlottable3D> plottables, IEnumerable<IAxis3D> axes, bool onlyUnset);
    }

    /// <summary>What the built-in plottables emphasize when hovered (see <c>Plottable3DBase.HighlightTarget</c>).</summary>
    public enum HighlightTarget
    {
        /// <summary>The element under the cursor (face, vertex, point).</summary>
        Element,

        /// <summary>The whole plottable.</summary>
        Plottable,
    }

    /// <summary>A plottable with a legend entry.</summary>
    public interface IHasLegendText
    {
        /// <summary>The legend text (empty: not in the legend).</summary>
        string LegendText { get; set; }
    }

    /// <summary>A plottable drawn with a line.</summary>
    public interface IHasLine
    {
        /// <summary>The line's style.</summary>
        LineStyle LineStyle { get; }
        /// <summary>Line width, in pixels (a shortcut to <see cref="LineStyle"/>).</summary>
        float LineWidth { get; set; }
        /// <summary>Line color (a shortcut to <see cref="LineStyle"/>).</summary>
        Color LineColor { get; set; }
    }

    /// <summary>A plottable drawn with markers.</summary>
    public interface IHasMarker
    {
        /// <summary>The markers' style.</summary>
        MarkerStyle MarkerStyle { get; }
        /// <summary>Marker size, in pixels (a shortcut to <see cref="MarkerStyle"/>).</summary>
        float MarkerSize { get; set; }
        /// <summary>Marker color (a shortcut to <see cref="MarkerStyle"/>).</summary>
        Color MarkerColor { get; set; }
    }

    /// <summary>A plottable colored by a colormap.</summary>
    public interface IHasColormap
    {
        /// <summary>The colormap.</summary>
        IColormap Colormap { get; set; }
    }

    /// <summary>
    /// A plottable that hides what is behind it (opaque surfaces). Hit tests ignore elements an occluder covers, so
    /// a vertex behind a face can't be picked through it.
    /// </summary>
    public interface IOccluder
    {
        /// <summary>NDC depth (smaller = nearer) of the nearest opaque face at <paramref name="pixel"/>, if any.</summary>
        bool TryGetFrontDepth(Pixel pixel, out double depth);
    }

    /// <summary>Answers whether a point (pixel + NDC depth) is hidden by an <see cref="IOccluder"/>. Implemented by <see cref="Plot"/>.</summary>
    public interface IOcclusionQuery
    {
        /// <summary>True if something opaque is in front of the point at <paramref name="pixel"/> and NDC <paramref name="depth"/>.</summary>
        bool IsOccluded(Pixel pixel, double depth);
    }

    /// <summary>
    /// Plottables whose colors come from a colormap over a data range (like ScottPlot's IHasColorAxis);
    /// a <c>Colorbar</c> displays them.
    /// </summary>
    public interface IHasColorAxis
    {
        /// <summary>The colormap.</summary>
        IColormap Colormap { get; set; }

        /// <summary>Data range mapped onto the colormap (0 → first color, 1 → last color).</summary>
        CoordinateRange GetColorRange();
    }

    /// <summary>
    /// Plottables drawn beside the axes (colorbars...) that need room at the canvas edges. Their padding is added to
    /// <c>AxisManager3D.PlotAreaPadding</c> when the plot area is computed.
    /// </summary>
    public interface IReservesPlotArea
    {
        /// <summary>Space the plottable needs at each edge of the canvas, in pixels.</summary>
        Padding RequiredPadding { get; }
    }
}
