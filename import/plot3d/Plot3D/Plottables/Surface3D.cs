using System;
using System.Collections.Generic;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using Plot3D.Colormaps;
using Plot3D.Rendering;

namespace Plot3D.Plottables
{
    /// <summary>
    /// Surface z = f(x, y) on a rectilinear grid: Zs[i, j] is the height at (Xs[i], Ys[j]).
    /// NaN heights leave holes. Colored by height through a colormap, with diffuse lighting.
    /// </summary>
    public class Surface3D : Plottable3DBase, IHitTestable, ISelectable, ITransparent
    {
        private readonly GpuMesh fillMesh = new GpuMesh(3, 3, 4);
        private readonly GpuMesh wireMesh = new GpuMesh(3);
        private bool dirty = true;

        public Surface3D(double[] xs, double[] ys, double[,] zs)
        {
            SetData(xs, ys, zs);
        }

        public double[] Xs { get; private set; }
        public double[] Ys { get; private set; }
        public double[,] Zs { get; private set; }

        public IColormap Colormap { get; set; } = new Viridis();

        /// <summary>If set, overrides the colormap with a single color.</summary>
        public Color? SolidColor { get; set; }

        /// <summary>Colormap range; if null the min/max of Zs is used.</summary>
        public ColormapRange? ColorRange { get; set; }

        public float Opacity { get; set; } = 1f;
        public float Ambient { get; set; } = 0.35f;

        public bool ShowWireframe { get; set; }
        public Color WireframeColor { get; set; } = new Color(0, 0, 0, 70);

        public bool IsTransparent { get { return Opacity < 1f; } }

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

        /// <summary>Call after modifying the arrays in place or changing color options.</summary>
        public void Invalidate()
        {
            dirty = true;
            InvalidateSelection();
        }

        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < Xs.Length; i++)
                for (int j = 0; j < Ys.Length; j++)
                    limits = limits.Expand(Xs[i], Ys[j], Zs[i, j]);
            return limits;
        }

        protected override Vector3d GetElementPosition(int index)
        {
            int i = index / Ys.Length, j = index % Ys.Length;
            return new Vector3d(Xs[i], Ys[j], Zs[i, j]);
        }

        private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        private void Upload()
        {
            int nx = Xs.Length, ny = Ys.Length;

            ColormapRange range;
            if (ColorRange.HasValue) range = ColorRange.Value;
            else
            {
                double zMin = double.PositiveInfinity, zMax = double.NegativeInfinity;
                foreach (double z in Zs)
                {
                    if (!Finite(z)) continue;
                    zMin = Math.Min(zMin, z); zMax = Math.Max(zMax, z);
                }
                range = new ColormapRange(zMin, zMax);
            }

            var vertices = new float[nx * ny * 10];
            int k = 0;
            for (int i = 0; i < nx; i++)
            {
                int i0 = Math.Max(i - 1, 0), i1 = Math.Min(i + 1, nx - 1);
                for (int j = 0; j < ny; j++)
                {
                    int j0 = Math.Max(j - 1, 0), j1 = Math.Min(j + 1, ny - 1);
                    double z = Zs[i, j];

                    // data-space normal from central differences: n = (-dz/dx, -dz/dy, 1)
                    double dzdx = (Zs[i1, j] - Zs[i0, j]) / (Xs[i1] - Xs[i0]);
                    double dzdy = (Zs[i, j1] - Zs[i, j0]) / (Ys[j1] - Ys[j0]);
                    var n = new Vector3d(-dzdx, -dzdy, 1.0);
                    n = Finite(n.X) && Finite(n.Y) ? n.Normalized() : Vector3d.UnitZ;

                    Color c = SolidColor ?? Colormap.GetColor(range.Normalize(z));

                    vertices[k++] = (float)Xs[i]; vertices[k++] = (float)Ys[j]; vertices[k++] = Finite(z) ? (float)z : 0f;
                    vertices[k++] = (float)n.X; vertices[k++] = (float)n.Y; vertices[k++] = (float)n.Z;
                    vertices[k++] = c.R / 255f; vertices[k++] = c.G / 255f; vertices[k++] = c.B / 255f; vertices[k++] = c.A / 255f;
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

            fillMesh.SetVertices(vertices);
            fillMesh.SetIndices(triangles.ToArray());

            // wireframe reuses positions only
            var positions = new float[nx * ny * 3];
            for (int v = 0; v < nx * ny; v++)
            {
                positions[v * 3] = vertices[v * 10];
                positions[v * 3 + 1] = vertices[v * 10 + 1];
                positions[v * 3 + 2] = vertices[v * 10 + 2];
            }
            wireMesh.SetVertices(positions);
            wireMesh.SetIndices(lines.ToArray());

            dirty = false;
        }

        public override void Render(RenderPack rp)
        {
            if (dirty) Upload();

            var lit = rp.Shaders.Lit;
            lit.Use();
            lit.Set("uMvp", rp.DataMvp);
            lit.Set("uNormalScale", rp.NormalScale);
            lit.Set("uLightDir", rp.LightDirection);
            lit.Set("uAmbient", Ambient);
            lit.Set("uOpacity", Opacity);

            if (ShowWireframe)
            {
                GL.Enable(EnableCap.PolygonOffsetFill);
                GL.PolygonOffset(1f, 1f);
            }
            fillMesh.Draw(PrimitiveType.Triangles);
            GL.Disable(EnableCap.PolygonOffsetFill);

            if (ShowWireframe)
            {
                var flat = rp.Shaders.UniformColor;
                flat.Use();
                flat.Set("uMvp", rp.DataMvp);
                flat.Set("uColor", WireframeColor);
                GL.LineWidth(1f);
                wireMesh.Draw(PrimitiveType.Lines);
            }

            RenderSelection(rp);
        }

        /// <summary>Nearest projected grid vertex within the tolerance. O(nx·ny) per call.</summary>
        public HitTestResult HitTest(PlotTransform transform, Pixel pixel, float tolerancePx)
        {
            int best = -1;
            float bestDistance = tolerancePx;
            int ny = Ys.Length;
            for (int i = 0; i < Xs.Length; i++)
            {
                for (int j = 0; j < ny; j++)
                {
                    double z = Zs[i, j];
                    if (!Finite(z)) continue;
                    Pixel p;
                    if (!transform.TryGetPixel(Xs[i], Ys[j], z, out p)) continue;
                    float d = p.DistanceTo(pixel);
                    if (d <= bestDistance)
                    {
                        bestDistance = d;
                        best = i * ny + j;
                    }
                }
            }
            return best < 0 ? null : new HitTestResult(this, best, GetElementPosition(best), bestDistance);
        }

        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            fillMesh.Dispose();
            wireMesh.Dispose();
            dirty = true;
        }
    }
}
