using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AtlasPlot.WinForms
{
    /// <summary>The DPI Windows gives a window.</summary>
    internal static class ScreenDpi
    {
        private static bool perWindow = true;
        private static float system;

        /// <summary>
        /// The scale of the screen <paramref name="control"/> is on (1 at 96 dpi): that of its window from Windows 10 1607
        /// on, the system's before. Always 1 in a program that is not DPI aware.
        /// </summary>
        public static float ScaleOf(Control control)
        {
            if (perWindow)
            {
                try
                {
                    uint dpi = GetDpiForWindow(control.Handle);
                    if (dpi > 0) return dpi / 96f;
                }
                catch (EntryPointNotFoundException) { perWindow = false; }
            }
            if (system == 0) using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) system = g.DpiX / 96;
            return system;
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr window);
    }
}
