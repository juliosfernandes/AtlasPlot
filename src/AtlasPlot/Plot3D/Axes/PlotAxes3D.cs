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
                double sx = 2.0 * box.X / SafeSpan(RangeOf(XAxis));
                double sy = 2.0 * box.Y / SafeSpan(RangeOf(YAxis));
                double sz = 2.0 * box.Z / SafeSpan(RangeOf(ZAxis));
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
            Vector4 v = MathUtil.Transform(new Vector4((float)c.X, (float)c.Y, (float)c.Z, 1f), DataToWorld);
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
            return Scene.Project(DataToClip, c.X, c.Y, c.Z, out pixel);
        }

        // unset or degenerate ranges map to [-1, 1] so transforms are always valid
        private static double SafeSpan(CoordinateRange r) { return r.IsReal() && r.Span > 0 ? r.Span : 2.0; }
        private static double SafeCenter(CoordinateRange r) { return r.IsReal() ? r.Center : 0.0; }
    }
}
