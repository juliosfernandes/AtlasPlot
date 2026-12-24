using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using Colormap = ScottPlot.Colormap;
using LineStyle = ScottPlot.LineStyle;
using MarkerStyle = ScottPlot.MarkerStyle;
using LegendItem = ScottPlot.LegendItem;
using MarkerShape = ScottPlot.MarkerShape;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// Points in 3D, optionally connected by a line (like ScottPlot's Scatter): <see cref="LineStyle"/> and
    /// <see cref="MarkerStyle"/> with shortcut properties, plus optional coloring by Z through a colormap.
    /// </summary>
    public class Scatter3D : Plottable3DBase,
        IHasLine, IHasMarker, IHasLegendText, IHasColormap, IHasColorAxis, IHitTestable, ISelectable, ITransparent, ISelectableRegion, ISelectionPreview
    {
        private readonly MeshData mesh = new MeshData();
        private IColormap colormap;

        /// <summary>Points at (xs[i], ys[i], zs[i]); the arrays are used, not copied.</summary>
        public Scatter3D(double[] xs, double[] ys, double[] zs)
        {
            LineStyle = new LineStyle { Width = 1.5f, Color = new Color(31, 119, 180) };
            MarkerStyle = new MarkerStyle { Shape = MarkerShape.FilledCircle, Size = 6f, LineWidth = 1.5f, MarkerColor = new Color(31, 119, 180) };
            SetData(xs, ys, zs);
        }

        /// <summary>The X values.</summary>
        public double[] Xs { get; private set; }
        /// <summary>The Y values.</summary>
        public double[] Ys { get; private set; }
        /// <summary>The Z values.</summary>
        public double[] Zs { get; private set; }
        /// <summary>Number of points.</summary>
        public int Count { get { return Xs.Length; } }

        /// <inheritdoc/>
        public LineStyle LineStyle { get; private set; }
        /// <inheritdoc/>
        public MarkerStyle MarkerStyle { get; private set; }

        /// <inheritdoc/>
        public float LineWidth { get { return LineStyle.Width; } set { LineStyle.Width = value; } }
        /// <inheritdoc/>
        public Color LineColor { get { return LineStyle.Color; } set { LineStyle.Color = value; } }
        /// <inheritdoc/>
        public float MarkerSize { get { return MarkerStyle.Size; } set { MarkerStyle.Size = value; } }
        /// <inheritdoc/>
        public Color MarkerColor { get { return MarkerStyle.GetColor(); } set { MarkerStyle.MarkerColor = value; Invalidate(); } }
        /// <summary>Marker shape (a shortcut to <see cref="MarkerStyle"/>).</summary>
        public MarkerShape MarkerShape { get { return MarkerStyle.Shape; } set { MarkerStyle.Shape = value; } }

        /// <summary>Sets line and marker color.</summary>
        public Color Color
        {
            get { return MarkerStyle.GetColor(); }
            set { LineStyle.Color = value; MarkerColor = value; }
        }

        /// <summary>If set, points and line are colored by <see cref="ColorValues"/>, or by their Z value without them.</summary>
        public IColormap Colormap
        {
            get { return colormap; }
            set { colormap = value; Invalidate(); }
        }

        private double[] colorValues;
        private CoordinateRange? colormapRange;
        private Color[] pointColors;
        private float[] pointSizes;

        /// <summary>
        /// A value per point for the <see cref="Colormap"/>, a fourth variable besides X, Y and Z (null: Z). Setting it without
        /// a colormap sets Viridis.
        /// </summary>
        public double[] ColorValues
        {
            get { return colorValues; }
            set
            {
                CheckLength(value);
                colorValues = value;
                if (value != null && colormap == null) colormap = new ScottPlot.Colormaps.Viridis();
                Invalidate();
            }
        }

        /// <summary>The range of values mapped onto the colormap (null: the range of the data).</summary>
        public CoordinateRange? ColormapRange
        {
            get { return colormapRange; }
            set { colormapRange = value; Invalidate(); }
        }

        /// <summary>A color per point, instead of the colormap and <see cref="MarkerColor"/> (null: none). The line takes them too.</summary>
        public Color[] PointColors
        {
            get { return pointColors; }
            set { CheckLength(value); pointColors = value; Invalidate(); }
        }

        /// <summary>
        /// The diameter of the marker of each point, in pixels, instead of <see cref="MarkerSize"/> (null: that one for all).
        /// Sizes are drawn to the nearest half pixel; points of size 0 have no marker.
        /// </summary>
        public float[] PointSizes
        {
            get { return pointSizes; }
            set { CheckLength(value); pointSizes = value; Invalidate(); }
        }

        private void CheckLength(System.Array values)
        {
            if (values != null && values.Length != Xs.Length) throw new ArgumentException("one value per point is required");
        }

        private bool HasPointColors { get { return pointColors != null || colormap != null; } }

        private Color ColorAt(int index, CoordinateRange range)
        {
            if (pointColors != null) return pointColors[index];
            return colormap.ColorAt(range.Normalize((colorValues ?? Zs)[index])).WithAlpha(MarkerColor.A);
        }

        /// <inheritdoc/>
        public bool IsTransparent { get { return LineStyle.Color.A < 255 || MarkerStyle.GetColor().A < 255 || translucentPoints; } }

        /// <summary>Replaces the points (the arrays are used, not copied).</summary>
        public void SetData(double[] xs, double[] ys, double[] zs)
        {
            if (xs == null || ys == null || zs == null) throw new ArgumentNullException();
            if (xs.Length != ys.Length || xs.Length != zs.Length)
                throw new ArgumentException("xs, ys and zs must have the same length");
            Xs = xs; Ys = ys; Zs = zs;
            // what was given per point no longer fits another number of them
            if (colorValues != null && colorValues.Length != xs.Length) colorValues = null;
            if (pointColors != null && pointColors.Length != xs.Length) pointColors = null;
            if (pointSizes != null && pointSizes.Length != xs.Length) pointSizes = null;
            ClearSelection();
            Invalidate();
        }

        /// <inheritdoc/>
        public CoordinateRange GetColorRange()
        {
            if (colormapRange.HasValue) return colormapRange.Value;
            var range = CoordinateRange.NoLimits;
            foreach (double z in colorValues ?? Zs) range = range.Including(z);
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
            if (index < FirstDrawn || index > LastDrawn) return new Coordinates3D(double.NaN, double.NaN, double.NaN);   // not drawn: not hit nor selected
            return new Coordinates3D(Xs[index], Ys[index], Zs[index]);
        }

        private int? minRenderIndex, maxRenderIndex;

        /// <summary>
        /// The first point drawn, or null for the first one. With <see cref="MaxRenderIndex"/> it draws only a part of
        /// the points without changing the data, as ScottPlot's signal plots do: a path that grows in an animation (the
        /// part already traveled), a window that slides along a long record. The points left out are not
        /// hit or selected, the colormap keeps the range of all the data, and so do the axes.
        /// </summary>
        public int? MinRenderIndex { get { return minRenderIndex; } set { if (minRenderIndex != value) { minRenderIndex = value; Invalidate(); } } }

        /// <summary>The last point drawn, or null for the last one (see <see cref="MinRenderIndex"/>).</summary>
        public int? MaxRenderIndex { get { return maxRenderIndex; } set { if (maxRenderIndex != value) { maxRenderIndex = value; Invalidate(); } } }

        private int FirstDrawn { get { return Math.Max(0, minRenderIndex ?? 0); } }

        private int LastDrawn { get { return Math.Min(Xs.Length - 1, maxRenderIndex ?? Xs.Length - 1); } }

        private int DrawnCount { get { return Math.Max(0, LastDrawn - FirstDrawn + 1); } }

        /// <inheritdoc/>
        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem
            {
                LabelText = LegendText,
                LineColor = colormap != null ? colormap.ColorAt(0.5) : LineColor,
                LineWidth = LineWidth,
                MarkerColor = colormap != null ? colormap.ColorAt(0.5) : MarkerColor,
                MarkerSize = MarkerSize,
            };
        }

        /// <inheritdoc/>
        protected override void BuildGeometry()
        {
            int first = FirstDrawn, n = DrawnCount;
            var positions = new float[n * 3];
            for (int i = 0; i < n; i++)
            {
                Coordinates3D p = Axes.ToMesh(new Coordinates3D(Xs[first + i], Ys[first + i], Zs[first + i]));
                positions[i * 3] = (float)p.X;
                positions[i * 3 + 1] = (float)p.Y;
                positions[i * 3 + 2] = (float)p.Z;
            }

            float[] colors = null;
            translucentPoints = false;
            if (HasPointColors)
            {
                CoordinateRange range = GetColorRange();
                colors = new float[n * 4];
                for (int i = 0; i < n; i++)
                {
                    Color color = ColorAt(first + i, range);
                    if (pointColors != null && color.A < 255) translucentPoints = true;
                    Vector4 c = color.ToVector4();
                    colors[i * 4] = c.X; colors[i * 4 + 1] = c.Y; colors[i * 4 + 2] = c.Z; colors[i * 4 + 3] = c.W;
                }
            }

            mesh.Set(positions, colors);
            BuildSizes(positions, colors, first, n);
        }

        // the backends draw the points of a mesh in one size: a mesh for each size there is
        private void BuildSizes(float[] positions, float[] colors, int first, int n)
        {
            foreach (MeshData m in sizeMeshes.Values) m.Release();
            sizeMeshes.Clear();
            if (pointSizes == null) return;
            var groups = new SortedDictionary<float, List<int>>();
            for (int i = 0; i < n; i++)
            {
                float size = (float)Math.Round(pointSizes[first + i] * 2) / 2;
                if (!(size > 0) || float.IsInfinity(size)) continue;
                List<int> group;
                if (!groups.TryGetValue(size, out group)) groups[size] = group = new List<int>();
                group.Add(i);
            }
            foreach (KeyValuePair<float, List<int>> g in groups)
            {
                var p = new float[g.Value.Count * 3];
                float[] c = colors != null ? new float[g.Value.Count * 4] : null;
                for (int k = 0; k < g.Value.Count; k++)
                {
                    Array.Copy(positions, g.Value[k] * 3, p, k * 3, 3);
                    if (c != null) Array.Copy(colors, g.Value[k] * 4, c, k * 4, 4);
                }
                var m = new MeshData();
                m.Set(p, c);
                sizeMeshes[g.Key] = m;
            }
        }

        private readonly SortedDictionary<float, MeshData> sizeMeshes = new SortedDictionary<float, MeshData>();
        private bool translucentPoints;

        /// <inheritdoc/>
        public override void Render(RenderPack rp)
        {
            if (DrawnCount == 0) return;
            Prepare(rp); // no-op unless the data changed

            var mvp = MeshToClip;
            var depth = IsTransparent ? DepthMode.ReadOnly : DepthMode.Normal;

            if (LineStyle.CanBeRendered && DrawnCount > 1)
            {
                // with a colormap the line follows the vertex colors, otherwise it uses LineColor
                rp.Graphics.Draw(mesh, PrimitiveKind.LineStrip, mvp, new DrawStyle
                {
                    Color = HasPointColors ? (Color?)null : LineColor,
                    LineWidth = LineWidth,
                    Depth = depth,
                });
            }

            if (MarkerStyle.CanBeRendered())
            {
                if (pointSizes == null) DrawMarkers(rp, mesh, MarkerSize, mvp, depth);
                else foreach (KeyValuePair<float, MeshData> m in sizeMeshes) DrawMarkers(rp, m.Value, m.Key, mvp, depth);
            }

            RenderInteractionOverlays(rp);
        }

        private void DrawMarkers(RenderPack rp, MeshData points, float size, Matrix4x4 mvp, DepthMode depth)
        {
            rp.Graphics.Draw(points, PrimitiveKind.Points, mvp, new DrawStyle
            {
                Color = HasPointColors ? (Color?)null : MarkerColor,
                PointSize = size,
                PointShape = MarkerStyle.Shape,
                PointLineWidth = MarkerStyle.LineWidth,
                Depth = depth,
            });
        }

        /// <summary>Whole-object hover: the line and markers redrawn thicker in <see cref="Plottable3DBase.HighlightColor"/>.</summary>
        protected override void RenderPlottableHighlight(RenderPack rp, HitTestResult hit)
        {
            var mvp = MeshToClip;
            if (DrawnCount > 1)
                rp.Graphics.Draw(mesh, PrimitiveKind.LineStrip, mvp, new DrawStyle
                {
                    Color = HighlightColor, LineWidth = Math.Max(LineWidth, 1f) + 3f, Depth = DepthMode.Disabled,
                });
            rp.Graphics.Draw(mesh, PrimitiveKind.Points, mvp, new DrawStyle
            {
                Color = HighlightColor, PointSize = Math.Max(MarkerSize, 4f) + 4f, PointShape = MarkerShape.FilledCircle, Depth = DepthMode.Disabled,
            });
            RenderElementHighlight(rp, hit);
        }

        /// <summary>Adds the points inside <paramref name="region"/> (viewport pixels) to the selection, or removes them.</summary>
        public void SelectRegion(PixelRect region, bool deselect)
        {
            SelectElementsInRegion(region, deselect, Xs.Length);
        }

        /// <inheritdoc/>
        public void PreviewRegion(PixelRect region, bool deselect) { PreviewElementsInRegion(region, deselect, Xs.Length); }

        /// <inheritdoc/>
        public void EndPreview() { EndElementPreview(); }

        /// <inheritdoc/>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            return HitTestElements(pixel, tolerance, Xs.Length);
        }

        /// <inheritdoc/>
        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            mesh.Release();
            foreach (MeshData m in sizeMeshes.Values) m.Release();
        }
    }
}
