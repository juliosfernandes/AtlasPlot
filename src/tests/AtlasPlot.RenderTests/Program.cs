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
            ExportBenchmark();
            return failed;
        }

        // the MP4 export through Windows' Media Foundation, stage by stage (the linux job measures GIF and ffmpeg)
        private static void ExportBenchmark()
        {
            foreach (string slug in new[] { "animations-interlagos", "animations-whole-figure" })
                foreach (int[] size in new[] { new[] { 1280, 720 }, new[] { 1920, 1080 } })
                    try
                    {
                        Recipe recipe = System.Linq.Enumerable.First(Recipes.All, r => r.Slug == slug);
                        Figure figure = recipe.CreateFigure();
                        Animations.AnimationPlayer player = System.Linq.Enumerable.First(
                            System.Linq.Enumerable.OfType<Animations.PlayerOverlay>(figure.Elements)).Player;
                        var stats = new Animations.ExportStats();
                        string path = Path.Combine(Path.GetTempPath(), slug + "-" + size[0] + ".mp4");
                        player.Export(path, size[0], size[1], null, false, stats);
                        Console.WriteLine("export " + slug + " (" + player.Duration.ToString("0.0") + " s of animation): " + stats);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("export " + slug + " " + size[0] + ": " + ex.Message);
                    }
        }
    }
}
