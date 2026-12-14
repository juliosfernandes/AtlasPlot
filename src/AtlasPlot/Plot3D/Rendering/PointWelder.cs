using System;
using System.Collections.Generic;

namespace AtlasPlot.Plot3D.Rendering
{
    /// <summary>
    /// Groups points that coincide within a tolerance (closed-surface seams, shared patch borders).
    /// Uses integer grid cells and searches the 27 neighbouring cells, so two points a hair apart on opposite
    /// sides of a cell border still meet. Integer keys also avoid string keys, where -0 and 0 format
    /// differently on .NET Core ("-0") and .NET Framework/Mono ("0").
    /// </summary>
    internal static class PointWelder
    {
        private struct Cell : IEquatable<Cell>
        {
            public long X, Y, Z;
            public bool Equals(Cell o) { return X == o.X && Y == o.Y && Z == o.Z; }
            public override bool Equals(object obj) { return obj is Cell && Equals((Cell)obj); }
            public override int GetHashCode()
            {
                unchecked { return (int)(X * 73856093L ^ Y * 19349663L ^ Z * 83492791L); }
            }
        }

        private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        /// <summary>
        /// Returns, for each point, the index of the first point within <paramref name="tolerance"/> of it
        /// (itself when it is the first), or -1 for non-finite points.
        /// </summary>
        public static int[] Representatives(IList<double> xs, IList<double> ys, IList<double> zs, double tolerance)
        {
            int n = xs.Count;
            var rep = new int[n];
            if (!(tolerance > 0)) tolerance = 1e-12;
            double tol2 = tolerance * tolerance;
            var cells = new Dictionary<Cell, List<int>>();
            for (int i = 0; i < n; i++)
            {
                double x = xs[i], y = ys[i], z = zs[i];
                if (!Finite(x) || !Finite(y) || !Finite(z)) { rep[i] = -1; continue; }
                var c = new Cell { X = (long)Math.Floor(x / tolerance), Y = (long)Math.Floor(y / tolerance), Z = (long)Math.Floor(z / tolerance) };
                int found = -1;
                for (long dx = -1; dx <= 1 && found < 0; dx++)
                    for (long dy = -1; dy <= 1 && found < 0; dy++)
                        for (long dz = -1; dz <= 1 && found < 0; dz++)
                        {
                            List<int> list;
                            if (!cells.TryGetValue(new Cell { X = c.X + dx, Y = c.Y + dy, Z = c.Z + dz }, out list)) continue;
                            foreach (int k in list)
                            {
                                double ex = xs[k] - x, ey = ys[k] - y, ez = zs[k] - z;
                                if (ex * ex + ey * ey + ez * ez <= tol2) { found = k; break; }
                            }
                        }
                if (found >= 0) { rep[i] = found; continue; }
                rep[i] = i;
                List<int> own;
                if (!cells.TryGetValue(c, out own)) cells[c] = own = new List<int>(1);
                own.Add(i);
            }
            return rep;
        }
    }
}
