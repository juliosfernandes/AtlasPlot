using System;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;
using LinePattern = ScottPlot.LinePattern;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(35, "3d-axes", "3D: Axes, ticks and grids", "MATLAB and matplotlib styles, tick direction and length, minor ticks, major and minor grids, box, limits, equal scale, and hidden axes.", Section = "3D plots")]
    public static class AxesRecipes
    {
        [Recipe("MATLAB style", "ApplyStyle(Matlab): outward ticks, a box on the back planes, a light gray grid, no panes.")]
        public static void MatlabStyle(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var s = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 49, 49);
            s.ShowEdges = true;
            s.EdgeLineStyle.Color = new Color(0, 0, 0, 90);
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.SetLabels("x", "y", "z");
            plot.Add.Colorbar(s);
            plot.Title("peaks(49)");
            plot.Camera.Azimuth = -37.5f;
            plot.Camera.Elevation = 30;
        }

        [Recipe("matplotlib style", "ApplyStyle(Matplotlib): gray panes on the back planes.")]
        public static void MatplotlibStyle(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Axes.ApplyStyle(AxesStyle.Matplotlib);
            plot.Axes.SetLabels("x", "y", "z");
        }

        [Recipe("Minor ticks and minor grid", "ShowMinorTicks on each axis and a dotted minor grid (MATLAB: XMinorTick, XMinorGrid).")]
        public static void MinorTicksAndGrid(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            foreach (IAxis3D axis in new[] { plot.Axes.XAxis, plot.Axes.YAxis, plot.Axes.ZAxis })
                axis.ShowMinorTicks = true;
            plot.Axes.DefaultGrid.SetMinor(true);
        }

        [Recipe("Logarithmic axes", "Scale = AxisScaleType.Log10 gives each power of ten the same room. The data stays as it is: limits, hit tests and labels are in its units; what is zero or less is not drawn.", Svg = true)]
        public static void LogarithmicAxes(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] f = Array.ConvertAll(SampleData.Linspace(0, 5, 60), e => Math.Pow(10, e)), damping = SampleData.Linspace(0.05, 1, 40);
            var gain = new double[f.Length, damping.Length];
            for (int i = 0; i < f.Length; i++)
                for (int j = 0; j < damping.Length; j++)
                {
                    double r = f[i] / 1000;
                    gain[i, j] = 1 / Math.Sqrt((1 - r * r) * (1 - r * r) + 4 * damping[j] * damping[j] * r * r);
                }

            plot.Add.Surface(f, damping, gain).ShowEdges = true;
            plot.Axes.XAxis.Scale = AxisScaleType.Log10;
            plot.Axes.ZAxis.Scale = AxisScaleType.Log10;
            plot.Axes.SetLabels("frequency [Hz]", "damping", "gain");
        }

        [Recipe("Dates on an axis", "Values that are dates as numbers (DateTime.ToOADate) and a DateTimeAutomatic tick generator: its labels follow the limits, from years to seconds.")]
        public static void DateAxis(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var start = new DateTime(2026, 1, 5);
            double[] days = Array.ConvertAll(SampleData.Linspace(0, 180, 90), d => start.AddDays(d).ToOADate()), hours = SampleData.Linspace(0, 24, 49);
            var temperature = new double[days.Length, hours.Length];
            for (int i = 0; i < days.Length; i++)
                for (int j = 0; j < hours.Length; j++)
                    temperature[i, j] = 12 + 8 * Math.Sin(i * Math.PI / 90) - 5 * Math.Cos((hours[j] - 3) * Math.PI / 12);

            plot.Add.Surface(days, hours, temperature);
            plot.Axes.XAxis.TickGenerator = new AtlasPlot.Plot3D.TickGenerators.DateTimeAutomatic();
            plot.Axes.SetLabels("", "hour", "temperature [°C]");
        }

        [Recipe("Large coordinates", "Coordinates far from zero, as those of a map (here in meters, with details of a few centimeters), are drawn with full precision.")]
        public static void LargeCoordinates(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            const double east = 411250.3, north = 7432108.6;
            plot.Add.Function((x, y) => 0.02 * Math.Sin(12 * (x - east)) * Math.Cos(12 * (y - north)), east, east + 1.2, north, north + 1.2);
            plot.Axes.XAxis.TickGenerator = new AtlasPlot.Plot3D.TickGenerators.NumericAutomatic { TargetTickCount = 3, LabelFormatter = v => v.ToString("0.0") };
            plot.Axes.YAxis.TickGenerator = new AtlasPlot.Plot3D.TickGenerators.NumericAutomatic { TargetTickCount = 3, LabelFormatter = v => v.ToString("0.0") };
            plot.Axes.SetLabels("east [m]", "north [m]", "height [m]");
        }

        [Recipe("Long inward ticks, dashed grid", "TickDirection.In, TickLength (a fraction of the longest on-screen axis) and LinePattern.Dashed.")]
        public static void TicksInDashedGrid(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            foreach (IAxis3D axis in new[] { plot.Axes.XAxis, plot.Axes.YAxis, plot.Axes.ZAxis })
            {
                axis.TickDirection = TickDirection.In;
                axis.TickLength = 0.04f;
            }
            plot.Axes.DefaultGrid.MajorLineStyle.Pattern = LinePattern.Dashed;
            plot.Axes.DefaultGrid.MajorLineStyle.Color = new Color(0, 0, 0, 90);
        }

        [Recipe("Full box, ticks on both sides", "BoxStyle.Full closes the box; TickDirection.Both.")]
        public static void FullBox(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            foreach (IAxis3D axis in new[] { plot.Axes.XAxis, plot.Axes.YAxis, plot.Axes.ZAxis })
                axis.TickDirection = TickDirection.Both;
            plot.Axes.DefaultGrid.BoxStyle = BoxStyle.Full;
        }

        [Recipe("Grid on some axes only", "Turn each grid on or off (XMajor, ZMajor, XMinor...).")]
        public static void SelectiveGrid(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.DefaultGrid.ZMajor = false;
            plot.Axes.DefaultGrid.XMinor = true;
            plot.Axes.DefaultGrid.YMinor = true;
        }

        [Recipe("Limits and labels", "SetLimits pins the box (autoscale no longer changes those axes).")]
        public static void LimitsAndLabels(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.SetLimitsZ(-10, 10);
            plot.Axes.SetLabels("Radius [m]", "Depth [m]", "Intensity [lux]");
        }

        [Recipe("Equal scale", "EqualScale: one data unit has the same length in X, Y and Z (MATLAB: axis equal).")]
        public static void EqualScale(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function((x, y) => 0.3 * Math.Sin(x) * Math.Cos(y), 0, 12, 0, 4, 80, 30);
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.EqualScale = true;
        }

        [Recipe("No axes", "Frameless hides axes and grids and trims the margins: just the plottables.")]
        public static void Frameless(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
            plot.Axes.Frameless();
        }
    }

    [CookbookCategory(36, "3d-camera", "3D: Camera and lighting", "Preset views and angles, orthographic (default) or perspective projection, fill the window or a cubic box. One directional light (plot.Lighting) attached to the camera or fixed in the scene, per-surface ambient light, and unlit surfaces.", Section = "3D plots")]
    public static class CameraRecipes
    {
        [Recipe("Views from any side", "SetView looks along an axis: ViewPreset.XY from above, XZ and YZ from the sides. Camera.Azimuth and Elevation, in degrees, look from anywhere; a negative elevation looks from below.")]
        public static void Views(Figure figure)
        {
            GridSpec grid = figure.Grid(2, 2);
            string[] titles = { "XY: from above", "XZ: a side", "YZ: the other side", "Elevation -25: from below" };
            var plots = new Plot[4];
            for (int k = 0; k < 4; k++)
            {
                plots[k] = figure.AddAxes3D(grid[k / 2, k % 2]).Plot;
                plots[k].Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
                plots[k].Title(titles[k]);
            }
            plots[0].SetView(ViewPreset.XY);
            plots[1].SetView(ViewPreset.XZ);
            plots[2].SetView(ViewPreset.YZ);
            plots[3].Camera.Azimuth = 135;
            plots[3].Camera.Elevation = -25;
        }

        [Recipe("Perspective", "Camera.Orthographic = false (FieldOfView in degrees).")]
        public static void Perspective(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
            plot.Camera.Orthographic = false;
            plot.Camera.FieldOfView = 40;
            plot.Axes.FillMode = AxesFillMode.Cube;
        }

        [Recipe("Snap the rotation to 15° steps", "Camera.Snap makes mouse and touch rotation move in steps of Camera.SnapAngle, so the top view and the XZ and YZ planes are easy to land on. Try it in the demos with the right button.")]
        public static void SnapRotation(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
            plot.Camera.Snap = true;
            plot.Camera.SnapAngle = 15;     // degrees; any step that divides 90 reaches the axis-aligned views
            plot.Camera.Azimuth = -45;      // the figure shows a snapped view
            plot.Camera.Elevation = 30;
        }

        [Recipe("Cubic box", "FillMode.Cube keeps the box proportions fixed instead of stretching it to fill the window.")]
        public static void CubeBox(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
            plot.Axes.FillMode = AxesFillMode.Cube;
        }
    }
}
