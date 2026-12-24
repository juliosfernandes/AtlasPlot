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
    public class TriSurface3D : SurfaceBase3D, IHitTestable, ISelectable
    {
        private readonly MeshData edgeMesh = new MeshData();
        private readonly MeshData markerMesh = new MeshData();

        /// <summary>A surface through the vertices (xs[i], ys[i], zs[i]) joined by <paramref name="triangles"/>.</summary>
        /// <param name="xs">X of each vertex.</param>
        /// <param name="ys">Y of each vertex.</param>
        /// <param name="zs">Z of each vertex.</param>
        /// <param name="triangles">Vertex indices, three per triangle; null computes a Delaunay triangulation in XY.</param>
        public TriSurface3D(double[] xs, double[] ys, double[] zs, int[] triangles = null)
            : base(true, 110)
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
        public override CoordinateRange GetColorRange()
        {
            if (ColormapRange.HasValue) return ColormapRange.Value;
            var range = CoordinateRange.NoLimits;
            foreach (double z in Zs) range = range.Including(z);
            return range;
        }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < Xs.Length; i++) limits = Include(limits, Xs[i], Ys[i], Zs[i]);
            return ToAxes(limits);   // the data is in the body frame
        }

        /// <inheritdoc/>
        protected override Coordinates3D GetElementCoordinates(int index)
        {
            return new Coordinates3D(Xs[index], Ys[index], Zs[index]);
        }

        private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        /// <inheritdoc/>
        protected override void BuildGeometry()
        {
            translucentColors = false;
            int n = Xs.Length;
            double[] xs = ToMesh(Axes.XAxis, Xs), ys = ToMesh(Axes.YAxis, Ys), zs = ToMesh(Axes.ZAxis, Zs);

            CoordinateRange range = ColormapRange ?? CoordinateRange.NoLimits;
            if (!ColormapRange.HasValue)
                foreach (double z in Zs) range = range.Including(z);

            var positions = new float[n * 3];
            var colors = new float[n * 4];
            for (int i = 0; i < n; i++)
            {
                if (!Finite(xs[i]) || !Finite(ys[i])) zs[i] = double.NaN;   // what the axes cannot show leaves a hole
                bool hole = !Finite(zs[i]);
                positions[i * 3] = hole ? 0f : (float)xs[i];
                positions[i * 3 + 1] = hole ? 0f : (float)ys[i];
                positions[i * 3 + 2] = hole ? 0f : (float)zs[i];
                Color c = vertexColors != null ? vertexColors[i] : ColorOf(Zs[i], range);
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
                if (!Finite(zs[a]) || !Finite(zs[b]) || !Finite(zs[c])) continue;

                var pa = new Vector3d(xs[a], ys[a], zs[a]);
                Vector3d face = Vector3d.Cross(new Vector3d(xs[b], ys[b], zs[b]) - pa, new Vector3d(xs[c], ys[c], zs[c]) - pa);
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
                Vector3d nrm = normalXs != null ? new Vector3d(normalXs[i] * Slope(Axes.XAxis, Xs[i]), normalYs[i] * Slope(Axes.YAxis, Ys[i]), normalZs[i] * Slope(Axes.ZAxis, Zs[i]))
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
                if (!Finite(zs[i])) continue;
                for (int k = 0; k < 3; k++) markerPositions.Add(positions[i * 3 + k]);
                for (int k = 0; k < 4; k++) markerColors.Add(colors[i * 4 + k]);
            }
            markerMesh.Set(markerPositions.ToArray(), markerColors.ToArray());
        }

        // data units per mesh unit at a value: what a normal given in data units is to be multiplied by (1 on a linear axis)
        private static double Slope(IAxis3D axis, double value) { return axis == null || axis.Scale == AxisScaleType.Linear ? 1 : value * Math.Log(10); }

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
            rp.Graphics.Draw(edgeMesh, PrimitiveKind.Lines, MeshToClip, new DrawStyle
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
