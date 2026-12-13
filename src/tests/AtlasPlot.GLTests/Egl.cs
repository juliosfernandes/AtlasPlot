using System;
using System.Runtime.InteropServices;

namespace AtlasPlot.GLTests
{
    /// <summary>
    /// A headless OpenGL 3.3 core context from Mesa's EGL (no window, no display server): the surfaceless platform,
    /// drawing goes to framebuffer objects. Linux only (libEGL.so.1, e.g. the libegl-mesa0 and libgl1-mesa-dri packages).
    /// </summary>
    internal sealed class EglContext : IDisposable
    {
        private const int EGL_NONE = 0x3038, EGL_SURFACE_TYPE = 0x3033, EGL_PBUFFER_BIT = 0x0001, EGL_RENDERABLE_TYPE = 0x3040,
            EGL_OPENGL_BIT = 0x0008, EGL_OPENGL_API = 0x30A2, EGL_CONTEXT_MAJOR_VERSION = 0x3098,
            EGL_CONTEXT_MINOR_VERSION = 0x30FB, EGL_CONTEXT_OPENGL_PROFILE_MASK = 0x30FD,
            EGL_CONTEXT_OPENGL_CORE_PROFILE_BIT = 0x0001, EGL_PLATFORM_SURFACELESS_MESA = 0x31DD,
            EGL_RED_SIZE = 0x3024, EGL_GREEN_SIZE = 0x3023, EGL_BLUE_SIZE = 0x3022, EGL_ALPHA_SIZE = 0x3021, EGL_DEPTH_SIZE = 0x3025;

        private const string Lib = "libEGL.so.1";
        [DllImport(Lib)] private static extern IntPtr eglGetProcAddress(string name);
        [DllImport(Lib)] private static extern IntPtr eglGetDisplay(IntPtr nativeDisplay);
        [DllImport(Lib)] private static extern bool eglInitialize(IntPtr display, out int major, out int minor);
        [DllImport(Lib)] private static extern bool eglBindAPI(int api);
        [DllImport(Lib)] private static extern bool eglChooseConfig(IntPtr display, int[] attributes, IntPtr[] configs, int size, out int count);
        [DllImport(Lib)] private static extern IntPtr eglCreateContext(IntPtr display, IntPtr config, IntPtr share, int[] attributes);
        [DllImport(Lib)] private static extern bool eglMakeCurrent(IntPtr display, IntPtr draw, IntPtr read, IntPtr context);
        [DllImport(Lib)] private static extern bool eglDestroyContext(IntPtr display, IntPtr context);
        [DllImport(Lib)] private static extern bool eglTerminate(IntPtr display);
        [DllImport(Lib)] private static extern int eglGetError();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr GetPlatformDisplay(int platform, IntPtr nativeDisplay, int[] attributes);

        private readonly IntPtr display, context;

        public EglContext()
        {
            IntPtr getPlatform = eglGetProcAddress("eglGetPlatformDisplayEXT");
            display = getPlatform != IntPtr.Zero
                ? Marshal.GetDelegateForFunctionPointer<GetPlatformDisplay>(getPlatform)(EGL_PLATFORM_SURFACELESS_MESA, IntPtr.Zero, new[] { EGL_NONE })
                : eglGetDisplay(IntPtr.Zero);
            int major, minor;
            if (display == IntPtr.Zero || !eglInitialize(display, out major, out minor)) throw Fail("eglInitialize");
            if (!eglBindAPI(EGL_OPENGL_API)) throw Fail("eglBindAPI");
            var configs = new IntPtr[1];
            int count;
            int[] configAttributes =
            {
                EGL_SURFACE_TYPE, EGL_PBUFFER_BIT, EGL_RENDERABLE_TYPE, EGL_OPENGL_BIT, EGL_RED_SIZE, 8, EGL_GREEN_SIZE, 8,
                EGL_BLUE_SIZE, 8, EGL_ALPHA_SIZE, 8, EGL_DEPTH_SIZE, 24, EGL_NONE,
            };
            if (!eglChooseConfig(display, configAttributes, configs, 1, out count) || count < 1) throw Fail("eglChooseConfig");
            int[] contextAttributes =
            {
                EGL_CONTEXT_MAJOR_VERSION, 3, EGL_CONTEXT_MINOR_VERSION, 3,
                EGL_CONTEXT_OPENGL_PROFILE_MASK, EGL_CONTEXT_OPENGL_CORE_PROFILE_BIT, EGL_NONE,
            };
            context = eglCreateContext(display, configs[0], IntPtr.Zero, contextAttributes);
            if (context == IntPtr.Zero) throw Fail("eglCreateContext");
            if (!eglMakeCurrent(display, IntPtr.Zero, IntPtr.Zero, context)) throw Fail("eglMakeCurrent");
        }

        /// <summary>OpenGL function addresses of this context.</summary>
        public IntPtr GetProcAddress(string name) { return eglGetProcAddress(name); }

        private static Exception Fail(string call)
        {
            return new InvalidOperationException(call + " failed (EGL error 0x" + eglGetError().ToString("X") + ")");
        }

        public void Dispose()
        {
            eglMakeCurrent(display, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            eglDestroyContext(display, context);
            eglTerminate(display);
        }
    }
}
