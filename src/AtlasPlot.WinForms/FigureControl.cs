using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Animations;
using AtlasPlot.Interactivity;
using UA = AtlasPlot.Interactivity.UserActions;
using AtlasPlot.OpenGL;
using AtlasPlot.Skia;
using OpenTK.Graphics;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// Windows Forms control that shows a <see cref="AtlasPlot.Figure"/>: one control for 2D, 3D and mixed figures,
    /// interactive (mouse and keyboard go to <see cref="AtlasPlot.Figure.Input"/>, the figure's <see cref="UserInputProcessor"/>), with
    /// a context menu, and animation players (<see cref="PlayerOverlay"/>) that play, export and go fullscreen.
    /// The OpenGL surface (OpenTK's GLControl) is a private child: projects that use the control need no reference to
    /// OpenTK, only its DLLs next to the executable.
    /// </summary>
    [ToolboxItem(true)]
    public class FigureControl : UserControl
    {
        private readonly Timer timer = new Timer { Interval = 15 };
        private readonly FigureHost host = new FigureHost(new Figure());
        private readonly PopupWindows popups;
        private Control surface;
        private GlFigureRenderer glRenderer;
        private IGraphicsContext glRendererContext;
        private Bitmap skiaFrame;
        private Form fullscreenForm;
        private Control fullscreenParent;
        private int fullscreenIndex;
        private DockStyle fullscreenDock;

        /// <summary>A control showing an empty figure, drawn with OpenGL where available (<see cref="FigureRendering.Auto"/>).</summary>
        public FigureControl()
            : this(FigureRendering.Auto)
        {
        }

        /// <summary>A control showing an empty figure, drawn as <paramref name="rendering"/> says.</summary>
        public FigureControl(FigureRendering rendering)
        {
            popups = new PopupWindows(this);
            Rendering = rendering;
            BackColor = System.Drawing.Color.White;
            host.RedrawRequested += (s, e) => { if (surface != null) surface.Invalidate(); };
            host.ContextMenuShowing += (s, e) => { if (ShowContextMenu) ShowMenu(e); };
            host.ExportRequested += (s, overlay) => ExportAnimationWithDialog(overlay);
            host.TextEditStarted += (s, session) => BeginNativeEdit(session);
            host.RedrawRequested += (s, e) => PlaceNativeEdit();
            host.UseSystemDragDrop(StartSystemDrag);
            host.SetClipboard(
                text => { try { if (!string.IsNullOrEmpty(text)) Clipboard.SetText(text.Replace("\n", Environment.NewLine)); } catch (System.Runtime.InteropServices.ExternalException) { } },   // held by another program
                received => { try { received(Clipboard.GetText()); } catch (System.Runtime.InteropServices.ExternalException) { } });
            host.FullscreenRequested += (s, overlay) => ToggleFullscreen();
            host.CursorChanged += (s, cursor) =>
            {
                hostCursor = cursor;
                if (surface != null && !resizeCursor) surface.Cursor = ToCursor(cursor);
            };
            host.Window = new FormWindow(this);
            host.ExportRenderer = CreateGlExportRenderer;
            host.ExportProgressChanged += (s, e) =>
            {
                if (host.IsExporting) popups.Hide();
                ShowExportProgress();
            };
            host.MenuItems.Add(new AtlasPlot.Controls.MenuItem(Localization.Get("Save image…"), SaveImageWithDialog));
            host.MenuItems.Add(new AtlasPlot.Controls.MenuItem(Localization.Get("Copy image"), CopyImage));
            CreateSurface(rendering != FigureRendering.Skia && !IsInDesigner());
            timer.Tick += (s, e) => { popups.Tick(); FollowScreenDpi(); if (Visible) host.Tick(); };
            timer.Start();
        }

        #region Title bar

        private const int ResizeBorder = 6;
        private Controls.TitleBar titleBar;
        private FigureCursor hostCursor;
        private bool resizeCursor;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int index);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int index, int value);

        /// <summary>
        /// Replaces the title bar of the form this control is in (put it in the form first, docked to fill it) with a
        /// <see cref="Controls.TitleBar"/> drawn in the figure and docked along its top: the form loses its border, and
        /// the bar takes the form's text and icon, moves it, maximizes it on a double click and has the minimize,
        /// maximize and close buttons. The form is still resized from its edges, snapped by Windows and minimized from
        /// the taskbar. Returns the bar, to style it (<see cref="Controls.TitleBarStyle"/>) or add to it; pass one to use it.
        /// </summary>
        public Controls.TitleBar ReplaceTitleBar(Controls.TitleBar bar = null)
        {
            Form form = FindForm();
            if (form == null) throw new InvalidOperationException("Put the control in its form before replacing the form's title bar.");
            if (bar == null) bar = new Controls.TitleBar(form.Text);
            if (bar.Icon == null && form.ShowIcon && form.Icon != null) bar.Icon = form.Icon.ToIconSource();
            form.TextChanged += (s, e) => { bar.Title = form.Text; host.RequestRedraw(); };
            form.Resize += (s, e) => host.RequestRedraw();   // the maximize button shows restore when maximized
            form.FormBorderStyle = FormBorderStyle.None;
            if (form.IsHandleCreated) AllowTaskbarMinimize(form);
            form.HandleCreated += (s, e) => AllowTaskbarMinimize(form);
            if (bar.Figure == null) Figure.Add(bar, DockPlacement.Top);
            titleBar = bar;
            host.RequestRedraw();
            return bar;
        }

        // a borderless form keeps the minimize box style, so a click on its taskbar button minimizes it
        private static void AllowTaskbarMinimize(Form form)
        {
            const int GWL_STYLE = -16, WS_MINIMIZEBOX = 0x20000;
            int style = GetWindowLong(form.Handle, GWL_STYLE);
            SetWindowLong(form.Handle, GWL_STYLE, style | WS_MINIMIZEBOX);
        }

        // the edge or corner of a borderless form under a point of the surface, while the title bar replaces the form's
        private Interactivity.WindowEdge? EdgeAt(Control c, System.Drawing.Point p)
        {
            Form f = FindForm();
            if (f == null || f.WindowState != FormWindowState.Normal) return null;
            return FormEdgeAt(f, f.PointToClient(c.PointToScreen(p)));
        }

        /// <summary>The edge or corner to resize <paramref name="f"/> from at a point of its client area, or null.</summary>
        internal virtual Interactivity.WindowEdge? FormEdgeAt(Form f, System.Drawing.Point q)
        {
            if (titleBar == null || titleBar.Figure != Figure || f.FormBorderStyle != FormBorderStyle.None) return null;
            bool left = q.X < ResizeBorder, right = q.X >= f.ClientSize.Width - ResizeBorder;
            bool top = q.Y < ResizeBorder, bottom = q.Y >= f.ClientSize.Height - ResizeBorder;
            if (top && left) return Interactivity.WindowEdge.TopLeft;
            if (top && right) return Interactivity.WindowEdge.TopRight;
            if (bottom && left) return Interactivity.WindowEdge.BottomLeft;
            if (bottom && right) return Interactivity.WindowEdge.BottomRight;
            if (left) return Interactivity.WindowEdge.Left;
            if (right) return Interactivity.WindowEdge.Right;
            if (top) return Interactivity.WindowEdge.Top;
            if (bottom) return Interactivity.WindowEdge.Bottom;
            return null;
        }

        private static Cursor ResizeCursorOf(Interactivity.WindowEdge edge)
        {
            switch (edge)
            {
                case Interactivity.WindowEdge.Left:
                case Interactivity.WindowEdge.Right: return Cursors.SizeWE;
                case Interactivity.WindowEdge.Top:
                case Interactivity.WindowEdge.Bottom: return Cursors.SizeNS;
                case Interactivity.WindowEdge.TopLeft:
                case Interactivity.WindowEdge.BottomRight: return Cursors.SizeNWSE;
                default: return Cursors.SizeNESW;
            }
        }

        // over an edge the cursor shows the resize arrows; true if the point is on an edge
        private bool UpdateResizeCursor(Control c, System.Drawing.Point p)
        {
            Interactivity.WindowEdge? edge = EdgeAt(c, p);
            if (edge.HasValue)
            {
                c.Cursor = ResizeCursorOf(edge.Value);
                resizeCursor = true;
                return true;
            }
            if (resizeCursor)
            {
                resizeCursor = false;
                c.Cursor = ToCursor(hostCursor);
            }
            return false;
        }

        #endregion

        /// <summary>The figure shown; its <see cref="AtlasPlot.Figure.Input"/> processor gets the mouse and keys.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Figure Figure
        {
            get { return host.Figure; }
            set { host.Figure = value; }
        }


        /// <summary>The host shared with the other controls: input, players, export, context menu items.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public FigureHost Host { get { return host; } }

        /// <summary>How the control was asked to draw.</summary>
        [Browsable(false)]
        public FigureRendering Rendering { get; private set; }

        /// <summary>True while the figure is drawn with OpenGL (false after a fall back to Skia).</summary>
        [Browsable(false)]
        public bool IsOpenGL { get { return surface is GlSurface; } }

        /// <summary>The OpenGL version and renderer in use, or "Skia".</summary>
        [Browsable(false)]
        public string RendererInfo { get; private set; } = "Skia";

        /// <summary>
        /// The exception of the last frame that failed to draw (or why OpenGL was given up), or null. A failed frame
        /// does not stop the control: the next one tries again.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Exception LastRenderError { get; private set; }

        /// <summary>
        /// Why the control draws with Skia although OpenGL was asked for (null if it was not given up);
        /// <see cref="LastRenderError"/> holds the exception.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string FallbackReason { get; private set; }

        /// <summary>Number of frames drawn so far.</summary>
        [Browsable(false)]
        public long FrameCount { get; private set; }

        /// <summary>Raised after each frame is drawn.</summary>
        public event EventHandler FrameDrawn;

        /// <summary>True while the control is shown alone on the whole screen (<see cref="ToggleFullscreen"/>).</summary>
        [Browsable(false)]
        public bool IsFullscreen { get { return fullscreenForm != null; } }

        /// <summary>Shows the context menu on right click (default true): the figure's items plus save and copy.</summary>
        [DefaultValue(true)]
        public bool ShowContextMenu { get; set; } = true;

        /// <summary>
        /// True to let what the figure opens reach past the control and its form, on any side, as native menus do: its menus,
        /// context menus, the lists of its boxes, calendars, color panels and tooltips get the whole screen (its working area) for room, in windows of
        /// their own. False (the default): they stay inside the figure, moved, turned or scrolled to fit. A click elsewhere,
        /// the control moving or another window taking the keyboard closes them.
        /// </summary>
        [DefaultValue(false)]
        public bool AllowPopupsOutside
        {
            get { return popupsOutside; }
            set
            {
                if (popupsOutside == value) return;
                popups.Close();
                popupsOutside = value;
                UpdatePopupArea();
            }
        }
        private bool popupsOutside;

        // the popups have the screen while the control is on it
        private void UpdatePopupArea()
        {
            host.PopupArea = popupsOutside && IsHandleCreated && !IsInDesigner() ? popups.Room : (Func<Pixel, ScottPlot.PixelRect>)null;
            Redraw();
        }

        /// <summary>Where the figure is on the screen.</summary>
        internal Rectangle SurfaceBounds { get { return surface == null ? Rectangle.Empty : surface.RectangleToScreen(surface.ClientRectangle); } }

        /// <summary>Whether <paramref name="window"/> shows a popup of the figure.</summary>
        internal bool IsPopupWindow(IntPtr window) { return popups.Contains(window); }

        /// <inheritdoc/>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdatePopupArea();
            FollowScreenDpi();
        }

        /// <inheritdoc/>
        protected override void OnHandleDestroyed(EventArgs e)
        {
            popups.Close();
            host.PopupArea = null;
            base.OnHandleDestroyed(e);
        }

        /// <inheritdoc/>
        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            popups.Close();
        }

        /// <summary>Schedules a repaint (call it after changing the figure).</summary>
        public void Redraw()
        {
            Figure.InvalidateAll();   // also when some element alone was marked since the last frame
            if (surface != null) surface.Invalidate();
        }

        /// <summary>Schedules a repaint, as <see cref="Redraw"/>.</summary>
        public override void Refresh() { Redraw(); }

        private void FrameDone()
        {
            LastRenderError = null;
            FrameCount++;
            popups.FrameDrawn();
            EventHandler handler = FrameDrawn;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>Sends keyboard focus to the drawing surface, where keys are handled.</summary>
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            if (surface != null) surface.Focus();
        }

        /// <summary>Stops the timer and frees the drawing resources.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                popups.Dispose();
                if (skiaFrame != null) skiaFrame.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Surfaces

        private void CreateSurface(bool openGL)
        {
            if (surface != null)
            {
                Controls.Remove(surface);
                surface.Dispose();
            }
            glRenderer = null;
            glRendererContext = null;
            if (openGL)
            {
                try
                {
                    var gl = new GlSurface { Accessible = AccessibleOf };
                    gl.Paint += (s, e) => PaintOpenGL(gl);
                    gl.HandleDestroyed += (s, e) => ReleaseOpenGL(gl);
                    surface = gl;
                }
                catch (Exception ex)   // OpenTK missing or no OpenGL at all
                {
                    LastRenderError = ex;
                    openGL = false;
                }
            }
            if (!openGL)
            {
                var skia = new SkiaSurface { Accessible = AccessibleOf };
                skia.Paint += (s, e) => PaintSkia(e.Graphics, skia.ClientSize);
                surface = skia;
                RendererInfo = "Skia";
            }
            surface.Dock = DockStyle.Fill;
            surface.Resize += (s, e) => UpdateFigureSize();
            HookInput(surface);
            HookDragDrop(surface);
            Controls.Add(surface);
        }

        // the elements of the figure, for a screen reader
        private AccessibleObject AccessibleOf(Control of, Action<AccessibleEvents, int> notify)
        {
            return new FigureAccessibleObject(of, host, () => dpiScale, notify);
        }

        /// <summary>
        /// The size of the figure for a surface of <paramref name="surface"/>: that at 100% (<see cref="DpiScale"/>), except for a control that shows
        /// only a part of a taller figure (RibbonHost, whose menus open below it).
        /// </summary>
        internal virtual Size FigureSize(Size surface) { return ToFigure(surface); }

        /// <summary>A size on the screen in figure pixels, the last one whole.</summary>
        internal Size ToFigure(Size screen)
        {
            return new Size((int)Math.Ceiling(screen.Width / dpiScale - 0.001f), (int)Math.Ceiling(screen.Height / dpiScale - 0.001f));
        }

        /// <summary>A length in figure pixels, in whole pixels of the screen.</summary>
        internal int ToScreen(float length) { return (int)Math.Ceiling(length * dpiScale - 0.001f); }

        /// <summary>
        /// The screen's pixels per figure pixel: 1 is 100%, 96 dpi; 1.5 draws the figure as Windows' 150% does. The figure is
        /// laid out at 100% and drawn at the screen's resolution, so text, lines and controls grow and stay sharp, and what
        /// it opens grows with it. It is that of the screen (<see cref="DpiScaleMode"/>); setting it, from 0.5 to 5, makes
        /// the mode <see cref="DpiScaleMode.Manual"/>.
        /// </summary>
        public float DpiScale
        {
            get { return dpiScale; }
            set
            {
                if (float.IsNaN(value)) return;
                dpiScaleMode = DpiScaleMode.Manual;
                ApplyDpiScale(value);
            }
        }
        private float dpiScale = 1;

        /// <summary>
        /// <see cref="DpiScaleMode.Automatic"/> (the default) to follow the scale of the screen, also when the window goes to
        /// another; <see cref="DpiScaleMode.Manual"/> to keep the <see cref="DpiScale"/> given. A program that is not DPI
        /// aware is always at 100% for Windows, which stretches its windows.
        /// </summary>
        [DefaultValue(DpiScaleMode.Automatic)]
        public DpiScaleMode DpiScaleMode
        {
            get { return dpiScaleMode; }
            set
            {
                dpiScaleMode = value;
                FollowScreenDpi();
            }
        }
        private DpiScaleMode dpiScaleMode = DpiScaleMode.Automatic;

        /// <summary>Raised when <see cref="DpiScale"/> changed: set, or followed from the screen.</summary>
        public event EventHandler DpiScaleChanged;

        // the designer writes the scale only when it was given
        private bool ShouldSerializeDpiScale() { return dpiScaleMode == DpiScaleMode.Manual; }

        private void ResetDpiScale() { DpiScaleMode = DpiScaleMode.Automatic; }

        /// <summary>The scale of the screen the control is on, which <see cref="DpiScaleMode.Automatic"/> follows: 1.5 at 150%.</summary>
        protected virtual float GetScreenDpiScale() { return ScreenDpi.ScaleOf(this); }

        // also on the timer: a child window is not told of a new scale by every version of Windows
        private void FollowScreenDpi()
        {
            if (dpiScaleMode == DpiScaleMode.Automatic && IsHandleCreated && !IsInDesigner()) ApplyDpiScale(GetScreenDpiScale());
        }

        private void ApplyDpiScale(float value)
        {
            float scale = Math.Max(0.5f, Math.Min(5, value));
            if (scale == dpiScale) return;
            popups.Close();
            if (nativeSession != null) nativeSession.End();   // its box has the font of the old scale
            dpiScale = scale;
            OnDpiScaleChanged();
            UpdateFigureSize();
            Redraw();
            EventHandler handler = DpiScaleChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary><see cref="DpiScale"/> changed: a control as large as its content fits it again.</summary>
        internal virtual void OnDpiScaleChanged() { }

        /// <summary>Gives the figure its size again (<see cref="FigureSize"/>) and draws it.</summary>
        internal void UpdateFigureSize()
        {
            if (surface == null) return;
            Size size = FigureSize(surface.ClientSize);
            host.SetSize(size.Width, size.Height);
            surface.Invalidate();
        }

        /// <summary>The last frame drawn with Skia, as large as <see cref="FigureSize"/>; null with OpenGL.</summary>
        internal Bitmap SkiaFrame { get { return skiaFrame; } }

        /// <summary>Whether a click gives the control the keyboard.</summary>
        internal virtual bool TakesFocus { get { return true; } }

        /// <summary>Tab, or Shift+Tab, before the figure gets it: true if the keyboard went to another control of the form instead.</summary>
        internal virtual bool LeaveOnTab(bool forward) { return false; }

        /// <summary>Called after each frame drawn with Skia, before it is shown.</summary>
        internal virtual void OnSkiaFrame() { }

        /// <summary>Paints what shows through the frame where it is transparent (nothing: a figure's background is opaque).</summary>
        internal virtual void PaintUnderFrame(Graphics graphics, Size size) { }

        /// <summary>
        /// Lets another control show a part of the figure: its mouse goes to the figure, <paramref name="offset"/> pixels
        /// from its own corner; a click there gives the keyboard to this control.
        /// </summary>
        internal void HookPart(Control part, Func<Point> offset)
        {
            HookInput(part, offset);
        }

        #region The system's drag and drop (OLE)

        // drags from other programs, or from this figure, over the surface: the figure's elements that take drops hear them
        private void HookDragDrop(Control c)
        {
            c.AllowDrop = true;
            c.DragEnter += (s, e) => e.Effect = SystemDragOver(c, e);
            c.DragOver += (s, e) => e.Effect = SystemDragOver(c, e);
            c.DragLeave += (s, e) => host.SystemDragLeave();
            c.DragDrop += (s, e) =>
            {
                System.Drawing.Point p = c.PointToClient(new System.Drawing.Point(e.X, e.Y));
                Interactivity.DragDropEffects done = host.SystemDrop(new Pixel(p.X / dpiScale, p.Y / dpiScale), new SystemData(e.Data), Allowed(e.AllowedEffect), KeysOf(e.KeyState));
                e.Effect = (System.Windows.Forms.DragDropEffects)(int)done;
            };
        }

        private System.Windows.Forms.DragDropEffects SystemDragOver(Control c, System.Windows.Forms.DragEventArgs e)
        {
            System.Drawing.Point p = c.PointToClient(new System.Drawing.Point(e.X, e.Y));
            Interactivity.DragDropEffects effect = host.SystemDragOver(new Pixel(p.X / dpiScale, p.Y / dpiScale), new SystemData(e.Data), Allowed(e.AllowedEffect), KeysOf(e.KeyState));
            return (System.Windows.Forms.DragDropEffects)(int)effect;
        }

        private static Interactivity.DragDropEffects Allowed(System.Windows.Forms.DragDropEffects effects)
        {
            return (Interactivity.DragDropEffects)((int)effects & 7);   // copy, move and link have the same values
        }

        // the state of the keys in an OLE drag: 4 Shift, 8 Ctrl, 32 Alt
        private static Interactivity.KeyModifiers KeysOf(int keyState)
        {
            Interactivity.KeyModifiers keys = Interactivity.KeyModifiers.None;
            if ((keyState & 4) != 0) keys |= Interactivity.KeyModifiers.Shift;
            if ((keyState & 8) != 0) keys |= Interactivity.KeyModifiers.Control;
            if ((keyState & 32) != 0) keys |= Interactivity.KeyModifiers.Alt;
            return keys;
        }

        // DragDrop.DoDragDrop in the figure: an OLE drag, after the input being processed; other programs can take it
        private System.Threading.Tasks.Task<Interactivity.DragDropEffects> StartSystemDrag(Interactivity.IDataObject data, Interactivity.DragDropEffects allowed)
        {
            var done = new System.Threading.Tasks.TaskCompletionSource<Interactivity.DragDropEffects>();
            if (surface == null || !IsHandleCreated) { done.SetResult(Interactivity.DragDropEffects.None); return done.Task; }
            BeginInvoke(new Action(() =>
            {
                Interactivity.DragDropEffects effect = Interactivity.DragDropEffects.None;
                try { effect = Allowed(surface.DoDragDrop(ToSystem(data), (System.Windows.Forms.DragDropEffects)(int)allowed)); }
                catch (Exception ex) { System.Diagnostics.Trace.WriteLine("AtlasPlot: drag failed: " + ex.Message); }
                finally { done.SetResult(effect); }
            }));
            return done.Task;
        }

        // the figure's data for OLE: text and files as Windows has them, the other formats as objects (in this program)
        private static System.Windows.Forms.DataObject ToSystem(Interactivity.IDataObject data)
        {
            var result = new System.Windows.Forms.DataObject();
            foreach (string format in data.GetDataFormats())
            {
                object value = data.Get(format);
                if (value == null) continue;
                if (format == Interactivity.DataFormats.Text)
                {
                    var text = value as string;
                    if (!string.IsNullOrEmpty(text)) result.SetText(text);
                }
                else if (format == Interactivity.DataFormats.FileNames || format == Interactivity.DataFormats.Files)
                {
                    string[] paths = Interactivity.DataObjectExtensions.GetFileNames(data).ToArray();
                    if (paths.Length > 0) result.SetData(System.Windows.Forms.DataFormats.FileDrop, paths);
                }
                else result.SetData(format, value);
            }
            return result;
        }

        /// <summary>OLE's data as the figure reads it: text, files, and the formats of this program.</summary>
        private sealed class SystemData : Interactivity.IDataObject
        {
            private readonly System.Windows.Forms.IDataObject data;

            public SystemData(System.Windows.Forms.IDataObject data) { this.data = data; }

            public System.Collections.Generic.IEnumerable<string> GetDataFormats()
            {
                var formats = new System.Collections.Generic.List<string>();
                foreach (string f in data.GetFormats())
                {
                    if (f == System.Windows.Forms.DataFormats.UnicodeText || f == System.Windows.Forms.DataFormats.Text || f == System.Windows.Forms.DataFormats.StringFormat)
                    {
                        if (!formats.Contains(Interactivity.DataFormats.Text)) formats.Add(Interactivity.DataFormats.Text);
                    }
                    else if (f == System.Windows.Forms.DataFormats.FileDrop)
                    {
                        formats.Add(Interactivity.DataFormats.Files);
                        formats.Add(Interactivity.DataFormats.FileNames);
                    }
                    else formats.Add(f);
                }
                return formats;
            }

            public bool Contains(string dataFormat) { return GetDataFormats().Contains(dataFormat); }

            public object Get(string dataFormat)
            {
                try
                {
                    if (dataFormat == Interactivity.DataFormats.Text)
                        return data.GetData(System.Windows.Forms.DataFormats.UnicodeText) as string ?? data.GetData(System.Windows.Forms.DataFormats.Text) as string;
                    var names = data.GetData(System.Windows.Forms.DataFormats.FileDrop) as string[];
                    if (dataFormat == Interactivity.DataFormats.FileNames) return names;
                    if (dataFormat == Interactivity.DataFormats.Files) return names == null ? null : names.Select(Interactivity.StorageItems.FromPath).ToArray();
                    return data.GetData(dataFormat);
                }
                catch (Exception) { return null; }   // a format another program announces but cannot give
            }
        }

        #endregion

        #region Native text editing

        private TextBox nativeBox;
        private Controls.TextEditSession nativeSession;

        /// <summary>
        /// A text field of the figure is being edited: a borderless Windows text box over its text, in its font and
        /// colors, does the editing (selection, input methods, the clipboard), and hands the text back.
        /// </summary>
        private void BeginNativeEdit(Controls.TextEditSession session)
        {
            EndNativeEdit();
            ScottPlot.Color fore = session.TextColor, back = session.BackgroundColor;
            Font font;
            try { font = new Font(session.FontName, session.FontSize * dpiScale, session.Bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
            catch (ArgumentException) { font = new Font(FontFamily.GenericSansSerif, session.FontSize * dpiScale, GraphicsUnit.Pixel); }
            var box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = font,
                Text = session.Text,
                ForeColor = System.Drawing.Color.FromArgb(fore.R, fore.G, fore.B),
                BackColor = System.Drawing.Color.FromArgb(back.R, back.G, back.B),   // a Windows text box is opaque
            };
            // a password: hidden as the field hides it, never copied or cut (keys and menu), even shown; the program may make
            // the field one, or no longer one, while it is edited
            bool password = false;
            var noMenu = new ContextMenuStrip();
            Action showPassword = () =>
            {
                password = session.IsPassword;
                if (box.PasswordChar != session.MaskChar) box.PasswordChar = session.MaskChar;
                box.ContextMenuStrip = password || session.HasContextMenu ? noMenu : null;   // the field's own menu instead
            };
            // the field's ContextMenu, not the box's: a right click, the menu key, Shift+F10
            box.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right && session.HasContextMenu) session.OpenContextMenu(); };
            showPassword();
            box.Disposed += (s, e) => noMenu.Dispose();
            box.TextChanged += (s, e) => session.SetText(box.Text);
            // the program changed the field (the next row of a list), or shows or hides the password: the box shows it,
            // after the event that did it
            session.FieldChanged += (s, e) => BeginInvoke((Action)(() =>
            {
                if (nativeSession != session || nativeBox != box || box.IsDisposed) return;
                string now = session.Text ?? "";
                if (box.Text != now) box.Text = now;
                showPassword();
                box.Select(Math.Min(session.SelectionStart, box.TextLength), session.SelectionLength);
            }));
            box.PreviewKeyDown += (s, e) => { if (e.KeyCode == Keys.Tab) e.IsInputKey = true; };   // Tab moves in the figure, not in the form
            box.KeyDown += (s, e) =>
            {
                if (password && ((e.Control && (e.KeyCode == Keys.C || e.KeyCode == Keys.X || e.KeyCode == Keys.Insert)) || (e.Shift && e.KeyCode == Keys.Delete)))
                    e.SuppressKeyPress = e.Handled = true;   // not copied, not cut
                else if ((e.KeyCode == Keys.Apps || (e.Shift && e.KeyCode == Keys.F10)) && session.HasContextMenu)
                {
                    session.OpenContextMenu();
                    e.SuppressKeyPress = e.Handled = true;
                }
                else if (e.KeyCode == Keys.Enter) { session.Submit(); e.SuppressKeyPress = true; }
                else if ((e.Control || e.Alt || (e.KeyCode >= Keys.F1 && e.KeyCode <= Keys.F12))
                    && session.Shortcut(ToKey(e.KeyCode), (e.Control ? AtlasPlot.Interactivity.Modifiers.Control : AtlasPlot.Interactivity.Modifiers.None) | (e.Alt ? AtlasPlot.Interactivity.Modifiers.Alt : AtlasPlot.Interactivity.Modifiers.None) | (e.Shift ? AtlasPlot.Interactivity.Modifiers.Shift : AtlasPlot.Interactivity.Modifiers.None)))
                    e.SuppressKeyPress = e.Handled = true;   // a command of the figure (Ctrl+S), what was typed written first
                else if (e.KeyCode == Keys.Up && session.SendKey(Key.Up)) e.SuppressKeyPress = e.Handled = true;
                else if (e.KeyCode == Keys.Down && session.SendKey(Key.Down)) e.SuppressKeyPress = e.Handled = true;
                else if (e.KeyCode == Keys.Escape) { if (!session.SendKey(Key.Escape)) session.End(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Tab) { if (!LeaveOnTab(!e.Shift)) session.MoveFocus(!e.Shift); e.SuppressKeyPress = e.Handled = true; }
            };
            box.LostFocus += (s, e) => session.End();
            session.Ended += (s, e) => BeginInvoke((Action)(() => { if (nativeSession == session) EndNativeEdit(); }));
            nativeBox = box;
            nativeSession = session;
            PlaceNativeEdit();
            surface.Controls.Add(box);
            box.BringToFront();
            box.Focus();
            box.Select(Math.Min(session.SelectionStart, box.TextLength), session.SelectionLength);
        }

        private void PlaceNativeEdit()
        {
            if (nativeBox == null || nativeSession == null) return;
            ScottPlot.PixelRect r = nativeSession.Rect;
            int h = nativeBox.PreferredHeight;
            var bounds = new Rectangle((int)Math.Round(r.Left * dpiScale), (int)Math.Round((r.Top + r.Bottom) / 2 * dpiScale - h / 2f), Math.Max(10, (int)Math.Round(r.Width * dpiScale)), h);
            if (nativeBox.Bounds != bounds) nativeBox.Bounds = bounds;
        }

        private void EndNativeEdit()
        {
            TextBox box = nativeBox;
            nativeBox = null;
            nativeSession = null;
            if (box == null) return;
            if (box.Parent != null) box.Parent.Controls.Remove(box);
            box.Dispose();
            surface.Focus();
        }

        #endregion

        private void FallBackToSkia(Exception reason)
        {
            LastRenderError = reason;
            FallbackReason = reason.Message;
            System.Diagnostics.Trace.WriteLine("AtlasPlot: OpenGL unavailable, drawing with Skia: " + reason.Message);
            BeginInvoke((Action)(() => CreateSurface(false)));
        }

        private void PaintSkia(Graphics graphics, Size size)
        {
            Size figureSize = FigureSize(size);
            int w = figureSize.Width, h = figureSize.Height;
            if (w <= 0 || h <= 0) return;
            if (host.IsExporting && skiaFrame != null) { graphics.DrawImageUnscaled(skiaFrame, 0, 0); return; }
            try
            {
                int fw = ToScreen(w), fh = ToScreen(h);   // the frame, at the screen's resolution
                if (skiaFrame == null || skiaFrame.Width != fw || skiaFrame.Height != fh)
                {
                    if (skiaFrame != null) skiaFrame.Dispose();
                    skiaFrame = new Bitmap(fw, fh, PixelFormat.Format32bppPArgb);
                }
                BitmapData bits = skiaFrame.LockBits(new Rectangle(0, 0, fw, fh), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    var info = new SKImageInfo(fw, fh, SKColorType.Bgra8888, SKAlphaType.Premul);
                    using (SKSurface skia = SKSurface.Create(info, bits.Scan0, bits.Stride))
                    {
                        host.PrepareFrame();
                        skia.Canvas.Scale(dpiScale);
                        frameCache.Render(host, skia.Canvas, w, h, dpiScale);   // a blinking caret alone redraws only the caret
                        skia.Canvas.Flush();
                    }
                }
                finally { skiaFrame.UnlockBits(bits); }
                OnSkiaFrame();
                PaintUnderFrame(graphics, size);
                graphics.DrawImageUnscaled(skiaFrame, 0, 0);
                FrameDone();
            }
            catch (Exception ex)
            {
                // an exception escaping a Paint handler makes WinForms draw a red cross and never paint again
                LastRenderError = ex;
                System.Diagnostics.Trace.WriteLine("AtlasPlot: frame failed: " + ex);
            }
        }

        private readonly SkiaFrameCache frameCache = new SkiaFrameCache();

        private void PaintOpenGL(GlSurface gl)
        {
            Size size = FigureSize(gl.ClientSize);
            int w = size.Width, h = size.Height;
            if (w <= 0 || h <= 0 || host.IsExporting) return;
            using (WglContext.Keep())
            {
                try
                {
                    gl.MakeCurrent();
                    // the renderer's GL objects belong to the context it was created in; WinForms recreates a
                    // control's handle (and GLControl its context) in some cases, such as moving it to a new parent
                    if (glRenderer == null || !ReferenceEquals(glRendererContext, gl.Context))
                    {
                        if (!GL.IsLoaded) GL.Load(WglContext.GetProcAddress);
                        string version = GL.GetString(0x1F02) ?? "";
                        int major;
                        if (!int.TryParse(version.Split('.')[0], out major) || major < 3 || version.StartsWith("3.0") || version.StartsWith("3.1") || version.StartsWith("3.2"))
                            throw new NotSupportedException("OpenGL 3.3 is needed, the driver has " + version);
                        glRenderer = new GlFigureRenderer(WglContext.GetProcAddress);
                        glRendererContext = gl.Context;
                        RendererInfo = "OpenGL " + version + ", " + GL.GetString(0x1F01);
                    }
                    host.PrepareFrame();
                    glRenderer.PixelScale = gl.ClientSize.Height / (float)h;   // the 3D axes and the Skia layers at the screen's resolution
                    glRenderer.Render(host, w, h, 0);
                    gl.SwapBuffers();
                    // the swap paints over child windows: the native text box draws itself again on top
                    if (nativeBox != null) nativeBox.Refresh();
                    FrameDone();
                }
                catch (Exception ex)
                {
                    if (glRenderer == null || ex is NotSupportedException) { FallBackToSkia(ex); return; }
                    LastRenderError = ex;
                    System.Diagnostics.Trace.WriteLine("AtlasPlot: frame failed: " + ex);
                }
            }
        }

        // a video export draws its frames on the GPU when this control draws with OpenGL: on the export's thread, in the
        // surface's context, which the control leaves alone meanwhile (it does not paint while exporting)
        private Animations.IExportFrameRenderer CreateGlExportRenderer(Figure figure, int width, int height)
        {
            var gl = surface as GlSurface;
            if (gl == null || glRenderer == null || gl.IsDisposed || gl.Context == null) return null;   // Skia
            IGraphicsContext context = gl.Context;
            return new GlExportRenderer(figure, width, height,
                () => gl.MakeCurrent(),
                () => context.MakeCurrent(null),
                WglContext.GetProcAddress);
        }

        // the context dies with the surface's handle: free what can be freed, start over if the handle comes back
        private void ReleaseOpenGL(GlSurface gl)
        {
            if (glRenderer != null && gl.Context != null)
            {
                using (WglContext.Keep())
                {
                    try { gl.MakeCurrent(); glRenderer.Dispose(); }
                    catch (Exception) { }   // a closing form's context often can no longer be made current
                }
            }
            glRenderer = null;
            glRendererContext = null;
        }

        private static bool IsInDesigner()
        {
            return LicenseManager.UsageMode == LicenseUsageMode.Designtime;
        }

        /// <summary>Draws with Skia: double buffered, and every key reaches KeyDown.</summary>
        private sealed class SkiaSurface : Control
        {
            public SkiaSurface()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer
                         | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            }

            protected override bool IsInputKey(Keys keyData) { return true; }

            /// <summary>What a screen reader is given, made by the control the surface is in.</summary>
            public Func<Control, Action<AccessibleEvents, int>, AccessibleObject> Accessible;

            protected override AccessibleObject CreateAccessibilityInstance()
            {
                return Accessible == null ? base.CreateAccessibilityInstance() : Accessible(this, (e, child) => AccessibilityNotifyClients(e, child));
            }
        }

        /// <summary>The OpenGL surface: a GLControl (OpenGL 3.3, no multisampling: the 3D axes have their own) that lets every key reach KeyDown.</summary>
        private sealed class GlSurface : OpenTK.GLControl
        {
            public GlSurface() : base(new GraphicsMode(new ColorFormat(32), 24, 8, 0), 3, 3, GraphicsContextFlags.Default)
            {
                VSync = false;
            }

            // GLControl makes its new context current; give the thread its previous context back
            protected override void OnHandleCreated(EventArgs e)
            {
                using (WglContext.Keep()) base.OnHandleCreated(e);
            }

            protected override bool IsInputKey(Keys keyData) { return true; }

            /// <summary>What a screen reader is given, made by the control the surface is in.</summary>
            public Func<Control, Action<AccessibleEvents, int>, AccessibleObject> Accessible;

            protected override AccessibleObject CreateAccessibilityInstance()
            {
                return Accessible == null ? base.CreateAccessibilityInstance() : Accessible(this, (e, child) => AccessibilityNotifyClients(e, child));
            }
        }

        #endregion

        #region Input

        private void HookInput(Control c, Func<Point> offset = null)
        {
            // the pixel of the figure under the mouse: a part of the figure shown by another control is offset
            Func<MouseEventArgs, Pixel> at = e =>
            {
                Point o = offset == null ? Point.Empty : offset();
                return new Pixel((e.X + o.X) / dpiScale, (e.Y + o.Y) / dpiScale);
            };
            c.MouseDown += (s, e) =>
            {
                if (offset == null) { if (TakesFocus) c.Focus(); }
                else if (surface != null) surface.Focus();
                // the edges of a borderless form resize it (when the figure's title bar replaces the form's)
                Interactivity.WindowEdge? edge = e.Button == MouseButtons.Left && offset == null ? EdgeAt(c, e.Location) : null;
                if (edge.HasValue)
                {
                    host.Window.BeginResize(edge.Value);
                    return;
                }
                Pixel p = at(e);
                if (e.Button == MouseButtons.Left) Send(new UA.LeftMouseDown(p));
                else if (e.Button == MouseButtons.Right) Send(new UA.RightMouseDown(p));
                else if (e.Button == MouseButtons.Middle) Send(new UA.MiddleMouseDown(p));
            };
            c.MouseUp += (s, e) =>
            {
                Pixel p = at(e);
                if (e.Button == MouseButtons.Left) Send(new UA.LeftMouseUp(p));
                else if (e.Button == MouseButtons.Right) Send(new UA.RightMouseUp(p));
                else if (e.Button == MouseButtons.Middle) Send(new UA.MiddleMouseUp(p));
            };
            c.MouseMove += (s, e) =>
            {
                if (offset == null && UpdateResizeCursor(c, e.Location)) return;
                Send(new UA.MouseMove(at(e)));
            };
            c.MouseLeave += (s, e) => Send(new UA.MouseLeave());
            c.MouseWheel += (s, e) =>
            {
                Pixel p = at(e);
                Send(e.Delta > 0 ? (IUserAction)new UA.MouseWheelUp(p) : new UA.MouseWheelDown(p));
            };
            c.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && fullscreenForm != null) { ToggleFullscreen(); return; }
                if (e.KeyCode == Keys.Tab && !e.Control && !e.Alt && LeaveOnTab(!e.Shift)) { e.Handled = true; return; }
                Key key = ToKey(e.KeyCode);
                if (key != null) Send(new UA.KeyDown(key));
            };
            c.KeyPress += (s, e) =>
            {
                // the typed character, after the keyboard layout: for a text box in the figure
                if (!char.IsControl(e.KeyChar)) Send(new UA.TextInput(e.KeyChar.ToString()));
            };
            c.KeyUp += (s, e) =>
            {
                Key key = ToKey(e.KeyCode);
                if (key != null) Send(new UA.KeyUp(key));
            };
            c.LostFocus += (s, e) => host.Input.Reset();
        }

        private void Send(IUserAction action)
        {
            // a mouse action carries the modifiers held now, even if their key presses went elsewhere
            if (action is IMouseAction)
            {
                Keys m = Control.ModifierKeys;
                host.Send(action, (m & Keys.Shift) != 0, (m & Keys.Control) != 0, (m & Keys.Alt) != 0);
            }
            else host.Send(action);
        }

        private static Key ToKey(Keys keys)
        {
            switch (keys)
            {
                case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey: return Key.Shift;
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey: return Key.Control;
                case Keys.Menu: case Keys.LMenu: case Keys.RMenu: return Key.Alt;
                case Keys.Escape: return Key.Escape;
                case Keys.Enter: return Key.Enter;
                case Keys.Space: return Key.Space;
                case Keys.Home: return Key.Home;
                case Keys.Delete: return Key.Delete;
                case Keys.Back: return Key.Back;
                case Keys.Left: return Key.Left;
                case Keys.Right: return Key.Right;
                case Keys.Up: return Key.Up;
                case Keys.Down: return Key.Down;
            }
            if (keys >= Keys.A && keys <= Keys.Z) return Key.Character((char)('A' + (keys - Keys.A)));
            if (keys >= Keys.D0 && keys <= Keys.D9) return Key.Character((char)('0' + (keys - Keys.D0)));
            if (keys >= Keys.NumPad0 && keys <= Keys.NumPad9) return Key.Character((char)('0' + (keys - Keys.NumPad0)));
            return new Key(keys.ToString());
        }

        #endregion

        #region Context menu

        private void ShowMenu(ContextMenuEventArgs e)
        {
            var menu = new ContextMenuStrip();
            foreach (AtlasPlot.Controls.MenuItem item in e.Items)
            {
                if (item == null || string.IsNullOrEmpty(item.Header) || item.Header == "-") { menu.Items.Add(new ToolStripSeparator()); continue; }
                AtlasPlot.Controls.MenuItem captured = item;
                var entry = new ToolStripMenuItem(item.Header) { Enabled = item.IsEnabled };
                entry.Click += (s, a) =>
                {
                    captured.Invoke();
                    surface.Invalidate();
                };
                menu.Items.Add(entry);
            }
            menu.Closed += (s, a) => BeginInvoke((Action)menu.Dispose);
            menu.Show(surface, new Point((int)(e.Pixel.X * dpiScale), (int)(e.Pixel.Y * dpiScale)));
        }

        /// <summary>Asks for a file name and saves the figure at the control's size at 100%: PNG, JPEG, SVG or PDF by the extension.</summary>
        public void SaveImageWithDialog()
        {
            using (var dialog = new SaveFileDialog
            {
                Title = Localization.Get("Save image"),
                Filter = Localization.Get("PNG image") + " (*.png)|*.png|" + Localization.Get("JPEG image") + " (*.jpg)|*.jpg|" + Localization.Get("SVG vector image") + " (*.svg)|*.svg|" + Localization.Get("PDF document") + " (*.pdf)|*.pdf",
                FileName = "figure.png",
            })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                SaveImage(dialog.FileName);
            }
        }

        private static Cursor ToCursor(FigureCursor cursor)
        {
            switch (cursor)
            {
                case FigureCursor.Cross: return Cursors.Cross;
                case FigureCursor.Move: return Cursors.SizeAll;
                case FigureCursor.SizeNS: return Cursors.SizeNS;
                case FigureCursor.SizeWE: return Cursors.SizeWE;
                case FigureCursor.SizeNWSE: return Cursors.SizeNWSE;
                case FigureCursor.SizeNESW: return Cursors.SizeNESW;
                case FigureCursor.Rotate: return Cursors.Hand;
                case FigureCursor.Text: return Cursors.IBeam;
                case FigureCursor.Hand: return Cursors.Hand;
                case FigureCursor.No: return Cursors.No;
                default: return Cursors.Default;
            }
        }

        /// <summary>Saves the figure at the control's size at 100%: PNG, JPEG, SVG or PDF by the extension of <paramref name="path"/>.</summary>
        public void SaveImage(string path)
        {
            Size size = ToFigure(surface.ClientSize);
            int w = Math.Max(1, size.Width), h = Math.Max(1, size.Height);
            host.SaveImage(path, w, h);
        }

        /// <summary>Copies the figure to the clipboard as an image, at the control's size at 100%.</summary>
        public void CopyImage()
        {
            Size size = ToFigure(surface.ClientSize);
            int w = Math.Max(1, size.Width), h = Math.Max(1, size.Height);
            using (SKImage image = Figure.GetImage(w, h))
            using (SKData png = image.Encode(SKEncodedImageFormat.Png, 100))
            using (var stream = new MemoryStream(png.ToArray()))
            using (var bitmap = new Bitmap(stream))
                Clipboard.SetImage(bitmap);
        }

        #endregion

        #region Animation players

        /// <summary>
        /// Asks for a file name and exports the animation of <paramref name="overlay"/>'s player at the control's
        /// size: MP4 or GIF by the extension. The control is frozen meanwhile, with the progress shown over it.
        /// </summary>
        public void ExportAnimationWithDialog(PlayerOverlay overlay)
        {
            if (overlay == null || host.IsExporting) return;
            using (var dialog = new SaveFileDialog
            {
                Title = Localization.Get("Export animation"),
                Filter = Localization.Get("MP4 video") + " (*.mp4)|*.mp4|" + Localization.Get("Animated GIF") + " (*.gif)|*.gif",
                FileName = "animation.mp4",
            })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                var unused = ExportAnimationAsync(overlay, dialog.FileName);
            }
        }

        /// <summary>
        /// Exports the animation of <paramref name="overlay"/>'s player to <paramref name="path"/> at the control's
        /// size, on a background thread: the control keeps its last frame and ignores input until it is done. A failure
        /// is also shown in a message box.
        /// </summary>
        public System.Threading.Tasks.Task ExportAnimationAsync(PlayerOverlay overlay, string path)
        {
            System.Threading.Tasks.Task export = host.ExportAsync(overlay, path, ToFigure(surface.ClientSize).Width, ToFigure(surface.ClientSize).Height, a => BeginInvoke(a));
            export.ContinueWith(t => BeginInvoke((Action)(() =>
                    MessageBox.Show(FindForm(), "The export failed:\n" + t.Exception.GetBaseException().Message, "Export",
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning))),
                    System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
            return export;
        }

        private Label exportLabel;

        /// <summary>Stops the running animation export, if any (Escape or a click on its progress does it too); the file begun is deleted.</summary>
        public void CancelExport() { host.CancelExport(); }

        // the progress of an export, in a small label over the frozen frame (the figure belongs to the export meanwhile,
        // and an OpenGL surface cannot draw at all, so it is a child window of its own)
        private void ShowExportProgress()
        {
            if (!host.IsExporting)
            {
                if (exportLabel != null) exportLabel.Visible = false;
                return;
            }
            if (surface == null) return;
            if (exportLabel == null)
            {
                exportLabel = new Label
                {
                    AutoSize = true,
                    BackColor = System.Drawing.Color.FromArgb(40, 40, 40),
                    ForeColor = System.Drawing.Color.White,
                    Padding = new Padding(12, 6, 12, 6),
                    Font = new System.Drawing.Font("Segoe UI", 10f),
                    Cursor = Cursors.Hand,
                };
                exportLabel.Click += (s, e) => host.CancelExport();   // a click on the progress cancels the export
            }
            if (exportLabel.Parent != surface) surface.Controls.Add(exportLabel);
            exportLabel.Text = host.ExportProgressText;
            exportLabel.Location = new System.Drawing.Point(
                Math.Max(0, (surface.ClientSize.Width - exportLabel.Width) / 2),
                Math.Max(0, surface.ClientSize.Height - exportLabel.Height - 16));
            exportLabel.Visible = true;
            exportLabel.BringToFront();
        }

        /// <summary>Shows the control alone on the whole screen, or puts it back (Escape also leaves).</summary>
        public void ToggleFullscreen()
        {
            if (fullscreenForm == null)
            {
                fullscreenParent = Parent;
                if (fullscreenParent == null) return;
                fullscreenIndex = fullscreenParent.Controls.GetChildIndex(this);
                fullscreenDock = Dock;
                fullscreenForm = new Form
                {
                    FormBorderStyle = FormBorderStyle.None,
                    WindowState = FormWindowState.Maximized,
                    ShowInTaskbar = false,
                    BackColor = System.Drawing.Color.Black,
                    Text = FindForm() != null ? FindForm().Text : "",
                };
                fullscreenParent.Controls.Remove(this);
                Dock = DockStyle.Fill;
                fullscreenForm.Controls.Add(this);
                fullscreenForm.FormClosing += (s, e) => { if (fullscreenForm != null) { e.Cancel = true; ToggleFullscreen(); } };
                fullscreenForm.Show(fullscreenParent.FindForm());
                SetFullscreenFlag(true);
            }
            else
            {
                Form form = fullscreenForm;
                fullscreenForm = null;
                form.Controls.Remove(this);
                Dock = fullscreenDock;
                fullscreenParent.Controls.Add(this);
                fullscreenParent.Controls.SetChildIndex(this, fullscreenIndex);
                form.Dispose();
                SetFullscreenFlag(false);
            }
            surface.Focus();
            surface.Invalidate();
        }

        private void SetFullscreenFlag(bool on)
        {
            host.SetFullscreen(on);
        }

        #endregion
    }
}
