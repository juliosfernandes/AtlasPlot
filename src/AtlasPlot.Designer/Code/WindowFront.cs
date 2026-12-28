using System;
using System.Runtime.InteropServices;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// Brings a window of the designer to the front, with the keyboard, when the person acted in another program's window
    /// (VS Code, which gave the designer the click). Windows lets only the program the input went to change the window in
    /// front; joined for a moment to that program's input, the designer may.
    /// </summary>
    internal static class WindowFront
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr process);
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint from, uint to, bool attach);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

        /// <summary>Makes <paramref name="window"/> the window in front; true when it is.</summary>
        public static bool Bring(IntPtr window)
        {
            if (window == IntPtr.Zero) return false;
            IntPtr front = GetForegroundWindow();
            if (front == window) return true;
            uint mine = GetCurrentThreadId(), theirs = front == IntPtr.Zero ? 0 : GetWindowThreadProcessId(front, IntPtr.Zero);
            bool joined = theirs != 0 && theirs != mine && AttachThreadInput(mine, theirs, true);
            try
            {
                BringWindowToTop(window);
                SetForegroundWindow(window);
            }
            finally { if (joined) AttachThreadInput(mine, theirs, false); }
            return GetForegroundWindow() == window;
        }
    }
}
