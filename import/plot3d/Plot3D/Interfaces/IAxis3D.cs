namespace Plot3D
{
    public enum AxisDimension { X, Y, Z }

    /// <summary>
    /// One data axis: its range, title and ticks (like ScottPlot's IAxis). Axes are pure state; the
    /// axis box is drawn by render actions, and plottables refer to their axes through <see cref="IAxes3D"/>.
    /// </summary>
    public interface IAxis3D : IPanel3D
    {
        AxisDimension Dimension { get; }

        /// <summary>Visible range in data units. <see cref="CoordinateRange.NotSet"/> until auto-scaled or set.</summary>
        CoordinateRange Range { get; set; }

        double Min { get; set; }
        double Max { get; set; }

        /// <summary>Axis title.</summary>
        LabelStyle Label { get; }

        LabelStyle TickLabelStyle { get; }

        ITickGenerator TickGenerator { get; set; }

        /// <summary>Style of the axis line along the box edge.</summary>
        LineStyle FrameLineStyle { get; }

        /// <summary>Distance in pixels between the axis line and the tick labels.</summary>
        float TickLabelOffset { get; set; }

        /// <summary>Distance in pixels between the axis line and the title.</summary>
        float LabelOffset { get; set; }

        /// <summary>Recomputes <see cref="ITickGenerator.Ticks"/> for the current range.</summary>
        void RegenerateTicks();
    }
}
