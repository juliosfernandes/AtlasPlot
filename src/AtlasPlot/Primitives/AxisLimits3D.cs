using System;
using System.Numerics;
using CoordinateRange = ScottPlot.CoordinateRange;

namespace AtlasPlot
{
    /// <summary>Axis-aligned bounding box in data coordinates.</summary>
    public struct AxisLimits3D
    {
        /// <summary>Lower and upper limits of each axis, in data units.</summary>
        public readonly double XMin, XMax, YMin, YMax, ZMin, ZMax;

        /// <summary>The limits from the given ends.</summary>
        public AxisLimits3D(double xMin, double xMax, double yMin, double yMax, double zMin, double zMax)
        {
            XMin = xMin; XMax = xMax;
            YMin = yMin; YMax = yMax;
            ZMin = zMin; ZMax = zMax;
        }

        /// <summary>The limits from three ranges.</summary>
        public AxisLimits3D(CoordinateRange x, CoordinateRange y, CoordinateRange z)
            : this(x.Min, x.Max, y.Min, y.Max, z.Min, z.Max)
        {
        }

        /// <summary>The X range.</summary>
        public CoordinateRange XRange { get { return new CoordinateRange(XMin, XMax); } }
        /// <summary>The Y range.</summary>
        public CoordinateRange YRange { get { return new CoordinateRange(YMin, YMax); } }
        /// <summary>The Z range.</summary>
        public CoordinateRange ZRange { get { return new CoordinateRange(ZMin, ZMax); } }

        /// <summary>The center of the box, as coordinates.</summary>
        public Coordinates3D CenterCoordinates { get { return new Coordinates3D((XMin + XMax) / 2, (YMin + YMax) / 2, (ZMin + ZMax) / 2); } }

        /// <summary>Limits that contain nothing. Union with any real limits yields those limits.</summary>
        public static readonly AxisLimits3D NoLimits = new AxisLimits3D(
            double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);

        /// <summary>XMax − XMin.</summary>
        public double XSpan { get { return XMax - XMin; } }
        /// <summary>YMax − YMin.</summary>
        public double YSpan { get { return YMax - YMin; } }
        /// <summary>ZMax − ZMin.</summary>
        public double ZSpan { get { return ZMax - ZMin; } }

        /// <summary>The center of the box, as a vector.</summary>
        public Vector3d Center { get { return new Vector3d((XMin + XMax) / 2, (YMin + YMax) / 2, (ZMin + ZMax) / 2); } }

        /// <summary>True if every limit is a finite number.</summary>
        public bool IsReal
        {
            get
            {
                return IsFinite(XMin) && IsFinite(XMax) && IsFinite(YMin)
                    && IsFinite(YMax) && IsFinite(ZMin) && IsFinite(ZMax);
            }
        }

        /// <summary>True if the point is inside the box, faces included.</summary>
        public bool Contains(double x, double y, double z)
        {
            return x >= XMin && x <= XMax && y >= YMin && y <= YMax && z >= ZMin && z <= ZMax;
        }

        /// <summary>The limits grown to include the point.</summary>
        public AxisLimits3D Expand(double x, double y, double z)
        {
            if (!IsFinite(x) || !IsFinite(y) || !IsFinite(z)) return this;
            return new AxisLimits3D(
                Min(XMin, x), Max(XMax, x),
                Min(YMin, y), Max(YMax, y),
                Min(ZMin, z), Max(ZMax, z));
        }

        /// <summary>The smallest limits containing both.</summary>
        public AxisLimits3D Union(AxisLimits3D other)
        {
            return new AxisLimits3D(
                Min(XMin, other.XMin), Max(XMax, other.XMax),
                Min(YMin, other.YMin), Max(YMax, other.YMax),
                Min(ZMin, other.ZMin), Max(ZMax, other.ZMax));
        }

        /// <summary>
        /// Adds a fractional margin on every axis. Degenerate (zero-span) axes get a span
        /// proportional to their magnitude (or 1 if the value is zero).
        /// </summary>
        public AxisLimits3D WithMargin(double fraction)
        {
            double x0, x1, y0, y1, z0, z1;
            Pad(XMin, XMax, fraction, out x0, out x1);
            Pad(YMin, YMax, fraction, out y0, out y1);
            Pad(ZMin, ZMax, fraction, out z0, out z1);
            return new AxisLimits3D(x0, x1, y0, y1, z0, z1);
        }

        private static void Pad(double min, double max, double fraction, out double newMin, out double newMax)
        {
            double span = max - min;
            if (span <= 0)
            {
                double half = Math.Abs(min) > 0 ? Math.Abs(min) * 0.1 : 0.5;
                newMin = min - half;
                newMax = max + half;
                return;
            }
            newMin = min - span * fraction;
            newMax = max + span * fraction;
        }

        // NaN-aware min/max: NaN means "no value yet".
        private static double Min(double a, double b) { return double.IsNaN(a) ? b : (double.IsNaN(b) ? a : Math.Min(a, b)); }
        private static double Max(double a, double b) { return double.IsNaN(a) ? b : (double.IsNaN(b) ? a : Math.Max(a, b)); }
        internal static bool IsFinite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        /// <inheritdoc/>
        public override string ToString()
        {
            return string.Format("X=[{0:G5}, {1:G5}] Y=[{2:G5}, {3:G5}] Z=[{4:G5}, {5:G5}]", XMin, XMax, YMin, YMax, ZMin, ZMax);
        }
    }
}
