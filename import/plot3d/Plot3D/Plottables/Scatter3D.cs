using System;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using Plot3D.Colormaps;
using Plot3D.Rendering;

namespace Plot3D.Plottables
{
    /// <summary>Points in 3D, optionally connected by a line (like ScottPlot's Scatter).</summary>
    public class Scatter3D : Plottable3DBase, IHitTestable, ISelectable, ITransparent
    {
        private readonly GpuMesh mesh = new GpuMesh(3, 4);
        private bool dirty = true;

        public Scatter3D(double[] xs, double[] ys, double[] zs)
        {
            SetData(xs, ys, zs);
        }

        public double[] Xs { get; private set; }
        public double[] Ys { get; private set; }
        public double[] Zs { get; private set; }
        public int Count { get { return Xs.Length; } }

        public Color Color { get; set; } = Colors.Blue;

        /// <summary>If set, points are colored by their Z value instead of <see cref="Color"/>.</summary>
        public IColormap Colormap { get; set; }

        /// <summary>Marker diameter in pixels (0 hides markers).</summary>
        public float MarkerSize { get; set; } = 6f;

        /// <summary>Connecting line width in pixels (0 hides the line). Widths above 1 depend on driver support.</summary>
        public float LineWidth { get; set; } = 1.5f;

        public bool IsTransparent { get { return Color.A < 255; } }

        public void SetData(double[] xs, double[] ys, double[] zs)
        {
            if (xs == null || ys == null || zs == null) throw new ArgumentNullException();
            if (xs.Length != ys.Length || xs.Length != zs.Length)
                throw new ArgumentException("xs, ys and zs must have the same length");
            Xs = xs; Ys = ys; Zs = zs;
            ClearSelection();
            Invalidate();
        }

        /// <summary>Call after modifying the arrays in place, or after changing colors/colormap.</summary>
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

        protected override Vector3d GetElementPosition(int index)
        {
            return new Vector3d(Xs[index], Ys[index], Zs[index]);
        }

        private void Upload()
        {
            int n = Xs.Length;
            var data = new float[n * 7];
            double zMin = double.PositiveInfinity, zMax = double.NegativeInfinity;
            if (Colormap != null)
            {
                foreach (double z in Zs)
                {
                    if (double.IsNaN(z) || double.IsInfinity(z)) continue;
                    zMin = Math.Min(zMin, z); zMax = Math.Max(zMax, z);
                }
            }
            var range = new ColormapRange(zMin, zMax);
            Vector4 solid = Color.ToVector4();

            for (int i = 0, k = 0; i < n; i++)
            {
                data[k++] = (float)Xs[i]; data[k++] = (float)Ys[i]; data[k++] = (float)Zs[i];
                Vector4 c = Colormap != null ? Colormap.GetColor(range.Normalize(Zs[i])).WithAlpha(Color.A).ToVector4() : solid;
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
            shader.Set("uMvp", rp.DataMvp);
            shader.Set("uOverrideColor", Colors.Transparent);

            if (LineWidth > 0 && Xs.Length > 1)
            {
                shader.Set("uRoundPoints", 0);
                shader.Set("uPointSize", 1f);
                GL.LineWidth(LineWidth);
                mesh.Draw(PrimitiveType.LineStrip);
                GL.LineWidth(1f);
            }

            if (MarkerSize > 0)
            {
                shader.Set("uRoundPoints", 1);
                shader.Set("uPointSize", MarkerSize);
                mesh.Draw(PrimitiveType.Points);
            }

            RenderSelection(rp);
        }

        /// <summary>Nearest projected point within the tolerance. O(n) per call.</summary>
        public HitTestResult HitTest(PlotTransform transform, Pixel pixel, float tolerancePx)
        {
            int best = -1;
            float bestDistance = tolerancePx;
            for (int i = 0; i < Xs.Length; i++)
            {
                Pixel p;
                if (!transform.TryGetPixel(Xs[i], Ys[i], Zs[i], out p)) continue;
                float d = p.DistanceTo(pixel);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best < 0 ? null : new HitTestResult(this, best, GetElementPosition(best), bestDistance);
        }

        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            mesh.Dispose();
            dirty = true;
        }
    }
}
