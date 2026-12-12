using System;
using System.Collections.Generic;

namespace AtlasPlot.Plot3D.Triangulation
{
    /// <summary>
    /// 2D Delaunay triangulation (Bowyer–Watson). Used to build surfaces from scattered (x, y, z) samples:
    /// the triangulation is computed in the XY plane and z rides along. O(n²) in the worst case, which is
    /// fine for a few thousand points.
    /// </summary>
    public static class Delaunay2D
    {
        private struct Triangle
        {
            public int A, B, C;
            public double Cx, Cy, R2; // circumcircle

            public bool HasVertex(int v) { return A == v || B == v || C == v; }
        }

        /// <summary>
        /// Triangulates the points and returns vertex indices, three per triangle, counter-clockwise in XY.
        /// Duplicate points are ignored. Triangles with an edge longer than <paramref name="maxEdgeLength"/>
        /// are dropped (useful to carve concave boundaries); by default the result covers the convex hull.
        /// </summary>
        public static int[] Triangulate(double[] xs, double[] ys, double maxEdgeLength = double.PositiveInfinity)
        {
            if (xs == null || ys == null) throw new ArgumentNullException();
            if (xs.Length != ys.Length) throw new ArgumentException("xs and ys must have the same length");
            int n = xs.Length;
            if (n < 3) return new int[0];

            // normalize to the unit square for numerical robustness
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                minX = Math.Min(minX, xs[i]); maxX = Math.Max(maxX, xs[i]);
                minY = Math.Min(minY, ys[i]); maxY = Math.Max(maxY, ys[i]);
            }
            double scale = Math.Max(maxX - minX, maxY - minY);
            if (!(scale > 0)) return new int[0];

            var px = new double[n + 3];
            var py = new double[n + 3];
            for (int i = 0; i < n; i++)
            {
                px[i] = (xs[i] - minX) / scale;
                py[i] = (ys[i] - minY) / scale;
            }

            // super triangle enclosing the unit square
            px[n] = -10; py[n] = -10;
            px[n + 1] = 11; py[n + 1] = -10;
            px[n + 2] = 0.5; py[n + 2] = 20;

            var triangles = new List<Triangle> { Make(n, n + 1, n + 2, px, py) };
            var seen = new HashSet<long>();
            var boundary = new Dictionary<long, int[]>();

            // insert points in a spatially coherent order (by x) to keep the active set small
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (a, b) => px[a].CompareTo(px[b]));

            foreach (int p in order)
            {
                long key = BitConverter.DoubleToInt64Bits(Math.Round(px[p], 12)) * 31 + BitConverter.DoubleToInt64Bits(Math.Round(py[p], 12));
                if (!seen.Add(key)) continue; // duplicate point

                boundary.Clear();
                for (int t = triangles.Count - 1; t >= 0; t--)
                {
                    Triangle tri = triangles[t];
                    double dx = px[p] - tri.Cx, dy = py[p] - tri.Cy;
                    if (dx * dx + dy * dy > tri.R2 * (1 + 1e-12)) continue;

                    // bad triangle: toggle its edges; edges shared by two bad triangles cancel out
                    ToggleEdge(boundary, tri.A, tri.B);
                    ToggleEdge(boundary, tri.B, tri.C);
                    ToggleEdge(boundary, tri.C, tri.A);
                    triangles[t] = triangles[triangles.Count - 1];
                    triangles.RemoveAt(triangles.Count - 1);
                }

                foreach (int[] edge in boundary.Values)
                    triangles.Add(Make(edge[0], edge[1], p, px, py));
            }

            double maxEdge2 = double.IsInfinity(maxEdgeLength) ? double.PositiveInfinity : maxEdgeLength * maxEdgeLength;
            var result = new List<int>(triangles.Count * 3);
            foreach (Triangle t in triangles)
            {
                if (t.A >= n || t.B >= n || t.C >= n) continue; // touches the super triangle
                if (!double.IsInfinity(maxEdge2) &&
                    (Dist2(xs, ys, t.A, t.B) > maxEdge2 || Dist2(xs, ys, t.B, t.C) > maxEdge2 || Dist2(xs, ys, t.C, t.A) > maxEdge2))
                    continue;
                result.Add(t.A); result.Add(t.B); result.Add(t.C);
            }
            return result.ToArray();
        }

        private static void ToggleEdge(Dictionary<long, int[]> edges, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (!edges.Remove(key)) edges[key] = new[] { a, b };
        }

        private static Triangle Make(int a, int b, int c, double[] px, double[] py)
        {
            // counter-clockwise orientation
            double cross = (px[b] - px[a]) * (py[c] - py[a]) - (py[b] - py[a]) * (px[c] - px[a]);
            if (cross < 0) { int tmp = b; b = c; c = tmp; }

            double ax = px[a], ay = py[a], bx = px[b], by = py[b], cx = px[c], cy = py[c];
            double d = 2 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by));
            double ux, uy;
            if (Math.Abs(d) < 1e-300)
            {
                // degenerate (collinear): use a huge circle so it gets replaced
                ux = (ax + bx + cx) / 3; uy = (ay + by + cy) / 3;
                return new Triangle { A = a, B = b, C = c, Cx = ux, Cy = uy, R2 = double.MaxValue };
            }
            double a2 = ax * ax + ay * ay, b2 = bx * bx + by * by, c2 = cx * cx + cy * cy;
            ux = (a2 * (by - cy) + b2 * (cy - ay) + c2 * (ay - by)) / d;
            uy = (a2 * (cx - bx) + b2 * (ax - cx) + c2 * (bx - ax)) / d;
            double rx = ax - ux, ry = ay - uy;
            return new Triangle { A = a, B = b, C = c, Cx = ux, Cy = uy, R2 = rx * rx + ry * ry };
        }

        private static double Dist2(double[] xs, double[] ys, int a, int b)
        {
            double dx = xs[a] - xs[b], dy = ys[a] - ys[b];
            return dx * dx + dy * dy;
        }
    }
}
