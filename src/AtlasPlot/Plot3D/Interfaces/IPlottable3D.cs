using System.Collections.Generic;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// A data series drawn inside the axes (like ScottPlot's IPlottable). Optional capabilities are
    /// expressed by additional interfaces: <see cref="IHitTestable3D"/>, <see cref="ISelectable3D"/>,
    /// <see cref="ITransparent"/>, <see cref="IRenderLast"/>, <see cref="IGpuResource"/>.
    /// </summary>
    public interface IPlottable3D : IRenderable3D
    {
        bool IsVisible { get; set; }

        /// <summary>
        /// The axes this plottable uses to map data units to the scene. Assigned to the plot's default
        /// axes by <see cref="PlottableAdder"/>; can point to other axes (e.g. a secondary Z axis).
        /// </summary>
        IAxes3D Axes { get; set; }

        IEnumerable<LegendItem> LegendItems { get; }

        /// <summary>Bounding box of the data, used by auto-scaling. <see cref="AxisLimits3D.NoLimits"/> if empty.</summary>
        AxisLimits3D GetAxisLimits();
    }
}
