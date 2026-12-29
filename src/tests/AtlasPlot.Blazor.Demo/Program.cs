using System;
using System.Linq;
using System.Threading.Tasks;
using AtlasPlot.Animations;
using AtlasPlot.Blazor;
using AtlasPlot.Controls;
using AtlasPlot.Cookbook;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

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

    /// <summary>
    /// Mobile first: an app bar, the figure filling the screen, the recipes in a drawer (a sidebar on wide screens) and
    /// the property inspector in a panel under the figure (on the right on wide screens). A button shows the C# code of the
    /// recipe under the figure. #frames and #error tell the
    /// smoke test what happened.
    /// </summary>
    public sealed class DemoPage : ComponentBase
    {
        private readonly Recipe[] recipes = Recipes.All.ToArray();
        private Figure figure, inspected;
        private FigureView view, inspectorView;
        private string checkBox = "";
        private int selected = -1;
        private long frames;
        private string error = "";
        private string renderer = "", fallback = "";
        private bool showRenderer;
        private DateTime lastStatus;
        private bool drawerOpen, inspectorToggled, codeOpen;
        private string copied = "";
        private string filter = "";

        [Inject]
        private IJSRuntime Js { get; set; }

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            Show(-1);
        }

        private void Show(int index)
        {
            selected = index;
            drawerOpen = false;
            copied = "";
            if (index < 0)
            {
                figure = Current.CreateFigure();
                foreach (PlayerOverlay overlay in figure.Elements.OfType<PlayerOverlay>()) overlay.Player.Play();
            }
            else figure = recipes[index].CreateFigure();
            inspected = FigureInspector.CreateFigure(figure);
        }

        private Recipe Current { get { return selected < 0 ? recipes.First(r => r.Slug == "layout-insets-both-ways") : recipes[selected]; } }

        private string CurrentTitle { get { return selected < 0 ? "Subplots and insets" : recipes[selected].Title; } }

        private string CurrentDescription
        {
            get
            {
                return selected < 0
                    ? "A 2D and a 3D axes side by side, with insets and an animation. Pick a recipe from the menu."
                    : recipes[selected].Description;
            }
        }

        private async Task CopyCode()
        {
            string slug = Current.Slug;
            try
            {
                await Js.InvokeVoidAsync("navigator.clipboard.writeText", RecipeSource.Of(Current));
                copied = "Copied";
            }
            catch (JSException) { copied = "Select the text to copy it"; }   // the browser refused
            if (slug != Current.Slug) copied = "";
        }

        private void OnFrame(object sender, EventArgs e)
        {
            frames = view.FrameCount;
            string now = view.LastRenderError == null ? "" : view.LastRenderError.Message;
            // the hidden status for the smoke test, a few times a second
            if (frames <= 3 || now != error || view.RendererInfo != renderer || (DateTime.UtcNow - lastStatus).TotalMilliseconds > 250)
            {
                error = now;
                renderer = view.RendererInfo;
                fallback = view.FallbackReason ?? "";
                lastStatus = DateTime.UtcNow;
                StateHasChanged();
            }
        }

        private void OnInspectorFrame(object sender, EventArgs e)
        {
            string now = FirstCheckBox();
            if (now == checkBox) return;
            checkBox = now;
            StateHasChanged();
        }

        // where the first check box of the inspector is, for the smoke test to tap
        private string FirstCheckBox()
        {
            ScrollViewer rows = ((FigureInspector)inspected.Content).Children.OfType<ScrollViewer>().First();
            CheckBox box = ((Grid)rows.Content).Children.OfType<CheckBox>().FirstOrDefault(c => c.IsEnabled && c.LastRect.Bottom < rows.LastRect.Bottom && c.LastRect.Height > 0);
            return box == null ? "" : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0} {1:0}", box.LastRect.Left + 10, (box.LastRect.Top + box.LastRect.Bottom) / 2);
        }

        /// <inheritdoc/>
        protected override void BuildRenderTree(RenderTreeBuilder b)
        {
            b.OpenElement(0, "div");
            b.AddAttribute(1, "class", "app" + (drawerOpen ? " drawer-open" : "") + (inspectorToggled ? " inspector-toggled" : "") + (codeOpen ? " code-open" : ""));

            // app bar
            b.OpenElement(2, "header");
            b.AddAttribute(3, "class", "bar");
            IconButton(b, 4, "menu-button", "Recipes", "☰", () => drawerOpen = !drawerOpen);
            b.OpenElement(5, "div");
            b.AddAttribute(6, "class", "bar-title");
            b.AddMarkupContent(7, "<b>AtlasPlot</b>");
            b.OpenElement(8, "span");
            b.AddContent(9, CurrentTitle);
            b.CloseElement();
            b.CloseElement();
            // what draws the figure: the GPU (WebGL2) or the CPU (Skia)
            b.OpenElement(90, "button");
            b.AddAttribute(91, "class", "badge" + (fallback.Length > 0 ? " fallback" : ""));
            b.AddAttribute(98, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e => showRenderer = !showRenderer));
            b.AddAttribute(92, "title", renderer.Length > 0 ? renderer : "starting");
            b.AddContent(93, renderer.StartsWith("WebGL") ? "GPU" : (renderer.Length > 0 ? "CPU" : ""));
            b.CloseElement();
            b.OpenElement(130, "button");
            b.AddAttribute(131, "class", "icon code-button");
            b.AddAttribute(132, "title", codeOpen ? "Hide the C# code" : "Show the C# code");
            b.AddAttribute(133, "aria-expanded", codeOpen ? "true" : "false");
            b.AddAttribute(134, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e => codeOpen = !codeOpen));
            b.AddContent(135, "C#");
            b.CloseElement();
            IconButton(b, 10, "inspector-button", "Properties", "⚙", () => inspectorToggled = !inspectorToggled);
            b.AddMarkupContent(11, "<a class=\"icon\" href=\"https://github.com/juliosfernandes/AtlasPlot\" title=\"GitHub\" aria-label=\"GitHub\">"
                + "<svg viewBox=\"0 0 16 16\" width=\"22\" height=\"22\"><path fill=\"currentColor\" d=\"M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38v-1.33c-2.23.48-2.7-1.07-2.7-1.07-.36-.92-.89-1.17-.89-1.17-.73-.5.05-.49.05-.49.81.06 1.23.83 1.23.83.72 1.23 1.88.87 2.34.67.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82a7.6 7.6 0 0 1 4 0c1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48v2.2c0 .21.15.46.55.38A8.01 8.01 0 0 0 16 8c0-4.42-3.58-8-8-8Z\"/></svg></a>");
            b.CloseElement();
            if (showRenderer)
            {
                // what draws the figure, and why not the GPU if it fell back
                b.OpenElement(100, "div");
                b.AddAttribute(101, "class", "renderer-info");
                b.AddAttribute(102, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e => showRenderer = false));
                b.AddContent(103, (renderer.Length > 0 ? renderer : "starting")
                    + (fallback.Length > 0 ? " — WebGL2 not used: " + fallback : ""));
                b.CloseElement();
            }

            // recipes: a drawer on phones, a sidebar on wide screens
            b.OpenElement(20, "div");
            b.AddAttribute(21, "class", "backdrop");
            b.AddAttribute(22, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e => drawerOpen = false));
            b.CloseElement();
            b.OpenElement(23, "nav");
            b.AddAttribute(24, "class", "drawer");
            b.OpenElement(25, "input");
            b.AddAttribute(26, "class", "search");
            b.AddAttribute(27, "type", "search");
            b.AddAttribute(28, "placeholder", "Search " + recipes.Length + " recipes");
            b.AddAttribute(29, "value", filter);
            b.AddAttribute(30, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(this, e => filter = (string)e.Value ?? ""));
            b.CloseElement();
            b.OpenElement(31, "div");
            b.AddAttribute(32, "class", "list");
            Item(b, -1, "Subplots and insets", "Demo");
            string category = null;
            for (int i = 0; i < recipes.Length; i++)
            {
                Recipe r = recipes[i];
                if (filter.Length > 0 && r.Title.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
                    && r.Category.Title.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (r.Category.Title != category)
                {
                    category = r.Category.Title;
                    b.OpenElement(33, "div");
                    b.SetKey("c:" + category);
                    b.AddAttribute(34, "class", "group");
                    b.AddContent(35, category);
                    b.CloseElement();
                }
                Item(b, i, r.Title, null);
            }
            b.CloseElement();
            b.CloseElement();

            // the figure
            b.OpenElement(40, "main");
            b.AddAttribute(41, "class", "stage");
            b.OpenElement(42, "div");
            b.AddAttribute(43, "class", "about");
            b.AddContent(44, CurrentDescription);
            b.CloseElement();
            b.OpenElement(45, "div");
            b.AddAttribute(46, "class", "figure");
            b.OpenComponent<FigureView>(47);
            b.AddAttribute(48, "Figure", figure);
            b.AddComponentReferenceCapture(49, r =>
            {
                if (ReferenceEquals(view, r)) return;
                view = (FigureView)r;
                view.FrameDrawn += OnFrame;
            });
            b.CloseComponent();
            b.CloseElement();
            if (codeOpen) Code(b);
            b.AddMarkupContent(50, "<div class=\"hint\">Touch: tap selects, drag rotates (3D) or pans (2D), pinch zooms, two fingers pan, "
                + "long press opens the menu. Mouse: right drag rotates, middle drag pans, wheel zooms, right click for the menu.</div>");
            b.CloseElement();

            // the property inspector
            b.OpenElement(60, "aside");
            b.AddAttribute(61, "class", "inspector");
            b.OpenElement(62, "div");
            b.AddAttribute(63, "class", "inspector-head");
            b.AddContent(64, "Properties");
            IconButton(b, 65, "close", "Close", "✕", () => inspectorToggled = !inspectorToggled);
            b.CloseElement();
            b.OpenElement(66, "div");
            b.AddAttribute(67, "class", "inspector-body");
            b.OpenComponent<FigureView>(68);
            b.AddAttribute(69, "Figure", inspected);
            b.AddComponentReferenceCapture(120, r =>
            {
                if (ReferenceEquals(inspectorView, r)) return;
                inspectorView = (FigureView)r;
                inspectorView.FrameDrawn += OnInspectorFrame;
            });
            b.CloseComponent();
            b.CloseElement();
            b.CloseElement();

            b.OpenElement(110, "span");
            b.AddAttribute(111, "id", "checkbox");
            b.AddAttribute(112, "style", "display:none");
            b.AddContent(113, checkBox);
            b.CloseElement();
            b.OpenElement(70, "span");
            b.AddAttribute(71, "id", "frames");
            b.AddAttribute(72, "style", "display:none");
            b.AddContent(73, frames);
            b.CloseElement();
            b.OpenElement(94, "span");
            b.AddAttribute(95, "id", "renderer");
            b.AddAttribute(96, "style", "display:none");
            b.AddContent(97, renderer + (fallback.Length > 0 ? " | fallback: " + fallback : ""));
            b.CloseElement();
            b.OpenElement(74, "span");
            b.AddAttribute(75, "id", "error");
            b.AddAttribute(76, "style", "display:none");
            b.AddContent(77, error);
            b.CloseElement();

            b.CloseElement();
        }

        // the code of the recipe shown, the text its figure was made from
        private void Code(RenderTreeBuilder b)
        {
            b.OpenElement(140, "section");
            b.AddAttribute(141, "class", "code");
            b.AddAttribute(142, "aria-label", "C# code");
            b.OpenElement(143, "div");
            b.AddAttribute(144, "class", "code-head");
            b.AddMarkupContent(145, "<code>var figure = new Figure();</code>");
            b.OpenElement(146, "span");
            b.AddAttribute(147, "class", "copied");
            b.AddAttribute(148, "role", "status");
            b.AddContent(149, copied);
            b.CloseElement();
            b.OpenElement(150, "button");
            b.AddAttribute(151, "class", "text-button copy-code");
            b.AddAttribute(152, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, CopyCode));
            b.AddContent(153, "Copy");
            b.CloseElement();
            b.OpenElement(154, "a");
            b.AddAttribute(155, "class", "text-button");
            b.AddAttribute(156, "href", "https://github.com/juliosfernandes/AtlasPlot/blob/main/docs/cookbook/" + Current.Category.Slug + ".md#" + Current.Slug);
            b.AddAttribute(157, "target", "_blank");
            b.AddAttribute(158, "rel", "noopener");
            b.AddContent(159, "Docs");
            b.CloseElement();
            IconButton(b, 160, "close-code", "Hide the code", "✕", () => codeOpen = false);
            b.CloseElement();
            b.OpenElement(161, "pre");
            b.SetKey(Current.Slug);   // another recipe starts from its first line
            b.AddAttribute(162, "tabindex", "0");
            b.AddMarkupContent(163, RecipeSource.Html(RecipeSource.Of(Current)));
            b.CloseElement();
            b.CloseElement();
        }

        private void IconButton(RenderTreeBuilder b, int seq, string cssClass, string title, string text, Action onClick)
        {
            b.OpenElement(seq, "button");
            b.AddAttribute(seq + 100, "class", "icon " + cssClass);
            b.AddAttribute(seq + 200, "title", title);
            b.AddAttribute(seq + 300, "aria-label", title);
            b.AddAttribute(seq + 400, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e => onClick()));
            b.AddContent(seq + 500, text);
            b.CloseElement();
        }

        private void Item(RenderTreeBuilder b, int index, string text, string tag)
        {
            b.OpenElement(80, "div");
            b.SetKey(index);
            b.AddAttribute(81, "class", "item" + (index == selected ? " selected" : ""));
            b.AddAttribute(82, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e => Show(index)));
            if (tag != null)
            {
                b.OpenElement(83, "span");
                b.AddAttribute(84, "class", "tag");
                b.AddContent(85, tag);
                b.CloseElement();
            }
            b.AddContent(86, text);
            b.CloseElement();
        }
    }
}
