using CoordinateRange = ScottPlot.CoordinateRange;
using LineStyle = ScottPlot.LineStyle;
using LabelStyle = ScottPlot.LabelStyle;

namespace AtlasPlot.Plot3D
{
    /// <summary>Which of the three axes.</summary>
    public enum AxisDimension
    {
        /// <summary>The X axis.</summary>
        X,

        /// <summary>The Y axis.</summary>
        Y,

        /// <summary>The Z axis.</summary>
        Z,
    }

    /// <summary>Where tick marks point relative to the axis box (MATLAB TickDir).</summary>
    public enum TickDirection
    {
        /// <summary>Into the box.</summary>
        In,

        /// <summary>Away from the box (MATLAB's default in 3-D).</summary>
        Out,

        /// <summary>Across the axis line, both ways.</summary>
        Both,

        /// <summary>No tick marks (labels are still drawn).</summary>
        None,
    }

    /// <summary>How an axis spreads its values.</summary>
    public enum AxisScaleType
    {
        /// <summary>Equal steps are equally long.</summary>
        Linear,

        /// <summary>Equal ratios are equally long: each power of ten takes the same room. Values of zero or less are not drawn.</summary>
        Log10,
    }

    /// <summary>
    /// One data axis: its range, title and ticks (like ScottPlot's IAxis). Axes are pure state plus their own
    /// drawing as panels; plottables refer to them through <see cref="IAxes3D"/>.
    /// </summary>
    public interface IAxis3D : IPanel3D
    {
        /// <summary>Which axis this is.</summary>
        AxisDimension Dimension { get; }

        /// <summary>Visible range in data units. <see cref="CoordinateRange.NoLimits"/> until auto-scaled or set.</summary>
        CoordinateRange Range { get; set; }

        /// <summary>
        /// Linear (the default) or logarithmic. Changing it swaps the default tick generator for the one of the new scale
        /// (a generator of your own stays).
        /// </summary>
        AxisScaleType Scale { get; set; }

        /// <summary>
        /// The position of <paramref name="value"/> in the units meshes are built in: the value, or its base 10 logarithm on
        /// a logarithmic axis, less an origin near the limits when they are far from zero (dates, map coordinates), so that
        /// single precision is enough. NaN where the axis has no such value. See <see cref="IAxes3D.ToMesh"/>.
        /// </summary>
        double ToMesh(double value);

        /// <summary>The value at <paramref name="position"/>: the opposite of <see cref="ToMesh"/>.</summary>
        double FromMesh(double position);

        /// <summary>Lower limit, in data units.</summary>
        double Min { get; set; }
        /// <summary>Upper limit, in data units.</summary>
        double Max { get; set; }

        /// <summary>Axis title.</summary>
        LabelStyle Label { get; }

        /// <summary>Style of the tick labels.</summary>
        LabelStyle TickLabelStyle { get; }

        /// <summary>Where the ticks go and what they say.</summary>
        ITickGenerator TickGenerator { get; set; }

        /// <summary>Style of the axis line along the box edge (also used by the tick marks).</summary>
        LineStyle FrameLineStyle { get; }

        /// <summary>Direction of the tick marks (MATLAB TickDir; default Out).</summary>
        TickDirection TickDirection { get; set; }

        /// <summary>
        /// Major tick length as a fraction of the longest projected axis line (MATLAB TickLength; 0.025 in 3-D).
        /// </summary>
        float TickLength { get; set; }

        /// <summary>Draws minor tick marks (MATLAB XMinorTick).</summary>
        bool ShowMinorTicks { get; set; }

        /// <summary>Minor tick length relative to the major tick length.</summary>
        float MinorTickLengthRatio { get; set; }

        /// <summary>Gap in pixels between the end of the tick marks and the tick labels.</summary>
        float TickLabelPadding { get; set; }

        /// <summary>Gap in pixels between the tick labels and the axis title.</summary>
        float LabelPadding { get; set; }

        /// <summary>Recomputes <see cref="ITickGenerator.Ticks"/> for the current range.</summary>
        void RegenerateTicks();
    }
}
