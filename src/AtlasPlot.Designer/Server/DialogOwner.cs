using System;
using System.Drawing;
using System.Windows.Forms;

namespace AtlasPlot.Designer.Server
{
    /// <summary>
    /// The owner of the server's dialogs: an invisible window of the exe itself, on top of the others and out of the task
    /// bar, moved to the screen of the mouse before each dialog, so a dialog never opens behind the code editor. Not the
    /// editor's window: if the exe ended with a dialog open, that window would stay disabled.
    /// </summary>
    internal sealed class DialogOwner : IWin32Window, IDisposable
    {
        private Form form;

        /// <summary>The window's handle (made and shown, invisible, on the screen of the mouse).</summary>
        public IntPtr Handle
        {
            get
            {
                if (form == null || form.IsDisposed)
                {
                    form = new Form
                    {
                        FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, TopMost = true, Opacity = 0,
                        StartPosition = FormStartPosition.Manual, Size = new Size(1, 1), Text = "AtlasPlot Designer",
                    };
                }
                Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
                form.Location = new Point(area.Left + area.Width / 2, area.Top + area.Height / 3);
                if (!form.Visible) form.Show();
                return form.Handle;
            }
        }

        /// <summary>
        /// Raised after a dialog closed while it was in front (the keyboard came back to this window): the code editor gives
        /// the keyboard back to the designer's tab. Not when the person had gone to another window meanwhile.
        /// </summary>
        public event EventHandler Closed;

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);

        /// <summary>Asks <paramref name="dialog"/> over this window, hidden again after.</summary>
        public T Ask<T>(Func<T> dialog)
        {
            // in front, with the keyboard: the dialog it owns opens there, and Esc and the keys go to it, not to the editor.
            // Windows may leave the keyboard on this window rather than the dialog: the dialog is brought in front as soon as
            // it is there (a timer runs in the dialog's own loop)
            IntPtr owner = Handle;
            Code.WindowFront.Bring(owner);
            int ticks = 0;
            var timer = new Timer { Interval = 50 };
            timer.Tick += (s, e) =>
            {
                const uint GW_ENABLEDPOPUP = 6;
                IntPtr popup = GetWindow(owner, GW_ENABLEDPOPUP);
                if ((popup != IntPtr.Zero && popup != owner && Code.WindowFront.Bring(popup)) || ++ticks >= 40) timer.Stop();
            };
            timer.Start();
            try { return dialog(); }
            finally
            {
                timer.Stop();
                timer.Dispose();
                bool front = Code.WindowFront.IsMine();   // before hiding this window, which the closed dialog left in front
                if (form != null && !form.IsDisposed) form.Hide();
                if (front && Closed != null) Closed(this, EventArgs.Empty);
            }
        }

        public void Dispose()
        {
            if (form != null) form.Dispose();
            form = null;
        }
    }
}
