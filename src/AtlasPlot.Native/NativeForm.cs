using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AtlasPlot.Native
{
    /// <summary>The state of a <see cref="NativeForm"/>.</summary>
    public enum NativeWindowState
    {
        /// <summary>Neither minimized nor maximized.</summary>
        Normal,
        /// <summary>Minimized to the taskbar.</summary>
        Minimized,
        /// <summary>Filling the screen's working area.</summary>
        Maximized,
    }

    /// <summary>What a modal window (<see cref="NativeForm.ShowDialog"/>) answered.</summary>
    public enum NativeDialogResult
    {
        /// <summary>Nothing yet, or closed by its close button.</summary>
        None,
        /// <summary>Accepted.</summary>
        OK,
        /// <summary>Cancelled.</summary>
        Cancel,
        /// <summary>Yes.</summary>
        Yes,
        /// <summary>No.</summary>
        No,
    }

    /// <summary>
    /// A top-level window made with the Win32 API alone, no Windows Forms: a title, a size, a state, an icon, an owner,
    /// modal use (<see cref="ShowDialog"/>), events for its life, and <see cref="WndProc"/> to override for any
    /// message. It belongs to the thread that creates it, which runs <see cref="NativeApplication.Run(NativeForm)"/>.
    /// Sizes given in code (the constructor's, <see cref="SetClientSize"/>, the minimum size) are at 100% scale and
    /// grow with the screen's (<see cref="DpiScale"/>); what it reports (<see cref="Bounds"/>,
    /// <see cref="ClientWidth"/>) is in the screen's pixels. <see cref="FigureForm"/> shows a figure in one.
    /// </summary>
    public class NativeForm : IDisposable
    {
        private const string ClassName = "AtlasPlot.NativeForm";
        private static readonly Win32.WndProc procedure = StaticWndProc;   // kept alive: Windows calls it
        private static readonly Dictionary<IntPtr, NativeForm> forms = new Dictionary<IntPtr, NativeForm>();
        private static readonly Dictionary<IntPtr, Win32.WndProc> messageWindows = new Dictionary<IntPtr, Win32.WndProc>();
        [ThreadStatic] private static NativeForm creating;
        private static bool registered;
        private string text;
        private bool closing;
        private NativeForm owner;
        private IntPtr modalOwner;
        private NativeDialogResult dialogResult;
        private IntPtr bigIcon, smallIcon;
        private Icons.IconSource icon;

        /// <summary>A window, hidden until <see cref="Show"/>, of <paramref name="width"/> × <paramref name="height"/> pixels (its outside).</summary>
        public NativeForm(string text = "", int width = 800, int height = 600)
        {
            this.text = text ?? "";
            NativeApplication.Initialize();
            Register();
            creating = this;
            try
            {
                Handle = Win32.CreateWindowEx(Win32.WS_EX_APPWINDOW, ClassName, this.text, Win32.WS_OVERLAPPEDWINDOW | 0x02000000,   // WS_CLIPCHILDREN
                    Win32.CW_USEDEFAULT, Win32.CW_USEDEFAULT, width, height, IntPtr.Zero, IntPtr.Zero, Win32.GetModuleHandle(null), IntPtr.Zero);
            }
            finally { creating = null; }
            if (Handle == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "The window could not be created.");
            NativeApplication.Opened(this);
            // the size asked is at 100%: as large as the rest of Windows on a scaled screen
            float scale = DpiScale;
            if (scale != 1)
                Win32.SetWindowPos(Handle, IntPtr.Zero, 0, 0, (int)Math.Round(width * scale), (int)Math.Round(height * scale),
                    Win32.SWP_NOMOVE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        }

        /// <summary>
        /// The screen's pixels per pixel at 100% where the window is (1.5 at 150%); 1 when the program is not DPI aware
        /// (<see cref="NativeApplication.HighDpi"/>). Raised again by <see cref="DpiChanged"/> when the window moves to a
        /// screen of another scale.
        /// </summary>
        public float DpiScale
        {
            get
            {
                if (Handle == IntPtr.Zero) return 1;
                uint dpi = 0;
                try { dpi = Win32.GetDpiForWindow(Handle); }   // Windows 10 1607
                catch (EntryPointNotFoundException)
                {
                    IntPtr dc = Win32.GetDC(IntPtr.Zero);
                    dpi = (uint)Win32.GetDeviceCaps(dc, 88);   // LOGPIXELSX: the system's
                    Win32.ReleaseDC(IntPtr.Zero, dc);
                }
                return dpi > 0 ? dpi / 96f : 1;
            }
        }

        /// <summary>Raised when the window moves to a screen of another scale (it has been resized for it).</summary>
        public event EventHandler DpiChanged;

        /// <summary>
        /// The window it belongs to: it stays in front of its owner, is minimized and closed with it, and has no
        /// taskbar button of its own.
        /// </summary>
        public NativeForm Owner
        {
            get { return owner; }
            set
            {
                owner = value;
                if (Handle == IntPtr.Zero) return;
                Win32.SetWindowLongPtr(Handle, -8, value != null ? value.Handle : IntPtr.Zero);   // GWLP_HWNDPARENT
                // an owned window has no taskbar button of its own
                long ex = Win32.GetWindowLongPtr(Handle, Win32.GWL_EXSTYLE).ToInt64();
                ex = value != null ? ex & ~(long)Win32.WS_EX_APPWINDOW : ex | Win32.WS_EX_APPWINDOW;
                Win32.SetWindowLongPtr(Handle, Win32.GWL_EXSTYLE, new IntPtr(ex));
            }
        }

        /// <summary>
        /// The answer of a modal window: setting it to anything but <see cref="NativeDialogResult.None"/> closes the
        /// window and <see cref="ShowDialog"/> returns it.
        /// </summary>
        public NativeDialogResult DialogResult
        {
            get { return dialogResult; }
            set
            {
                dialogResult = value;
                if (value != NativeDialogResult.None && modalOwner != IntPtr.Zero) Close();
            }
        }

        /// <summary>
        /// Shows the window modal over <paramref name="owner"/> (centered on it; the owner takes no input meanwhile) and
        /// returns when it closes, with its <see cref="DialogResult"/>.
        /// </summary>
        public NativeDialogResult ShowDialog(NativeForm owner = null)
        {
            if (Handle == IntPtr.Zero) throw new ObjectDisposedException(GetType().Name);
            if (owner != null) { Owner = owner; CenterToOwner(); }
            else CenterToScreen();
            dialogResult = NativeDialogResult.None;
            modalOwner = owner != null ? owner.Handle : new IntPtr(-1);
            if (owner != null) Win32.EnableWindow(owner.Handle, false);
            try
            {
                Show();
                NativeApplication.RunModal(() => Handle == IntPtr.Zero || !Visible);
            }
            finally
            {
                if (owner != null && owner.Handle != IntPtr.Zero)
                {
                    Win32.EnableWindow(owner.Handle, true);
                    Win32.SetForegroundWindow(owner.Handle);
                }
                modalOwner = IntPtr.Zero;
            }
            return dialogResult;
        }

        /// <summary>Puts the window in the middle of the working area of its screen.</summary>
        public void CenterToScreen()
        {
            if (Handle == IntPtr.Zero) return;
            var monitor = new Win32.MONITORINFO { cbSize = (uint)Marshal.SizeOf(typeof(Win32.MONITORINFO)) };
            Win32.GetMonitorInfo(Win32.MonitorFromWindow(Handle, Win32.MONITOR_DEFAULTTONEAREST), ref monitor);
            CenterOn(monitor.rcWork, monitor.rcWork);
        }

        /// <summary>Puts the window in the middle of its <see cref="Owner"/> (of its screen without one), inside the screen.</summary>
        public void CenterToOwner()
        {
            if (Handle == IntPtr.Zero) return;
            if (owner == null || owner.Handle == IntPtr.Zero) { CenterToScreen(); return; }
            Win32.RECT o;
            Win32.GetWindowRect(owner.Handle, out o);
            var monitor = new Win32.MONITORINFO { cbSize = (uint)Marshal.SizeOf(typeof(Win32.MONITORINFO)) };
            Win32.GetMonitorInfo(Win32.MonitorFromWindow(owner.Handle, Win32.MONITOR_DEFAULTTONEAREST), ref monitor);
            CenterOn(o, monitor.rcWork);
        }

        private void CenterOn(Win32.RECT area, Win32.RECT screen)
        {
            Win32.RECT r;
            Win32.GetWindowRect(Handle, out r);
            int x = area.left + (area.Width - r.Width) / 2, y = area.top + (area.Height - r.Height) / 2;
            x = Math.Max(screen.left, Math.Min(x, screen.right - r.Width));
            y = Math.Max(screen.top, Math.Min(y, screen.bottom - r.Height));
            Win32.SetWindowPos(Handle, IntPtr.Zero, x, y, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        }

        /// <summary>
        /// The window's icon, in its title bar, the taskbar and Alt+Tab (drawn at the sizes Windows asks, in dark gray
        /// where the icon says currentColor); null for the program's own.
        /// </summary>
        public Icons.IconSource Icon
        {
            get { return icon; }
            set
            {
                icon = value;
                UpdateIcons();
                OnIconChanged();
            }
        }

        private void UpdateIcons()
        {
            if (Handle == IntPtr.Zero) return;
            IntPtr oldBig = bigIcon, oldSmall = smallIcon;
            bigIcon = smallIcon = IntPtr.Zero;
            if (icon != null)
            {
                float scale = DpiScale;
                bigIcon = MakeIcon(icon, (int)Math.Round(32 * scale));
                smallIcon = MakeIcon(icon, (int)Math.Round(16 * scale));
            }
            Win32.SendMessage(Handle, Win32.WM_SETICON, new IntPtr(1), bigIcon);     // ICON_BIG
            Win32.SendMessage(Handle, Win32.WM_SETICON, new IntPtr(0), smallIcon);   // ICON_SMALL
            if (oldBig != IntPtr.Zero) Win32.DestroyIcon(oldBig);
            if (oldSmall != IntPtr.Zero) Win32.DestroyIcon(oldSmall);
        }

        // an icon of size × size pixels, with its transparency, drawn by Skia
        private static IntPtr MakeIcon(Icons.IconSource source, int size)
        {
            var info = new SkiaSharp.SKImageInfo(size, size, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Unpremul);
            var pixels = new byte[size * size * 4];
            using (var bitmap = new SkiaSharp.SKBitmap(info))
            using (var canvas = new SkiaSharp.SKCanvas(bitmap))
            {
                canvas.Clear(SkiaSharp.SKColors.Transparent);
                source.Draw(canvas, new SkiaSharp.SKRect(0, 0, size, size), new ScottPlot.Color(50, 50, 50));
                canvas.Flush();
                Marshal.Copy(bitmap.GetPixels(), pixels, 0, pixels.Length);
            }
            IntPtr color = Win32.CreateBitmap(size, size, 1, 32, pixels);
            IntPtr mask = Win32.CreateBitmap(size, size, 1, 1, new byte[((size + 15) / 16) * 2 * size]);
            var ii = new Win32.ICONINFO { fIcon = true, hbmColor = color, hbmMask = mask };
            IntPtr result = Win32.CreateIconIndirect(ref ii);
            Win32.DeleteObject(color);
            Win32.DeleteObject(mask);
            return result;
        }

        /// <summary>The window's handle (HWND); zero once it is destroyed.</summary>
        public IntPtr Handle { get; private set; }

        /// <summary>True once the window is closed and destroyed.</summary>
        public bool IsDisposed { get { return Handle == IntPtr.Zero; } }

        /// <summary>The title.</summary>
        public string Text
        {
            get { return text; }
            set
            {
                text = value ?? "";
                if (Handle != IntPtr.Zero) Win32.SetWindowText(Handle, text);
                OnTextChanged();
            }
        }

        /// <summary>True while it is shown.</summary>
        public bool Visible
        {
            get { return Handle != IntPtr.Zero && Win32.IsWindowVisible(Handle); }
            set { if (value) Show(); else Hide(); }
        }

        /// <summary>The window's bounds on the screen, its border and title included.</summary>
        public NativeRect Bounds
        {
            get
            {
                Win32.RECT r;
                if (Handle == IntPtr.Zero || !Win32.GetWindowRect(Handle, out r)) return new NativeRect();
                return new NativeRect(r.left, r.top, r.Width, r.Height);
            }
            set
            {
                if (Handle != IntPtr.Zero)
                    Win32.SetWindowPos(Handle, IntPtr.Zero, value.X, value.Y, value.Width, value.Height, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
            }
        }

        /// <summary>The width of the inside, where the window draws.</summary>
        public int ClientWidth { get { Win32.RECT r; return Handle != IntPtr.Zero && Win32.GetClientRect(Handle, out r) ? r.Width : 0; } }

        /// <summary>The height of the inside, where the window draws.</summary>
        public int ClientHeight { get { Win32.RECT r; return Handle != IntPtr.Zero && Win32.GetClientRect(Handle, out r) ? r.Height : 0; } }

        /// <summary>Sizes the window so that its inside is <paramref name="width"/> × <paramref name="height"/> pixels at 100% scale.</summary>
        public void SetClientSize(int width, int height)
        {
            if (Handle == IntPtr.Zero) return;
            float scale = DpiScale;
            var r = new Win32.RECT { right = (int)Math.Round(width * scale), bottom = (int)Math.Round(height * scale) };
            Win32.AdjustWindowRectEx(ref r, (uint)Win32.GetWindowLongPtr(Handle, Win32.GWL_STYLE).ToInt64(), false,
                (uint)Win32.GetWindowLongPtr(Handle, Win32.GWL_EXSTYLE).ToInt64());
            Win32.SetWindowPos(Handle, IntPtr.Zero, 0, 0, r.Width, r.Height, Win32.SWP_NOMOVE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        }

        /// <summary>A point of the inside, on the screen.</summary>
        public NativeRect PointToScreen(int x, int y)
        {
            var p = new Win32.POINT { x = x, y = y };
            if (Handle != IntPtr.Zero) Win32.ClientToScreen(Handle, ref p);
            return new NativeRect(p.x, p.y, 0, 0);
        }

        /// <summary>Minimized, maximized or neither.</summary>
        public NativeWindowState WindowState
        {
            get
            {
                if (Handle == IntPtr.Zero) return NativeWindowState.Normal;
                return Win32.IsIconic(Handle) ? NativeWindowState.Minimized : Win32.IsZoomed(Handle) ? NativeWindowState.Maximized : NativeWindowState.Normal;
            }
            set
            {
                if (Handle == IntPtr.Zero) return;
                Win32.ShowWindow(Handle, value == NativeWindowState.Minimized ? Win32.SW_MINIMIZE : value == NativeWindowState.Maximized ? Win32.SW_MAXIMIZE : Win32.SW_RESTORE);
            }
        }

        /// <summary>The smallest width the user can give the window (outside, at 100% scale), or 0 for Windows' own.</summary>
        public int MinimumWidth { get; set; }

        /// <summary>The smallest height the user can give the window (outside, at 100% scale), or 0 for Windows' own.</summary>
        public int MinimumHeight { get; set; }

        /// <summary>Raised when the window is about to close; set Cancel to keep it open.</summary>
        public event EventHandler<CancelEventArgs> Closing;

        /// <summary>Raised when the window has closed (it is being destroyed).</summary>
        public event EventHandler Closed;

        /// <summary>Raised when the size of the inside changes.</summary>
        public event EventHandler Resize;

        /// <summary>Raised when the window gets the keyboard.</summary>
        public event EventHandler Activated;

        /// <summary>Shows the window and brings it to the front.</summary>
        public void Show()
        {
            if (Handle == IntPtr.Zero) throw new ObjectDisposedException(GetType().Name);
            Win32.ShowWindow(Handle, Win32.SW_SHOW);
            Win32.UpdateWindow(Handle);
            Win32.SetForegroundWindow(Handle);
        }

        /// <summary>Hides the window (it stays open).</summary>
        public void Hide()
        {
            if (Handle != IntPtr.Zero) Win32.ShowWindow(Handle, Win32.SW_HIDE);
        }

        /// <summary>Brings the window to the front and gives it the keyboard.</summary>
        public void Activate()
        {
            if (Handle == IntPtr.Zero) return;
            Win32.SetForegroundWindow(Handle);
            Win32.SetFocus(Handle);
        }

        /// <summary>Closes the window, as its close button does (<see cref="Closing"/> can cancel it).</summary>
        public void Close()
        {
            if (Handle != IntPtr.Zero) Win32.SendMessage(Handle, Win32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>Asks for the window to be painted again (a WM_PAINT soon).</summary>
        public void Invalidate()
        {
            if (Handle != IntPtr.Zero) Win32.InvalidateRect(Handle, IntPtr.Zero, false);
        }

        /// <summary>Destroys the window at once, with no <see cref="Closing"/>.</summary>
        public void Dispose()
        {
            if (Handle != IntPtr.Zero) Win32.DestroyWindow(Handle);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Handles a message of the window. Override it for any message, and call the base for the ones you leave
        /// alone: it raises the events and gives the rest to Windows (DefWindowProc).
        /// </summary>
        protected virtual IntPtr WndProc(uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Win32.WM_CLOSE:
                    if (closing) return IntPtr.Zero;
                    var args = new CancelEventArgs();
                    EventHandler<CancelEventArgs> closingHandler = Closing;
                    if (closingHandler != null) closingHandler(this, args);
                    if (!args.Cancel)
                    {
                        closing = true;
                        // a modal window gives its owner the input back first, or Windows activates another program
                        if (modalOwner != IntPtr.Zero && owner != null && owner.Handle != IntPtr.Zero) Win32.EnableWindow(owner.Handle, true);
                        Win32.DestroyWindow(Handle);
                    }
                    return IntPtr.Zero;
                case Win32.WM_DPICHANGED:
                {
                    // Windows proposes the rectangle at the new scale
                    var r = (Win32.RECT)Marshal.PtrToStructure(lParam, typeof(Win32.RECT));
                    Win32.SetWindowPos(Handle, IntPtr.Zero, r.left, r.top, r.Width, r.Height, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
                    if (icon != null) UpdateIcons();
                    OnDpiChanged();
                    EventHandler changed = DpiChanged;
                    if (changed != null) changed(this, EventArgs.Empty);
                    return IntPtr.Zero;
                }
                case Win32.WM_DESTROY:
                    OnClosed();
                    if (bigIcon != IntPtr.Zero) { Win32.DestroyIcon(bigIcon); bigIcon = IntPtr.Zero; }
                    if (smallIcon != IntPtr.Zero) { Win32.DestroyIcon(smallIcon); smallIcon = IntPtr.Zero; }
                    EventHandler closed = Closed;
                    if (closed != null) closed(this, EventArgs.Empty);
                    break;
                case Win32.WM_ENTERSIZEMOVE:
                    IsSizing = true;
                    break;
                case Win32.WM_EXITSIZEMOVE:
                    IsSizing = false;
                    OnResize();   // the last size, settled
                    break;
                case Win32.WM_SIZE:
                    OnResize();
                    EventHandler resize = Resize;
                    if (resize != null) resize(this, EventArgs.Empty);
                    break;
                case Win32.WM_ACTIVATE:
                    if (Win32.LoWord(wParam) != 0)
                    {
                        EventHandler activated = Activated;
                        if (activated != null) activated(this, EventArgs.Empty);
                    }
                    break;
                case Win32.WM_GETMINMAXINFO:
                    if (MinimumWidth > 0 || MinimumHeight > 0)
                    {
                        var info = (Win32.MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(Win32.MINMAXINFO));
                        float scale = DpiScale;
                        if (MinimumWidth > 0) info.ptMinTrackSize.x = (int)Math.Round(MinimumWidth * scale);
                        if (MinimumHeight > 0) info.ptMinTrackSize.y = (int)Math.Round(MinimumHeight * scale);
                        Marshal.StructureToPtr(info, lParam, false);
                        return IntPtr.Zero;
                    }
                    break;
            }
            return Win32.DefWindowProc(Handle, msg, wParam, lParam);
        }

        /// <summary>True while the user moves or resizes the window with the mouse (Windows runs a loop of its own meanwhile).</summary>
        protected bool IsSizing { get; private set; }

        /// <summary>Called when the window has moved to a screen of another scale, before <see cref="DpiChanged"/>.</summary>
        protected virtual void OnDpiChanged() { }

        /// <summary>Called when the size of the inside changes, before <see cref="Resize"/>.</summary>
        protected virtual void OnResize() { }

        /// <summary>Called when the window is destroyed, before <see cref="Closed"/>: free what it holds.</summary>
        protected virtual void OnClosed() { }

        /// <summary>Called when <see cref="Icon"/> changes.</summary>
        protected virtual void OnIconChanged() { }

        /// <summary>Called when <see cref="Text"/> changes.</summary>
        protected virtual void OnTextChanged() { }

        private static void Register()
        {
            if (registered) return;
            IntPtr instance = Win32.GetModuleHandle(null);
            IntPtr icon = IntPtr.Zero;
            try
            {
                string exe = System.Reflection.Assembly.GetEntryAssembly() != null ? System.Reflection.Assembly.GetEntryAssembly().Location : null;
                if (!string.IsNullOrEmpty(exe)) icon = Win32.ExtractIcon(instance, exe, 0);   // the program's own icon
            }
            catch (Exception) { }
            if (icon == IntPtr.Zero || icon == new IntPtr(1)) icon = Win32.LoadIcon(IntPtr.Zero, new IntPtr(32512));   // IDI_APPLICATION
            var wc = new Win32.WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf(typeof(Win32.WNDCLASSEX)),
                style = Win32.CS_HREDRAW | Win32.CS_VREDRAW | Win32.CS_DBLCLKS | 0x20,   // CS_OWNDC: an OpenGL context keeps its device context
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(procedure),
                hInstance = instance,
                hIcon = icon,
                hCursor = Win32.LoadCursor(IntPtr.Zero, new IntPtr(32512)),   // IDC_ARROW
                hbrBackground = IntPtr.Zero,   // the window paints all of itself: no erasing, no flicker
                lpszClassName = ClassName,
            };
            if (Win32.RegisterClassEx(ref wc) == 0)
            {
                int error = Marshal.GetLastWin32Error();
                if (error != 1410) throw new Win32Exception(error, "The window class could not be registered.");   // 1410: registered already
            }
            registered = true;
        }

        // a hidden window that only receives messages (NativeApplication's invoked actions)
        internal static IntPtr CreateMessageWindow(Win32.WndProc proc)
        {
            Register();
            IntPtr hWnd = Win32.CreateWindowEx(0, ClassName, "", 0, 0, 0, 0, 0, Win32.HWND_MESSAGE, IntPtr.Zero, Win32.GetModuleHandle(null), IntPtr.Zero);
            if (hWnd == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "The message window could not be created.");
            messageWindows[hWnd] = proc;
            return hWnd;
        }

        // a child window of the class (FigureForm's OpenGL surface), handled by proc
        internal static IntPtr CreateChildWindow(IntPtr parent, int width, int height, Win32.WndProc proc)
        {
            Register();
            IntPtr hWnd = Win32.CreateWindowEx(0, ClassName, "", 0x40000000 | 0x10000000 | 0x04000000,   // WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS
                0, 0, Math.Max(1, width), Math.Max(1, height), parent, IntPtr.Zero, Win32.GetModuleHandle(null), IntPtr.Zero);
            if (hWnd == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "The child window could not be created.");
            messageWindows[hWnd] = proc;
            return hWnd;
        }

        private static IntPtr StaticWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                Win32.WndProc proc;
                if (messageWindows.TryGetValue(hWnd, out proc))
                {
                    if (msg == Win32.WM_NCDESTROY) messageWindows.Remove(hWnd);
                    return proc(hWnd, msg, wParam, lParam);
                }
                NativeForm form;
                if (!forms.TryGetValue(hWnd, out form))
                {
                    form = creating;   // the messages sent while CreateWindowEx runs
                    if (form == null) return Win32.DefWindowProc(hWnd, msg, wParam, lParam);
                    form.Handle = hWnd;
                    forms[hWnd] = form;
                }
                if (msg == Win32.WM_NCDESTROY)
                {
                    IntPtr result = form.WndProc(msg, wParam, lParam);
                    forms.Remove(hWnd);
                    form.Handle = IntPtr.Zero;
                    NativeApplication.Closed(form);
                    return result;
                }
                return form.WndProc(msg, wParam, lParam);
            }
            catch (Exception ex)
            {
                NativeApplication.Report(ex);
                return Win32.DefWindowProc(hWnd, msg, wParam, lParam);
            }
        }
    }

    /// <summary>A rectangle in screen pixels.</summary>
    public struct NativeRect
    {
        /// <summary>A rectangle from its corner and size.</summary>
        public NativeRect(int x, int y, int width, int height) : this() { X = x; Y = y; Width = width; Height = height; }

        /// <summary>The left edge.</summary>
        public int X { get; set; }

        /// <summary>The top edge.</summary>
        public int Y { get; set; }

        /// <summary>The width.</summary>
        public int Width { get; set; }

        /// <summary>The height.</summary>
        public int Height { get; set; }
    }
}
