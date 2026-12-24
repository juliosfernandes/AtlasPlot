using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AtlasPlot.Plot3D.AxisPanels;
using AtlasPlot.Plot3D.Grids;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using CoordinateRange = ScottPlot.CoordinateRange;
using LinePattern = ScottPlot.LinePattern;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D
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
        /// <summary>Space on each side, in pixels.</summary>
        public readonly float Left, Right, Top, Bottom;

        /// <summary>Space of <paramref name="left"/>, <paramref name="right"/>, <paramref name="top"/> and <paramref name="bottom"/> pixels.</summary>
        public Padding(float left, float right, float top, float bottom)
        {
            Left = left; Right = right; Top = top; Bottom = bottom;
        }
    }

    /// <summary>Visual presets for the axis box.</summary>
    public enum AxesStyle
    {
        /// <summary>Gray back panes, light grid, no minor grid (matplotlib mplot3d look; the default of a bare Plot3D plot).</summary>
        Matplotlib,

        /// <summary>White background, grid at 15% alpha, no minor grid, back box outline, ticks out (MATLAB look).</summary>
        Matlab,

        /// <summary>
        /// The look of <see cref="AtlasPlot.Axes3D"/> (and of 2D axes): white panes, light gray major grid, very light
        /// minor grid with ten divisions, black box, ticks inward, no minor tick marks.
        /// </summary>
        AtlasPlot,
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
            Primary = new PlotAxes3D(XAxis, YAxis, ZAxis);
            DefaultGrid = new DefaultGrid3D(Primary);
            Grids = new List<IGrid3D> { DefaultGrid };
            Rules = new List<IAxisRule>();
            AutoScaler = new FractionalAutoScaler3D();
        }

        /// <summary>Default axes. Plottables whose axes are null get these (ReplaceNullAxesWithDefaults action).</summary>
        public IAxis3D XAxis { get; private set; }
        /// <summary>The default Y axis.</summary>
        public IAxis3D YAxis { get; private set; }
        /// <summary>The default Z axis.</summary>
        public IAxis3D ZAxis { get; private set; }

        /// <summary>The default axes as an <see cref="IAxes3D"/>; panels and the default grid are drawn with it.</summary>
        public IAxes3D Primary { get; private set; }

        /// <summary>The box, panes and grid lines drawn by default.</summary>
        public DefaultGrid3D DefaultGrid { get; private set; }
        /// <summary>Every grid drawn, the default one first.</summary>
        public List<IGrid3D> Grids { get; private set; }

        /// <summary>Applied before each render by the ApplyAxisRules action.</summary>
        public List<IAxisRule> Rules { get; private set; }

        /// <summary>How the axes fit the data (default: 5 % margin on each side).</summary>
        public IAutoScaler AutoScaler { get; set; }

        /// <summary>If true, adding or removing plottables unsets the ranges so the next render auto-scales.</summary>
        public bool AutoScaleOnChange { get; set; } = true;

        /// <summary>If true, one data unit has the same world length on all axes (times <see cref="AxisScale"/>).</summary>
        public bool EqualScale { get; set; }

        private Vector3 axisScale = Vector3.One;

        /// <summary>
        /// With <see cref="EqualScale"/>, stretches each axis by this factor: (1, 1, 2) makes one unit of Z twice as
        /// long as one unit of X or Y (vertical exaggeration). (1, 1, 1), the default, is true proportions. Plottables
        /// with <see cref="Plottables.Plottable3DBase.IgnoreAxisScale"/> keep their true shape anyway. Ignored without
        /// EqualScale, where each axis fills the box on its own.
        /// </summary>
        public Vector3 AxisScale
        {
            get { return axisScale; }
            set
            {
                if (!(value.X > 0 && value.Y > 0 && value.Z > 0) || float.IsInfinity(value.X + value.Y + value.Z))
                    throw new ArgumentOutOfRangeException(nameof(value), "AxisScale factors must be positive and finite.");
                axisScale = value;
            }
        }

        /// <summary>Half-extents of the axis box in world units. (1, 1, 1) is a cube.</summary>
        public Vector3 BoxAspect { get; set; } = new Vector3(1f, 1f, 1f);

        /// <summary>Radius of the sphere that encloses the world box (used by auto-zoom).</summary>
        internal float BoundingRadius { get { return BoxAspect.Length(); } }

        /// <summary>How the axis box is fitted into the canvas (default: stretch to fill, like MATLAB).</summary>
        public AxesFillMode FillMode { get; set; } = AxesFillMode.StretchToFill;

        /// <summary>
        /// In <see cref="AxesFillMode.StretchToFill"/>, the most the box may be stretched more in one screen direction
        /// than in the other to fill the plot area (1 = never distorted). Keeps the box from turning very thin or very
        /// flat on tall or wide areas such as phone screens. The default (1.8) is above what the usual 4:3 desktop sizes
        /// use (up to about 1.7), and cuts the 3.5–4.5 of phones in portrait or landscape.
        /// </summary>
        public float MaxStretch { get; set; } = 1.8f;

        /// <summary>Margins around the plot area used by <see cref="AxesFillMode.StretchToFill"/>.</summary>
        public Padding PlotAreaPadding { get; set; } = new Padding(85, 40, 45, 70);

        /// <summary>
        /// Plot-area padding plus the room requested by visible plottables drawn beside the axes (e.g. colorbars).
        /// </summary>
        internal Padding GetEffectivePadding()
        {
            Padding p = PlotAreaPadding;
            foreach (var plottable in plot.PlottableList)
            {
                var reserves = plottable as IReservesPlotArea;
                if (!plottable.IsVisible || reserves == null) continue;
                Padding r = reserves.RequiredPadding;
                p = new Padding(p.Left + r.Left, p.Right + r.Right, p.Top + r.Top, p.Bottom + r.Bottom);
            }
            foreach (var overlay in plot.Overlays)
            {
                var reserves = overlay as IReservesPlotArea;
                var visible = overlay as IPlottable3D;
                if (reserves == null || visible != null && !visible.IsVisible) continue;
                Padding r = reserves.RequiredPadding;
                p = new Padding(p.Left + r.Left, p.Right + r.Right, p.Top + r.Top, p.Bottom + r.Bottom);
            }
            return p;
        }

        /// <summary>
        /// Hides (or shows again) every axis panel and grid, and shrinks the plot area padding, so only the
        /// plottables are drawn (like ScottPlot's <c>Axes.Frameless()</c>). Useful for geometry views; combine with
        /// <see cref="EqualScale"/> to keep proportions.
        /// </summary>
        public void Frameless(bool hide = true)
        {
            foreach (var axis in GetAllAxes()) axis.IsVisible = !hide;
            foreach (var grid in Grids) grid.IsVisible = !hide;
            PlotAreaPadding = hide ? new Padding(10, 10, 10, 10) : new Padding(85, 40, 45, 70);
        }

        /// <summary>
        /// Applies a visual preset to the default axes and grid. Each preset sets every property any preset changes, so
        /// one can replace another.
        /// </summary>
        public void ApplyStyle(AxesStyle style)
        {
            var grid = DefaultGrid;
            bool atlas = style == AxesStyle.AtlasPlot;
            foreach (var axis in new[] { XAxis, YAxis, ZAxis })
            {
                axis.TickDirection = atlas ? TickDirection.In : TickDirection.Out;
                axis.TickLength = 0.025f;
                axis.ShowMinorTicks = false;
                axis.FrameLineStyle.Color = new Color(38, 38, 38);
                var ticks = axis.TickGenerator as TickGenerators.NumericAutomatic;
                if (ticks != null) ticks.MinorTickDivisions = atlas ? 10 : -1;
            }

            // the minor grid belongs to the AtlasPlot look only
            grid.SetMinor(atlas);
            grid.BoxStyle = BoxStyle.Back;
            grid.MajorLineStyle.Pattern = LinePattern.Solid;
            if (style == AxesStyle.Matlab)
            {
                grid.ShowPanes = false;
                grid.MajorLineStyle.Color = new Color(38, 38, 38, 38);   // [0.15 0.15 0.15], alpha 0.15
                grid.MajorLineStyle.Width = 0.5f;
                grid.MinorLineStyle.Color = new Color(26, 26, 26, 64);   // alpha 0.25, dotted
                grid.MinorLineStyle.Width = 0.5f;
                grid.MinorLineStyle.Pattern = LinePattern.Dotted;
                grid.BoxLineStyle.Color = new Color(38, 38, 38, 90);
                grid.BoxLineStyle.Width = 1;
            }
            else if (atlas)
            {
                grid.ShowPanes = true;
                grid.PaneFillColor = Colors.White;
                grid.MajorLineStyle.Color = new Color(212, 212, 212);
                grid.MajorLineStyle.Width = 1;
                grid.MinorLineStyle.Color = new Color(239, 239, 239);
                grid.MinorLineStyle.Width = 1;
                grid.MinorLineStyle.Pattern = LinePattern.Solid;
                grid.BoxLineStyle.Color = Colors.Black;
                grid.BoxLineStyle.Width = 1;
            }
            else
            {
                grid.ShowPanes = true;
                grid.PaneFillColor = new Color(242, 242, 242);
                grid.MajorLineStyle.Color = new Color(0, 0, 0, 45);
                grid.MajorLineStyle.Width = 1;
                grid.MinorLineStyle.Color = new Color(0, 0, 0, 55);
                grid.MinorLineStyle.Width = 1;
                grid.MinorLineStyle.Pattern = LinePattern.Dotted;
                grid.BoxLineStyle.Color = new Color(0, 0, 0, 140);
                grid.BoxLineStyle.Width = 1;
            }
        }

        /// <summary>Half-extents in world units of the primary axes box (smaller than <see cref="BoxAspect"/> with EqualScale).</summary>
        // decades on a logarithmic axis
        private static double SpanOf(IAxis3D axis) { return axis.Scale == AxisScaleType.Linear ? axis.Max - axis.Min : axis.ToMesh(axis.Max) - axis.ToMesh(axis.Min); }

        internal Vector3 GetWorldHalfExtents()
        {
            if (!EqualScale) return BoxAspect;
            AxisLimits3D l = GetLimits();
            if (!l.IsReal) return BoxAspect;
            Vector3 k = axisScale;
            double sx = SpanOf(XAxis), sy = SpanOf(YAxis), sz = SpanOf(ZAxis);
            double s = System.Math.Min(2 * BoxAspect.X / (sx * k.X), System.Math.Min(2 * BoxAspect.Y / (sy * k.Y), 2 * BoxAspect.Z / (sz * k.Z)));
            return new Vector3((float)(s * k.X * sx / 2), (float)(s * k.Y * sy / 2), (float)(s * k.Z * sz / 2));
        }

        /// <summary>Panels drawn by the RenderPanels action, with the primary axes.</summary>
        internal IEnumerable<IPanel3D> GetPanels()
        {
            yield return XAxis;
            yield return YAxis;
            yield return ZAxis;
        }

        /// <summary>Sets the labels of the X, Y and Z axes.</summary>
        public void SetLabels(string x, string y, string z)
        {
            XAxis.Label.Text = x;
            YAxis.Label.Text = y;
            ZAxis.Label.Text = z;
        }

        #region Limits

        /// <summary>The limits of the default axes.</summary>
        public AxisLimits3D GetLimits() { return Primary.GetLimits(); }

        /// <summary>Sets the limits of the default axes.</summary>
        public void SetLimits(AxisLimits3D limits)
        {
            XAxis.Range = limits.XRange;
            YAxis.Range = limits.YRange;
            ZAxis.Range = limits.ZRange;
        }

        /// <summary>Sets the limits of the default axes.</summary>
        public void SetLimits(double xMin, double xMax, double yMin, double yMax, double zMin, double zMax)
        {
            SetLimits(new AxisLimits3D(xMin, xMax, yMin, yMax, zMin, zMax));
        }

        /// <summary>Sets the range of the X axis.</summary>
        public void SetLimitsX(double min, double max) { XAxis.Range = new CoordinateRange(min, max); }
        /// <summary>Sets the range of the Y axis.</summary>
        public void SetLimitsY(double min, double max) { YAxis.Range = new CoordinateRange(min, max); }
        /// <summary>Sets the range of the Z axis.</summary>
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
        internal void InvalidateLimits()
        {
            foreach (var axis in GetAllAxes()) axis.Range = CoordinateRange.NoLimits;
        }

        /// <summary>True if some axis has no range yet (the next render fits it).</summary>
        public bool HasUnsetAxes { get { return GetAllAxes().Any(a => !a.Range.IsReal()); } }

        /// <summary>Fits every axis to the visible plottables that use it.</summary>
        public void AutoScale()
        {
            AssignDefaultAxes();
            AutoScaler.AutoScale(plot.PlottableList, GetAllAxes(), false);
        }

        /// <summary>Gives plottables without axes the default X/Y/Z axes.</summary>
        internal void AssignDefaultAxes()
        {
            foreach (var p in plot.PlottableList)
            {
                if (p.Axes == null) p.Axes = new PlotAxes3D();
                if (p.Axes.XAxis == null) p.Axes.XAxis = XAxis;
                if (p.Axes.YAxis == null) p.Axes.YAxis = YAxis;
                if (p.Axes.ZAxis == null) p.Axes.ZAxis = ZAxis;
            }
        }

        /// <summary>Fits only the axes whose range has not been set.</summary>
        public void AutoScaleUnset()
        {
            AssignDefaultAxes();
            AutoScaler.AutoScale(plot.PlottableList, GetAllAxes(), true);
        }

        #endregion
    }
}
