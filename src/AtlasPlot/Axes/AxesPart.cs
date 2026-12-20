namespace AtlasPlot
{
    /// <summary>The part of an axes under a pixel (see <see cref="Axes.PartAt"/>).</summary>
    public enum AxesPart
    {
        /// <summary>Outside the axes.</summary>
        None,
        /// <summary>The data area, where the plottables are drawn (the whole view of a 3D axes).</summary>
        DataArea,
        /// <summary>The tick labels of an axis (2D).</summary>
        TickLabels,
        /// <summary>The label (name) of an axis (2D).</summary>
        AxisLabel,
        /// <summary>The title above the data area (2D).</summary>
        Title,
        /// <summary>Inside the axes' rectangle but on none of the parts above (a margin, a corner).</summary>
        Margin,
    }

    /// <summary>What <see cref="Axes.PartAt"/> found under a pixel: the part, and for an axis, which one.</summary>
    public sealed class AxesPartHit
    {
        /// <summary>A hit on <paramref name="part"/> of <paramref name="axes"/>, on <paramref name="axis"/> (or null).</summary>
        public AxesPartHit(Axes axes, AxesPart part, ScottPlot.IAxis axis = null)
        {
            Axes = axes;
            Part = part;
            Axis = axis;
        }

        /// <summary>The axes.</summary>
        public Axes Axes { get; private set; }

        /// <summary>The part.</summary>
        public AxesPart Part { get; private set; }

        /// <summary>The axis whose tick labels or label it is (a 2D axes' left, right, bottom, top or added axis), or null.</summary>
        public ScottPlot.IAxis Axis { get; private set; }

        /// <summary>The side of the data area the axis is on (with no axis: Left).</summary>
        public ScottPlot.Edge Edge { get { return Axis != null ? Axis.Edge : ScottPlot.Edge.Left; } }

        /// <summary>True on an axis (its tick labels or its label).</summary>
        public bool IsAxis { get { return Part == AxesPart.TickLabels || Part == AxesPart.AxisLabel; } }

        /// <inheritdoc/>
        public override string ToString() { return Axis != null ? Part + " (" + Edge + ")" : Part.ToString(); }
    }
}
