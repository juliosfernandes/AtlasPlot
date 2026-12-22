using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using SkiaSharp;

namespace AtlasPlot.Avalonia
{
    /// <summary>
    /// Copies an image as each system's programs expect it, which Avalonia 11 has no call for: on Windows a bitmap (DIB)
    /// and a PNG, elsewhere a PNG under the system's own name. On Linux the desktop's clipboard program (wl-copy, xclip) does it
    /// where there is one: the image then outlives the application.
    /// </summary>
    internal static class ClipboardImage
    {
        public static async Task CopyAsync(TopLevel top, SKImage image)
        {
            byte[] png;
            using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100)) png = data.ToArray();
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) { CopyWindows(top, image, png); return; }
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && await CopyWithToolAsync(png)) return;
            if (top.Clipboard == null) throw new InvalidOperationException("The platform has no clipboard.");
            var content = new DataObject();
            content.Set(RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "public.png" : "image/png", png);
            await top.Clipboard.SetDataObjectAsync(content);
        }

        private static async Task<bool> CopyWithToolAsync(byte[] png)
        {
            bool wayland = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
            foreach (string tool in wayland ? new[] { "wl-copy", "xclip" } : new[] { "xclip" })
            {
                try
                {
                    // it reads the image, then stays behind to serve it
                    var start = new ProcessStartInfo(tool, tool == "xclip" ? "-selection clipboard -t image/png -i" : "--type image/png") { UseShellExecute = false, RedirectStandardInput = true };
                    using (Process process = Process.Start(start))
                    {
                        await process.StandardInput.BaseStream.WriteAsync(png, 0, png.Length);
                        process.StandardInput.Close();
                        for (int i = 0; i < 100 && !process.HasExited; i++) await Task.Delay(20);
                        if (!process.HasExited || process.ExitCode == 0) return true;
                    }
                }
                catch (System.ComponentModel.Win32Exception) { }   // not installed
                catch (System.IO.IOException) { }                  // it ended without reading
            }
            return false;
        }

        private static void CopyWindows(TopLevel top, SKImage image, byte[] png)
        {
            const uint CF_DIB = 8;
            var window = top.TryGetPlatformHandle();
            if (!OpenClipboard(window != null ? window.Handle : IntPtr.Zero)) throw new InvalidOperationException("The clipboard is in use by another program.");
            try
            {
                EmptyClipboard();
                Set(CF_DIB, Dib(image));
                Set(RegisterClipboardFormat("PNG"), png);
            }
            finally { CloseClipboard(); }
        }

        // a BITMAPINFOHEADER and its 32-bit rows, bottom up
        private static byte[] Dib(SKImage image)
        {
            const int Header = 40;
            int w = image.Width, h = image.Height, stride = w * 4;
            var pixels = new byte[stride * h];
            GCHandle pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try { image.ReadPixels(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Unpremul), pin.AddrOfPinnedObject(), stride, 0, 0); }
            finally { pin.Free(); }
            var dib = new byte[Header + pixels.Length];
            Put(dib, 0, Header);
            Put(dib, 4, w);
            Put(dib, 8, h);
            Put(dib, 12, 1 | 32 << 16);   // one plane, 32 bits a pixel
            Put(dib, 20, pixels.Length);
            for (int y = 0; y < h; y++) Buffer.BlockCopy(pixels, y * stride, dib, Header + (h - 1 - y) * stride, stride);
            return dib;
        }

        private static void Put(byte[] to, int at, int value) { Buffer.BlockCopy(BitConverter.GetBytes(value), 0, to, at, 4); }

        private static void Set(uint format, byte[] data)
        {
            const uint GMEM_MOVEABLE = 2;
            IntPtr memory = GlobalAlloc(GMEM_MOVEABLE, new UIntPtr((uint)data.Length));
            if (memory == IntPtr.Zero) throw new OutOfMemoryException();
            Marshal.Copy(data, 0, GlobalLock(memory), data.Length);
            GlobalUnlock(memory);
            if (SetClipboardData(format, memory) == IntPtr.Zero) GlobalFree(memory);   // else the clipboard owns it
        }

        [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr window);
        [DllImport("user32.dll")] private static extern bool CloseClipboard();
        [DllImport("user32.dll")] private static extern bool EmptyClipboard();
        [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr memory);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string name);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr memory);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr memory);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr memory);
    }
}
