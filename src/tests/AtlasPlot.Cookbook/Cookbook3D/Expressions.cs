using ScottPlot.Colormaps;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plot3D;
using CoordinateRange = ScottPlot.CoordinateRange;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookPart(31, "3d-expression", "3d-surfaces")]
    public static class Expressions
    {
        [Recipe("A function typed as text", "plot.Add.Expression compiles z = f(x, y) from text (+ - * / ^, sin, exp, abs, sqrt, atan2, sinc, pi...) and samples it over a domain. Expression, the domain and the resolution can be changed later, as from a text box. Here the sombrero, a central peak with decaying rings.")]
        public static void Sombrero(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            ExpressionSurface3D surface = plot.Add.Expression("sinc(sqrt(x^2 + y^2))", -15, 15, -15, 15, 120);
            surface.ShowEdges = false;
            plot.Title(surface.Expression);
        }

        [Recipe("The valleys of a typed function", "Himmelblau's function, a test of optimizers, has four equal minima. ColormapRange clamps the colors to the low values, where they are.")]
        public static void Himmelblau(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            ExpressionSurface3D surface = plot.Add.Expression("(x^2 + y - 11)^2 + (x + y^2 - 7)^2", -5, 5, -5, 5, 80);
            surface.Colormap = new Viridis();
            surface.ColormapRange = new CoordinateRange(0, 200);
            surface.ShowEdges = false;
            plot.Title(surface.Expression);
            plot.Camera.Elevation = 35;
        }
    }
}
