using System;

namespace AtlasPlot.Plot3D
{
    /// <summary>A position in data units (like ScottPlot's Coordinates, in 3D).</summary>
    public struct Coordinates3D
    {
        public readonly double X;
        public readonly double Y;
        public readonly double Z;

        public Coordinates3D(double x, double y, double z) { X = x; Y = y; Z = z; }

        public bool AreReal { get { return AxisLimits3D.IsFinite(X) && AxisLimits3D.IsFinite(Y) && AxisLimits3D.IsFinite(Z); } }

        public static Coordinates3D operator +(Coordinates3D a, Coordinates3D b) { return new Coordinates3D(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Coordinates3D operator -(Coordinates3D a, Coordinates3D b) { return new Coordinates3D(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }

        public double DistanceTo(Coordinates3D other)
        {
            double dx = X - other.X, dy = Y - other.Y, dz = Z - other.Z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public override string ToString() { return string.Format("({0:G6}, {1:G6}, {2:G6})", X, Y, Z); }
    }

    /// <summary>A [Min, Max] interval in data units (like ScottPlot's CoordinateRange).</summary>
    public struct CoordinateRange
    {
        public readonly double Min;
        public readonly double Max;

        public CoordinateRange(double min, double max) { Min = min; Max = max; }

        /// <summary>A range that has never been set (NaN, NaN).</summary>
        public static readonly CoordinateRange NotSet = new CoordinateRange(double.NaN, double.NaN);

        public double Span { get { return Max - Min; } }
        public double Center { get { return (Min + Max) / 2; } }
        public bool IsReal { get { return AxisLimits3D.IsFinite(Min) && AxisLimits3D.IsFinite(Max); } }

        public bool Contains(double value) { return value >= Min && value <= Max; }

        /// <summary>Maps a value to [0, 1] within this range (0.5 for a zero-span range).</summary>
        public double Normalize(double value)
        {
            double span = Span;
            return span > 0 ? (value - Min) / span : 0.5;
        }

        public CoordinateRange Expanded(double value)
        {
            if (!AxisLimits3D.IsFinite(value)) return this;
            if (!IsReal) return new CoordinateRange(value, value);
            return new CoordinateRange(Math.Min(Min, value), Math.Max(Max, value));
        }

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

        public override string ToString() { return string.Format("[{0:G6}, {1:G6}]", Min, Max); }
    }
}
