using System;
using System.Collections.Generic;
using System.Numerics;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plot3D.Rendering;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using Colormap = ScottPlot.Colormap;
using LegendItem = ScottPlot.LegendItem;

namespace AtlasPlot.Cookbook
{
    /// <summary>
    /// Bubble plot in 5 dimensions (a user-defined plottable): each sample is a lit sphere at (x, y, z), colored by one
    /// value (colormap, colorbar) and sized by another.
    /// <para>
    /// Radii are fractions of the plot box, not data units: x, y and z usually have different units, and a sphere in
    /// data units would be stretched into an ellipsoid. Each frame the unit sphere is scaled by the inverse of the
    /// axes' data scale, so it is round on screen whatever the axis ranges (normals get the inverse scaling).
    /// </para>
    /// </summary>
    public class Bubble3D : Plottable3DBase, IHitTestable, ISelectable, IHasColorAxis
    {
        private readonly MeshData mesh = new MeshData();
        private Coordinates3D[] centers;
        private double[] colorValues, sizeValues;
        private static Vector3[] unitVertices;
        private static int[] unitTriangles;

        public Bubble3D(Coordinates3D[] centers, double[] colorValues, double[] sizeValues)
        {
            SetData(centers, colorValues, sizeValues);
        }

        public IColormap Colormap { get; set; } = new Viridis();

        /// <summary>Radius of the smallest and of the largest bubble, as fractions of the plot box half-size.</summary>
        public float MinRadius { get; set; } = 0.03f;
        public float MaxRadius { get; set; } = 0.12f;

        /// <summary>
        /// If true (default), the bubble's volume is proportional to the size value (radius ∝ ∛value, the natural
        /// reading of a sphere); otherwise the radius is.
        /// </summary>
        public bool VolumeProportional { get; set; } = true;

        public float Opacity { get; set; } = 1f;
        public float Ambient { get; set; } = 0.35f;

        /// <summary>Sphere tessellation: 0 = icosahedron (20 faces), each level × 4 faces (default 2: 320).</summary>
        public int Subdivisions { get; set; } = 2;

        public void SetData(Coordinates3D[] centers, double[] colorValues, double[] sizeValues)
        {
            if (centers == null || colorValues == null || sizeValues == null
                || colorValues.Length != centers.Length || sizeValues.Length != centers.Length)
                throw new ArgumentException("one color value and one size value per center");
            this.centers = centers;
            this.colorValues = colorValues;
            this.sizeValues = sizeValues;
            ClearSelection();
            Invalidate();
        }

        public CoordinateRange GetColorRange()
        {
            var range = CoordinateRange.NoLimits;
            foreach (double v in colorValues) range = range.Including(v);
            return range;
        }

        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            foreach (var c in centers) limits = limits.Expanded(c.X, c.Y, c.Z);
            return limits;
        }

        protected override void BuildGeometry()
        {
            // the spheres depend on the axis scales, so they are built in Render
        }

        public override void Render(RenderPack rp)
        {
            Prepare(rp);
            BuildSpheres(Axes.DataScale);
            rp.Graphics.Draw(mesh, PrimitiveKind.Triangles, MeshToClip, new DrawStyle
            {
                Lit = true,
                NormalScale = Axes.NormalScale,
                LightDirection = Axes.Scene.LightDirection,
                ViewDirection = Axes.Scene.ViewDirection,
                Ambient = Ambient,
                Opacity = Opacity,
                Depth = Opacity < 1f ? DepthMode.ReadOnly : DepthMode.Normal,
            });
            RenderInteractionOverlays(rp);
        }

        private void BuildSpheres(Vector3 dataScale)
        {
            EnsureUnitSphere(Math.Max(0, Math.Min(4, Subdivisions)));
            CoordinateRange colors = GetColorRange();
            double sMin = double.MaxValue, sMax = double.MinValue;
            foreach (double s in sizeValues) { sMin = Math.Min(sMin, s); sMax = Math.Max(sMax, s); }

            int nv = unitVertices.Length;
            var positions = new float[centers.Length * nv * 3];
            var normals = new float[centers.Length * nv * 3];
            var rgba = new float[centers.Length * nv * 4];
            var indices = new uint[centers.Length * unitTriangles.Length];
            for (int b = 0; b < centers.Length; b++)
            {
                double t = sMax > sMin ? (sizeValues[b] - sMin) / (sMax - sMin) : 1;
                if (VolumeProportional) t = Math.Pow(t, 1.0 / 3.0);
                double radius = MinRadius + (MaxRadius - MinRadius) * t;   // world units (box half-size = 1)
                Color c = Colormap.GetColor(colors.Normalize(colorValues[b]));
                Coordinates3D o = Axes.ToMesh(centers[b]);
                for (int k = 0; k < nv; k++)
                {
                    Vector3 u = unitVertices[k];
                    int i = (b * nv + k) * 3;
                    positions[i] = (float)(o.X + radius * u.X / dataScale.X);
                    positions[i + 1] = (float)(o.Y + radius * u.Y / dataScale.Y);
                    positions[i + 2] = (float)(o.Z + radius * u.Z / dataScale.Z);
                    // data-space normal: times NormalScale (1 / dataScale) it must give the world normal u
                    normals[i] = u.X * dataScale.X; normals[i + 1] = u.Y * dataScale.Y; normals[i + 2] = u.Z * dataScale.Z;
                    int j = (b * nv + k) * 4;
                    rgba[j] = c.R / 255f; rgba[j + 1] = c.G / 255f; rgba[j + 2] = c.B / 255f; rgba[j + 3] = c.A / 255f;
                }
                for (int k = 0; k < unitTriangles.Length; k++) indices[b * unitTriangles.Length + k] = (uint)(b * nv + unitTriangles[k]);
            }
            mesh.Set(positions, rgba, normals, indices);
        }

        private static int unitLevel = -1;

        /// <summary>Icosphere: an icosahedron with each triangle split in four <paramref name="level"/> times.</summary>
        private static void EnsureUnitSphere(int level)
        {
            if (unitLevel == level) return;
            double g = (1 + Math.Sqrt(5)) / 2;
            var v = new List<Vector3>();
            foreach (var p in new[] { new[] { -1, g, 0 }, new[] { 1, g, 0 }, new[] { -1, -g, 0 }, new[] { 1, -g, 0 },
                                      new[] { 0, -1, g }, new[] { 0, 1, g }, new[] { 0, -1, -g }, new[] { 0, 1, -g },
                                      new[] { g, 0, -1 }, new[] { g, 0, 1 }, new[] { -g, 0, -1 }, new[] { -g, 0, 1 } })
                v.Add(Vector3.Normalize(new Vector3((float)p[0], (float)p[1], (float)p[2])));
            var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                    3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int l = 0; l < level; l++)
            {
                var mid = new Dictionary<long, int>();
                var next = new List<int>();
                Func<int, int, int> m = (a, b) =>
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int index;
                    if (!mid.TryGetValue(key, out index))
                    {
                        index = v.Count;
                        v.Add(Vector3.Normalize((v[a] + v[b]) * 0.5f));
                        mid[key] = index;
                    }
                    return index;
                };
                for (int t = 0; t < f.Count; t += 3)
                {
                    int a = f[t], b = f[t + 1], c = f[t + 2];
                    int ab = m(a, b), bc = m(b, c), ca = m(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = next;
            }
            unitVertices = v.ToArray();
            unitTriangles = f.ToArray();
            unitLevel = level;
        }

        public HitTestResult HitTest(Pixel pixel, float tolerance) { return HitTestElements(pixel, tolerance, centers.Length); }

        protected override Coordinates3D GetElementCoordinates(int index) { return centers[index]; }

        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText, FillColor = Colormap.GetColor(0.6) };
        }
    }
}
