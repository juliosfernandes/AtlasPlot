namespace Plot3D
{
    /// <summary>
    /// A data series that lives in <see cref="Plot.PlottableList"/>. Optional capabilities are
    /// expressed by additional interfaces: <see cref="IHitTestable"/>, <see cref="ISelectable"/>,
    /// <see cref="ITransparent"/>, <see cref="IHasOverlay"/>, <see cref="IGpuResource"/>.
    /// </summary>
    public interface IPlottable3D : IRenderable3D
    {
        bool IsVisible { get; set; }

        /// <summary>Text for a future legend. May be null.</summary>
        string Label { get; set; }

        /// <summary>Bounding box of the data, used by auto-scaling. Return <see cref="AxisLimits3D.NoLimits"/> if empty.</summary>
        AxisLimits3D GetAxisLimits();
    }
}
