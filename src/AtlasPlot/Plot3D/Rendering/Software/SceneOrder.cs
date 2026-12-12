using System;
using System.Collections.Generic;

namespace AtlasPlot.Plot3D.Rendering.Software
{
    /// <summary>
    /// Paint order of the scene layer that respects real front/back relations between triangles of different meshes
    /// (Newell-style): sorting by the center depth alone fails where two surfaces come close (around crossings), a
    /// large triangle of one surface can have its center behind a small triangle of the other that it covers.
    /// <list type="number">
    /// <item>A screen grid finds pairs of triangles from different meshes whose boxes overlap on screen and whose depth
    /// ranges overlap.</item>
    /// <item>A plane test decides which one is behind (conclusive because crossings were split before).</item>
    /// <item>A topological sort applies those relations; everything else keeps the depth order (far to near).
    /// Cycles, if any, are broken by depth.</item>
    /// </list>
    /// Positions are compared in (pixel x, pixel y, depth) space: an affine image of normalized device coordinates,
    /// where planes stay planes and the view direction is +depth, for orthographic and perspective cameras alike.
    /// </summary>
    internal static class SceneOrder
    {
        public static List<Primitive2D> Sort(List<Primitive2D> scene, int viewportHeight, IntersectionStats stats)
        {
            int n = scene.Count;
            float depthScale = Math.Max(1, viewportHeight) * 0.5f;   // depth in pixel-like units
            var tri = new List<int>();
            // triangles of the deferred meshes, plus line segments with per-vertex depth (a late triangle must not
            // cover a line in front of it)
            for (int i = 0; i < n; i++)
                if (scene[i].HasVertexDepth && (scene[i].Kind == Primitive2DKind.Line || scene[i].MeshId >= 0)) tri.Add(i);

            var successors = new List<int>[n];
            var indegree = new int[n];
            if (tri.Count > 1) BuildConstraints(scene, tri, depthScale, successors, indegree, stats);

            // Kahn's algorithm, merged with one sort by depth: the stream gives far-to-near order; a primitive that
            // still waits for a predecessor is skipped and, once released, comes back through a small heap
            var depth = new double[n];
            var sequence = new long[n];
            for (int i = 0; i < n; i++) { depth[i] = scene[i].Depth; sequence[i] = scene[i].Order; }
            var stream = new int[n];
            for (int i = 0; i < n; i++) stream[i] = i;
            Array.Sort(stream, (p, q) => depth[p] != depth[q] ? depth[q].CompareTo(depth[p]) : sequence[p].CompareTo(sequence[q]));

            var heap = new Heap(depth, sequence);
            var result = new List<Primitive2D>(n);
            var emitted = new bool[n];
            int next = 0;
            while (result.Count < n)
            {
                while (next < n && (emitted[stream[next]] || indegree[stream[next]] > 0)) next++;
                int k;
                if (next < n && (heap.Count == 0 || !heap.Before(heap.Peek(), stream[next]))) k = stream[next++];
                else if (heap.Count > 0) k = heap.Pop();
                else
                {
                    // a cycle: release the farthest remaining primitive
                    k = -1;
                    for (int i = 0; i < n; i++) if (!emitted[stream[i]]) { k = stream[i]; break; }
                    stats.OrderCycles++;
                }
                if (emitted[k]) continue;
                emitted[k] = true;
                result.Add(scene[k]);
                if (successors[k] == null) continue;
                foreach (int s2 in successors[k])
                    if (!emitted[s2] && --indegree[s2] == 0) heap.Push(s2);
            }
            return result;
        }

        private static void BuildConstraints(List<Primitive2D> scene, List<int> tri, float depthScale,
                                             List<int>[] successors, int[] indegree, IntersectionStats stats)
        {
            int m = tri.Count;
            var minX = new float[m]; var maxX = new float[m]; var minY = new float[m]; var maxY = new float[m];
            var minZ = new float[m]; var maxZ = new float[m]; var loZ = new float[m]; var hiZ = new float[m];
            double sumSize = 0;
            float gx0 = float.MaxValue, gy0 = float.MaxValue, gx1 = float.MinValue, gy1 = float.MinValue;
            for (int k = 0; k < m; k++)
            {
                var p = scene[tri[k]];
                minX[k] = Math.Min(p.P0.X, Math.Min(p.P1.X, p.P2.X)); maxX[k] = Math.Max(p.P0.X, Math.Max(p.P1.X, p.P2.X));
                minY[k] = Math.Min(p.P0.Y, Math.Min(p.P1.Y, p.P2.Y)); maxY[k] = Math.Max(p.P0.Y, Math.Max(p.P1.Y, p.P2.Y));
                // minZ/maxZ: true geometry (decides who is behind). loZ/hiZ also cover the range shifted by the mesh's
                // push-back bias, which the sort key (Depth) carries: pairs outside that window are already in order
                minZ[k] = Math.Min(p.Z0, Math.Min(p.Z1, p.Z2)); maxZ[k] = Math.Max(p.Z0, Math.Max(p.Z1, p.Z2));
                float bias = (float)(p.Depth - (p.Z0 + p.Z1 + p.Z2) / 3.0);
                loZ[k] = Math.Min(minZ[k], minZ[k] + bias); hiZ[k] = Math.Max(maxZ[k], maxZ[k] + bias);
                sumSize += Math.Max(maxX[k] - minX[k], maxY[k] - minY[k]);
                gx0 = Math.Min(gx0, minX[k]); gy0 = Math.Min(gy0, minY[k]); gx1 = Math.Max(gx1, maxX[k]); gy1 = Math.Max(gy1, maxY[k]);
            }
            float cell = (float)Math.Max(4, 2 * sumSize / m);
            int cols = Math.Max(1, Math.Min(512, (int)Math.Ceiling((gx1 - gx0) / cell) + 1));
            int rows = Math.Max(1, Math.Min(512, (int)Math.Ceiling((gy1 - gy0) / cell) + 1));
            float cw = (gx1 - gx0) / cols + 1e-3f, ch = (gy1 - gy0) / rows + 1e-3f;
            var cells = new List<int>[cols * rows];
            var c0x = new int[m]; var c0y = new int[m];
            for (int k = 0; k < m; k++)
            {
                int ax = Clamp((int)((minX[k] - gx0) / cw), cols), bx = Clamp((int)((maxX[k] - gx0) / cw), cols);
                int ay = Clamp((int)((minY[k] - gy0) / ch), rows), by = Clamp((int)((maxY[k] - gy0) / ch), rows);
                c0x[k] = ax; c0y[k] = ay;
                for (int y = ay; y <= by; y++)
                    for (int x = ax; x <= bx; x++)
                    {
                        int c = y * cols + x;
                        if (cells[c] == null) cells[c] = new List<int>();
                        cells[c].Add(k);
                    }
            }

            // 1) pairs of different meshes whose depth ranges overlap: the plane tests decide the order
            var edgeSet = new HashSet<long>();
            var delayed = new bool[m];
            var work = new Stack<int>();
            for (int cy = 0; cy < rows; cy++)
                for (int cx = 0; cx < cols; cx++)
                {
                    var list = cells[cy * cols + cx];
                    if (list == null || list.Count < 2) continue;
                    // sweep along depth: only pairs whose depth ranges overlap are visited
                    var byNear = list.ToArray();
                    Array.Sort(byNear, (p, q) => loZ[p].CompareTo(loZ[q]));
                    for (int u = 0; u < byNear.Length; u++)
                    {
                        int i = byNear[u];
                        var pi = scene[tri[i]];
                        for (int v = u + 1; v < byNear.Length && loZ[byNear[v]] < hiZ[i]; v++)
                        {
                            int j = byNear[v];
                            var pj = scene[tri[j]];
                            if (pi.MeshId == pj.MeshId || pi.MeshId < 0 || pj.MeshId < 0) continue;   // triangles of different meshes
                            // test each pair once: in the first cell both boxes share
                            if (Math.Max(c0x[i], c0x[j]) != cx || Math.Max(c0y[i], c0y[j]) != cy) continue;
                            if (minX[i] >= maxX[j] || minX[j] >= maxX[i] || minY[i] >= maxY[j] || minY[j] >= maxY[i]) continue;
                            stats.OrderPairs++;
                            if (!TrianglesOverlap(pi, pj)) continue;
                            // Newell's tests: i is behind j if i lies entirely on the far side of j's plane, or j lies
                            // entirely on the near side of i's plane (crossings were split, so one of them holds)
                            if (minZ[i] >= maxZ[j]) AddEdge(i, j, edgeSet, tri, successors, indegree, delayed, work, stats);
                            else if (minZ[j] >= maxZ[i]) AddEdge(j, i, edgeSet, tri, successors, indegree, delayed, work, stats);
                            else if (Side(pi, pj, depthScale) > 0 || Side(pj, pi, depthScale) < 0) AddEdge(i, j, edgeSet, tri, successors, indegree, delayed, work, stats);
                            else if (Side(pj, pi, depthScale) > 0 || Side(pi, pj, depthScale) < 0) AddEdge(j, i, edgeSet, tri, successors, indegree, delayed, work, stats);
                            else stats.OrderUndecided++;
                        }
                    }
                }

            // 2) a triangle with a predecessor may be painted later than the depth order would; every triangle it
            // overlaps that lies entirely nearer then needs an explicit edge too (and becomes delayed in turn)
            var stamp = new int[m];
            int round = 0;
            while (work.Count > 0)
            {
                int i = work.Pop();
                var pi = scene[tri[i]];
                round++;
                int ax = Clamp((int)((minX[i] - gx0) / cw), cols), bx = Clamp((int)((maxX[i] - gx0) / cw), cols);
                int ay = Clamp((int)((minY[i] - gy0) / ch), rows), by = Clamp((int)((maxY[i] - gy0) / ch), rows);
                for (int y = ay; y <= by; y++)
                    for (int x = ax; x <= bx; x++)
                    {
                        var list = cells[y * cols + x];
                        if (list == null) continue;
                        foreach (int j in list)
                        {
                            if (stamp[j] == round || j == i) continue;
                            stamp[j] = round;
                            if (maxZ[i] <= minZ[j]) continue;   // j entirely farther: painting i late is right
                            if (minX[i] >= maxX[j] || minX[j] >= maxX[i] || minY[i] >= maxY[j] || minY[j] >= maxY[i]) continue;
                            var pj = scene[tri[j]];
                            if (pi.Kind == Primitive2DKind.Line && pj.Kind == Primitive2DKind.Line) continue;
                            if (!TrianglesOverlap(pi, pj)) continue;
                            if (minZ[i] >= maxZ[j]) AddEdge(i, j, edgeSet, tri, successors, indegree, delayed, work, stats);
                            // depth ranges overlap (other mesh, or self-occlusion): the plane tests decide
                            else if (Side(pi, pj, depthScale) > 0 || Side(pj, pi, depthScale) < 0) AddEdge(i, j, edgeSet, tri, successors, indegree, delayed, work, stats);
                            else if (Side(pj, pi, depthScale) > 0 || Side(pi, pj, depthScale) < 0) AddEdge(j, i, edgeSet, tri, successors, indegree, delayed, work, stats);
                        }
                    }
            }
        }

        private static void AddEdge(int behind, int front, HashSet<long> edgeSet, List<int> tri, List<int>[] successors,
                                    int[] indegree, bool[] delayed, Stack<int> work, IntersectionStats stats)
        {
            if (!edgeSet.Add(((long)behind << 32) | (uint)front)) return;
            int first = tri[behind], second = tri[front];
            if (successors[first] == null) successors[first] = new List<int>(2);
            successors[first].Add(second);
            indegree[second]++;
            stats.OrderConstraints++;
            if (!delayed[front]) { delayed[front] = true; work.Push(front); }
        }

        /// <summary>
        /// +1 if every vertex of <paramref name="a"/> lies on the far side of <paramref name="b"/>'s plane (or on it),
        /// -1 if every vertex lies on the near side (or on it), 0 otherwise (straddles, or b is edge-on).
        /// </summary>
        private static int Side(Primitive2D a, Primitive2D b, float s)
        {
            double bx0 = b.P0.X, by0 = b.P0.Y, bz0 = b.Z0 * s;
            double ux = b.P1.X - bx0, uy = b.P1.Y - by0, uz = b.Z1 * s - bz0;
            double vx = b.P2.X - bx0, vy = b.P2.Y - by0, vz = b.Z2 * s - bz0;
            double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
            double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (length <= 0 || Math.Abs(nz) < 1e-9 * length) return 0;   // edge-on: no useful plane
            if (nz < 0) { nx = -nx; ny = -ny; nz = -nz; }                  // normal towards +depth (far)
            double eps = 1e-4 * length;
            double d0 = nx * (a.P0.X - bx0) + ny * (a.P0.Y - by0) + nz * (a.Z0 * s - bz0);
            double d1 = nx * (a.P1.X - bx0) + ny * (a.P1.Y - by0) + nz * (a.Z1 * s - bz0);
            double d2 = nx * (a.P2.X - bx0) + ny * (a.P2.Y - by0) + nz * (a.Z2 * s - bz0);
            bool far = d0 >= -eps && d1 >= -eps && d2 >= -eps;
            bool near = d0 <= eps && d1 <= eps && d2 <= eps;
            if (far && near) return 0;   // coplanar
            return far ? 1 : (near ? -1 : 0);
        }

        /// <summary>Do the two screen triangles overlap with positive area (separating axis test on their edges)?</summary>
        private static bool TrianglesOverlap(Primitive2D a, Primitive2D b)
        {
            return !Separated(a, b) && !Separated(b, a);
        }

        private static bool Separated(Primitive2D a, Primitive2D b)
        {
            Pixel[] pa = { a.P0, a.P1, a.P2 }, pb = { b.P0, b.P1, b.P2 };
            double orient = Cross(pa[0], pa[1], pa[2]);
            if (Math.Abs(orient) < 1e-9)
            {
                // a segment: separated if the other shape lies strictly on one side of its line
                int pos = 0, neg = 0;
                for (int k = 0; k < 3; k++)
                {
                    double c = Cross(pa[0], pa[1], pb[k]);
                    if (c > 1e-6) pos++; else if (c < -1e-6) neg++; else return false;
                }
                return pos == 3 || neg == 3;
            }
            for (int e = 0; e < 3; e++)
            {
                Pixel p = pa[e], q = pa[(e + 1) % 3];
                bool allOutside = true;
                for (int k = 0; k < 3; k++)
                    if (Cross(p, q, pb[k]) * orient > 1e-6) { allOutside = false; break; }
                if (allOutside) return true;
            }
            return false;
        }

        private static double Cross(Pixel a, Pixel b, Pixel c) { return (double)(b.X - a.X) * (c.Y - a.Y) - (double)(b.Y - a.Y) * (c.X - a.X); }
        private static int Clamp(int v, int count) { return v < 0 ? 0 : (v >= count ? count - 1 : v); }

        /// <summary>Max-heap by depth (farthest first), then call order.</summary>
        private sealed class Heap
        {
            private readonly double[] depth;
            private readonly long[] sequence;
            private readonly List<int> data = new List<int>();
            public Heap(double[] depth, long[] sequence) { this.depth = depth; this.sequence = sequence; }
            public int Count { get { return data.Count; } }
            public int Peek() { return data[0]; }

            public bool Before(int a, int b)
            {
                if (depth[a] != depth[b]) return depth[a] > depth[b];
                return sequence[a] < sequence[b];
            }

            public void Push(int v)
            {
                data.Add(v);
                int i = data.Count - 1;
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (!Before(data[i], data[parent])) break;
                    int t = data[i]; data[i] = data[parent]; data[parent] = t;
                    i = parent;
                }
            }

            public int Pop()
            {
                int top = data[0];
                int last = data[data.Count - 1];
                data.RemoveAt(data.Count - 1);
                if (data.Count > 0)
                {
                    data[0] = last;
                    int i = 0;
                    while (true)
                    {
                        int l = 2 * i + 1, r = l + 1, best = i;
                        if (l < data.Count && Before(data[l], data[best])) best = l;
                        if (r < data.Count && Before(data[r], data[best])) best = r;
                        if (best == i) break;
                        int t = data[i]; data[i] = data[best]; data[best] = t;
                        i = best;
                    }
                }
                return top;
            }
        }
    }
}
