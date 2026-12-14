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
                if (ranges.TryGetValue(axis, out r) && r.IsReal()) axis.Range = r.WithMargin(Margin);
                else if (!axis.Range.IsReal()) axis.Range = EmptyRange;
            }
        }

        private static void Accumulate(Dictionary<IAxis3D, CoordinateRange> ranges, IAxis3D axis, CoordinateRange range)
        {
            if (axis == null || !range.IsReal()) return;
            CoordinateRange existing;
            ranges[axis] = ranges.TryGetValue(axis, out existing) ? existing.Union(range) : range;
        }
    }
}
