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

        /// <summary>Asks <paramref name="dialog"/> over this window, hidden again after.</summary>
        public T Ask<T>(Func<T> dialog)
        {
            // in front, with the keyboard: the dialog it owns opens there, and Esc and the keys go to it, not to the editor
            Code.WindowFront.Bring(Handle);
            try { return dialog(); }
            finally { if (form != null && !form.IsDisposed) form.Hide(); }
        }

        public void Dispose()
        {
            if (form != null) form.Dispose();
            form = null;
        }
    }
}
