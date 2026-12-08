using System;
using System.ComponentModel;
using System.Windows.Forms;
using OpenTK;
using OpenTK.Graphics;
using Plot3D.Interactivity;
using P3 = Plot3D;

namespace Plot3D.WinForms
{
    /// <summary>
    /// WinForms control that shows a <see cref="P3.Plot"/> with OpenGL (like ScottPlot.WinForms.FormsPlot). It is a
    /// <see cref="UserControl"/>: the OpenGL surface (OpenTK's GLControl) is a private child, so projects that use
    /// this control need no reference to OpenTK (its DLLs only have to be next to the executable). Mouse and keyboard
    /// events go to the <see cref="UserInputProcessor"/>; <see cref="Refresh"/> schedules a repaint.
    /// </summary>
    [ToolboxItem(true)]
    public class ControlPlot3D : UserControl, IPlotControl3D
    {
        /// <summary>MSAA samples requested by the parameterless constructor (the driver picks the closest supported).</summary>
        public static int DefaultSamples = 8;

        private readonly GlSurface gl;
        private IGraphicsContext backendContext;

        public ControlPlot3D()
            : this(DefaultSamples)
        {
        }

        /// <param name="samples">Multisample anti-aliasing samples (0 disables MSAA; lines then use GL line smoothing).</param>
        public ControlPlot3D(int samples)
        {
            Plot = new P3.Plot();
            UserInputProcessor = new UserInputProcessor(this);

            gl = new GlSurface(new GraphicsMode(new ColorFormat(32), 24, 8, samples)) { Dock = DockStyle.Fill, VSync = true };
            gl.Paint += (s, e) => RenderFrame();
            gl.Resize += (s, e) => gl.Invalidate();
            gl.HandleDestroyed += (s, e) => ReleaseGpu();
            gl.MouseDown += (s, e) => { gl.Focus(); var b = ToButton(e.Button); if (b != null) UserInputProcessor.ProcessMouseDown(ToPixel(e), b); };
            gl.MouseUp += (s, e) => { var b = ToButton(e.Button); if (b != null) UserInputProcessor.ProcessMouseUp(ToPixel(e), b); };
            gl.MouseMove += (s, e) => UserInputProcessor.ProcessMouseMove(ToPixel(e));
            gl.MouseLeave += (s, e) => UserInputProcessor.ProcessMouseLeave();
            gl.MouseWheel += (s, e) => UserInputProcessor.ProcessMouseWheel(ToPixel(e), e.Delta);
            gl.KeyDown += (s, e) => UserInputProcessor.ProcessKeyDown(ToKey(e.KeyCode));
            gl.KeyUp += (s, e) => UserInputProcessor.ProcessKeyUp(ToKey(e.KeyCode));
            gl.LostFocus += (s, e) => UserInputProcessor.ProcessLostFocus();
            Controls.Add(gl);
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public P3.Plot Plot { get; private set; }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public UserInputProcessor UserInputProcessor { get; private set; }

        /// <summary>The exception of the last frame that failed to draw, or null if the last frame succeeded.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Exception LastRenderError { get; private set; }

        /// <summary>Replaces the plot (the old one is disposed).</summary>
        public void Reset(P3.Plot plot)
        {
            if (plot == null) throw new ArgumentNullException(nameof(plot));
            var old = Plot;
            Plot = plot;
            if (old != null && gl.IsHandleCreated && !DesignMode && TryMakeCurrent()) old.Dispose();
            backendContext = null;   // the new plot gets its own backend on the next frame
            UserInputProcessor.Reset();
            gl.Invalidate();
        }

        /// <summary>Schedules a repaint.</summary>
        public override void Refresh()
        {
            gl.Invalidate();
        }

        void IPlotControl3D.Refresh()
        {
            gl.Invalidate();
        }

        /// <summary>Sends keyboard focus to the OpenGL surface, where keys are handled.</summary>
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            gl.Focus();
        }

        #region Rendering

        private static IntPtr opengl32;

        /// <summary>
        /// OpenGL function pointers of the GLControl's context. wglGetProcAddress does not return the OpenGL 1.1
        /// functions (glClear, glViewport, glDrawElements...), which are exported by opengl32.dll itself.
        /// </summary>
        private static IntPtr GetGlProcAddress(string name)
        {
            var context = (IGraphicsContextInternal)GraphicsContext.CurrentContext;
            IntPtr p = context.GetAddress(name);
            long v = p.ToInt64();
            if (v == 0 || v == 1 || v == 2 || v == 3 || v == -1)
            {
                if (opengl32 == IntPtr.Zero) opengl32 = LoadLibrary("opengl32.dll");
                p = GetProcAddress(opengl32, name);
            }
            return p;
        }

        [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr LoadLibrary(string fileName);

        [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Ansi, ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string procName);

        private void RenderFrame()
        {
            // a panel collapsed by a splitter (or a minimized form) has no pixels to draw
            if (DesignMode || gl.ClientSize.Width <= 0 || gl.ClientSize.Height <= 0) return;

            // An exception escaping a Paint handler makes WinForms draw a red cross and never paint the control
            // again, so a failed frame is recorded in LastRenderError and the next one tries again.
            try
            {
                gl.MakeCurrent();
                // The backend's GL objects belong to the context it was created in. WinForms recreates a control's
                // handle (and GLControl its context) in several situations, such as moving it to another parent;
                // a backend from an older context draws nothing, so start a new one (it re-uploads everything).
                if (Plot.RenderManager.Backend != null && !ReferenceEquals(backendContext, gl.Context))
                    Plot.RenderManager.Backend = null;   // its context is gone: nothing to delete
                if (Plot.RenderManager.Backend == null)
                {
                    Plot.RenderManager.Backend = new P3.Rendering.OpenGL.OpenGlBackend(GetGlProcAddress);   // loaded on the first frame
                    backendContext = gl.Context;
                }
                Plot.Render(gl.ClientSize.Width, gl.ClientSize.Height);
                gl.SwapBuffers();
                LastRenderError = null;
            }
            catch (Exception ex)
            {
                LastRenderError = ex;
                System.Diagnostics.Trace.WriteLine("Plot3D: frame failed: " + ex);
            }
        }

        /// <summary>
        /// The context dies with the surface's handle. Free the GPU resources if it can still be made current, and
        /// drop the backend either way: if the handle is created again (the control stays usable), drawing starts
        /// over in the new context. While a form closes the context often can no longer be made current; its GPU
        /// objects are freed with it, so that is not an error.
        /// </summary>
        private void ReleaseGpu()
        {
            if (DesignMode) return;
            if (gl.Context != null && TryMakeCurrent())
            {
                try { Plot.Dispose(); }
                catch (Exception ex) { System.Diagnostics.Trace.WriteLine("Plot3D: releasing GPU resources failed: " + ex); }
            }
            Plot.RenderManager.Backend = null;
            backendContext = null;
        }

        private bool TryMakeCurrent()
        {
            try
            {
                gl.MakeCurrent();
                return true;
            }
            catch (GraphicsContextException)
            {
                return false;
            }
        }

        #endregion

        #region Input

        private static Pixel ToPixel(MouseEventArgs e) { return new Pixel(e.X, e.Y); }

        private static MouseButton ToButton(MouseButtons button)
        {
            switch (button)
            {
                case MouseButtons.Left: return StandardMouseButtons.Left;
                case MouseButtons.Right: return StandardMouseButtons.Right;
                case MouseButtons.Middle: return StandardMouseButtons.Middle;
                default: return null;
            }
        }

        private static Key ToKey(Keys keys)
        {
            switch (keys)
            {
                case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey: return StandardKeys.Shift;
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey: return StandardKeys.Control;
                case Keys.Menu: case Keys.LMenu: case Keys.RMenu: return StandardKeys.Alt;
                case Keys.Escape: return StandardKeys.Escape;
                case Keys.Home: return StandardKeys.Home;
            }

            if (keys >= Keys.A && keys <= Keys.Z) return StandardKeys.Character((char)('A' + (keys - Keys.A)));
            if (keys >= Keys.D0 && keys <= Keys.D9) return StandardKeys.Character((char)('0' + (keys - Keys.D0)));
            if (keys >= Keys.NumPad0 && keys <= Keys.NumPad9) return StandardKeys.Character((char)('0' + (keys - Keys.NumPad0)));
            return new Key(keys.ToString());
        }

        /// <summary>The OpenGL surface: a GLControl (OpenGL 3.3) that lets every key reach KeyDown.</summary>
        private sealed class GlSurface : GLControl
        {
            public GlSurface(GraphicsMode mode) : base(mode, 3, 3, GraphicsContextFlags.Default) { }

            /// <summary>Lets arrow keys and similar reach KeyDown instead of moving focus.</summary>
            protected override bool IsInputKey(Keys keyData)
            {
                return true;
            }
        }

        #endregion
    }
}
