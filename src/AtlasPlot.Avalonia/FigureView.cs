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
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;
using UA = AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;
// Avalonia's input types, not the figure's of the same names
using PointerEventArgs = Avalonia.Input.PointerEventArgs;
using PointerPressedEventArgs = Avalonia.Input.PointerPressedEventArgs;
using PointerReleasedEventArgs = Avalonia.Input.PointerReleasedEventArgs;
using KeyModifiers = Avalonia.Input.KeyModifiers;
using PointerType = Avalonia.Input.PointerType;
using PointerPoint = Avalonia.Input.PointerPoint;
using PointerPointProperties = Avalonia.Input.PointerPointProperties;
using Pointer = Avalonia.Input.Pointer;
using DragEventArgs = Avalonia.Input.DragEventArgs;
using DragDropEffects = Avalonia.Input.DragDropEffects;
using DragDrop = Avalonia.Input.DragDrop;
using DataFormats = Avalonia.Input.DataFormats;
using DataObject = Avalonia.Input.DataObject;
using IDataObject = Avalonia.Input.IDataObject;
using IStorageItem = Avalonia.Platform.Storage.IStorageItem;
using IStorageFile = Avalonia.Platform.Storage.IStorageFile;
using IStorageFolder = Avalonia.Platform.Storage.IStorageFolder;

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
    /// figure is laid out in device-independent pixels, as the rest of the window, and drawn at the screen's resolution.
    /// Fingers are turned into mouse gestures (<see cref="TouchGestures"/>).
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
            host.RedrawRequested += (s, e) => RequestFrame();
            host.ContextMenuShowing += (s, e) => { if (ShowContextMenu) ShowMenu(e); };
            host.ExportRequested += (s, overlay) => { var task = ExportAnimationWithDialogAsync(overlay); };
            host.TextEditStarted += (s, session) => Dispatcher.UIThread.Post(() => BeginNativeEdit(session));
            host.Window = new ViewWindow(this);
            host.RedrawRequested += (s, e) => Dispatcher.UIThread.Post(PlaceNativeEdit);
            host.FullscreenRequested += (s, overlay) => ToggleFullscreen();
            HookDragDrop();
            host.SetClipboard(text => { var task = CopyTextAsync(text); }, received => { var task = PasteTextAsync(received); });
            host.SetLauncher(uri => { var task = LaunchAsync(uri); return true; });
            host.ExportProgressChanged += (s, e) => ShowExportProgress();
            host.CursorChanged += (s, cursor) => Cursor = cursor == FigureCursor.Default ? Cursor.Default : new Cursor(ToCursor(cursor));
            host.MenuItems.Add(new AtlasPlot.Controls.MenuItem(Localization.Get("Save image…"), () => { var task = SaveImageWithDialogAsync(); }));
            host.MenuItems.Add(new AtlasPlot.Controls.MenuItem(Localization.Get("Copy image"), () => { var task = CopyImageFromMenuAsync(); }));
            host.ExportRenderer = CreateGlExportRenderer;
            UseSurface(rendering == FigureRendering.Skia ? (Control)new SkiaSurface(this) : new GlSurface(this));
            timer.Tick += (s, e) =>
            {
                if (!IsVisible) return;
                host.Tick();
                if (gestures == null) return;
                gestures.Tick();             // a view still going after a swipe
                gestures.CheckLongPress();   // a finger held still: the context menu
            };
        }

        /// <inheritdoc/>
        protected override global::Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new FigureViewAutomationPeer(this, host); }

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
            if (bar.Icon == null && window.Icon != null) bar.Icon = IconOf(window.Icon);
            if (bar.Figure == null) Figure.Add(bar, DockPlacement.Top);
            host.RequestRedraw();
            return bar;
        }

        private static AtlasPlot.Icons.IconSource IconOf(WindowIcon icon)
        {
            using (var stream = new MemoryStream())
            {
                icon.Save(stream);
                SKImage image = SKImage.FromEncodedData(stream.ToArray());
                return image != null ? AtlasPlot.Icons.IconSource.FromImage(image) : null;
            }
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
            host.Figure.InvalidateAll();   // also when some element alone was marked since the last frame
            RequestFrame();
        }

        private void RequestFrame()
        {
            if (host.IsExporting) return;   // the figure belongs to the export: the view keeps its last frame
            var gl = surface as GlSurface;
            if (gl != null) gl.RequestNextFrameRendering();
            else if (surface != null) surface.InvalidateVisual();
        }

        /// <inheritdoc/>
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            timer.Start();
            topLevel = TopLevel.GetTopLevel(this);
            if (topLevel != null) topLevel.ScalingChanged += OnScalingChanged;   // moved to a screen of another resolution
            // OpenGL that never starts (no OpenGL in the platform) falls back to Skia
            if (surface is GlSurface)
            {
                TopLevel started = topLevel;
                DispatcherTimer.RunOnce(() =>
                {
                    var gl = surface as GlSurface;
                    if (gl != null && !gl.IsReady && topLevel == started) FallBackToSkia(new NotSupportedException("OpenGL did not start"));
                }, TimeSpan.FromSeconds(2));
            }
        }

        /// <inheritdoc/>
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            timer.Stop();
            if (topLevel != null) topLevel.ScalingChanged -= OnScalingChanged;
            topLevel = null;
            base.OnDetachedFromVisualTree(e);
        }

        /// <inheritdoc/>
        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            base.OnSizeChanged(e);
            host.SetSize((int)e.NewSize.Width, (int)e.NewSize.Height);
            Redraw();
        }

        private TopLevel topLevel;

        private void OnScalingChanged(object sender, EventArgs e) { Redraw(); }

        #region Native text editing

        private Panel root;
        private Canvas editLayer;
        private TextBox nativeBox;
        private Controls.TextEditSession nativeSession;

        /// <summary>
        /// A text field of the figure is being edited: a borderless Avalonia text box over its text, in its font and
        /// colors, does the editing (selection, input methods, the clipboard), and hands the text back.
        /// </summary>
        private void BeginNativeEdit(Controls.TextEditSession session)
        {
            EndNativeEdit();
            if (!session.IsActive || editLayer == null) return;
            ScottPlot.Color fore = session.TextColor, back = session.BackgroundColor;
            var box = new TextBox
            {
                Text = session.Text,
                FontFamily = new FontFamily(session.FontName),
                FontSize = session.FontSize,
                FontWeight = session.Bold ? FontWeight.Bold : FontWeight.Normal,
                Foreground = new SolidColorBrush(global::Avalonia.Media.Color.FromArgb(fore.A, fore.R, fore.G, fore.B)),
                Background = new SolidColorBrush(global::Avalonia.Media.Color.FromArgb(255, back.R, back.G, back.B)),   // opaque: the figure draws the text under it too
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                MinHeight = 0,
                VerticalContentAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
            };
            // no hover or focus look of the theme: the figure draws the field's box and ring
            box.Resources["TextControlBackgroundPointerOver"] = box.Background;
            box.Resources["TextControlBackgroundFocused"] = box.Background;
            box.Resources["TextControlBorderThemeThicknessFocused"] = new Thickness(0);
            // a password: hidden as the field hides it, never copied or cut (keys and menu), even shown
            // (re-read when the program changes the field: it may make it a password, or no longer one, while it is edited)
            bool password = false;
            Action showPassword = () =>
            {
                password = session.IsPassword;
                box.PasswordChar = session.PasswordChar;
                box.RevealPassword = session.RevealPassword;
                // no menu that copies, nor the theme's where the field has its own; a plain field gets back the theme's
                if (password || session.HasContextMenu) { box.ContextFlyout = null; box.ContextMenu = null; }
                else { box.ClearValue(Control.ContextFlyoutProperty); box.ClearValue(Control.ContextMenuProperty); }
            };
            showPassword();
            // a right click, the menu key or Shift+F10: the field's ContextMenu
            box.ContextRequested += (s, e) => { if (session.HasContextMenu) { e.Handled = true; session.OpenContextMenu(); } };
            box.CopyingToClipboard += (s, e) => { if (password) e.Handled = true; };
            box.CuttingToClipboard += (s, e) => { if (password) e.Handled = true; };
            box.TextChanged += (s, e) => session.SetText(box.Text);
            // the program changed the field (the next row of a list), or shows or hides the password: the box shows it
            session.FieldChanged += (s, e) => Dispatcher.UIThread.Post(() =>
            {
                if (!session.IsActive) return;
                string now = session.Text ?? "";
                if (box.Text != now) box.Text = now;
                showPassword();
                box.SelectionStart = Math.Min(session.SelectionStart, now.Length);
                box.SelectionEnd = Math.Min(session.SelectionStart + session.SelectionLength, now.Length);
            });
            box.KeyDown += (s, e) =>
            {
                if (e.Key == global::Avalonia.Input.Key.Enter) { session.Submit(); e.Handled = true; }
                else if (((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt)) != 0 || (e.Key >= global::Avalonia.Input.Key.F1 && e.Key <= global::Avalonia.Input.Key.F12))
                    && session.Shortcut(ToKey(e.Key), ((e.KeyModifiers & KeyModifiers.Control) != 0 ? AtlasPlot.Interactivity.Modifiers.Control : AtlasPlot.Interactivity.Modifiers.None)
                        | ((e.KeyModifiers & KeyModifiers.Alt) != 0 ? AtlasPlot.Interactivity.Modifiers.Alt : AtlasPlot.Interactivity.Modifiers.None)
                        | ((e.KeyModifiers & KeyModifiers.Shift) != 0 ? AtlasPlot.Interactivity.Modifiers.Shift : AtlasPlot.Interactivity.Modifiers.None)))
                    e.Handled = true;   // a command of the figure (Ctrl+S), what was typed written first
                else if (e.Key == global::Avalonia.Input.Key.Up && session.SendKey(AtlasPlot.Interactivity.Key.Up)) e.Handled = true;
                else if (e.Key == global::Avalonia.Input.Key.Down && session.SendKey(AtlasPlot.Interactivity.Key.Down)) e.Handled = true;
                else if (e.Key == global::Avalonia.Input.Key.Escape) { if (!session.SendKey(AtlasPlot.Interactivity.Key.Escape)) session.End(); e.Handled = true; }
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

        // a link of the figure, opened by the window's launcher (the browser, the mail program) on the thread of the view
        private async System.Threading.Tasks.Task LaunchAsync(Uri uri)
        {
            await Dispatcher.UIThread.InvokeAsync(async () =>
            {
                TopLevel top = TopLevel.GetTopLevel(this);
                if (top != null && top.Launcher != null) await top.Launcher.LaunchUriAsync(uri);
            });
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
            double h = Math.Ceiling(nativeSession.FontSize * 1.5);
            Canvas.SetLeft(nativeBox, r.Left);
            Canvas.SetTop(nativeBox, (r.Top + r.Bottom) / 2 - h / 2);
            nativeBox.Width = Math.Max(10, r.Width);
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
                exportBadge.PointerPressed += (s, e) =>
                {
                    // a click cancels the export, or puts away why it failed
                    if (host.IsExporting) host.CancelExport();
                    else exportBadge.IsVisible = false;
                    e.Handled = true;
                };
                root.Children.Add(exportBadge);
                Content = root;
            }
            else root.Children[0] = newSurface;
            host.SetSize((int)Bounds.Width, (int)Bounds.Height);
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

        private static Pixel ToPixel(Point p) { return new Pixel((float)p.X, (float)p.Y); }

        #region Avalonia's drag and drop

        // drags from other programs, other controls or this figure over the view: the figure's elements that take drops
        // hear them; DragDrop.DoDragDrop in the figure starts one of Avalonia's
        private void HookDragDrop()
        {
            DragDrop.SetAllowDrop(this, true);
            AddHandler(DragDrop.DragEnterEvent, OnSystemDragOver);
            AddHandler(DragDrop.DragOverEvent, OnSystemDragOver);
            AddHandler(DragDrop.DragLeaveEvent, (s, e) => host.SystemDragLeave());
            AddHandler(DragDrop.DropEvent, (s, e) =>
            {
                e.DragEffects = (DragDropEffects)(int)host.SystemDrop(ToPixel(e.GetPosition(this)), new SystemData(e.Data), Allowed(e.DragEffects), KeysOf(e.KeyModifiers));
                e.Handled = true;
            });
            host.UseSystemDragDrop(StartSystemDrag);
        }

        private void OnSystemDragOver(object sender, DragEventArgs e)
        {
            e.DragEffects = (DragDropEffects)(int)host.SystemDragOver(ToPixel(e.GetPosition(this)), new SystemData(e.Data), Allowed(e.DragEffects), KeysOf(e.KeyModifiers));
            e.Handled = true;
        }

        private static Interactivity.DragDropEffects Allowed(DragDropEffects effects)
        {
            return (Interactivity.DragDropEffects)((int)effects & 7);   // copy, move and link have the same values
        }

        private static Interactivity.KeyModifiers KeysOf(KeyModifiers keys)
        {
            return (Interactivity.KeyModifiers)((int)keys & 15);   // the same values too
        }

        private System.Threading.Tasks.Task<Interactivity.DragDropEffects> StartSystemDrag(Interactivity.IDataObject data, Interactivity.DragDropEffects allowed)
        {
            var done = new System.Threading.Tasks.TaskCompletionSource<Interactivity.DragDropEffects>();
            PointerPressedEventArgs press = lastPress;
            if (press == null) { done.SetResult(Interactivity.DragDropEffects.None); return done.Task; }
            Dispatcher.UIThread.Post(async () =>
            {
                Interactivity.DragDropEffects effect = Interactivity.DragDropEffects.None;
                try { effect = Allowed(await DragDrop.DoDragDrop(press, ToSystem(data), (DragDropEffects)(int)allowed)); }
                catch (Exception ex) { System.Diagnostics.Trace.WriteLine("AtlasPlot: drag failed: " + ex.Message); }
                finally { done.SetResult(effect); }
            });
            return done.Task;
        }

        // the figure's data for Avalonia: text and file names as Avalonia has them, the other formats as objects
        private static DataObject ToSystem(Interactivity.IDataObject data)
        {
            var result = new DataObject();
            foreach (string format in data.GetDataFormats())
            {
                object value = data.Get(format);
                if (value == null) continue;
                if (format == Interactivity.DataFormats.Text) result.Set(DataFormats.Text, value);
                else if (format == Interactivity.DataFormats.FileNames || format == Interactivity.DataFormats.Files)
                {
                    string[] paths = Interactivity.DataObjectExtensions.GetFileNames(data).ToArray();
#pragma warning disable CS0618   // FileNames is what every platform takes without a storage provider
                    if (paths.Length > 0) result.Set(DataFormats.FileNames, paths);
#pragma warning restore CS0618
                }
                else result.Set(format, value);
            }
            return result;
        }

        /// <summary>Avalonia's data as the figure reads it.</summary>
        private sealed class SystemData : Interactivity.IDataObject
        {
            private readonly IDataObject data;

            public SystemData(IDataObject data) { this.data = data; }

            public System.Collections.Generic.IEnumerable<string> GetDataFormats()
            {
                var formats = new System.Collections.Generic.List<string>();
                foreach (string f in data.GetDataFormats())
                {
#pragma warning disable CS0618
                    if (f == DataFormats.Files || f == DataFormats.FileNames)
#pragma warning restore CS0618
                    {
                        if (!formats.Contains(Interactivity.DataFormats.Files)) { formats.Add(Interactivity.DataFormats.Files); formats.Add(Interactivity.DataFormats.FileNames); }
                    }
                    else if (f == DataFormats.Text) formats.Add(Interactivity.DataFormats.Text);
                    else formats.Add(f);
                }
                return formats;
            }

            public bool Contains(string dataFormat) { return GetDataFormats().Contains(dataFormat); }

            public object Get(string dataFormat)
            {
                try
                {
                    if (dataFormat == Interactivity.DataFormats.Text) return data.GetText();
                    if (dataFormat == Interactivity.DataFormats.Files || dataFormat == Interactivity.DataFormats.FileNames)
                    {
                        var items = data.GetFiles();
                        Interactivity.IStorageItem[] files = items == null ? null : items.Select(ToFigure).ToArray();
                        if (dataFormat == Interactivity.DataFormats.Files) return files;
                        return files == null ? null : files.Select(Interactivity.StorageItems.TryGetLocalPath).Where(p => p != null).ToArray();
                    }
                    return data.Get(dataFormat);
                }
                catch (Exception) { return null; }
            }

            private static Interactivity.IStorageItem ToFigure(IStorageItem item)
            {
                string path = item.TryGetLocalPath();
                if (path != null) return Interactivity.StorageItems.FromPath(path);
                var file = item as IStorageFile;
                return new BrowserFile(item.Name, file);
            }
        }

        // a file without a path (from a browser): its name, and its content through Avalonia
        private sealed class BrowserFile : Interactivity.IStorageFile
        {
            private readonly IStorageFile file;
            public BrowserFile(string name, IStorageFile file) { Name = name; this.file = file; }
            public string Name { get; private set; }
            public Uri Path { get { return null; } }
            public System.Threading.Tasks.Task<Stream> OpenReadAsync() { return file != null ? file.OpenReadAsync() : System.Threading.Tasks.Task.FromResult<Stream>(Stream.Null); }
        }

        #endregion

        /// <summary>Turns touches into mouse gestures (default true): a finger is the left button, two zoom and move, one held still opens the context menu.</summary>
        public bool TouchGestures { get; set; } = true;

        // the class, not the property of the view
        private AtlasPlot.Interactivity.TouchGestures gestures;

        private bool IsFinger(PointerEventArgs e) { return TouchGestures && e.Pointer.Type == PointerType.Touch; }

        private static readonly bool IsMac = System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX);

        // a mouse action with the modifiers its event says are held
        private void Send(IUserAction action, PointerEventArgs e)
        {
            KeyModifiers m = e.KeyModifiers;
            host.Send(action, (m & KeyModifiers.Shift) != 0, (m & (IsMac ? KeyModifiers.Control | KeyModifiers.Meta : KeyModifiers.Control)) != 0, (m & KeyModifiers.Alt) != 0);
        }

        /// <inheritdoc/>
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            Focus();
            lastPress = e;   // a title bar in the figure moves the window with it (BeginMoveDrag)
            PointerPoint point = e.GetCurrentPoint(this);
            Pixel p = ToPixel(point.Position);
            if (IsFinger(e))
            {
                if (gestures == null) gestures = new AtlasPlot.Interactivity.TouchGestures(host);
                gestures.Down(e.Pointer.Id, p);
                e.Handled = true;
                return;
            }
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
            if (IsFinger(e))
            {
                if (gestures != null) gestures.Up(e.Pointer.Id, p);
                e.Handled = true;
                return;
            }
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
            if (IsFinger(e))
            {
                lastTouch = ToPixel(e.GetPosition(this));
                if (gestures != null) gestures.Move(e.Pointer.Id, lastTouch);
                e.Handled = true;
                return;
            }
            Send(new UA.MouseMove(ToPixel(e.GetPosition(this))), e);
        }

        private Pixel lastTouch;

        /// <inheritdoc/>
        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            // the system took the finger (a swipe from the edge, a dialog): it is up; after a release it is already gone
            if (gestures != null && gestures.IsActive && e.Pointer.Type == PointerType.Touch) gestures.Up(e.Pointer.Id, lastTouch);
        }

        /// <inheritdoc/>
        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            if (IsFinger(e)) return;
            host.Send(new UA.MouseLeave());
        }

        /// <inheritdoc/>
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            Pixel p = ToPixel(e.GetPosition(this));
            if (e.Delta.Y > 0) Send(new UA.MouseWheelUp(p), e);
            else if (e.Delta.Y < 0) Send(new UA.MouseWheelDown(p), e);
            else if (e.Delta.X > 0) Send(new UA.MouseWheelLeft(p), e);
            else if (e.Delta.X < 0) Send(new UA.MouseWheelRight(p), e);
            e.Handled = true;
        }

        /// <inheritdoc/>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Key == global::Avalonia.Input.Key.Escape && IsFullscreen) { ToggleFullscreen(); e.Handled = true; return; }
            bool used = host.Send(new UA.KeyDown(ToKey(e.Key)));
            // a shortcut the figure has no use for goes on to the window (its menu, its key bindings)
            bool shortcut = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0 || (e.Key >= global::Avalonia.Input.Key.F1 && e.Key <= global::Avalonia.Input.Key.F24);
            e.Handled = used || !shortcut;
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
            if (IsMac && (key == global::Avalonia.Input.Key.LWin || key == global::Avalonia.Input.Key.RWin)) return AtlasPlot.Interactivity.Key.Control;   // Command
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
            Fill(menu.Items, e.Items);
            menu.Open(this);
        }

        private void Fill(ItemCollection to, System.Collections.Generic.IEnumerable<AtlasPlot.Controls.MenuItem> items)
        {
            foreach (AtlasPlot.Controls.MenuItem item in items)
            {
                if (item == null || item.IsSeparator) { to.Add(new Separator()); continue; }
                AtlasPlot.Controls.MenuItem captured = item;
                var entry = new MenuItem { Header = item.Header, IsEnabled = item.IsEnabled };
                if (item.IsChecked.HasValue)
                {
                    entry.ToggleType = MenuItemToggleType.CheckBox;
                    entry.IsChecked = item.IsChecked.Value;
                }
                if (item.HasSubMenu) Fill(entry.Items, item.Items);
                else entry.Click += (s, a) =>
                {
                    captured.Invoke();
                    host.RequestRedraw();
                };
                to.Add(entry);
            }
        }

        /// <summary>Copies the figure to the clipboard as an image, at the view's size.</summary>
        public async Task CopyImageAsync()
        {
            TopLevel top = TopLevel.GetTopLevel(this);
            if (top == null) throw new InvalidOperationException("The view is in no window.");
            SKImage image;
            lock (host.Sync) image = Figure.GetImage(Math.Max(1, (int)Bounds.Width), Math.Max(1, (int)Bounds.Height));
            using (image) await ClipboardImage.CopyAsync(top, image);
        }

        private async Task CopyImageFromMenuAsync()
        {
            try { await CopyImageAsync(); }
            catch (Exception ex) { ShowMessage("The image was not copied: " + ex.Message); }
        }

        /// <summary>Asks for a file name and saves the figure at the view's size: PNG, JPEG, SVG or PDF by the extension.</summary>
        public async Task SaveImageWithDialogAsync()
        {
            TopLevel top = TopLevel.GetTopLevel(this);
            if (top == null) return;
            IStorageFile file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Localization.Get("Save image"),
                SuggestedFileName = "figure.png",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType(Localization.Get("PNG image")) { Patterns = new[] { "*.png" } },
                    new FilePickerFileType(Localization.Get("JPEG image")) { Patterns = new[] { "*.jpg" } },
                    new FilePickerFileType(Localization.Get("SVG vector image")) { Patterns = new[] { "*.svg" } },
                    new FilePickerFileType(Localization.Get("PDF document")) { Patterns = new[] { "*.pdf" } },
                },
            });
            string path = file != null ? file.TryGetLocalPath() : null;
            if (path != null) SaveImage(path);
        }

        /// <summary>Saves the figure at the view's size: PNG, JPEG, SVG or PDF by the extension of <paramref name="path"/>.</summary>
        public void SaveImage(string path)
        {
            int w = Math.Max(1, (int)Bounds.Width), h = Math.Max(1, (int)Bounds.Height);
            lock (host.Sync) host.SaveImage(path, w, h);
        }

        /// <summary>Asks for a file name and exports the animation of <paramref name="overlay"/>'s player (MP4 or GIF).</summary>
        public async Task ExportAnimationWithDialogAsync(PlayerOverlay overlay)
        {
            TopLevel top = TopLevel.GetTopLevel(this);
            if (top == null || overlay == null || host.IsExporting) return;
            IStorageFile file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Localization.Get("Export animation"),
                SuggestedFileName = "animation.mp4",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType(Localization.Get("MP4 video")) { Patterns = new[] { "*.mp4" } },
                    new FilePickerFileType(Localization.Get("Animated GIF")) { Patterns = new[] { "*.gif" } },
                },
            });
            string path = file != null ? file.TryGetLocalPath() : null;
            if (path == null) return;
            try { await ExportAnimationAsync(overlay, path); }
            catch (OperationCanceledException) { }   // cancelled: nothing was written
            catch (Exception ex) { ShowMessage("The export failed: " + ex.GetBaseException().Message); }
        }

        // a line over the figure, until it is clicked
        private void ShowMessage(string text)
        {
            exportText.Text = text;
            exportBadge.IsVisible = true;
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
        public async Task ExportAnimationAsync(PlayerOverlay overlay, string path)
        {
            // made here, on the UI thread; the export makes it current on its own
            exportContext = IsOpenGL ? await CreateSharedContextAsync() : null;
            exportRenderer = "Skia";
            int w = (int)Bounds.Width, h = (int)Bounds.Height;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                await host.ExportAsync(overlay, path, w, h, a => Dispatcher.UIThread.Post(a));
                LastExport = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1}x{2}, drawn with {3} in {4:0.0} s",
                    (Path.GetExtension(path) ?? "").TrimStart('.').ToUpperInvariant(), w, h, exportRenderer, clock.Elapsed.TotalSeconds);
            }
            catch (OperationCanceledException) { LastExport = "cancelled"; throw; }
            catch (Exception ex) { LastExport = "failed: " + ex.GetBaseException().Message; throw; }
            finally
            {
                if (exportContext != null) exportContext.Dispose();
                exportContext = null;
                EventHandler handler = ExportFinished;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        /// <summary>What the last animation export made: the format, the size, what drew it and how long it took; or that it failed or was cancelled.</summary>
        public string LastExport { get; private set; }

        /// <summary>Raised on the UI thread when an export has finished, failed or was cancelled (<see cref="LastExport"/>).</summary>
        public event EventHandler ExportFinished;

        private IGlContext exportContext;
        private string exportRenderer;

        // an OpenGL context of its own for the export, or null where the platform makes none
        private async Task<IGlContext> CreateSharedContextAsync()
        {
            try
            {
                CompositionVisual visual = ElementComposition.GetElementVisual(this);
                if (visual == null) return null;
                var sharing = await visual.Compositor.TryGetRenderInterfaceFeature(typeof(IOpenGlTextureSharingRenderInterfaceContextFeature)) as IOpenGlTextureSharingRenderInterfaceContextFeature;
                return sharing != null && sharing.CanCreateSharedContext ? sharing.CreateSharedContext() : ContextOfPlatform();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("AtlasPlot: the export draws with Skia: " + ex.Message);
                return null;
            }
        }

        // where contexts are not shared (ANGLE on Windows), the factory Avalonia's own OpenGL control uses; it is in no public
        // call of Avalonia 11, so it is asked for by name, and the export draws with Skia without it
        private static IGlContext ContextOfPlatform()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
            Type locator = typeof(AvaloniaObject).Assembly.GetType("Avalonia.AvaloniaLocator");
            Type service = typeof(IGlContext).Assembly.GetType("Avalonia.OpenGL.IPlatformGraphicsOpenGlContextFactory");
            var current = locator != null ? locator.GetProperty("Current", Any) : null;
            object services = current != null ? current.GetValue(null) : null;
            if (services == null || service == null) return null;
            var get = services.GetType().GetMethod("GetService", Any, null, new[] { typeof(Type) }, null);
            object factory = get != null ? get.Invoke(services, new object[] { service }) : null;
            return factory != null ? service.GetMethod("CreateContext").Invoke(factory, new object[] { null }) as IGlContext : null;
        }

        // the frames of a video export on the GPU, on the export's thread; null: Skia
        private IExportFrameRenderer CreateGlExportRenderer(Figure figure, int width, int height)
        {
            IGlContext context = exportContext;
            if (context == null) return null;
            IDisposable current = null;
            try
            {
                var renderer = new GlExportRenderer(figure, width, height,
                    () => current = context.MakeCurrent(),
                    () => { if (current != null) current.Dispose(); current = null; },
                    context.GlInterface.GetProcAddress, context.Version.Type == GlProfileType.OpenGLES ? GlProfile.Es30 : GlProfile.Core33);
                exportRenderer = "OpenGL";
                return renderer;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("AtlasPlot: the export draws with Skia: " + ex.Message);
                return null;
            }
        }

        private Action leaveFullscreen;

        /// <summary>True while the view is alone on the screen (<see cref="ToggleFullscreen"/>).</summary>
        public bool IsFullscreen { get { return leaveFullscreen != null; } }

        /// <summary>
        /// Shows the view alone on the whole screen, or puts it back (Escape also leaves). It moves to a window of its own
        /// meanwhile; a view that is all its window has, or whose parent cannot give it away (one made by a template), makes
        /// its window fullscreen instead.
        /// </summary>
        public void ToggleFullscreen()
        {
            if (leaveFullscreen != null)
            {
                Action leave = leaveFullscreen;
                leaveFullscreen = null;
                leave();
            }
            else
            {
                var window = TopLevel.GetTopLevel(this) as Window;
                if (window == null) return;
                Action back = window.Content == this ? null : TakeOut();
                if (back == null)
                {
                    WindowState before = window.WindowState;
                    window.WindowState = WindowState.FullScreen;
                    leaveFullscreen = () => window.WindowState = before;
                }
                else
                {
                    var alone = new Window
                    {
                        Title = window.Title, Icon = window.Icon, SystemDecorations = SystemDecorations.None, ShowInTaskbar = false, Background = Brushes.Black,
                        WindowStartupLocation = WindowStartupLocation.Manual, Position = window.Position,   // on the same screen
                        Width = window.Width, Height = window.Height, WindowState = WindowState.FullScreen,
                        DataContext = DataContext, RequestedThemeVariant = window.ActualThemeVariant, Content = this,
                    };
                    alone.Closing += (s, e) => { if (IsFullscreen) { e.Cancel = true; ToggleFullscreen(); } };
                    leaveFullscreen = () =>
                    {
                        alone.Content = null;
                        back();
                        alone.Close();
                    };
                    alone.Show(window);
                }
            }
            host.SetFullscreen(IsFullscreen);
            Focus();
        }

        // takes the view out of its parent, and returns how to put it back; null when the parent is not one that can
        private Action TakeOut()
        {
            var panel = Parent as Panel;
            if (panel != null)
            {
                int at = panel.Children.IndexOf(this);
                panel.Children.RemoveAt(at);
                return () => panel.Children.Insert(Math.Min(at, panel.Children.Count), this);
            }
            var content = Parent as ContentControl;
            if (content != null && content.Content == this)
            {
                content.Content = null;
                return () => content.Content = this;
            }
            var decorator = Parent as Decorator;
            if (decorator != null)
            {
                decorator.Child = null;
                return () => decorator.Child = this;
            }
            return null;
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
                        // Avalonia draws again under the export's progress, but the figure belongs to the export
                        if (view.host.IsExporting) { view.frameCache.RenderKept(canvas); return; }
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
                int w = Math.Max(1, (int)Bounds.Width), h = Math.Max(1, (int)Bounds.Height);
                // the framebuffer is in device pixels, and its rows count from below: the figure's height fits it exactly
                double k = view.Scaling;
                renderer.PixelScale = Math.Max(1, (int)(Bounds.Height * k)) / (float)h;
                renderer.LayerScale = Math.Min(renderer.PixelScale, 2);   // what Skia draws, on the CPU
                try
                {
                    view.host.PrepareFrame();
                    lock (view.host.Sync) renderer.Render(view.host, w, h, fb);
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
                case FigureCursor.No: return StandardCursorType.No;
                default: return StandardCursorType.Arrow;
            }
        }
    }
}
