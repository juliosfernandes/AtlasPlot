using System;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using Plot3D.Rendering;

namespace Plot3D.Plottables
{
    /// <summary>
    /// Points in 3D, optionally connected by a line (like ScottPlot's Scatter): <see cref="LineStyle"/> and
    /// <see cref="MarkerStyle"/> with shortcut properties, plus optional coloring by Z through a colormap.
    /// </summary>
    public class Scatter3D : Plottable3DBase,
        IHasLine, IHasMarker, IHasLegendText, IHasColormap, IHitTestable, ISelectable, ITransparent
    {
        private readonly GpuMesh mesh = new GpuMesh(3, 4);
        private bool dirty = true;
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
        public Color MarkerColor { get { return MarkerStyle.Color; } set { MarkerStyle.Color = value; dirty = true; } }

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
            set { colormap = value; dirty = true; }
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

        /// <summary>Call after modifying the arrays in place.</summary>
        public void Invalidate()
        {
            dirty = true;
            InvalidateSelection();
        }

        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < Xs.Length; i++) limits = limits.Expand(Xs[i], Ys[i], Zs[i]);
            return limits;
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
                LineColor = LineColor, LineWidth = LineWidth,
                MarkerColor = MarkerColor, MarkerSize = MarkerSize,
            };
        }

        private void Upload()
        {
            int n = Xs.Length;
            var data = new float[n * 7];

            var zRange = CoordinateRange.NotSet;
            if (colormap != null)
                foreach (double z in Zs) zRange = zRange.Expanded(z);

            Vector4 solid = MarkerColor.ToVector4();
            for (int i = 0, k = 0; i < n; i++)
            {
                data[k++] = (float)Xs[i]; data[k++] = (float)Ys[i]; data[k++] = (float)Zs[i];
                Vector4 c = colormap != null
                    ? colormap.GetColor(zRange.Normalize(Zs[i])).WithAlpha(MarkerColor.A).ToVector4()
                    : solid;
                data[k++] = c.X; data[k++] = c.Y; data[k++] = c.Z; data[k++] = c.W;
            }
            mesh.SetVertices(data);
            dirty = false;
        }

        public override void Render(RenderPack rp)
        {
            if (Xs.Length == 0) return;
            if (dirty) Upload();

            var shader = rp.Shaders.VertexColor;
            shader.Use();
            shader.Set("uMvp", Axes.DataToClip);

            if (LineStyle.CanBeRendered && Xs.Length > 1)
            {
                // with a colormap the line follows the vertex colors, otherwise it uses LineColor
                shader.Set("uOverrideColor", colormap != null ? Colors.Transparent : LineColor);
                shader.Set("uRoundPoints", 0);
                shader.Set("uPointSize", 1f);
                GL.LineWidth(LineWidth);
                mesh.Draw(PrimitiveType.LineStrip);
                GL.LineWidth(1f);
            }

            if (MarkerStyle.CanBeRendered)
            {
                shader.Set("uOverrideColor", Colors.Transparent);
                shader.Set("uRoundPoints", MarkerStyle.Shape == MarkerShape.FilledCircle ? 1 : 0);
                shader.Set("uPointSize", MarkerSize);
                mesh.Draw(PrimitiveType.Points);
            }

            shader.Set("uOverrideColor", Colors.Transparent);
            RenderSelection(rp);
        }

        public HitTestResult HitTest(Pixel pixel, float tolerancePx)
        {
            return HitTestElements(pixel, tolerancePx, Xs.Length);
        }

        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            mesh.Dispose();
            dirty = true;
        }
    }
}
