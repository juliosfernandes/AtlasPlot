using System;
using System.Numerics;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// A linear map and a translation in double precision (row vectors, as <see cref="Matrix4x4"/>): a
    /// <see cref="Transform3D"/> applied to coordinates far from zero, where a <see cref="Matrix4x4"/> would lose digits.
    /// </summary>
    internal struct Affine3D
    {
        public double M11, M12, M13, M21, M22, M23, M31, M32, M33;
        public Vector3d T;

        public static readonly Affine3D Identity = new Affine3D { M11 = 1, M22 = 1, M33 = 1 };

        /// <summary>Scales by <paramref name="scale"/> and turns by <paramref name="rotation"/> around <paramref name="pivot"/>, then moves by <paramref name="translation"/>.</summary>
        public static Affine3D Create(Coordinates3D pivot, Vector3 scale, Quaternion rotation, Coordinates3D translation)
        {
            double x = rotation.X, y = rotation.Y, z = rotation.Z, w = rotation.W;
            double n = Math.Sqrt(x * x + y * y + z * z + w * w);
            if (n > 0) { x /= n; y /= n; z /= n; w /= n; }
            else w = 1;
            var a = new Affine3D
            {
                M11 = scale.X * (1 - 2 * (y * y + z * z)), M12 = scale.X * 2 * (x * y + w * z), M13 = scale.X * 2 * (x * z - w * y),
                M21 = scale.Y * 2 * (x * y - w * z), M22 = scale.Y * (1 - 2 * (x * x + z * z)), M23 = scale.Y * 2 * (y * z + w * x),
                M31 = scale.Z * 2 * (x * z + w * y), M32 = scale.Z * 2 * (y * z - w * x), M33 = scale.Z * (1 - 2 * (x * x + y * y)),
            };
            var p = new Vector3d(pivot.X, pivot.Y, pivot.Z);
            a.T = p + new Vector3d(translation.X, translation.Y, translation.Z) - a.Turn(p);
            return a;
        }

        /// <summary>The linear part alone.</summary>
        public Vector3d Turn(Vector3d v)
        {
            return new Vector3d(v.X * M11 + v.Y * M21 + v.Z * M31, v.X * M12 + v.Y * M22 + v.Z * M32, v.X * M13 + v.Y * M23 + v.Z * M33);
        }

        public Vector3d Apply(Vector3d p) { return Turn(p) + T; }

        public Coordinates3D Apply(Coordinates3D c)
        {
            Vector3d p = Apply(new Vector3d(c.X, c.Y, c.Z));
            return new Coordinates3D(p.X, p.Y, p.Z);
        }

        /// <summary>This map, then <paramref name="next"/>.</summary>
        public Affine3D Then(Affine3D next)
        {
            Vector3d r1 = next.Turn(new Vector3d(M11, M12, M13)), r2 = next.Turn(new Vector3d(M21, M22, M23)), r3 = next.Turn(new Vector3d(M31, M32, M33));
            return new Affine3D
            {
                M11 = r1.X, M12 = r1.Y, M13 = r1.Z, M21 = r2.X, M22 = r2.Y, M23 = r2.Z, M31 = r3.X, M32 = r3.Y, M33 = r3.Z, T = next.Apply(T),
            };
        }

        /// <summary>The opposite map; false if the linear part flattens space.</summary>
        public bool TryInvert(out Affine3D inverse)
        {
            inverse = Identity;
            double c11 = M22 * M33 - M23 * M32, c12 = M23 * M31 - M21 * M33, c13 = M21 * M32 - M22 * M31;
            double det = M11 * c11 + M12 * c12 + M13 * c13;
            if (det == 0 || double.IsNaN(det)) return false;
            inverse = new Affine3D
            {
                M11 = c11 / det, M12 = (M13 * M32 - M12 * M33) / det, M13 = (M12 * M23 - M13 * M22) / det,
                M21 = c12 / det, M22 = (M11 * M33 - M13 * M31) / det, M23 = (M13 * M21 - M11 * M23) / det,
                M31 = c13 / det, M32 = (M12 * M31 - M11 * M32) / det, M33 = (M11 * M22 - M12 * M21) / det,
            };
            inverse.T = -inverse.Turn(T);
            return true;
        }

        /// <summary>The map of positions measured from <paramref name="origin"/>, before and after it.</summary>
        public Matrix4x4 ToMatrix(Vector3d origin)
        {
            Vector3d t = Turn(origin) + T - origin;
            return new Matrix4x4((float)M11, (float)M12, (float)M13, 0, (float)M21, (float)M22, (float)M23, 0,
                                 (float)M31, (float)M32, (float)M33, 0, (float)t.X, (float)t.Y, (float)t.Z, 1);
        }
    }
}
