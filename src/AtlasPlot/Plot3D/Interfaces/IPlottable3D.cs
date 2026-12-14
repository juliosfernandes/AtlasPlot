using System.Collections.Generic;
using LegendItem = ScottPlot.LegendItem;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// A data series drawn inside the axes (like ScottPlot's IPlottable). Optional capabilities are
    /// expressed by additional interfaces: <see cref="IHitTestable"/>, <see cref="ISelectable"/>,
    /// <see cref="ITransparent"/>, <see cref="IRenderLast"/>, <see cref="IGpuResource"/>.
    /// </summary>
    public interface IPlottable3D : IRenderable3D
    {
        /// <summary>False to hide the plottable.</summary>
        bool IsVisible { get; set; }

        /// <summary>
        /// The axes this plottable uses to map data units to the scene. Assigned to the plot's default
        /// axes by <see cref="PlottableAdder"/>; can point to other axes (e.g. a secondary Z axis).
        /// </summary>
        IAxes3D Axes { get; set; }

        /// <summary>The plottable's legend entries.</summary>
        IEnumerable<LegendItem> LegendItems { get; }

        /// <summary>Bounding box of the data, used by auto-scaling. <see cref="AxisLimits3D.NoLimits"/> if empty.</summary>
        AxisLimits3D GetAxisLimits();
    }
}
