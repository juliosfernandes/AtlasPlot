using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using Colormap = ScottPlot.Colormap;
using LineStyle = ScottPlot.LineStyle;
using MarkerStyle = ScottPlot.MarkerStyle;
using MarkerShape = ScottPlot.MarkerShape;
using LegendItem = ScottPlot.LegendItem;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>Details stored in <see cref="HitTestResult.Tag"/> by <see cref="ParametricSurface3D"/>.</summary>
    internal sealed class QuadHitInfo
    {
        /// <summary>Grid indices of the quad's first corner.</summary>
        public int I, J;

        /// <summary>0 for triangle (i,j)-(i+1,j)-(i+1,j+1), 1 for (i,j)-(i+1,j+1)-(i,j+1).</summary>
        public int Triangle;

        /// <summary>Barycentric weights of the pixel inside that triangle.</summary>
        public double W0, W1, W2;

        /// <inheritdoc/>
        public override string ToString() { return "quad (" + I + ", " + J + ") tri " + Triangle; }
    }

    /// <summary>
    /// Surface given by three nu × nv matrices X[i,j], Y[i,j], Z[i,j] (like matplotlib's plot_surface), so it can
    /// fold over itself or close (spheres, tori, tubes). Each grid cell is a quad (two triangles).
    /// Hit testing is per face: it returns the quad under the pixel that is nearest to the camera.
    /// </summary>
    public class ParametricSurface3D : SurfaceBase3D, IHitTestable, ISelectable
    {
        private readonly MeshData edgeMesh = new MeshData();
        private readonly MeshData markerMesh = new MeshData();
        private readonly MeshData selectionFill = new MeshData();
        private readonly MeshData selectionEdges = new MeshData();
        private readonly MeshData hoverFill = new MeshData();
        private readonly MeshData hoverEdges = new MeshData();
        private int hoverQuad = -1;
        private bool selectionGeometryDirty = true;

        /// <summary>A surface through the grid of points (xs[i, j], ys[i, j], zs[i, j]).</summary>
        public ParametricSurface3D(double[,] xs, double[,] ys, double[,] zs)
            : base(true, 110)
        {
            SetData(xs, ys, zs);
        }

        /// <summary>X of each grid point.</summary>
        public double[,] Xs { get; private set; }
        /// <summary>Y of each grid point.</summary>
        public double[,] Ys { get; private set; }
        /// <summary>Z of each grid point.</summary>
        public double[,] Zs { get; private set; }

        /// <summary>Grid points along u (first index).</summary>
        public int Nu { get { return Xs.GetLength(0); } }
        /// <summary>Grid points along v (second index).</summary>
        public int Nv { get { return Xs.GetLength(1); } }
        /// <summary>Number of quads.</summary>
        public int QuadCount { get { return (Nu - 1) * (Nv - 1); } }

        private double[,] colorValues;

        /// <summary>
        /// Scalar per grid node mapped through <see cref="Colormap"/> (pressure, temperature...). Same dimensions as
        /// the grid. Null: color by Z.
        /// </summary>
        public double[,] ColorValues
        {
            get { return colorValues; }
            set
            {
                if (value != null && (value.GetLength(0) != Nu || value.GetLength(1) != Nv))
                    throw new ArgumentException("ColorValues must have the same dimensions as the grid");
                colorValues = value;
                Invalidate();
            }
        }

        private double ColorValue(int i, int j) { return colorValues != null ? colorValues[i, j] : Zs[i, j]; }

        /// <summary>Outline of selected quads (screen pixels).</summary>
        public LineStyle SelectionEdgeStyle { get; } = new LineStyle { Color = Colors.Black, Width = 2.5f };

        /// <summary>Replaces the grid points (the arrays are used, not copied).</summary>
        public void SetData(double[,] xs, double[,] ys, double[,] zs)
        {
            if (xs == null || ys == null || zs == null) throw new ArgumentNullException();
            int nu = xs.GetLength(0), nv = xs.GetLength(1);
            if (ys.GetLength(0) != nu || ys.GetLength(1) != nv || zs.GetLength(0) != nu || zs.GetLength(1) != nv)
                throw new ArgumentException("xs, ys and zs must have the same dimensions");
            if (nu < 2 || nv < 2) throw new ArgumentException("At least a 2x2 grid is required");
            Xs = xs; Ys = ys; Zs = zs;
            if (colorValues != null && (colorValues.GetLength(0) != nu || colorValues.GetLength(1) != nv)) colorValues = null;
            ClearSelection();
            Invalidate();
        }

        /// <inheritdoc/>
        public override void Invalidate()
        {
            base.Invalidate();
            selectionGeometryDirty = true;
            hoverQuad = -1;
            nodePixels = null;
        }

        /// <inheritdoc/>
        public override CoordinateRange GetColorRange()
        {
            if (ColormapRange.HasValue) return ColormapRange.Value;
            var range = CoordinateRange.NoLimits;
            foreach (double z in colorValues ?? Zs) range = range.Including(z);
            return range;
        }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < Nu; i++)
                for (int j = 0; j < Nv; j++)
                    limits = Include(limits, Xs[i, j], Ys[i, j], Zs[i, j]);
            return ToAxes(limits);   // the data is in the body frame
        }

        private int Vertex(int i, int j) { return i * Nv + j; }

        /// <summary>Grid indices (i, j) of the lower corner of quad <paramref name="quad"/>.</summary>
        internal void GetQuadCorner(int quad, out int i, out int j)
        {
            i = quad / (Nv - 1);
            j = quad % (Nv - 1);
        }

        /// <summary>The four corners of a quad, in order (i,j) (i+1,j) (i+1,j+1) (i,j+1).</summary>
        public Coordinates3D[] GetQuadCorners(int quad)
        {
            int i, j;
            GetQuadCorner(quad, out i, out j);
            return new[] { Node(i, j), Node(i + 1, j), Node(i + 1, j + 1), Node(i, j + 1) };
        }

        private Coordinates3D Node(int i, int j) { return new Coordinates3D(Xs[i, j], Ys[i, j], Zs[i, j]); }

        /// <summary>Quad center (used for legends of selections and as a generic element position).</summary>
        protected override Coordinates3D GetElementCoordinates(int quad)
        {
            int qi, qj;
            GetQuadCorner(quad, out qi, out qj);
            if (!CellInRange(qi, qj)) return new Coordinates3D(double.NaN, double.NaN, double.NaN);   // not drawn: not hit nor selected
            Coordinates3D[] c = GetQuadCorners(quad);
            return new Coordinates3D(
                (c[0].X + c[1].X + c[2].X + c[3].X) / 4,
                (c[0].Y + c[1].Y + c[2].Y + c[3].Y) / 4,
                (c[0].Z + c[1].Z + c[2].Z + c[3].Z) / 4);
        }

        /// <inheritdoc/>
        protected override HitElementKind ElementKind { get { return HitElementKind.Face; } }

        private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        /// <summary>
        /// Closed surfaces repeat vertices where the grid meets itself: the first and last column of a revolution, a
        /// torus or a sphere, and the whole row that collapses into a pole. Each copy only saw the faces on its side,
        /// so the lighting jumped across the seam. The normal sums of coincident vertices are added together (signs
        /// aligned first: across the seam of a Möbius strip the orientation flips) and shared by all copies.
        /// </summary>
        private void MergeCoincidentNormals(Vector3d[] normalSums, double[,] xs, double[,] ys, double[,] zs)
        {
            double xMin = double.MaxValue, xMax = double.MinValue, yMin = double.MaxValue, yMax = double.MinValue, zMin = double.MaxValue, zMax = double.MinValue;
            for (int i = 0; i < Nu; i++)
                for (int j = 0; j < Nv; j++)
                {
                    if (!Finite(xs[i, j]) || !Finite(ys[i, j]) || !Finite(zs[i, j])) continue;
                    xMin = Math.Min(xMin, xs[i, j]); xMax = Math.Max(xMax, xs[i, j]);
                    yMin = Math.Min(yMin, ys[i, j]); yMax = Math.Max(yMax, ys[i, j]);
                    zMin = Math.Min(zMin, zs[i, j]); zMax = Math.Max(zMax, zs[i, j]);
                }
            double size = Math.Max(xMax - xMin, Math.Max(yMax - yMin, zMax - zMin));
            if (!(size > 0)) return;
            double quantum = size * 1e-7;

            int n = Nu * Nv;
            var px = new double[n]; var py = new double[n]; var pz = new double[n];
            for (int i = 0; i < Nu; i++)
                for (int j = 0; j < Nv; j++)
                {
                    int v = Vertex(i, j);
                    px[v] = xs[i, j]; py[v] = ys[i, j]; pz[v] = zs[i, j];
                }
            int[] rep = Plot3D.Rendering.PointWelder.Representatives(px, py, pz, quantum);
            var groups = new Dictionary<int, List<int>>();
            for (int v = 0; v < n; v++)
            {
                if (rep[v] < 0) continue;
                List<int> list;
                if (!groups.TryGetValue(rep[v], out list)) groups[rep[v]] = list = new List<int>(1);
                list.Add(v);
            }
            foreach (var list in groups.Values)
            {
                if (list.Count < 2) continue;
                Vector3d sum = normalSums[list[0]];
                for (int k = 1; k < list.Count; k++)
                {
                    Vector3d other = normalSums[list[k]];
                    sum += Vector3d.Dot(sum, other) < 0 ? -other : other;
                }
                foreach (int v in list)
                    normalSums[v] = Vector3d.Dot(normalSums[v], sum) < 0 ? -sum : sum;
            }
        }

        /// <inheritdoc/>
        protected override void BuildGeometry()
        {
            translucentColors = false;
            int nu = Nu, nv = Nv, n = nu * nv;

            CoordinateRange zRange = GetColorRange();
            double[,] xs = ToMesh(Axes.XAxis, Xs), ys = ToMesh(Axes.YAxis, Ys), zs = ToMesh(Axes.ZAxis, Zs);

            var positions = new float[n * 3];
            var colors = new float[n * 4];
            var normalSums = new Vector3d[n];
            for (int i = 0; i < nu; i++)
            {
                for (int j = 0; j < nv; j++)
                {
                    int v = Vertex(i, j);
                    if (!Finite(xs[i, j]) || !Finite(ys[i, j])) zs[i, j] = double.NaN;   // a hole
                    positions[v * 3] = (float)xs[i, j];
                    positions[v * 3 + 1] = (float)ys[i, j];
                    positions[v * 3 + 2] = (float)zs[i, j];
                    Color c = ColorOf(ColorValue(i, j), zRange);
                    colors[v * 4] = c.R / 255f; colors[v * 4 + 1] = c.G / 255f; colors[v * 4 + 2] = c.B / 255f; colors[v * 4 + 3] = c.A / 255f;
                    if (c.A < 255) translucentColors = true;
                }
            }

            var triangles = new List<uint>(QuadCount * 6);
            var edges = new HashSet<long>();
            var edgeIndices = new List<uint>();
            for (int i = 0; i < nu - 1; i++)
            {
                for (int j = 0; j < nv - 1; j++)
                {
                    int a = Vertex(i, j), b = Vertex(i + 1, j), c = Vertex(i + 1, j + 1), d = Vertex(i, j + 1);
                    if (!Finite(zs[i, j]) || !Finite(zs[i + 1, j]) || !Finite(zs[i + 1, j + 1]) || !Finite(zs[i, j + 1])) continue;
                    if (!CellInRange(i, j)) continue;

                    // face normal (same orientation for every cell, so averaging is consistent)
                    Vector3d pa = new Vector3d(xs[i, j], ys[i, j], zs[i, j]), pb = new Vector3d(xs[i + 1, j], ys[i + 1, j], zs[i + 1, j]),
                             pc = new Vector3d(xs[i + 1, j + 1], ys[i + 1, j + 1], zs[i + 1, j + 1]), pd = new Vector3d(xs[i, j + 1], ys[i, j + 1], zs[i, j + 1]);
                    Vector3d face = Vector3d.Cross(pc - pa, pd - pb);
                    normalSums[a] += face; normalSums[b] += face; normalSums[c] += face; normalSums[d] += face;

                    triangles.Add((uint)a); triangles.Add((uint)b); triangles.Add((uint)c);
                    triangles.Add((uint)a); triangles.Add((uint)c); triangles.Add((uint)d);
                    AddEdge(edges, edgeIndices, a, b);
                    AddEdge(edges, edgeIndices, b, c);
                    AddEdge(edges, edgeIndices, c, d);
                    AddEdge(edges, edgeIndices, d, a);
                }
            }

            MergeCoincidentNormals(normalSums, xs, ys, zs);

            var normals = new float[n * 3];
            for (int v = 0; v < n; v++)
            {
                Vector3d nrm = normalSums[v].LengthSquared > 0 ? normalSums[v].Normalized() : Vector3d.UnitZ;
                normals[v * 3] = (float)nrm.X; normals[v * 3 + 1] = (float)nrm.Y; normals[v * 3 + 2] = (float)nrm.Z;
            }

            fillMesh.Set(positions, colors, normals, triangles.ToArray());
            edgeMesh.Set(positions, null, null, edgeIndices.ToArray());
            if (HasRenderRange)
            {
                // the markers of the nodes drawn only
                var markerPositions = new List<float>();
                var markerColors = new List<float>();
                for (int i = 0; i < nu; i++)
                    for (int j = 0; j < nv; j++)
                    {
                        if (!NodeInRange(i, j)) continue;
                        int v = Vertex(i, j);
                        for (int k = 0; k < 3; k++) markerPositions.Add(positions[v * 3 + k]);
                        for (int k = 0; k < 4; k++) markerColors.Add(colors[v * 4 + k]);
                    }
                markerMesh.Set(markerPositions.ToArray(), markerColors.ToArray());
            }
            else markerMesh.Set(positions, colors);
            selectionGeometryDirty = true;
        }

        private static void AddEdge(HashSet<long> edges, List<uint> list, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (!edges.Add(key)) return;
            list.Add((uint)a); list.Add((uint)b);
        }

        /// <inheritdoc/>
        public override void Render(RenderPack rp)
        {
            Prepare(rp); // no-op unless the data changed

            var mvp = MeshToClip;
            var depth = IsTransparent ? DepthMode.ReadOnly : DepthMode.Normal;

            rp.Graphics.Draw(fillMesh, PrimitiveKind.Triangles, mvp, new DrawStyle
            {
                Lit = IsLit,
                NormalMatrix = NormalMatrix,
                NormalScale = Axes.NormalScale,
                LightDirection = Axes.Scene.LightDirection,
                ViewDirection = Axes.Scene.ViewDirection,
                Ambient = Ambient,
                Opacity = Opacity,
                Depth = depth,
                PushBack = GetHover(rp) != null || EdgeLineStyle.CanBeRendered || MarkerStyle.CanBeRendered(),
            });

            if (EdgeLineStyle.CanBeRendered)
                rp.Graphics.Draw(edgeMesh, PrimitiveKind.Lines, mvp, new DrawStyle
                {
                    Color = EdgeLineStyle.Color, LineWidth = EdgeLineStyle.Width, Opacity = Opacity, Depth = depth,
                });

            if (MarkerStyle.CanBeRendered())
                rp.Graphics.Draw(markerMesh, PrimitiveKind.Points, mvp, new DrawStyle
                {
                    Color = MarkersUseColormap ? (Color?)null : MarkerStyle.GetColor(), PointSize = MarkerStyle.Size, PointShape = MarkerStyle.Shape,
                    PointLineWidth = MarkerStyle.LineWidth, Opacity = Opacity, Depth = depth,
                });

            RenderInteractionOverlays(rp);
        }

        /// <summary>Selected quads: filled with <see cref="Plottable3DBase.SelectionColor"/> and outlined, on top.</summary>
        protected override void RenderSelection(RenderPack rp)
        {
            if (Selected.Count == 0) return;

            if (selectionGeometryDirty)
            {
                var fill = new List<float>();
                var lines = new List<float>();
                foreach (int quad in Selected)
                {
                    Coordinates3D[] c = GetQuadCorners(quad);
                    foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) Add(fill, c[k]);
                    for (int k = 0; k < 4; k++) { Add(lines, c[k]); Add(lines, c[(k + 1) % 4]); }
                }
                selectionFill.Set(fill.ToArray());
                selectionEdges.Set(lines.ToArray());
                selectionGeometryDirty = false;
            }

            var mvp = MeshToClip;
            rp.Graphics.Draw(selectionFill, PrimitiveKind.Triangles, mvp,
                new DrawStyle { Color = SelectionColor.WithAlpha((byte)210), Depth = DepthMode.Disabled });
            if (SelectionEdgeStyle.CanBeRendered)
                rp.Graphics.Draw(selectionEdges, PrimitiveKind.Lines, mvp,
                    new DrawStyle { Color = SelectionEdgeStyle.Color, LineWidth = SelectionEdgeStyle.Width, Depth = DepthMode.Disabled });
        }

        private void Add(List<float> list, Coordinates3D c)
        {
            c = Axes.ToMesh(c);
            list.Add((float)c.X); list.Add((float)c.Y); list.Add((float)c.Z);
        }

        /// <inheritdoc/>
        public override void Select(HitTestResult hit, bool add)
        {
            base.Select(hit, add);
            selectionGeometryDirty = true;
        }

        /// <inheritdoc/>
        public override void ClearSelection()
        {
            base.ClearSelection();
            selectionGeometryDirty = true;
        }

        /// <summary>Element hover: the quad under the cursor, outlined and lightly filled (front-most quad only).</summary>
        protected override void RenderElementHighlight(RenderPack rp, HitTestResult hit)
        {
            if (hit.Kind != HitElementKind.Face) { base.RenderElementHighlight(rp, hit); return; }

            if (hoverQuad != hit.Index || hoverFill.IsEmpty)
            {
                Coordinates3D[] c = GetQuadCorners(hit.Index);
                var fill = new List<float>();
                var lines = new List<float>();
                foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) Add(fill, c[k]);
                for (int k = 0; k < 4; k++) { Add(lines, c[k]); Add(lines, c[(k + 1) % 4]); }
                hoverFill.Set(fill.ToArray());
                hoverEdges.Set(lines.ToArray());
                hoverQuad = hit.Index;
            }

            var mvp = MeshToClip;
            rp.Graphics.Draw(hoverFill, PrimitiveKind.Triangles, mvp, new DrawStyle { Color = HighlightColor.WithAlpha((byte)90), Depth = DepthMode.Disabled });
            rp.Graphics.Draw(hoverEdges, PrimitiveKind.Lines, mvp, new DrawStyle { Color = HighlightColor, LineWidth = 2.5f, Depth = DepthMode.Disabled });
        }

        /// <summary>Whole-object hover: every edge redrawn in <see cref="Plottable3DBase.HighlightColor"/>.</summary>
        protected override void RenderPlottableHighlight(RenderPack rp, HitTestResult hit)
        {
            rp.Graphics.Draw(edgeMesh, PrimitiveKind.Lines, MeshToClip, new DrawStyle
            {
                Color = HighlightColor, LineWidth = 1.5f, Depth = DepthMode.Normal,
            });
        }

        /// <summary>The front-most quad under <paramref name="pixel"/>, or null; <paramref name="tolerance"/> is not used for faces.</summary>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            return HitTestAllFaces(pixel).FirstOrDefault();
        }

        /// <summary>
        /// Every quad whose projection contains the pixel, sorted from nearest to farthest from the camera
        /// (e.g. the front and the back of a sphere).
        /// </summary>
        public List<HitTestResult> HitTestAllFaces(Pixel pixel)
        {
            var hits = new List<HitTestResult>();
            if (Axes == null || Axes.Scene == null) return hits;

            ProjectNodes();
            Pixel[] px = nodePixels;
            double[] depth = nodeDepths;
            // the quads near the pixel: all of them in a small surface
            int quads = QuadCount;
            List<int> near = null;
            if (quads >= 512)
            {
                if (quadIndex == null) quadIndex = IndexQuads();
                near = quadIndex.Near(pixel.X, pixel.Y, 0);
            }
            {
                for (int k = 0, candidates = near != null ? near.Count : quads; k < candidates; k++)
                {
                    int i, j;
                    GetQuadCorner(near != null ? near[k] : k, out i, out j);
                    int a = Vertex(i, j), b = Vertex(i + 1, j), c = Vertex(i + 1, j + 1), d = Vertex(i, j + 1);
                    if (float.IsNaN(px[a].X) || float.IsNaN(px[b].X) || float.IsNaN(px[c].X) || float.IsNaN(px[d].X) || !CellInRange(i, j)) continue;
                    double w0, w1, w2;
                    int[] tri = null;
                    int triangle = 0;
                    if (Barycentric(pixel, px[a], px[b], px[c], out w0, out w1, out w2)) tri = new[] { a, b, c };
                    else if (Barycentric(pixel, px[a], px[c], px[d], out w0, out w1, out w2)) { tri = new[] { a, c, d }; triangle = 1; }
                    if (tri == null) continue;

                    // NDC depth is affine in screen space, so barycentric weights interpolate it exactly
                    double z = w0 * depth[tri[0]] + w1 * depth[tri[1]] + w2 * depth[tri[2]];
                    var p0 = NodeAt(tri[0]); var p1 = NodeAt(tri[1]); var p2 = NodeAt(tri[2]);
                    var point = new Coordinates3D(
                        w0 * p0.X + w1 * p1.X + w2 * p2.X,
                        w0 * p0.Y + w1 * p1.Y + w2 * p2.Y,
                        w0 * p0.Z + w1 * p1.Z + w2 * p2.Z);
                    hits.Add(new HitTestResult(this, i * (Nv - 1) + j, ToAxes(point), 0f, z, HitElementKind.Face)
                    {
                        Tag = new QuadHitInfo { I = i, J = j, Triangle = triangle, W0 = w0, W1 = w1, W2 = w2 },
                    });
                }
            }

            hits.Sort((h1, h2) => h1.Depth.CompareTo(h2.Depth));
            return hits;
        }

        // where the nodes are on screen (NaN: nowhere), kept until the data or the view changes
        private Pixel[] nodePixels;
        private double[] nodeDepths;
        private ScreenIndex quadIndex;
        private Matrix4x4 nodesToClip;
        private ScottPlot.PixelSize nodesSize;

        private void ProjectNodes()
        {
            Matrix4x4 toClip = MeshToClip;
            SceneTransform scene = Axes.Scene;
            if (nodePixels != null && toClip == nodesToClip && scene.Size.Width == nodesSize.Width && scene.Size.Height == nodesSize.Height) return;
            int n = Nu * Nv;
            var pixels = new Pixel[n];
            var depths = new double[n];
            for (int v = 0; v < n; v++)
            {
                pixels[v] = new Pixel(float.NaN, float.NaN);
                Coordinates3D p = Axes.ToMesh(NodeAt(v));
                if (!p.AreReal) continue;
                Vector4 clip = MathUtil.Transform(new Vector4((float)p.X, (float)p.Y, (float)p.Z, 1f), toClip);
                if (clip.W <= 1e-6f) continue;
                scene.Project(toClip, p.X, p.Y, p.Z, out pixels[v]);
                depths[v] = clip.Z / clip.W;
            }
            nodePixels = pixels;
            nodeDepths = depths;
            quadIndex = null;
            nodesToClip = toClip;
            nodesSize = scene.Size;
        }

        private ScreenIndex IndexQuads()
        {
            int n = QuadCount;
            var x0 = new float[n]; var x1 = new float[n]; var y0 = new float[n]; var y1 = new float[n];
            for (int q = 0; q < n; q++)
            {
                int i, j;
                GetQuadCorner(q, out i, out j);
                Pixel a = nodePixels[Vertex(i, j)], b = nodePixels[Vertex(i + 1, j)], c = nodePixels[Vertex(i + 1, j + 1)], d = nodePixels[Vertex(i, j + 1)];
                x0[q] = Math.Min(Math.Min(a.X, b.X), Math.Min(c.X, d.X)); x1[q] = Math.Max(Math.Max(a.X, b.X), Math.Max(c.X, d.X));   // NaN stays NaN
                y0[q] = Math.Min(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y)); y1[q] = Math.Max(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y));
            }
            return new ScreenIndex(x0, x1, y0, y1, nodesSize.Width, nodesSize.Height);
        }

        private Coordinates3D NodeAt(int vertex) { return Node(vertex / Nv, vertex % Nv); }

        private static bool Barycentric(Pixel p, Pixel a, Pixel b, Pixel c, out double w0, out double w1, out double w2)
        {
            double det = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            w0 = w1 = w2 = 0;
            if (Math.Abs(det) < 1e-9) return false;
            w0 = ((b.Y - c.Y) * (p.X - c.X) + (c.X - b.X) * (p.Y - c.Y)) / det;
            w1 = ((c.Y - a.Y) * (p.X - c.X) + (a.X - c.X) * (p.Y - c.Y)) / det;
            w2 = 1 - w0 - w1;
            const double eps = -1e-7;
            return w0 >= eps && w1 >= eps && w2 >= eps;
        }

        /// <inheritdoc/>
        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            fillMesh.Release();
            edgeMesh.Release();
            markerMesh.Release();
            selectionFill.Release();
            selectionEdges.Release();
            hoverFill.Release();
            hoverEdges.Release();
            hoverQuad = -1;
        }
    }
}
