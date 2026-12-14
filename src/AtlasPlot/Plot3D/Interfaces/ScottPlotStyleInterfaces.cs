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

}
