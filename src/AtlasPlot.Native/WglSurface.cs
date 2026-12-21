using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AtlasPlot.Native
{
    /// <summary>
    /// An OpenGL context on a native window, made with WGL alone: a double-buffered RGBA pixel format with depth and
    /// stencil, then an OpenGL 3.3 context (compatibility profile, as Windows Forms' GLControl gets, or core where the
    /// driver offers only that; the first context Windows gives otherwise), with vertical sync off.
    /// </summary>
    internal sealed class WglSurface : IDisposable
    {
        private delegate IntPtr CreateContextAttribs(IntPtr hdc, IntPtr share, int[] attributes);
        private delegate bool SwapInterval(int interval);

        private static IntPtr opengl32;
        private readonly IntPtr hwnd;
        private IntPtr hdc, context;
        private SwapInterval swapInterval;

        private WglSurface(IntPtr hwnd) { this.hwnd = hwnd; }

        /// <summary>The OpenGL version and renderer, for RendererInfo.</summary>
        public string Version { get; private set; }

        /// <summary>Makes an OpenGL context on <paramref name="hwnd"/> (its window class has CS_OWNDC) and leaves it current.</summary>
        public static WglSurface Create(IntPtr hwnd)
        {
            var s = new WglSurface(hwnd);
            try { s.Initialize(); }
            catch { s.Dispose(); throw; }
            return s;
        }

        private void Initialize()
        {
            if (opengl32 == IntPtr.Zero) opengl32 = LoadLibrary("opengl32.dll");
            hdc = GetDC(hwnd);
            var pfd = new PIXELFORMATDESCRIPTOR
            {
                nSize = (ushort)Marshal.SizeOf(typeof(PIXELFORMATDESCRIPTOR)), nVersion = 1,
                dwFlags = 0x4 | 0x20 | 0x1,   // PFD_DRAW_TO_WINDOW | PFD_SUPPORT_OPENGL | PFD_DOUBLEBUFFER
                iPixelType = 0, cColorBits = 32, cAlphaBits = 8, cDepthBits = 24, cStencilBits = 8,
            };
            int format = ChoosePixelFormat(hdc, ref pfd);
            if (format == 0 || !SetPixelFormat(hdc, format, ref pfd)) throw new Win32Exception(Marshal.GetLastWin32Error(), "No OpenGL pixel format.");
            IntPtr legacy = wglCreateContext(hdc);
            if (legacy == IntPtr.Zero || !wglMakeCurrent(hdc, legacy)) throw new Win32Exception(Marshal.GetLastWin32Error(), "No OpenGL context.");
            context = legacy;
            IntPtr create = wglGetProcAddress("wglCreateContextAttribsARB");
            if (Valid(create))
            {
                var createAttribs = (CreateContextAttribs)Marshal.GetDelegateForFunctionPointer(create, typeof(CreateContextAttribs));
                const int Major = 0x2091, Minor = 0x2092, Profile = 0x9126, Compatibility = 0x2, Core = 0x1;
                IntPtr modern = createAttribs(hdc, IntPtr.Zero, new[] { Major, 3, Minor, 3, Profile, Compatibility, 0 });
                if (modern == IntPtr.Zero) modern = createAttribs(hdc, IntPtr.Zero, new[] { Major, 3, Minor, 3, Profile, Core, 0 });
                if (modern != IntPtr.Zero && wglMakeCurrent(hdc, modern))
                {
                    wglDeleteContext(legacy);
                    context = modern;
                }
                else wglMakeCurrent(hdc, legacy);
            }
            IntPtr interval = wglGetProcAddress("wglSwapIntervalEXT");
            if (Valid(interval)) swapInterval = (SwapInterval)Marshal.GetDelegateForFunctionPointer(interval, typeof(SwapInterval));
            SetVSync(false);
        }

        /// <summary>
        /// Waits for the screen's refresh to show a frame (no tearing, at most the screen's rate) or not; the context is
        /// current. False when the driver cannot change it.
        /// </summary>
        public bool SetVSync(bool on)
        {
            return swapInterval != null && swapInterval(on ? 1 : 0);
        }

        /// <summary>Makes the context current on this thread.</summary>
        public void MakeCurrent()
        {
            if (wglGetCurrentContext() != context) wglMakeCurrent(hdc, context);
        }

        /// <summary>Leaves no context current on this thread (another thread may then take it).</summary>
        public void Release() { wglMakeCurrent(IntPtr.Zero, IntPtr.Zero); }

        /// <summary>Shows what was drawn.</summary>
        public void SwapBuffers() { SwapBuffersGdi(hdc); }

        /// <summary>An OpenGL function: from the driver, or from opengl32.dll for the OpenGL 1.1 ones.</summary>
        public static IntPtr GetProcAddress(string name)
        {
            IntPtr p = wglGetProcAddress(name);
            if (!Valid(p))
            {
                if (opengl32 == IntPtr.Zero) opengl32 = LoadLibrary("opengl32.dll");
                p = GetProcAddressKernel(opengl32, name);
            }
            return p;
        }

        private static bool Valid(IntPtr p)
        {
            long v = p.ToInt64();
            return v != 0 && v != 1 && v != 2 && v != 3 && v != -1;
        }

        public void Dispose()
        {
            if (context != IntPtr.Zero)
            {
                if (wglGetCurrentContext() == context) wglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
                wglDeleteContext(context);
                context = IntPtr.Zero;
            }
            if (hdc != IntPtr.Zero) { ReleaseDC(hwnd, hdc); hdc = IntPtr.Zero; }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PIXELFORMATDESCRIPTOR
        {
            public ushort nSize, nVersion;
            public uint dwFlags;
            public byte iPixelType, cColorBits, cRedBits, cRedShift, cGreenBits, cGreenShift, cBlueBits, cBlueShift, cAlphaBits, cAlphaShift;
            public byte cAccumBits, cAccumRedBits, cAccumGreenBits, cAccumBlueBits, cAccumAlphaBits, cDepthBits, cStencilBits, cAuxBuffers, iLayerType, bReserved;
            public uint dwLayerMask, dwVisibleMask, dwDamageMask;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern int ChoosePixelFormat(IntPtr hdc, ref PIXELFORMATDESCRIPTOR pfd);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern bool SetPixelFormat(IntPtr hdc, int format, ref PIXELFORMATDESCRIPTOR pfd);
        [DllImport("gdi32.dll", EntryPoint = "SwapBuffers")] private static extern bool SwapBuffersGdi(IntPtr hdc);
        [DllImport("opengl32.dll", SetLastError = true)] private static extern IntPtr wglCreateContext(IntPtr hdc);
        [DllImport("opengl32.dll")] private static extern bool wglDeleteContext(IntPtr context);
        [DllImport("opengl32.dll", SetLastError = true)] private static extern bool wglMakeCurrent(IntPtr hdc, IntPtr context);
        [DllImport("opengl32.dll")] private static extern IntPtr wglGetCurrentContext();
        [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] private static extern IntPtr wglGetProcAddress(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr LoadLibrary(string fileName);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, EntryPoint = "GetProcAddress", ExactSpelling = true)] private static extern IntPtr GetProcAddressKernel(IntPtr module, string name);
    }
}
