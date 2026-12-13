// A complete program: a web page (Blazor WebAssembly) with a FigureView showing a 2D and a 3D axes, both interactive.
// Shown in docs/getting-started.md (tools/make_docs.py copies this file there).
using System;
using System.Threading.Tasks;
using AtlasPlot;
using AtlasPlot.Blazor;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace AtlasPlot.Examples.BlazorApp
{
    public sealed class Page : ComponentBase
    {
        private Figure figure;

        protected override void OnInitialized()
        {
            figure = new Figure();
            GridSpec grid = figure.Grid(1, 2);
            Axes2D signal = figure.AddAxes2D(grid[0, 0]);
            signal.Plot.Add.Signal(ScottPlot.Generate.Sin(100));
            Axes3D surface = figure.AddAxes3D(grid[0, 1]);
            surface.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
        }

        // in a .razor file: <FigureView Figure="figure" Style="width:100%;height:500px" />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FigureView>(0);
            builder.AddAttribute(1, "Figure", figure);
            builder.AddAttribute(2, "Style", "width:100%;height:500px");
            builder.CloseComponent();
        }
    }

    internal static class Program
    {
        public static async Task Main(string[] args)
        {
            AtlasPlot.Skia.EmbeddedFonts.UseForScottPlot();   // the browser has no fonts for the 2D axes
            WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
            builder.RootComponents.Add<Page>("#app");
            await builder.Build().RunAsync();
        }
    }
}
