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
            SetTicks(first, second, best);
            return new ScottPlot.AxisLimits(limits.Left, limits.Right, min, min + best.Intervals * step);
        }

        public void AutoScaleAll(IEnumerable<ScottPlot.IPlottable> plottables)
        {
            List<ScottPlot.IPlottable> list = plottables.ToList();
            Inner.AutoScaleAll(list);
            ScottPlot.IYAxis first, second;
            Scale best = Align(list, out first, out second);
            if (best == null) return;
            Apply(first, second, best);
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
            Apply(first, second, best);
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

        private void Apply(ScottPlot.IYAxis first, ScottPlot.IYAxis second, Scale best)
        {
            first.Min = best.Min1;
            first.Max = best.Min1 + best.Intervals * best.Step1;
            second.Min = best.Min2;
            second.Max = best.Min2 + best.Intervals * best.Step2;
            SetTicks(first, second, best);
        }

        // both axes tick on the same lattice: the first's lines at Min1 + k Step1 fall where the second's at Min2 + k Step2 do
        private void SetTicks(ScottPlot.IYAxis first, ScottPlot.IYAxis second, Scale best)
        {
            var lattice = new AlignedLattice(best.Step1, best.Min1, best.Step2, best.Min2);
            SetTicks(first, lattice, true);
            SetTicks(second, lattice, false);
        }

        private void SetTicks(ScottPlot.IYAxis axis, AlignedLattice lattice, bool isFirst)
        {
            var aligned = axis.TickGenerator as AlignedTicks;
            if (aligned != null) { aligned.Set(lattice, isFirst); return; }
            if (!replaced.ContainsKey(axis)) replaced[axis] = axis.TickGenerator;
            // the minor ticks the axis had (they place the minor grid lines), between the aligned major ones
            var automatic = axis.TickGenerator as ScottPlot.TickGenerators.NumericAutomatic;
            ScottPlot.IMinorTickGenerator minor = automatic != null && automatic.MinorTickGenerator != null
                ? automatic.MinorTickGenerator : new ScottPlot.TickGenerators.EvenlySpacedMinorTickGenerator(10);
            var ticks = new AlignedTicks(minor);
            ticks.Set(lattice, isFirst);
            axis.TickGenerator = ticks;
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

    /// <summary>
    /// The lines two aligned axes share: the first axis's values <c>Anchor1 + k Step1</c> and the second's
    /// <c>Anchor2 + k Step2</c> fall on the same pixels for every k, through zooms and pans, which change both alike.
    /// </summary>
    internal sealed class AlignedLattice
    {
        public AlignedLattice(double step1, double anchor1, double step2, double anchor2)
        {
            Step1 = step1;
            Step2 = step2;
            // anchors on multiples of their steps (they are: the aligned limits start on one)
            Index1 = Math.Round(anchor1 / step1);
            Index2 = Math.Round(anchor2 / step2);
        }

        public double Step1 { get; }

        public double Step2 { get; }

        // the anchors as multiples of the steps: the line Index1 Step1 of the first axis is the line Index2 Step2 of the second
        public double Index1 { get; }

        public double Index2 { get; }
    }

    /// <summary>
    /// Major ticks on the lines of an <see cref="AlignedLattice"/>, as many as fit: as the axes zoom, both take the same
    /// multiple or fraction of their step (a nice one on each), so their lines stay together; on the lines where both
    /// labels are round numbers when there are such lines, else round on the first axis. Minor ticks between them.
    /// </summary>
    internal sealed class AlignedTicks : ScottPlot.ITickGenerator
    {
        private static readonly double[] Mantissas = { 1.0, 2.0, 2.5, 5.0 };
        private readonly ScottPlot.TickGenerators.NumericFixedInterval formatter = new ScottPlot.TickGenerators.NumericFixedInterval(1);
        private readonly ScottPlot.IMinorTickGenerator minor;
        private AlignedLattice lattice;
        private bool isFirst;

        public AlignedTicks(ScottPlot.IMinorTickGenerator minor) { this.minor = minor; }

        /// <summary>Pixels between two labeled lines, at least.</summary>
        public float MinimumSpacing { get; set; } = 40;

        public ScottPlot.Tick[] Ticks { get; set; } = new ScottPlot.Tick[0];

        public int MaxTickCount { get; set; } = 1000;

        public void Set(AlignedLattice lattice, bool isFirst)
        {
            this.lattice = lattice;
            this.isFirst = isFirst;
        }

        public void Regenerate(ScottPlot.CoordinateRange range, ScottPlot.Edge edge, ScottPlot.PixelLength size, ScottPlot.Paint paint, ScottPlot.LabelStyle labelStyle)
        {
            double lo = Math.Min(range.Min, range.Max), hi = Math.Max(range.Min, range.Max);
            if (lattice == null || !(hi > lo) || size.Length <= 0) { Ticks = new ScottPlot.Tick[0]; return; }
            double step = isFirst ? lattice.Step1 : lattice.Step2;
            double pixelsPerStep = size.Length * step / (hi - lo);   // the same on both axes: they are aligned
            int m, d;
            Choose(pixelsPerStep, out m, out d);

            // lines every m/d steps: units of step/d, the first axis's labels on multiples of m units
            double unit = step / d, major = unit * m;
            double first = d * lattice.Index1, own = d * (isFirst ? lattice.Index1 : lattice.Index2);
            // in units from 0 on this axis, a line is own + t for t with first + t a multiple of m
            double phase = Mod(-first, m);
            double start = Math.Ceiling((lo / unit - own - phase) / m - 1e-9) * m + phase + own;
            var majors = new List<ScottPlot.Tick>();
            for (double u = start; u * unit <= hi + 1e-9 * major && majors.Count < MaxTickCount; u += m)
            {
                double value = u * unit;
                if (Math.Abs(value) < 1e-9 * major) value = 0;
                majors.Add(ScottPlot.Tick.Major(value, formatter.LabelFormatter(value)));
            }
            if (minor == null || majors.Count == 0) { Ticks = majors.ToArray(); return; }
            double[] positions = majors.Select(t => t.Position).ToArray();
            IEnumerable<ScottPlot.Tick> minors = minor.GetMinorTicks(positions, range).Select(p => ScottPlot.Tick.Minor(p));
            Ticks = majors.Concat(minors).ToArray();
        }

        // the factor of the step: m/d with both scaled steps nice, the labeled lines at least MinimumSpacing apart;
        // lines round on both axes preferred, unless they would be much farther apart
        private void Choose(double pixelsPerStep, out int m, out int d)
        {
            int bestM = 1, bestD = 1, anyM = 0, anyD = 0;
            double best = double.MaxValue, any = double.MaxValue;
            for (int power = -6; power <= 6; power++)
                foreach (double mantissa in Mantissas)
                {
                    double f = mantissa * Math.Pow(10, power);
                    int fm, fd;
                    if (f >= 1)
                    {
                        if (Math.Abs(f - Math.Round(f)) < 1e-9) { fm = (int)Math.Round(f); fd = 1; }
                        else { fm = (int)Math.Round(2 * f); fd = 2; }
                    }
                    else { fm = 1; fd = (int)Math.Round(1 / f); if (Math.Abs(1.0 / fd - f) > 1e-9 * f) continue; }
                    double spacing = pixelsPerStep * fm / fd;
                    if (spacing < MinimumSpacing) continue;
                    if (!IsNice(lattice.Step1 * fm / fd) || !IsNice(lattice.Step2 * fm / fd)) continue;
                    // both round: the second axis's lines on multiples of its scaled step too
                    bool both = Mod(fd * (lattice.Index2 - lattice.Index1), fm) < 1e-6;
                    if (spacing < any) { any = spacing; anyM = fm; anyD = fd; }
                    if (both && spacing < best) { best = spacing; bestM = fm; bestD = fd; }
                }
            if (best < double.MaxValue && (anyM == 0 || best <= 2.5 * any)) { m = bestM; d = bestD; }
            else if (anyM != 0) { m = anyM; d = anyD; }
            else { m = bestM; d = bestD; }
        }

        private static bool IsNice(double value)
        {
            if (!(value > 0)) return false;
            double power = Math.Pow(10, Math.Floor(Math.Log10(value) + 1e-9));
            double mantissa = value / power;
            return Mantissas.Any(x => Math.Abs(mantissa - x) < 1e-6);
        }

        private static double Mod(double a, double m)
        {
            double r = a - Math.Floor(a / m) * m;
            return Math.Abs(r - m) < 1e-9 ? 0 : r;
        }
    }
}
