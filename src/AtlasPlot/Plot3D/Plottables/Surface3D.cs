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
    public class Surface3D : SurfaceBase3D, IHitTestable, ISelectable
    {
        private readonly MeshData wireMesh = new MeshData();
        private readonly MeshData markerMesh = new MeshData();
        private int markerEvery = 1;

        /// <summary>The surface zs[i, j] over (xs[i], ys[j]).</summary>
        public Surface3D(double[] xs, double[] ys, double[,] zs)
            : base(false, 70)
        {
            SetData(xs, ys, zs);
        }

        /// <summary>The X values of the grid.</summary>
        public double[] Xs { get; private set; }
        /// <summary>The Y values of the grid.</summary>
        public double[] Ys { get; private set; }
        /// <summary>The heights: Zs[i, j] at (Xs[i], Ys[j]).</summary>
        public double[,] Zs { get; private set; }

        /// <summary>Draws a marker on every n-th node in each direction (useful for dense grids).</summary>
        public int MarkerEvery
        {
            get { return markerEvery; }
            set { markerEvery = Math.Max(1, value); Invalidate(); }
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
            for (int i = 0; i < Xs.Length; i++)
                for (int j = 0; j < Ys.Length; j++)
                    limits = limits.Expanded(Xs[i], Ys[j], Zs[i, j]);
            return ToAxes(limits);   // the data is in the body frame
        }

        /// <inheritdoc/>
        protected override Coordinates3D GetElementCoordinates(int index)
        {
            int i = index / Ys.Length, j = index % Ys.Length;
            if (!NodeInRange(i, j)) return new Coordinates3D(double.NaN, double.NaN, double.NaN);   // not drawn: not hit nor selected
            return new Coordinates3D(Xs[i], Ys[j], Zs[i, j]);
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

                    Color c = SolidColor ?? Colormap.ColorAt(range.Normalize(z));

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
                    bool za = Finite(Zs[i, j]) && NodeInRange(i, j);

                    if (i < nx - 1 && za && Finite(Zs[i + 1, j]) && NodeInRange(i + 1, j)) { lines.Add(a); lines.Add(b); }
                    if (j < ny - 1 && za && Finite(Zs[i, j + 1]) && NodeInRange(i, j + 1)) { lines.Add(a); lines.Add(d); }

                    if (i < nx - 1 && j < ny - 1 && CellInRange(i, j))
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
                    if (!Finite(Zs[i, j]) || !NodeInRange(i, j)) continue;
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
