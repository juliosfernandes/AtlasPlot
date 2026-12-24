using System;
using System.Numerics;
using AtlasPlot.Plot3D.AxisPanels;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Default <see cref="IAxes3D"/> implementation (like ScottPlot's Axes class). A new plottable gets
    /// an instance with null axes; the ReplaceNullAxesWithDefaults render action fills them with the
    /// plot's default axes, unless the user assigned other axes first.
    /// </summary>
    public class PlotAxes3D : IAxes3D
    {
        /// <summary>Axes whose X, Y and Z axes are set later (a plottable added to a plot gets the default ones).</summary>
        public PlotAxes3D()
        {
        }

        /// <summary>Axes made of the given X, Y and Z axes.</summary>
        public PlotAxes3D(IAxis3D xAxis, IAxis3D yAxis, IAxis3D zAxis)
        {
            XAxis = xAxis;
            YAxis = yAxis;
            ZAxis = zAxis;
        }

        /// <inheritdoc/>
        public IAxis3D XAxis { get; set; }
        /// <inheritdoc/>
        public IAxis3D YAxis { get; set; }
        /// <inheritdoc/>
        public IAxis3D ZAxis { get; set; }

        /// <inheritdoc/>
        public SceneTransform Scene { get; set; }

        /// <inheritdoc/>
        public AxisLimits3D GetLimits()
        {
            return new AxisLimits3D(RangeOf(XAxis), RangeOf(YAxis), RangeOf(ZAxis));
        }

        private static CoordinateRange RangeOf(IAxis3D axis) { return axis != null ? axis.Range : CoordinateRange.NoLimits; }

        /// <inheritdoc/>
        public Vector3 DataScale
        {
            get
            {
                Vector3 box = Scene != null ? Scene.BoxAspect : Vector3.One;
                double sx = 2.0 * box.X / SafeSpan(MeshRange(XAxis));
                double sy = 2.0 * box.Y / SafeSpan(MeshRange(YAxis));
                double sz = 2.0 * box.Z / SafeSpan(MeshRange(ZAxis));
                if (Scene != null && Scene.EqualScale)
                {
                    // one scale for all axes, times the stretch of each, and the largest that fits the box
                    Vector3 k = Scene.AxisScale;
                    double s = Math.Min(sx / k.X, Math.Min(sy / k.Y, sz / k.Z));
                    sx = s * k.X; sy = s * k.Y; sz = s * k.Z;
                }
                return new Vector3((float)sx, (float)sy, (float)sz);
            }
        }

        /// <inheritdoc/>
        public Vector3 NormalScale
        {
            get
            {
                Vector3 s = DataScale;
                return new Vector3(1f / s.X, 1f / s.Y, 1f / s.Z);
            }
        }

        // the range as it is drawn: of the logarithms on a logarithmic axis
        private static CoordinateRange MeshRange(IAxis3D axis)
        {
            CoordinateRange r = RangeOf(axis);
            if (axis == null || !r.IsReal()) return CoordinateRange.NoLimits;
            double min = axis.ToMesh(r.Min), max = axis.ToMesh(r.Max);
            return double.IsNaN(min) || double.IsNaN(max) ? CoordinateRange.NoLimits : new CoordinateRange(min, max);
        }

        /// <inheritdoc/>
        public Coordinates3D ToMesh(Coordinates3D c)
        {
            return new Coordinates3D(XAxis != null ? XAxis.ToMesh(c.X) : c.X, YAxis != null ? YAxis.ToMesh(c.Y) : c.Y, ZAxis != null ? ZAxis.ToMesh(c.Z) : c.Z);
        }

        /// <inheritdoc/>
        public Coordinates3D FromMesh(Coordinates3D p)
        {
            return new Coordinates3D(XAxis != null ? XAxis.FromMesh(p.X) : p.X, YAxis != null ? YAxis.FromMesh(p.Y) : p.Y, ZAxis != null ? ZAxis.FromMesh(p.Z) : p.Z);
        }

        /// <inheritdoc/>
        public long MeshFrame
        {
            get { return new Rendering.GeometryKey()
                .Add(IsLog(XAxis)).Add(IsLog(YAxis)).Add(IsLog(ZAxis)).Add(Origin(XAxis)).Add(Origin(YAxis)).Add(Origin(ZAxis)).Value; }
        }

        private static bool IsLog(IAxis3D axis) { return axis != null && axis.Scale == AxisScaleType.Log10; }

        // what ToMesh takes away: the mesh position of 0, or of 1 on a logarithmic axis, says it
        private static double Origin(IAxis3D axis) { return axis == null ? 0 : 0 - axis.ToMesh(IsLog(axis) ? 1 : 0); }

        /// <summary>What <see cref="ToMesh"/> takes away from the (logarithms of the) coordinates.</summary>
        internal static Vector3d MeshOrigin(IAxes3D axes) { return new Vector3d(Origin(axes.XAxis), Origin(axes.YAxis), Origin(axes.ZAxis)); }

        private Matrix4x4 MeshToWorld
        {
            get
            {
                Vector3 s = DataScale;
                return Matrix4x4.CreateTranslation(-(float)SafeCenter(MeshRange(XAxis)), -(float)SafeCenter(MeshRange(YAxis)), -(float)SafeCenter(MeshRange(ZAxis)))
                     * Matrix4x4.CreateScale(s.X, s.Y, s.Z);
            }
        }

        /// <inheritdoc/>
        public Matrix4x4 MeshToClip
        {
            get
            {
                if (Scene == null) throw new InvalidOperationException("Scene has not been set (render the plot first)");
                return MeshToWorld * Scene.ViewProjection;
            }
        }

        /// <inheritdoc/>
        public Matrix4x4 DataToWorld
        {
            get
            {
                Vector3 s = DataScale;
                return Matrix4x4.CreateTranslation(-(float)SafeCenter(RangeOf(XAxis)), -(float)SafeCenter(RangeOf(YAxis)), -(float)SafeCenter(RangeOf(ZAxis)))
                     * Matrix4x4.CreateScale(s.X, s.Y, s.Z);
            }
        }

        /// <inheritdoc/>
        public Matrix4x4 DataToClip
        {
            get
            {
                if (Scene == null) throw new InvalidOperationException("Scene has not been set (render the plot first)");
                return DataToWorld * Scene.ViewProjection;
            }
        }

        /// <inheritdoc/>
        public Vector3 GetWorldPosition(Coordinates3D c)
        {
            Coordinates3D m = ToMesh(c);
            Vector4 v = MathUtil.Transform(new Vector4((float)m.X, (float)m.Y, (float)m.Z, 1f), MeshToWorld);
            return new Vector3(v.X, v.Y, v.Z);
        }

        /// <inheritdoc/>
        public bool TryGetPixel(Coordinates3D c, out Pixel pixel)
        {
            if (Scene == null)
            {
                pixel = new Pixel(float.NaN, float.NaN);
                return false;
            }
            Coordinates3D m = ToMesh(c);
            return Scene.Project(MeshToClip, m.X, m.Y, m.Z, out pixel) && !float.IsNaN(pixel.X) && !float.IsNaN(pixel.Y);
        }

        // unset or degenerate ranges map to [-1, 1] so transforms are always valid
        private static double SafeSpan(CoordinateRange r) { return r.IsReal() && r.Span > 0 ? r.Span : 2.0; }
        private static double SafeCenter(CoordinateRange r) { return r.IsReal() ? r.Center : 0.0; }
    }
}
