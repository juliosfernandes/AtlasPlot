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
        [Recipe("An empty figure", "A figure is what a control shows or an image file holds. This one has no axes yet: the next recipes add them.", Svg = true)]
        public static void EmptyFigure(Figure figure)
        {
            figure.Title = "My first figure";
        }
    }
}
