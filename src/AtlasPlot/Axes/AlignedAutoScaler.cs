using System;
using System.Collections.Generic;
using System.Linq;

namespace AtlasPlot
{
    /// <summary>
    /// Scales the axes as the scaler it wraps, then gives the first two Y axes with data nice limits with the same
    /// number of intervals, so their grid lines fall on the same lines (MATLAB's <c>plotyy</c>). See
    /// <see cref="Axes2D.AlignYAxes"/>.
    /// </summary>
    internal sealed class AlignedAutoScaler : ScottPlot.IAutoScaler
    {
        private static readonly double[] NiceBases = { 1.0, 2.0, 2.5, 5.0 };
        private readonly Dictionary<ScottPlot.IYAxis, ScottPlot.ITickGenerator> replaced = new Dictionary<ScottPlot.IYAxis, ScottPlot.ITickGenerator>();

        public AlignedAutoScaler(ScottPlot.IAutoScaler inner) { Inner = inner; }

        public ScottPlot.IAutoScaler Inner { get; private set; }

        public bool InvertedX { get { return Inner.InvertedX; } set { Inner.InvertedX = value; } }

        public bool InvertedY { get { return Inner.InvertedY; } set { Inner.InvertedY = value; } }

        public int MinIntervals { get; set; } = 3;

        public int MaxIntervals { get; set; } = 10;

        // ScottPlot scales unset axes pair by pair (the first render), and all of them on AutoScale: both are aligned
        public ScottPlot.AxisLimits GetAxisLimits(ScottPlot.Plot plot, ScottPlot.IXAxis xAxis, ScottPlot.IYAxis yAxis)
        {
            ScottPlot.AxisLimits limits = Inner.GetAxisLimits(plot, xAxis, yAxis);
            ScottPlot.IYAxis first, second;
            Scale best = Align(plot.PlottableList, out first, out second);
            if (best == null || (yAxis != first && yAxis != second)) return limits;
            bool isFirst = yAxis == first;
            double min = isFirst ? best.Min1 : best.Min2, step = isFirst ? best.Step1 : best.Step2;
            SetTicks(yAxis, step);
            return new ScottPlot.AxisLimits(limits.Left, limits.Right, min, min + best.Intervals * step);
        }

        public void AutoScaleAll(IEnumerable<ScottPlot.IPlottable> plottables)
        {
            List<ScottPlot.IPlottable> list = plottables.ToList();
            Inner.AutoScaleAll(list);
            ScottPlot.IYAxis first, second;
            Scale best = Align(list, out first, out second);
            if (best == null) return;
            Apply(first, best.Min1, best.Step1, best.Intervals);
            Apply(second, best.Min2, best.Step2, best.Intervals);
        }

        /// <summary>
        /// Aligns the first two Y axes with data from the limits they show now (after a zoom to a rectangle): each gets
        /// nice limits around its range with the same number of intervals.
        /// </summary>
        public void AlignLimits(ScottPlot.Plot plot)
        {
            ScottPlot.IYAxis first, second;
            Scale best = Align(plot.PlottableList, out first, out second, true);
            if (best == null) return;
            Apply(first, best.Min1, best.Step1, best.Intervals);
            Apply(second, best.Min2, best.Step2, best.Intervals);
        }

        // the best aligned scales of the first two Y axes with data, or null: around their data, or around the limits
        // they show (shown)
        private Scale Align(IEnumerable<ScottPlot.IPlottable> list, out ScottPlot.IYAxis first, out ScottPlot.IYAxis second, bool shown = false)
        {
            first = second = null;
            // the data range of each Y axis, without the margins the inner scaler adds
            var ranges = new Dictionary<ScottPlot.IYAxis, double[]>();
            foreach (ScottPlot.IPlottable p in list)
            {
                if (!p.IsVisible || p.Axes == null || p.Axes.YAxis == null) continue;
                ScottPlot.AxisLimits limits = p.GetAxisLimits();
                if (double.IsNaN(limits.Bottom) || double.IsNaN(limits.Top) || double.IsInfinity(limits.Bottom) || double.IsInfinity(limits.Top)) continue;
                double[] r;
                if (!ranges.TryGetValue(p.Axes.YAxis, out r)) ranges[p.Axes.YAxis] = r = new[] { double.MaxValue, double.MinValue };
                r[0] = Math.Min(r[0], limits.Bottom);
                r[1] = Math.Max(r[1], limits.Top);
            }
            List<ScottPlot.IYAxis> axes = ranges.Keys.OrderBy(a => a.Edge == ScottPlot.Edge.Left ? 0 : 1).ToList();
            if (axes.Count < 2) return null;
            first = axes[0];
            second = axes[1];
            if (shown)
                return Best(Math.Min(first.Min, first.Max), Math.Max(first.Min, first.Max), Math.Min(second.Min, second.Max), Math.Max(second.Min, second.Max));
            return Best(ranges[first][0], ranges[first][1], ranges[second][0], ranges[second][1]);
        }

        private void Apply(ScottPlot.IYAxis axis, double min, double step, int intervals)
        {
            axis.Min = min;
            axis.Max = min + intervals * step;
            SetTicks(axis, step);
        }

        private void SetTicks(ScottPlot.IYAxis axis, double step)
        {
            var aligned = axis.TickGenerator as AlignedTicks;
            if (aligned != null) { aligned.Interval = step; return; }
            if (!replaced.ContainsKey(axis)) replaced[axis] = axis.TickGenerator;
            // the minor ticks the axis had (they place the minor grid lines), between the aligned major ones
            var automatic = axis.TickGenerator as ScottPlot.TickGenerators.NumericAutomatic;
            ScottPlot.IMinorTickGenerator minor = automatic != null && automatic.MinorTickGenerator != null
                ? automatic.MinorTickGenerator : new ScottPlot.TickGenerators.EvenlySpacedMinorTickGenerator(10);
            axis.TickGenerator = new AlignedTicks(step, minor);
        }

        /// <summary>Gives the axes back the tick generators they had.</summary>
        public void Release(ScottPlot.Plot plot)
        {
            foreach (KeyValuePair<ScottPlot.IYAxis, ScottPlot.ITickGenerator> entry in replaced) entry.Key.TickGenerator = entry.Value;
            replaced.Clear();
        }

        private sealed class Scale
        {
            public double Min1, Step1, Min2, Step2, Waste;
            public int Intervals;
        }

        private sealed class Candidate
        {
            public double Min, Step;
            public int Intervals;
            public double Waste;
        }

        private Scale Best(double min1, double max1, double min2, double max2)
        {
            Sanitize(ref min1, ref max1);
            Sanitize(ref min2, ref max2);
            List<Candidate> c1 = Candidates(min1, max1), c2 = Candidates(min2, max2);
            Scale best = null;
            foreach (Candidate a in c1)
                foreach (Candidate b in c2)
                {
                    if (a.Intervals != b.Intervals) continue;
                    double waste = a.Waste + b.Waste;
                    if (best == null || waste < best.Waste - 1e-12)
                        best = new Scale { Min1 = a.Min, Step1 = a.Step, Min2 = b.Min, Step2 = b.Step, Intervals = a.Intervals, Waste = waste };
                }
            return best;
        }

        // every nice step that covers [min, max] in MinIntervals to MaxIntervals intervals starting at a multiple of it
        private List<Candidate> Candidates(double min, double max)
        {
            var list = new List<Candidate>();
            double span = max - min;
            int top = (int)Math.Ceiling(Math.Log10(span)) + 1;
            for (int power = top - 3; power <= top; power++)
                foreach (double basis in NiceBases)
                {
                    double step = basis * Math.Pow(10, power);
                    double lo0 = Math.Floor(min / step + 1e-9) * step;
                    int n0 = (int)Math.Ceiling((max - lo0) / step - 1e-9);
                    if (n0 > MaxIntervals) continue;
                    // more intervals than the data needs, added below and above, so that the other axis can match
                    for (int n = Math.Max(n0, MinIntervals); n <= MaxIntervals; n++)
                    {
                        int extra = n - n0;
                        for (int below = 0; below <= extra; below++)
                        {
                            double lo = lo0 - below * step;
                            // the least room wasted, then the data most centered
                            double waste = (n * step - span) / (n * step) + 1e-6 * Math.Abs(below - extra / 2.0);
                            list.Add(new Candidate { Min = lo, Step = step, Intervals = n, Waste = waste });
                        }
                    }
                }
            return list;
        }

        private static void Sanitize(ref double min, ref double max)
        {
            if (max < min) { double t = min; min = max; max = t; }
            if (max - min < 1e-12)
            {
                double pad = Math.Abs(min) > 1e-12 ? Math.Abs(min) * 0.1 : 1;
                min -= pad;
                max += pad;
            }
        }
    }

    /// <summary>Major ticks every <see cref="Interval"/> (on its multiples), and minor ones between them.</summary>
    internal sealed class AlignedTicks : ScottPlot.ITickGenerator
    {
        private readonly ScottPlot.TickGenerators.NumericFixedInterval major;
        private readonly ScottPlot.IMinorTickGenerator minor;

        public AlignedTicks(double interval, ScottPlot.IMinorTickGenerator minor)
        {
            major = new ScottPlot.TickGenerators.NumericFixedInterval(interval);
            this.minor = minor;
        }

        public double Interval { get { return major.Interval; } set { major.Interval = value; } }

        public ScottPlot.Tick[] Ticks { get; set; } = new ScottPlot.Tick[0];

        public int MaxTickCount { get { return major.MaxTickCount; } set { major.MaxTickCount = value; } }

        public void Regenerate(ScottPlot.CoordinateRange range, ScottPlot.Edge edge, ScottPlot.PixelLength size, ScottPlot.Paint paint, ScottPlot.LabelStyle labelStyle)
        {
            major.Regenerate(range, edge, size, paint, labelStyle);
            ScottPlot.Tick[] majors = major.Ticks;
            if (minor == null || majors.Length == 0) { Ticks = majors; return; }
            double[] positions = majors.Select(t => t.Position).ToArray();
            IEnumerable<ScottPlot.Tick> minors = minor.GetMinorTicks(positions, range).Select(p => ScottPlot.Tick.Minor(p));
            Ticks = majors.Concat(minors).ToArray();
        }
    }
}
