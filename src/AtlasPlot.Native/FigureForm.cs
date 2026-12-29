using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AtlasPlot.Animations;
using AtlasPlot.Interactivity;
using AtlasPlot.OpenGL;
using AtlasPlot.Skia;
using AtlasPlot.Controls;
using SkiaSharp;
using UA = AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Native
{
    /// <summary>
    /// A native window (<see cref="NativeForm"/>, Win32 alone, no Windows Forms) showing a <see cref="AtlasPlot.Figure"/>,
    /// drawn as the Windows Forms control (FigureControl) draws it: with OpenGL (a WGL context of its own, OpenGL 3.3) where the
    /// machine has it, the 3D axes on the GPU, else with Skia (<see cref="NativeRendering"/>). Interactive as that
    /// control (the mouse, the wheel and the keyboard go to the figure, its cursors show), with the figure's own context
    /// menu (Save image…, Copy image), animation players that play, export (on the GPU with OpenGL) with a progress over
    /// the frozen frame and go fullscreen, and text fields edited in Windows' RichEdit control over them
    /// (<see cref="NativeTextEditing"/>).
    /// The window has Windows' shadow (<see cref="Shadow"/>) and a 1-pixel border (<see cref="BorderColor"/>; rounded
    /// corners on Windows 11), and where the figure's background is translucent the screen shows through it.
    /// Its title bar is a <see cref="TitleBar"/> drawn in the figure (<see cref="TitleBar"/>, in the figure's style),
    /// with Windows still resizing, snapping and minimizing the window; <see cref="UseNativeTitleBar"/> gives it Windows'
    /// own bar instead. On a scaled screen the figure is laid out at 100%
    /// and drawn at the screen's resolution (<see cref="NativeForm.DpiScale"/>), sharp and as large as the rest of
    /// Windows, following the window from one screen to another. Fingers on a touch screen become the figure's mouse
    /// gestures (a tap clicks, a long press opens the menu, a drag rotates or pans, a pinch zooms); a pen is the mouse;
    /// the mouse's side buttons are the keys BrowserBack and BrowserForward.
    /// <code>
    /// [STAThread] static void Main()
    /// {
    ///     var form = new FigureForm("Sine");
    ///     form.Figure.AddAxes2D().Plot.Add.Signal(Generate.Sin(100));
    ///     NativeApplication.Run(form);
    /// }
    /// </code>
    /// </summary>
    public partial class FigureForm : NativeForm, IFigureWindow
    {
        private const int TimerId = 1, ResizeBorder = 6;
        private const int VK_LBUTTON = 0x01, VK_RBUTTON = 0x02, VK_MBUTTON = 0x04;
        private readonly FigureHost host;
        private readonly SkiaFrameCache frameCache = new SkiaFrameCache();
        private IntPtr pixels;
        private int pixelWidth, pixelHeight;
        private SKImage frozen;               // the last frame, shown while an export runs
        private SKRect progressRect;          // the export's progress, a click on it cancels
        private IntPtr cursor;
        private bool trackingLeave;
        private char highSurrogate;
        private TitleBar titleBar;
        private bool fullscreen;
        private IntPtr savedStyle;
        private Win32.WINDOWPLACEMENT savedPlacement;
        private WglSurface gl;
        private IntPtr glWindow;              // the child window OpenGL draws in, over the inside (see StartOpenGL)
        private readonly Win32.WndProc glWindowProc;
        private readonly NativeAccessible accessible;
        private GlFigureRenderer glRenderer;
        private NativeTextEditor editor;
        private TouchGestures touch;
        private int wheelDelta;   // a high-precision wheel's part of a notch, kept for the next message
        private float scale = 1;  // the screen's pixels per figure pixel (DpiScale)
        private float drawScale = 1;  // the pixels per figure pixel drawn by Skia (at most MaxLayerScale), stretched to the screen's
        private bool vsync;
        private bool shadow = true;
        private ScottPlot.Color borderColor = new ScottPlot.Color(0, 0, 0, 70);
        private WindowBorder border;
        private bool glass;           // a layered window: the figure's translucent background shows the screen
        private bool layeredPaintPosted;
        private IntPtr layeredDc, layeredBitmap, layeredBits, layeredOld;
        private int layeredWidth, layeredHeight;
        private const uint WM_LAYERED_PAINT = Win32.WM_APP + 2;
        private bool wantsBorder;     // the figure draws the window's border (Windows does not)
        private bool allowFileDrop;

        /// <summary>
        /// A window showing <paramref name="figure"/> (a new empty one when null), drawn as <paramref name="rendering"/>
        /// says, hidden until <see cref="NativeForm.Show"/>.
        /// </summary>
        public FigureForm(string text = "AtlasPlot", int width = 900, int height = 650, Figure figure = null, NativeRendering rendering = NativeRendering.Auto)
            : base(text, width, height)
        {
            Rendering = rendering;
            glWindowProc = GlWindowProc;
            scale = DpiScale;
            touch = new TouchGestures(host);
            host = new FigureHost(figure ?? new Figure());
            cursor = Win32.LoadCursor(IntPtr.Zero, new IntPtr(32512));
            host.RedrawRequested += (s, e) => RequestPaint();
            host.CursorChanged += (s, c) => SetFigureCursor(c);
            host.ContextMenuShowing += (s, e) => { if (ShowContextMenu) ShowMenu(e); };
            host.ExportRequested += (s, overlay) => ExportAnimationWithDialog(overlay);
            host.ExportProgressChanged += (s, e) => RequestPaint();
            host.FullscreenRequested += (s, overlay) => ToggleFullscreen();
            // (no editor over a translucent window: Windows does not show the child windows of a layered window)
            host.TextEditStarted += (s, session) => { if (NativeTextEditing && !glass) BeginEdit(session); };
            host.SetClipboard(copied => NativeDialogs.SetClipboardText(this, copied), received => received(NativeDialogs.GetClipboardText(this)));
            host.RedrawRequested += (s, e) => { if (editor != null) editor.Place(); };
            host.ExportRenderer = CreateGlExportRenderer;
            host.Window = this;
            accessible = new NativeAccessible(Handle, host, () => scale);
            host.MenuItems.Add(new MenuItem(Localization.Get("Save image…"), SaveImageWithDialog));
            host.MenuItems.Add(new MenuItem(Localization.Get("Copy image"), CopyImage));
            host.SetSize(Math.Max(1, ClientWidth / scale), Math.Max(1, ClientHeight / scale));
            Win32.SetTimer(Handle, new IntPtr(TimerId), 15, IntPtr.Zero);   // animations, the caret, hover effects
            UseFigureTitleBar();   // the figure's own title bar, in the figure's style (UseNativeTitleBar for Windows')
            // OpenGL last, once the frame is settled: its buffers take the size of the inside as it is now
            if (rendering != NativeRendering.Skia) StartOpenGL();
            ApplyFrameStyle();
            StartOleDragDrop();   // drags from other programs reach the figure, and the figure's go to them
        }

        /// <summary>The figure shown; replace it to show another.</summary>
        public Figure Figure
        {
            get { return host.Figure; }
            set
            {
                // the title bar goes with the window to the new figure
                if (titleBar != null && titleBar.Figure != null && titleBar.Figure != value) titleBar.Figure.Remove(titleBar);
                host.Figure = value;
                if (titleBar != null && value != null && titleBar.Figure == null) value.Add(titleBar, DockPlacement.Top);
                ApplyFrameStyle();
                Invalidate();
            }
        }

        /// <summary>The items added to every context menu (Save image…, Copy image; add your own).</summary>
        public System.Collections.Generic.List<MenuItem> MenuItems { get { return host.MenuItems; } }

        /// <summary>False to show no context menu on a right click.</summary>
        public bool ShowContextMenu { get; set; } = true;

        /// <summary>How it was asked to draw.</summary>
        public NativeRendering Rendering { get; private set; }

        /// <summary>How the figure is drawn: "OpenGL" with the version and the GPU, or "Skia".</summary>
        public string RendererInfo { get; private set; } = "Skia";

        /// <summary>True while it draws with OpenGL.</summary>
        public bool IsOpenGL { get { return gl != null; } }

        /// <summary>Why OpenGL was given up for Skia, or null.</summary>
        public string FallbackReason { get; private set; }

        /// <summary>
        /// True (the default) to edit the figure's text fields in Windows' RichEdit control over them (undo, word
        /// selection, the clipboard, input methods); false to let the fields edit themselves.
        /// </summary>
        public bool NativeTextEditing { get; set; } = true;

        /// <summary>The frames drawn so far.</summary>
        public long FrameCount { get; private set; }

        /// <summary>Where the window's time goes (sizes, paints, preparing, drawing and showing frames), since its Reset.</summary>
        public NativeFrameStats Stats { get; } = new NativeFrameStats();

        /// <summary>How long the last frame took to draw, in milliseconds (to see what a figure costs on this machine).</summary>
        public double LastFrameMilliseconds { get; private set; }

        /// <summary>The exception of the last frame that failed, or null after a good one.</summary>
        public Exception LastRenderError { get; private set; }

        /// <summary>Schedules a repaint (call it after changing the figure).</summary>
        public void Redraw() { host.RequestRedraw(); }

        /// <summary>
        /// The most pixels per figure pixel drawn on the CPU (default 2): the Skia layers with OpenGL, everything with
        /// Skia. On a 4K screen at 250% or 300% the figure is drawn at twice its size and stretched, which keeps the
        /// frames fast; the 3D axes on the GPU always have the screen's full resolution. 0 or less: no limit.
        /// </summary>
        public float MaxLayerScale { get; set; } = 2;

        /// <summary>
        /// The pixels per figure pixel drawn on the CPU while the user drags a border, softer for that moment and sharp
        /// again when the border is let go (0.5 for half); 0 (the default): always sharp.
        /// </summary>
        public float ResizeScale { get; set; }

        private float CpuScale
        {
            get
            {
                float s = MaxLayerScale > 0 ? Math.Min(scale, MaxLayerScale) : scale;
                return IsSizing && ResizeScale > 0 ? Math.Min(s, ResizeScale * scale) : s;
            }
        }

        private readonly System.Diagnostics.Stopwatch sizingClock = System.Diagnostics.Stopwatch.StartNew();
        private readonly System.Diagnostics.Stopwatch frameClock = new System.Diagnostics.Stopwatch();

        /// <summary>
        /// True to show each frame at the screen's refresh (no tearing in animations, at most its rate), with OpenGL;
        /// false (the default) to show it at once. Skia frames are copied to the window, which does not tear.
        /// </summary>
        public bool VSync
        {
            get { return vsync; }
            set
            {
                vsync = value;
                if (gl != null) { gl.MakeCurrent(); gl.SetVSync(value); }
            }
        }

        /// <summary>
        /// True (the default) for the shadow Windows draws around a window, which a window with the figure's title bar
        /// (that has no frame of its own) gets back from the desktop compositor.
        /// </summary>
        public bool Shadow
        {
            get { return shadow; }
            set { shadow = value; ApplyFrameStyle(); }
        }

        /// <summary>
        /// The color of the 1-pixel border around a window with the figure's title bar (translucent black by default):
        /// drawn by Windows 11 around its rounded corners, by the figure on Windows 10. Transparent for none.
        /// </summary>
        public ScottPlot.Color BorderColor
        {
            get { return borderColor; }
            set { borderColor = value; ApplyFrameStyle(); }
        }

        /// <summary>
        /// True while the figure's background is translucent (<see cref="Figure.Background"/> with alpha below 255) and
        /// the window has the figure's title bar: then it is a layered window, see-through where the figure is, the screen
        /// behind showing through (and the mouse going through where nothing at all is drawn). Meanwhile it draws with
        /// Skia, has no shadow, and its text fields edit themselves (Windows shows no child window over a layered one).
        /// </summary>
        public bool IsTranslucent { get { return glass; } }

        /// <summary>True to take files dragged from the Explorer and dropped on the window (<see cref="FilesDropped"/>).</summary>
        public bool AllowFileDrop
        {
            get { return allowFileDrop; }
            set
            {
                allowFileDrop = value;
                if (Handle != IntPtr.Zero) Win32.DragAcceptFiles(Handle, value);
            }
        }

        /// <summary>Raised when files are dropped on the window (with <see cref="AllowFileDrop"/>): their paths and where.</summary>
        public event EventHandler<NativeFilesEventArgs> FilesDropped;

        /// <summary>
        /// Raised on Ctrl+V when no text field is being edited, with what the clipboard holds: text, an image or files.
        /// The figure gets the keys as well.
        /// </summary>
        public event EventHandler<NativePasteEventArgs> Pasted;

        #region Drawing

        /// <inheritdoc/>
        protected override void OnResize()
        {
            if (host == null) return;   // still being made
            Stats.Sizes++;
            long layoutStart = System.Diagnostics.Stopwatch.GetTimestamp();
            int w = ClientWidth, h = ClientHeight;
            if (w > 0 && h > 0) host.SetSize(w / scale, h / scale);
            if (glWindow != IntPtr.Zero && w > 0 && h > 0)
                Win32.SetWindowPos(glWindow, IntPtr.Zero, 0, 0, w, h, Win32.SWP_NOMOVE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
            Stats.ResizeMs += NativeFrameStats.Ms(layoutStart);
            if (editor != null) editor.Place();
            RequestPaint();
            // while the user drags a border, Windows paints only when no mouse move waits, which is rarely: paint each
            // size now, or the window looks frozen until the mouse stops
            // (about 60 times a second at most: a size skipped is painted with the next, or when the mouse rests)
            if (IsSizing && Handle != IntPtr.Zero && sizingClock.ElapsedMilliseconds >= 15)
            {
                sizingClock.Restart();
                Win32.UpdateWindow(Handle);
                if (glWindow != IntPtr.Zero) Win32.UpdateWindow(glWindow);
            }
        }

        /// <inheritdoc/>
        protected override void OnDpiChanged()
        {
            if (host == null) return;
            scale = DpiScale;
            OnResize();
            host.RequestRedraw();
        }

        // the figure's size: the window's at 100% scale
        private int FigureWidth { get { return Math.Max(1, (int)Math.Round(ClientWidth / scale)); } }

        private int FigureHeight { get { return Math.Max(1, (int)Math.Round(ClientHeight / scale)); } }

        private void Paint()
        {
            Stats.Paints++;
            Win32.PAINTSTRUCT ps;
            IntPtr hdc = Win32.BeginPaint(Handle, out ps);
            try
            {
                int w = ClientWidth, h = ClientHeight;
                if (w <= 0 || h <= 0) return;
                if (!host.IsExporting && frozen != null) { frozen.Dispose(); frozen = null; }
                if (WantsGlass() != glass) { ApplyFrameStyle(); if (glass) return; }   // a translucent background: the screen shows through
                if (glass) return;   // a layered window paints through UpdateLayeredWindow
                bool openGL = gl != null && !host.IsExporting;
                ShowGlWindow(openGL);
                if (openGL) return;   // the OpenGL child covers the inside and paints itself
                if (host.IsExporting && pixels != IntPtr.Zero) DrawExportProgress(pixelWidth, pixelHeight);
                else Render(w, h);
                var header = new Win32.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER)), biWidth = pixelWidth, biHeight = -pixelHeight,   // rows top-down
                    biPlanes = 1, biBitCount = 32,
                };
                long present = System.Diagnostics.Stopwatch.GetTimestamp();
                if (pixelWidth == w && pixelHeight == h)
                    Win32.SetDIBitsToDevice(hdc, 0, 0, (uint)pixelWidth, (uint)pixelHeight, 0, 0, 0, (uint)pixelHeight, pixels, ref header, 0);
                else
                {
                    // drawn smaller than the screen (MaxLayerScale): stretched, smoothly
                    Win32.SetStretchBltMode(hdc, 4);   // HALFTONE
                    Win32.SetBrushOrgEx(hdc, 0, 0, IntPtr.Zero);
                    Win32.StretchDIBits(hdc, 0, 0, w, h, 0, 0, pixelWidth, pixelHeight, pixels, ref header, 0, 0x00CC0020);   // SRCCOPY
                }
                Stats.PresentMs += NativeFrameStats.Ms(present);
            }
            catch (Exception ex)
            {
                LastRenderError = ex;
                System.Diagnostics.Trace.WriteLine("AtlasPlot: frame failed: " + ex);
            }
            finally { Win32.EndPaint(Handle, ref ps); }
        }

        private void StartOpenGL()
        {
            try
            {
                // OpenGL draws in a child window over the inside, not in this one: a window whose pixel format OpenGL has
                // set can never become layered (see-through) again, and the child can be hidden while this one is
                glWindow = CreateChildWindow(Handle, ClientWidth, ClientHeight, glWindowProc);
                gl = WglSurface.Create(glWindow);
                gl.SetVSync(vsync);
                if (!GL.IsLoaded) GL.Load(WglSurface.GetProcAddress);
                string version = GL.GetString(0x1F02) ?? "";
                int major, minor;
                string[] parts = version.Split(' ')[0].Split('.');
                if (parts.Length < 2 || !int.TryParse(parts[0], out major) || !int.TryParse(parts[1], out minor) || major < 3 || (major == 3 && minor < 3))
                    throw new NotSupportedException("OpenGL 3.3 is needed, the driver has " + version);
                glRenderer = new GlFigureRenderer(WglSurface.GetProcAddress);
                RendererInfo = "OpenGL " + version + ", " + GL.GetString(0x1F01);
            }
            catch (Exception ex) { FallBackToSkia(ex); }
        }

        private void FallBackToSkia(Exception reason)
        {
            LastRenderError = reason;
            FallbackReason = reason.Message;
            System.Diagnostics.Trace.WriteLine("AtlasPlot: OpenGL unavailable, drawing with Skia: " + reason.Message);
            if (glRenderer != null) { try { gl.MakeCurrent(); glRenderer.Dispose(); } catch (Exception) { } }
            glRenderer = null;
            if (gl != null) gl.Dispose();
            gl = null;
            if (glWindow != IntPtr.Zero) { Win32.DestroyWindow(glWindow); glWindow = IntPtr.Zero; }
            RendererInfo = "Skia";
        }

        // the OpenGL child: it paints the figure, and the mouse goes through it to this window
        private IntPtr GlWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Win32.WM_NCHITTEST:
                    return new IntPtr(-1);   // HTTRANSPARENT: the parent takes the input
                case Win32.WM_ERASEBKGND:
                    return new IntPtr(1);
                case Win32.WM_PAINT:
                    Stats.Paints++;
                    Win32.PAINTSTRUCT ps;
                    Win32.BeginPaint(hWnd, out ps);
                    try { if (gl != null && !host.IsExporting && !glass) PaintOpenGL(ClientWidth, ClientHeight); }
                    finally { Win32.EndPaint(hWnd, ref ps); }
                    return IntPtr.Zero;
            }
            return Win32.DefWindowProc(hWnd, msg, wParam, lParam);
        }

        // the OpenGL child shows while it draws: hidden while exporting (this window shows the frozen frame) or see-through
        private void ShowGlWindow(bool on)
        {
            if (glWindow == IntPtr.Zero || Win32.IsWindowVisible(glWindow) == on) return;
            Win32.ShowWindow(glWindow, on ? Win32.SW_SHOW : Win32.SW_HIDE);
        }

        private void PaintOpenGL(int w, int h)
        {
            frameClock.Restart();
            try
            {
                gl.MakeCurrent();
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                host.PrepareFrame();
                Stats.PrepareMs += NativeFrameStats.Ms(t0);
                t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                glRenderer.PixelScale = scale;   // the 3D axes and the Skia layers at the screen's resolution
                glRenderer.LayerScale = CpuScale;
                glRenderer.Render(host, FigureWidth, FigureHeight, 0);
                Stats.DrawMs += NativeFrameStats.Ms(t0);
                t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                gl.SwapBuffers();
                Stats.PresentMs += NativeFrameStats.Ms(t0);
                Stats.Frames++;
                LastRenderError = null;
                FrameCount++;
            LastFrameMilliseconds = frameClock.Elapsed.TotalMilliseconds;
            Stats.AddFrame(LastFrameMilliseconds);
            }
            catch (Exception ex)
            {
                if (FrameCount == 0) { FallBackToSkia(ex); Invalidate(); return; }   // it never worked: Skia
                LastRenderError = ex;
                System.Diagnostics.Trace.WriteLine("AtlasPlot: frame failed: " + ex);
            }
        }

        // a video export draws its frames on the GPU when the window draws with OpenGL: on the export's thread, in the
        // window's context, which the window leaves alone meanwhile (it shows the frozen frame drawn by Skia)
        private IExportFrameRenderer CreateGlExportRenderer(Figure figure, int width, int height)
        {
            WglSurface surface = gl;
            if (surface == null || glRenderer == null) return null;   // Skia
            return new GlExportRenderer(figure, width, height, surface.MakeCurrent, surface.Release, WglSurface.GetProcAddress);
        }

        // the figure into the window's pixels, with Skia
        private void Render(int w, int h)
        {
            frameClock.Restart();
            // at the screen's resolution, or at MaxLayerScale and stretched
            drawScale = CpuScale;
            if (drawScale < scale)
            {
                w = Math.Max(1, (int)Math.Round(w * drawScale / scale));
                h = Math.Max(1, (int)Math.Round(h * drawScale / scale));
            }
            EnsurePixels(w, h);
            var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (SKSurface surface = SKSurface.Create(info, pixels, w * 4))
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                host.PrepareFrame();
                Stats.PrepareMs += NativeFrameStats.Ms(t0);
                t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                surface.Canvas.Scale(drawScale);   // laid out at 100%, drawn at the screen's resolution
                frameCache.Render(host, surface.Canvas, FigureWidth, FigureHeight, drawScale);   // a blinking caret alone redraws only the caret
                Stats.DrawMs += NativeFrameStats.Ms(t0);
                Stats.Frames++;
                surface.Canvas.Flush();
            }
            LastRenderError = null;
            FrameCount++;
            LastFrameMilliseconds = frameClock.Elapsed.TotalMilliseconds;
            Stats.AddFrame(LastFrameMilliseconds);
        }

        private void EnsurePixels(int w, int h)
        {
            if (pixels != IntPtr.Zero && w == pixelWidth && h == pixelHeight) return;
            if (pixels != IntPtr.Zero) Marshal.FreeHGlobal(pixels);
            pixels = Marshal.AllocHGlobal(w * h * 4);
            pixelWidth = w;
            pixelHeight = h;
        }

        // while exporting, the figure belongs to the export: the last frame stays, with the progress over it
        private void DrawExportProgress(int w, int h)
        {
            var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            if (frozen == null) frozen = SKImage.FromPixelCopy(info, pixels, w * 4);
            float scale = drawScale;   // the badge in the buffer's pixels
            using (SKSurface surface = SKSurface.Create(info, pixels, w * 4))
            using (var text = new SKPaint { Color = SKColors.White, IsAntialias = true, TextSize = 14 * scale, Typeface = SKTypeface.FromFamilyName("Segoe UI") })
            using (var back = new SKPaint { Color = new SKColor(0, 0, 0, 200), IsAntialias = true })
            {
                SKCanvas canvas = surface.Canvas;
                canvas.DrawImage(frozen, 0, 0);
                string label = host.ExportProgressText + "   (click to cancel)";
                float tw = text.MeasureText(label);
                float m = 16 * scale;
                progressRect = new SKRect(w / 2f - tw / 2 - m, h - m - 36 * scale, w / 2f + tw / 2 + m, h - m);
                canvas.DrawRoundRect(progressRect, 8 * scale, 8 * scale, back);
                canvas.DrawText(label, progressRect.MidX - tw / 2, progressRect.MidY + 5 * scale, text);
                canvas.Flush();
            }
        }

        #endregion

        #region Messages

        /// <inheritdoc/>
        protected override IntPtr WndProc(uint msg, IntPtr wParam, IntPtr lParam)
        {
            // the window's first messages come while NativeForm's constructor runs, before this form is made
            if (host == null) return base.WndProc(msg, wParam, lParam);
            switch (msg)
            {
                case Win32.WM_GETOBJECT:   // a screen reader asks what the window holds
                    IntPtr? answer = accessible == null ? null : accessible.Answer(wParam, lParam);
                    if (answer.HasValue) return answer.Value;
                    break;
                case Win32.WM_PAINT:
                    Paint();
                    return IntPtr.Zero;
                case WM_LAYERED_PAINT:
                    try { PaintLayered(); }
                    catch (Exception ex) { LastRenderError = ex; System.Diagnostics.Trace.WriteLine("AtlasPlot: frame failed: " + ex); }
                    return IntPtr.Zero;
                case Win32.WM_ERASEBKGND:
                    return new IntPtr(1);   // the frame covers everything
                case Win32.WM_TIMER:
                    if (wParam == new IntPtr(TimerId) && Visible && WindowState != NativeWindowState.Minimized)
                    {
                        host.Tick();
                        touch.Tick();             // a view still going after a swipe
                        touch.CheckLongPress();   // a finger held still: the context menu
                    }
                    return IntPtr.Zero;
                case Win32.WM_SETCURSOR:
                    if (Win32.LoWord(lParam) == Win32.HTCLIENT) { Win32.SetCursor(cursor); return new IntPtr(1); }
                    break;
                case Win32.WM_MOUSEMOVE:
                    TrackLeave();
                    Send(new UA.MouseMove(Point(lParam)), wParam);
                    return IntPtr.Zero;
                case Win32.WM_MOUSELEAVE:
                    trackingLeave = false;
                    Send(new UA.MouseLeave());
                    return IntPtr.Zero;
                case Win32.WM_LBUTTONDOWN:
                case Win32.WM_LBUTTONDBLCLK:   // the figure counts the clicks itself
                    Press();
                    if (host.IsExporting)
                    {
                        float k = drawScale / scale;   // the window's pixels to the buffer's
                        if (progressRect.Contains(Win32.LoWord(lParam) * k, Win32.HiWord(lParam) * k)) { host.CancelExport(); return IntPtr.Zero; }
                    }
                    Send(new UA.LeftMouseDown(Point(lParam)), wParam);
                    return IntPtr.Zero;
                case Win32.WM_RBUTTONDOWN:
                case Win32.WM_RBUTTONDBLCLK:
                    Press();
                    Send(new UA.RightMouseDown(Point(lParam)), wParam);
                    return IntPtr.Zero;
                case Win32.WM_MBUTTONDOWN:
                case Win32.WM_MBUTTONDBLCLK:
                    Press();
                    Send(new UA.MiddleMouseDown(Point(lParam)), wParam);
                    return IntPtr.Zero;
                case Win32.WM_LBUTTONUP:
                    Send(new UA.LeftMouseUp(Point(lParam)), wParam);
                    Release();
                    return IntPtr.Zero;
                case Win32.WM_RBUTTONUP:
                    Send(new UA.RightMouseUp(Point(lParam)), wParam);
                    Release();
                    return IntPtr.Zero;
                case Win32.WM_MBUTTONUP:
                    Send(new UA.MiddleMouseUp(Point(lParam)), wParam);
                    Release();
                    return IntPtr.Zero;
                case Win32.WM_MOUSEWHEEL:
                {
                    // the wheel's position is on the screen; a high-precision wheel or a touchpad sends parts of a
                    // notch (120), which add up to whole steps of the figure's zoom
                    Pixel at = ScreenPoint(lParam);
                    wheelDelta += Win32.HiWord(wParam);
                    while (Math.Abs(wheelDelta) >= 120)
                    {
                        bool up = wheelDelta > 0;
                        wheelDelta -= up ? 120 : -120;
                        Send(up ? (IUserAction)new UA.MouseWheelUp(at) : new UA.MouseWheelDown(at), new IntPtr(Win32.LoWord(wParam)));
                    }
                    return IntPtr.Zero;
                }
                case Win32.WM_XBUTTONDOWN:
                case Win32.WM_XBUTTONDBLCLK:
                case Win32.WM_XBUTTONUP:
                {
                    // the mouse's side buttons are the browser's back and forward keys
                    var key = new Key(Win32.HiWord(wParam) == 1 ? "BrowserBack" : "BrowserForward");
                    host.Send(msg == Win32.WM_XBUTTONUP ? (IUserAction)new UA.KeyUp(key) : new UA.KeyDown(key));
                    return new IntPtr(1);
                }
                case Win32.WM_POINTERDOWN:
                case Win32.WM_POINTERUPDATE:
                case Win32.WM_POINTERUP:
                case Win32.WM_POINTERCAPTURECHANGED:
                {
                    // fingers become the figure's gestures; a pen and the mouse go on as mouse messages
                    uint id = (uint)(Win32.LoWord(wParam) & 0xFFFF);
                    int type;
                    if (!IsTouch(id, out type)) break;
                    Pixel at = ScreenPoint(lParam);
                    if (msg == Win32.WM_POINTERDOWN) { Win32.SetFocus(Handle); touch.Down(id, at); }
                    else if (msg == Win32.WM_POINTERUPDATE) touch.Move(id, at);
                    else touch.Up(id, at);
                    return IntPtr.Zero;
                }
                case Win32.WM_KEYDOWN:
                case Win32.WM_SYSKEYDOWN:
                {
                    int vk = (int)wParam;
                    if (vk == Win32.VK_ESCAPE && fullscreen) { ToggleFullscreen(); return IntPtr.Zero; }
                    if (vk == 0x56 && msg == Win32.WM_KEYDOWN && Win32.GetKeyState(Win32.VK_CONTROL) < 0 && Win32.GetKeyState(Win32.VK_SHIFT) >= 0) Paste();   // Ctrl+V
                    Key key = ToKey(vk);
                    if (key != null) host.Send(new UA.KeyDown(key));
                    // Alt and F10 alone would open the window menu (and take the keyboard from the figure's key tips);
                    // the other system keys (Alt+F4) go on to Windows
                    if (msg == Win32.WM_SYSKEYDOWN && vk != Win32.VK_MENU && vk != Win32.VK_F10) break;
                    return IntPtr.Zero;
                }
                case Win32.WM_KEYUP:
                case Win32.WM_SYSKEYUP:
                {
                    int vk = (int)wParam;
                    Key key = ToKey(vk);
                    if (key != null) host.Send(new UA.KeyUp(key));
                    if (msg == Win32.WM_SYSKEYUP && vk != Win32.VK_MENU && vk != Win32.VK_F10) break;
                    return IntPtr.Zero;
                }
                case Win32.WM_CHAR:
                    Character((char)(long)wParam);
                    return IntPtr.Zero;
                case Win32.WM_DROPFILES:
                {
                    Win32.POINT p;
                    Win32.DragQueryPoint(wParam, out p);
                    string[] files = NativeDialogs.DroppedFiles(wParam);
                    Win32.DragFinish(wParam);
                    EventHandler<NativeFilesEventArgs> dropped = FilesDropped;
                    if (dropped != null && files != null) dropped(this, new NativeFilesEventArgs(files, new Pixel(p.x / scale, p.y / scale)));
                    return IntPtr.Zero;
                }
                case Win32.WM_SYSCHAR:
                    return IntPtr.Zero;   // no beep for Alt+letter: the figure's key tips use them
                case 0x0111:   // WM_COMMAND: the text editor's changes
                    if (editor != null && editor.Command(wParam, lParam)) return IntPtr.Zero;
                    break;
                case Win32.WM_KILLFOCUS:
                    host.Input.Reset();
                    break;
                case Win32.WM_NCCALCSIZE:
                    if (titleBar != null && wParam != IntPtr.Zero && !fullscreen)
                    {
                        // the whole window is the inside; maximized, Windows puts the frame off the screen: keep it out
                        if (Win32.IsZoomed(Handle))
                        {
                            var r = (Win32.RECT)Marshal.PtrToStructure(lParam, typeof(Win32.RECT));
                            int fx = Win32.GetSystemMetrics(Win32.SM_CXFRAME) + Win32.GetSystemMetrics(Win32.SM_CXPADDEDBORDER);
                            int fy = Win32.GetSystemMetrics(Win32.SM_CYFRAME) + Win32.GetSystemMetrics(Win32.SM_CXPADDEDBORDER);
                            r.left += fx; r.right -= fx; r.top += fy; r.bottom -= fy;
                            Marshal.StructureToPtr(r, lParam, false);
                        }
                        return IntPtr.Zero;
                    }
                    break;
                case Win32.WM_NCHITTEST:
                    if (titleBar != null && !fullscreen)
                    {
                        if (Win32.IsZoomed(Handle)) return new IntPtr(Win32.HTCLIENT);
                        Win32.RECT r;
                        Win32.GetWindowRect(Handle, out r);
                        int x = Win32.LoWord(lParam), y = Win32.HiWord(lParam);
                        int border = (int)Math.Round(ResizeBorder * scale);
                        bool left = x < r.left + border, right = x >= r.right - border;
                        bool top = y < r.top + border, bottom = y >= r.bottom - border;
                        if (top && left) return new IntPtr(13);
                        if (top && right) return new IntPtr(14);
                        if (bottom && left) return new IntPtr(16);
                        if (bottom && right) return new IntPtr(17);
                        if (left) return new IntPtr(10);
                        if (right) return new IntPtr(11);
                        if (top) return new IntPtr(12);
                        if (bottom) return new IntPtr(15);
                        return new IntPtr(Win32.HTCLIENT);   // the figure's title bar moves the window itself
                    }
                    break;
                case Win32.WM_SIZE:
                    host.RequestRedraw();   // the title bar's maximize button shows restore when maximized
                    if (border != null) ShowBorder(wantsBorder);   // hidden while maximized
                    break;
            }
            return base.WndProc(msg, wParam, lParam);
        }

        /// <inheritdoc/>
        protected override void OnTextChanged()
        {
            if (host == null) return;
            if (titleBar != null) { titleBar.Title = Text; host.RequestRedraw(); }
        }

        /// <inheritdoc/>
        protected override void OnClosed()
        {
            StopOleDragDrop();
            if (Handle != IntPtr.Zero) Win32.KillTimer(Handle, new IntPtr(TimerId));
            if (host.IsExporting) host.CancelExport();
            EndEdit();
            if (gl != null)
            {
                try { gl.MakeCurrent(); if (glRenderer != null) glRenderer.Dispose(); }
                catch (Exception) { }
                glRenderer = null;
                gl.Dispose();
                gl = null;
            }
            frameCache.Dispose();
            if (frozen != null) { frozen.Dispose(); frozen = null; }
            FreeLayered();
            if (pixels != IntPtr.Zero) { Marshal.FreeHGlobal(pixels); pixels = IntPtr.Zero; }
        }

        // a point of the window in figure pixels
        private Pixel Point(IntPtr lParam) { return new Pixel(Win32.LoWord(lParam) / scale, Win32.HiWord(lParam) / scale); }

        private Pixel ScreenPoint(IntPtr lParam)
        {
            var p = new Win32.POINT { x = Win32.LoWord(lParam), y = Win32.HiWord(lParam) };
            Win32.ScreenToClient(Handle, ref p);
            return new Pixel(p.x / scale, p.y / scale);
        }

        private static bool IsTouch(uint id, out int type)
        {
            type = 0;
            try { return Win32.GetPointerType(id, out type) && type == 2; }   // PT_TOUCH
            catch (EntryPointNotFoundException) { return false; }           // before Windows 8
        }

        // the window keeps the mouse while a button is down, even outside it
        private void Press()
        {
            Win32.SetFocus(Handle);
            Win32.SetCapture(Handle);
        }

        private void Release()
        {
            if (Win32.GetKeyState(VK_LBUTTON) >= 0 && Win32.GetKeyState(VK_RBUTTON) >= 0 && Win32.GetKeyState(VK_MBUTTON) >= 0) Win32.ReleaseCapture();
        }

        private void TrackLeave()
        {
            if (trackingLeave) return;
            var tme = new Win32.TRACKMOUSEEVENT { cbSize = (uint)Marshal.SizeOf(typeof(Win32.TRACKMOUSEEVENT)), dwFlags = Win32.TME_LEAVE, hwndTrack = Handle };
            trackingLeave = Win32.TrackMouseEvent(ref tme);
        }

        // a mouse action with the modifiers of its message (MK_SHIFT, MK_CONTROL) and Alt
        private void Send(IUserAction action, IntPtr keys)
        {
            long k = (long)keys;
            host.Send(action, (k & 0x4) != 0, (k & 0x8) != 0, Win32.GetKeyState(Win32.VK_MENU) < 0);
        }

        private void Send(IUserAction action) { host.Send(action); }

        // the typed text, after the keyboard layout: for a text field of the figure (a character beyond the BMP comes in two halves)
        private void Character(char c)
        {
            if (char.IsHighSurrogate(c)) { highSurrogate = c; return; }
            string text = char.IsLowSurrogate(c) && highSurrogate != '\0' ? new string(new[] { highSurrogate, c }) : c.ToString();
            highSurrogate = '\0';
            if (text.Length == 1 && char.IsControl(c)) return;
            host.Send(new UA.TextInput(text));
        }

        private static Key ToKey(int vk)
        {
            switch (vk)
            {
                case 0x10: case 0xA0: case 0xA1: return Key.Shift;
                case 0x11: case 0xA2: case 0xA3: return Key.Control;
                case 0x12: case 0xA4: case 0xA5: return Key.Alt;
                case 0x1B: return Key.Escape;
                case 0x0D: return Key.Enter;
                case 0x20: return Key.Space;
                case 0x24: return Key.Home;
                case 0x2E: return Key.Delete;
                case 0x08: return Key.Back;
                case 0x25: return Key.Left;
                case 0x27: return Key.Right;
                case 0x26: return Key.Up;
                case 0x28: return Key.Down;
            }
            if (vk >= 0x41 && vk <= 0x5A) return Key.Character((char)vk);
            if (vk >= 0x30 && vk <= 0x39) return Key.Character((char)vk);
            if (vk >= 0x60 && vk <= 0x69) return Key.Character((char)('0' + vk - 0x60));
            if (vk >= 0x70 && vk <= 0x87) return new Key("F" + (vk - 0x6F));
            // the names Windows Forms gives these keys, so that both windows name them alike
            switch (vk)
            {
                case 0x09: return new Key("Tab");
                case 0x5D: return Key.Apps;   // the menu key
                case 0x21: return new Key("PageUp");
                case 0x22: return new Key("PageDown");
                case 0x23: return new Key("End");
                case 0x2D: return new Key("Insert");
                case 0x6A: return new Key("Multiply");
                case 0x6B: return new Key("Add");
                case 0x6D: return new Key("Subtract");
                case 0x6E: return new Key("Decimal");
                case 0x6F: return new Key("Divide");
                case 0xBB: return new Key("Oemplus");
                case 0xBC: return new Key("Oemcomma");
                case 0xBD: return new Key("OemMinus");
                case 0xBE: return new Key("OemPeriod");
            }
            return new Key(vk.ToString());
        }

        private void SetFigureCursor(FigureCursor c)
        {
            int id;
            switch (c)
            {
                case FigureCursor.Cross: id = 32515; break;
                case FigureCursor.Move: id = 32646; break;
                case FigureCursor.SizeNS: id = 32645; break;
                case FigureCursor.SizeWE: id = 32644; break;
                case FigureCursor.SizeNWSE: id = 32642; break;
                case FigureCursor.SizeNESW: id = 32643; break;
                case FigureCursor.Rotate:
                case FigureCursor.Hand: id = 32649; break;
                case FigureCursor.No: id = 32648; break;   // IDC_NO
                case FigureCursor.Text: id = 32513; break;
                default: id = 32512; break;
            }
            cursor = Win32.LoadCursor(IntPtr.Zero, new IntPtr(id));
            Win32.SetCursor(cursor);
        }

        #endregion

        private void Paste()
        {
            EventHandler<NativePasteEventArgs> handler = Pasted;
            if (handler == null || editor != null || host.Input.KeyboardFocus is TextBox || host.Input.KeyboardFocus is TextArea) return;
            SKImage image = NativeDialogs.GetClipboardImage(this);
            try { handler(this, new NativePasteEventArgs(NativeDialogs.GetClipboardText(this), image, NativeDialogs.GetClipboardFiles(this))); }
            finally { if (image != null) image.Dispose(); }
        }

        #region Text editing

        private void BeginEdit(TextEditSession session)
        {
            EndEdit();
            try { editor = new NativeTextEditor(this, session); }
            catch (Exception ex)
            {
                // no RichEdit (a stripped Windows): the field edits itself
                System.Diagnostics.Trace.WriteLine("AtlasPlot: native text editing unavailable: " + ex.Message);
                return;
            }
            session.Ended += (s, e) => NativeApplication.BeginInvoke(() => { if (editor != null && editor.Session == session) EndEdit(); });
            // the program changed the field (the next row of a list): the box shows it
            session.FieldChanged += (s, e) => NativeApplication.BeginInvoke(() => { if (editor != null && editor.Session == session) editor.ShowField(); });
        }

        private void EndEdit()
        {
            NativeTextEditor e = editor;
            editor = null;
            if (e != null) e.Dispose();
            Invalidate();
        }

        #endregion

        #region Menu, images and export

        // the figure's own menu, drawn in it
        private void ShowMenu(ContextMenuEventArgs e)
        {
            var menu = new ContextMenu(e.Items) { Anchor = e.Pixel };
            menu.Show(Figure);
            host.RequestRedraw();
        }

        /// <summary>Asks for a file name and saves the figure at the window's size (at 100% scale): PNG, JPEG, SVG or PDF by the extension.</summary>
        public void SaveImageWithDialog()
        {
            string path = NativeDialogs.SaveFile(this, Localization.Get("Save image"),
                Localization.Get("PNG image") + " (*.png)|*.png|" + Localization.Get("JPEG image") + " (*.jpg)|*.jpg|" + Localization.Get("SVG vector image") + " (*.svg)|*.svg|" + Localization.Get("PDF document") + " (*.pdf)|*.pdf", "figure.png");
            if (path != null) SaveImage(path);
        }

        /// <summary>Saves the figure at the window's size (at 100% scale): PNG, JPEG, SVG or PDF by the extension of <paramref name="path"/>.</summary>
        public void SaveImage(string path)
        {
            int w = FigureWidth, h = FigureHeight;
            host.SaveImage(path, w, h);
        }

        /// <summary>Copies the figure to the clipboard as an image, at the window's size.</summary>
        public void CopyImage()
        {
            using (SKImage image = Figure.GetImage(FigureWidth, FigureHeight))
                NativeDialogs.CopyImage(this, image);
        }

        /// <summary>
        /// Asks for a file name and exports the animation of <paramref name="overlay"/>'s player at the window's size:
        /// MP4 or GIF by the extension.
        /// </summary>
        public void ExportAnimationWithDialog(PlayerOverlay overlay)
        {
            if (overlay == null || host.IsExporting) return;
            string path = NativeDialogs.SaveFile(this, Localization.Get("Export animation"), Localization.Get("MP4 video") + " (*.mp4)|*.mp4|" + Localization.Get("Animated GIF") + " (*.gif)|*.gif", "animation.mp4");
            if (path != null) ExportAnimationAsync(overlay, path);
        }

        /// <summary>
        /// Exports the animation of <paramref name="overlay"/>'s player to <paramref name="path"/> at the window's size,
        /// on a background thread: the window keeps its last frame, with the progress over it (a click there cancels),
        /// and ignores input until it is done. A failure is also shown in a message box.
        /// </summary>
        public Task ExportAnimationAsync(PlayerOverlay overlay, string path)
        {
            if (gl != null && !host.IsExporting)
            {
                // the frame shown meanwhile, drawn by Skia now (the context goes to the export's thread)
                Render(Math.Max(1, ClientWidth), Math.Max(1, ClientHeight));
                gl.Release();
                ShowGlWindow(false);   // this window shows the frozen frame meanwhile
            }
            Task export = host.ExportAsync(overlay, path, Math.Max(2, FigureWidth), Math.Max(2, FigureHeight), a => NativeApplication.BeginInvoke(a));
            export.ContinueWith(t => NativeApplication.BeginInvoke(() =>
                    NativeDialogs.ShowMessage(this, "The export failed:\n" + t.Exception.GetBaseException().Message, "Export", true)),
                TaskContinuationOptions.OnlyOnFaulted);
            return export;
        }

        /// <summary>Stops the running animation export, if any; the file begun is deleted.</summary>
        public void CancelExport() { host.CancelExport(); }

        #endregion

        #region Window

        /// <summary>
        /// The window's title bar, drawn in the figure and docked along its top (the default), or null with Windows'
        /// own (<see cref="UseNativeTitleBar"/>): style it (<see cref="TitleBarStyle"/>) or add to it.
        /// </summary>
        public TitleBar TitleBar { get { return titleBar; } }

        /// <summary>
        /// Gives the window a <see cref="Controls.TitleBar"/> drawn in the figure and docked along its top, in place of
        /// Windows' (the default): the bar takes the window's text and icon, moves it, maximizes it on a double click and
        /// has the minimize, maximize and close buttons; the window is still resized from its edges, snapped by Windows
        /// and minimized from the taskbar. Pass a bar to use that one. Returns the bar.
        /// </summary>
        public TitleBar UseFigureTitleBar(TitleBar bar = null)
        {
            if (bar == null) bar = titleBar ?? new TitleBar(Text);
            if (titleBar != null && titleBar != bar && titleBar.Figure != null) titleBar.Figure.Remove(titleBar);
            if (bar.Figure == null) Figure.Add(bar, DockPlacement.Top);
            if (bar.Icon == null && Icon != null) bar.Icon = Icon;
            titleBar = bar;
            FrameChanged();
            host.RequestRedraw();
            return bar;
        }

        /// <summary>Gives the window Windows' own title bar and border back, and takes the figure's bar away.</summary>
        public void UseNativeTitleBar()
        {
            if (titleBar == null) return;
            if (titleBar.Figure != null) titleBar.Figure.Remove(titleBar);
            titleBar = null;
            FrameChanged();
            host.RequestRedraw();
        }

        /// <inheritdoc/>
        protected override void OnIconChanged()
        {
            if (host == null) return;
            if (titleBar != null) { titleBar.Icon = Icon; host.RequestRedraw(); }
        }

        // the desktop compositor's part: the shadow and the border of a frameless window (the figure's title bar), the
        // rounded corners of Windows 11, and the glass a translucent figure shows the screen through
        private void ApplyFrameStyle()
        {
            if (Handle == IntPtr.Zero || host == null) return;
            bool custom = titleBar != null && !fullscreen;
            SetLayered(WantsGlass());
            try
            {
                // the frame extended a pixel into the window: the shadow of a frameless window
                int m = custom && shadow && !glass ? 1 : 0;
                var margins = new Win32.MARGINS { left = m, right = m, top = m, bottom = m };
                Win32.DwmExtendFrameIntoClientArea(Handle, ref margins);
                // Windows 11: rounded corners and its own border, in BorderColor (none, or the default, without the figure's bar)
                int corners = custom ? 2 : 0;   // DWMWCP_ROUND, DWMWCP_DEFAULT
                Win32.DwmSetWindowAttribute(Handle, 33, ref corners, 4);
                int color = !custom ? unchecked((int)0xFFFFFFFF) : borderColor.A == 0 ? unchecked((int)0xFFFFFFFE) : borderColor.R | (borderColor.G << 8) | (borderColor.B << 16);
                bool windowsBorder = Win32.DwmSetWindowAttribute(Handle, 34, ref color, 4) == 0;   // fails before Windows 11
                ShowBorder(custom && !windowsBorder && borderColor.A > 0);
            }
            catch (DllNotFoundException) { ShowBorder(custom && borderColor.A > 0); }
            catch (EntryPointNotFoundException) { ShowBorder(custom && borderColor.A > 0); }
            host.RequestRedraw();
        }

        // see-through needs a translucent background and the figure's title bar (a layered window has no frame of Windows')
        private bool WantsGlass() { return Figure.Background.A < 255 && titleBar != null && !fullscreen; }

        // a layered window takes its pixels, with their alpha, from UpdateLayeredWindow instead of painting
        private void SetLayered(bool on)
        {
            if (on == glass) return;
            glass = on;
            long ex = Win32.GetWindowLongPtr(Handle, Win32.GWL_EXSTYLE).ToInt64();
            ex = on ? ex | 0x80000 : ex & ~0x80000L;   // WS_EX_LAYERED
            Win32.SetWindowLongPtr(Handle, Win32.GWL_EXSTYLE, new IntPtr(ex));
            ShowGlWindow(!on && gl != null);
            if (on) { EndEdit(); RequestPaint(); }
            else
            {
                FreeLayered();
                Invalidate();
            }
        }

        // a repaint: WM_PAINT, or for a layered window a message of its own (Windows sends it no WM_PAINT), once
        private void RequestPaint()
        {
            if (!glass)
            {
                // the OpenGL child when it shows, else this window (which also shows or hides the child)
                if (glWindow != IntPtr.Zero && Win32.IsWindowVisible(glWindow) && !host.IsExporting) Win32.InvalidateRect(glWindow, IntPtr.Zero, false);
                else Invalidate();
                return;
            }
            if (layeredPaintPosted || Handle == IntPtr.Zero) return;
            layeredPaintPosted = true;
            Win32.PostMessage(Handle, WM_LAYERED_PAINT, IntPtr.Zero, IntPtr.Zero);
        }

        // the figure, drawn by Skia with its alpha into a DIB section, given to Windows as the window's pixels
        private void PaintLayered()
        {
            frameClock.Restart();
            layeredPaintPosted = false;
            if (!glass || host.IsExporting) return;
            if (WantsGlass() != glass) { ApplyFrameStyle(); return; }
            Win32.RECT wr;
            Win32.GetWindowRect(Handle, out wr);
            int w = wr.Width, h = wr.Height;
            if (w <= 0 || h <= 0) return;
            if (layeredDc == IntPtr.Zero || w != layeredWidth || h != layeredHeight)
            {
                FreeLayered();
                var header = new Win32.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER)), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32,
                };
                layeredDc = Win32.CreateCompatibleDC(IntPtr.Zero);
                layeredBitmap = Win32.CreateDIBSection(layeredDc, ref header, 0, out layeredBits, IntPtr.Zero, 0);
                layeredOld = Win32.SelectObject(layeredDc, layeredBitmap);
                layeredWidth = w;
                layeredHeight = h;
            }
            var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (SKSurface surface = SKSurface.Create(info, layeredBits, w * 4))
            {
                host.PrepareFrame();
                surface.Canvas.Clear(SKColors.Transparent);
                surface.Canvas.Scale(scale);
                frameCache.Render(host, surface.Canvas, FigureWidth, FigureHeight, scale);
                surface.Canvas.Flush();
            }
            var size = new Win32.SIZE { cx = w, cy = h };
            var origin = new Win32.POINT();
            var blend = new Win32.BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };   // AC_SRC_OVER, AC_SRC_ALPHA
            Win32.UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref size, layeredDc, ref origin, 0, ref blend, 2);   // ULW_ALPHA
            LastRenderError = null;
            FrameCount++;
            LastFrameMilliseconds = frameClock.Elapsed.TotalMilliseconds;
            Stats.AddFrame(LastFrameMilliseconds);
        }

        private void FreeLayered()
        {
            if (layeredDc == IntPtr.Zero) return;
            Win32.SelectObject(layeredDc, layeredOld);
            Win32.DeleteObject(layeredBitmap);
            Win32.DeleteDC(layeredDc);
            layeredDc = layeredBitmap = layeredBits = IntPtr.Zero;
        }

        // the figure's own border, where Windows draws none; not when maximized (the screen's edge is the border)
        private void ShowBorder(bool on)
        {
            wantsBorder = on;
            if (on && border == null) border = new WindowBorder();
            if (border == null) return;
            border.Color = borderColor;
            border.IsVisible = on && WindowState != NativeWindowState.Maximized;
            if (on && border.Figure != Figure)
            {
                if (border.Figure != null) border.Figure.Remove(border);
                Figure.Add(border, FigureRect.Full);
            }
        }

        // the border or title bar changed: Windows recomputes the inside, which takes another size while the window
        // keeps its own; an OpenGL surface would go on drawing at the old size, stretched (blurred) until the next
        // resize, so the window's size is nudged and put back, and everything follows the new inside
        private void FrameChanged()
        {
            if (Handle == IntPtr.Zero) return;
            ApplyFrameStyle();
            Win32.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE | Win32.SWP_FRAMECHANGED);
            if (WindowState != NativeWindowState.Normal || fullscreen) { OnResize(); return; }
            Win32.RECT r;
            Win32.GetWindowRect(Handle, out r);
            const uint flags = Win32.SWP_NOMOVE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE;
            Win32.SetWindowPos(Handle, IntPtr.Zero, 0, 0, r.Width, r.Height + 1, flags);
            Win32.SetWindowPos(Handle, IntPtr.Zero, 0, 0, r.Width, r.Height, flags);
        }

        /// <summary>Fills the screen with the window, or puts it back (Escape also leaves).</summary>
        public void ToggleFullscreen()
        {
            if (!fullscreen)
            {
                savedStyle = Win32.GetWindowLongPtr(Handle, Win32.GWL_STYLE);
                savedPlacement = new Win32.WINDOWPLACEMENT { length = (uint)Marshal.SizeOf(typeof(Win32.WINDOWPLACEMENT)) };
                Win32.GetWindowPlacement(Handle, ref savedPlacement);
                var monitor = new Win32.MONITORINFO { cbSize = (uint)Marshal.SizeOf(typeof(Win32.MONITORINFO)) };
                Win32.GetMonitorInfo(Win32.MonitorFromWindow(Handle, Win32.MONITOR_DEFAULTTONEAREST), ref monitor);
                fullscreen = true;
                Win32.SetWindowLongPtr(Handle, Win32.GWL_STYLE, new IntPtr((long)(Win32.WS_POPUP | Win32.WS_VISIBLE)));
                Win32.RECT m = monitor.rcMonitor;
                Win32.SetWindowPos(Handle, IntPtr.Zero, m.left, m.top, m.Width, m.Height, Win32.SWP_NOZORDER | Win32.SWP_FRAMECHANGED);
            }
            else
            {
                fullscreen = false;
                Win32.SetWindowLongPtr(Handle, Win32.GWL_STYLE, savedStyle);
                Win32.SetWindowPlacement(Handle, ref savedPlacement);
                FrameChanged();
            }
            host.SetFullscreen(fullscreen);
            Invalidate();
        }

        bool IFigureWindow.IsMaximized { get { return WindowState == NativeWindowState.Maximized; } }

        void IFigureWindow.BeginMove() { NonClientPress(Win32.HTCAPTION); }

        void IFigureWindow.BeginResize(WindowEdge edge) { NonClientPress(HitCode(edge)); }

        // the hit test code Windows gives an edge or corner of a window's border
        private static int HitCode(WindowEdge edge)
        {
            switch (edge)
            {
                case WindowEdge.Left: return 10;
                case WindowEdge.Right: return 11;
                case WindowEdge.Top: return 12;
                case WindowEdge.TopLeft: return 13;
                case WindowEdge.TopRight: return 14;
                case WindowEdge.Bottom: return 15;
                case WindowEdge.BottomLeft: return 16;
                default: return 17;
            }
        }

        // Windows moves or resizes the window as if its own title bar or border were pressed (with snapping), in a loop
        // of its own: run it after the mouse handler returns, and tell the figure the button is up when it ends
        private void NonClientPress(int code)
        {
            NativeApplication.BeginInvoke(() =>
            {
                if (Handle == IntPtr.Zero || Win32.GetAsyncKeyState(VK_LBUTTON) >= 0) return;   // released already
                Win32.ReleaseCapture();
                Win32.SendMessage(Handle, Win32.WM_NCLBUTTONDOWN, new IntPtr(code), IntPtr.Zero);
                host.Input.Reset();
            });
        }

        void IFigureWindow.Minimize() { WindowState = NativeWindowState.Minimized; }

        void IFigureWindow.ToggleMaximize()
        {
            WindowState = WindowState == NativeWindowState.Maximized ? NativeWindowState.Normal : NativeWindowState.Maximized;
        }

        void IFigureWindow.Close() { Close(); }

        #endregion
    }
}
