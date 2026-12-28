using System;
using System.Windows.Forms;

namespace AtlasPlot.Designer.SelfTest
{
    /// <summary>The end of a test mode that drove the designer's window.</summary>
    internal static class TestWindow
    {
        /// <summary>
        /// Takes the window away before the test returns from Main. Left open, the window is painted while the runtime shuts
        /// down: the main thread pumps its messages while the finalizer thread frees the Skia objects the paint draws with,
        /// and the process ends in an access violation inside the paint (0xC000041D, or 0xC0000374 for the heap). Dispose
        /// and not Close: Close asks whether to save a view with changes, and nobody is there to answer.
        /// </summary>
        public static void End(DesignerForm form)
        {
            if (form == null) return;
            try { form.View.Session.Host.CloseRunWindows(); } catch (Exception) { }
            try { form.Dispose(); } catch (Exception) { }
            try { form.View.Session.Host.Dispose(); } catch (Exception) { }
            Application.DoEvents();
        }
    }
}
