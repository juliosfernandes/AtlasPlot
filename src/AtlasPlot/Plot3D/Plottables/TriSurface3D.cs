using System;
using System.Collections.Generic;
using System.Numerics;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D.Rendering;
using AtlasPlot.Triangulation;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using Colormap = ScottPlot.Colormap;
using LineStyle = ScottPlot.LineStyle;
using MarkerStyle = ScottPlot.MarkerStyle;
using LegendItem = ScottPlot.LegendItem;
using MarkerShape = ScottPlot.MarkerShape;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// Surface on an irregular grid: scattered samples (Xs[i], Ys[i], Zs[i]) connected by triangles. If no
    /// triangles are given they come from a 2D Delaunay triangulation of the XY positions. Colored by height,
    /// lit with smooth (vertex-averaged) normals, with optional triangle edges and vertex markers.
    /// </summary>
    public class TriSurface3D : Plottable3DBase, IHasMarker, IHasLegendText, IHasColormap, IHasColorAxis, IHitTestable, ISelectable, ITransparent, IOccluder
    {
        private readonly MeshData fillMesh = new MeshData();
        private readonly MeshData edgeMesh = new MeshData();
        private readonly MeshData markerMesh = new MeshData();
        private IColormap colormap = new ScottPlot.Colormaps.Viridis();
        private Color? solidColor;
        private CoordinateRange? colormapRange;

        /// <summary>A surface through the vertices (xs[i], ys[i], zs[i]) joined by <paramref name="triangles"/>.</summary>
        /// <param name="xs">X of each vertex.</param>
        /// <param name="ys">Y of each vertex.</param>
        /// <param name="zs">Z of each vertex.</param>
        /// <param name="triangles">Vertex indices, three per triangle; null computes a Delaunay triangulation in XY.</param>
        public TriSurface3D(double[] xs, double[] ys, double[] zs, int[] triangles = null)
        {
            SetData(xs, ys, zs, triangles);
        }

        /// <summary>X of each vertex.</summary>
        public double[] Xs { get; private set; }
        /// <summary>Y of each vertex.</summary>
        public double[] Ys { get; private set; }
        /// <summary>Z of each vertex.</summary>
        public double[] Zs { get; private set; }

        /// <summary>Vertex indices, three per triangle.</summary>
        public int[] Triangles { get; private set; }

        /// <summary>Number of triangles.</summary>
        public int TriangleCount { get { return Triangles.Length / 3; } }

        /// <inheritdoc/>
        public IColormap Colormap { get { return colormap; } set { colormap = value; Invalidate(); } }

        private Color[] vertexColors;

        /// <summary>
        /// Explicit color per sample (overrides colormap and solid color). Colors are interpolated inside each
        /// triangle (smoothly on the GPU and in the SVG/Skia backends).
        /// </summary>
        public Color[] VertexColors
        {
            get { return vertexColors; }
            set
            {
                if (value != null && value.Length != Xs.Length) throw new ArgumentException("one color per sample is required");
                vertexColors = value;
                Invalidate();
            }
        }
        /// <summary>One color for the whole surface instead of the colormap (null: colormap).</summary>
        public Color? SolidColor { get { return solidColor; } set { solidColor = value; Invalidate(); } }
        /// <summary>The Z range mapped onto the colormap (null: the data range).</summary>
        public CoordinateRange? ColormapRange { get { return colormapRange; } set { colormapRange = value; Invalidate(); } }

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

        /// <summary>Triangle edges (visible by default). Width in screen pixels.</summary>
        public LineStyle EdgeLineStyle { get; } = new LineStyle { Color = new Color(0, 0, 0, 110), Width = 1f };

        /// <summary>Shows the triangle edges.</summary>
        public bool ShowEdges { get { return EdgeLineStyle.IsVisible; } set { EdgeLineStyle.IsVisible = value; } }

        /// <summary>Markers on the sample points (hidden by default). Size in screen pixels.</summary>
        public MarkerStyle MarkerStyle { get; } = new MarkerStyle { IsVisible = false, Shape = MarkerShape.FilledCircle, Size = 5f, LineWidth = 1.5f, MarkerColor = Colors.Black };

        /// <inheritdoc/>
        public float MarkerSize { get { return MarkerStyle.Size; } set { MarkerStyle.Size = value; } }
        /// <inheritdoc/>
        public Color MarkerColor { get { return MarkerStyle.GetColor(); } set { MarkerStyle.MarkerColor = value; } }
        /// <summary>Marker shape at the vertices (a shortcut to <see cref="MarkerStyle"/>).</summary>
        public MarkerShape MarkerShape { get { return MarkerStyle.Shape; } set { MarkerStyle.Shape = value; } }

        /// <summary>If true (default) markers take the colormap color of their sample; otherwise <see cref="MarkerColor"/>.</summary>
        public bool MarkersUseColormap { get; set; } = true;

        /// <summary>Shows markers at the vertices.</summary>
        public void ShowMarkers(MarkerShape shape = MarkerShape.FilledCircle, float size = 5f)
        {
            MarkerStyle.Shape = shape;
            MarkerStyle.Size = size;
            MarkerStyle.IsVisible = true;
        }

        /// <summary>Replaces the vertices and triangles (null triangles: a Delaunay triangulation of the XY points).</summary>
        public void SetData(double[] xs, double[] ys, double[] zs, int[] triangles = null)
        {
            if (xs == null || ys == null || zs == null) throw new ArgumentNullException();
            if (xs.Length != ys.Length || xs.Length != zs.Length)
                throw new ArgumentException("xs, ys and zs must have the same length");
            triangles = triangles ?? Delaunay2D.Triangulate(xs, ys);
            if (triangles.Length % 3 != 0) throw new ArgumentException("triangles must hold three indices per triangle");
            foreach (int index in triangles)
                if (index < 0 || index >= xs.Length) throw new ArgumentException("triangle index out of range");

            Xs = xs; Ys = ys; Zs = zs;
            Triangles = triangles;
            normalXs = normalYs = normalZs = null;
            ClearSelection();
            Invalidate();
        }

        private double[] normalXs, normalYs, normalZs;

        /// <summary>
        /// Uses these normals per vertex instead of averaging the faces around each vertex. For closed or folded meshes
        /// (an imported model, Bézier patches) where the default, which turns face normals up (+Z) as for terrain data,
        /// would cancel them out. Only the direction matters (lighting is two-sided). Null clears them.
        /// </summary>
        public void SetVertexNormals(double[] nx, double[] ny, double[] nz)
        {
            if (nx == null || ny == null || nz == null) { normalXs = normalYs = normalZs = null; Invalidate(); return; }
            if (nx.Length != Xs.Length || ny.Length != Xs.Length || nz.Length != Xs.Length)
                throw new ArgumentException("one normal per vertex");
            normalXs = nx; normalYs = ny; normalZs = nz;
            Invalidate();
        }

        /// <inheritdoc/>
        public CoordinateRange GetColorRange()
        {
            if (colormapRange.HasValue) return colormapRange.Value;
            var range = CoordinateRange.NoLimits;
            foreach (double z in Zs) range = range.Including(z);
            return range;
        }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < Xs.Length; i++) limits = limits.Expand(Xs[i], Ys[i], Zs[i]);
            return ToAxes(limits);   // the data is in the body frame
        }

        /// <inheritdoc/>
        protected override Coordinates3D GetElementCoordinates(int index)
        {
            return new Coordinates3D(Xs[index], Ys[index], Zs[index]);
        }

        /// <inheritdoc/>
        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText, FillColor = solidColor ?? colormap.GetColor(0.5) };
        }

        private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        /// <inheritdoc/>
        protected override void BuildGeometry()
        {
            translucentColors = false;
            int n = Xs.Length;

            CoordinateRange range = colormapRange ?? CoordinateRange.NoLimits;
            if (!colormapRange.HasValue)
                foreach (double z in Zs) range = range.Including(z);

            var positions = new float[n * 3];
            var colors = new float[n * 4];
            for (int i = 0; i < n; i++)
            {
                positions[i * 3] = (float)Xs[i];
                positions[i * 3 + 1] = (float)Ys[i];
                positions[i * 3 + 2] = Finite(Zs[i]) ? (float)Zs[i] : 0f;
                Color c = vertexColors != null ? vertexColors[i] : solidColor ?? colormap.GetColor(range.Normalize(Zs[i]));
                colors[i * 4] = c.R / 255f; colors[i * 4 + 1] = c.G / 255f; colors[i * 4 + 2] = c.B / 255f; colors[i * 4 + 3] = c.A / 255f;
                if (c.A < 255) translucentColors = true;
            }

            // smooth normals: area-weighted average of the face normals around each vertex (data space)
            var normalSums = new Vector3d[n];
            var indices = new List<uint>(Triangles.Length);
            var edges = new HashSet<long>();
            var edgeIndices = new List<uint>();
            for (int t = 0; t < Triangles.Length; t += 3)
            {
                int a = Triangles[t], b = Triangles[t + 1], c = Triangles[t + 2];
                if (!Finite(Zs[a]) || !Finite(Zs[b]) || !Finite(Zs[c])) continue;

                var pa = new Vector3d(Xs[a], Ys[a], Zs[a]);
                Vector3d face = Vector3d.Cross(new Vector3d(Xs[b], Ys[b], Zs[b]) - pa, new Vector3d(Xs[c], Ys[c], Zs[c]) - pa);
                if (face.Z < 0) face = -face; // keep normals pointing up (+Z) for consistent lighting
                normalSums[a] += face; normalSums[b] += face; normalSums[c] += face;

                indices.Add((uint)a); indices.Add((uint)b); indices.Add((uint)c);
                AddEdge(edges, edgeIndices, a, b);
                AddEdge(edges, edgeIndices, b, c);
                AddEdge(edges, edgeIndices, c, a);
            }

            var normals = new float[n * 3];
            for (int i = 0; i < n; i++)
            {
                Vector3d nrm = normalXs != null ? new Vector3d(normalXs[i], normalYs[i], normalZs[i])
                             : normalSums[i];
                nrm = nrm.LengthSquared > 0 ? nrm.Normalized() : Vector3d.UnitZ;
                normals[i * 3] = (float)nrm.X; normals[i * 3 + 1] = (float)nrm.Y; normals[i * 3 + 2] = (float)nrm.Z;
            }

            fillMesh.Set(positions, colors, normals, indices.ToArray());
            edgeMesh.Set(positions, null, null, edgeIndices.ToArray());

            var markerPositions = new List<float>();
            var markerColors = new List<float>();
            for (int i = 0; i < n; i++)
            {
                if (!Finite(Zs[i])) continue;
                for (int k = 0; k < 3; k++) markerPositions.Add(positions[i * 3 + k]);
                for (int k = 0; k < 4; k++) markerColors.Add(colors[i * 4 + k]);
            }
            markerMesh.Set(markerPositions.ToArray(), markerColors.ToArray());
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

            var mvp = ModelToClip;
            var depth = IsTransparent ? DepthMode.ReadOnly : DepthMode.Normal;
            bool overlays = EdgeLineStyle.CanBeRendered || MarkerStyle.CanBeRendered();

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
                PushBack = GetHover(rp) != null || overlays, // keep edges/markers on top of the fill
            });

            if (EdgeLineStyle.CanBeRendered)
            {
                rp.Graphics.Draw(edgeMesh, PrimitiveKind.Lines, mvp, new DrawStyle
                {
                    Color = EdgeLineStyle.Color,
                    LineWidth = EdgeLineStyle.Width,
                    Opacity = Opacity,
                    Depth = depth,
                });
            }

            if (MarkerStyle.CanBeRendered())
            {
                rp.Graphics.Draw(markerMesh, PrimitiveKind.Points, mvp, new DrawStyle
                {
                    Color = MarkersUseColormap ? (Color?)null : MarkerStyle.GetColor(),
                    PointSize = MarkerStyle.Size,
                    PointShape = MarkerStyle.Shape,
                    PointLineWidth = MarkerStyle.LineWidth,
                    Opacity = Opacity,
                    Depth = depth,
                });
            }

            RenderInteractionOverlays(rp);
        }

        /// <inheritdoc/>
        protected override HitElementKind ElementKind { get { return HitElementKind.Vertex; } }

        /// <summary>Whole-object hover: every edge redrawn in <see cref="Plottable3DBase.HighlightColor"/>.</summary>
        protected override void RenderPlottableHighlight(RenderPack rp, HitTestResult hit)
        {
            rp.Graphics.Draw(edgeMesh, PrimitiveKind.Lines, ModelToClip, new DrawStyle
            {
                Color = HighlightColor, LineWidth = 1.5f, Depth = DepthMode.Normal,
            });
        }

        /// <inheritdoc/>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            return HitTestElements(pixel, tolerance, Xs.Length);
        }

        /// <inheritdoc/>
        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            fillMesh.Release();
            edgeMesh.Release();
            markerMesh.Release();
        }
    }
}
