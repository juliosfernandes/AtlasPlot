using System;
using System.IO;
using System.Runtime.InteropServices;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// Makes libSkiaSharp.dll and libHarfBuzzSharp.dll loadable on .NET Framework. A .NET Framework 4.6.1 project uses SkiaSharp's
    /// netstandard2.0 assembly, which only looks for the native library next to the executable, while the native
    /// libraries are copied into x86\, x64\ and arm64\ folders. Loading the one that matches the process from its
    /// folder first means SkiaSharp finds it already loaded. Does nothing where the library is found the usual way
    /// (.NET 8 with NuGet's runtimes folders, Linux, macOS, or a copy next to the executable).
    /// </summary>
    internal static class NativeSkia
    {
        private static bool done;

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);

        /// <summary>Returns true, so it can initialize a static field ahead of any other.</summary>
        public static bool EnsureLoaded()
        {
            if (done) return true;
            done = true;
            try
            {
                if (Environment.OSVersion.Platform != PlatformID.Win32NT) return true;
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                // the folder of the process first, even with a libSkiaSharp.dll next to the program: the .NET SDK puts the 32-bit
                // one there for .NET Framework, whatever the process will be
                // PROCESSOR_ARCHITECTURE describes the process (ARM64, AMD64 or x86); RuntimeInformation is not in 4.6.1
                string cpu = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "";
                string arch = cpu.Equals("ARM64", StringComparison.OrdinalIgnoreCase) ? "arm64"
                    : Environment.Is64BitProcess ? "x64" : "x86";
                // libHarfBuzzSharp.dll: the text shaper ScottPlot uses (libs/ScottPlot), same folder layout
                foreach (string name in new[] { "libSkiaSharp.dll", "libHarfBuzzSharp.dll" })
                {
                    string path = Path.Combine(Path.Combine(baseDir, arch), name);
                    if (File.Exists(path)) LoadLibrary(path);
                }
            }
            catch (Exception)
            {
                // best effort: SkiaSharp reports its own error if the library still cannot be found
            }
            return true;
        }
    }
}
