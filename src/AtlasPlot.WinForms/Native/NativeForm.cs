using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AtlasPlot.WinForms.Native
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

    /// <summary>
    /// A top-level window made with the Win32 API alone, no Windows Forms: a title, a size, a state, events for its
    /// life, and <see cref="WndProc"/> to override for any message. It belongs to the thread that creates it, which
    /// runs <see cref="NativeApplication.Run(NativeForm)"/>. <see cref="FigureForm"/> shows a figure in one.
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

        /// <summary>Sizes the window so that its inside is <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
        public void SetClientSize(int width, int height)
        {
            if (Handle == IntPtr.Zero) return;
            var r = new Win32.RECT { right = width, bottom = height };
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

        /// <summary>The smallest size the user can give the window (outside), or 0 for Windows' own.</summary>
        public int MinimumWidth { get; set; }

        /// <summary>The smallest height the user can give the window (outside), or 0 for Windows' own.</summary>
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
                        Win32.DestroyWindow(Handle);
                    }
                    return IntPtr.Zero;
                case Win32.WM_DESTROY:
                    OnClosed();
                    EventHandler closed = Closed;
                    if (closed != null) closed(this, EventArgs.Empty);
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
                        if (MinimumWidth > 0) info.ptMinTrackSize.x = MinimumWidth;
                        if (MinimumHeight > 0) info.ptMinTrackSize.y = MinimumHeight;
                        Marshal.StructureToPtr(info, lParam, false);
                        return IntPtr.Zero;
                    }
                    break;
            }
            return Win32.DefWindowProc(Handle, msg, wParam, lParam);
        }

        /// <summary>Called when the size of the inside changes, before <see cref="Resize"/>.</summary>
        protected virtual void OnResize() { }

        /// <summary>Called when the window is destroyed, before <see cref="Closed"/>: free what it holds.</summary>
        protected virtual void OnClosed() { }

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

        private static IntPtr StaticWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                Win32.WndProc proc;
                if (messageWindows.TryGetValue(hWnd, out proc)) return proc(hWnd, msg, wParam, lParam);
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
