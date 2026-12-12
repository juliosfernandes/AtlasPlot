using System;
using System.Numerics;
using AtlasPlot.Plot3D.Rendering;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// Points in 3D, optionally connected by a line (like ScottPlot's Scatter): <see cref="LineStyle"/> and
    /// <see cref="MarkerStyle"/> with shortcut properties, plus optional coloring by Z through a colormap.
    /// </summary>
    public class Scatter3D : Plottable3DBase,
        IHasLine, IHasMarker, IHasLegendText, IHasColormap, IHasColorAxis, IHitTestable3D, ISelectable3D, ITransparent, ISelectableRegion
    {
        private readonly MeshData mesh = new MeshData();
        private IColormap colormap;

        public Scatter3D(double[] xs, double[] ys, double[] zs)
        {
            LineStyle = new LineStyle { Width = 1.5f, Color = Colors.Blue };
            MarkerStyle = new MarkerStyle { Size = 6f, Color = Colors.Blue };
            SetData(xs, ys, zs);
        }

        public double[] Xs { get; private set; }
        public double[] Ys { get; private set; }
        public double[] Zs { get; private set; }
        public int Count { get { return Xs.Length; } }

        public LineStyle LineStyle { get; private set; }
        public MarkerStyle MarkerStyle { get; private set; }

        public float LineWidth { get { return LineStyle.Width; } set { LineStyle.Width = value; } }
        public Color LineColor { get { return LineStyle.Color; } set { LineStyle.Color = value; } }
        public float MarkerSize { get { return MarkerStyle.Size; } set { MarkerStyle.Size = value; } }
        public Color MarkerColor { get { return MarkerStyle.Color; } set { MarkerStyle.Color = value; Invalidate(); } }
        public MarkerShape MarkerShape { get { return MarkerStyle.Shape; } set { MarkerStyle.Shape = value; } }

        /// <summary>Sets line and marker color.</summary>
        public Color Color
        {
            get { return MarkerStyle.Color; }
            set { LineStyle.Color = value; MarkerColor = value; }
        }

        /// <summary>If set, points and line are colored by their Z value.</summary>
        public IColormap Colormap
        {
            get { return colormap; }
            set { colormap = value; Invalidate(); }
        }

        public bool IsTransparent { get { return LineStyle.Color.A < 255 || MarkerStyle.Color.A < 255; } }

        public void SetData(double[] xs, double[] ys, double[] zs)
        {
            if (xs == null || ys == null || zs == null) throw new ArgumentNullException();
            if (xs.Length != ys.Length || xs.Length != zs.Length)
                throw new ArgumentException("xs, ys and zs must have the same length");
            Xs = xs; Ys = ys; Zs = zs;
            ClearSelection();
            Invalidate();
        }

        public CoordinateRange GetColorRange()
        {
            var range = CoordinateRange.NotSet;
            foreach (double z in Zs) range = range.Expanded(z);
            return range;
        }

        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < Xs.Length; i++) limits = limits.Expand(Xs[i], Ys[i], Zs[i]);
            return ToAxes(limits);   // the data is in the body frame
        }

        protected override Coordinates3D GetElementCoordinates(int index)
        {
            return new Coordinates3D(Xs[index], Ys[index], Zs[index]);
        }

        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem
            {
                LabelText = LegendText,
                LineColor = colormap != null ? colormap.GetColor(0.5) : LineColor,
                LineWidth = LineWidth,
                MarkerColor = colormap != null ? colormap.GetColor(0.5) : MarkerColor,
                MarkerSize = MarkerSize,
            };
        }

        protected override void BuildGeometry()
        {
            int n = Xs.Length;
            var positions = new float[n * 3];
            for (int i = 0; i < n; i++)
            {
                positions[i * 3] = (float)Xs[i];
                positions[i * 3 + 1] = (float)Ys[i];
                positions[i * 3 + 2] = (float)Zs[i];
            }

            float[] colors = null;
            if (colormap != null)
            {
                var zRange = CoordinateRange.NotSet;
                foreach (double z in Zs) zRange = zRange.Expanded(z);
                colors = new float[n * 4];
                for (int i = 0; i < n; i++)
                {
                    Vector4 c = colormap.GetColor(zRange.Normalize(Zs[i])).WithAlpha(MarkerColor.A).ToVector4();
                    colors[i * 4] = c.X; colors[i * 4 + 1] = c.Y; colors[i * 4 + 2] = c.Z; colors[i * 4 + 3] = c.W;
                }
            }

            mesh.Set(positions, colors);
        }

        public override void Render(RenderPack rp)
        {
            if (Xs.Length == 0) return;
            Prepare(rp); // no-op unless the data changed

            var mvp = ModelToClip;
            var depth = IsTransparent ? DepthMode.ReadOnly : DepthMode.Normal;

            if (LineStyle.CanBeRendered && Xs.Length > 1)
            {
                // with a colormap the line follows the vertex colors, otherwise it uses LineColor
                rp.Graphics.Draw(mesh, PrimitiveKind.LineStrip, mvp, new DrawStyle
                {
                    Color = colormap != null ? (Color?)null : LineColor,
                    LineWidth = LineWidth,
                    Depth = depth,
                });
            }

            if (MarkerStyle.CanBeRendered)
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
            if (Xs.Length > 1)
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

        public HitTestResult HitTest(Pixel pixel, float tolerancePx)
        {
            return HitTestElements(pixel, tolerancePx, Xs.Length);
        }

        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            mesh.Release();
        }
    }
}
