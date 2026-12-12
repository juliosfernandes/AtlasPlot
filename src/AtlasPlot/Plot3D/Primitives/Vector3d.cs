using System;

namespace AtlasPlot.Plot3D
{
    /// <summary>Double-precision 3D vector (directions and normals computed in data units).</summary>
    public struct Vector3d : IEquatable<Vector3d>
    {
        public double X;
        public double Y;
        public double Z;

        public Vector3d(double x, double y, double z) { X = x; Y = y; Z = z; }

        public static readonly Vector3d Zero = new Vector3d(0, 0, 0);
        public static readonly Vector3d UnitX = new Vector3d(1, 0, 0);
        public static readonly Vector3d UnitY = new Vector3d(0, 1, 0);
        public static readonly Vector3d UnitZ = new Vector3d(0, 0, 1);

        public double Length { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
        public double LengthSquared { get { return X * X + Y * Y + Z * Z; } }

        public Vector3d Normalized()
        {
            double length = Length;
            return length > 0 ? new Vector3d(X / length, Y / length, Z / length) : this;
        }

        public static double Dot(Vector3d a, Vector3d b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }

        public static Vector3d Cross(Vector3d a, Vector3d b)
        {
            return new Vector3d(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }

        public static Vector3d operator +(Vector3d a, Vector3d b) { return new Vector3d(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vector3d operator -(Vector3d a, Vector3d b) { return new Vector3d(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vector3d operator -(Vector3d a) { return new Vector3d(-a.X, -a.Y, -a.Z); }
        public static Vector3d operator *(Vector3d a, double s) { return new Vector3d(a.X * s, a.Y * s, a.Z * s); }
        public static Vector3d operator *(double s, Vector3d a) { return new Vector3d(a.X * s, a.Y * s, a.Z * s); }
        public static Vector3d operator /(Vector3d a, double s) { return new Vector3d(a.X / s, a.Y / s, a.Z / s); }

        public bool Equals(Vector3d other) { return X == other.X && Y == other.Y && Z == other.Z; }
        public override bool Equals(object obj) { return obj is Vector3d && Equals((Vector3d)obj); }
        public override int GetHashCode() { return X.GetHashCode() ^ (Y.GetHashCode() << 2) ^ (Z.GetHashCode() >> 2); }
        public static bool operator ==(Vector3d a, Vector3d b) { return a.Equals(b); }
        public static bool operator !=(Vector3d a, Vector3d b) { return !a.Equals(b); }

        public override string ToString() { return string.Format("({0:G6}, {1:G6}, {2:G6})", X, Y, Z); }
    }
}
