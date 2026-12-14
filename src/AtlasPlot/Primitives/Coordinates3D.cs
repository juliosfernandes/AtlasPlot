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
}
