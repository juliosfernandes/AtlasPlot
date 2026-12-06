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

            MakeCurrent();
            if (Plot.RenderManager.Backend == null)
                Plot.RenderManager.Backend = new P3.Rendering.OpenGL.OpenGlBackend(GetGlProcAddress);   // loaded on the first frame
            Plot.Render(ClientSize.Width, ClientSize.Height);
            SwapBuffers();
            base.OnPaint(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (!DesignMode && Context != null)
            {
                MakeCurrent();
                Plot.Dispose();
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
