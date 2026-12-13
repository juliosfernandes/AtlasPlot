using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AtlasPlot.Animations;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using SkiaSharp;
using SkiaSharp.Views.Blazor;
using UA = AtlasPlot.Interactivity.UserActions;

namespace AtlasPlot.Blazor
{
    /// <summary>
    /// Blazor component that shows a <see cref="AtlasPlot.Figure"/>, drawn by Skia in the browser (WebAssembly): one
    /// component for 2D, 3D and mixed figures, interactive (mouse and keys go to <see cref="Input"/>, the figure's
    /// <see cref="UserInputProcessor"/>), with a context menu (the figure's items, save as PNG or SVG) and animation
    /// players that play, export a GIF and go fullscreen. It fills its parent; size it with <see cref="Style"/>.
    /// </summary>
    public class FigureView : ComponentBase, IHandleEvent, IAsyncDisposable
    {
        private readonly FigureHost host = new FigureHost(new Figure());
        private SKCanvasView canvas;
        private ElementReference element;
        private IJSObjectReference module;
        private Timer timer;
        private ContextMenuEventArgs menu;
        private bool shouldRender = true;
        private int width, height;

        /// <summary>A view of an empty figure.</summary>
        public FigureView()
        {
            host.RedrawRequested += (s, e) => { if (canvas != null) canvas.Invalidate(); };
            host.ContextMenuShowing += (s, e) => { if (ShowContextMenu) { menu = e; shouldRender = true; } };
            host.ExportRequested += (s, overlay) => { var task = ExportAnimationAsync(overlay, "animation.gif"); };
            host.FullscreenRequested += (s, overlay) => { var task = ToggleFullscreenAsync(); };
            host.MenuItems.Add(new FigureMenuItem("Save image (PNG)", () => { var task = DownloadImageAsync("figure.png"); }));
            host.MenuItems.Add(new FigureMenuItem("Save image (SVG)", () => { var task = DownloadImageAsync("figure.svg"); }));
        }

        [Inject]
        private IJSRuntime JS { get; set; }

        /// <summary>The figure shown. A new figure gets a new <see cref="Input"/> processor.</summary>
        [Parameter]
        public Figure Figure { get; set; }

        /// <summary>CSS of the component's box (default: fills its parent).</summary>
        [Parameter]
        public string Style { get; set; } = "width:100%;height:100%";

        /// <summary>Shows the context menu on right click (default true).</summary>
        [Parameter]
        public bool ShowContextMenu { get; set; } = true;

        /// <summary>The figure's input processor: bindings, responses, events (see the Interaction docs).</summary>
        public UserInputProcessor Input { get { return host.Input; } }

        /// <summary>The host shared with the other controls: input, players, export, context menu items.</summary>
        public FigureHost Host { get { return host; } }

        /// <summary>Number of frames drawn so far.</summary>
        public long FrameCount { get; private set; }

        /// <summary>The exception of the last frame that failed, or null.</summary>
        public Exception LastRenderError { get; private set; }

        /// <summary>Raised after each frame is drawn.</summary>
        public event EventHandler FrameDrawn;

        /// <summary>Asks for a new frame (call it after changing the figure).</summary>
        public void Redraw() { host.RequestRedraw(); }

        #region Rendering

        /// <inheritdoc/>
        protected override void OnParametersSet()
        {
            if (Figure != null && !ReferenceEquals(Figure, host.Figure)) host.Figure = Figure;
        }

        /// <inheritdoc/>
        protected override bool ShouldRender() { return shouldRender; }

        /// <inheritdoc/>
        protected override void BuildRenderTree(RenderTreeBuilder b)
        {
            shouldRender = false;
            b.OpenElement(0, "div");
            b.AddAttribute(1, "tabindex", "0");
            b.AddAttribute(2, "style", "position:relative;outline:none;overflow:hidden;user-select:none;touch-action:none;" + Style);
            b.AddAttribute(3, "onmousedown", EventCallback.Factory.Create<MouseEventArgs>(this, OnMouseDown));
            b.AddAttribute(4, "onmouseup", EventCallback.Factory.Create<MouseEventArgs>(this, OnMouseUp));
            b.AddAttribute(5, "onmousemove", EventCallback.Factory.Create<MouseEventArgs>(this, OnMouseMove));
            b.AddAttribute(6, "onmouseleave", EventCallback.Factory.Create<MouseEventArgs>(this, e => host.Send(new UA.MouseLeave())));
            b.AddAttribute(7, "onwheel", EventCallback.Factory.Create<WheelEventArgs>(this, OnWheel));
            b.AddEventPreventDefaultAttribute(8, "onwheel", true);
            b.AddAttribute(9, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, e => host.Send(new UA.KeyDown(ToKey(e.Key)))));
            b.AddAttribute(10, "onkeyup", EventCallback.Factory.Create<KeyboardEventArgs>(this, e => host.Send(new UA.KeyUp(ToKey(e.Key)))));
            b.AddAttribute(11, "onblur", EventCallback.Factory.Create<FocusEventArgs>(this, e => Input.Reset()));
            b.AddEventPreventDefaultAttribute(12, "oncontextmenu", true);
            b.AddElementReferenceCapture(13, r => element = r);

            b.OpenComponent<SKCanvasView>(20);
            b.AddAttribute(21, "OnPaintSurface", (Action<SKPaintSurfaceEventArgs>)OnPaintSurface);
            b.AddAttribute(22, "IgnorePixelScaling", true);
            b.AddAttribute(23, "style", "width:100%;height:100%;display:block");
            b.AddComponentReferenceCapture(24, r => canvas = (SKCanvasView)r);
            b.CloseComponent();

            if (menu != null) BuildMenu(b);
            b.CloseElement();
        }

        private void BuildMenu(RenderTreeBuilder b)
        {
            b.OpenElement(30, "div");
            b.AddAttribute(31, "style", string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "position:absolute;left:{0}px;top:{1}px;background:#fff;border:1px solid #bbb;border-radius:4px;"
                + "box-shadow:0 2px 8px rgba(0,0,0,.2);padding:4px 0;font:13px sans-serif;z-index:10;min-width:160px",
                menu.Pixel.X, menu.Pixel.Y));
            b.AddEventStopPropagationAttribute(32, "onmousedown", true);
            int i = 0;
            foreach (FigureMenuItem item in menu.Items)
            {
                b.OpenElement(40, "div");
                b.SetKey(i++);
                if (item == null || string.IsNullOrEmpty(item.Text) || item.Text == "-")
                {
                    b.AddAttribute(41, "style", "border-top:1px solid #ddd;margin:4px 0");
                }
                else
                {
                    FigureMenuItem captured = item;
                    b.AddAttribute(42, "style", "padding:4px 16px;cursor:default;" + (item.IsEnabled ? "" : "color:#999"));
                    b.AddAttribute(43, "onmouseover", "this.style.background='#e8f0fe'");
                    b.AddAttribute(44, "onmouseout", "this.style.background=''");
                    if (item.IsEnabled)
                        b.AddAttribute(45, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e =>
                        {
                            CloseMenu();
                            if (captured.OnClick != null) captured.OnClick();
                            host.RequestRedraw();
                        }));
                    b.AddContent(46, item.Text);
                }
                b.CloseElement();
            }
            b.CloseElement();
        }

        private void OnPaintSurface(SKPaintSurfaceEventArgs e)
        {
            int w = e.Info.Width, h = e.Info.Height;
            if (w < 1 || h < 1) return;
            if (w != width || h != height)
            {
                width = w;
                height = h;
                host.SetSize(w, h);
            }
            try
            {
                lock (host.Sync) SkiaBackend.Render(host.Figure, e.Surface.Canvas, w, h);
                FrameCount++;
                LastRenderError = null;
            }
            catch (Exception ex)
            {
                LastRenderError = ex;
                Console.WriteLine("AtlasPlot: frame failed: " + ex);
            }
            EventHandler handler = FrameDrawn;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <inheritdoc/>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (!firstRender) return;
            module = await JS.InvokeAsync<IJSObjectReference>("import", "./_content/AtlasPlot.Blazor/atlasplot.js");
            timer = new Timer(_ => { var task = InvokeAsync(() => host.Tick()); }, null, 15, 15);
        }

        // events do not re-render the component (the canvas redraws itself when asked); only the menu does
        Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem callback, object arg)
        {
            Task task = callback.InvokeAsync(arg);
            if (shouldRender) StateHasChanged();
            return task;
        }

        /// <summary>Stops the player timer.</summary>
        public async ValueTask DisposeAsync()
        {
            if (timer != null) timer.Dispose();
            if (module != null)
            {
                try { await module.DisposeAsync(); }
                catch (JSDisconnectedException) { }
            }
        }

        #endregion

        #region Input

        private void OnMouseDown(MouseEventArgs e)
        {
            if (menu != null) { CloseMenu(); return; }
            if (module != null) { var task = module.InvokeVoidAsync("focus", element); }
            Pixel p = new Pixel((float)e.OffsetX, (float)e.OffsetY);
            if (e.Button == 0) host.Send(new UA.LeftMouseDown(p));
            else if (e.Button == 1) host.Send(new UA.MiddleMouseDown(p));
            else if (e.Button == 2) host.Send(new UA.RightMouseDown(p));
        }

        private void OnMouseUp(MouseEventArgs e)
        {
            Pixel p = new Pixel((float)e.OffsetX, (float)e.OffsetY);
            if (e.Button == 0) host.Send(new UA.LeftMouseUp(p));
            else if (e.Button == 1) host.Send(new UA.MiddleMouseUp(p));
            else if (e.Button == 2) host.Send(new UA.RightMouseUp(p));
        }

        private void OnMouseMove(MouseEventArgs e)
        {
            host.Send(new UA.MouseMove(new Pixel((float)e.OffsetX, (float)e.OffsetY)));
        }

        private void OnWheel(WheelEventArgs e)
        {
            Pixel p = new Pixel((float)e.OffsetX, (float)e.OffsetY);
            if (e.DeltaY < 0) host.Send(new UA.MouseWheelUp(p));
            else if (e.DeltaY > 0) host.Send(new UA.MouseWheelDown(p));
        }

        private void CloseMenu()
        {
            menu = null;
            shouldRender = true;
        }

        private static Key ToKey(string key)
        {
            switch (key)
            {
                case "Shift": return Key.Shift;
                case "Control": return Key.Control;
                case "Alt": return Key.Alt;
                case "Escape": return Key.Escape;
                case "Enter": return Key.Enter;
                case " ": return Key.Space;
                case "Home": return Key.Home;
                case "Delete": return Key.Delete;
                case "Backspace": return Key.Back;
                case "ArrowLeft": return Key.Left;
                case "ArrowRight": return Key.Right;
                case "ArrowUp": return Key.Up;
                case "ArrowDown": return Key.Down;
            }
            if (!string.IsNullOrEmpty(key) && key.Length == 1 && char.IsLetterOrDigit(key[0])) return Key.Character(key[0]);
            return new Key(key ?? "Unknown");
        }

        #endregion

        #region Files and fullscreen

        /// <summary>Downloads the figure at the component's size: PNG, JPEG, SVG or PDF by the extension of <paramref name="fileName"/>.</summary>
        public async Task DownloadImageAsync(string fileName)
        {
            if (module == null) return;
            int w = Math.Max(1, width), h = Math.Max(1, height);
            string ext = (Path.GetExtension(fileName) ?? "").ToLowerInvariant();
            string path = Path.Combine(Path.GetTempPath(), "atlasplot-download" + ext);
            string mime;
            lock (host.Sync)
            {
                switch (ext)
                {
                    case ".svg": host.Figure.SaveSvg(path, w, h); mime = "image/svg+xml"; break;
                    case ".pdf": host.Figure.SavePdf(path, w, h); mime = "application/pdf"; break;
                    case ".jpg": case ".jpeg": host.Figure.SaveJpeg(path, w, h); mime = "image/jpeg"; break;
                    default: host.Figure.SavePng(path, w, h); mime = "image/png"; break;
                }
            }
            await module.InvokeVoidAsync("download", fileName, mime, Convert.ToBase64String(File.ReadAllBytes(path)));
        }

        /// <summary>
        /// Exports the animation of <paramref name="overlay"/>'s player as a GIF at the component's size and downloads
        /// it. The browser runs it on its one thread: the page waits until it is done.
        /// </summary>
        public async Task ExportAnimationAsync(PlayerOverlay overlay, string fileName)
        {
            if (module == null || overlay == null || host.IsExporting) return;
            string path = Path.Combine(Path.GetTempPath(), "atlasplot-export.gif");
            await host.ExportAsync(overlay, path, Math.Max(2, width), Math.Max(2, height), a => { var task = InvokeAsync(a); });
            await module.InvokeVoidAsync("download", fileName, "image/gif", Convert.ToBase64String(File.ReadAllBytes(path)));
        }

        /// <summary>Shows the component on the whole screen, or leaves (the browser's Escape also leaves).</summary>
        public async Task ToggleFullscreenAsync()
        {
            if (module == null) return;
            bool on = await module.InvokeAsync<bool>("toggleFullscreen", element);
            host.SetFullscreen(on);
        }

        #endregion
    }
}
