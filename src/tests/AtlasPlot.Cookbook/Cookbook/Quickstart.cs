using AtlasPlot.Widgets;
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

        [Recipe("Save to a file", "A figure saves itself as PNG or JPEG (raster) and as SVG or PDF (vector), at the size you give. The image here is the PNG.")]
        public static void SaveToFile(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(100));

            string folder = System.IO.Path.GetTempPath();
            figure.SavePng(System.IO.Path.Combine(folder, "figure.png"), 640, 480);
            figure.SaveJpeg(System.IO.Path.Combine(folder, "figure.jpg"), 640, 480, quality: 90);
            figure.SaveSvg(System.IO.Path.Combine(folder, "figure.svg"), 640, 480);
            figure.SavePdf(System.IO.Path.Combine(folder, "figure.pdf"), 640, 480);
        }

        [Recipe("Save one axes", "ExportOptions.Element saves only one element of the figure, for a paper that needs one panel: the figure is laid out at the size given, and the file is that element's rectangle (here the 3D axes, about 400 × 480). Every format takes the options.")]
        public static void SaveOneAxes(Figure figure)
        {
            GridSpec grid = figure.Grid(1, 2);
            Axes2D signal = figure.AddAxes2D(grid[0, 0]);
            signal.Plot.Add.Signal(SampleData.Sin(100));
            Axes3D surface = figure.AddAxes3D(grid[0, 1]);
            surface.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30);

            var options = new ExportOptions { Element = surface };
            string folder = System.IO.Path.GetTempPath();
            figure.SaveSvg(System.IO.Path.Combine(folder, "surface.svg"), 800, 480, options);
            figure.SavePdf(System.IO.Path.Combine(folder, "surface.pdf"), 800, 480, options);
            figure.SavePng(System.IO.Path.Combine(folder, "surface.png"), 800, 480, options);
        }

        [Recipe("Leave elements out of the file", "An element with IsExported = false is drawn on screen but left out of saved images, of the image copied to the clipboard and of exported videos; the rest of the figure keeps its place. Here the two buttons are not exported, and the picture is the saved PNG: on screen they are over the top right corner. The animation player bar, tooltips, toasts and open menus are not exported by default; ExportOptions.IncludeAllElements draws them too.", AsSaved = true)]
        public static void LeaveElementsOut(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(100));
            axes.Plot.Title("Saved without the buttons");

            var reset = new Button("Reset") { IsExported = false };
            reset.Clicked += (sender, e) => axes.Plot.Axes.AutoScale();
            figure.Add(reset, AnchorPlacement.TopRight(margin: 6));
            var save = new Button("Save") { IsExported = false, Style = ControlStyle.Accent() };
            save.Clicked += (sender, e) => figure.SavePng(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "figure.png"), 640, 480);
            var beside = AnchorPlacement.TopRight(margin: 6);
            beside.MarginRight = 80;   // left of Reset
            figure.Add(save, beside);
        }

        [Recipe("SVG text as outlines", "With ExportOptions.TextAsPaths every text of the SVG is written as the outlines of its glyphs: the file looks the same on every machine, with or without its fonts, but the text can no longer be edited or searched. PDF files always embed their fonts. The SVG link below is such a file.", Svg = true, SvgTextAsPaths = true)]
        public static void SvgTextAsPaths(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(100));
            axes.Plot.Title("Text as outlines");
            axes.Plot.XLabel("sample");
            axes.Plot.YLabel("signal");

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "outlined.svg");
            figure.SaveSvg(path, 640, 480, new ExportOptions { TextAsPaths = true });
        }
    }
}
