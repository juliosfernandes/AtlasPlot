using System;
using System.Collections.Generic;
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
using LegendItem = ScottPlot.LegendItem;
using MarkerShape = ScottPlot.MarkerShape;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// Surface z = f(x, y) on a rectilinear grid: Zs[i, j] is the height at (Xs[i], Ys[j]).
    /// NaN heights leave holes. Colored by height through a colormap, with diffuse lighting.
    /// </summary>
    public class Surface3D : Plottable3DBase, IHasMarker, IHasLegendText, IHasColormap, IHasColorAxis, IHitTestable, ISelectable, ITransparent, IOccluder
    {
        private readonly MeshData fillMesh = new MeshData();
        private readonly MeshData wireMesh = new MeshData();
        private readonly MeshData markerMesh = new MeshData();
        private int markerEvery = 1;

        /// <summary>The surface zs[i, j] over (xs[i], ys[j]).</summary>
        public Surface3D(double[] xs, double[] ys, double[,] zs)
        {
            SetData(xs, ys, zs);
        }

        /// <summary>The X values of the grid.</summary>
        public double[] Xs { get; private set; }
        /// <summary>The Y values of the grid.</summary>
        public double[] Ys { get; private set; }
        /// <summary>The heights: Zs[i, j] at (Xs[i], Ys[j]).</summary>
        public double[,] Zs { get; private set; }

        private IColormap colormap = new ScottPlot.Colormaps.Viridis();
        private Color? solidColor;
        private CoordinateRange? colormapRange;

        /// <summary>Colors are baked into the vertices, so setting it re-uploads the geometry once.</summary>
        public IColormap Colormap
        {
            get { return colormap; }
            set { colormap = value; Invalidate(); }
        }

        /// <summary>If set, overrides the colormap with a single color.</summary>
        public Color? SolidColor
        {
            get { return solidColor; }
            set { solidColor = value; Invalidate(); }
        }

        /// <summary>Range mapped onto the colormap; if null the min/max of Zs is used.</summary>
        public CoordinateRange? ColormapRange
        {
            get { return colormapRange; }
            set { colormapRange = value; Invalidate(); }
        }

        /// <summary>Opacity, 0 (invisible) to 1 (opaque).</summary>
        public float Opacity { get; set; } = 1f;
        /// <summary>Fraction of light that does not depend on the face orientation (0 = dark shadows, 1 = no shading).</summary>
        public float Ambient { get; set; } = 0.35f;

        /// <summary>If false, colors are drawn as they are (no shading): best for reading values against a colorbar.</summary>
        public bool IsLit { get; set; } = true;

        /// <summary>Edges of the grid cells (the quads, without their diagonals). Width in screen pixels.</summary>
        public LineStyle EdgeLineStyle { get; } = new LineStyle { IsVisible = false, Color = new Color(0, 0, 0, 70), Width = 1f };

        /// <summary>Shows the grid lines on the surface.</summary>
        public bool ShowEdges { get { return EdgeLineStyle.IsVisible; } set { EdgeLineStyle.IsVisible = value; } }

        /// <summary>Same as <see cref="ShowEdges"/>.</summary>
        public bool ShowWireframe { get { return ShowEdges; } set { ShowEdges = value; } }

        /// <summary>Color of the grid lines.</summary>
        public Color WireframeColor { get { return EdgeLineStyle.Color; } set { EdgeLineStyle.Color = value; } }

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

        /// <summary>
        /// Markers drawn at the grid nodes (hidden by default). Like scatter markers, their size and stroke are in
        /// screen pixels, so they keep their size while zooming or rotating.
        /// </summary>
        public MarkerStyle MarkerStyle { get; } = new MarkerStyle { IsVisible = false, Shape = MarkerShape.FilledCircle, Size = 5f, LineWidth = 1.5f, MarkerColor = Colors.Black };

        /// <inheritdoc/>
        public float MarkerSize { get { return MarkerStyle.Size; } set { MarkerStyle.Size = value; } }
        /// <inheritdoc/>
        public Color MarkerColor { get { return MarkerStyle.GetColor(); } set { MarkerStyle.MarkerColor = value; } }
        /// <summary>Marker shape at the nodes (a shortcut to <see cref="MarkerStyle"/>).</summary>
        public MarkerShape MarkerShape { get { return MarkerStyle.Shape; } set { MarkerStyle.Shape = value; } }

        /// <summary>If true (default) markers take the colormap color of their node; otherwise <see cref="MarkerColor"/>.</summary>
        public bool MarkersUseColormap { get; set; } = true;

        /// <summary>Draws a marker on every n-th node in each direction (useful for dense grids).</summary>
        public int MarkerEvery
        {
            get { return markerEvery; }
            set { markerEvery = Math.Max(1, value); Invalidate(); }
        }

        /// <summary>Shortcut: shows markers with the given shape and size.</summary>
        public void ShowMarkers(MarkerShape shape = MarkerShape.FilledCircle, float size = 5f)
        {
            MarkerStyle.Shape = shape;
            MarkerStyle.Size = size;
            MarkerStyle.IsVisible = true;
        }

        /// <summary>Replaces the grid (the arrays are used, not copied).</summary>
        public void SetData(double[] xs, double[] ys, double[,] zs)
        {
            if (xs == null || ys == null || zs == null) throw new ArgumentNullException();
            if (zs.GetLength(0) != xs.Length || zs.GetLength(1) != ys.Length)
                throw new ArgumentException("zs must be [xs.Length, ys.Length]");
            if (xs.Length < 2 || ys.Length < 2)
                throw new ArgumentException("At least a 2x2 grid is required");
            Xs = xs; Ys = ys; Zs = zs;
            ClearSelection();
            Invalidate();
        }


        /// <inheritdoc/>
        public CoordinateRange GetColorRange()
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
            for (int i = 0; i < Xs.Length; i++)
                for (int j = 0; j < Ys.Length; j++)
                    limits = limits.Expand(Xs[i], Ys[j], Zs[i, j]);
            return ToAxes(limits);   // the data is in the body frame
        }

        /// <inheritdoc/>
        protected override Coordinates3D GetElementCoordinates(int index)
        {
            int i = index / Ys.Length, j = index % Ys.Length;
            return new Coordinates3D(Xs[i], Ys[j], Zs[i, j]);
        }

        /// <inheritdoc/>
        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText, FillColor = SolidColor ?? Colormap.GetColor(0.5) };
        }

        private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        /// <inheritdoc/>
        protected override void BuildGeometry()
        {
            translucentColors = false;
            int nx = Xs.Length, ny = Ys.Length;

            CoordinateRange range;
            if (ColormapRange.HasValue) range = ColormapRange.Value;
            else
            {
                range = CoordinateRange.NoLimits;
                foreach (double z in Zs) range = range.Including(z);
            }

            int count = nx * ny;
            var positions = new float[count * 3];
            var normals = new float[count * 3];
            var colors = new float[count * 4];
            for (int i = 0; i < nx; i++)
            {
                int i0 = Math.Max(i - 1, 0), i1 = Math.Min(i + 1, nx - 1);
                for (int j = 0; j < ny; j++)
                {
                    int j0 = Math.Max(j - 1, 0), j1 = Math.Min(j + 1, ny - 1);
                    int v = i * ny + j;
                    double z = Zs[i, j];

                    // data-space normal from central differences: n = (-dz/dx, -dz/dy, 1)
                    double dzdx = (Zs[i1, j] - Zs[i0, j]) / (Xs[i1] - Xs[i0]);
                    double dzdy = (Zs[i, j1] - Zs[i, j0]) / (Ys[j1] - Ys[j0]);
                    var n = new Vector3d(-dzdx, -dzdy, 1.0);
                    n = Finite(n.X) && Finite(n.Y) ? n.Normalized() : Vector3d.UnitZ;

                    Color c = SolidColor ?? Colormap.GetColor(range.Normalize(z));

                    positions[v * 3] = (float)Xs[i]; positions[v * 3 + 1] = (float)Ys[j]; positions[v * 3 + 2] = Finite(z) ? (float)z : 0f;
                    normals[v * 3] = (float)n.X; normals[v * 3 + 1] = (float)n.Y; normals[v * 3 + 2] = (float)n.Z;
                    colors[v * 4] = c.R / 255f; colors[v * 4 + 1] = c.G / 255f; colors[v * 4 + 2] = c.B / 255f; colors[v * 4 + 3] = c.A / 255f;
                    if (c.A < 255) translucentColors = true;
                }
            }

            var triangles = new List<uint>((nx - 1) * (ny - 1) * 6);
            var lines = new List<uint>((nx - 1) * ny * 2 + nx * (ny - 1) * 2);
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < ny; j++)
                {
                    uint a = (uint)(i * ny + j);
                    uint b = (uint)((i + 1) * ny + j);
                    uint d = (uint)(i * ny + j + 1);
                    bool za = Finite(Zs[i, j]);

                    if (i < nx - 1 && za && Finite(Zs[i + 1, j])) { lines.Add(a); lines.Add(b); }
                    if (j < ny - 1 && za && Finite(Zs[i, j + 1])) { lines.Add(a); lines.Add(d); }

                    if (i < nx - 1 && j < ny - 1)
                    {
                        uint c = (uint)((i + 1) * ny + j + 1);
                        if (za && Finite(Zs[i + 1, j]) && Finite(Zs[i + 1, j + 1]) && Finite(Zs[i, j + 1]))
                        {
                            triangles.Add(a); triangles.Add(b); triangles.Add(c);
                            triangles.Add(a); triangles.Add(c); triangles.Add(d);
                        }
                    }
                }
            }

            fillMesh.Set(positions, colors, normals, triangles.ToArray());

            // marker nodes: finite vertices on the MarkerEvery sub-grid, with their colormap colors
            var markerPositions = new List<float>();
            var markerColors = new List<float>();
            for (int i = 0; i < nx; i += markerEvery)
            {
                for (int j = 0; j < ny; j += markerEvery)
                {
                    if (!Finite(Zs[i, j])) continue;
                    int v = i * ny + j;
                    for (int c = 0; c < 3; c++) markerPositions.Add(positions[v * 3 + c]);
                    for (int c = 0; c < 4; c++) markerColors.Add(colors[v * 4 + c]);
                }
            }
            markerMesh.Set(markerPositions.ToArray(), markerColors.ToArray());
            wireMesh.Set(positions, null, null, lines.ToArray());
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
                PushBack = GetHover(rp) != null || EdgeLineStyle.CanBeRendered || MarkerStyle.CanBeRendered(), // keep lines/markers on top of the fill
            });

            if (EdgeLineStyle.CanBeRendered)
            {
                rp.Graphics.Draw(wireMesh, PrimitiveKind.Lines, mvp, new DrawStyle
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
            rp.Graphics.Draw(wireMesh, PrimitiveKind.Lines, ModelToClip, new DrawStyle
            {
                Color = HighlightColor, LineWidth = 1.5f, Depth = DepthMode.Normal,
            });
        }

        /// <inheritdoc/>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            return HitTestElements(pixel, tolerance, Xs.Length * Ys.Length);
        }

        /// <inheritdoc/>
        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            fillMesh.Release();
            wireMesh.Release();
            markerMesh.Release();
        }
    }
}
