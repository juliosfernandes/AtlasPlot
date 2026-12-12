// Smoke test for libs/ScottPlot: a .NET Framework 4.6.1 program written in C# 7.3 (what VS2017 compiles)
// that renders a ScottPlot figure to PNG with the prebuilt binaries.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace ScottPlotSmoke
{
    internal static class Program
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);

        // SkiaSharp's netstandard2.0 assembly only looks for its native libraries next to the executable;
        // they are shipped in x86\ x64\ arm64\, so load the ones that match the process first.
        private static void LoadNativeLibraries()
        {
            string cpu = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "";
            string arch = cpu.Equals("ARM64", StringComparison.OrdinalIgnoreCase) ? "arm64"
                : Environment.Is64BitProcess ? "x64" : "x86";
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, arch);
            foreach (string name in new[] { "libSkiaSharp.dll", "libHarfBuzzSharp.dll" })
            {
                string path = Path.Combine(dir, name);
                if (!File.Exists(path)) throw new FileNotFoundException("missing native library", path);
                if (LoadLibrary(path) == IntPtr.Zero) throw new Exception("LoadLibrary failed: " + path + " (" + Marshal.GetLastWin32Error() + ")");
            }
        }

        private static int Main(string[] args)
        {
            string output = args.Length > 0 ? args[0] : "smoke.png";
            LoadNativeLibraries();

            Assembly sp = typeof(ScottPlot.Plot).Assembly;
            var tfm = (TargetFrameworkAttribute)Attribute.GetCustomAttribute(sp, typeof(TargetFrameworkAttribute));
            Console.WriteLine("CLR " + Environment.Version + (Environment.Is64BitProcess ? " x64" : " x86"));
            Console.WriteLine(sp.GetName().Name + " " + sp.GetName().Version + " built for " + (tfm != null ? tfm.FrameworkName : "?"));
            Console.WriteLine("SkiaSharp " + typeof(SkiaSharp.SKCanvas).Assembly.GetName().Version);

            var plot = new ScottPlot.Plot();
            plot.Add.Signal(ScottPlot.Generate.Sin(101));
            plot.Add.Signal(ScottPlot.Generate.Cos(101));
            plot.Title("ScottPlot on .NET Framework 4.6.1");
            plot.XLabel("sample");
            plot.YLabel("value");
            plot.SavePng(output, 640, 480);

            long size = new FileInfo(output).Length;
            Console.WriteLine("wrote " + output + " (" + size + " bytes)");
            return size > 5000 ? 0 : 1;
        }
    }
}
