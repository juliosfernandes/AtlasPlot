using System;
using System.Collections.Generic;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using Alignment = ScottPlot.Alignment;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using IPalette = ScottPlot.IPalette;
using Colormap = ScottPlot.Colormap;
using Palette = ScottPlot.Palette;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(40, "3d-colors", "3D: Colormaps and palettes", "The 32 colormaps and 25 palettes of ScottPlot 5, AtlasPlot's own palette, reversed and custom colormaps, and choosing the colors new plottables get.", Section = "3D plots")]
    public static class ColorsAndPalettes
    {
        [Recipe("Sequential colormaps", "Low to high in one direction: the right choice for most data. Viridis (the default), Plasma, Inferno and Magma are perceptually uniform; the others come from cmocean.")]
        public static void Sequential(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            IColormap[] colormaps =
            {
                new Viridis(), new Plasma(), new Inferno(), new Magma(), new Grayscale(), new GrayscaleReversed(),
                new Blues(), new Greens(), new Algae(), new Amp(), new Deep(), new Dense(), new Haline(), new Ice(),
                new Matter(), new Rain(), new Solar(), new Speed(), new Tempo(), new Thermal(), new Turbid(),
            };
            Swatches.Colormaps(plot, colormaps);
        }

        [Recipe("Diverging, cyclic and rainbow colormaps", "Diverging maps (Balance, Curl, Delta, Diff, Tarn) for values around a center; Phase for angles; Topo and Oxy for special ranges; Jet, Turbo and Mellow Rainbow when you need many distinct hues.")]
        public static void DivergingAndOthers(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            IColormap[] colormaps =
            {
                new Balance(), new Curl(), new Delta(), new Diff(), new Tarn(), new Phase(),
                new Topo(), new Oxy(), new Jet(), new Turbo(), new MellowRainbow(),
            };
            Swatches.Colormaps(plot, colormaps);
        }

        [Recipe("Diverging colormap with a centered range", "A diverging colormap on a symmetric ColormapRange puts zero at the neutral middle color: positive and negative values read at a glance.")]
        public static void Diverging(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 49, 49);
            surface.Colormap = new Balance();
            surface.ColormapRange = new CoordinateRange(-8, 8);
            surface.IsLit = false;
            plot.Add.Colorbar(surface, "z");
            plot.SetView(ViewPreset.XY);
        }

        [Recipe("Reversed colormap", "new Reversed(colormap) runs any colormap backwards; here Inferno with bright valleys and dark peaks.")]
        public static void ReversedColormap(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Sinc, -10, 10, -10, 10, 60, 60);
            surface.Colormap = new Reversed(new Inferno());
            plot.Add.Colorbar(surface, "z");
        }

        [Recipe("Custom colormap with hard steps", "Colormap.FromColors(colors, smooth: false) makes one band per color, like filled contours; smooth: true interpolates between them.")]
        public static void CustomStepped(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 150, 150);
            Color[] colors = Color.FromHex(new[] { "#2b83ba", "#abdda4", "#ffffbf", "#fdae61", "#d7191c" });
            surface.Colormap = Colormap.FromColors(colors, smooth: false);
            plot.Add.Colorbar(surface, "z");
        }

        [Recipe("Palettes", "The two versions of AtlasPalette, which new plots use, and the 25 palettes of ScottPlot. A palette is a list of distinct colors for categorical data: one color per series.")]
        public static void AllPalettes(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var palettes = new List<IPalette> { new AtlasPalette(), new AtlasPalette(isDark: true) };
            palettes.AddRange(Palette.GetPalettes());
            Swatches.Palettes(plot, palettes.ToArray());
        }

        [Recipe("Choosing the palette of new plottables", "plot.Add.Palette sets the colors new plottables get in turn; Palette.Default changes it for every new plot.")]
        public static void UsingAPalette(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Palette = new ScottPlot.Palettes.Dark();
            for (int k = 0; k < 7; k++)
            {
                int n = 200;
                var xs = new double[n];
                var ys = new double[n];
                var zs = new double[n];
                for (int i = 0; i < n; i++)
                {
                    double t = 4 * Math.PI * i / (n - 1);
                    double r = 1 + 0.35 * k;
                    xs[i] = r * Math.Cos(t + k);
                    ys[i] = r * Math.Sin(t + k);
                    zs[i] = t / (2 * Math.PI);
                }
                var helix = plot.Add.ScatterLine(xs, ys, zs);   // color: the next one in the palette
                helix.LineWidth = 3;
                helix.LegendText = "series " + (k + 1);
            }
            plot.Legend.IsVisible = true;
        }
    }

    /// <summary>Reference swatches for the colormap and palette recipes (a flat strip or a row of squares per item).</summary>
    public static class Swatches
    {
        public static void Colormaps(Plot plot, IColormap[] colormaps)
        {
            int n = 64;
            var xs = new double[n];
            for (int i = 0; i < n; i++) xs[i] = i / (n - 1.0);
            for (int row = 0; row < colormaps.Length; row++)
            {
                double y = colormaps.Length - 1 - row;
                var zs = new double[n, 2];
                for (int i = 0; i < n; i++) { zs[i, 0] = xs[i]; zs[i, 1] = xs[i]; }
                var strip = plot.Add.Surface(xs, new[] { y, y + 0.7 }, zs);   // colored by z = x: the whole colormap
                strip.Colormap = colormaps[row];
                strip.IsLit = false;
                AddLabel(plot, colormaps[row].Name, y + 0.35);
            }
            Finish(plot);
        }

        public static void Palettes(Plot plot, IPalette[] palettes)
        {
            for (int row = 0; row < palettes.Length; row++)
            {
                double y = palettes.Length - 1 - row;
                Color[] colors = palettes[row].Colors;
                for (int i = 0; i < colors.Length; i++)
                {
                    double x0 = i / 25.0, x1 = x0 + 0.85 / 25.0;
                    var square = plot.Add.Surface(new[] { x0, x1 }, new[] { y, y + 0.7 }, new double[2, 2]);
                    square.SolidColor = colors[i];
                    square.IsLit = false;
                }
                AddLabel(plot, palettes[row].Name, y + 0.35);
            }
            Finish(plot);
        }

        private static void AddLabel(Plot plot, string name, double y)
        {
            var label = plot.Add.Text(name, -0.02, y, 0);
            label.Alignment = Alignment.MiddleRight;
            label.Offset = new Pixel(0, 0);
            label.MarkerStyle.IsVisible = false;
            label.FontSize = 12;
        }

        private static void Finish(Plot plot)
        {
            plot.Axes.Frameless();
            plot.SetView(ViewPreset.XY);
            plot.Axes.SetLimitsX(-0.45, 1.0);   // room for the names on the left
        }
    }
}
