using System.Collections.Generic;
using CoordinateRange = ScottPlot.CoordinateRange;

namespace AtlasPlot.Plot3D
{
    /// <summary>Fits axes to the data and pads them by a fraction of their span (like ScottPlot's FractionalAutoScaler).</summary>
    public class FractionalAutoScaler3D : IAutoScaler
    {
        /// <summary>An auto-scaler adding <paramref name="margin"/> (a fraction of the data span) on each side.</summary>
        public FractionalAutoScaler3D(double margin = 0.05)
        {
            Margin = margin;
        }

        /// <summary>Margin on each side, as a fraction of the data span.</summary>
        public double Margin { get; set; }

        /// <summary>Range given to axes that no visible plottable uses.</summary>
        public CoordinateRange EmptyRange { get; set; } = new CoordinateRange(-1, 1);

        /// <inheritdoc/>
        public void AutoScale(IEnumerable<IPlottable3D> plottables, IEnumerable<IAxis3D> axes, bool onlyUnset)
        {
            var ranges = new Dictionary<IAxis3D, CoordinateRange>();

            foreach (var p in plottables)
            {
                if (!p.IsVisible || p.Axes == null) continue;
                AxisLimits3D l = p.GetAxisLimits();
                Accumulate(ranges, p.Axes.XAxis, l.XRange);
                Accumulate(ranges, p.Axes.YAxis, l.YRange);
                Accumulate(ranges, p.Axes.ZAxis, l.ZRange);
            }

            foreach (var axis in axes)
            {
                if (onlyUnset && axis.Range.IsReal()) continue;
                CoordinateRange r;
                if (ranges.TryGetValue(axis, out r) && r.IsReal()) axis.Range = Pad(axis, r);
                else if (!axis.Range.IsReal()) axis.Range = axis.Scale == AxisScaleType.Log10 && !(EmptyRange.Min > 0) ? new CoordinateRange(1, 10) : EmptyRange;
            }
        }

        // the margin is a part of the axis as drawn: of its decades on a logarithmic axis
        private CoordinateRange Pad(IAxis3D axis, CoordinateRange r)
        {
            if (axis.Scale == AxisScaleType.Linear) return r.WithMargin(Margin);
            double min = System.Math.Log10(r.Min), max = System.Math.Log10(r.Max);
            CoordinateRange decades = max > min ? new CoordinateRange(min, max).WithMargin(Margin) : new CoordinateRange(min - 0.5, max + 0.5);
            return new CoordinateRange(System.Math.Pow(10, decades.Min), System.Math.Pow(10, decades.Max));
        }

        private static void Accumulate(Dictionary<IAxis3D, CoordinateRange> ranges, IAxis3D axis, CoordinateRange range)
        {
            if (axis == null || !range.IsReal()) return;
            if (axis.Scale == AxisScaleType.Log10)
            {
                // a plottable that does not leave out what a logarithmic axis cannot show: three decades of it
                if (!(range.Max > 0)) return;
                if (!(range.Min > 0)) range = new CoordinateRange(range.Max / 1000, range.Max);
            }
            CoordinateRange existing;
            ranges[axis] = ranges.TryGetValue(axis, out existing) ? existing.Union(range) : range;
        }
    }
}
