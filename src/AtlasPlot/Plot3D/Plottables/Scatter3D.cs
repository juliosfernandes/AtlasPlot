using System;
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

        /// <summary>If set, points and line are colored by their Z value.</summary>
        public IColormap Colormap
        {
            get { return colormap; }
            set { colormap = value; Invalidate(); }
        }

        /// <inheritdoc/>
        public bool IsTransparent { get { return LineStyle.Color.A < 255 || MarkerStyle.GetColor().A < 255; } }

        /// <summary>Replaces the points (the arrays are used, not copied).</summary>
        public void SetData(double[] xs, double[] ys, double[] zs)
        {
            if (xs == null || ys == null || zs == null) throw new ArgumentNullException();
            if (xs.Length != ys.Length || xs.Length != zs.Length)
                throw new ArgumentException("xs, ys and zs must have the same length");
            Xs = xs; Ys = ys; Zs = zs;
            ClearSelection();
            Invalidate();
        }

        /// <inheritdoc/>
        public CoordinateRange GetColorRange()
        {
            var range = CoordinateRange.NoLimits;
            foreach (double z in Zs) range = range.Including(z);
            return range;
        }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < Xs.Length; i++) limits = limits.Expanded(Xs[i], Ys[i], Zs[i]);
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
        /// trajectory up to where the plane is), a window that slides along a long record. The points left out are not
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
                positions[i * 3] = (float)Xs[first + i];
                positions[i * 3 + 1] = (float)Ys[first + i];
                positions[i * 3 + 2] = (float)Zs[first + i];
            }

            float[] colors = null;
            if (colormap != null)
            {
                var zRange = CoordinateRange.NoLimits;
                foreach (double z in Zs) zRange = zRange.Including(z);
                colors = new float[n * 4];
                for (int i = 0; i < n; i++)
                {
                    Vector4 c = colormap.ColorAt(zRange.Normalize(Zs[first + i])).WithAlpha(MarkerColor.A).ToVector4();
                    colors[i * 4] = c.X; colors[i * 4 + 1] = c.Y; colors[i * 4 + 2] = c.Z; colors[i * 4 + 3] = c.W;
                }
            }

            mesh.Set(positions, colors);
        }

        /// <inheritdoc/>
        public override void Render(RenderPack rp)
        {
            if (DrawnCount == 0) return;
            Prepare(rp); // no-op unless the data changed

            var mvp = ModelToClip;
            var depth = IsTransparent ? DepthMode.ReadOnly : DepthMode.Normal;

            if (LineStyle.CanBeRendered && DrawnCount > 1)
            {
                // with a colormap the line follows the vertex colors, otherwise it uses LineColor
                rp.Graphics.Draw(mesh, PrimitiveKind.LineStrip, mvp, new DrawStyle
                {
                    Color = colormap != null ? (Color?)null : LineColor,
                    LineWidth = LineWidth,
                    Depth = depth,
                });
            }

            if (MarkerStyle.CanBeRendered())
            {
                rp.Graphics.Draw(mesh, PrimitiveKind.Points, mvp, new DrawStyle
                {
                    Color = colormap != null ? (Color?)null : MarkerColor,
                    PointSize = MarkerSize,
                    PointShape = MarkerStyle.Shape,
                    PointLineWidth = MarkerStyle.LineWidth,
                    Depth = depth,
                });
            }

            RenderInteractionOverlays(rp);
        }

        /// <summary>Whole-object hover: the line and markers redrawn thicker in <see cref="Plottable3DBase.HighlightColor"/>.</summary>
        protected override void RenderPlottableHighlight(RenderPack rp, HitTestResult hit)
        {
            var mvp = ModelToClip;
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
        }
    }
}
