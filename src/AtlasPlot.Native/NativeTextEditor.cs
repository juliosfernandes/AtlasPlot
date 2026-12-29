using System;
using System.Runtime.InteropServices;
using System.Text;
using AtlasPlot.Interactivity;
using AtlasPlot.Controls;

namespace AtlasPlot.Native
{
    /// <summary>
    /// The editing of a figure's text field in a native window: Windows' RichEdit control (Msftedit.dll, WordPad's),
    /// borderless over the field's text, in its font and colors, in plain text mode. It brings what a text box of
    /// Windows does: multi-level undo and redo (Ctrl+Z, Ctrl+Y), the selection by mouse, word (double click,
    /// Ctrl+arrows) and all (Ctrl+A), Ctrl+Backspace and Ctrl+Delete by word, the clipboard (pasted as plain text), input
    /// methods (IME) and every character. Enter submits, Escape and a click elsewhere end it; Up and Down go to the
    /// field (a combo box's list).
    /// </summary>
    internal sealed class NativeTextEditor : IDisposable
    {
        private const uint WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, ES_AUTOHSCROLL = 0x80, ES_NOHIDESEL = 0x100, ES_NOOLEDRAGDROP = 0x8;
        private const uint WM_USER = 0x400, EM_SETSEL = 0xB1, EM_SETMARGINS = 0xD3, EM_SETBKGNDCOLOR = WM_USER + 67,
            EM_SETCHARFORMAT = WM_USER + 68, EM_SETEVENTMASK = WM_USER + 69, EM_SETUNDOLIMIT = WM_USER + 82, EM_SETTEXTMODE = WM_USER + 89;
        private const int EN_CHANGE = 0x300, GWLP_WNDPROC = -4;
        private static IntPtr msftedit;

        private readonly FigureForm owner;
        private readonly TextEditSession session;
        private readonly Win32.WndProc subclass;   // kept alive: Windows calls it
        private IntPtr hwnd, previousProc;
        private bool changing;
        private bool password;
        private const uint EM_SETPASSWORDCHAR = 0x00CC, WM_CUT = 0x0300, WM_COPY = 0x0301, WM_CONTEXTMENU = 0x007B;
        // what reads the text of a RichEdit: refused for a password when sent by another thread or program
        private const uint WM_GETTEXT = 0x000D, EM_GETSELTEXT = 0x043E, EM_STREAMOUT = 0x044A, EM_GETTEXTRANGE = 0x044B, EM_GETTEXTEX = 0x045E;

        public NativeTextEditor(FigureForm owner, TextEditSession session)
        {
            this.owner = owner;
            this.session = session;
            if (msftedit == IntPtr.Zero) msftedit = LoadLibrary("Msftedit.dll");
            // no drag of the text out of it (a password shown would leave by it), as the field drawn in the figure
            hwnd = Win32.CreateWindowEx(0, "RICHEDIT50W", "", WS_CHILD | WS_VISIBLE | ES_AUTOHSCROLL | ES_NOHIDESEL | ES_NOOLEDRAGDROP,
                0, 0, 10, 10, owner.Handle, new IntPtr(1001), Win32.GetModuleHandle(null), IntPtr.Zero);
            if (hwnd == IntPtr.Zero) throw new InvalidOperationException("The RichEdit control could not be created.");
            // plain text with undo in many steps (set while empty), no margins, the field's font and colors
            Win32.SendMessage(hwnd, EM_SETTEXTMODE, new IntPtr(1 | 8 | 32), IntPtr.Zero);   // TM_PLAINTEXT | TM_MULTILEVELUNDO | TM_MULTICODEPAGE
            Win32.SendMessage(hwnd, EM_SETUNDOLIMIT, new IntPtr(200), IntPtr.Zero);
            Win32.SendMessage(hwnd, EM_SETMARGINS, new IntPtr(3), IntPtr.Zero);
            ScottPlot.Color fore = session.TextColor, back = session.BackgroundColor;
            Win32.SendMessage(hwnd, EM_SETBKGNDCOLOR, IntPtr.Zero, new IntPtr(back.R | (back.G << 8) | (back.B << 16)));
            var format = new CHARFORMATW
            {
                cbSize = (uint)Marshal.SizeOf(typeof(CHARFORMATW)),
                dwMask = 0x40000000u | 0x20000000u | 0x80000000u | 0x1u,   // CFM_COLOR | CFM_FACE | CFM_SIZE | CFM_BOLD
                dwEffects = session.Bold ? 1u : 0u,
                yHeight = (int)Math.Round(session.FontSize * 15),           // figure pixels are pixels at 100% (96 dpi): 15 twips each
                crTextColor = (uint)(fore.R | (fore.G << 8) | (fore.B << 16)),
                szFaceName = session.FontName,
            };
            SetFormat(4, format);   // SCF_ALL
            SetFormat(0, format);   // SCF_DEFAULT, for what is typed
            // a password: hidden as the field hides it; never copied or cut (Proc)
            password = session.IsPassword;
            Win32.SendMessage(hwnd, EM_SETPASSWORDCHAR, new IntPtr(session.MaskChar), IntPtr.Zero);
            Win32.SetWindowText(hwnd, session.Text ?? "");
            Win32.SendMessage(hwnd, EM_SETEVENTMASK, IntPtr.Zero, new IntPtr(1));   // ENM_CHANGE
            subclass = Proc;
            previousProc = Win32.SetWindowLongPtr(hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(subclass));
            Place();
            Win32.SetFocus(hwnd);
            int start = Math.Min(session.SelectionStart, (session.Text ?? "").Length);
            Win32.SendMessage(hwnd, EM_SETSEL, new IntPtr(start), new IntPtr(start + session.SelectionLength));
        }

        public TextEditSession Session { get { return session; } }

        /// <summary>The field's text and selection, changed by the program, shown in the box.</summary>
        public void ShowField()
        {
            // the program may have made it a password, or no longer one, or shown or hidden it
            password = session.IsPassword;
            Win32.SendMessage(hwnd, EM_SETPASSWORDCHAR, new IntPtr(session.MaskChar), IntPtr.Zero);
            string text = session.Text ?? "";
            Win32.SetWindowText(hwnd, text);
            int start = Math.Min(session.SelectionStart, text.Length);
            Win32.SendMessage(hwnd, EM_SETSEL, new IntPtr(start), new IntPtr(start + session.SelectionLength));
        }

        /// <summary>Over the field's text, as high as the font needs, as the figure lays the field out now.</summary>
        public void Place()
        {
            if (hwnd == IntPtr.Zero) return;
            ScottPlot.PixelRect r = session.Rect;
            float s = owner.DpiScale;   // figure pixels to the screen's
            int h = (int)Math.Ceiling(session.FontSize * 1.45f * s) + 2;
            int x = (int)Math.Round(r.Left * s), y = (int)Math.Round((r.Top + r.Bottom) / 2 * s - h / 2f), w = Math.Max(10, (int)Math.Round(r.Width * s));
            Win32.SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        }

        /// <summary>The parent's WM_COMMAND: a change of the text goes to the field.</summary>
        public bool Command(IntPtr wParam, IntPtr lParam)
        {
            if (lParam != hwnd) return false;
            if ((((long)wParam >> 16) & 0xFFFF) == EN_CHANGE && !changing) session.SetText(Text());
            return true;
        }

        private string Text()
        {
            int length = GetWindowTextLength(hwnd);
            var sb = new StringBuilder(length + 1);
            GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        private IntPtr Proc(IntPtr h, uint msg, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                // a password: no copy, no cut, no menu that offers them
                // the field's ContextMenu (a right click, the menu key, Shift+F10), not the box's
                if (msg == WM_CONTEXTMENU && session.HasContextMenu) { session.OpenContextMenu(); return IntPtr.Zero; }
                if (password && (msg == WM_COPY || msg == WM_CUT || msg == WM_CONTEXTMENU)) return IntPtr.Zero;
                // nor read by another program or thread (Windows refuses that only for its Edit class); Text() is on this one
                if (password && (msg == WM_GETTEXT || msg == EM_GETSELTEXT || msg == EM_STREAMOUT || msg == EM_GETTEXTRANGE || msg == EM_GETTEXTEX)
                    && (InSendMessageEx(IntPtr.Zero) & 1) != 0) return IntPtr.Zero;   // ISMEX_SEND
                if (password && msg == Win32.WM_KEYDOWN)
                {
                    bool ctrl = Win32.GetKeyState(Win32.VK_CONTROL) < 0, shift = Win32.GetKeyState(Win32.VK_SHIFT) < 0;
                    int vk = (int)wParam;
                    if ((ctrl && (vk == 'C' || vk == 'X' || vk == 0x2D)) || (shift && vk == 0x2E)) return IntPtr.Zero;   // Ctrl+C, Ctrl+X, Ctrl+Insert, Shift+Delete
                }
                switch (msg)
                {
                    case Win32.WM_KEYDOWN:
                        switch ((int)wParam)
                        {
                            case 0x0D: session.Submit(); return IntPtr.Zero;                     // Enter
                            case 0x1B: if (!session.SendKey(Key.Escape)) session.End(); return IntPtr.Zero;   // Escape
                            case 0x09: session.MoveFocus(Win32.GetKeyState(Win32.VK_SHIFT) >= 0); return IntPtr.Zero;   // Tab
                            case 0x26: if (session.SendKey(Key.Up)) return IntPtr.Zero; break;   // a combo box's list
                            case 0x28: if (session.SendKey(Key.Down)) return IntPtr.Zero; break;
                        }
                        break;
                    case Win32.WM_CHAR:
                        if ((int)wParam == 0x0D || (int)wParam == 0x1B || (int)wParam == 0x09) return IntPtr.Zero;   // no beep
                        break;
                    case Win32.WM_KILLFOCUS:
                        IntPtr result = CallWindowProc(previousProc, h, msg, wParam, lParam);
                        NativeApplication.BeginInvoke(() => session.End());   // a click elsewhere: the field takes the text it has
                        return result;
                }
                return CallWindowProc(previousProc, h, msg, wParam, lParam);
            }
            catch (Exception ex)
            {
                NativeApplication.Report(ex);
                return IntPtr.Zero;
            }
        }

        private void SetFormat(int which, CHARFORMATW format)
        {
            IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(CHARFORMATW)));
            try
            {
                Marshal.StructureToPtr(format, p, false);
                Win32.SendMessage(hwnd, EM_SETCHARFORMAT, new IntPtr(which), p);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        public void Dispose()
        {
            if (hwnd == IntPtr.Zero) return;
            IntPtr h = hwnd;
            hwnd = IntPtr.Zero;
            changing = true;
            bool focused = GetFocus() == h;
            Win32.SetWindowLongPtr(h, GWLP_WNDPROC, previousProc);
            Win32.DestroyWindow(h);
            GC.KeepAlive(subclass);
            if (focused && owner.Handle != IntPtr.Zero) Win32.SetFocus(owner.Handle);   // the keyboard back to the figure
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        private struct CHARFORMATW
        {
            public uint cbSize;
            public uint dwMask;
            public uint dwEffects;
            public int yHeight;
            public int yOffset;
            public uint crTextColor;
            public byte bCharSet;
            public byte bPitchAndFamily;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szFaceName;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr LoadLibrary(string name);
        [DllImport("user32.dll")] private static extern IntPtr GetFocus();
        [DllImport("user32.dll")] private static extern uint InSendMessageEx(IntPtr reserved);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CallWindowProc(IntPtr previous, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
    }
}
