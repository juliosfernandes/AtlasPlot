namespace AtlasPlot.Cookbook.Pages
{
    // How to write a recipe (see CONTRIBUTING.md, "Documentation"):
    // - one class per cookbook page, marked [CookbookCategory(order, slug, title, description)];
    // - one public static void Method(Figure figure) per recipe, marked [Recipe(title, description)];
    // - the method body is what readers see: keep it short, complete and copy-pasteable, with data from SampleData;
    // - Svg = true also exports the figure as SVG for the docs;
    // - the description says what the reader learns, in one or two sentences, as one string literal (no +).
    [CookbookCategory(1, "quickstart", "Quickstart", "The smallest figures: what every AtlasPlot program starts with.")]
    public static class Quickstart
    {
        [Recipe("An empty figure", "A figure is what a control shows or an image file holds. This one has only a title: the next recipes add axes to it.")]
        public static void EmptyFigure(Figure figure)
        {
            figure.Title = "My first figure";
        }

        [Recipe("One 2D axes", "AddAxes2D adds a 2D axes that fills the figure. Its content is built with ScottPlot's API on axes.Plot.", Svg = true)]
        public static void OneAxes(Figure figure)
        {
            double[] xs = SampleData.Linspace(0, 10, 51);
            double[] ys = SampleData.Sin(51, amplitude: 2);

            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Scatter(xs, ys);
            axes.Plot.Title("A sine wave");
            axes.Plot.XLabel("time (s)");
            axes.Plot.YLabel("signal");
        }
    }
}
