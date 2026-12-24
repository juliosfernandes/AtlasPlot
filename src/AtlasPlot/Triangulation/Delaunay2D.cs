using System;
using System.Collections.Generic;
using System.Numerics;

namespace AtlasPlot.Triangulation
{
    /// <summary>
    /// 2D Delaunay triangulation. Used to build surfaces from scattered (x, y, z) samples: the triangulation is computed in
    /// the XY plane and z rides along. The points are inserted one by one (Bowyer–Watson) along a space-filling curve, each
    /// found by walking from the last one, so the time grows little faster than the number of points: a hundred thousand
    /// take well under a second. The tests that decide the triangles are exact, so points on a regular grid, on a line or
    /// very close to each other are safe.
    /// </summary>
    public static class Delaunay2D
    {
        /// <summary>
        /// Triangulates the points and returns vertex indices, three per triangle, counter-clockwise in XY. Points that are
        /// not finite, or closer to an earlier one than a billionth of the size of the whole, are left out. Triangles with an
        /// edge longer than <paramref name="maxEdgeLength"/> are dropped (useful to carve concave boundaries); by default the
        /// result covers the convex hull.
        /// </summary>
        public static int[] Triangulate(double[] xs, double[] ys, double maxEdgeLength = double.PositiveInfinity)
        {
            if (xs == null || ys == null) throw new ArgumentNullException();
            if (xs.Length != ys.Length) throw new ArgumentException("xs and ys must have the same length");
            var mesh = new Builder(xs, ys);
            if (!mesh.Build()) return new int[0];

            var result = new List<int>(xs.Length * 6);
            double max2 = maxEdgeLength * maxEdgeLength;
            bool all = double.IsInfinity(maxEdgeLength);
            foreach (int[] t in mesh.Triangles())
            {
                if (!all && (Dist2(xs, ys, t[0], t[1]) > max2 || Dist2(xs, ys, t[1], t[2]) > max2 || Dist2(xs, ys, t[2], t[0]) > max2)) continue;
                result.Add(t[0]); result.Add(t[1]); result.Add(t[2]);
            }
            return result.ToArray();
        }

        private static double Dist2(double[] xs, double[] ys, int a, int b)
        {
            double dx = xs[a] - xs[b], dy = ys[a] - ys[b];
            return dx * dx + dy * dy;
        }

        private sealed class Builder
        {
            // The points on a grid of 2^30 steps, where the orientation test fits in 64 bits. The triangles outside the hull
            // share a vertex at infinity (Ghost), so nothing depends on how far a surrounding triangle is.
            private const int Bits = 30;
            private const int Ghost = -1;

            private readonly double[] xs, ys;
            private readonly long[] px, py;
            private readonly List<int> order = new List<int>();

            // triangle t: corners v[3t..3t+2], counter-clockwise; n[3t+k] is the triangle across the edge opposite corner k
            private int[] v = new int[0], n = new int[0], mark = new int[0];
            private int count, stamp, last;
            private readonly Stack<int> free = new Stack<int>();

            public Builder(double[] xs, double[] ys)
            {
                this.xs = xs;
                this.ys = ys;
                px = new long[xs.Length];
                py = new long[xs.Length];
            }

            public bool Build()
            {
                double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
                for (int i = 0; i < xs.Length; i++)
                {
                    if (!Finite(i)) continue;
                    minX = Math.Min(minX, xs[i]); maxX = Math.Max(maxX, xs[i]);
                    minY = Math.Min(minY, ys[i]); maxY = Math.Max(maxY, ys[i]);
                }
                double size = Math.Max(maxX - minX, maxY - minY);
                if (!(size > 0) || double.IsInfinity(size)) return false;

                var keys = new List<long>();
                for (int i = 0; i < xs.Length; i++)
                {
                    if (!Finite(i)) continue;
                    px[i] = (long)Math.Round((xs[i] - minX) / size * (1L << Bits));
                    py[i] = (long)Math.Round((ys[i] - minY) / size * (1L << Bits));
                    order.Add(i);
                    keys.Add(Hilbert(px[i], py[i]));
                }
                int[] sorted = order.ToArray();
                long[] sortKeys = keys.ToArray();
                Array.Sort(sortKeys, sorted);

                // the first triangle: two different points and one that is not in line with them
                int a = sorted[0], b = -1, c = -1;
                foreach (int p in sorted)
                {
                    if (b < 0) { if (px[p] != px[a] || py[p] != py[a]) b = p; }
                    else if (Orient(a, b, p) != 0) { c = p; break; }
                }
                if (c < 0) return false;
                if (Orient(a, b, c) < 0) { int swap = b; b = c; c = swap; }
                int t0 = Add(a, b, c), g0 = Add(Ghost, c, b), g1 = Add(Ghost, a, c), g2 = Add(Ghost, b, a);
                SetNeighbors(t0, g0, g1, g2);
                SetNeighbors(g0, t0, g2, g1);
                SetNeighbors(g1, t0, g0, g2);
                SetNeighbors(g2, t0, g1, g0);
                last = t0;

                foreach (int p in sorted) if (p != a && p != b && p != c) Insert(p);
                return true;
            }

            private bool Finite(int i)
            {
                return !double.IsNaN(xs[i]) && !double.IsInfinity(xs[i]) && !double.IsNaN(ys[i]) && !double.IsInfinity(ys[i]);
            }

            public IEnumerable<int[]> Triangles()
            {
                for (int t = 0; t < count; t++)
                    if (mark[t] >= 0 && v[3 * t] != Ghost && v[3 * t + 1] != Ghost && v[3 * t + 2] != Ghost)
                        yield return new[] { v[3 * t], v[3 * t + 1], v[3 * t + 2] };
            }

            private int Add(int a, int b, int c)
            {
                int t = free.Count > 0 ? free.Pop() : count++;
                if (3 * t + 2 >= v.Length)
                {
                    int size = Math.Max(48, v.Length * 2);
                    Array.Resize(ref v, size);
                    Array.Resize(ref n, size);
                    Array.Resize(ref mark, size / 3);
                }
                v[3 * t] = a; v[3 * t + 1] = b; v[3 * t + 2] = c;
                mark[t] = 0;
                return t;
            }

            private void SetNeighbors(int t, int a, int b, int c) { n[3 * t] = a; n[3 * t + 1] = b; n[3 * t + 2] = c; }

            private readonly List<int> cavity = new List<int>(), created = new List<int>();
            private readonly Dictionary<int, int> byStart = new Dictionary<int, int>();

            private void Insert(int p)
            {
                int t = Locate(p);
                for (int k = 0; k < 3; k++)
                {
                    int c = v[3 * t + k];
                    if (c != Ghost && px[c] == px[p] && py[c] == py[p]) return;   // a duplicate
                }

                // the triangles whose circle holds the point, from the one it is in outwards
                stamp++;
                cavity.Clear();
                cavity.Add(t);
                mark[t] = stamp;
                for (int i = 0; i < cavity.Count; i++)
                    for (int k = 0; k < 3; k++)
                    {
                        int next = n[3 * cavity[i] + k];
                        if (mark[next] == stamp || !InCircle(next, p)) continue;
                        mark[next] = stamp;
                        cavity.Add(next);
                    }

                // a fan from the point to the edges around them
                created.Clear();
                byStart.Clear();
                foreach (int c in cavity)
                    for (int k = 0; k < 3; k++)
                    {
                        int outside = n[3 * c + k];
                        if (mark[outside] == stamp) continue;
                        int a = v[3 * c + (k + 1) % 3], b = v[3 * c + (k + 2) % 3];
                        created.Add(a); created.Add(b); created.Add(outside); created.Add(c);
                    }
                foreach (int c in cavity) mark[c] = -1;
                var fan = new int[created.Count / 4];
                for (int i = 0; i < fan.Length; i++)
                {
                    int a = created[4 * i], b = created[4 * i + 1], outside = created[4 * i + 2], old = created[4 * i + 3];
                    int f = Add(p, a, b);
                    fan[i] = f;
                    n[3 * f] = outside;
                    for (int k = 0; k < 3; k++)
                        if (n[3 * outside + k] == old && v[3 * outside + (k + 1) % 3] == b) { n[3 * outside + k] = f; break; }
                    byStart[a] = f;
                }
                foreach (int f in fan)
                {
                    int next = byStart[v[3 * f + 2]];   // the triangle that starts where this one ends
                    n[3 * f + 1] = next;                // across the edge from b to the point
                    n[3 * next + 2] = f;
                    if (v[3 * f + 1] != Ghost && v[3 * f + 2] != Ghost) last = f;
                }
                foreach (int c in cavity) free.Push(c);
            }

            // walks from the last triangle towards the point
            private int Locate(int p)
            {
                int t = last;
                int turn = 0;
                while (true)
                {
                    int ghost = v[3 * t] == Ghost ? 0 : v[3 * t + 1] == Ghost ? 1 : v[3 * t + 2] == Ghost ? 2 : -1;
                    if (ghost >= 0) return t;   // walked out of the hull: across this edge
                    int next = -1;
                    turn++;
                    for (int j = 0; j < 3; j++)
                    {
                        int k = (j + turn) % 3;
                        if (Orient(v[3 * t + (k + 1) % 3], v[3 * t + (k + 2) % 3], p) < 0) { next = n[3 * t + k]; break; }
                    }
                    if (next < 0) return t;
                    t = next;
                }
            }

            private int Orient(int a, int b, int c)
            {
                long d = (px[b] - px[a]) * (py[c] - py[a]) - (py[b] - py[a]) * (px[c] - px[a]);
                return Math.Sign(d);
            }

            // strictly inside the circle through the corners; for a triangle outside the hull, beyond its edge or on it
            private bool InCircle(int t, int p)
            {
                int a = v[3 * t], b = v[3 * t + 1], c = v[3 * t + 2];
                if (a == Ghost || b == Ghost || c == Ghost)
                {
                    while (a != Ghost) { int s = a; a = b; b = c; c = s; }
                    int side = Orient(b, c, p);
                    if (side != 0) return side > 0;
                    // in line with the edge: between its ends
                    return (px[p] - px[b]) * (px[p] - px[c]) + (py[p] - py[b]) * (py[p] - py[c]) < 0;
                }
                long ax = px[a] - px[p], ay = py[a] - py[p], bx = px[b] - px[p], by = py[b] - py[p], cx = px[c] - px[p], cy = py[c] - py[p];
                long bc = bx * cy - by * cx, ca = cx * ay - cy * ax, ab = ax * by - ay * bx;
                long a2 = ax * ax + ay * ay, b2 = bx * bx + by * by, c2 = cx * cx + cy * cy;
                double da = (double)a2 * bc, db = (double)b2 * ca, dc = (double)c2 * ab;
                double det = da + db + dc;
                if (Math.Abs(det) > 1e-14 * (Math.Abs(da) + Math.Abs(db) + Math.Abs(dc))) return det > 0;
                return (new BigInteger(a2) * bc + new BigInteger(b2) * ca + new BigInteger(c2) * ab).Sign > 0;   // too close to call
            }

            // the place of a point along Hilbert's curve, which keeps neighbors close
            private static long Hilbert(long x, long y)
            {
                long d = 0;
                for (long s = 1L << Bits; s > 0; s >>= 1)
                {
                    long rx = (x & s) != 0 ? 1 : 0, ry = (y & s) != 0 ? 1 : 0;
                    d = (d << 2) | ((3 * rx) ^ ry);
                    if (ry != 0) continue;
                    if (rx != 0) { x = (2L << Bits) - 1 - x; y = (2L << Bits) - 1 - y; }
                    long swap = x; x = y; y = swap;
                }
                return d;
            }
        }
    }
}
