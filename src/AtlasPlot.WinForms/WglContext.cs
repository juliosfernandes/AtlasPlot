using System;
using System.Runtime.InteropServices;
using OpenTK.Graphics;

namespace AtlasPlot.WinForms
{
    /// <summary>The WGL (Windows OpenGL) calls the control needs besides OpenTK's.</summary>
    internal static class WglContext
    {
        private static IntPtr opengl32;

        /// <summary>
        /// OpenGL function pointers of the current context. wglGetProcAddress does not return the OpenGL 1.1 functions
        /// (glClear, glViewport, glDrawElements...), which opengl32.dll exports itself.
        /// </summary>
        public static IntPtr GetProcAddress(string name)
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

        /// <summary>
        /// Remembers the OpenGL context current on this thread (whoever made it current) and makes it current again
        /// when disposed: other OpenGL controls in the application (OpenTK, SharpGL...) may expect theirs to stay current.
        /// </summary>
        public static Restore Keep() { return new Restore(wglGetCurrentDC(), wglGetCurrentContext()); }

        internal struct Restore : IDisposable
        {
            private readonly IntPtr dc, rc;

            public Restore(IntPtr dc, IntPtr rc) { this.dc = dc; this.rc = rc; }

            public void Dispose()
            {
                if (rc != IntPtr.Zero && wglGetCurrentContext() != rc) wglMakeCurrent(dc, rc);
            }
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibrary(string fileName);

        [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string procName);

        [DllImport("opengl32.dll")]
        private static extern IntPtr wglGetCurrentContext();

        [DllImport("opengl32.dll")]
        private static extern IntPtr wglGetCurrentDC();

        [DllImport("opengl32.dll")]
        private static extern bool wglMakeCurrent(IntPtr dc, IntPtr rc);
    }
}
