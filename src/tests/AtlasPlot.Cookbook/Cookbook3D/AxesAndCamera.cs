using System;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;
using LinePattern = ScottPlot.LinePattern;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(17, "3d-axes", "3D: Axes, ticks and grids", "MATLAB and matplotlib styles, tick direction and length, minor ticks, major and minor grids, box, limits, equal scale, and hidden axes.")]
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

    [CookbookCategory(18, "3d-camera", "3D: Camera and views", "Preset views, octants, orthographic (default) or perspective projection, fill the window or a cubic box.")]
    public static class CameraRecipes
    {
        [Recipe("Top view (XY)", "SetView(ViewPreset.XY): looking along -Z.")]
        public static void TopView(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
            plot.Add.Colorbar(surface);
            plot.SetView(ViewPreset.XY);
        }

        [Recipe("Side view (XZ)", "SetView(ViewPreset.XZ): the surface profile.")]
        public static void SideView(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
            plot.SetView(ViewPreset.XZ);
        }

        [Recipe("Octant (azimuth and elevation)", "Camera.Azimuth/Elevation in degrees; a negative elevation looks from below.")]
        public static void FromBelow(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
            plot.Camera.Azimuth = 135;
            plot.Camera.Elevation = -25;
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
