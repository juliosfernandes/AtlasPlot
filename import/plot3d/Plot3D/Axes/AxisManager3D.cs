using System.Collections.Generic;
using System.Linq;
using OpenTK;
using Plot3D.AxisPanels;
using Plot3D.Grids;

namespace Plot3D
{
    /// <summary>How the axis box is fitted into the canvas.</summary>
    public enum AxesFillMode
    {
        /// <summary>
        /// Like MATLAB: after projection the box is stretched independently in X and Y to fill the plot area.
        /// Zoom and pan act on top of this fit.
        /// </summary>
        StretchToFill,

        /// <summary>The box keeps its projected proportions (a cube looks like a cube); zoom controls its size.</summary>
        Cube,
    }

    /// <summary>Space in pixels between the canvas edges and the plot area (room for tick labels, titles...).</summary>
    public struct Padding
    {
        public float Left, Right, Top, Bottom;

        public Padding(float left, float right, float top, float bottom)
        {
            Left = left; Right = right; Top = top; Bottom = bottom;
        }
    }

    /// <summary>
    /// <c>plot.Axes</c> (like ScottPlot's AxisManager): owns the default X/Y/Z axes, the grids, axis rules
    /// and the auto-scaler, and offers limit helpers across every axis used by the plottables.
    /// </summary>
    public class AxisManager3D
    {
        private readonly Plot plot;

        internal AxisManager3D(Plot plot)
        {
            this.plot = plot;
            XAxis = new XAxis3D();
            YAxis = new YAxis3D();
            ZAxis = new ZAxis3D();
            Primary = new Axes3D(XAxis, YAxis, ZAxis);
            DefaultGrid = new DefaultGrid3D(Primary);
            Grids = new List<IGrid3D> { DefaultGrid };
            Rules = new List<IAxisRule>();
            AutoScaler = new FractionalAutoScaler3D();
        }

        /// <summary>Default axes. Plottables whose axes are null get these (ReplaceNullAxesWithDefaults action).</summary>
        public IAxis3D XAxis { get; private set; }
        public IAxis3D YAxis { get; private set; }
        public IAxis3D ZAxis { get; private set; }

        /// <summary>The default axes as an <see cref="IAxes3D"/>; panels and the default grid are drawn with it.</summary>
        public IAxes3D Primary { get; private set; }

        public DefaultGrid3D DefaultGrid { get; private set; }
        public List<IGrid3D> Grids { get; private set; }

        /// <summary>Applied before each render by the ApplyAxisRules action.</summary>
        public List<IAxisRule> Rules { get; private set; }

        public IAutoScaler AutoScaler { get; set; }

        /// <summary>If true, adding or removing plottables unsets the ranges so the next render auto-scales.</summary>
        public bool AutoScaleOnChange { get; set; } = true;

        /// <summary>If true, one data unit has the same world length on all axes.</summary>
        public bool EqualScale { get; set; }

        /// <summary>Half-extents of the axis box in world units. (1, 1, 1) is a cube.</summary>
        public Vector3 BoxAspect { get; set; } = new Vector3(1f, 1f, 1f);

        /// <summary>Radius of the sphere that encloses the world box (used by auto-zoom).</summary>
        public float BoundingRadius { get { return BoxAspect.Length; } }

        /// <summary>How the axis box is fitted into the canvas (default: stretch to fill, like MATLAB).</summary>
        public AxesFillMode FillMode { get; set; } = AxesFillMode.StretchToFill;

        /// <summary>Margins around the plot area used by <see cref="AxesFillMode.StretchToFill"/>.</summary>
        public Padding PlotAreaPadding { get; set; } = new Padding(85, 40, 45, 70);

        /// <summary>Half-extents in world units of the primary axes box (smaller than <see cref="BoxAspect"/> with EqualScale).</summary>
        public Vector3 GetWorldHalfExtents()
        {
            if (!EqualScale) return BoxAspect;
            AxisLimits3D l = GetLimits();
            if (!l.IsReal) return BoxAspect;
            double s = System.Math.Min(2 * BoxAspect.X / l.XSpan, System.Math.Min(2 * BoxAspect.Y / l.YSpan, 2 * BoxAspect.Z / l.ZSpan));
            return new Vector3((float)(s * l.XSpan / 2), (float)(s * l.YSpan / 2), (float)(s * l.ZSpan / 2));
        }

        /// <summary>Panels drawn by the RenderPanels action, with the primary axes.</summary>
        public IEnumerable<IPanel3D> GetPanels()
        {
            yield return XAxis;
            yield return YAxis;
            yield return ZAxis;
        }

        public void SetLabels(string x, string y, string z)
        {
            XAxis.Label.Text = x;
            YAxis.Label.Text = y;
            ZAxis.Label.Text = z;
        }

        #region Limits

        public AxisLimits3D GetLimits() { return Primary.GetLimits(); }

        public void SetLimits(AxisLimits3D limits)
        {
            XAxis.Range = limits.XRange;
            YAxis.Range = limits.YRange;
            ZAxis.Range = limits.ZRange;
        }

        public void SetLimits(double xMin, double xMax, double yMin, double yMax, double zMin, double zMax)
        {
            SetLimits(new AxisLimits3D(xMin, xMax, yMin, yMax, zMin, zMax));
        }

        public void SetLimitsX(double min, double max) { XAxis.Range = new CoordinateRange(min, max); }
        public void SetLimitsY(double min, double max) { YAxis.Range = new CoordinateRange(min, max); }
        public void SetLimitsZ(double min, double max) { ZAxis.Range = new CoordinateRange(min, max); }

        /// <summary>Every axis referenced by the defaults or by any plottable.</summary>
        public IEnumerable<IAxis3D> GetAllAxes()
        {
            var axes = new List<IAxis3D> { XAxis, YAxis, ZAxis };
            foreach (var p in plot.PlottableList)
            {
                if (p.Axes == null) continue;
                axes.Add(p.Axes.XAxis);
                axes.Add(p.Axes.YAxis);
                axes.Add(p.Axes.ZAxis);
            }
            return axes.Where(a => a != null).Distinct().ToList();
        }

        /// <summary>Unsets the range of every axis; the next render will auto-scale.</summary>
        public void InvalidateLimits()
        {
            foreach (var axis in GetAllAxes()) axis.Range = CoordinateRange.NotSet;
        }

        public bool HasUnsetAxes { get { return GetAllAxes().Any(a => !a.Range.IsReal); } }

        /// <summary>Fits every axis to the visible plottables that use it.</summary>
        public void AutoScale()
        {
            AutoScaler.AutoScale(plot.PlottableList, GetAllAxes(), false);
        }

        /// <summary>Fits only the axes whose range has not been set.</summary>
        public void AutoScaleUnset()
        {
            AutoScaler.AutoScale(plot.PlottableList, GetAllAxes(), true);
        }

        #endregion
    }
}
