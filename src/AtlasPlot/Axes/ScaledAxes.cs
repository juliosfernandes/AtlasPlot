using System;
using System.Collections.Generic;
using System.Linq;
using ScottPlot;
using ScottPlot.AxisPanels;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>An axis of an <see cref="Axes2D"/> that can be logarithmic: ScottPlot's own axes place values in proportion only.</summary>
    internal interface IScaledAxis : IAxis
    {
        AxisScale Scaling { get; }
    }

    /// <summary>
    /// The scale of one axis: where a value falls between its limits. The limits stay in data units; on a logarithmic
    /// axis, limits of zero or less (set by hand, or from data with zeros) give way to the three decades under the upper one.
    /// </summary>
    internal sealed class AxisScale
    {
        private readonly IAxis axis;
        private ITickGenerator linearTicks;
        private AxisScaleType type;

        public AxisScale(IAxis axis) { this.axis = axis; }

        public bool IsLog { get { return type == AxisScaleType.Log10; } }

        public AxisScaleType Type
        {
            get { return type; }
            set
            {
                if (type == value) return;
                type = value;
                if (IsLog)
                {
                    // ticks chosen for the axis (anything but ScottPlot's default ones) stay
                    if (!(axis.TickGenerator is ScottPlot.TickGenerators.NumericAutomatic)) return;
                    linearTicks = axis.TickGenerator;
                    axis.TickGenerator = new LogTicks(this);
                }
                else if (axis.TickGenerator is LogTicks) axis.TickGenerator = linearTicks ?? new ScottPlot.TickGenerators.NumericAutomatic();
            }
        }

        /// <summary>The limits it shows, both above zero on a logarithmic axis.</summary>
        public void Limits(out double min, out double max)
        {
            min = axis.Min;
            max = axis.Max;
            if (!IsLog || (min > 0 && max > 0)) return;
            double high = Math.Max(min, max);
            if (!(high > 0)) high = 10;
            if (min < max) { max = high; min = high / 1000; }
            else { min = high; max = high / 1000; }
        }

        /// <summary>Where a value falls: 0 at the lower limit, 1 at the upper one. Zero and less, far below the axis.</summary>
        public double Fraction(double value)
        {
            double min, max;
            Limits(out min, out max);
            double a = Math.Log10(min), b = Math.Log10(max);
            if (a == b) return 0.5;
            double v = value > 0 ? Math.Log10(value) : double.IsNaN(value) ? double.NaN : Math.Min(a, b) - 10 * Math.Abs(b - a);
            return (v - a) / (b - a);
        }

        /// <summary>The value at a fraction of the axis: the reverse of <see cref="Fraction"/>.</summary>
        public double Value(double fraction)
        {
            double min, max;
            Limits(out min, out max);
            double a = Math.Log10(min), b = Math.Log10(max);
            return Math.Pow(10, a + fraction * (b - a));
        }

        /// <summary>Moves the limits of any axis so that the value <paramref name="from"/> comes where <paramref name="to"/> was.</summary>
        public static void Move(IAxis axis, double from, double to)
        {
            Transform(axis, v => v + from - to, v => v + Math.Log10(from) - Math.Log10(to));
        }

        /// <summary>Brings the limits of any axis <paramref name="factor"/> times closer to the value <paramref name="center"/>.</summary>
        public static void Zoom(IAxis axis, double factor, double center)
        {
            Transform(axis, v => center + (v - center) / factor, v => Math.Log10(center) + (v - Math.Log10(center)) / factor);
        }

        private static void Transform(IAxis axis, Func<double, double> linear, Func<double, double> logarithm)
        {
            var scaled = axis as IScaledAxis;
            if (scaled == null || !scaled.Scaling.IsLog)
            {
                double a = linear(axis.Min), b = linear(axis.Max);
                axis.Min = a;
                axis.Max = b;
                return;
            }
            double min, max;
            scaled.Scaling.Limits(out min, out max);
            double low = logarithm(Math.Log10(min)), high = logarithm(Math.Log10(max));
            if (!(Math.Min(low, high) > -300 && Math.Max(low, high) < 300) || Math.Abs(high - low) < 1e-12) return;   // past what a double holds
            axis.Min = Math.Pow(10, low);
            axis.Max = Math.Pow(10, high);
        }

        public static bool IsLogarithmic(IAxis axis)
        {
            var scaled = axis as IScaledAxis;
            return scaled != null && scaled.Scaling.IsLog;
        }

        // the ticks of the 3D logarithmic axes, as many as fit
        private sealed class LogTicks : ITickGenerator
        {
            private readonly AxisScale scale;
            private readonly Plot3D.TickGenerators.LogAutomatic ticks = new Plot3D.TickGenerators.LogAutomatic();
            public LogTicks(AxisScale scale) { this.scale = scale; }

            public Tick[] Ticks { get { return ticks.Ticks; } }

            public int MaxTickCount { get; set; } = 1000;

            public void Regenerate(CoordinateRange range, Edge edge, PixelLength size, Paint paint, LabelStyle labelStyle)
            {
                double min, max;
                scale.Limits(out min, out max);
                bool horizontal = edge == Edge.Bottom || edge == Edge.Top;
                ticks.TargetTickCount = Math.Max(1, Math.Min(MaxTickCount, (int)(size.Length / (horizontal ? 60 : 35))));
                ticks.Regenerate(new CoordinateRange(Math.Min(min, max), Math.Max(min, max)));
            }
        }
    }

    // ScottPlot reaches the axes through IXAxis and IYAxis: stating the interface again gives it these members, which its
    // classes do not let a derived one override. Linear, they are ScottPlot's own.

    internal static class ScaledPixels
    {
        public static float X(AxisScale scale, double value, PixelRect area) { return (float)(area.Left + scale.Fraction(value) * area.Width); }

        public static double AtX(AxisScale scale, float pixel, PixelRect area) { return scale.Value((pixel - area.Left) / area.Width); }

        public static float Y(AxisScale scale, double value, PixelRect area) { return (float)(area.Bottom - scale.Fraction(value) * area.Height); }

        public static double AtY(AxisScale scale, float pixel, PixelRect area) { return scale.Value((area.Bottom - pixel) / area.Height); }
    }

    internal sealed class ScaledBottomAxis : BottomAxis, IXAxis, IScaledAxis
    {
        public ScaledBottomAxis() { Scaling = new AxisScale(this); }
        public AxisScale Scaling { get; }
        public new float GetPixel(double position, PixelRect dataArea) { return Scaling.IsLog ? ScaledPixels.X(Scaling, position, dataArea) : base.GetPixel(position, dataArea); }
        public new double GetCoordinate(float pixel, PixelRect dataArea) { return Scaling.IsLog ? ScaledPixels.AtX(Scaling, pixel, dataArea) : base.GetCoordinate(pixel, dataArea); }
    }

    internal sealed class ScaledTopAxis : TopAxis, IXAxis, IScaledAxis
    {
        public ScaledTopAxis() { Scaling = new AxisScale(this); }
        public AxisScale Scaling { get; }
        public new float GetPixel(double position, PixelRect dataArea) { return Scaling.IsLog ? ScaledPixels.X(Scaling, position, dataArea) : base.GetPixel(position, dataArea); }
        public new double GetCoordinate(float pixel, PixelRect dataArea) { return Scaling.IsLog ? ScaledPixels.AtX(Scaling, pixel, dataArea) : base.GetCoordinate(pixel, dataArea); }
    }

    internal sealed class ScaledLeftAxis : LeftAxis, IYAxis, IScaledAxis
    {
        public ScaledLeftAxis() { Scaling = new AxisScale(this); }
        public AxisScale Scaling { get; }
        public new float GetPixel(double position, PixelRect dataArea) { return Scaling.IsLog ? ScaledPixels.Y(Scaling, position, dataArea) : base.GetPixel(position, dataArea); }
        public new double GetCoordinate(float pixel, PixelRect dataArea) { return Scaling.IsLog ? ScaledPixels.AtY(Scaling, pixel, dataArea) : base.GetCoordinate(pixel, dataArea); }
    }

    internal sealed class ScaledRightAxis : RightAxis, IYAxis, IScaledAxis
    {
        public ScaledRightAxis() { Scaling = new AxisScale(this); }
        public AxisScale Scaling { get; }
        public new float GetPixel(double position, PixelRect dataArea) { return Scaling.IsLog ? ScaledPixels.Y(Scaling, position, dataArea) : base.GetPixel(position, dataArea); }
        public new double GetCoordinate(float pixel, PixelRect dataArea) { return Scaling.IsLog ? ScaledPixels.AtY(Scaling, pixel, dataArea) : base.GetCoordinate(pixel, dataArea); }
    }

    /// <summary>
    /// Scales the linear axes as the scaler it stands for, and the logarithmic ones to their data above zero, with the
    /// same margins as a fraction of their length.
    /// </summary>
    internal sealed class ScaledAutoScaler : ScottPlot.AutoScalers.FractionalAutoScaler, IAutoScaler
    {
        private readonly Plot plot;
        private readonly IAutoScaler inner;   // one that is not ScottPlot's default

        public ScaledAutoScaler(Plot plot, IAutoScaler before)
            : this(plot, before, before as ScottPlot.AutoScalers.FractionalAutoScaler) { }

        private ScaledAutoScaler(Plot plot, IAutoScaler before, ScottPlot.AutoScalers.FractionalAutoScaler margins)
            : base(margins != null ? margins.LeftFraction : 0.05, margins != null ? margins.RightFraction : 0.05,
                   margins != null ? margins.BottomFraction : 0.075, margins != null ? margins.TopFraction : 0.075)
        {
            this.plot = plot;
            InvertedX = before.InvertedX;
            InvertedY = before.InvertedY;
            if (margins == null) inner = before;
        }

        public new void AutoScaleAll(IEnumerable<IPlottable> plottables)
        {
            List<IPlottable> list = plottables.ToList();
            if (inner != null) inner.AutoScaleAll(list); else base.AutoScaleAll(list);
            foreach (IAxis axis in plot.Axes.GetAxes())
            {
                double min, max;
                if (!AxisScale.IsLogarithmic(axis) || !Fit(list, axis, out min, out max)) continue;
                axis.Min = min;
                axis.Max = max;
            }
        }

        public new AxisLimits GetAxisLimits(Plot plot, IXAxis xAxis, IYAxis yAxis)
        {
            AxisLimits l = inner != null ? inner.GetAxisLimits(plot, xAxis, yAxis) : base.GetAxisLimits(plot, xAxis, yAxis);
            double left = l.Left, right = l.Right, bottom = l.Bottom, top = l.Top;
            if (AxisScale.IsLogarithmic(xAxis) && !Fit(plot.PlottableList, xAxis, out left, out right)) { left = 1; right = 10; }
            if (AxisScale.IsLogarithmic(yAxis) && !Fit(plot.PlottableList, yAxis, out bottom, out top)) { bottom = 1; top = 10; }
            return new AxisLimits(left, right, bottom, top);
        }

        private bool Fit(IEnumerable<IPlottable> plottables, IAxis axis, out double min, out double max)
        {
            bool isX = axis is IXAxis;
            min = double.PositiveInfinity;
            max = 0;
            foreach (IPlottable p in plottables)
            {
                if (!p.IsVisible || p.Axes == null) continue;
                IAxis its = isX ? (IAxis)p.Axes.XAxis ?? plot.Axes.Bottom : (IAxis)p.Axes.YAxis ?? plot.Axes.Left;
                if (its != axis) continue;
                AxisLimits limits = p.GetAxisLimits();
                double low = isX ? limits.Left : limits.Bottom, high = isX ? limits.Right : limits.Top;
                if (low > high) { double t = low; low = high; high = t; }
                if (!(high > 0) || double.IsInfinity(high)) continue;
                if (!(low > 0)) low = LeastAboveZero(p, isX, high);
                min = Math.Min(min, low);
                max = Math.Max(max, high);
            }
            if (!(max > 0)) return false;
            double a = Math.Log10(min), b = Math.Log10(max), span = b - a;
            if (span < 1e-9) { a -= 0.5; b += 0.5; }
            else
            {
                a -= span * (isX ? LeftFraction : BottomFraction);
                b += span * (isX ? RightFraction : TopFraction);
            }
            min = Math.Pow(10, Math.Max(-300, a));
            max = Math.Pow(10, Math.Min(300, b));
            if (isX ? InvertedX : InvertedY) { double t = min; min = max; max = t; }
            return true;
        }

        // the data go down to zero or below: the least value the axis can show, or three decades when the plottable does not say
        private static double LeastAboveZero(IPlottable p, bool isX, double high)
        {
            IEnumerable<double> values = null;
            var own = p as Plottables.Scatter2D;
            var contour = p as Plottables.Contour2D;
            var scatter = p as ScottPlot.Plottables.Scatter;
            var bars = p as ScottPlot.Plottables.BarPlot;
            if (own != null) values = isX ? own.Xs : own.Ys;
            else if (contour != null) values = isX ? contour.Xs : contour.Ys;
            else if (scatter != null) values = scatter.Data.GetScatterPoints().Select(c => isX ? c.X * scatter.ScaleX + scatter.OffsetX : c.Y * scatter.ScaleY + scatter.OffsetY);
            else if (bars != null && !isX) values = bars.Bars.Select(b => b.Value);
            double least = double.PositiveInfinity;
            if (values != null) foreach (double v in values) if (v > 0 && v < least) least = v;
            return least <= high ? least : high / 1000;
        }
    }
}
