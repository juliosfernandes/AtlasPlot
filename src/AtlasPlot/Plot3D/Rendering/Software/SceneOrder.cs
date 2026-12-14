using System;
using System.Collections.Generic;
using Pixel = ScottPlot.Pixel;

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
        /// <summary>
        /// Buffers kept by a backend from frame to frame, so sorting a scene of thousands of triangles allocates
        /// almost nothing (the garbage collector of WebAssembly is slow).
        /// </summary>
        internal sealed class Scratch
        {
            public float[] MinX = new float[0], MaxX = new float[0], MinY = new float[0], MaxY = new float[0];
            public float[] MinZ = new float[0], MaxZ = new float[0], LoZ = new float[0], HiZ = new float[0];
            public int[] C0x = new int[0], C0y = new int[0], Stamp = new int[0], Tri = new int[0];
            public bool[] Delayed = new bool[0];
            // the grid as compressed rows: the triangles of cell c are Items[Start[c] .. Start[c + 1]), twice, sorted by
            // loZ (pair search) and by minZ (delayed triangles)
            public int[] Start = new int[0], Fill = new int[0], ByLo = new int[0], ByMin = new int[0];
            public float[] LoKeys = new float[0], MinKeys = new float[0];
            public double[] Planes = new double[0];
            public readonly HashSet<long> EdgeSet = new HashSet<long>();
            public readonly List<long> Edges = new List<long>();
            public readonly Stack<int> Work = new Stack<int>();
            // the topological sort
            public int[] Indegree = new int[0], SuccStart = new int[0], Succ = new int[0], Stream = new int[0];
            public double[] Depth = new double[0];
            public long[] Sequence = new long[0];
            public bool[] Emitted = new bool[0];
            public readonly List<int> HeapData = new List<int>();

            public static void Ensure<T>(ref T[] array, int size)
            {
                if (array.Length < size) array = new T[Math.Max(size, array.Length * 3 / 2)];
            }
        }

        /// <summary>Appends the primitives of <paramref name="scene"/> to <paramref name="output"/> in paint order.</summary>
        public static void Sort(List<Primitive2D> scene, int viewportHeight, IntersectionStats stats, Scratch s, List<Primitive2D> output)
        {
            int n = scene.Count;
            float depthScale = Math.Max(1, viewportHeight) * 0.5f;   // depth in pixel-like units
            // triangles of the deferred meshes, plus line segments with per-vertex depth (a late triangle must not
            // cover a line in front of it)
            Scratch.Ensure(ref s.Tri, n);
            int m = 0;
            for (int i = 0; i < n; i++)
                if (scene[i].HasVertexDepth && (scene[i].Kind == Primitive2DKind.Line || scene[i].MeshId >= 0)) s.Tri[m++] = i;

            Scratch.Ensure(ref s.Indegree, n);
            Array.Clear(s.Indegree, 0, n);
            s.Edges.Clear();
            s.EdgeSet.Clear();
            s.Work.Clear();
            if (m > 1) BuildConstraints(scene, m, depthScale, s, stats);

            // the constraints as compressed rows: successors of k are Succ[SuccStart[k] .. SuccStart[k + 1])
            Scratch.Ensure(ref s.SuccStart, n + 1);
            Array.Clear(s.SuccStart, 0, n + 1);
            foreach (long e in s.Edges) s.SuccStart[(int)(e >> 32) + 1]++;
            for (int k = 0; k < n; k++) s.SuccStart[k + 1] += s.SuccStart[k];
            Scratch.Ensure(ref s.Succ, s.Edges.Count);
            Scratch.Ensure(ref s.Fill, n);
            Array.Copy(s.SuccStart, s.Fill, n);
            foreach (long e in s.Edges) s.Succ[s.Fill[(int)(e >> 32)]++] = (int)(uint)e;
            int[] indegree = s.Indegree, succStart = s.SuccStart, succ = s.Succ;

            // Kahn's algorithm, merged with one sort by depth: the stream gives far-to-near order; a primitive that
            // still waits for a predecessor is skipped and, once released, comes back through a small heap
            Scratch.Ensure(ref s.Depth, n);
            Scratch.Ensure(ref s.Sequence, n);
            Scratch.Ensure(ref s.Stream, n);
            Scratch.Ensure(ref s.Emitted, n);
            double[] depth = s.Depth;
            long[] sequence = s.Sequence;
            int[] stream = s.Stream;
            bool[] emitted = s.Emitted;
            for (int i = 0; i < n; i++) { depth[i] = scene[i].Depth; sequence[i] = scene[i].Order; stream[i] = i; emitted[i] = false; }
            Array.Sort(stream, 0, n, new FarFirst(depth, sequence));

            var heap = new Heap(depth, sequence, s.HeapData);
            int next = 0, done = 0;
            while (done < n)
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
                output.Add(scene[k]);
                done++;
                for (int e = succStart[k]; e < succStart[k + 1]; e++)
                {
                    int s2 = succ[e];
                    if (!emitted[s2] && --indegree[s2] == 0) heap.Push(s2);
                }
            }
        }

        /// <summary>Far to near, then call order.</summary>
        private sealed class FarFirst : IComparer<int>
        {
            private readonly double[] depth;
            private readonly long[] sequence;
            public FarFirst(double[] depth, long[] sequence) { this.depth = depth; this.sequence = sequence; }
            public int Compare(int p, int q) { return depth[p] != depth[q] ? depth[q].CompareTo(depth[p]) : sequence[p].CompareTo(sequence[q]); }
        }

        private static void BuildConstraints(List<Primitive2D> scene, int m, float depthScale, Scratch s, IntersectionStats stats)
        {
            Scratch.Ensure(ref s.MinX, m); Scratch.Ensure(ref s.MaxX, m); Scratch.Ensure(ref s.MinY, m); Scratch.Ensure(ref s.MaxY, m);
            Scratch.Ensure(ref s.MinZ, m); Scratch.Ensure(ref s.MaxZ, m); Scratch.Ensure(ref s.LoZ, m); Scratch.Ensure(ref s.HiZ, m);
            Scratch.Ensure(ref s.C0x, m); Scratch.Ensure(ref s.C0y, m); Scratch.Ensure(ref s.Stamp, m); Scratch.Ensure(ref s.Delayed, m);
            float[] minX = s.MinX, maxX = s.MaxX, minY = s.MinY, maxY = s.MaxY, minZ = s.MinZ, maxZ = s.MaxZ, loZ = s.LoZ, hiZ = s.HiZ;
            int[] tri = s.Tri;
            Scratch.Ensure(ref s.Planes, 7 * m);
            double[] planes = s.Planes;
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
                s.Delayed[k] = false;
                s.Stamp[k] = 0;
                SetPlane(p, depthScale, planes, k);
            }
            float cell = (float)Math.Max(4, 2 * sumSize / m);
            int cols = Math.Max(1, Math.Min(512, (int)Math.Ceiling((gx1 - gx0) / cell) + 1));
            int rows = Math.Max(1, Math.Min(512, (int)Math.Ceiling((gy1 - gy0) / cell) + 1));
            float cw = (gx1 - gx0) / cols + 1e-3f, ch = (gy1 - gy0) / rows + 1e-3f;

            // the grid: count, then fill (each cell keeps the triangles in index order, like the lists it replaces)
            int cellCount = cols * rows;
            Scratch.Ensure(ref s.Start, cellCount + 1);
            Array.Clear(s.Start, 0, cellCount + 1);
            int[] start = s.Start, c0x = s.C0x, c0y = s.C0y;
            for (int k = 0; k < m; k++)
            {
                int ax = Clamp((int)((minX[k] - gx0) / cw), cols), bx = Clamp((int)((maxX[k] - gx0) / cw), cols);
                int ay = Clamp((int)((minY[k] - gy0) / ch), rows), by = Clamp((int)((maxY[k] - gy0) / ch), rows);
                c0x[k] = ax; c0y[k] = ay;
                for (int y = ay; y <= by; y++)
                    for (int x = ax; x <= bx; x++) start[y * cols + x + 1]++;
            }
            for (int c = 0; c < cellCount; c++) start[c + 1] += start[c];
            int total = start[cellCount];
            Scratch.Ensure(ref s.Fill, cellCount);
            Scratch.Ensure(ref s.ByLo, total); Scratch.Ensure(ref s.ByMin, total);
            Scratch.Ensure(ref s.LoKeys, total); Scratch.Ensure(ref s.MinKeys, total);
            int[] fill = s.Fill, byLo = s.ByLo, byMin = s.ByMin;
            float[] loKeys = s.LoKeys, minKeys = s.MinKeys;
            Array.Copy(start, fill, cellCount);
            for (int k = 0; k < m; k++)
            {
                int ax = c0x[k], bx = Clamp((int)((maxX[k] - gx0) / cw), cols);
                int ay = c0y[k], by = Clamp((int)((maxY[k] - gy0) / ch), rows);
                for (int y = ay; y <= by; y++)
                    for (int x = ax; x <= bx; x++)
                    {
                        int at = fill[y * cols + x]++;
                        byLo[at] = k; loKeys[at] = loZ[k];
                        byMin[at] = k; minKeys[at] = minZ[k];
                    }
            }

            // 1) pairs of different meshes whose depth ranges overlap: the plane tests decide the order
            for (int cy = 0; cy < rows; cy++)
                for (int cx = 0; cx < cols; cx++)
                {
                    int c = cy * cols + cx, from = start[c], count = start[c + 1] - from;
                    if (count < 2) continue;
                    // sweep along depth: only pairs whose depth ranges overlap are visited
                    Array.Sort(loKeys, byLo, from, count);
                    for (int u = from; u < from + count; u++)
                    {
                        int i = byLo[u];
                        var pi = scene[tri[i]];
                        for (int v = u + 1; v < from + count && loKeys[v] < hiZ[i]; v++)
                        {
                            int j = byLo[v];
                            var pj = scene[tri[j]];
                            if (pi.MeshId == pj.MeshId || pi.MeshId < 0 || pj.MeshId < 0) continue;   // triangles of different meshes
                            // test each pair once: in the first cell both boxes share
                            if (Math.Max(c0x[i], c0x[j]) != cx || Math.Max(c0y[i], c0y[j]) != cy) continue;
                            if (minX[i] >= maxX[j] || minX[j] >= maxX[i] || minY[i] >= maxY[j] || minY[j] >= maxY[i]) continue;
                            stats.OrderPairs++;
                            if (!TrianglesOverlap(pi, pj)) continue;
                            // Newell's tests: i is behind j if i lies entirely on the far side of j's plane, or j lies
                            // entirely on the near side of i's plane (crossings were split, so one of them holds)
                            if (minZ[i] >= maxZ[j]) AddEdge(i, j, s, stats);
                            else if (minZ[j] >= maxZ[i]) AddEdge(j, i, s, stats);
                            else if (Side(pi, j, planes, depthScale) > 0 || Side(pj, i, planes, depthScale) < 0) AddEdge(i, j, s, stats);
                            else if (Side(pj, i, planes, depthScale) > 0 || Side(pi, j, planes, depthScale) < 0) AddEdge(j, i, s, stats);
                            else stats.OrderUndecided++;
                        }
                    }
                }
            if (s.Work.Count == 0) return;

            // 2) a triangle with a predecessor may be painted later than the depth order would; every triangle it
            // overlaps that lies entirely nearer then needs an explicit edge too (and becomes delayed in turn).
            // Each cell nearest first: a delayed triangle only looks at the triangles that start in front of its back.
            for (int c = 0; c < cellCount; c++)
                if (start[c + 1] - start[c] > 1) Array.Sort(minKeys, byMin, start[c], start[c + 1] - start[c]);
            int[] stamp = s.Stamp;
            int round = 0;
            while (s.Work.Count > 0)
            {
                int i = s.Work.Pop();
                var pi = scene[tri[i]];
                round++;
                int ax = c0x[i], bx = Clamp((int)((maxX[i] - gx0) / cw), cols);
                int ay = c0y[i], by = Clamp((int)((maxY[i] - gy0) / ch), rows);
                for (int y = ay; y <= by; y++)
                    for (int x = ax; x <= bx; x++)
                    {
                        int c = y * cols + x;
                        for (int v = start[c], end = start[c + 1]; v < end; v++)
                        {
                            if (maxZ[i] <= minKeys[v]) break;   // j and the rest entirely farther: painting i late is right
                            int j = byMin[v];
                            if (stamp[j] == round || j == i) continue;
                            stamp[j] = round;
                            if (minX[i] >= maxX[j] || minX[j] >= maxX[i] || minY[i] >= maxY[j] || minY[j] >= maxY[i]) continue;
                            var pj = scene[tri[j]];
                            if (pi.Kind == Primitive2DKind.Line && pj.Kind == Primitive2DKind.Line) continue;
                            if (!TrianglesOverlap(pi, pj)) continue;
                            if (minZ[i] >= maxZ[j]) AddEdge(i, j, s, stats);
                            // depth ranges overlap (other mesh, or self-occlusion): the plane tests decide
                            else if (Side(pi, j, planes, depthScale) > 0 || Side(pj, i, planes, depthScale) < 0) AddEdge(i, j, s, stats);
                            else if (Side(pj, i, planes, depthScale) > 0 || Side(pi, j, planes, depthScale) < 0) AddEdge(j, i, s, stats);
                        }
                    }
            }
        }

        private static void AddEdge(int behind, int front, Scratch s, IntersectionStats stats)
        {
            if (!s.EdgeSet.Add(((long)behind << 32) | (uint)front)) return;
            int first = s.Tri[behind], second = s.Tri[front];
            s.Edges.Add(((long)first << 32) | (uint)second);
            s.Indegree[second]++;
            stats.OrderConstraints++;
            if (!s.Delayed[front]) { s.Delayed[front] = true; s.Work.Push(front); }
        }

        /// <summary>
        /// +1 if every vertex of <paramref name="a"/> lies on the far side of <paramref name="b"/>'s plane (or on it),
        /// -1 if every vertex lies on the near side (or on it), 0 otherwise (straddles, or b is edge-on).
        /// </summary>
        private static int Side(Primitive2D a, int b, double[] planes, float s)
        {
            int o = 7 * b;
            double eps = planes[o + 6];
            if (eps < 0) return 0;   // edge-on: no useful plane
            double bx0 = planes[o], by0 = planes[o + 1], bz0 = planes[o + 2], nx = planes[o + 3], ny = planes[o + 4], nz = planes[o + 5];
            double d0 = nx * (a.P0.X - bx0) + ny * (a.P0.Y - by0) + nz * (a.Z0 * s - bz0);
            double d1 = nx * (a.P1.X - bx0) + ny * (a.P1.Y - by0) + nz * (a.Z1 * s - bz0);
            double d2 = nx * (a.P2.X - bx0) + ny * (a.P2.Y - by0) + nz * (a.Z2 * s - bz0);
            bool far = d0 >= -eps && d1 >= -eps && d2 >= -eps;
            bool near = d0 <= eps && d1 <= eps && d2 <= eps;
            if (far && near) return 0;   // coplanar
            return far ? 1 : (near ? -1 : 0);
        }

        /// <summary>
        /// The plane of <paramref name="b"/> in (pixel x, pixel y, depth × s), normal towards +depth (far), once per
        /// frame for every candidate: point, normal, tolerance (negative when edge-on: no useful plane).
        /// </summary>
        private static void SetPlane(Primitive2D b, float s, double[] planes, int k)
        {
            int o = 7 * k;
            double bx0 = b.P0.X, by0 = b.P0.Y, bz0 = b.Z0 * s;
            double ux = b.P1.X - bx0, uy = b.P1.Y - by0, uz = b.Z1 * s - bz0;
            double vx = b.P2.X - bx0, vy = b.P2.Y - by0, vz = b.Z2 * s - bz0;
            double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
            double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (length <= 0 || Math.Abs(nz) < 1e-9 * length) { planes[o + 6] = -1; return; }
            if (nz < 0) { nx = -nx; ny = -ny; nz = -nz; }
            planes[o] = bx0; planes[o + 1] = by0; planes[o + 2] = bz0;
            planes[o + 3] = nx; planes[o + 4] = ny; planes[o + 5] = nz;
            planes[o + 6] = 1e-4 * length;
        }

        /// <summary>Do the two screen triangles overlap with positive area (separating axis test on their edges)?</summary>
        private static bool TrianglesOverlap(Primitive2D a, Primitive2D b)
        {
            return !Separated(a, b) && !Separated(b, a);
        }

        private static bool Separated(Primitive2D a, Primitive2D b)
        {
            // no arrays: this runs for every candidate pair, thousands of times a frame
            float ax0 = a.P0.X, ay0 = a.P0.Y, ax1 = a.P1.X, ay1 = a.P1.Y, ax2 = a.P2.X, ay2 = a.P2.Y;
            double orient = Cross(ax0, ay0, ax1, ay1, ax2, ay2);
            if (Math.Abs(orient) < 1e-9)
            {
                // a segment: separated if the other shape lies strictly on one side of its line
                int pos = 0, neg = 0;
                for (int k = 0; k < 3; k++)
                {
                    Pixel q = k == 0 ? b.P0 : (k == 1 ? b.P1 : b.P2);
                    double c = Cross(ax0, ay0, ax1, ay1, q.X, q.Y);
                    if (c > 1e-6) pos++; else if (c < -1e-6) neg++; else return false;
                }
                return pos == 3 || neg == 3;
            }
            return Outside(ax0, ay0, ax1, ay1, b, orient) || Outside(ax1, ay1, ax2, ay2, b, orient) || Outside(ax2, ay2, ax0, ay0, b, orient);
        }

        // every vertex of b on the outer side of the edge p→q (or on it) of a triangle of orientation orient
        private static bool Outside(float px, float py, float qx, float qy, Primitive2D b, double orient)
        {
            return Cross(px, py, qx, qy, b.P0.X, b.P0.Y) * orient <= 1e-6
                && Cross(px, py, qx, qy, b.P1.X, b.P1.Y) * orient <= 1e-6
                && Cross(px, py, qx, qy, b.P2.X, b.P2.Y) * orient <= 1e-6;
        }

        private static double Cross(float ax, float ay, float bx, float by, float cx, float cy)
        {
            return (double)(bx - ax) * (cy - ay) - (double)(by - ay) * (cx - ax);
        }

        private static int Clamp(int v, int count) { return v < 0 ? 0 : (v >= count ? count - 1 : v); }

        /// <summary>Max-heap by depth (farthest first), then call order.</summary>
        private sealed class Heap
        {
            private readonly double[] depth;
            private readonly long[] sequence;
            private readonly List<int> data;
            public Heap(double[] depth, long[] sequence, List<int> data) { this.depth = depth; this.sequence = sequence; this.data = data; data.Clear(); }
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
