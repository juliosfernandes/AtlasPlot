using System; using System.IO; using System.Linq; using AtlasPlot; using AtlasPlot.Cookbook; using AtlasPlot.Skia; using AtlasPlot.Plottables;
static class P { static void Main(string[] a) {
 Directory.CreateDirectory(a[0]);
 foreach (var r in Recipes.All.Where(r => r.Slug.Contains("scatter-size-and") || r.Slug.Contains("heatmap") || r.Slug.Contains("contour-lines"))) {
  var f = r.CreateFigure(); f.SavePng(Path.Combine(a[0], r.Slug + ".png"), 640, 480, new ExportOptions { IncludeAllElements = true });
  if (r.Svg) File.WriteAllText(Path.Combine(a[0], r.Slug + ".svg"), f.ToSvg(640, 480));
  f = r.CreateFigure(); f.Theme = Theme.Dark(); f.SavePng(Path.Combine(a[0], r.Slug + "-dark.png"), 640, 480);
 }
}}
