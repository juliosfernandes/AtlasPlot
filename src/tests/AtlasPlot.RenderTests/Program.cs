using System;
using System.IO;
using AtlasPlot.Cookbook;
using AtlasPlot.Skia;

namespace AtlasPlot.RenderTests
{
    /// <summary>
    /// Renders every cookbook recipe to &lt;output&gt;/cookbook/&lt;slug&gt;.png with the Skia backend, and to
    /// &lt;slug&gt;.svg as well for recipes marked <c>Svg = true</c>.
    /// tools/make_docs.py copies these figures into docs/images/cookbook. Exit code: the number of recipes that failed.
    /// </summary>
    internal static class Program
    {
        private const int Width = 640, Height = 480;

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
                    SkiaBackend.SavePng(figure, path, Width, Height);
                    if (recipe.Svg) SkiaBackend.SaveSvg(figure, Path.ChangeExtension(path, ".svg"), Width, Height);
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
