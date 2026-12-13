using System;
using System.Linq;
using System.Threading.Tasks;
using AtlasPlot.Animations;
using AtlasPlot.Blazor;
using AtlasPlot.Cookbook;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace AtlasPlot.Blazor.Demo
{
    internal static class Program
    {
        public static async Task Main(string[] args)
        {
            // the browser has no fonts: the 2D axes draw with the embedded Liberation Sans, like the 3D axes
            Skia.EmbeddedFonts.UseForScottPlot();
            WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
            builder.RootComponents.Add<DemoPage>("#app");
            await builder.Build().RunAsync();
        }
    }

    /// <summary>A list of figures on the left, the figure on the right; #frames and #error tell the smoke test what happened.</summary>
    public sealed class DemoPage : ComponentBase
    {
        private readonly Recipe[] recipes = Recipes.All.ToArray();
        private Figure figure;
        private FigureView view;
        private int selected = -1;
        private long frames;
        private string error = "";
        private DateTime lastStatus;

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            Show(-1);
        }

        private void Show(int index)
        {
            selected = index;
            if (index < 0)
            {
                figure = recipes.First(r => r.Slug == "layout-insets-both-ways").CreateFigure();
                foreach (PlayerOverlay overlay in figure.Elements.OfType<PlayerOverlay>()) overlay.Player.Play();
            }
            else figure = recipes[index].CreateFigure();
        }

        private void OnFrame(object sender, EventArgs e)
        {
            frames = view.FrameCount;
            string now = view.LastRenderError == null ? "" : view.LastRenderError.Message;
            // the hidden status for the smoke test, a few times a second
            if (frames <= 3 || now != error || (DateTime.UtcNow - lastStatus).TotalMilliseconds > 250)
            {
                error = now;
                lastStatus = DateTime.UtcNow;
                StateHasChanged();
            }
        }

        /// <inheritdoc/>
        protected override void BuildRenderTree(RenderTreeBuilder b)
        {
            b.OpenElement(0, "div");
            b.AddAttribute(1, "style", "display:flex;height:100%");

            b.OpenElement(2, "div");
            b.AddAttribute(3, "style", "width:320px;overflow-y:auto;border-right:1px solid #ccc;font-size:13px");
            b.AddMarkupContent(4, "<div style=\"padding:10px 8px;border-bottom:1px solid #ccc\"><b>AtlasPlot</b> demo: every cookbook "
                + "recipe, drawn by Skia in your browser. Drag, wheel, right click. "
                + "<a href=\"https://github.com/juliosfernandes/AtlasPlot\">GitHub</a></div>");
            Item(b, -1, "Demo: subplots and insets");
            for (int i = 0; i < recipes.Length; i++) Item(b, i, recipes[i].Category.Title + " · " + recipes[i].Title);
            b.CloseElement();

            b.OpenElement(10, "div");
            b.AddAttribute(11, "style", "flex:1;position:relative");
            b.OpenComponent<FigureView>(12);
            b.AddAttribute(13, "Figure", figure);
            b.AddComponentReferenceCapture(14, r =>
            {
                if (ReferenceEquals(view, r)) return;
                view = (FigureView)r;
                view.FrameDrawn += OnFrame;
            });
            b.CloseComponent();
            b.OpenElement(15, "span");
            b.AddAttribute(16, "id", "frames");
            b.AddAttribute(17, "style", "display:none");
            b.AddContent(18, frames);
            b.CloseElement();
            b.OpenElement(19, "span");
            b.AddAttribute(20, "id", "error");
            b.AddAttribute(21, "style", "display:none");
            b.AddContent(22, error);
            b.CloseElement();
            b.CloseElement();

            b.CloseElement();
        }

        private void Item(RenderTreeBuilder b, int index, string text)
        {
            b.OpenElement(30, "div");
            b.SetKey(index);
            b.AddAttribute(31, "style", "padding:4px 8px;cursor:pointer;" + (index == selected ? "background:#e8f0fe" : ""));
            b.AddAttribute(32, "onclick", EventCallback.Factory.Create(this, () => Show(index)));
            b.AddContent(33, text);
            b.CloseElement();
        }
    }
}
