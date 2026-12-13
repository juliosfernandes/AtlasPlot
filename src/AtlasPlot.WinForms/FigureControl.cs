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

namespace AtlasPlot.WinForms
{
    /// <summary>How a <see cref="FigureControl"/> draws its figure.</summary>
    public enum FigureRendering
    {
        /// <summary>OpenGL when the machine has OpenGL 3.3, otherwise Skia (the default).</summary>
        Auto,

        /// <summary>
        /// 3D axes on the GPU, everything else drawn by Skia and composited as textures. Falls back to Skia, with
        /// <see cref="FigureControl.LastRenderError"/> telling why, if OpenGL 3.3 is not available.
        /// </summary>
        OpenGL,

        /// <summary>Everything with Skia on the CPU, the same drawing as the image files. Works everywhere.</summary>
        Skia,
    }

    /// <summary>
    /// Windows Forms control that shows a <see cref="AtlasPlot.Figure"/>: one control for 2D, 3D and mixed figures,
    /// interactive (mouse and keyboard go to <see cref="Input"/>, the figure's <see cref="UserInputProcessor"/>), with
    /// a context menu, and animation players (<see cref="PlayerOverlay"/>) that play, export and go fullscreen.
    /// The OpenGL surface (OpenTK's GLControl) is a private child: projects that use the control need no reference to
    /// OpenTK, only its DLLs next to the executable.
    /// </summary>
    [ToolboxItem(true)]
    public class FigureControl : UserControl
    {
        private readonly Timer timer = new Timer { Interval = 15 };
        private Control surface;
        private Figure figure;
        private GlFigureRenderer glRenderer;
        private IGraphicsContext glRendererContext;
        private Bitmap skiaFrame;
        private ContextMenuEventArgs pendingMenu;
        private Form fullscreenForm;
        private Control fullscreenParent;
        private int fullscreenIndex;
        private DockStyle fullscreenDock;
        private volatile bool exporting;

        /// <summary>A control showing an empty figure, drawn with OpenGL where available (<see cref="FigureRendering.Auto"/>).</summary>
        public FigureControl()
            : this(FigureRendering.Auto)
        {
        }

        /// <summary>A control showing an empty figure, drawn as <paramref name="rendering"/> says.</summary>
        public FigureControl(FigureRendering rendering)
        {
            Rendering = rendering;
            BackColor = System.Drawing.Color.White;
            Figure = new Figure();
            CreateSurface(rendering != FigureRendering.Skia && !IsInDesigner());
            timer.Tick += (s, e) => Tick();
            timer.Start();
        }

        /// <summary>The figure shown. Setting it gives it a new <see cref="Input"/> processor.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Figure Figure
        {
            get { return figure; }
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                figure = value;
                if (Input != null) Input.ContextMenuRequested -= OnContextMenuRequested;
                Input = new UserInputProcessor(value);
                Input.ContextMenuRequested += OnContextMenuRequested;
                if (surface != null) Input.SetSize(surface.ClientSize.Width, surface.ClientSize.Height);
                Refresh();
            }
        }

        /// <summary>The figure's input processor: bindings, responses, events (see the Interaction docs).</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public UserInputProcessor Input { get; private set; }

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

        /// <summary>Shows the context menu on right click (default true): the figure's items plus save and copy.</summary>
        [DefaultValue(true)]
        public bool ShowContextMenu { get; set; } = true;

        /// <summary>Schedules a repaint (call it after changing the figure).</summary>
        public override void Refresh()
        {
            if (surface != null) surface.Invalidate();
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
                    var gl = new GlSurface();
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
                var skia = new SkiaSurface();
                skia.Paint += (s, e) => PaintSkia(e.Graphics, skia.ClientSize);
                surface = skia;
                RendererInfo = "Skia";
            }
            surface.Dock = DockStyle.Fill;
            surface.Resize += (s, e) =>
            {
                Input.SetSize(surface.ClientSize.Width, surface.ClientSize.Height);
                surface.Invalidate();
            };
            HookInput(surface);
            Controls.Add(surface);
        }

        private void FallBackToSkia(Exception reason)
        {
            LastRenderError = reason;
            System.Diagnostics.Trace.WriteLine("AtlasPlot: OpenGL unavailable, drawing with Skia: " + reason.Message);
            BeginInvoke((Action)(() => CreateSurface(false)));
        }

        private void PaintSkia(Graphics graphics, Size size)
        {
            int w = size.Width, h = size.Height;
            if (w <= 0 || h <= 0) return;
            if (exporting && skiaFrame != null) { graphics.DrawImageUnscaled(skiaFrame, 0, 0); return; }
            try
            {
                if (skiaFrame == null || skiaFrame.Width != w || skiaFrame.Height != h)
                {
                    if (skiaFrame != null) skiaFrame.Dispose();
                    skiaFrame = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                }
                BitmapData bits = skiaFrame.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
                    using (SKSurface skia = SKSurface.Create(info, bits.Scan0, bits.Stride))
                    {
                        SkiaBackend.Render(Figure, skia.Canvas, w, h);
                        skia.Canvas.Flush();
                    }
                }
                finally { skiaFrame.UnlockBits(bits); }
                graphics.DrawImageUnscaled(skiaFrame, 0, 0);
                LastRenderError = null;
            }
            catch (Exception ex)
            {
                // an exception escaping a Paint handler makes WinForms draw a red cross and never paint again
                LastRenderError = ex;
                System.Diagnostics.Trace.WriteLine("AtlasPlot: frame failed: " + ex);
            }
        }

        private void PaintOpenGL(GlSurface gl)
        {
            int w = gl.ClientSize.Width, h = gl.ClientSize.Height;
            if (w <= 0 || h <= 0 || exporting) return;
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
                    glRenderer.Render(Figure, w, h, 0);
                    gl.SwapBuffers();
                    LastRenderError = null;
                }
                catch (Exception ex)
                {
                    if (glRenderer == null || ex is NotSupportedException) { FallBackToSkia(ex); return; }
                    LastRenderError = ex;
                    System.Diagnostics.Trace.WriteLine("AtlasPlot: frame failed: " + ex);
                }
            }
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
        }

        #endregion

        #region Input

        private void HookInput(Control c)
        {
            c.MouseDown += (s, e) =>
            {
                c.Focus();
                Pixel p = new Pixel(e.X, e.Y);
                if (e.Button == MouseButtons.Left) Send(new UA.LeftMouseDown(p));
                else if (e.Button == MouseButtons.Right) Send(new UA.RightMouseDown(p));
                else if (e.Button == MouseButtons.Middle) Send(new UA.MiddleMouseDown(p));
            };
            c.MouseUp += (s, e) =>
            {
                Pixel p = new Pixel(e.X, e.Y);
                if (e.Button == MouseButtons.Left) Send(new UA.LeftMouseUp(p));
                else if (e.Button == MouseButtons.Right) Send(new UA.RightMouseUp(p));
                else if (e.Button == MouseButtons.Middle) Send(new UA.MiddleMouseUp(p));
            };
            c.MouseMove += (s, e) => Send(new UA.MouseMove(new Pixel(e.X, e.Y)));
            c.MouseLeave += (s, e) => Send(new UA.MouseLeave());
            c.MouseWheel += (s, e) =>
            {
                Pixel p = new Pixel(e.X, e.Y);
                Send(e.Delta > 0 ? (IUserAction)new UA.MouseWheelUp(p) : new UA.MouseWheelDown(p));
            };
            c.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && fullscreenForm != null) { ToggleFullscreen(); return; }
                Key key = ToKey(e.KeyCode);
                if (key != null) Send(new UA.KeyDown(key));
            };
            c.KeyUp += (s, e) =>
            {
                Key key = ToKey(e.KeyCode);
                if (key != null) Send(new UA.KeyUp(key));
            };
            c.LostFocus += (s, e) => { if (Input != null) Input.Reset(); };
        }

        private void Send(IUserAction action)
        {
            if (exporting || Input == null) return;
            pendingMenu = null;
            bool redraw = Input.Process(action);
            if (redraw) surface.Invalidate();
            if (pendingMenu != null && ShowContextMenu) ShowMenu(pendingMenu);
            pendingMenu = null;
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

        // players advance on a timer; the control redraws when one moved or its bar changed
        private void Tick()
        {
            if (exporting || figure == null || !Visible) return;
            bool redraw = false;
            foreach (PlayerOverlay overlay in figure.Elements.OfType<PlayerOverlay>())
            {
                if (!overlay.IsVisible) continue;
                redraw |= overlay.Player.Update();
                redraw |= overlay.NeedsRedraw();
                EnsureHooked(overlay);
            }
            if (redraw) surface.Invalidate();
        }

        #endregion

        #region Context menu

        // the figure's items are collected while the right click is processed; the menu opens once every handler ran
        private void OnContextMenuRequested(object sender, ContextMenuEventArgs e)
        {
            e.Items.Add(new FigureMenuItem("Save image…", SaveImageWithDialog));
            e.Items.Add(new FigureMenuItem("Copy image", CopyImage));
            PlayerOverlay overlay = figure.Elements.OfType<PlayerOverlay>().FirstOrDefault(o => o.IsVisible);
            if (overlay != null) e.Items.Add(new FigureMenuItem("Export animation…", () => ExportAnimationWithDialog(overlay)));
            pendingMenu = e;
        }

        private void ShowMenu(ContextMenuEventArgs e)
        {
            var menu = new ContextMenuStrip();
            foreach (FigureMenuItem item in e.Items)
            {
                if (item == null || string.IsNullOrEmpty(item.Text) || item.Text == "-") { menu.Items.Add(new ToolStripSeparator()); continue; }
                FigureMenuItem captured = item;
                var entry = new ToolStripMenuItem(item.Text) { Enabled = item.IsEnabled };
                entry.Click += (s, a) =>
                {
                    if (captured.OnClick != null) captured.OnClick();
                    surface.Invalidate();
                };
                menu.Items.Add(entry);
            }
            menu.Closed += (s, a) => BeginInvoke((Action)menu.Dispose);
            menu.Show(surface, new Point((int)e.Pixel.X, (int)e.Pixel.Y));
        }

        /// <summary>Asks for a file name and saves the figure at the control's size: PNG, JPEG, SVG or PDF by the extension.</summary>
        public void SaveImageWithDialog()
        {
            using (var dialog = new SaveFileDialog
            {
                Title = "Save image",
                Filter = "PNG image (*.png)|*.png|JPEG image (*.jpg)|*.jpg|SVG vector image (*.svg)|*.svg|PDF document (*.pdf)|*.pdf",
                FileName = "figure.png",
            })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                SaveImage(dialog.FileName);
            }
        }

        /// <summary>Saves the figure at the control's size: PNG, JPEG, SVG or PDF by the extension of <paramref name="path"/>.</summary>
        public void SaveImage(string path)
        {
            int w = Math.Max(1, surface.ClientSize.Width), h = Math.Max(1, surface.ClientSize.Height);
            switch ((Path.GetExtension(path) ?? "").ToLowerInvariant())
            {
                case ".svg": Figure.SaveSvg(path, w, h); break;
                case ".pdf": Figure.SavePdf(path, w, h); break;
                case ".jpg": case ".jpeg": Figure.SaveJpeg(path, w, h); break;
                default: Figure.SavePng(path, w, h); break;
            }
        }

        /// <summary>Copies the figure to the clipboard as an image, at the control's size.</summary>
        public void CopyImage()
        {
            int w = Math.Max(1, surface.ClientSize.Width), h = Math.Max(1, surface.ClientSize.Height);
            using (SKImage image = Figure.GetImage(w, h))
            using (SKData png = image.Encode(SKEncodedImageFormat.Png, 100))
            using (var stream = new MemoryStream(png.ToArray()))
            using (var bitmap = new Bitmap(stream))
                Clipboard.SetImage(bitmap);
        }

        #endregion

        #region Animation players

        private readonly System.Collections.Generic.HashSet<PlayerOverlay> hooked = new System.Collections.Generic.HashSet<PlayerOverlay>();

        private void EnsureHooked(PlayerOverlay overlay)
        {
            if (!hooked.Add(overlay)) return;
            overlay.ExportRequested += (s, e) => ExportAnimationWithDialog(overlay);
            overlay.FullscreenRequested += (s, e) => ToggleFullscreen();
        }

        /// <summary>
        /// Asks for a file name and exports the animation of <paramref name="overlay"/>'s player at the control's
        /// size: MP4 or GIF by the extension. The control is frozen meanwhile, with the progress on the player bar.
        /// </summary>
        public void ExportAnimationWithDialog(PlayerOverlay overlay)
        {
            if (overlay == null || exporting) return;
            using (var dialog = new SaveFileDialog
            {
                Title = "Export animation",
                Filter = "MP4 video (*.mp4)|*.mp4|Animated GIF (*.gif)|*.gif",
                FileName = "animation.mp4",
            })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                ExportAnimation(overlay, dialog.FileName);
            }
        }

        /// <summary>
        /// Exports the animation of <paramref name="overlay"/>'s player to <paramref name="path"/> at the control's
        /// size, on a background thread: the control keeps its last frame and ignores input until it is done.
        /// </summary>
        public void ExportAnimation(PlayerOverlay overlay, string path)
        {
            if (overlay == null) throw new ArgumentNullException(nameof(overlay));
            if (exporting) throw new InvalidOperationException("An export is already running.");
            int w = Math.Max(2, surface.ClientSize.Width), h = Math.Max(2, surface.ClientSize.Height);
            AnimationPlayer player = overlay.Player;
            bool wasPlaying = player.IsPlaying;
            if (wasPlaying) player.Pause();
            exporting = true;
            System.Threading.Tasks.Task.Run(() =>
            {
                Exception error = null;
                try
                {
                    player.Export(path, w, h, f => BeginInvoke((Action)(() =>
                    {
                        overlay.Status = string.Format("Exporting… {0:0}%", 100 * f);
                    })));
                }
                catch (Exception ex) { error = ex; }
                BeginInvoke((Action)(() =>
                {
                    exporting = false;
                    overlay.Status = null;
                    if (wasPlaying) player.Play();
                    surface.Invalidate();
                    if (error != null)
                        MessageBox.Show(FindForm(), "The export failed:\n" + error.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }));
            });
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
            foreach (PlayerOverlay overlay in figure.Elements.OfType<PlayerOverlay>()) overlay.IsFullscreen = on;
        }

        #endregion
    }
}
