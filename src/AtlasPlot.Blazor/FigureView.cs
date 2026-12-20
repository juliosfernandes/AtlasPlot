using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AtlasPlot.Animations;
using AtlasPlot.Interactivity;
using AtlasPlot.OpenGL;
using AtlasPlot.Skia;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using SkiaSharp;
using SkiaSharp.Views.Blazor;
using UA = AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Blazor
{
    /// <summary>
    /// Blazor component that shows a <see cref="AtlasPlot.Figure"/>, drawn by Skia in the browser (WebAssembly): one
    /// component for 2D, 3D and mixed figures, interactive (mouse and keys go to <see cref="AtlasPlot.Figure.Input"/>, the figure's
    /// <see cref="UserInputProcessor"/>), with a context menu (the figure's items, save as PNG or SVG) and animation
    /// players that play, export a GIF and go fullscreen. It fills its parent; size it with <see cref="Style"/>.
    /// On touch screens, fingers become the same mouse gestures (see <see cref="TouchGestures"/>): a tap clicks, a long
    /// press opens the context menu, one finger rotates a 3D axes or pans a 2D one, two fingers pinch to zoom and pan.
    /// Where the browser has WebGL2 the 3D axes are drawn on the GPU (see <see cref="Rendering"/>); the rest, and the
    /// exported images, are drawn by Skia.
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

        // the WebGL2 path: a plain canvas, the GPU renderer, and the frames asked to the browser
        private bool useGl, glStarted;
        private ElementReference glCanvas;
        private IJSInProcessObjectReference glModule, glContext;
        private WebGlFunctions glFunctions;
        private GlFigureRenderer glRenderer;
        private DotNetObjectReference<FigureView> self;

        /// <summary>A view of an empty figure.</summary>
        public FigureView()
        {
            host.RedrawRequested += (s, e) =>
            {
                // while exporting the figure belongs to the export: the canvas keeps its frame, the bar shows the progress
                if (host.IsExporting) { shouldRender = true; StateHasChanged(); return; }
                if (useGl) { if (glContext != null) glContext.InvokeVoid("requestFrame"); }
                else if (canvas != null) canvas.Invalidate();
            };
            host.ContextMenuShowing += (s, e) => { if (ShowContextMenu) { menu = e; shouldRender = true; } };
            host.ExportRequested += (s, overlay) => { var task = ExportAnimationAsync(overlay, null); };
            // with WebGL2, the export frames are drawn on the GPU too (the view does not draw while it exports)
            host.ExportRenderer = (figure, w, h) => useGl && glFunctions != null
                ? new GlExportRenderer(figure, w, h, () => GL.Use(glFunctions), () => glFunctions.Flush(), null, GlProfile.Es30)
                : null;
            // WebAssembly runs one thread: the export draws and encodes a frame at a time, giving the page back between frames
            host.SingleThreaded = System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Create("BROWSER"));
            host.FullscreenRequested += (s, overlay) => { var task = ToggleFullscreenAsync(); };
            host.CursorChanged += (s, c) => { cursorCss = ToCss(c); shouldRender = true; StateHasChanged(); };
            host.MenuItems.Add(new FigureMenuItem("Save image (PNG)", () => { var task = DownloadImageAsync("figure.png"); }));
            host.MenuItems.Add(new FigureMenuItem("Save image (SVG)", () => { var task = DownloadImageAsync("figure.svg"); }));
        }

        [Inject]
        private IJSRuntime JS { get; set; }

        /// <summary>The figure shown; its <see cref="AtlasPlot.Figure.Input"/> processor gets the mouse and keys.</summary>
        [Parameter]
        public Figure Figure { get; set; }

        /// <summary>CSS of the component's box (default: fills its parent).</summary>
        [Parameter]
        public string Style { get; set; } = "width:100%;height:100%";

        /// <summary>Shows the context menu on right click (default true).</summary>
        [Parameter]
        public bool ShowContextMenu { get; set; } = true;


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

        /// <summary>
        /// How the figure is drawn (default <see cref="FigureRendering.Auto"/>: the 3D axes on the GPU with WebGL2
        /// where the browser has it, otherwise everything with Skia on the CPU). Read when the component starts.
        /// </summary>
        [Parameter]
        public FigureRendering Rendering { get; set; } = FigureRendering.Auto;

        /// <summary>What draws the figure: "WebGL2 (GPU name)" or "Skia (CPU)"; empty until the first frame.</summary>
        public string RendererInfo { get; private set; } = "";

        /// <summary>Why WebGL2 is not used, when <see cref="Rendering"/> allowed it; null otherwise.</summary>
        public string FallbackReason { get; private set; }

        /// <summary>Turns touches into mouse gestures (default true; see the class summary).</summary>
        [Parameter]
        public bool TouchGestures { get; set; } = true;

        #region Rendering

        /// <inheritdoc/>
        protected override void OnParametersSet()
        {
            if (Figure != null && !ReferenceEquals(Figure, host.Figure)) host.Figure = Figure;
        }

        /// <inheritdoc/>
        protected override bool ShouldRender() { return shouldRender; }

        private string cursorCss = "default";

        private static string ToCss(FigureCursor cursor)
        {
            switch (cursor)
            {
                case FigureCursor.Cross: return "crosshair";
                case FigureCursor.Move: return "move";
                case FigureCursor.SizeNS: return "ns-resize";
                case FigureCursor.SizeWE: return "ew-resize";
                case FigureCursor.SizeNWSE: return "nwse-resize";
                case FigureCursor.SizeNESW: return "nesw-resize";
                case FigureCursor.Rotate: return "grab";
                case FigureCursor.Text: return "text";
                case FigureCursor.Hand: return "pointer";
                default: return "default";
            }
        }

        /// <inheritdoc/>
        protected override void BuildRenderTree(RenderTreeBuilder b)
        {
            shouldRender = false;
            b.OpenElement(0, "div");
            b.AddAttribute(1, "tabindex", "0");
            b.AddAttribute(2, "style", "position:relative;outline:none;overflow:hidden;user-select:none;touch-action:none;cursor:" + cursorCss + ";" + Style);
            b.AddAttribute(3, "onmousedown", EventCallback.Factory.Create<MouseEventArgs>(this, OnMouseDown));
            b.AddAttribute(4, "onmouseup", EventCallback.Factory.Create<MouseEventArgs>(this, OnMouseUp));
            b.AddAttribute(5, "onmousemove", EventCallback.Factory.Create<MouseEventArgs>(this, OnMouseMove));
            b.AddAttribute(6, "onmouseleave", EventCallback.Factory.Create<MouseEventArgs>(this, e => host.Send(new UA.MouseLeave())));
            b.AddAttribute(7, "onwheel", EventCallback.Factory.Create<WheelEventArgs>(this, OnWheel));
            b.AddAttribute(9, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, e =>
            {
                host.Send(new UA.KeyDown(ToKey(e.Key)));
                // a printable key is also text, for a text box in the figure
                if (e.Key != null && e.Key.Length == 1 && !e.CtrlKey && !e.MetaKey && !e.AltKey) host.Send(new UA.TextInput(e.Key));
            }));
            b.AddAttribute(10, "onkeyup", EventCallback.Factory.Create<KeyboardEventArgs>(this, e => host.Send(new UA.KeyUp(ToKey(e.Key)))));
            b.AddAttribute(14, "onpointerdown", EventCallback.Factory.Create<PointerEventArgs>(this, OnPointerDown));
            b.AddAttribute(15, "onpointermove", EventCallback.Factory.Create<PointerEventArgs>(this, OnPointerMove));
            b.AddAttribute(16, "onpointerup", EventCallback.Factory.Create<PointerEventArgs>(this, OnPointerUp));
            b.AddAttribute(17, "onpointercancel", EventCallback.Factory.Create<PointerEventArgs>(this, OnPointerUp));
            b.AddEventPreventDefaultAttribute(12, "oncontextmenu", true);
            b.AddElementReferenceCapture(13, r => element = r);

            if (useGl)
            {
                b.OpenElement(30, "canvas");
                b.AddAttribute(31, "style", "width:100%;height:100%;display:block");
                b.AddElementReferenceCapture(32, r => glCanvas = r);
                b.CloseElement();
            }
            else
            {
                b.OpenComponent<SKCanvasView>(20);
                b.AddAttribute(21, "OnPaintSurface", (Action<SKPaintSurfaceEventArgs>)OnPaintSurface);
                b.AddAttribute(22, "IgnorePixelScaling", true);
                b.AddAttribute(23, "style", "width:100%;height:100%;display:block");
                b.AddComponentReferenceCapture(24, r => canvas = (SKCanvasView)r);
                b.CloseComponent();
            }

            // the native text box: hidden until a text field of the figure is edited, then placed over the field's text
            // by atlasplot.js (beginEdit), so the browser does the editing
            b.OpenElement(50, "input");
            b.AddAttribute(51, "type", "text");
            b.AddAttribute(52, "autocomplete", "off");
            b.AddAttribute(53, "autocapitalize", "off");
            b.AddAttribute(54, "spellcheck", "false");
            b.AddAttribute(55, "aria-hidden", "true");
            b.AddAttribute(56, "tabindex", "-1");
            b.AddAttribute(57, "style", "position:absolute;left:0;top:0;width:1px;height:1px;opacity:0;border:0;padding:0;margin:0;font-size:16px;background:transparent;outline:none;pointer-events:none");
            b.AddElementReferenceCapture(58, r => textInput = r);
            b.CloseElement();

            if (menu != null) BuildMenu(b);
            if (host.IsExporting)
            {
                b.OpenElement(60, "div");
                b.AddAttribute(61, "style", "position:absolute;left:50%;bottom:16px;transform:translateX(-50%);padding:8px 16px;border-radius:8px;"
                    + "background:rgba(0,0,0,0.75);color:#fff;font:14px sans-serif;cursor:pointer;white-space:nowrap");
                b.AddAttribute(63, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e => host.CancelExport()));   // cancels the export
                b.AddContent(64, host.ExportProgressText);
                b.CloseElement();
            }
            b.CloseElement();
        }

        private ElementReference textInput;
        private string textRectsSent = "";

        /// <summary>
        /// Tells atlasplot.js where the figure's text fields are: a tap on one focuses the invisible input inside the
        /// touch itself, the only moment a phone (iOS above all) opens its keyboard.
        /// </summary>
        private void SyncTextRects()
        {
            if (module == null || host.Figure == null) return;
            var rects = new List<float>();
            foreach (ElementLayout item in host.Figure.LastLayout)
            {
                var field = item.Element as AtlasPlot.Widgets.TextField;
                if (field == null || !field.IsEnabled) continue;
                rects.Add(item.Rect.Left);
                rects.Add(item.Rect.Top);
                rects.Add(item.Rect.Width);
                rects.Add(item.Rect.Height);
            }
            if (nativeSession != null && nativeSession.IsActive)
            {
                ScottPlot.PixelRect r = nativeSession.Rect;
                string at = RectKey(r);
                if (at != nativeRectSent)
                {
                    nativeRectSent = at;
                    float h = (float)Math.Ceiling(nativeSession.FontSize * 1.5);
                    var move = module.InvokeVoidAsync("moveEdit", textInput, r.Left, (r.Top + r.Bottom) / 2 - h / 2, Math.Max(10, r.Width), h);
                }
            }
            string key = string.Join(",", rects);
            if (key == textRectsSent) return;
            textRectsSent = key;
            var task = module.InvokeVoidAsync("setTextRects", element, rects.ToArray());
        }
        private readonly SkiaFrameCache frameCache = new SkiaFrameCache();

        private Widgets.TextEditSession nativeSession;
        private string nativeRectSent = "";

        /// <summary>A text field is being edited: the browser's input, over the field's text, does the editing.</summary>
        private void BeginNativeEdit(Widgets.TextEditSession session)
        {
            if (module == null) return;
            nativeSession = session;
            ScottPlot.PixelRect r = session.Rect;
            nativeRectSent = RectKey(r);
            ScottPlot.Color fore = session.TextColor, back = session.BackgroundColor;
            float h = (float)Math.Ceiling(session.FontSize * 1.5);
            Invoke("beginEdit", textInput, r.Left, (r.Top + r.Bottom) / 2 - h / 2, Math.Max(10, r.Width), h, session.Text, session.FontName,
                session.FontSize, session.Bold, Css(fore), Css(back.WithAlpha(255)), session.SelectionStart, session.SelectionLength);
            session.Ended += (s, e) => { if (nativeSession == session) { nativeSession = null; Invoke("endEdit", textInput); } };
        }

        private static string RectKey(ScottPlot.PixelRect r) { return r.Left + "," + r.Top + "," + r.Width + "," + r.Height; }

        private static string Css(ScottPlot.Color c)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "rgba({0},{1},{2},{3:0.###})", c.R, c.G, c.B, c.A / 255.0);
        }

        /// <summary>Calls atlasplot.js at once when the runtime allows it (inside the user's gesture), otherwise soon.</summary>
        private void Invoke(string name, params object[] args)
        {
            var inProcess = module as IJSInProcessObjectReference;
            if (inProcess != null) inProcess.InvokeVoid(name, args);
            else { var task = module.InvokeVoidAsync(name, args); }
        }

        /// <summary>The native box's text (called by atlasplot.js).</summary>
        [JSInvokable]
        public void OnNativeText(string text) { if (nativeSession != null) nativeSession.SetText(text); }

        /// <summary>Enter in the native box (called by atlasplot.js).</summary>
        [JSInvokable]
        public void OnNativeSubmit() { if (nativeSession != null) nativeSession.Submit(); }

        /// <summary>↑ or ↓ in the native box (called by atlasplot.js): a search box moves through its suggestions.</summary>
        [JSInvokable]
        public void OnNativeKey(string key) { if (nativeSession != null) nativeSession.SendKey(ToKey(key)); }

        /// <summary>The native box lost the focus, or Escape (called by atlasplot.js).</summary>
        [JSInvokable]
        public void OnNativeEnd() { if (nativeSession != null) nativeSession.End(); }

        /// <summary>The keyboard focus left the view (called by atlasplot.js): keys held are forgotten, editing ends.</summary>
        [JSInvokable]
        public void OnFocusLost()
        {
            host.Input.Reset();
            if (nativeSession != null) return;   // the native box has the keyboard: it ends the editing itself
            if (host.Input.KeyboardFocus != null)
            {
                host.Input.KeyboardFocus = null;
                host.RequestRedraw();
            }
        }

        private void BuildMenu(RenderTreeBuilder b)
        {
            b.OpenElement(30, "div");
            // kept inside the component (a long press near an edge would push it out)
            float left = Math.Max(4, Math.Min(menu.Pixel.X, width - 200));
            float top = Math.Max(4, Math.Min(menu.Pixel.Y, height - 40 - 36 * menu.Items.Count));
            b.AddAttribute(31, "style", string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "position:absolute;left:{0}px;top:{1}px;background:#fff;border:1px solid #bbb;border-radius:6px;"
                + "box-shadow:0 2px 12px rgba(0,0,0,.25);padding:4px 0;font:14px sans-serif;z-index:10;min-width:180px",
                left, top));
            b.AddAttribute(33, "data-atlas-menu", "1");   // atlasplot.js lets taps through to the menu
            b.AddEventStopPropagationAttribute(32, "onmousedown", true);
            b.AddEventStopPropagationAttribute(34, "onpointerdown", true);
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
                    b.AddAttribute(42, "style", "padding:9px 18px;cursor:default;" + (item.IsEnabled ? "" : "color:#999"));
                    b.AddAttribute(43, "onmouseover", "this.style.background='#e8f0fe'");
                    b.AddAttribute(44, "onmouseout", "this.style.background=''");
                    if (item.IsEnabled)
                        b.AddAttribute(45, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e =>
                        {
                            CloseMenu();
                            captured.Invoke();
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
            if (w < 1 || h < 1 || host.IsExporting) return;
            if (w != width || h != height)
            {
                width = w;
                height = h;
                host.SetSize(w, h);
            }
            try
            {
                host.PrepareFrame();   // the animation at the instant of this frame
                lock (host.Sync) frameCache.Render(host, e.Surface.Canvas, w, h);   // a blinking caret alone redraws only the caret
                FrameCount++;
                LastRenderError = null;
                RendererInfo = "Skia (CPU)";
            }
            catch (Exception ex)
            {
                LastRenderError = ex;
                Console.WriteLine("AtlasPlot: frame failed: " + ex);
            }
            SyncTextRects();
            EventHandler handler = FrameDrawn;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <inheritdoc/>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                module = await JS.InvokeAsync<IJSObjectReference>("import", "./_content/AtlasPlot.Blazor/atlasplot.js");
                if (self == null) self = DotNetObjectReference.Create(this);
                await module.InvokeVoidAsync("init", element, self);
                await module.InvokeVoidAsync("initText", element, textInput, self);
                host.TextEditStarted += (s, session) => BeginNativeEdit(session);
                timer = new Timer(_ => { var task = InvokeAsync(() => { host.Tick(); CheckLongPress(); }); }, null, 15, 15);
                if (Rendering != FigureRendering.Skia) await ChooseWebGlAsync();
            }
            else if (useGl && !glStarted) StartWebGl();
        }

        // WebGL2 when the browser has it: the component renders again with a plain canvas, then StartWebGl runs
        private async Task ChooseWebGlAsync()
        {
            try
            {
                glModule = await JS.InvokeAsync<IJSInProcessObjectReference>("import", "./_content/AtlasPlot.Blazor/atlasplot-gl.js");
                if (!glModule.Invoke<bool>("supported")) { FallbackReason = "the browser has no WebGL2"; return; }
                useGl = true;
                shouldRender = true;
                StateHasChanged();
            }
            catch (Exception ex) { FallbackReason = ex.Message; }
        }

        private void StartWebGl()
        {
            glStarted = true;
            try
            {
                if (self == null) self = DotNetObjectReference.Create(this);
                glContext = glModule.Invoke<IJSInProcessObjectReference>("create", glCanvas, self);
                glFunctions = new WebGlFunctions(glContext);
                GL.Use(glFunctions);
                glRenderer = new GlFigureRenderer(null, GlProfile.Es30);
                glContext.InvokeVoid("requestFrame");
            }
            catch (Exception ex) { FallBackToSkia(ex); }
        }

        /// <summary>The element changed size (called by atlasplot.js): draws a frame at the new size.</summary>
        [JSInvokable]
        public void OnResized() { host.RequestRedraw(); }

        /// <summary>
        /// Draws a WebGL2 frame of <paramref name="w"/> × <paramref name="h"/> CSS pixels, <paramref name="scale"/>
        /// device pixels each (called by atlasplot-gl.js from requestAnimationFrame).
        /// </summary>
        [JSInvokable]
        public void RenderGlFrame(int w, int h, double scale)
        {
            if (!useGl || glRenderer == null || w < 1 || h < 1 || host.IsExporting) return;
            if (w != width || h != height)
            {
                width = w;
                height = h;
                host.SetSize(w, h);
            }
            try
            {
                host.PrepareFrame();   // the animation at the instant of this frame
                GL.Use(glFunctions);   // the functions of this view's context
                // the 3D axes at the full resolution of the screen; the Skia layers (drawn on the CPU) at most at 2
                glRenderer.PixelScale = (float)scale;
                glRenderer.LayerScale = (float)Math.Min(scale, 2);
                lock (host.Sync) glRenderer.Render(host.Figure, w, h, 0);
                glFunctions.Flush();
                if (RendererInfo.Length == 0) RendererInfo = "WebGL2 (" + GL.GetString(0x1F01) + ")";
                FrameCount++;
                LastRenderError = null;
            }
            catch (Exception ex)
            {
                FallBackToSkia(ex);
                return;
            }
            SyncTextRects();
            EventHandler handler = FrameDrawn;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        // a WebGL failure (context, shaders, a frame): everything is drawn by Skia from then on
        private void FallBackToSkia(Exception ex)
        {
            Console.WriteLine("AtlasPlot: WebGL2 failed, drawing with Skia: " + ex);
            FallbackReason = ex.Message;
            StopWebGl();
            useGl = false;
            RendererInfo = "";
            shouldRender = true;
            var task = InvokeAsync(StateHasChanged);
        }

        private void StopWebGl()
        {
            if (glRenderer != null && glFunctions != null)
            {
                try { GL.Use(glFunctions); glRenderer.Dispose(); glFunctions.Flush(); }
                catch (Exception) { }
            }
            glRenderer = null;
            if (glFunctions != null) glFunctions.Dispose();
            glFunctions = null;
            glContext = null;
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
            StopWebGl();
            if (glModule != null)
            {
                try { await glModule.DisposeAsync(); }
                catch (JSDisconnectedException) { }
            }
            if (module != null)
            {
                try { await module.InvokeVoidAsync("dispose", element); }
                catch (JSDisconnectedException) { }
                catch (JSException) { }
                try { await module.DisposeAsync(); }
                catch (JSDisconnectedException) { }
            }
            frameCache.Dispose();
            // after the resize observer and the WebGL context are gone: nothing calls back into this view any more
            if (self != null) self.Dispose();
            self = null;
        }

        #endregion

        #region Input

        private void OnMouseDown(MouseEventArgs e)
        {
            if (menu != null) { CloseMenu(); return; }
            if (module != null) { var task = module.InvokeVoidAsync("focus", element); }
            Pixel p = new Pixel((float)e.OffsetX, (float)e.OffsetY);
            if (e.Button == 0) Send(new UA.LeftMouseDown(p), e);
            else if (e.Button == 1) Send(new UA.MiddleMouseDown(p), e);
            else if (e.Button == 2) Send(new UA.RightMouseDown(p), e);
        }

        private void OnMouseUp(MouseEventArgs e)
        {
            Pixel p = new Pixel((float)e.OffsetX, (float)e.OffsetY);
            if (e.Button == 0) Send(new UA.LeftMouseUp(p), e);
            else if (e.Button == 1) Send(new UA.MiddleMouseUp(p), e);
            else if (e.Button == 2) Send(new UA.RightMouseUp(p), e);
        }

        private void OnMouseMove(MouseEventArgs e)
        {
            Send(new UA.MouseMove(new Pixel((float)e.OffsetX, (float)e.OffsetY)), e);
        }

        // a mouse action with the modifiers its event says are held (Shift pressed before the view had the focus)
        private void Send(IUserAction action, MouseEventArgs e)
        {
            host.Send(action, e.ShiftKey, e.CtrlKey || e.MetaKey, e.AltKey);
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

        #region Touch

        // what one or two fingers are doing; mouse pointers keep using the mouse events above
        private enum TouchMode { None, Pending, Left, Rotate, Pan, Pinch, Done }

        private readonly Dictionary<long, Pixel> touches = new Dictionary<long, Pixel>();
        private TouchMode touchMode;
        private Pixel touchStart, touchLast;
        private DateTime touchStartTime;
        private bool revealOnly;            // a tap on a hidden player bar only shows it
        private float pinchDistance;        // distance at the last zoom step
        private Pixel pinchStart, pinchLast;
        private bool pinchPanning;
        private DateTime pinchTime;
        private bool pinchZoomed;

        private const float TouchSlop = 8;       // pixels a finger may move and still tap
        private const double LongPress = 0.5;    // seconds

        private static Pixel PointerPixel(PointerEventArgs e) { return new Pixel((float)e.OffsetX, (float)e.OffsetY); }

        private static bool IsTouch(PointerEventArgs e) { return e.PointerType == "touch" || e.PointerType == "pen"; }

        private void OnPointerDown(PointerEventArgs e)
        {
            if (!TouchGestures || !IsTouch(e)) return;
            if (menu != null) { CloseMenu(); touchMode = TouchMode.Done; return; }
            Pixel p = PointerPixel(e);
            touches[e.PointerId] = p;

            if (touches.Count == 1)
            {
                touchStart = touchLast = p;
                touchStartTime = DateTime.UtcNow;
                revealOnly = false;
                if (OnControl(p, out revealOnly))
                {
                    touchMode = TouchMode.Left;   // the player's bar, a button: the finger is the left button
                    host.Send(new UA.MouseMove(p));
                    host.Send(new UA.LeftMouseDown(p));
                }
                else touchMode = TouchMode.Pending;   // a tap, a long press or a drag: decided by what follows
                return;
            }

            if (touches.Count == 2)
            {
                EndSingle(touchLast);
                touchMode = TouchMode.Pinch;
                Pixel a, b2;
                TwoFingers(out a, out b2);
                pinchStart = pinchLast = Mid(a, b2);
                pinchDistance = Math.Max(1, Distance(a, b2));
                pinchPanning = false;
                pinchZoomed = false;
                pinchTime = DateTime.UtcNow;
            }
        }

        private void OnPointerMove(PointerEventArgs e)
        {
            if (!TouchGestures || !IsTouch(e) || !touches.ContainsKey(e.PointerId)) return;
            Pixel p = PointerPixel(e);
            touches[e.PointerId] = p;

            switch (touchMode)
            {
                case TouchMode.Pending:
                    if (Distance(p, touchStart) <= TouchSlop) return;
                    host.Send(new UA.MouseMove(touchStart));
                    if (TakesLeftDrag(touchStart)) touchMode = TouchMode.Left;
                    else
                    {
                        // a drag of the view: rotate a 3D axes (unless its rotation is unbound), pan the others, as the
                        // right and middle buttons do
                        Axes axes = host.Figure.AxesAt(touchStart);
                        touchMode = axes is IRotatable && RotateBound() ? TouchMode.Rotate : TouchMode.Pan;
                        if (touchMode == TouchMode.Rotate) host.Send(new UA.RightMouseDown(touchStart));
                        else host.Send(new UA.MiddleMouseDown(touchStart));
                    }
                    host.Send(new UA.MouseMove(p));
                    break;
                case TouchMode.Left:
                case TouchMode.Rotate:
                case TouchMode.Pan:
                    host.Send(new UA.MouseMove(p));
                    break;
                case TouchMode.Pinch:
                    if (touches.Count < 2) return;
                    Pixel a, b2;
                    TwoFingers(out a, out b2);
                    Pixel mid = Mid(a, b2);
                    float d = Math.Max(1, Distance(a, b2));
                    // two fingers moving together pan (the middle button); started late so a pure pinch is no click
                    if (!pinchPanning && Distance(mid, pinchStart) > TouchSlop)
                    {
                        pinchPanning = true;
                        host.Send(new UA.MouseMove(pinchStart));
                        host.Send(new UA.MiddleMouseDown(pinchStart));
                    }
                    if (pinchPanning) host.Send(new UA.MouseMove(mid));
                    // spreading or closing them zooms at their middle, one wheel notch at a time
                    double step = Math.Max(1.01, host.Input.WheelZoomFactor);
                    while (d / pinchDistance > step) { host.Send(new UA.MouseWheelUp(mid)); pinchDistance *= (float)step; pinchZoomed = true; }
                    while (pinchDistance / d > step) { host.Send(new UA.MouseWheelDown(mid)); pinchDistance /= (float)step; pinchZoomed = true; }
                    pinchLast = mid;
                    break;
            }
            touchLast = p;
        }

        private void OnPointerUp(PointerEventArgs e)
        {
            if (!TouchGestures || !IsTouch(e) || !touches.ContainsKey(e.PointerId)) return;
            Pixel p = PointerPixel(e);
            touches.Remove(e.PointerId);

            if (touchMode == TouchMode.Pinch)
            {
                if (touches.Count > 0) return;   // wait for the last finger
                if (pinchPanning) host.Send(new UA.MiddleMouseUp(pinchLast));
                else if (!pinchZoomed && (DateTime.UtcNow - pinchTime).TotalSeconds < 0.3)
                {
                    // a two-finger tap: the middle click (autoscale)
                    host.Send(new UA.MouseMove(pinchStart));
                    host.Send(new UA.MiddleMouseDown(pinchStart));
                    host.Send(new UA.MiddleMouseUp(pinchStart));
                }
                touchMode = TouchMode.None;
                return;
            }

            if (touches.Count > 0) return;
            if (touchMode == TouchMode.Pending)
            {
                host.Send(new UA.MouseMove(touchStart));   // shows the player's bar, hovers what is under the finger
                if (!revealOnly)
                {
                    host.Send(new UA.LeftMouseDown(touchStart));
                    host.Send(new UA.LeftMouseUp(touchStart));
                }
            }
            else EndSingle(p);
            touchMode = TouchMode.None;
        }

        /// <summary>
        /// Presses the left button where a finger starts to drag, and keeps it when something takes it: a response or an
        /// element (moving an object, a vertex, a slider) or a draggable item under the finger (DragItem). Otherwise
        /// the press is undone, and the finger moves the view.
        /// </summary>
        private bool TakesLeftDrag(Pixel start)
        {
            host.Send(new UA.LeftMouseDown(start));
            lock (host.Sync)
            {
                UserInputProcessor input = host.Input;
                if (input.IsHeld) return true;
                Axes axes = host.Figure.AxesAt(start);
                bool dragItem = false;
                foreach (Gesture g in input.Bindings.GesturesFor(FigureIntent.DragItem))
                    if (g.Equals(Gesture.Drag(MouseButton.Left))) dragItem = true;
                if (dragItem && axes != null && axes.HitTest(start, HitTestPurpose.Drag) != null) return true;
                input.Reset();   // nobody wanted the press: forget it (no click, no rectangle)
                return false;
            }
        }

        // the right drag still rotates (a recipe can unbind it, e.g. to lock the view of a map)
        private bool RotateBound()
        {
            lock (host.Sync)
                foreach (Gesture g in host.Input.Bindings.GesturesFor(FigureIntent.Rotate))
                    if (g.Equals(Gesture.Drag(MouseButton.Right))) return true;
            return false;
        }

        /// <summary>Releases the button the single finger was holding.</summary>
        private void EndSingle(Pixel p)
        {
            switch (touchMode)
            {
                case TouchMode.Left: host.Send(new UA.LeftMouseUp(p)); break;
                case TouchMode.Rotate: host.Send(new UA.RightMouseUp(p)); break;
                case TouchMode.Pan: host.Send(new UA.MiddleMouseUp(p)); break;
            }
            touchMode = TouchMode.None;
        }

        /// <summary>A finger held still: the right click (the context menu).</summary>
        private void CheckLongPress()
        {
            if (touchMode != TouchMode.Pending || touches.Count != 1) return;
            if ((DateTime.UtcNow - touchStartTime).TotalSeconds < LongPress) return;
            touchMode = TouchMode.Done;
            host.Send(new UA.MouseMove(touchStart));
            host.Send(new UA.RightMouseDown(touchStart));
            host.Send(new UA.RightMouseUp(touchStart));
            if (module != null) { var task = module.InvokeVoidAsync("vibrate", 15); }
            if (shouldRender) StateHasChanged();   // the menu is part of the component
        }

        /// <summary>
        /// True when the finger is on something that takes clicks and drags itself: a player's control bar or menu,
        /// a button. A hidden player bar under the finger is only revealed by a tap (<paramref name="reveal"/>).
        /// </summary>
        private bool OnControl(Pixel p, out bool reveal)
        {
            reveal = false;
            FigureElement element = host.Figure.ElementAt(p);
            var player = element as PlayerOverlay;
            if (player != null)
            {
                if (!player.IsBarShown && player.Player.IsPlaying)
                {
                    reveal = true;
                    return false;
                }
                PlayerElement part = player.ElementAt(new Pixel(p.X - player.LastRect.Left, p.Y - player.LastRect.Top));
                return part != PlayerElement.Scene;
            }
            return element is IInputElement;
        }

        private void TwoFingers(out Pixel a, out Pixel b)
        {
            a = b = new Pixel();
            int i = 0;
            foreach (Pixel t in touches.Values)
            {
                if (i == 0) a = t; else if (i == 1) b = t;
                i++;
            }
        }

        private static Pixel Mid(Pixel a, Pixel b) { return new Pixel((a.X + b.X) / 2, (a.Y + b.Y) / 2); }

        private static float Distance(Pixel a, Pixel b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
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
            await DownloadFileAsync(path, fileName, mime);
        }

        // hands the file to the browser as a Blob (a data: URL of a few megabytes fails on phones)
        private async Task DownloadFileAsync(string path, string fileName, string mime)
        {
            using (var stream = File.OpenRead(path))
            using (var data = new DotNetStreamReference(stream))
                await module.InvokeVoidAsync("download", fileName, mime, data);
            File.Delete(path);
        }

        /// <summary>Stops the running animation export, if any (Escape or a click on its progress does it too): nothing is downloaded.</summary>
        public void CancelExport() { host.CancelExport(); }

        /// <summary>
        /// Exports the animation of <paramref name="overlay"/>'s player and downloads it: an MP4 encoded by the browser
        /// (WebCodecs: H.264, or VP9 where there is no H.264 encoder) unless <see cref="ExportGif"/> is set or the browser
        /// cannot, otherwise a GIF. <paramref name="fileName"/> (null: "animation") gets the extension of the format.
        /// The frames are drawn at the component's size, at most <see cref="VideoMaxSize"/> × <see cref="VideoMaxFrameRate"/>
        /// for a video and <see cref="GifMaxSize"/> × <see cref="GifMaxFrameRate"/> for a GIF, with WebGL2 when the
        /// view uses it; the browser has one thread, so the page shows the progress and stays alive meanwhile.
        /// </summary>
        public async Task ExportAnimationAsync(PlayerOverlay overlay, string fileName)
        {
            if (module == null || overlay == null || host.IsExporting) return;
            string name = Path.GetFileNameWithoutExtension(string.IsNullOrEmpty(fileName) ? "animation" : fileName);
            IJSInProcessObjectReference encoder = null;
            try
            {
                shouldRender = true;
                StateHasChanged();
                // a video when the browser can encode one at this size
                if (!ExportGif)
                {
                    int w, h;
                    double fps = Math.Max(1, Math.Min(overlay.Player.FrameRate, VideoMaxFrameRate));
                    ExportSize(VideoMaxSize, true, out w, out h);
                    if (videoModule == null)
                        videoModule = await JS.InvokeAsync<IJSInProcessObjectReference>("import", "./_content/AtlasPlot.Blazor/atlasplot-video.js");
                    if (await videoModule.InvokeAsync<bool>("supported", w, h, fps))
                    {
                        encoder = await videoModule.InvokeAsync<IJSInProcessObjectReference>("start", w, h, fps);
                        IJSInProcessObjectReference started = encoder;
                        await host.ExportAsync(overlay, Path.Combine(Path.GetTempPath(), "atlasplot-export.mp4"), w, h,
                            a => { var task = InvokeAsync(a); }, fps, (ww, hh, f) => new WebCodecsWriter(started, ww, hh, f));
                        double bytes = await encoder.InvokeAsync<double>("finish", name + ".mp4");
                        LastExport = Describe("MP4", (long)bytes);
                        Console.WriteLine("AtlasPlot: exported " + LastExport);
                        return;
                    }
                }
                {
                    int w, h;
                    ExportSize(GifMaxSize, false, out w, out h);
                    string path = Path.Combine(Path.GetTempPath(), "atlasplot-export.gif");
                    await host.ExportAsync(overlay, path, w, h, a => { var task = InvokeAsync(a); }, GifMaxFrameRate);
                    long bytes = new FileInfo(path).Length;
                    await DownloadFileAsync(path, name + ".gif", "image/gif");
                    LastExport = Describe("GIF", bytes);
                    Console.WriteLine("AtlasPlot: exported " + LastExport);
                }
            }
            catch (OperationCanceledException)
            {
                LastExport = "cancelled";
                if (encoder != null) { try { encoder.InvokeVoid("cancel"); } catch (JSException) { } }
            }
            catch (Exception ex)
            {
                Console.WriteLine("AtlasPlot: export failed: " + ex);
                LastRenderError = ex;
                LastExport = "failed: " + ex.Message;
                if (encoder != null) { try { encoder.InvokeVoid("cancel"); } catch (JSException) { } }
            }
            finally
            {
                if (encoder != null) await encoder.DisposeAsync();
                shouldRender = true;
                StateHasChanged();
                EventHandler handler = ExportFinished;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        private IJSInProcessObjectReference videoModule;

        // the component's size, fitted in maxSize pixels on the longer side (even numbers for a video)
        private void ExportSize(int maxSize, bool even, out int w, out int h)
        {
            w = Math.Max(2, width);
            h = Math.Max(2, height);
            double fit = Math.Min(1, Math.Max(16, maxSize) / (double)Math.Max(w, h));
            w = Math.Max(2, (int)(w * fit));
            h = Math.Max(2, (int)(h * fit));
            if (even) { w &= ~1; h &= ~1; }
        }

        private string Describe(string format, long bytes)
        {
            ExportStats stats = host.LastExportStats;
            if (stats == null) return format;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}, {1}, {2}×{3}, {4} frames at {5:0.#} fps, {6:0.0} s, {7:0} KB",
                format, stats.Encoder, stats.Width, stats.Height, stats.Frames, stats.FrameRate, stats.TotalMs / 1000, bytes / 1024.0);
        }

        /// <summary>Exports animations as GIF even when the browser can encode a video (false).</summary>
        [Parameter]
        public bool ExportGif { get; set; }

        /// <summary>The longest side of an exported video, in pixels (1280).</summary>
        [Parameter]
        public int VideoMaxSize { get; set; } = 1280;

        /// <summary>The most frames a second of an exported video (30).</summary>
        [Parameter]
        public double VideoMaxFrameRate { get; set; } = 30;

        /// <summary>The longest side of an exported GIF, in pixels (640): the GIF is encoded in .NET, on the page's one thread.</summary>
        [Parameter]
        public int GifMaxSize { get; set; } = 640;

        /// <summary>The most frames a second of an exported GIF (15).</summary>
        [Parameter]
        public double GifMaxFrameRate { get; set; } = 15;

        /// <summary>
        /// What the last export made: the format, encoder and renderer, size, frames, seconds and file size, or why it
        /// failed; null before the first.
        /// </summary>
        public string LastExport { get; private set; }

        /// <summary>Raised when an export has finished, downloaded or failed (<see cref="LastExport"/>).</summary>
        public event EventHandler ExportFinished;

        /// <summary>Shows the component on the whole screen, or leaves (the browser's Escape also leaves).</summary>
        public async Task ToggleFullscreenAsync()
        {
            if (module == null) return;
            bool on = await module.InvokeAsync<bool>("toggleFullscreen", element);
            IsFullscreen = on;
            host.SetFullscreen(on);
        }

        /// <summary>True while the component fills the screen (<see cref="ToggleFullscreenAsync"/>).</summary>
        public bool IsFullscreen { get; private set; }

        #endregion
    }
}
