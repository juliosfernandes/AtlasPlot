using System.Linq;
using AtlasPlot.Plottables;
using Xunit;
using Color = ScottPlot.Color;

namespace AtlasPlot.Tests
{
    public class PaletteTests
    {
        private static readonly double[] data = { 0, 1, 2 };

        [Fact]
        public void New_plots_start_with_the_atlas_palette()
        {
            var figure = new Figure();
            Axes2D flat = figure.AddAxes2D();
            Axes3D solid = figure.AddAxes3D();
            Color first = Color.FromHex("#2B3138");
            Assert.Equal(first, flat.Plot.Add.Scatter(data, data).Color);
            Assert.Equal(first, solid.Plot.Add.Scatter(data, data, data).Color);
            Assert.Equal(Color.FromHex("#007A8F"), flat.Plot.Add.Scatter2D(data, data).MarkerColor);
        }

        [Fact]
        public void Series_follow_the_theme_and_own_colors_stay()
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            Axes3D solid = figure.AddAxes3D();
            var first = axes.Plot.Add.Scatter(data, data);
            var bars = axes.Plot.Add.Bars(data);
            var own = axes.Plot.Add.Scatter(data, data);
            own.Color = ScottPlot.Colors.Magenta;
            var points = solid.Plot.Add.Scatter(data, data, data);
            Color[] light = new AtlasPalette().Colors, dark = new AtlasPalette(true).Colors;

            figure.Theme = Theme.Dark();
            Assert.Equal(dark[0], first.LineColor);
            Assert.Equal(dark[0], first.MarkerFillColor);
            Assert.All(bars.Bars, bar => Assert.Equal(dark[1], bar.FillColor));
            Assert.Equal(ScottPlot.Colors.Magenta, own.LineColor);
            Assert.Equal(dark[0], points.Color);
            Assert.Equal(dark[3], axes.Plot.Add.Scatter(data, data).LineColor);

            figure.Theme = Theme.Light();
            Assert.Equal(light[0], first.LineColor);
            Assert.Equal(light[0], points.Color);
        }

        [Fact]
        public void A_palette_of_your_own_stays_with_a_theme()
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            var palette = new ScottPlot.Palettes.Dark();
            axes.Plot.Add.Palette = palette;
            figure.Theme = Theme.Dark();
            Assert.Same(palette, axes.Plot.Add.Palette);
        }

        [Fact]
        public void Lit_solids_skip_the_first_color()
        {
            var plot = new Figure().AddAxes3D().Plot;
            Color[] colors = plot.Add.Palette.Colors;
            Assert.Equal(colors[1], plot.Add.GetNextSolidColor());
            Assert.Equal(colors[2], plot.Add.GetNextSolidColor());
        }

        [Fact]
        public void Forty_series_have_a_style_each()
        {
            var palette = new AtlasPalette();
            Assert.Equal(40, Enumerable.Range(0, 40).Select(i => palette.GetColor(i).ToHex() + palette.GetLinePattern(i).Name).Distinct().Count());
        }
    }
}
