using System;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(22, "polar", "Polar axes", "Data given as radius and angle: AddPolar adds an axes with circles and spokes and equal scales, so circles stay round.", Section = "2D plots")]
    public static class Polar
    {
        [Recipe("A polar curve", "ToCoordinates turns radii and angles in degrees into points for any ScottPlot plottable. Here a rose, r = cos(3θ).", Svg = true)]
        public static void Rose(Figure figure)
        {
            double[] degrees = SampleData.Linspace(0, 180, 361);
            double[] radii = new double[degrees.Length];
            for (int i = 0; i < degrees.Length; i++)
                radii[i] = Math.Cos(3 * degrees[i] * Math.PI / 180);

            AxesPolar axes = figure.AddAxesPolar();
            axes.Plot.Add.ScatterLine(axes.ToCoordinates(radii, degrees));
        }

        [Recipe("Polar and Cartesian side by side", "Axes of any coordinate system share a figure: the same signal as a function of angle, in a Cartesian and in a polar axes.")]
        public static void SideBySide(Figure figure)
        {
            double[] degrees = SampleData.Linspace(0, 360, 361);
            double[] radii = new double[degrees.Length];
            for (int i = 0; i < degrees.Length; i++)
                radii[i] = 2 + Math.Sin(5 * degrees[i] * Math.PI / 180);

            GridSpec grid = figure.Grid(1, 2);
            Axes2D cartesian = figure.AddAxes2D(grid[0, 0]);
            cartesian.Plot.Add.Scatter(degrees, radii).MarkerSize = 0;
            cartesian.Plot.XLabel("angle (degrees)");
            cartesian.Plot.YLabel("radius");

            AxesPolar polar = figure.AddAxesPolar(grid[0, 1]);
            polar.SetRadius(3, circles: 3);
            polar.Plot.Add.ScatterLine(polar.ToCoordinates(radii, degrees));
        }
    }
}
