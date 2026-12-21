using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AtlasPlot.Animations;
using AtlasPlot.Interactivity;
using AtlasPlot.OpenGL;
using AtlasPlot.Skia;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;
using UA = AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Avalonia
{
    /// <summary>How a <see cref="FigureView"/> draws its figure.</summary>
    public enum FigureRendering
    {
        /// <summary>OpenGL (or OpenGL ES 3.0, such as ANGLE on Windows) when the platform offers it, otherwise Skia (the default).</summary>
        Auto,

        /// <summary>3D axes on the GPU, everything else drawn by Skia and composited as textures; Skia if OpenGL fails.</summary>
        OpenGL,

        /// <summary>Everything with Skia, in Avalonia's own drawing (the same drawing as the image files). Works everywhere.</summary>
        Skia,
    }

    /// <summary>
    /// Avalonia control that shows a <see cref="AtlasPlot.Figure"/>: one control for 2D, 3D and mixed figures,
    /// interactive (pointer and keys go to <see cref="AtlasPlot.Figure.Input"/>, the figure's <see cref="UserInputProcessor"/>), with a
    /// context menu, and animation players (<see cref="PlayerOverlay"/>) that play, export and go fullscreen. The
    /// figure is laid out in device-independent pixels with Skia, and in physical pixels with OpenGL.
    /// </summary>
    public class FigureView : UserControl
    {
        private readonly SkiaFrameCache frameCache = new SkiaFrameCache();

        private readonly FigureHost host = new FigureHost(new Figure());
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        private Control surface;

        /// <summary>A view of an empty figure, drawn with OpenGL where available.</summary>
        public FigureView()
            : this(FigureRendering.Auto)
        {
        }

        /// <summary>A view of an empty figure, drawn as <paramref name="rendering"/> says.</summary>
        public FigureView(FigureRendering rendering)
        {
            Rendering = rendering;
            Focusable = true;
            ClipToBounds = true;
            Background = Brushes.Transparent;   // hit-testable everywhere, so the pointer reaches the figure
            host.RedrawRequested += (s, e) => Redraw();
            host.ContextMenuShowing += (s, e) => { if (ShowContextMenu) ShowMenu(e); };
            host.ExportRequested += (s, overlay) => { var task = ExportAnimationWithDialogAsync(overlay); };
            host.TextEditStarted += (s, session) => Dispatcher.UIThread.Post(() => BeginNativeEdit(session));
            host.Window = new ViewWindow(this);
            host.RedrawRequested += (s, e) => Dispatcher.UIThread.Post(PlaceNativeEdit);
            host.FullscreenRequested += (s, overlay) => ToggleFullscreen();
            host.SetClipboard(text => { var task = CopyTextAsync(text); }, received => { var task = PasteTextAsync(received); });
            host.ExportProgressChanged += (s, e) => ShowExportProgress();
            host.CursorChanged += (s, cursor) => Cursor = cursor == FigureCursor.Default ? Cursor.Default : new Cursor(ToCursor(cursor));
            host.MenuItems.Add(new AtlasPlot.Controls.MenuItem("Save image…", () => { var task = SaveImageWithDialogAsync(); }));
            UseSurface(rendering == FigureRendering.Skia ? (Control)new SkiaSurface(this) : new GlSurface(this));
            timer.Tick += (s, e) => { if (IsVisible) host.Tick(); };
        }

        private PointerPressedEventArgs lastPress;

        /// <summary>
        /// Replaces the title bar of the window this view is in with a <see cref="Controls.TitleBar"/> drawn in the figure
        /// and docked along its top: the window keeps only its border (it is still resized from its edges), and the bar
        /// takes its title, moves it, maximizes it on a double click and has the minimize, maximize and close buttons.
        /// Put the view in its window first. Returns the bar, to style it or add to it; pass one to use it.
        /// </summary>
        public Controls.TitleBar ReplaceTitleBar(Controls.TitleBar bar = null)
        {
            var window = TopLevel.GetTopLevel(this) as Window;
            if (window == null) throw new InvalidOperationException("Put the view in its window before replacing the window's title bar.");
            if (bar == null) bar = new Controls.TitleBar(window.Title ?? "");
            window.SystemDecorations = SystemDecorations.BorderOnly;
            window.PropertyChanged += (s, e) =>
            {
                if (e.Property == Window.TitleProperty) bar.Title = window.Title ?? "";
                if (e.Property == Window.TitleProperty || e.Property == Window.WindowStateProperty) host.RequestRedraw();
            };
            if (bar.Figure == null) Figure.Add(bar, DockPlacement.Top);
            host.RequestRedraw();
            return bar;
        }

        /// <summary>The window this view is in, as the figure's window.</summary>
        private sealed class ViewWindow : AtlasPlot.Interactivity.IFigureWindow
        {
            private readonly FigureView view;

            public ViewWindow(FigureView view) { this.view = view; }

            private Window Owner { get { return TopLevel.GetTopLevel(view) as Window; } }

            public bool IsMaximized
            {
                get
                {
                    Window w = Owner;
                    return w != null && w.WindowState == WindowState.Maximized;
                }
            }

            public void BeginMove()
            {
                Window w = Owner;
                if (w != null && view.lastPress != null) w.BeginMoveDrag(view.lastPress);
            }

            public void BeginResize(AtlasPlot.Interactivity.WindowEdge edge)
            {
                Window w = Owner;
                if (w != null && view.lastPress != null) w.BeginResizeDrag(ToAvalonia(edge), view.lastPress);
            }

            private static global::Avalonia.Controls.WindowEdge ToAvalonia(AtlasPlot.Interactivity.WindowEdge edge)
            {
                switch (edge)
                {
                    case AtlasPlot.Interactivity.WindowEdge.Left: return global::Avalonia.Controls.WindowEdge.West;
                    case AtlasPlot.Interactivity.WindowEdge.Right: return global::Avalonia.Controls.WindowEdge.East;
                    case AtlasPlot.Interactivity.WindowEdge.Top: return global::Avalonia.Controls.WindowEdge.North;
                    case AtlasPlot.Interactivity.WindowEdge.Bottom: return global::Avalonia.Controls.WindowEdge.South;
                    case AtlasPlot.Interactivity.WindowEdge.TopLeft: return global::Avalonia.Controls.WindowEdge.NorthWest;
                    case AtlasPlot.Interactivity.WindowEdge.TopRight: return global::Avalonia.Controls.WindowEdge.NorthEast;
                    case AtlasPlot.Interactivity.WindowEdge.BottomLeft: return global::Avalonia.Controls.WindowEdge.SouthWest;
                    default: return global::Avalonia.Controls.WindowEdge.SouthEast;
                }
            }

            public void Minimize()
            {
                Window w = Owner;
                if (w != null) w.WindowState = WindowState.Minimized;
            }

            public void ToggleMaximize()
            {
                Window w = Owner;
                if (w != null) w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            }

            public void Close()
            {
                Window w = Owner;
                if (w != null) w.Close();
            }
        }

        /// <summary>The figure shown; its <see cref="AtlasPlot.Figure.Input"/> processor gets the mouse and keys.</summary>
        public Figure Figure
        {
            get { return host.Figure; }
            set { host.Figure = value; }
        }


        /// <summary>The host shared with the other controls: input, players, export, context menu items.</summary>
        public FigureHost Host { get { return host; } }

        /// <summary>How the view was asked to draw.</summary>
        public FigureRendering Rendering { get; private set; }

        /// <summary>True while the figure is drawn with OpenGL (false before its first frame and after a fall back to Skia).</summary>
        public bool IsOpenGL { get { var gl = surface as GlSurface; return gl != null && gl.IsReady; } }

        /// <summary>The OpenGL version and renderer in use, or "Skia".</summary>
        public string RendererInfo { get; private set; } = "Skia";

        /// <summary>The exception of the last frame that failed (or why OpenGL was given up), or null.</summary>
        public Exception LastRenderError { get; private set; }

        /// <summary>
        /// Why the view draws with Skia although OpenGL was asked for (null if it was not given up);
        /// <see cref="LastRenderError"/> holds the exception.
        /// </summary>
        public string FallbackReason { get; private set; }

        /// <summary>Number of frames drawn so far.</summary>
        public long FrameCount { get; private set; }

        /// <summary>Raised on the UI thread after each frame is drawn.</summary>
        public event EventHandler FrameDrawn;

        // called on the render thread
        private void FrameDone()
        {
            FrameCount++;
            LastRenderError = null;
            if (FrameDrawn != null) Dispatcher.UIThread.Post(() => { EventHandler handler = FrameDrawn; if (handler != null) handler(this, EventArgs.Empty); });
        }

        /// <summary>Shows the context menu on right click (default true): the figure's items plus save image and export.</summary>
        public bool ShowContextMenu { get; set; } = true;

        /// <summary>Asks for a new frame (call it after changing the figure).</summary>
        public void Redraw()
        {
            var gl = surface as GlSurface;
            if (gl != null) gl.RequestNextFrameRendering();
            else if (surface != null) surface.InvalidateVisual();
        }

        /// <inheritdoc/>
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            timer.Start();
            // OpenGL that never starts (no OpenGL in the platform) falls back to Skia
            if (surface is GlSurface)
                DispatcherTimer.RunOnce(() => { var gl = surface as GlSurface; if (gl != null && !gl.IsReady) FallBackToSkia(new NotSupportedException("OpenGL did not start")); },
                                        TimeSpan.FromSeconds(2));
        }

        /// <inheritdoc/>
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            timer.Stop();
            base.OnDetachedFromVisualTree(e);
        }

        /// <inheritdoc/>
        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            base.OnSizeChanged(e);
            float k = surface is GlSurface ? (float)Scaling : 1f;
            host.SetSize((float)e.NewSize.Width * k, (float)e.NewSize.Height * k);
            Redraw();
        }

        #region Native text editing

        private Panel root;
        private Canvas editLayer;
        private TextBox nativeBox;
        private Controls.TextEditSession nativeSession;

        /// <summary>Figure pixels per Avalonia unit: the GPU surface counts device pixels.</summary>
        private double FigureScale { get { return surface is GlSurface ? Scaling : 1; } }

        /// <summary>
        /// A text field of the figure is being edited: a borderless Avalonia text box over its text, in its font and
        /// colors, does the editing (selection, input methods, the clipboard), and hands the text back.
        /// </summary>
        private void BeginNativeEdit(Controls.TextEditSession session)
        {
            EndNativeEdit();
            if (!session.IsActive || editLayer == null) return;
            ScottPlot.Color fore = session.TextColor, back = session.BackgroundColor;
            double k = FigureScale;
            var box = new TextBox
            {
                Text = session.Text,
                FontFamily = new FontFamily(session.FontName),
                FontSize = session.FontSize / k,
                FontWeight = session.Bold ? FontWeight.Bold : FontWeight.Normal,
                Foreground = new SolidColorBrush(global::Avalonia.Media.Color.FromArgb(fore.A, fore.R, fore.G, fore.B)),
                Background = new SolidColorBrush(global::Avalonia.Media.Color.FromArgb(back.A, back.R, back.G, back.B)),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                MinHeight = 0,
                VerticalContentAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
            };
            // no hover or focus look of the theme: the figure draws the field's box and ring
            box.Resources["TextControlBackgroundPointerOver"] = box.Background;
            box.Resources["TextControlBackgroundFocused"] = box.Background;
            box.Resources["TextControlBorderThemeThicknessFocused"] = new Thickness(0);
            box.TextChanged += (s, e) => session.SetText(box.Text);
            box.KeyDown += (s, e) =>
            {
                if (e.Key == global::Avalonia.Input.Key.Enter) { session.Submit(); e.Handled = true; }
                else if (e.Key == global::Avalonia.Input.Key.Up && session.SendKey(AtlasPlot.Interactivity.Key.Up)) e.Handled = true;
                else if (e.Key == global::Avalonia.Input.Key.Down && session.SendKey(AtlasPlot.Interactivity.Key.Down)) e.Handled = true;
                else if (e.Key == global::Avalonia.Input.Key.Escape) { session.End(); e.Handled = true; }
                else if (e.Key == global::Avalonia.Input.Key.Tab) { session.MoveFocus((e.KeyModifiers & KeyModifiers.Shift) == 0); e.Handled = true; }
            };
            box.LostFocus += (s, e) => session.End();
            session.Ended += (s, e) => Dispatcher.UIThread.Post(() => { if (nativeSession == session) EndNativeEdit(); });
            nativeBox = box;
            nativeSession = session;
            editLayer.Children.Add(box);
            PlaceNativeEdit();
            box.Focus();
            int start = Math.Min(session.SelectionStart, (session.Text ?? "").Length);
            box.SelectionStart = start;
            box.SelectionEnd = start + session.SelectionLength;
        }

        private async System.Threading.Tasks.Task CopyTextAsync(string text)
        {
            TopLevel top = TopLevel.GetTopLevel(this);
            if (top != null && top.Clipboard != null) await top.Clipboard.SetTextAsync(text);
        }

        private async System.Threading.Tasks.Task PasteTextAsync(Action<string> received)
        {
            TopLevel top = TopLevel.GetTopLevel(this);
            if (top != null && top.Clipboard != null) received(await top.Clipboard.GetTextAsync());
        }

        private void PlaceNativeEdit()
        {
            if (nativeBox == null || nativeSession == null) return;
            ScottPlot.PixelRect r = nativeSession.Rect;
            double k = FigureScale;
            double h = Math.Ceiling(nativeSession.FontSize / k * 1.5);
            Canvas.SetLeft(nativeBox, r.Left / k);
            Canvas.SetTop(nativeBox, (r.Top + r.Bottom) / 2 / k - h / 2);
            nativeBox.Width = Math.Max(10, r.Width / k);
            nativeBox.Height = h;
        }

        private void EndNativeEdit()
        {
            TextBox box = nativeBox;
            nativeBox = null;
            nativeSession = null;
            if (box == null) return;
            editLayer.Children.Remove(box);
            Focus();
        }

        #endregion

        private double Scaling
        {
            get { TopLevel top = TopLevel.GetTopLevel(this); return top != null ? top.RenderScaling : 1; }
        }

        private void UseSurface(Control newSurface)
        {
            surface = newSurface;
            // the surface, with a layer above it for the native text box of a text field being edited
            if (root == null)
            {
                root = new Panel();
                editLayer = new Canvas { ClipToBounds = true };
                root.Children.Add(newSurface);
                root.Children.Add(editLayer);
                exportText = new TextBlock { Foreground = Brushes.White, FontSize = 14 };
                exportBadge = new Border
                {
                    Child = exportText,
                    Background = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(16, 8),
                    Margin = new Thickness(16),
                    HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
                    VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Bottom,
                    IsVisible = false,
                    Cursor = new Cursor(StandardCursorType.Hand),
                };
                exportBadge.PointerPressed += (s, e) => { host.CancelExport(); e.Handled = true; };   // a click cancels the export
                root.Children.Add(exportBadge);
                Content = root;
            }
            else root.Children[0] = newSurface;
            float k = surface is GlSurface ? (float)Scaling : 1f;
            host.SetSize((float)Bounds.Width * k, (float)Bounds.Height * k);
            Redraw();
        }

        private void FallBackToSkia(Exception reason)
        {
            if (!(surface is GlSurface)) return;
            LastRenderError = reason;
            FallbackReason = reason.Message;
            RendererInfo = "Skia";
            UseSurface(new SkiaSurface(this));
        }

        #region Input

        /// <summary>Figure pixels of a pointer position (DIPs with Skia, physical pixels with OpenGL).</summary>
        private Pixel ToPixel(Point p)
        {
            float k = surface is GlSurface ? (float)Scaling : 1f;
            return new Pixel((float)p.X * k, (float)p.Y * k);
        }

        // a mouse action with the modifiers its event says are held
        private void Send(IUserAction action, PointerEventArgs e)
        {
            KeyModifiers m = e.KeyModifiers;
            host.Send(action, (m & KeyModifiers.Shift) != 0, (m & KeyModifiers.Control) != 0, (m & KeyModifiers.Alt) != 0);
        }

        /// <inheritdoc/>
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            Focus();
            lastPress = e;   // a title bar in the figure moves the window with it (BeginMoveDrag)
            PointerPoint point = e.GetCurrentPoint(this);
            Pixel p = ToPixel(point.Position);
            switch (point.Properties.PointerUpdateKind)
            {
                case PointerUpdateKind.LeftButtonPressed: Send(new UA.LeftMouseDown(p), e); break;
                case PointerUpdateKind.RightButtonPressed: Send(new UA.RightMouseDown(p), e); break;
                case PointerUpdateKind.MiddleButtonPressed: Send(new UA.MiddleMouseDown(p), e); break;
            }
            e.Handled = true;
        }

        /// <inheritdoc/>
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            PointerPoint point = e.GetCurrentPoint(this);
            Pixel p = ToPixel(point.Position);
            switch (point.Properties.PointerUpdateKind)
            {
                case PointerUpdateKind.LeftButtonReleased: Send(new UA.LeftMouseUp(p), e); break;
                case PointerUpdateKind.RightButtonReleased: Send(new UA.RightMouseUp(p), e); break;
                case PointerUpdateKind.MiddleButtonReleased: Send(new UA.MiddleMouseUp(p), e); break;
            }
            e.Handled = true;
        }

        /// <inheritdoc/>
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            Send(new UA.MouseMove(ToPixel(e.GetPosition(this))), e);
        }

        /// <inheritdoc/>
        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            host.Send(new UA.MouseLeave());
        }

        /// <inheritdoc/>
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            Pixel p = ToPixel(e.GetPosition(this));
            if (e.Delta.Y > 0) Send(new UA.MouseWheelUp(p), e);
            else if (e.Delta.Y < 0) Send(new UA.MouseWheelDown(p), e);
            e.Handled = true;
        }

        /// <inheritdoc/>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Key == global::Avalonia.Input.Key.Escape && IsFullscreen) { ToggleFullscreen(); e.Handled = true; return; }
            host.Send(new UA.KeyDown(ToKey(e.Key)));
            e.Handled = true;
        }

        /// <inheritdoc/>
        protected override void OnTextInput(TextInputEventArgs e)
        {
            base.OnTextInput(e);
            if (string.IsNullOrEmpty(e.Text)) return;
            host.Send(new UA.TextInput(e.Text));   // for a text box in the figure
            e.Handled = true;
        }

        /// <inheritdoc/>
        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            host.Send(new UA.KeyUp(ToKey(e.Key)));
            e.Handled = true;
        }

        /// <inheritdoc/>
        protected override void OnLostFocus(global::Avalonia.Interactivity.RoutedEventArgs e)
        {
            base.OnLostFocus(e);
            host.Input.Reset();
        }

        private static AtlasPlot.Interactivity.Key ToKey(global::Avalonia.Input.Key key)
        {
            switch (key)
            {
                case global::Avalonia.Input.Key.LeftShift: case global::Avalonia.Input.Key.RightShift: return AtlasPlot.Interactivity.Key.Shift;
                case global::Avalonia.Input.Key.LeftCtrl: case global::Avalonia.Input.Key.RightCtrl: return AtlasPlot.Interactivity.Key.Control;
                case global::Avalonia.Input.Key.LeftAlt: case global::Avalonia.Input.Key.RightAlt: return AtlasPlot.Interactivity.Key.Alt;
                case global::Avalonia.Input.Key.Escape: return AtlasPlot.Interactivity.Key.Escape;
                case global::Avalonia.Input.Key.Enter: return AtlasPlot.Interactivity.Key.Enter;
                case global::Avalonia.Input.Key.Space: return AtlasPlot.Interactivity.Key.Space;
                case global::Avalonia.Input.Key.Home: return AtlasPlot.Interactivity.Key.Home;
                case global::Avalonia.Input.Key.Delete: return AtlasPlot.Interactivity.Key.Delete;
                case global::Avalonia.Input.Key.Back: return AtlasPlot.Interactivity.Key.Back;
                case global::Avalonia.Input.Key.Left: return AtlasPlot.Interactivity.Key.Left;
                case global::Avalonia.Input.Key.Right: return AtlasPlot.Interactivity.Key.Right;
                case global::Avalonia.Input.Key.Up: return AtlasPlot.Interactivity.Key.Up;
                case global::Avalonia.Input.Key.Down: return AtlasPlot.Interactivity.Key.Down;
            }
            if (key >= global::Avalonia.Input.Key.A && key <= global::Avalonia.Input.Key.Z)
                return AtlasPlot.Interactivity.Key.Character((char)('A' + (key - global::Avalonia.Input.Key.A)));
            if (key >= global::Avalonia.Input.Key.D0 && key <= global::Avalonia.Input.Key.D9)
                return AtlasPlot.Interactivity.Key.Character((char)('0' + (key - global::Avalonia.Input.Key.D0)));
            if (key >= global::Avalonia.Input.Key.NumPad0 && key <= global::Avalonia.Input.Key.NumPad9)
                return AtlasPlot.Interactivity.Key.Character((char)('0' + (key - global::Avalonia.Input.Key.NumPad0)));
            return new AtlasPlot.Interactivity.Key(key.ToString());
        }

        #endregion

        #region Menu, files, fullscreen

        private void ShowMenu(ContextMenuEventArgs e)
        {
            var menu = new ContextMenu();
            foreach (AtlasPlot.Controls.MenuItem item in e.Items)
            {
                if (item == null || string.IsNullOrEmpty(item.Header) || item.Header == "-") { menu.Items.Add(new Separator()); continue; }
                AtlasPlot.Controls.MenuItem captured = item;
                var entry = new MenuItem { Header = item.Header, IsEnabled = item.IsEnabled };
                entry.Click += (s, a) =>
                {
                    captured.Invoke();
                    Redraw();
                };
                menu.Items.Add(entry);
            }
            menu.Open(this);
        }

        /// <summary>Asks for a file name and saves the figure at the view's size: PNG, JPEG, SVG or PDF by the extension.</summary>
        public async Task SaveImageWithDialogAsync()
        {
            TopLevel top = TopLevel.GetTopLevel(this);
            if (top == null) return;
            IStorageFile file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save image",
                SuggestedFileName = "figure.png",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("PNG image") { Patterns = new[] { "*.png" } },
                    new FilePickerFileType("JPEG image") { Patterns = new[] { "*.jpg" } },
                    new FilePickerFileType("SVG vector image") { Patterns = new[] { "*.svg" } },
                    new FilePickerFileType("PDF document") { Patterns = new[] { "*.pdf" } },
                },
            });
            string path = file != null ? file.TryGetLocalPath() : null;
            if (path != null) SaveImage(path);
        }

        /// <summary>Saves the figure at the view's size: PNG, JPEG, SVG or PDF by the extension of <paramref name="path"/>.</summary>
        public void SaveImage(string path)
        {
            int w = Math.Max(1, (int)Bounds.Width), h = Math.Max(1, (int)Bounds.Height);
            lock (host.Sync)
            {
                switch ((Path.GetExtension(path) ?? "").ToLowerInvariant())
                {
                    case ".svg": Figure.SaveSvg(path, w, h); break;
                    case ".pdf": Figure.SavePdf(path, w, h); break;
                    case ".jpg": case ".jpeg": Figure.SaveJpeg(path, w, h); break;
                    default: Figure.SavePng(path, w, h); break;
                }
            }
        }

        /// <summary>Asks for a file name and exports the animation of <paramref name="overlay"/>'s player (MP4 or GIF).</summary>
        public async Task ExportAnimationWithDialogAsync(PlayerOverlay overlay)
        {
            TopLevel top = TopLevel.GetTopLevel(this);
            if (top == null || overlay == null || host.IsExporting) return;
            IStorageFile file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export animation",
                SuggestedFileName = "animation.mp4",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("MP4 video") { Patterns = new[] { "*.mp4" } },
                    new FilePickerFileType("Animated GIF") { Patterns = new[] { "*.gif" } },
                },
            });
            string path = file != null ? file.TryGetLocalPath() : null;
            if (path == null) return;
            try { await ExportAnimationAsync(overlay, path); }
            catch (OperationCanceledException) { }   // cancelled: nothing was written
            catch (Exception ex) { LastRenderError = ex; }
        }

        private Border exportBadge;

        /// <summary>Stops the running animation export, if any (Escape or a click on its progress does it too); the file begun is deleted.</summary>
        public void CancelExport() { host.CancelExport(); }
        private TextBlock exportText;

        // the progress of an export, over the frozen frame
        private void ShowExportProgress()
        {
            if (exportBadge == null) return;
            exportBadge.IsVisible = host.IsExporting;
            if (host.IsExporting) exportText.Text = host.ExportProgressText;
        }

        /// <summary>
        /// Exports the animation of <paramref name="overlay"/>'s player to <paramref name="path"/> at the view's size,
        /// on a background thread: the view keeps its last frame, with the progress shown over it, and ignores input
        /// until it is done.
        /// </summary>
        public Task ExportAnimationAsync(PlayerOverlay overlay, string path)
        {
            return host.ExportAsync(overlay, path, (int)Bounds.Width, (int)Bounds.Height, a => Dispatcher.UIThread.Post(a));
        }

        private WindowState stateBeforeFullscreen;

        /// <summary>True while the window of the view is fullscreen by <see cref="ToggleFullscreen"/>.</summary>
        public bool IsFullscreen { get; private set; }

        /// <summary>Makes the view's window fullscreen, or puts it back (Escape also leaves).</summary>
        public void ToggleFullscreen()
        {
            var window = TopLevel.GetTopLevel(this) as Window;
            if (window == null) return;
            if (!IsFullscreen)
            {
                stateBeforeFullscreen = window.WindowState;
                window.WindowState = WindowState.FullScreen;
            }
            else window.WindowState = stateBeforeFullscreen;
            IsFullscreen = !IsFullscreen;
            host.SetFullscreen(IsFullscreen);
            Focus();
        }

        #endregion

        #region Surfaces

        /// <summary>Draws with Skia inside Avalonia's own drawing (on the render thread, so under the host's lock).</summary>
        private sealed class SkiaSurface : Control
        {
            private readonly FigureView view;

            public SkiaSurface(FigureView view)
            {
                this.view = view;
                ClipToBounds = true;
            }

            public override void Render(DrawingContext context)
            {
                context.Custom(new DrawFigure(view, new Rect(Bounds.Size)));
            }
        }

        private sealed class DrawFigure : ICustomDrawOperation
        {
            private readonly FigureView view;

            public DrawFigure(FigureView view, Rect bounds)
            {
                this.view = view;
                Bounds = bounds;
            }

            public Rect Bounds { get; private set; }

            public bool HitTest(Point p) { return Bounds.Contains(p); }

            public bool Equals(ICustomDrawOperation other) { return false; }

            public void Dispose() { }

            public void Render(ImmediateDrawingContext context)
            {
                var lease = context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) as ISkiaSharpApiLeaseFeature;
                if (lease == null) return;
                using (ISkiaSharpApiLease api = lease.Lease())
                {
                    int w = (int)Bounds.Width, h = (int)Bounds.Height;
                    if (w < 1 || h < 1) return;
                    SKCanvas canvas = api.SkCanvas;
                    canvas.Save();
                    try
                    {
                        view.host.PrepareFrame();
                        // a blinking caret alone redraws only the caret, over a kept frame at the screen's resolution
                        lock (view.host.Sync) view.frameCache.Render(view.host, canvas, w, h, Math.Max(1, canvas.TotalMatrix.ScaleX));
                        view.FrameDone();
                    }
                    catch (Exception ex) { view.LastRenderError = ex; }
                    finally { canvas.Restore(); }
                }
            }
        }

        /// <summary>Draws with <see cref="GlFigureRenderer"/> in Avalonia's OpenGL control (on the UI thread).</summary>
        private sealed class GlSurface : OpenGlControlBase
        {
            private readonly FigureView view;
            private GlFigureRenderer renderer;

            public GlSurface(FigureView view) { this.view = view; }

            public bool IsReady { get { return renderer != null; } }

            protected override void OnOpenGlInit(GlInterface gl)
            {
                try
                {
                    GlVersion version = gl.ContextInfo.Version;
                    bool es = version.Type == GlProfileType.OpenGLES;
                    if (es ? version.Major < 3 : (version.Major < 3 || (version.Major == 3 && version.Minor < 3)))
                        throw new NotSupportedException("OpenGL 3.3 or OpenGL ES 3.0 is needed, the platform has " + version.Type + " " + version.Major + "." + version.Minor);
                    if (!GL.IsLoaded) GL.Load(gl.GetProcAddress);
                    renderer = new GlFigureRenderer(gl.GetProcAddress, es ? GlProfile.Es30 : GlProfile.Core33);
                    view.RendererInfo = (es ? "OpenGL ES " : "OpenGL ") + GL.GetString(0x1F02) + ", " + GL.GetString(0x1F01);
                    view.host.SetSize((float)(Bounds.Width * view.Scaling), (float)(Bounds.Height * view.Scaling));
                }
                catch (Exception ex)
                {
                    renderer = null;
                    Dispatcher.UIThread.Post(() => view.FallBackToSkia(ex));
                }
            }

            protected override void OnOpenGlDeinit(GlInterface gl)
            {
                if (renderer != null) renderer.Dispose();
                renderer = null;
            }

            protected override void OnOpenGlLost()
            {
                renderer = null;
            }

            protected override void OnOpenGlRender(GlInterface gl, int fb)
            {
                if (renderer == null || view.host.IsExporting) return;
                double k = view.Scaling;
                int w = Math.Max(1, (int)(Bounds.Width * k)), h = Math.Max(1, (int)(Bounds.Height * k));
                try
                {
                    view.host.PrepareFrame();
                    lock (view.host.Sync) renderer.Render(view.host.Figure, w, h, fb);
                    view.FrameDone();
                }
                catch (Exception ex)
                {
                    view.LastRenderError = ex;
                    if (view.FrameCount == 0) Dispatcher.UIThread.Post(() => view.FallBackToSkia(ex));
                }
            }
        }

        #endregion

        private static StandardCursorType ToCursor(FigureCursor cursor)
        {
            switch (cursor)
            {
                case FigureCursor.Cross: return StandardCursorType.Cross;
                case FigureCursor.Move: return StandardCursorType.SizeAll;
                case FigureCursor.SizeNS: return StandardCursorType.SizeNorthSouth;
                case FigureCursor.SizeWE: return StandardCursorType.SizeWestEast;
                case FigureCursor.SizeNWSE: return StandardCursorType.TopLeftCorner;
                case FigureCursor.SizeNESW: return StandardCursorType.TopRightCorner;
                case FigureCursor.Text: return StandardCursorType.Ibeam;
                case FigureCursor.Rotate:
                case FigureCursor.Hand: return StandardCursorType.Hand;
                default: return StandardCursorType.Arrow;
            }
        }
    }
}
