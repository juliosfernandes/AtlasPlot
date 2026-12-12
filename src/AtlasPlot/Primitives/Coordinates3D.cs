using System;

namespace AtlasPlot
{
    /// <summary>A position in data units (like ScottPlot's Coordinates, in 3D).</summary>
    public struct Coordinates3D
    {
        /// <summary>X, in data units.</summary>
        public readonly double X;
        /// <summary>Y, in data units.</summary>
        public readonly double Y;
        /// <summary>Z, in data units.</summary>
        public readonly double Z;

        /// <summary>The point (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>).</summary>
        public Coordinates3D(double x, double y, double z) { X = x; Y = y; Z = z; }

        /// <summary>True if no coordinate is NaN or infinite.</summary>
        public bool AreReal { get { return AxisLimits3D.IsFinite(X) && AxisLimits3D.IsFinite(Y) && AxisLimits3D.IsFinite(Z); } }

        /// <summary>Sum, coordinate by coordinate.</summary>
        public static Coordinates3D operator +(Coordinates3D a, Coordinates3D b) { return new Coordinates3D(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        /// <summary>Difference, coordinate by coordinate.</summary>
        public static Coordinates3D operator -(Coordinates3D a, Coordinates3D b) { return new Coordinates3D(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }

        /// <summary>Euclidean distance to <paramref name="other"/>, in data units.</summary>
        public double DistanceTo(Coordinates3D other)
        {
            double dx = X - other.X, dy = Y - other.Y, dz = Z - other.Z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <inheritdoc/>
        public override string ToString() { return string.Format("({0:G6}, {1:G6}, {2:G6})", X, Y, Z); }
    }

    /// <summary>A [Min, Max] interval in data units (like ScottPlot's CoordinateRange).</summary>
    public struct CoordinateRange
    {
        /// <summary>The lower end.</summary>
        public readonly double Min;
        /// <summary>The upper end.</summary>
        public readonly double Max;

        /// <summary>The range from <paramref name="min"/> to <paramref name="max"/>.</summary>
        public CoordinateRange(double min, double max) { Min = min; Max = max; }

        /// <summary>A range that has never been set (NaN, NaN).</summary>
        public static readonly CoordinateRange NotSet = new CoordinateRange(double.NaN, double.NaN);

        /// <summary>Max − Min.</summary>
        public double Span { get { return Max - Min; } }
        /// <summary>The middle of the range.</summary>
        public double Center { get { return (Min + Max) / 2; } }
        /// <summary>True if both ends are finite numbers.</summary>
        public bool IsReal { get { return AxisLimits3D.IsFinite(Min) && AxisLimits3D.IsFinite(Max); } }

        /// <summary>True if <paramref name="value"/> is inside the range, ends included.</summary>
        public bool Contains(double value) { return value >= Min && value <= Max; }

        /// <summary>Maps a value to [0, 1] within this range (0.5 for a zero-span range).</summary>
        public double Normalize(double value)
        {
            double span = Span;
            return span > 0 ? (value - Min) / span : 0.5;
        }

        /// <summary>The range grown to include <paramref name="value"/>.</summary>
        public CoordinateRange Expanded(double value)
        {
            if (!AxisLimits3D.IsFinite(value)) return this;
            if (!IsReal) return new CoordinateRange(value, value);
            return new CoordinateRange(Math.Min(Min, value), Math.Max(Max, value));
        }

        /// <summary>The smallest range containing both ranges.</summary>
        public CoordinateRange Union(CoordinateRange other)
        {
            if (!other.IsReal) return this;
            if (!IsReal) return other;
            return new CoordinateRange(Math.Min(Min, other.Min), Math.Max(Max, other.Max));
        }

        /// <summary>Adds a fractional margin. A zero-span range is widened around its value.</summary>
        public CoordinateRange WithMargin(double fraction)
        {
            if (!IsReal) return this;
            double span = Span;
            if (span <= 0)
            {
                double half = Math.Abs(Min) > 0 ? Math.Abs(Min) * 0.1 : 0.5;
                return new CoordinateRange(Min - half, Max + half);
            }
            return new CoordinateRange(Min - span * fraction, Max + span * fraction);
        }

        /// <inheritdoc/>
        public override string ToString() { return string.Format("[{0:G6}, {1:G6}]", Min, Max); }
    }
}
