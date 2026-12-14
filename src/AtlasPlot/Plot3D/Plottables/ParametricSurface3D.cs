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
    public class ParametricSurface3D : Plottable3DBase, IHasMarker, IHasLegendText, IHasColormap, IHasColorAxis, IHitTestable, ISelectable, ITransparent, IOccluder
    {
        private readonly MeshData fillMesh = new MeshData();
        private readonly MeshData edgeMesh = new MeshData();
        private readonly MeshData markerMesh = new MeshData();
        private readonly MeshData selectionFill = new MeshData();
        private readonly MeshData selectionEdges = new MeshData();
        private readonly MeshData hoverFill = new MeshData();
        private readonly MeshData hoverEdges = new MeshData();
        private int hoverQuad = -1;
        private bool selectionGeometryDirty = true;
        private IColormap colormap = new ScottPlot.Colormaps.Viridis();
        private Color? solidColor;

        /// <summary>A surface through the grid of points (xs[i, j], ys[i, j], zs[i, j]).</summary>
        public ParametricSurface3D(double[,] xs, double[,] ys, double[,] zs)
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

        /// <inheritdoc/>
        public IColormap Colormap { get { return colormap; } set { colormap = value; Invalidate(); } }
        /// <summary>One color for the whole surface instead of the colormap (null: colormap).</summary>
        public Color? SolidColor { get { return solidColor; } set { solidColor = value; Invalidate(); } }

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

        /// <summary>Opacity, 0 (invisible) to 1 (opaque).</summary>
        public float Opacity { get; set; } = 1f;
        /// <summary>Fraction of light that does not depend on the face orientation (0 = dark shadows, 1 = no shading).</summary>
        public float Ambient { get; set; } = 0.35f;

        /// <summary>If false, colors are drawn as they are (no shading): best for reading values against a colorbar.</summary>
        public bool IsLit { get; set; } = true;
        private bool translucentColors;

        /// <summary>
        /// True when <see cref="Opacity"/> is below 1 or any color has alpha below 255 (a translucent solid color,
        /// colormap or vertex color). Transparent surfaces are drawn after the opaque ones, back to front, without
        /// writing depth, so they look right from every side.
        /// </summary>
        public bool IsTransparent { get { return Opacity < 1f || translucentColors; } }

        /// <summary>Opaque surfaces hide elements behind them from hit tests.</summary>
        public bool TryGetFrontDepth(Pixel pixel, out double depth)
        {
            depth = double.MaxValue;
            if (!IsVisible || IsTransparent) return false;
            return TryGetFrontDepth(fillMesh, pixel, out depth);
        }

        /// <summary>Quad edges. Width in screen pixels.</summary>
        public LineStyle EdgeLineStyle { get; } = new LineStyle { Color = new Color(0, 0, 0, 110), Width = 1f };

        /// <summary>Shows the grid lines on the surface.</summary>
        public bool ShowEdges { get { return EdgeLineStyle.IsVisible; } set { EdgeLineStyle.IsVisible = value; } }

        /// <summary>Markers on the grid nodes (hidden by default). Size in screen pixels.</summary>
        public MarkerStyle MarkerStyle { get; } = new MarkerStyle { IsVisible = false, Shape = MarkerShape.FilledCircle, Size = 5f, LineWidth = 1.5f, MarkerColor = Colors.Black };

        /// <inheritdoc/>
        public float MarkerSize { get { return MarkerStyle.Size; } set { MarkerStyle.Size = value; } }
        /// <inheritdoc/>
        public Color MarkerColor { get { return MarkerStyle.GetColor(); } set { MarkerStyle.MarkerColor = value; } }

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
        }

        /// <inheritdoc/>
        public CoordinateRange GetColorRange()
        {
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
                    limits = limits.Expand(Xs[i, j], Ys[i, j], Zs[i, j]);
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
            Coordinates3D[] c = GetQuadCorners(quad);
            return new Coordinates3D(
                (c[0].X + c[1].X + c[2].X + c[3].X) / 4,
                (c[0].Y + c[1].Y + c[2].Y + c[3].Y) / 4,
                (c[0].Z + c[1].Z + c[2].Z + c[3].Z) / 4);
        }

        /// <inheritdoc/>
        protected override HitElementKind ElementKind { get { return HitElementKind.Face; } }

        /// <inheritdoc/>
        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText, FillColor = solidColor ?? colormap.ColorAt(0.5) };
        }

        private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        /// <summary>
        /// Closed surfaces repeat vertices where the grid meets itself: the first and last column of a revolution, a
        /// torus or a sphere, and the whole row that collapses into a pole. Each copy only saw the faces on its side,
        /// so the lighting jumped across the seam. The normal sums of coincident vertices are added together (signs
        /// aligned first: across the seam of a Möbius strip the orientation flips) and shared by all copies.
        /// </summary>
        private void MergeCoincidentNormals(Vector3d[] normalSums)
        {
            double xMin = double.MaxValue, xMax = double.MinValue, yMin = double.MaxValue, yMax = double.MinValue, zMin = double.MaxValue, zMax = double.MinValue;
            for (int i = 0; i < Nu; i++)
                for (int j = 0; j < Nv; j++)
                {
                    if (!Finite(Xs[i, j]) || !Finite(Ys[i, j]) || !Finite(Zs[i, j])) continue;
                    xMin = Math.Min(xMin, Xs[i, j]); xMax = Math.Max(xMax, Xs[i, j]);
                    yMin = Math.Min(yMin, Ys[i, j]); yMax = Math.Max(yMax, Ys[i, j]);
                    zMin = Math.Min(zMin, Zs[i, j]); zMax = Math.Max(zMax, Zs[i, j]);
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
                    px[v] = Xs[i, j]; py[v] = Ys[i, j]; pz[v] = Zs[i, j];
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

            var positions = new float[n * 3];
            var colors = new float[n * 4];
            var normalSums = new Vector3d[n];
            for (int i = 0; i < nu; i++)
            {
                for (int j = 0; j < nv; j++)
                {
                    int v = Vertex(i, j);
                    positions[v * 3] = (float)Xs[i, j];
                    positions[v * 3 + 1] = (float)Ys[i, j];
                    positions[v * 3 + 2] = (float)Zs[i, j];
                    Color c = solidColor ?? colormap.ColorAt(zRange.Normalize(ColorValue(i, j)));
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
                    if (!Finite(Zs[i, j]) || !Finite(Zs[i + 1, j]) || !Finite(Zs[i + 1, j + 1]) || !Finite(Zs[i, j + 1])) continue;

                    // face normal (same orientation for every cell, so averaging is consistent)
                    Vector3d pa = ToVec(i, j), pb = ToVec(i + 1, j), pc = ToVec(i + 1, j + 1), pd = ToVec(i, j + 1);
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

            MergeCoincidentNormals(normalSums);

            var normals = new float[n * 3];
            for (int v = 0; v < n; v++)
            {
                Vector3d nrm = normalSums[v].LengthSquared > 0 ? normalSums[v].Normalized() : Vector3d.UnitZ;
                normals[v * 3] = (float)nrm.X; normals[v * 3 + 1] = (float)nrm.Y; normals[v * 3 + 2] = (float)nrm.Z;
            }

            fillMesh.Set(positions, colors, normals, triangles.ToArray());
            edgeMesh.Set(positions, null, null, edgeIndices.ToArray());
            markerMesh.Set(positions, colors);
            selectionGeometryDirty = true;
        }

        private Vector3d ToVec(int i, int j) { return new Vector3d(Xs[i, j], Ys[i, j], Zs[i, j]); }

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

            var mvp = ModelToClip;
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
                    Color = MarkerStyle.GetColor(), PointSize = MarkerStyle.Size, PointShape = MarkerStyle.Shape,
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

            var mvp = ModelToClip;
            rp.Graphics.Draw(selectionFill, PrimitiveKind.Triangles, mvp,
                new DrawStyle { Color = SelectionColor.WithAlpha((byte)210), Depth = DepthMode.Disabled });
            if (SelectionEdgeStyle.CanBeRendered)
                rp.Graphics.Draw(selectionEdges, PrimitiveKind.Lines, mvp,
                    new DrawStyle { Color = SelectionEdgeStyle.Color, LineWidth = SelectionEdgeStyle.Width, Depth = DepthMode.Disabled });
        }

        private static void Add(List<float> list, Coordinates3D c)
        {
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

            var mvp = ModelToClip;
            rp.Graphics.Draw(hoverFill, PrimitiveKind.Triangles, mvp, new DrawStyle { Color = HighlightColor.WithAlpha((byte)90), Depth = DepthMode.Disabled });
            rp.Graphics.Draw(hoverEdges, PrimitiveKind.Lines, mvp, new DrawStyle { Color = HighlightColor, LineWidth = 2.5f, Depth = DepthMode.Disabled });
        }

        /// <summary>Whole-object hover: every edge redrawn in <see cref="Plottable3DBase.HighlightColor"/>.</summary>
        protected override void RenderPlottableHighlight(RenderPack rp, HitTestResult hit)
        {
            rp.Graphics.Draw(edgeMesh, PrimitiveKind.Lines, ModelToClip, new DrawStyle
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

            Matrix4x4 toClip = ModelToClip;
            SceneTransform scene = Axes.Scene;
            int nu = Nu, nv = Nv;
            var px = new Pixel[nu * nv];
            var depth = new double[nu * nv];
            var ok = new bool[nu * nv];
            for (int i = 0; i < nu; i++)
            {
                for (int j = 0; j < nv; j++)
                {
                    int v = Vertex(i, j);
                    if (!Finite(Zs[i, j])) continue;
                    Vector4 clip = MathUtil.Transform(new Vector4((float)Xs[i, j], (float)Ys[i, j], (float)Zs[i, j], 1f), toClip);
                    if (clip.W <= 1e-6f) continue;
                    ok[v] = scene.Project(toClip, Xs[i, j], Ys[i, j], Zs[i, j], out px[v]);
                    depth[v] = clip.Z / clip.W;
                }
            }

            for (int i = 0; i < nu - 1; i++)
            {
                for (int j = 0; j < nv - 1; j++)
                {
                    int a = Vertex(i, j), b = Vertex(i + 1, j), c = Vertex(i + 1, j + 1), d = Vertex(i, j + 1);
                    if (!ok[a] || !ok[b] || !ok[c] || !ok[d]) continue;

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
                    hits.Add(new HitTestResult(this, i * (nv - 1) + j, ToAxes(point), 0f, z, HitElementKind.Face)
                    {
                        Tag = new QuadHitInfo { I = i, J = j, Triangle = triangle, W0 = w0, W1 = w1, W2 = w2 },
                    });
                }
            }

            hits.Sort((h1, h2) => h1.Depth.CompareTo(h2.Depth));
            return hits;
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
