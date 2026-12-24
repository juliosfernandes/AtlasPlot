using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SkiaSharp;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// A layered window (WS_EX_LAYERED) that shows a part of a figure with its alpha: Windows blends it over what is
    /// under it, and a click on a transparent pixel goes through. It never takes the keyboard (WS_EX_NOACTIVATE).
    /// </summary>
    internal sealed class LayeredPopup : Form
    {
        private IntPtr memory, bitmap, oldBitmap, bits;
        private Size dib;

        private readonly bool clickThrough;

        /// <summary>A window not shown yet; with <paramref name="clickThrough"/>, the mouse goes to what is under it (a tooltip).</summary>
        public LayeredPopup(bool clickThrough = false)
        {
            this.clickThrough = clickThrough;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            ControlBox = false;
            Text = "";
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                if (clickThrough) cp.ExStyle |= WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
            if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
            base.WndProc(ref m);
        }

        /// <summary>Shows <paramref name="source"/> of <paramref name="frame"/> (premultiplied BGRA) with its top left at <paramref name="screen"/>.</summary>
        public void Present(Bitmap frame, Rectangle source, Point screen)
        {
            Size size = source.Size;
            if (bitmap == IntPtr.Zero || dib != size) CreateDib(size);
            var data = frame.LockBits(source, System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try
            {
                int row = size.Width * 4;
                for (int y = 0; y < size.Height; y++)
                    LayeredNative.CopyMemory(bits + y * row, data.Scan0 + y * data.Stride, (UIntPtr)row);
            }
            finally { frame.UnlockBits(data); }
            Update(screen);
        }

        /// <summary>Shows what <paramref name="draw"/> draws on a transparent canvas of <paramref name="size"/>, with its top left at <paramref name="screen"/>.</summary>
        public void Present(Size size, Point screen, Action<SKCanvas> draw)
        {
            if (bitmap == IntPtr.Zero || dib != size) CreateDib(size);
            var info = new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (SKSurface surface = SKSurface.Create(info, bits, size.Width * 4))
            {
                surface.Canvas.Clear(SKColors.Transparent);
                draw(surface.Canvas);
                surface.Canvas.Flush();
            }
            Update(screen);
        }

        private void Update(Point screen)
        {
            IntPtr handle = Handle;   // created now if it is not yet
            IntPtr screenDc = LayeredNative.GetDC(IntPtr.Zero);
            try
            {
                var position = new LayeredNative.POINT { X = screen.X, Y = screen.Y };
                var extent = new LayeredNative.SIZE { CX = dib.Width, CY = dib.Height };
                var origin = new LayeredNative.POINT();
                var blend = new LayeredNative.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };   // AC_SRC_ALPHA
                LayeredNative.UpdateLayeredWindow(handle, screenDc, ref position, ref extent, memory, ref origin, 0, ref blend, 2);   // ULW_ALPHA
            }
            finally { LayeredNative.ReleaseDC(IntPtr.Zero, screenDc); }
        }

        private void CreateDib(Size size)
        {
            FreeDib();
            IntPtr screenDc = LayeredNative.GetDC(IntPtr.Zero);
            try
            {
                memory = LayeredNative.CreateCompatibleDC(screenDc);
                var info = new LayeredNative.BITMAPINFOHEADER
                {
                    Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(LayeredNative.BITMAPINFOHEADER)),
                    Width = size.Width, Height = -size.Height,   // top-down rows, as the frame
                    Planes = 1, BitCount = 32, Compression = 0,
                };
                bitmap = LayeredNative.CreateDIBSection(screenDc, ref info, 0, out bits, IntPtr.Zero, 0);
                oldBitmap = LayeredNative.SelectObject(memory, bitmap);
                dib = size;
            }
            finally { LayeredNative.ReleaseDC(IntPtr.Zero, screenDc); }
        }

        private void FreeDib()
        {
            if (memory != IntPtr.Zero)
            {
                LayeredNative.SelectObject(memory, oldBitmap);
                LayeredNative.DeleteDC(memory);
            }
            if (bitmap != IntPtr.Zero) LayeredNative.DeleteObject(bitmap);
            memory = bitmap = oldBitmap = bits = IntPtr.Zero;
            dib = Size.Empty;
        }

        protected override void Dispose(bool disposing)
        {
            FreeDib();
            base.Dispose(disposing);
        }
    }

    internal static class LayeredNative
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct SIZE { public int CX, CY; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public int Size, Width, Height;
            public short Planes, BitCount;
            public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hwnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        public static extern bool DeleteDC(IntPtr hdc);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr obj);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER info, uint usage, out IntPtr bits, IntPtr section, uint offset);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        public static extern void CopyMemory(IntPtr destination, IntPtr source, UIntPtr length);
    }

    /// <summary>Something open that a click anywhere else in the application closes.</summary>
    internal interface IOutsideClicks
    {
        /// <summary>A mouse button was pressed in <paramref name="window"/>.</summary>
        void ClickedAt(IntPtr window);
    }

    /// <summary>Tells the mouse presses of the application to what is open, before they reach their window.</summary>
    internal sealed class OutsideClicks : IMessageFilter
    {
        private static readonly OutsideClicks Instance = new OutsideClicks();
        private static readonly List<IOutsideClicks> Watchers = new List<IOutsideClicks>();

        public static void Watch(IOutsideClicks watcher)
        {
            if (Watchers.Contains(watcher)) return;
            if (Watchers.Count == 0) Application.AddMessageFilter(Instance);
            Watchers.Add(watcher);
        }

        public static void Stop(IOutsideClicks watcher)
        {
            if (!Watchers.Remove(watcher)) return;
            if (Watchers.Count == 0) Application.RemoveMessageFilter(Instance);
        }

        public bool PreFilterMessage(ref Message m)
        {
            const int WM_LBUTTONDOWN = 0x0201, WM_RBUTTONDOWN = 0x0204, WM_MBUTTONDOWN = 0x0207, WM_NCLBUTTONDOWN = 0x00A1, WM_NCRBUTTONDOWN = 0x00A4;
            if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_RBUTTONDOWN || m.Msg == WM_MBUTTONDOWN || m.Msg == WM_NCLBUTTONDOWN || m.Msg == WM_NCRBUTTONDOWN)
                foreach (IOutsideClicks watcher in Watchers.ToArray()) watcher.ClickedAt(m.HWnd);
            return false;   // the click goes on
        }
    }
}
