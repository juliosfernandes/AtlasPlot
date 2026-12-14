using System.Collections.Generic;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;

namespace AtlasPlot.Cookbook
{
    /// <summary>A named surface z = f(x, y) typed as text, with a suggested domain and resolution.</summary>
    public sealed class ExpressionPreset
    {
        public ExpressionPreset(string name, string expression, double range, int resolution)
        {
            Name = name; Expression = expression; Range = range; Resolution = resolution;
        }

        public string Name { get; private set; }
        public string Expression { get; private set; }

        /// <summary>x and y go from -Range to +Range.</summary>
        public double Range { get; private set; }
        public int Resolution { get; private set; }
    }

    /// <summary>Functions that make good surfaces, ready to load into an <see cref="ExpressionSurface3D"/>.</summary>
    public static class ExpressionPresets
    {
        public static readonly IReadOnlyList<ExpressionPreset> All = new[]
        {
            new ExpressionPreset("Sombrero (water drop)", "sinc(sqrt(x^2 + y^2))", 15, 120),
            new ExpressionPreset("Two-source interference", "sinc(sqrt((x - 4)^2 + y^2)) + sinc(sqrt((x + 4)^2 + y^2))", 12, 120),
            new ExpressionPreset("Separable sinc (2D low-pass)", "sinc(x) * sinc(y)", 12, 100),
            new ExpressionPreset("Three-armed spiral", "sin(sqrt(x^2 + y^2) - 3 * atan2(y, x)) * exp(-0.15 * sqrt(x^2 + y^2))", 10, 140),
            new ExpressionPreset("Helical ramp", "atan2(y, x) + 0.2 * sqrt(x^2 + y^2)", 5, 100),
            new ExpressionPreset("Ackley", "-20 * exp(-0.2 * sqrt(0.5 * (x^2 + y^2))) - exp(0.5 * (cos(2 * pi * x) + cos(2 * pi * y))) + e + 20", 5, 150),
            new ExpressionPreset("Rastrigin", "20 + (x^2 - 10 * cos(2 * pi * x)) + (y^2 - 10 * cos(2 * pi * y))", 5.12, 150),
            new ExpressionPreset("Himmelblau", "(x^2 + y - 11)^2 + (x + y^2 - 7)^2", 5, 80),
            new ExpressionPreset("Monkey saddle", "x^3 - 3 * x * y^2", 2, 60),
            new ExpressionPreset("Polar rose", "cos(5 * atan2(y, x)) * sin(sqrt(x^2 + y^2)) * exp(-0.1 * (x^2 + y^2))", 4, 120),
            new ExpressionPreset("Dunes (ridges with abs)", "exp(-abs(x) - abs(y)) * cos(3 * (abs(x) + abs(y)))", 4, 120),
            new ExpressionPreset("Egg crate", "sin(x) * cos(y)", 6.283185307179586, 80),
        };

        public static ExpressionPreset Get(string name)
        {
            foreach (var p in All) if (p.Name == name) return p;
            return All[0];
        }

        /// <summary>Adds the preset as an editable <see cref="ExpressionSurface3D"/>.</summary>
        public static ExpressionSurface3D Add(Plot plot, ExpressionPreset preset)
        {
            return plot.Add.Expression(preset.Expression, -preset.Range, preset.Range, -preset.Range, preset.Range, preset.Resolution);
        }
    }

    [CookbookCategory(27, "3d-expression", "3D: Typed functions", "ExpressionSurface3D: z = f(x, y) written as text ('sinc(sqrt(x^2 + y^2))') and compiled by AlgebraicParser; the expression, domain and resolution stay editable.")]
    public static class Expressions
    {
        private static ExpressionSurface3D Show(Plot plot, string preset, IColormap colormap, float elevation = 30)
        {
            ExpressionSurface3D surface = ExpressionPresets.Add(plot, ExpressionPresets.Get(preset));
            surface.Colormap = colormap;
            surface.ShowEdges = false;
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Title(surface.Expression, 12);
            plot.Camera.Elevation = elevation;
            return surface;
        }

        [Recipe("Sombrero", "plot.Add.Expression('sinc(sqrt(x^2 + y^2))', -15, 15, -15, 15, 120): a central peak with decaying rings.")]
        public static void Sombrero(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Show(plot, "Sombrero (water drop)", new Viridis());
        }
        [Recipe("Two-source interference", "The sum of two radial sincs: constructive ridges and destructive valleys between the sources.")]
        public static void Interference(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Show(plot, "Two-source interference", new Jet(), 40);
        }
        [Recipe("Three-armed spiral", "atan2(y, x) gives the angle around the origin; the exponential fades the arms out toward the edges.")]
        public static void Spiral(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Show(plot, "Three-armed spiral", new Viridis(), 50);
        }
        [Recipe("Ackley function", "An optimization benchmark: a rippled plane with a deep funnel at the global minimum (0, 0).")]
        public static void Ackley(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Show(plot, "Ackley", new Jet());
        }
        [Recipe("Rastrigin function", "A parabolic bowl covered with a regular grid of local minima (an 'egg crate').")]
        public static void Rastrigin(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Show(plot, "Rastrigin", new Viridis(), 45);
        }
        [Recipe("Himmelblau function", "Four identical local minima; a clamped colormap range highlights the valleys.")]
        public static void Himmelblau(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            ExpressionSurface3D surface = Show(plot, "Himmelblau", new Viridis(), 35);
            surface.ColormapRange = new CoordinateRange(0, 200);
        }

        [Recipe("Monkey saddle", "x^3 - 3xy^2: three alternating rises and dips.")]
        public static void MonkeySaddle(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            ExpressionSurface3D surface = Show(plot, "Monkey saddle", new Grayscale());
            surface.ShowEdges = true;
            surface.EdgeLineStyle.Color = new Color(0, 0, 0, 60);
        }

        [Recipe("Polar rose", "cos(5θ)·sin(r)·e^(-0.1r²): five petals growing from the center.")]
        public static void Rose(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Show(plot, "Polar rose", new Jet(), 45);
        }
        [Recipe("Dunes (creases with abs)", "abs creates creases along x = 0 and y = 0; diamond-shaped waves.")]
        public static void Dunes(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Show(plot, "Dunes (ridges with abs)", new Viridis(), 40);
        }
    }
}
