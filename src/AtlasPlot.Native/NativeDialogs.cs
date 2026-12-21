using System;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace AtlasPlot.Native
{
    /// <summary>Windows' own dialogs and clipboard, without Windows Forms: file dialogs, message boxes, an image to the clipboard.</summary>
    public static class NativeDialogs
    {
        private const int OFN_OVERWRITEPROMPT = 0x2, OFN_NOCHANGEDIR = 0x8, OFN_PATHMUSTEXIST = 0x800, OFN_FILEMUSTEXIST = 0x1000, OFN_EXPLORER = 0x80000;
        private const int MaxPath = 4096;

        /// <summary>
        /// Asks for a file to save: <paramref name="filter"/> as in Windows Forms ("PNG image|*.png|JPEG image|*.jpg"),
        /// <paramref name="fileName"/> proposed. Returns the path, or null when cancelled.
        /// </summary>
        public static string SaveFile(NativeForm owner, string title, string filter, string fileName = "")
        {
            return FileDialog(owner, title, filter, fileName, true);
        }

        /// <summary>Asks for a file to open (same <paramref name="filter"/> as <see cref="SaveFile"/>). Returns the path, or null when cancelled.</summary>
        public static string OpenFile(NativeForm owner, string title, string filter)
        {
            return FileDialog(owner, title, filter, "", false);
        }

        private static string FileDialog(NativeForm owner, string title, string filter, string fileName, bool save)
        {
            IntPtr buffer = Marshal.AllocHGlobal(MaxPath * 2);
            try
            {
                var initial = new char[MaxPath];
                string name = fileName ?? "";
                name.CopyTo(0, initial, 0, Math.Min(name.Length, MaxPath - 1));
                Marshal.Copy(initial, 0, buffer, MaxPath);
                string ext = System.IO.Path.GetExtension(name);
                var ofn = new Win32.OPENFILENAME
                {
                    lStructSize = Marshal.SizeOf(typeof(Win32.OPENFILENAME)),
                    hwndOwner = owner != null ? owner.Handle : IntPtr.Zero,
                    lpstrFilter = string.IsNullOrEmpty(filter) ? null : filter.Replace('|', '\0') + "\0\0",
                    nFilterIndex = 1,
                    lpstrFile = buffer,
                    nMaxFile = MaxPath,
                    lpstrTitle = title,
                    lpstrDefExt = string.IsNullOrEmpty(ext) ? null : ext.TrimStart('.'),
                    Flags = OFN_EXPLORER | OFN_NOCHANGEDIR | OFN_PATHMUSTEXIST | (save ? OFN_OVERWRITEPROMPT : OFN_FILEMUSTEXIST),
                };
                bool ok = save ? Win32.GetSaveFileName(ref ofn) : Win32.GetOpenFileName(ref ofn);
                return ok ? Marshal.PtrToStringUni(buffer) : null;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        /// <summary>A message box with an OK button (and a warning icon when <paramref name="warning"/>).</summary>
        public static void ShowMessage(NativeForm owner, string text, string caption, bool warning = false)
        {
            Win32.MessageBox(owner != null ? owner.Handle : IntPtr.Zero, text ?? "", caption ?? "", warning ? 0x30u : 0x40u);
        }

        /// <summary>Asks a yes or no question; true for yes.</summary>
        public static bool AskYesNo(NativeForm owner, string text, string caption)
        {
            return Win32.MessageBox(owner != null ? owner.Handle : IntPtr.Zero, text ?? "", caption ?? "", 0x4u | 0x20u) == 6;   // MB_YESNO | MB_ICONQUESTION, IDYES
        }

        /// <summary>The text on the clipboard, or null.</summary>
        public static string GetClipboardText(NativeForm owner = null)
        {
            const uint CF_UNICODETEXT = 13;
            if (!Win32.IsClipboardFormatAvailable(CF_UNICODETEXT)) return null;
            string text = null;
            WithClipboard(owner, () =>
            {
                IntPtr data = Win32.GetClipboardData(CF_UNICODETEXT);
                if (data == IntPtr.Zero) return;
                IntPtr p = Win32.GlobalLock(data);
                try { text = Marshal.PtrToStringUni(p); }
                finally { Win32.GlobalUnlock(data); }
            });
            return text;
        }

        /// <summary>
        /// The image on the clipboard (as PNG, which keeps transparency, or as a bitmap: a screenshot, a picture copied
        /// from a program), or null. Dispose it when done.
        /// </summary>
        public static SKImage GetClipboardImage(NativeForm owner = null)
        {
            const uint CF_DIB = 8, CF_DIBV5 = 17;
            uint png = Win32.RegisterClipboardFormat("PNG");
            uint format = Win32.IsClipboardFormatAvailable(png) ? png : Win32.IsClipboardFormatAvailable(CF_DIBV5) ? CF_DIBV5
                : Win32.IsClipboardFormatAvailable(CF_DIB) ? CF_DIB : 0;
            if (format == 0) return null;
            byte[] bytes = null;
            WithClipboard(owner, () => bytes = Read(Win32.GetClipboardData(format)));
            if (bytes == null || bytes.Length < 40) return null;
            if (format != png)
            {
                // a DIB is a BMP file without its 14-byte header: put it back, with the offset of the pixels
                int headerSize = BitConverter.ToInt32(bytes, 0), bitCount = BitConverter.ToInt16(bytes, 14);
                int compression = BitConverter.ToInt32(bytes, 16), colors = BitConverter.ToInt32(bytes, 32);
                if (colors == 0 && bitCount <= 8) colors = 1 << bitCount;
                int masks = compression == 3 && headerSize == 40 ? 12 : 0;   // BI_BITFIELDS after a plain header
                int offset = 14 + headerSize + masks + colors * 4;
                var file = new byte[14 + bytes.Length];
                file[0] = (byte)'B'; file[1] = (byte)'M';
                BitConverter.GetBytes(file.Length).CopyTo(file, 2);
                BitConverter.GetBytes(offset).CopyTo(file, 10);
                Buffer.BlockCopy(bytes, 0, file, 14, bytes.Length);
                bytes = file;
            }
            return SKImage.FromEncodedData(bytes);
        }

        /// <summary>The files copied in the Explorer, or null.</summary>
        public static string[] GetClipboardFiles(NativeForm owner = null)
        {
            const uint CF_HDROP = 15;
            if (!Win32.IsClipboardFormatAvailable(CF_HDROP)) return null;
            string[] files = null;
            WithClipboard(owner, () => files = DroppedFiles(Win32.GetClipboardData(CF_HDROP)));
            return files;
        }

        // the paths in an HDROP (a drop, or files on the clipboard)
        internal static string[] DroppedFiles(IntPtr drop)
        {
            if (drop == IntPtr.Zero) return null;
            uint count = Win32.DragQueryFile(drop, 0xFFFFFFFF, null, 0);
            var files = new string[count];
            for (uint i = 0; i < count; i++)
            {
                var sb = new System.Text.StringBuilder((int)Win32.DragQueryFile(drop, i, null, 0) + 1);
                Win32.DragQueryFile(drop, i, sb, (uint)sb.Capacity);
                files[i] = sb.ToString();
            }
            return files;
        }

        private static byte[] Read(IntPtr data)
        {
            if (data == IntPtr.Zero) return null;
            int size = (int)Win32.GlobalSize(data).ToUInt32();
            IntPtr p = Win32.GlobalLock(data);
            if (p == IntPtr.Zero) return null;
            try
            {
                var bytes = new byte[size];
                Marshal.Copy(p, bytes, 0, size);
                return bytes;
            }
            finally { Win32.GlobalUnlock(data); }
        }

        private static void WithClipboard(NativeForm owner, Action read)
        {
            if (!Win32.OpenClipboard(owner != null ? owner.Handle : IntPtr.Zero)) return;
            try { read(); }
            finally { Win32.CloseClipboard(); }
        }

        /// <summary>Puts <paramref name="text"/> on the clipboard (nothing when it is empty, or while another program holds the clipboard).</summary>
        public static void SetClipboardText(NativeForm owner, string text)
        {
            const uint CF_UNICODETEXT = 13;
            if (string.IsNullOrEmpty(text)) return;
            // Windows' line ends, and the zero that ends the string
            string lines = text.Replace("\r\n", "\n").Replace("\n", "\r\n") + "\0";
            IntPtr mem = Global(System.Text.Encoding.Unicode.GetBytes(lines), 0, null);
            bool taken = false;
            WithClipboard(owner, () =>
            {
                Win32.EmptyClipboard();
                taken = Win32.SetClipboardData(CF_UNICODETEXT, mem) != IntPtr.Zero;   // the clipboard owns what it takes
            });
            if (!taken) Win32.GlobalFree(mem);
        }

        /// <summary>Puts <paramref name="image"/> on the clipboard, as a bitmap and as PNG (which keeps transparency).</summary>
        public static void CopyImage(NativeForm owner, SKImage image)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            IntPtr dib = Dib(image);
            IntPtr png = IntPtr.Zero;
            using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
                png = Global(data.ToArray(), 0, null);
            if (!Win32.OpenClipboard(owner != null ? owner.Handle : IntPtr.Zero))
            {
                Win32.GlobalFree(dib);
                Win32.GlobalFree(png);
                throw new InvalidOperationException("The clipboard is in use by another program.");
            }
            try
            {
                Win32.EmptyClipboard();
                if (Win32.SetClipboardData(8, dib) == IntPtr.Zero) Win32.GlobalFree(dib);   // CF_DIB; the clipboard owns what it takes
                if (Win32.SetClipboardData(Win32.RegisterClipboardFormat("PNG"), png) == IntPtr.Zero) Win32.GlobalFree(png);
            }
            finally { Win32.CloseClipboard(); }
        }

        // a 32-bit bottom-up DIB of the image, in global memory
        private static IntPtr Dib(SKImage image)
        {
            int w = image.Width, h = image.Height;
            var pixels = new byte[w * h * 4];
            var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Unpremul);
            GCHandle pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try { image.ReadPixels(info, pin.AddrOfPinnedObject(), w * 4, 0, 0); }
            finally { pin.Free(); }
            // bottom-up rows
            var flipped = new byte[pixels.Length];
            for (int y = 0; y < h; y++) Buffer.BlockCopy(pixels, y * w * 4, flipped, (h - 1 - y) * w * 4, w * 4);
            var header = new Win32.BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER)), biWidth = w, biHeight = h, biPlanes = 1, biBitCount = 32,
                biSizeImage = (uint)flipped.Length,
            };
            return Global(flipped, (int)header.biSize, header);
        }

        private static IntPtr Global(byte[] data, int headerSize, object header)
        {
            const uint GMEM_MOVEABLE = 0x2;
            IntPtr mem = Win32.GlobalAlloc(GMEM_MOVEABLE, new UIntPtr((uint)(headerSize + data.Length)));
            if (mem == IntPtr.Zero) throw new OutOfMemoryException();
            IntPtr p = Win32.GlobalLock(mem);
            try
            {
                if (header != null) Marshal.StructureToPtr(header, p, false);
                Marshal.Copy(data, 0, IntPtr.Add(p, headerSize), data.Length);
            }
            finally { Win32.GlobalUnlock(mem); }
            return mem;
        }
    }
}
