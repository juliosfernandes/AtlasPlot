using System;
using System.IO;
using AtlasPlot.Cookbook;
using AtlasPlot.Skia;

namespace AtlasPlot.RenderTests
{
    /// <summary>
    /// Renders every cookbook recipe to &lt;output&gt;/cookbook/&lt;slug&gt;.png with the Skia backend, and to
    /// &lt;slug&gt;.svg as well for recipes marked <c>Svg = true</c>, and their animation to &lt;slug&gt;.gif for recipes marked
    /// <c>Gif = true</c>.
    /// tools/make_docs.py copies these figures into docs/images/cookbook. Exit code: the number of recipes that failed.
    /// </summary>
    internal static class Program
    {
        private const int Width = 640, Height = 480;
        private const int GifWidth = 560, GifHeight = 420;

        private static int Main(string[] args)
        {
            string output = Path.Combine(args.Length > 0 ? args[0] : "render-output", "cookbook");
            Directory.CreateDirectory(output);
            int failed = 0;
            foreach (Recipe recipe in Recipes.All)
            {
                try
                {
                    Figure figure = recipe.CreateFigure();
                    string path = Path.Combine(output, recipe.Slug + ".png");
                    var all = new ExportOptions { IncludeAllElements = !recipe.AsSaved };   // the figure as on screen, or as saved
                    figure.SavePng(path, Width, Height, all);
                    if (recipe.Svg)
                    {
                        // also with text as outlines: no <text> may be left, and the file must stay valid XML
                        string outlined = figure.ToSvg(Width, Height, new ExportOptions { TextAsPaths = true, IncludeAllElements = !recipe.AsSaved });
                        if (outlined.Contains("<text")) throw new Exception("text left in the outlined SVG");
                        System.Xml.Linq.XDocument.Parse(outlined);
                        File.WriteAllText(Path.ChangeExtension(path, ".svg"),
                                          recipe.SvgTextAsPaths ? outlined : figure.ToSvg(Width, Height, all));
                    }
                    if (recipe.Gif)
                    {
                        Animations.PlayerOverlay overlay = System.Linq.Enumerable.First(
                            System.Linq.Enumerable.OfType<Animations.PlayerOverlay>(figure.Elements));
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        overlay.Player.ExportAsync(Path.ChangeExtension(path, ".gif"), GifWidth, GifHeight, null, includePlayerBar: true).Wait();
                        Console.WriteLine("gif   " + recipe.Slug + " in " + watch.Elapsed.TotalSeconds.ToString("0.0") + " s, "
                                          + (new FileInfo(Path.ChangeExtension(path, ".gif")).Length / 1024) + " KB");
                    }
                    Console.WriteLine("ok    " + recipe.Slug);
                }
                catch (Exception ex)
                {
                    failed++;
                    Console.WriteLine("FAIL  " + recipe.Slug + ": " + ex);
                }
            }
            Console.WriteLine(Recipes.All.Count + " recipes, " + failed + " failed");
            return failed;
        }
    }
}
