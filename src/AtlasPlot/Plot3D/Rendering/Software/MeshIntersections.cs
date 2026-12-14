using System;
using System.Collections.Generic;

namespace AtlasPlot.Plot3D.Rendering.Software
{
    /// <summary>Cost and effect of resolving intersections in the last frame of a software backend.</summary>
    internal sealed class IntersectionStats
    {
        /// <summary>Scene triangles considered.</summary>
        public int Triangles;
        /// <summary>Hierarchies (re)built this frame (data changed).</summary>
        public int BuiltMeshes;
        /// <summary>Mesh pairs searched this frame (others came from the cache).</summary>
        public int ComputedPairs;
        /// <summary>Exact triangle–triangle tests.</summary>
        public long TestedTrianglePairs;
        /// <summary>Crossing triangle pairs.</summary>
        public int Crossings;
        /// <summary>Triangles split.</summary>
        public int SplitTriangles;
        /// <summary>Triangles emitted in their place.</summary>
        public int EmittedPieces;
        /// <summary>Hierarchies + search (0 when everything was cached).</summary>
        public double SearchMilliseconds;
        /// <summary>Search + splitting + projection of all scene triangles.</summary>
        public double TotalMilliseconds;
        /// <summary>Screen-overlapping triangle pairs of different meshes tested.</summary>
        public int OrderPairs;
        /// <summary>Front/back relations found.</summary>
        public int OrderConstraints;
        /// <summary>Overlapping pairs no plane test could order.</summary>
        public int OrderUndecided;
        /// <summary>Cycles broken by depth.</summary>
        public int OrderCycles;
        /// <summary>View-dependent ordering (every frame).</summary>
        public double OrderMilliseconds;

        /// <inheritdoc/>
        public override string ToString()
        {
            return string.Format("{0} triangles, {1} meshes built, {2} pairs searched, {3} tests, {4} crossings, {5} split -> {6} pieces, search {7:0.0} ms, split+project {8:0.0} ms; order: {9} pairs, {10} constraints, {11} cycles, {13} undecided, {12:0.0} ms",
                Triangles, BuiltMeshes, ComputedPairs, TestedTrianglePairs, Crossings, SplitTriangles, EmittedPieces, SearchMilliseconds, TotalMilliseconds,
                OrderPairs, OrderConstraints, OrderCycles, OrderMilliseconds, OrderUndecided);
        }
    }

    /// <summary>Plane n·p + d = 0 (n unit length).</summary>
    internal struct Plane3
    {
        public Vector3d N;
        public double D;
        public double Distance(Vector3d p) { return Vector3d.Dot(N, p) + D; }
    }

    /// <summary>
    /// Triangles of one mesh in data units (double precision) with a bounding-volume hierarchy, built once per
    /// <see cref="MeshData.Version"/>. View independent: camera changes never rebuild it.
    /// </summary>
    internal sealed class MeshTriangles
    {
        public readonly MeshData Mesh;
        public readonly int Version;
        public readonly Vector3d[] Positions;
        /// <summary>3 per triangle (only non-degenerate, finite triangles).</summary>
        public readonly int[] Indices;
        /// <summary>First element index of the triangle in the mesh.</summary>
        public readonly int[] SourceIndex;
        public readonly int Count;
        public readonly Plane3[] Planes;
        public readonly Vector3d[] TriMin, TriMax;
        /// <summary>Size of the mesh, for tolerances.</summary>
        public readonly double Scale;

        // BVH: node arrays; leaves reference [Start, Start+Length) of Order
        private readonly List<Vector3d> nodeMin = new List<Vector3d>(), nodeMax = new List<Vector3d>();
        private readonly List<int> nodeLeft = new List<int>(), nodeRight = new List<int>(), nodeStart = new List<int>(), nodeLength = new List<int>();
        private readonly int[] order;
        private const int LeafSize = 4;

        public MeshTriangles(MeshData mesh)
        {
            Mesh = mesh;
            Version = mesh.Version;
            int n = mesh.VertexCount;
            Positions = new Vector3d[n];
            for (int v = 0; v < n; v++)
            {
                var p = mesh.GetPosition(v);
                Positions[v] = new Vector3d(p.X, p.Y, p.Z);
            }

            var idx = new List<int>();
            var src = new List<int>();
            var planes = new List<Plane3>();
            int elements = mesh.ElementCount;
            for (int e = 0; e + 2 < elements; e += 3)
            {
                int a = mesh.GetIndex(e), b = mesh.GetIndex(e + 1), c = mesh.GetIndex(e + 2);
                Vector3d pa = Positions[a], pb = Positions[b], pc = Positions[c];
                if (!Finite(pa) || !Finite(pb) || !Finite(pc)) continue;
                Vector3d normal = Vector3d.Cross(pb - pa, pc - pa);
                double length = normal.Length;
                if (length <= 0 || double.IsNaN(length)) continue;
                normal = normal / length;
                idx.Add(a); idx.Add(b); idx.Add(c);
                src.Add(e);
                planes.Add(new Plane3 { N = normal, D = -Vector3d.Dot(normal, pa) });
            }
            Indices = idx.ToArray();
            SourceIndex = src.ToArray();
            Planes = planes.ToArray();
            Count = planes.Count;
            TriMin = new Vector3d[Count];
            TriMax = new Vector3d[Count];
            var centers = new Vector3d[Count];
            for (int t = 0; t < Count; t++)
            {
                Vector3d a = Positions[Indices[3 * t]], b = Positions[Indices[3 * t + 1]], c = Positions[Indices[3 * t + 2]];
                TriMin[t] = Min(Min(a, b), c);
                TriMax[t] = Max(Max(a, b), c);
                centers[t] = (a + b + c) / 3;
            }

            order = new int[Count];
            for (int t = 0; t < Count; t++) order[t] = t;
            if (Count > 0) Build(0, Count, centers);
            Scale = Count > 0 ? (nodeMax[0] - nodeMin[0]).Length : 1;
        }

        public bool IsEmpty { get { return Count == 0; } }

        private Dictionary<int, int> triangleOfElement;

        /// <summary>Triangle index for the mesh element (first index of the triangle), or -1.</summary>
        public int FindTriangle(int element)
        {
            if (triangleOfElement == null)
            {
                triangleOfElement = new Dictionary<int, int>(Count);
                for (int t = 0; t < Count; t++) triangleOfElement[SourceIndex[t]] = t;
            }
            int found;
            return triangleOfElement.TryGetValue(element, out found) ? found : -1;
        }
        public Vector3d BoundsMin { get { return nodeMin[0]; } }
        public Vector3d BoundsMax { get { return nodeMax[0]; } }

        private int Build(int start, int length, Vector3d[] centers)
        {
            Vector3d min = TriMin[order[start]], max = TriMax[order[start]];
            Vector3d cmin = centers[order[start]], cmax = cmin;
            for (int k = start + 1; k < start + length; k++)
            {
                int t = order[k];
                min = Min(min, TriMin[t]);
                max = Max(max, TriMax[t]);
                cmin = Min(cmin, centers[t]);
                cmax = Max(cmax, centers[t]);
            }
            int node = nodeMin.Count;
            nodeMin.Add(min); nodeMax.Add(max);
            nodeLeft.Add(-1); nodeRight.Add(-1); nodeStart.Add(start); nodeLength.Add(length);
            if (length <= LeafSize) return node;

            // split at the median of the triangle centers along the longest axis of the centers' box
            Vector3d extent = cmax - cmin;
            int axis = extent.X >= extent.Y && extent.X >= extent.Z ? 0 : (extent.Y >= extent.Z ? 1 : 2);
            int half = length / 2;
            Select(start, start + length - 1, start + half, centers, axis);   // O(n) partial sort: O(n log n) build
            int left = Build(start, half, centers);
            int right = Build(start + half, length - half, centers);
            nodeLeft[node] = left;
            nodeRight[node] = right;
            return node;
        }

        /// <summary>Quickselect: afterwards order[k] has the k-th center along the axis, smaller ones before, larger after.</summary>
        private void Select(int lo, int hi, int k, Vector3d[] centers, int axis)
        {
            while (lo < hi)
            {
                double pivot = Axis(centers[order[(lo + hi) >> 1]], axis);
                int i = lo, j = hi;
                while (i <= j)
                {
                    while (Axis(centers[order[i]], axis) < pivot) i++;
                    while (Axis(centers[order[j]], axis) > pivot) j--;
                    if (i <= j) { int t = order[i]; order[i] = order[j]; order[j] = t; i++; j--; }
                }
                if (k <= j) hi = j;
                else if (k >= i) lo = i;
                else return;
            }
        }

        /// <summary>
        /// Finds triangle pairs of <paramref name="a"/> and <paramref name="b"/> that cross each other (not merely
        /// touch, not coplanar). Traverses both hierarchies together: only branches with overlapping boxes are visited.
        /// </summary>
        public static void FindCrossings(MeshTriangles a, MeshTriangles b, List<int> pairsA, List<int> pairsB, ref int tested)
        {
            if (a.IsEmpty || b.IsEmpty) return;
            double eps = 1e-9 * Math.Max(a.Scale, b.Scale);
            var stack = new Stack<long>();
            stack.Push(0);
            while (stack.Count > 0)
            {
                long pair = stack.Pop();
                int na = (int)(pair >> 32), nb = (int)(pair & 0xffffffff);
                if (!Overlap(a.nodeMin[na], a.nodeMax[na], b.nodeMin[nb], b.nodeMax[nb], eps)) continue;
                bool leafA = a.nodeLeft[na] < 0, leafB = b.nodeLeft[nb] < 0;
                if (leafA && leafB)
                {
                    for (int i = a.nodeStart[na]; i < a.nodeStart[na] + a.nodeLength[na]; i++)
                        for (int j = b.nodeStart[nb]; j < b.nodeStart[nb] + b.nodeLength[nb]; j++)
                        {
                            int ta = a.order[i], tb = b.order[j];
                            if (!Overlap(a.TriMin[ta], a.TriMax[ta], b.TriMin[tb], b.TriMax[tb], eps)) continue;
                            tested++;
                            if (Crosses(a, ta, b, tb))
                            {
                                pairsA.Add(ta);
                                pairsB.Add(tb);
                            }
                        }
                    continue;
                }
                // descend into the larger node (or the one that is not a leaf)
                bool splitA = !leafA && (leafB || Volume(a.nodeMin[na], a.nodeMax[na]) >= Volume(b.nodeMin[nb], b.nodeMax[nb]));
                if (splitA)
                {
                    stack.Push(((long)a.nodeLeft[na] << 32) | (uint)nb);
                    stack.Push(((long)a.nodeRight[na] << 32) | (uint)nb);
                }
                else
                {
                    stack.Push(((long)na << 32) | (uint)b.nodeLeft[nb]);
                    stack.Push(((long)na << 32) | (uint)b.nodeRight[nb]);
                }
            }
        }

        /// <summary>
        /// Triangle–triangle crossing test (Möller 1997, interval overlap on the line where the planes meet).
        /// Coplanar or merely touching triangles do not count.
        /// </summary>
        private static bool Crosses(MeshTriangles a, int ta, MeshTriangles b, int tb)
        {
            Vector3d a0 = a.Positions[a.Indices[3 * ta]], a1 = a.Positions[a.Indices[3 * ta + 1]], a2 = a.Positions[a.Indices[3 * ta + 2]];
            Vector3d b0 = b.Positions[b.Indices[3 * tb]], b1 = b.Positions[b.Indices[3 * tb + 1]], b2 = b.Positions[b.Indices[3 * tb + 2]];
            Plane3 pa = a.Planes[ta], pb = b.Planes[tb];
            double eps = 1e-7 * Math.Max(a.Scale, b.Scale);

            double da0 = Snap(pb.Distance(a0), eps), da1 = Snap(pb.Distance(a1), eps), da2 = Snap(pb.Distance(a2), eps);
            if ((da0 > 0 && da1 > 0 && da2 > 0) || (da0 < 0 && da1 < 0 && da2 < 0)) return false;
            if (da0 == 0 && da1 == 0 && da2 == 0) return false;   // coplanar: no crossing to resolve
            double db0 = Snap(pa.Distance(b0), eps), db1 = Snap(pa.Distance(b1), eps), db2 = Snap(pa.Distance(b2), eps);
            if ((db0 > 0 && db1 > 0 && db2 > 0) || (db0 < 0 && db1 < 0 && db2 < 0)) return false;

            Vector3d dir = Vector3d.Cross(pa.N, pb.N);
            int axis = Math.Abs(dir.X) >= Math.Abs(dir.Y) && Math.Abs(dir.X) >= Math.Abs(dir.Z) ? 0 : (Math.Abs(dir.Y) >= Math.Abs(dir.Z) ? 1 : 2);
            double s0, s1, t0, t1;
            if (!Interval(Axis(a0, axis), Axis(a1, axis), Axis(a2, axis), da0, da1, da2, out s0, out s1)) return false;
            if (!Interval(Axis(b0, axis), Axis(b1, axis), Axis(b2, axis), db0, db1, db2, out t0, out t1)) return false;
            double overlap = Math.Min(s1, t1) - Math.Max(s0, t0);
            return overlap > eps;   // a positive-length segment: they really cross
        }

        /// <summary>Interval where a triangle meets the other plane, projected on one axis of the intersection line.</summary>
        private static bool Interval(double p0, double p1, double p2, double d0, double d1, double d2, out double lo, out double hi)
        {
            lo = hi = 0;
            // pick the vertex alone on its side of the plane
            if (d0 * d1 > 0) Isect(p2, p0, p1, d2, d0, d1, out lo, out hi);
            else if (d0 * d2 > 0) Isect(p1, p0, p2, d1, d0, d2, out lo, out hi);
            else if (d1 * d2 > 0 || d0 != 0) Isect(p0, p1, p2, d0, d1, d2, out lo, out hi);
            else if (d1 != 0) Isect(p1, p0, p2, d1, d0, d2, out lo, out hi);
            else if (d2 != 0) Isect(p2, p0, p1, d2, d0, d1, out lo, out hi);
            else return false;
            if (lo > hi) { double t = lo; lo = hi; hi = t; }
            return true;
        }

        private static void Isect(double pAlone, double pA, double pB, double dAlone, double dA, double dB, out double t0, out double t1)
        {
            t0 = pAlone + (pA - pAlone) * dAlone / (dAlone - dA);
            t1 = pAlone + (pB - pAlone) * dAlone / (dAlone - dB);
        }

        private static double Snap(double d, double eps) { return Math.Abs(d) < eps ? 0 : d; }

        private static bool Overlap(Vector3d amin, Vector3d amax, Vector3d bmin, Vector3d bmax, double eps)
        {
            return amin.X <= bmax.X + eps && bmin.X <= amax.X + eps
                && amin.Y <= bmax.Y + eps && bmin.Y <= amax.Y + eps
                && amin.Z <= bmax.Z + eps && bmin.Z <= amax.Z + eps;
        }

        private static double Volume(Vector3d min, Vector3d max)
        {
            Vector3d e = max - min;
            return e.X * e.Y + e.Y * e.Z + e.Z * e.X;   // surface-area proxy (works for flat boxes too)
        }

        private static double Axis(Vector3d v, int axis) { return axis == 0 ? v.X : (axis == 1 ? v.Y : v.Z); }
        private static Vector3d Min(Vector3d a, Vector3d b) { return new Vector3d(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z)); }
        private static Vector3d Max(Vector3d a, Vector3d b) { return new Vector3d(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z)); }
        private static bool Finite(Vector3d v) { return !(double.IsNaN(v.X) || double.IsNaN(v.Y) || double.IsNaN(v.Z) || double.IsInfinity(v.X) || double.IsInfinity(v.Y) || double.IsInfinity(v.Z)); }
    }

    /// <summary>A piece of an original triangle: polygon vertices as barycentric weights of the original corners.</summary>
    internal static class TriangleSplitter
    {
        /// <summary>
        /// Splits triangle <paramref name="t"/> of <paramref name="mesh"/> by the planes of the triangles that cross it,
        /// returning convex polygons (barycentric coordinates). Each plane only splits pieces it actually crosses.
        /// </summary>
        public static List<List<Vector3d>> Split(MeshTriangles mesh, int t, List<Plane3> planes)
        {
            Vector3d p0 = mesh.Positions[mesh.Indices[3 * t]], p1 = mesh.Positions[mesh.Indices[3 * t + 1]], p2 = mesh.Positions[mesh.Indices[3 * t + 2]];
            double eps = 1e-9 * mesh.Scale;
            var pieces = new List<List<Vector3d>> { new List<Vector3d> { new Vector3d(1, 0, 0), new Vector3d(0, 1, 0), new Vector3d(0, 0, 1) } };
            foreach (Plane3 plane in planes)
            {
                var next = new List<List<Vector3d>>();
                foreach (var piece in pieces)
                {
                    var front = new List<Vector3d>();
                    var back = new List<Vector3d>();
                    int n = piece.Count;
                    var dist = new double[n];
                    bool anyFront = false, anyBack = false;
                    for (int k = 0; k < n; k++)
                    {
                        dist[k] = plane.Distance(ToPosition(piece[k], p0, p1, p2));
                        if (dist[k] > eps) anyFront = true;
                        else if (dist[k] < -eps) anyBack = true;
                    }
                    if (!(anyFront && anyBack)) { next.Add(piece); continue; }
                    for (int k = 0; k < n; k++)
                    {
                        Vector3d cur = piece[k], nxt = piece[(k + 1) % n];
                        double dc = dist[k], dn = dist[(k + 1) % n];
                        if (dc >= -eps) front.Add(cur);
                        if (dc <= eps) back.Add(cur);
                        if ((dc > eps && dn < -eps) || (dc < -eps && dn > eps))
                        {
                            double s = dc / (dc - dn);
                            Vector3d x = cur + (nxt - cur) * s;
                            front.Add(x);
                            back.Add(x);
                        }
                    }
                    if (front.Count >= 3) next.Add(front);
                    if (back.Count >= 3) next.Add(back);
                }
                pieces = next;
            }
            return pieces;
        }

        public static Vector3d ToPosition(Vector3d bary, Vector3d p0, Vector3d p1, Vector3d p2)
        {
            return p0 * bary.X + p1 * bary.Y + p2 * bary.Z;
        }
    }
}
