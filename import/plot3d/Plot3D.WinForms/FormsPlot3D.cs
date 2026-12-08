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
    /// WinForms control that hosts a <see cref="P3.Plot"/> on an OpenTK <see cref="GLControl"/>
    /// (like ScottPlot.WinForms.FormsPlot). Mouse and keyboard events are forwarded to the
    /// <see cref="UserInputProcessor"/>; <see cref="Refresh"/> schedules a repaint.
    /// </summary>
    [ToolboxItem(true)]
    public class FormsPlot3D : GLControl, IPlotControl3D
    {
        /// <summary>MSAA samples requested by the parameterless constructor (the driver picks the closest supported).</summary>
        public static int DefaultSamples = 8;

        public FormsPlot3D()
            : this(DefaultSamples)
        {
        }

        /// <param name="samples">Multisample anti-aliasing samples (0 disables MSAA; lines then use GL line smoothing).</param>
        public FormsPlot3D(int samples)
            : base(new GraphicsMode(new ColorFormat(32), 24, 8, samples), 3, 3, GraphicsContextFlags.Default)
        {
            Plot = new P3.Plot();
            UserInputProcessor = new UserInputProcessor(this);
            VSync = true;
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public P3.Plot Plot { get; private set; }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public UserInputProcessor UserInputProcessor { get; private set; }

        /// <summary>Replaces the plot (the old one is disposed).</summary>
        public void Reset(P3.Plot plot)
        {
            if (plot == null) throw new ArgumentNullException(nameof(plot));
            var old = Plot;
            Plot = plot;
            if (old != null && IsHandleCreated && !DesignMode)
            {
                MakeCurrent();
                old.Dispose();
            }
            UserInputProcessor.Reset();
            Invalidate();
        }

        /// <summary>Requests an asynchronous repaint.</summary>
        void IPlotControl3D.Refresh()
        {
            Invalidate();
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

        protected override void OnPaint(PaintEventArgs e)
        {
            if (DesignMode)
            {
                base.OnPaint(e);
                return;
            }

            // a panel collapsed by a splitter (or a minimized form) has no pixels to draw
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                base.OnPaint(e);
                return;
            }

            // An exception escaping OnPaint makes WinForms draw a red cross and never paint the control again, so a
            // failed frame is recorded in LastRenderError and the next one tries again.
            try
            {
                MakeCurrent();
                // The backend's GL objects belong to the context it was created in. WinForms recreates a control's
                // handle (and GLControl its context) in several situations, such as moving it to another parent;
                // a backend from an older context draws nothing, so start a new one (it re-uploads everything).
                if (Plot.RenderManager.Backend != null && !ReferenceEquals(backendContext, Context))
                    Plot.RenderManager.Backend = null;   // its context is gone: nothing to delete
                if (Plot.RenderManager.Backend == null)
                {
                    Plot.RenderManager.Backend = new P3.Rendering.OpenGL.OpenGlBackend(GetGlProcAddress);   // loaded on the first frame
                    backendContext = Context;
                }
                Plot.Render(ClientSize.Width, ClientSize.Height);
                SwapBuffers();
                LastRenderError = null;
            }
            catch (Exception ex)
            {
                LastRenderError = ex;
                System.Diagnostics.Trace.WriteLine("Plot3D: frame failed: " + ex);
            }
            base.OnPaint(e);
        }

        /// <summary>The exception of the last frame that failed to draw, or null if the last frame succeeded.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Exception LastRenderError { get; private set; }

        private IGraphicsContext backendContext;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            // The context dies with the handle. Free the GPU resources while it is still current, and drop the
            // backend so that, if the handle is created again (the control stays usable), drawing starts over in
            // the new context instead of using a disposed backend.
            if (!DesignMode && Context != null)
            {
                MakeCurrent();
                Plot.Dispose();
                Plot.RenderManager.Backend = null;
                backendContext = null;
            }
            base.OnHandleDestroyed(e);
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            var button = ToButton(e.Button);
            if (button != null) UserInputProcessor.ProcessMouseDown(ToPixel(e), button);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var button = ToButton(e.Button);
            if (button != null) UserInputProcessor.ProcessMouseUp(ToPixel(e), button);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UserInputProcessor.ProcessMouseMove(ToPixel(e));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            UserInputProcessor.ProcessMouseLeave();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            UserInputProcessor.ProcessMouseWheel(ToPixel(e), e.Delta);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            UserInputProcessor.ProcessKeyDown(ToKey(e.KeyCode));
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            UserInputProcessor.ProcessKeyUp(ToKey(e.KeyCode));
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            UserInputProcessor.ProcessLostFocus();
        }

        /// <summary>Lets arrow keys and similar reach OnKeyDown instead of moving focus.</summary>
        protected override bool IsInputKey(Keys keyData)
        {
            return true;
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

        #endregion
    }
}
