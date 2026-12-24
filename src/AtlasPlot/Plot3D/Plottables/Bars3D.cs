using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Extensibility;
using AtlasPlot.Plot3D.Rendering;
using AtlasPlot.Plot3D.TickGenerators;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using LineStyle = ScottPlot.LineStyle;
using LegendItem = ScottPlot.LegendItem;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// Upright bars: one at each (<see cref="Xs"/>[i], <see cref="Ys"/>[i]), from <see cref="Base"/> to <see cref="Heights"/>[i].
    /// Colored by height through the colormap, in one color (<see cref="SurfaceBase3D.SolidColor"/>) or each in its own
    /// (<see cref="BarColors"/>). A bar can be hit, highlighted and selected; NaN heights have none.
    /// </summary>
    public class Bars3D : SurfaceBase3D, IHitTestable, ISelectable
    {
        private readonly MeshData edgeMesh = new MeshData(), markerMesh = new MeshData();
        private readonly MeshData selectionEdges = new MeshData(), highlightEdges = new MeshData();
        private readonly List<int> drawn = new List<int>();   // the bar of each box of the mesh
        private Color[] barColors;
        private double baseHeight;
        private double? widthX, widthY;
        private bool outlineDirty = true;

        /// <summary>Bars centered at (<paramref name="xs"/>[i], <paramref name="ys"/>[i]); the arrays are used, not copied.</summary>
        public Bars3D(double[] xs, double[] ys, double[] heights)
            : base(true, 160)
        {
            fillMesh.TrianglesPerPart = 2;   // the faces are large: their distances alone do not say which is in front
            SetData(xs, ys, heights);
        }

        /// <summary>X of the center of each bar.</summary>
        public double[] Xs { get; private set; }
        /// <summary>Y of the center of each bar.</summary>
        public double[] Ys { get; private set; }
        /// <summary>Where each bar ends, on the Z axis.</summary>
        public double[] Heights { get; private set; }

        /// <summary>Replaces the bars.</summary>
        public void SetData(double[] xs, double[] ys, double[] heights)
        {
            if (xs == null || ys == null || heights == null) throw new ArgumentNullException();
            if (xs.Length != ys.Length || xs.Length != heights.Length) throw new ArgumentException("xs, ys and heights must have the same length");
            Xs = xs; Ys = ys; Heights = heights;
            if (barColors != null && barColors.Length != xs.Length) barColors = null;
            ClearSelection();
            Invalidate();
        }

        /// <summary>Where the bars start. Default 0; on a logarithmic axis, which has no zero, the power of ten under the lowest bar.</summary>
        public double Base { get { return baseHeight; } set { baseHeight = value; Invalidate(); } }

        /// <summary>The width of the bars along X; null (the default) for 80% of the least distance between two of them.</summary>
        public double? WidthX { get { return widthX; } set { widthX = value; Invalidate(); } }

        /// <summary>The width of the bars along Y; null (the default) for 80% of the least distance between two of them.</summary>
        public double? WidthY { get { return widthY; } set { widthY = value; Invalidate(); } }

        /// <summary>A color per bar instead of the colormap (null: none).</summary>
        public Color[] BarColors
        {
            get { return barColors; }
            set
            {
                if (value != null && value.Length != Xs.Length) throw new ArgumentException("one color per bar is required");
                barColors = value;
                Invalidate();
            }
        }

        /// <inheritdoc/>
        public override CoordinateRange GetColorRange()
        {
            if (ColormapRange.HasValue) return ColormapRange.Value;
            var range = CoordinateRange.NoLimits;
            foreach (double h in Heights) range = range.Including(h);
            return range;
        }

        private static double Width(double[] centers)
        {
            var sorted = (double[])centers.Clone();
            Array.Sort(sorted);
            double least = double.PositiveInfinity;
            for (int i = 1; i < sorted.Length; i++)
            {
                double d = sorted[i] - sorted[i - 1];
                if (d > 1e-9 * Math.Abs(sorted[sorted.Length - 1] - sorted[0]) && d < least) least = d;
            }
            return 0.8 * (double.IsInfinity(least) ? 1 : least);
        }

        private double Bottom()
        {
            if (baseHeight > 0 || Axes.ZAxis == null || Axes.ZAxis.Scale == AxisScaleType.Linear) return baseHeight;
            double least = double.PositiveInfinity;
            foreach (double h in Heights) if (h > 0 && h < least) least = h;
            return double.IsInfinity(least) ? 1 : Math.Pow(10, Math.Ceiling(Math.Log10(least)) - 1);
        }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            double wx = (widthX ?? Width(Xs)) / 2, wy = (widthY ?? Width(Ys)) / 2, bottom = Bottom();
            for (int i = 0; i < Xs.Length; i++)
            {
                if (double.IsNaN(Heights[i])) continue;
                limits = Include(limits, Xs[i] - wx, Ys[i] - wy, Heights[i]);
                limits = Include(limits, Xs[i] + wx, Ys[i] + wy, bottom);
            }
            return ToAxes(limits);
        }

        // the corners of the faces of a box (bits: x, y, z) and the direction each face looks in
        private static readonly int[,] Faces = { { 0, 4, 6, 2 }, { 1, 3, 7, 5 }, { 0, 1, 5, 4 }, { 2, 6, 7, 3 }, { 0, 2, 3, 1 }, { 4, 5, 7, 6 } };
        private static readonly int[] Edges = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };

        // the corners of a bar in mesh units; false if it cannot be drawn
        private bool TryGetBox(int i, double wx, double wy, double bottom, out Coordinates3D low, out Coordinates3D high)
        {
            low = Axes.ToMesh(new Coordinates3D(Xs[i] - wx, Ys[i] - wy, Math.Min(bottom, Heights[i])));
            high = Axes.ToMesh(new Coordinates3D(Xs[i] + wx, Ys[i] + wy, Math.Max(bottom, Heights[i])));
            return low.AreReal && high.AreReal;
        }

        private static void AddCorner(List<float> list, int corner, Coordinates3D low, Coordinates3D high)
        {
            list.Add((float)((corner & 1) == 0 ? low.X : high.X));
            list.Add((float)((corner & 2) == 0 ? low.Y : high.Y));
            list.Add((float)((corner & 4) == 0 ? low.Z : high.Z));
        }

        /// <inheritdoc/>
        protected override void BuildGeometry()
        {
            translucentColors = false;
            outlineDirty = true;
            drawn.Clear();
            double wx = (widthX ?? Width(Xs)) / 2, wy = (widthY ?? Width(Ys)) / 2, bottom = Bottom();
            CoordinateRange range = GetColorRange();
            var positions = new List<float>();
            var normals = new List<float>();
            var colors = new List<float>();
            var indices = new List<uint>();
            var lines = new List<float>();
            var tops = new List<Coordinates3D>();
            var topColors = new List<float>();
            for (int i = 0; i < Xs.Length; i++)
            {
                Coordinates3D low, high;
                if (!TryGetBox(i, wx, wy, bottom, out low, out high)) continue;
                drawn.Add(i);
                Color c = barColors != null ? barColors[i] : ColorOf(Heights[i], range);
                if (c.A < 255) translucentColors = true;
                for (int f = 0; f < 6; f++)
                {
                    uint first = (uint)(positions.Count / 3);
                    for (int k = 0; k < 4; k++)
                    {
                        AddCorner(positions, Faces[f, k], low, high);
                        for (int axis = 0; axis < 3; axis++) normals.Add(f / 2 == axis ? (f % 2 == 0 ? -1f : 1f) : 0f);
                        colors.Add(c.R / 255f); colors.Add(c.G / 255f); colors.Add(c.B / 255f); colors.Add(c.A / 255f);
                    }
                    foreach (uint k in new uint[] { 0, 1, 2, 0, 2, 3 }) indices.Add(first + k);
                }
                foreach (int corner in Edges) AddCorner(lines, corner, low, high);
                tops.Add(new Coordinates3D(Xs[i], Ys[i], Heights[i]));
                topColors.Add(c.R / 255f); topColors.Add(c.G / 255f); topColors.Add(c.B / 255f); topColors.Add(c.A / 255f);
            }
            fillMesh.Set(positions.ToArray(), colors.ToArray(), normals.ToArray(), indices.ToArray());
            edgeMesh.Set(lines.ToArray());
            markerMesh.Set(ToMeshPositions(tops), topColors.ToArray());
        }

        /// <inheritdoc/>
        public override void Render(RenderPack rp)
        {
            Prepare(rp);
            Matrix4x4 mvp = MeshToClip;
            DepthMode depth = IsTransparent ? DepthMode.ReadOnly : DepthMode.Normal;
            rp.Graphics.Draw(fillMesh, PrimitiveKind.Triangles, mvp, new DrawStyle
            {
                Lit = IsLit, NormalMatrix = NormalMatrix, NormalScale = Axes.NormalScale, LightDirection = Axes.Scene.LightDirection,
                ViewDirection = Axes.Scene.ViewDirection, Ambient = Ambient, Opacity = Opacity, Depth = depth,
                PushBack = EdgeLineStyle.CanBeRendered || MarkerStyle.CanBeRendered(),
            });
            if (EdgeLineStyle.CanBeRendered)
                rp.Graphics.Draw(edgeMesh, PrimitiveKind.Lines, mvp, new DrawStyle { Color = EdgeLineStyle.Color, LineWidth = EdgeLineStyle.Width, Opacity = Opacity, Depth = depth });
            if (MarkerStyle.CanBeRendered())
                rp.Graphics.Draw(markerMesh, PrimitiveKind.Points, mvp, new DrawStyle
                {
                    Color = MarkersUseColormap ? (Color?)null : MarkerStyle.GetColor(), PointSize = MarkerStyle.Size, PointShape = MarkerStyle.Shape,
                    PointLineWidth = MarkerStyle.LineWidth, Opacity = Opacity, Depth = depth,
                });
            RenderInteractionOverlays(rp);
        }

        private void Outline(MeshData mesh, IEnumerable<int> bars)
        {
            double wx = (widthX ?? Width(Xs)) / 2, wy = (widthY ?? Width(Ys)) / 2, bottom = Bottom();
            var lines = new List<float>();
            foreach (int i in bars)
            {
                Coordinates3D low, high;
                if (i < 0 || i >= Xs.Length || !TryGetBox(i, wx, wy, bottom, out low, out high)) continue;
                foreach (int corner in Edges) AddCorner(lines, corner, low, high);
            }
            mesh.Set(lines.ToArray());
        }

        /// <inheritdoc/>
        protected override void RenderElementHighlight(RenderPack rp, HitTestResult hit)
        {
            Outline(highlightEdges, new[] { hit.Index });
            rp.Graphics.Draw(highlightEdges, PrimitiveKind.Lines, MeshToClip, new DrawStyle { Color = HighlightColor, LineWidth = 2.5f, Depth = DepthMode.Disabled });
        }

        /// <inheritdoc/>
        protected override void RenderSelection(RenderPack rp)
        {
            if (Selected.Count == 0) return;
            if (outlineDirty) { Outline(selectionEdges, Selected); outlineDirty = false; }
            rp.Graphics.Draw(selectionEdges, PrimitiveKind.Lines, MeshToClip, new DrawStyle { Color = SelectionColor, LineWidth = 3f, Depth = DepthMode.Disabled });
        }

        /// <inheritdoc/>
        public override void Select(HitTestResult hit, bool add)
        {
            base.Select(hit, add);
            outlineDirty = true;
        }

        /// <inheritdoc/>
        public override void ClearSelection()
        {
            base.ClearSelection();
            outlineDirty = true;
        }

        /// <inheritdoc/>
        protected override HitElementKind ElementKind { get { return HitElementKind.Face; } }

        /// <inheritdoc/>
        protected override Coordinates3D GetElementCoordinates(int index) { return new Coordinates3D(Xs[index], Ys[index], Heights[index]); }

        /// <summary>The bar under the pixel: its index, and the point of it that was hit.</summary>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            double depth;
            int triangle;
            Coordinates3D point;
            if (!TryGetFrontTriangle(fillMesh, pixel, out depth, out triangle, out point)) return null;
            return new HitTestResult(this, drawn[triangle / 12], ToAxes(point), 0f, depth, HitElementKind.Face);
        }

        /// <inheritdoc/>
        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            fillMesh.Release();
            edgeMesh.Release();
            markerMesh.Release();
            selectionEdges.Release();
            highlightEdges.Release();
        }
    }
}
