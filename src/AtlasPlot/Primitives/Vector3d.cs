using System;

namespace AtlasPlot
{
    /// <summary>Double-precision 3D vector (directions and normals computed in data units).</summary>
    public struct Vector3d : IEquatable<Vector3d>
    {
        /// <summary>X component.</summary>
        public readonly double X;
        /// <summary>Y component.</summary>
        public readonly double Y;
        /// <summary>Z component.</summary>
        public readonly double Z;

        /// <summary>The vector (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>).</summary>
        public Vector3d(double x, double y, double z) { X = x; Y = y; Z = z; }

        /// <summary>(0, 0, 0).</summary>
        public static readonly Vector3d Zero = new Vector3d(0, 0, 0);
        /// <summary>(1, 0, 0).</summary>
        public static readonly Vector3d UnitX = new Vector3d(1, 0, 0);
        /// <summary>(0, 1, 0).</summary>
        public static readonly Vector3d UnitY = new Vector3d(0, 1, 0);
        /// <summary>(0, 0, 1).</summary>
        public static readonly Vector3d UnitZ = new Vector3d(0, 0, 1);

        /// <summary>The vector's length.</summary>
        public double Length { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
        /// <summary>The length squared (cheaper than <see cref="Length"/>).</summary>
        public double LengthSquared { get { return X * X + Y * Y + Z * Z; } }

        /// <summary>The same direction with length 1 (zero stays zero).</summary>
        public Vector3d Normalized()
        {
            double length = Length;
            return length > 0 ? new Vector3d(X / length, Y / length, Z / length) : this;
        }

        /// <summary>The dot product.</summary>
        public static double Dot(Vector3d a, Vector3d b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }

        /// <summary>The cross product <paramref name="a"/> × <paramref name="b"/>.</summary>
        public static Vector3d Cross(Vector3d a, Vector3d b)
        {
            return new Vector3d(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }

        /// <summary>Sum.</summary>
        public static Vector3d operator +(Vector3d a, Vector3d b) { return new Vector3d(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        /// <summary>Difference.</summary>
        public static Vector3d operator -(Vector3d a, Vector3d b) { return new Vector3d(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        /// <summary>The opposite vector.</summary>
        public static Vector3d operator -(Vector3d a) { return new Vector3d(-a.X, -a.Y, -a.Z); }
        /// <summary>The vector scaled by <paramref name="s"/>.</summary>
        public static Vector3d operator *(Vector3d a, double s) { return new Vector3d(a.X * s, a.Y * s, a.Z * s); }
        /// <summary>The vector scaled by <paramref name="s"/>.</summary>
        public static Vector3d operator *(double s, Vector3d a) { return new Vector3d(a.X * s, a.Y * s, a.Z * s); }
        /// <summary>The vector divided by <paramref name="s"/>.</summary>
        public static Vector3d operator /(Vector3d a, double s) { return new Vector3d(a.X / s, a.Y / s, a.Z / s); }

        /// <inheritdoc/>
        public bool Equals(Vector3d other) { return X == other.X && Y == other.Y && Z == other.Z; }
        /// <inheritdoc/>
        public override bool Equals(object obj) { return obj is Vector3d && Equals((Vector3d)obj); }
        /// <inheritdoc/>
        public override int GetHashCode() { return X.GetHashCode() ^ (Y.GetHashCode() << 2) ^ (Z.GetHashCode() >> 2); }
        /// <summary>True if all three components are equal.</summary>
        public static bool operator ==(Vector3d a, Vector3d b) { return a.Equals(b); }
        /// <summary>True if some component differs.</summary>
        public static bool operator !=(Vector3d a, Vector3d b) { return !a.Equals(b); }

        /// <inheritdoc/>
        public override string ToString() { return string.Format("({0:G6}, {1:G6}, {2:G6})", X, Y, Z); }
    }
}
