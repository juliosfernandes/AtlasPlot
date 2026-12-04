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
    public class Surface3D : Plottable3DBase, IHasLegendText, IHasColormap, IHitTestable, ISelectable, ITransparent
    {
        private readonly GpuMesh fillMesh = new GpuMesh(3, 3, 4);
        private readonly GpuMesh wireMesh = new GpuMesh(3);

        public Surface3D(double[] xs, double[] ys, double[,] zs)
        {
            SetData(xs, ys, zs);
        }

        public double[] Xs { get; private set; }
        public double[] Ys { get; private set; }
        public double[,] Zs { get; private set; }

        private IColormap colormap = new Viridis();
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


        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < Xs.Length; i++)
                for (int j = 0; j < Ys.Length; j++)
                    limits = limits.Expand(Xs[i], Ys[j], Zs[i, j]);
            return limits;
        }

        protected override Coordinates3D GetElementCoordinates(int index)
        {
            int i = index / Ys.Length, j = index % Ys.Length;
            return new Coordinates3D(Xs[i], Ys[j], Zs[i, j]);
        }

        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText, FillColor = SolidColor ?? Colormap.GetColor(0.5) };
        }

        private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        protected override void UploadGeometry(RenderPack rp)
        {
            int nx = Xs.Length, ny = Ys.Length;

            CoordinateRange range;
            if (ColormapRange.HasValue) range = ColormapRange.Value;
            else
            {
                range = CoordinateRange.NotSet;
                foreach (double z in Zs) range = range.Expanded(z);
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

        }

        public override void Render(RenderPack rp)
        {
            Prepare(rp); // no-op unless the data changed

            var lit = rp.Shaders.Lit;
            lit.Use();
            lit.Set("uMvp", Axes.DataToClip);
            lit.Set("uNormalScale", Axes.NormalScale);
            lit.Set("uLightDir", Axes.Scene.LightDirection);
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
                flat.Set("uMvp", Axes.DataToClip);
                flat.Set("uColor", WireframeColor);
                GL.LineWidth(1f);
                wireMesh.Draw(PrimitiveType.Lines);
            }

            RenderSelection(rp);
        }

        public HitTestResult HitTest(Pixel pixel, float tolerancePx)
        {
            return HitTestElements(pixel, tolerancePx, Xs.Length * Ys.Length);
        }

        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            fillMesh.Dispose();
            wireMesh.Dispose();
        }
    }
}
