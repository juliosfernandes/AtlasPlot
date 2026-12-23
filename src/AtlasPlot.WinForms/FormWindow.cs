using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using AtlasPlot.Interactivity;

namespace AtlasPlot.WinForms
{
    /// <summary>The form a <see cref="FigureControl"/> sits in, as the figure's window (<see cref="Figure.Window"/>).</summary>
    internal sealed class FormWindow : IFigureWindow
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 2;
        private const int WM_SYSCOMMAND = 0x112, SC_RESTORE = 0xF120;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly Control control;

        public FormWindow(Control control) { this.control = control; }

        private Form Form { get { return control.FindForm(); } }

        public bool IsMaximized
        {
            get
            {
                Form f = Form;
                return f != null && f.WindowState == FormWindowState.Maximized;
            }
        }

        public void BeginMove() { NonClientPress(HTCAPTION); }

        public void BeginResize(WindowEdge edge) { NonClientPress(HitCode(edge)); }

        internal static int HitCode(WindowEdge edge)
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

        // Windows moves or resizes the form as if its own border or title bar were pressed (with snapping), in a loop
        // of its own: run it after the mouse handler returns, so the figure is not held meanwhile
        private void NonClientPress(int code)
        {
            Form f = Form;
            if (f == null || !f.IsHandleCreated || !control.IsHandleCreated) return;
            control.BeginInvoke((Action)(() =>
            {
                if (Control.MouseButtons != MouseButtons.Left) return;   // released already
                ReleaseCapture();
                SendMessage(f.Handle, WM_NCLBUTTONDOWN, (IntPtr)code, IntPtr.Zero);
            }));
        }

        public void Minimize()
        {
            Form f = Form;
            if (f == null) return;
            // minimized already, its bar in an MDI parent restores it, to the size it had or maximized
            if (f.WindowState == FormWindowState.Minimized) SendMessage(f.Handle, WM_SYSCOMMAND, (IntPtr)SC_RESTORE, IntPtr.Zero);
            else f.WindowState = FormWindowState.Minimized;
        }

        public void ToggleMaximize()
        {
            Form f = Form;
            if (f == null) return;
            if (f.WindowState == FormWindowState.Maximized)
            {
                f.WindowState = FormWindowState.Normal;
                return;
            }
            if (f.FormBorderStyle == FormBorderStyle.None && f.TopLevel)   // an MDI child fills its parent, not a screen
            {
                // a borderless form would cover the taskbar: keep it to the working area of its screen
                Screen s = Screen.FromHandle(f.Handle);
                var bounds = new Rectangle(s.WorkingArea.X - s.Bounds.X, s.WorkingArea.Y - s.Bounds.Y, s.WorkingArea.Width, s.WorkingArea.Height);
                // MaximizedBounds is protected: set it on the form from outside
                System.Reflection.PropertyInfo property = typeof(Form).GetProperty("MaximizedBounds",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (property != null) property.SetValue(f, bounds, null);
            }
            f.WindowState = FormWindowState.Maximized;
        }

        public void Close()
        {
            Form f = Form;
            if (f != null) f.Close();
        }
    }
}
