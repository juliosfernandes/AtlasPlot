using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using Control = System.Windows.Forms.Control;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// A title bar (<see cref="Controls.TitleBar"/>) as a Windows Forms control, in place of the one Windows gives a form:
    /// add it to the form, a main window, an MDI parent or an MDI child, and nothing else changes.
    /// <code>
    /// form.Controls.Add(new TitleBarHost());      // Dock = Top, above every other control
    /// </code>
    /// <see cref="UseNativeTitleBar"/> goes back to Windows' own at any time, as removing the control does.
    /// </summary>
    /// <remarks>
    /// The form keeps its <see cref="Form.FormBorderStyle"/>, and with it its border, shadow, snapping and animations: only
    /// the caption goes. The bar shows the form's text and icon, the buttons the form has (<see cref="Form.MinimizeBox"/>,
    /// <see cref="Form.MaximizeBox"/>, <see cref="Form.ControlBox"/>) and whether it is the active window. A minimized MDI
    /// child is a small bar of the same look at the bottom of its parent. It draws with Skia.
    /// </remarks>
    public class TitleBarHost : FigureControl
    {
        private readonly TitleBar titleBar;
        private Form form;
        private Frame frame;
        private bool native, ownIcon, fitting;
        private ScottPlot.Color borderColor;   // of the last border painted around an MDI child

        /// <summary>A host with a title bar of its own.</summary>
        public TitleBarHost() : this(new TitleBar()) { }

        /// <summary>A host showing <paramref name="titleBar"/>.</summary>
        public TitleBarHost(TitleBar titleBar) : base(FigureRendering.Skia)
        {
            this.titleBar = titleBar ?? throw new ArgumentNullException(nameof(titleBar));
            ownIcon = titleBar.Icon != null;
            Figure.Add(titleBar, DockPlacement.Top);
            ShowContextMenu = false;
            TabStop = false;
            base.Dock = DockStyle.Top;
            Height = BarHeight;
            foreach (Control surface in Controls)
                surface.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) ShowSystemMenu(((Control)s).PointToScreen(e.Location)); };
        }

        /// <summary>The title bar: its style, its icon, <see cref="Controls.TitleBar.ButtonClicked"/>. Its title is the form's text.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TitleBar TitleBar { get { return titleBar; } }

        /// <summary>True to show the title bar of Windows and hide this one; false (the default) for this one. It can change at any time.</summary>
        [DefaultValue(false)]
        public bool UseNativeTitleBar
        {
            get { return native; }
            set
            {
                if (native == value) return;
                native = value;
                Visible = !value;
                if (frame != null) frame.Apply();
            }
        }

        private int BarHeight { get { return Math.Max(1, (int)Math.Ceiling(titleBar.DesiredSize.Height)); } }

        internal override bool TakesFocus { get { return false; } }   // the keyboard stays where it was in the form

        // ---- the form ----

        /// <inheritdoc/>
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (titleBar != null) Attach(FindForm());
        }

        /// <inheritdoc/>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (titleBar != null) Attach(FindForm());   // a panel it is in was added to the form after it
        }

        private void Attach(Form to)
        {
            if (to == form || DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
            if (form != null)
            {
                form.TextChanged -= OnFormChanged;
                form.Resize -= OnFormChanged;
                form.ControlAdded -= OnFormControlAdded;
                frame.Release();
                frame = null;
            }
            form = to;
            if (form == null) return;
            form.TextChanged += OnFormChanged;
            form.Resize += OnFormChanged;   // the maximize button shows restore when maximized
            form.ControlAdded += OnFormControlAdded;
            frame = new Frame(this, form);
            SyncWithForm();
        }

        private void OnFormChanged(object sender, EventArgs e) { SyncWithForm(); }

        // the last control docks first: the bar stays above a ribbon or a menu added after it
        private void OnFormControlAdded(object sender, ControlEventArgs e)
        {
            if (Parent == form && Dock == DockStyle.Top && form.Controls.GetChildIndex(this) != form.Controls.Count - 1) SendToBack();
        }

        private void SyncWithForm()
        {
            if (form == null) return;
            titleBar.Title = form.Text;
            if (!ownIcon) titleBar.Icon = form.ShowIcon && form.Icon != null ? titleBar.Icon ?? form.Icon.ToIconSource() : null;
            titleBar.ShowMinimize = form.ControlBox && form.MinimizeBox;
            titleBar.ShowMaximize = form.ControlBox && form.MaximizeBox;
            titleBar.ShowClose = form.ControlBox;
            Redraw();
            if (frame != null) frame.PaintMinimized();
        }

        private void ShowActive(bool active)
        {
            titleBar.IsActive = active;
            Redraw();
        }

        internal override void OnSkiaFrame()
        {
            if (titleBar == null || !IsHandleCreated) return;
            if (frame != null && borderColor != titleBar.Style.FillColor) frame.PaintBorder();
            if (fitting || Height == BarHeight) return;
            fitting = true;   // its style has another height: change it outside the painting
            BeginInvoke((Action)(() => { fitting = false; Height = BarHeight; }));
        }

        // a main window has no border above the bar: its top edge is resized from here (an MDI child has one)
        internal override WindowEdge? FormEdgeAt(Form f, Point q)
        {
            bool sizable = f.FormBorderStyle == FormBorderStyle.Sizable || f.FormBorderStyle == FormBorderStyle.SizableToolWindow;
            if (!sizable || !f.TopLevel || q.Y >= 5) return null;
            return q.X < 10 ? WindowEdge.TopLeft : q.X >= f.ClientSize.Width - 10 ? WindowEdge.TopRight : WindowEdge.Top;
        }

        // the menu of the window (restore, move, size, close), as a right click on Windows' title bar opens
        private void ShowSystemMenu(Point at)
        {
            if (form == null || !form.ControlBox) return;
            IntPtr menu = GetSystemMenu(form.Handle, false);
            if (menu == IntPtr.Zero) return;
            bool normal = form.WindowState == FormWindowState.Normal, maximized = form.WindowState == FormWindowState.Maximized;
            Action<int, bool> enable = (command, on) => EnableMenuItem(menu, command, on ? 0 : 1);
            enable(SC_RESTORE, !normal);
            enable(SC_MOVE, normal);
            enable(SC_SIZE, normal && (form.FormBorderStyle == FormBorderStyle.Sizable || form.FormBorderStyle == FormBorderStyle.SizableToolWindow));
            enable(SC_MINIMIZE, form.MinimizeBox);
            enable(SC_MAXIMIZE, form.MaximizeBox && !maximized);
            int chosen = TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON, at.X, at.Y, form.Handle, IntPtr.Zero);
            if (chosen != 0) PostMessage(form.Handle, WM_SYSCOMMAND, (IntPtr)chosen, IntPtr.Zero);
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing) Attach(null);
            base.Dispose(disposing);
        }

        /// <summary>
        /// The messages of the form that make its caption go. A main window keeps the caption style, for Windows to snap and
        /// animate it, and its client area starts where the caption did. Windows would paint the caption of an MDI child
        /// over its client area, so that one loses the style; minimized, it has no client area, and the bar is drawn here.
        /// Without a caption Windows draws the border of a child as it did long ago: it is drawn here, in the bar's color.
        /// </summary>
        private sealed class Frame : NativeWindow
        {
            private const int WM_SIZE = 0x05, WM_WINDOWPOSCHANGING = 0x46, WM_WINDOWPOSCHANGED = 0x47, WM_STYLECHANGING = 0x7C, WM_STYLECHANGED = 0x7D, WM_NCCALCSIZE = 0x83, WM_NCHITTEST = 0x84, WM_NCPAINT = 0x85, WM_NCACTIVATE = 0x86;
            private const int WM_NCMOUSEMOVE = 0xA0, WM_NCLBUTTONDOWN = 0xA1, WM_NCLBUTTONUP = 0xA2, WM_NCLBUTTONDBLCLK = 0xA3, WM_NCMOUSELEAVE = 0x2A2;
            private const int WM_NCUAHDRAWCAPTION = 0xAE, WM_NCUAHDRAWFRAME = 0xAF, WM_ENTERSIZEMOVE = 0x231, WM_EXITSIZEMOVE = 0x232;
            private const int GWL_STYLE = -16, GWL_EXSTYLE = -20, WS_CHILD = 0x40000000, WS_DLGFRAME = 0x400000;

            private readonly TitleBarHost host;
            private readonly Form form;
            private bool released;
            private bool wasNormal = true;
            private int hover = -1, pressed = -1;   // the buttons of the minimized bar
            private bool moving;
            private const int MinimizedWidth = 200;
            private Size? restored;   // the size Windows gives the window back, while the form hears of it

            public Frame(TitleBarHost host, Form form)
            {
                this.host = host;
                this.form = form;
                form.HandleCreated += OnFormHandle;
                if (form.IsHandleCreated) OnFormHandle(form, EventArgs.Empty);
            }

            private bool Replaces { get { return !released && !host.native; } }

            private bool IsChild { get { return (GetWindowLong(Handle, GWL_STYLE) & WS_CHILD) != 0; } }

            private void OnFormHandle(object sender, EventArgs e)
            {
                if (Handle != IntPtr.Zero) ReleaseHandle();
                AssignHandle(form.Handle);
                Apply();
            }

            public void Release()
            {
                form.HandleCreated -= OnFormHandle;
                released = true;
                if (Handle == IntPtr.Zero) return;
                if (!form.Disposing && !form.IsDisposed) Apply();
                ReleaseHandle();
            }

            private const int NoSize = 1, NoMove = 2, NoZOrder = 4, NoActivate = 0x10, FrameChanged = 0x20;

            // ---- a minimized MDI child: a bar at the bottom of the parent, all of it drawn and clicked here ----

            private bool DrawsMinimized { get { return Handle != IntPtr.Zero && Replaces && IsChild && IsIconic(Handle); } }

            private ScottPlot.PixelRect MinimizedRect { get { Size size = SizeOf(Handle); return new ScottPlot.PixelRect(0, size.Width, size.Height, 0); } }

            /// <summary>Draws the bar of the child while it is minimized.</summary>
            public void PaintMinimized()
            {
                if (!DrawsMinimized) return;
                Size size = SizeOf(Handle);
                if (size.Width <= 0 || size.Height <= 0) return;
                IntPtr dc = GetWindowDC(Handle);
                if (dc == IntPtr.Zero) return;
                try
                {
                    using (var picture = new SkiaSharp.SKBitmap(new SkiaSharp.SKImageInfo(size.Width, size.Height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul)))
                    using (var canvas = new SkiaSharp.SKCanvas(picture))
                    {
                        host.titleBar.DrawMinimized(canvas, MinimizedRect, hover, pressed);
                        canvas.Flush();
                        using (var shown = new Bitmap(size.Width, size.Height, picture.RowBytes, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, picture.GetPixels()))
                        using (Graphics g = Graphics.FromHdc(dc))
                        using (var line = new Pen(host.titleBar.IsActive ? SystemColors.ControlDarkDark : SystemColors.ControlDark))
                        {
                            g.DrawImage(shown, new Rectangle(Point.Empty, size), new Rectangle(Point.Empty, size), GraphicsUnit.Pixel);
                            g.DrawRectangle(line, 0, 0, size.Width - 1, size.Height - 1);
                        }
                    }
                }
                finally { ReleaseDC(Handle, dc); }
            }

            private int ButtonAt(IntPtr screen)
            {
                NativeRect r;
                GetWindowRect(Handle, out r);
                long l = screen.ToInt64();
                return host.titleBar.MinimizedButtonAt(MinimizedRect, new ScottPlot.Pixel((short)(l & 0xFFFF) - r.Left, (short)((l >> 16) & 0xFFFF) - r.Top));
            }

            // the first place along the bottom of the parent where no other minimized child is
            private Point MinimizedPlace()
            {
                NativeRect area;
                IntPtr parent = GetParent(Handle);
                GetClientRect(parent, out area);
                int w = MinimizedWidth + 2, h = host.BarHeight + 2, columns = Math.Max(1, area.Right / w);
                var taken = new System.Collections.Generic.List<Rectangle>();
                var mdi = Control.FromHandle(parent) as MdiClient;
                if (mdi != null)
                    foreach (Form other in mdi.MdiChildren)
                        if (other != form && other.IsHandleCreated && other.Visible && IsIconic(other.Handle))
                        {
                            NativeRect r;
                            GetWindowRect(other.Handle, out r);
                            taken.Add(new Rectangle(mdi.PointToClient(new Point(r.Left, r.Top)), new Size(r.Right - r.Left, r.Bottom - r.Top)));
                        }
                for (int n = 0; ; n++)
                {
                    var place = new Rectangle(n % columns * w, area.Bottom - (n / columns + 1) * h + 2, MinimizedWidth, host.BarHeight);
                    if (n > 500 || !taken.Exists(place.IntersectsWith)) return place.Location;
                }
            }

            // true for a message of the minimized bar that Windows must not see
            private bool OnMinimizedBar(ref Message m)
            {
                switch (m.Msg)
                {
                    case WM_NCHITTEST:
                        m.Result = (IntPtr)2;   // all of it moves the window, but for the buttons
                        return true;
                    case WM_NCPAINT:
                        PaintMinimized();
                        m.Result = IntPtr.Zero;
                        return true;
                    case WM_NCMOUSEMOVE:
                        int over = ButtonAt(m.LParam);
                        if ((Control.MouseButtons & MouseButtons.Left) == 0) pressed = -1;
                        if (over == hover) return false;
                        hover = over;
                        PaintMinimized();
                        var track = new TrackMouse { Size = Marshal.SizeOf(typeof(TrackMouse)), Flags = 0x12, Window = Handle };   // TME_LEAVE | TME_NONCLIENT
                        TrackMouseEvent(ref track);
                        return false;
                    case WM_NCMOUSELEAVE:
                        hover = pressed = -1;
                        PaintMinimized();
                        return false;
                    case WM_NCLBUTTONDOWN:
                    case WM_NCLBUTTONDBLCLK:
                        hover = pressed = ButtonAt(m.LParam);
                        if (pressed < 0) return false;   // moved, or restored by a double click
                        PaintMinimized();
                        return true;
                    case WM_NCLBUTTONUP:
                        int held = pressed;
                        pressed = -1;
                        if (held < 0) return false;
                        if (ButtonAt(m.LParam) == held)
                        {
                            hover = -1;
                            host.titleBar.PerformClick((TitleBarButton)held);
                        }
                        PaintMinimized();
                        return true;
                }
                return false;
            }

            /// <summary>Takes the caption away, or puts it back, as the host says.</summary>
            public void Apply()
            {
                if (Handle == IntPtr.Zero) return;
                if (IsChild)
                {
                    int style = GetWindowLong(Handle, GWL_STYLE);
                    bool caption = form.FormBorderStyle != FormBorderStyle.None && !Replaces;
                    int wanted = caption ? style | WS_DLGFRAME : style & ~WS_DLGFRAME;
                    if (wanted == style) return;
                    SetWindowLong(Handle, GWL_STYLE, wanted);
                    if (IsIconic(Handle))
                    {
                        Size size = Replaces ? new Size(MinimizedWidth, host.BarHeight) : SystemInformation.MinimizedWindowSize;
                        SetWindowPos(Handle, IntPtr.Zero, 0, 0, size.Width, size.Height, NoMove | NoZOrder | NoActivate | FrameChanged);
                        return;
                    }
                    if (IsZoomed(Handle))
                    {
                        // its frame is outside the parent: another frame, another place
                        NativeRect r;
                        GetClientRect(GetParent(Handle), out r);
                        AdjustWindowRectEx(ref r, wanted, false, GetWindowLong(Handle, GWL_EXSTYLE));
                        SetWindowPos(Handle, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, NoZOrder | NoActivate | FrameChanged);
                        return;
                    }
                }
                SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, NoSize | NoMove | NoZOrder | NoActivate | FrameChanged);
            }

            private bool DrawsBorder { get { return Handle != IntPtr.Zero && Replaces && IsChild && !IsIconic(Handle) && !IsZoomed(Handle); } }

            /// <summary>Draws the border of an MDI child: the bar's color, and a line around it.</summary>
            public void PaintBorder()
            {
                host.borderColor = host.titleBar.Style.FillColor;
                if (!DrawsBorder) return;
                NativeRect r;
                GetWindowRect(Handle, out r);
                Point client = form.PointToScreen(Point.Empty);
                int width = r.Right - r.Left, height = r.Bottom - r.Top, border = client.Y - r.Top;
                if (border <= 0 || width <= 2 * border || height <= 2 * border) return;
                IntPtr dc = GetWindowDC(Handle);
                if (dc == IntPtr.Zero) return;
                try
                {
                    TitleBarStyle s = host.titleBar.Style;
                    using (Graphics g = Graphics.FromHdc(dc))
                    using (var fill = new SolidBrush(s.FillColor.ToDrawingColor()))
                    using (var line = new Pen(host.titleBar.IsActive ? SystemColors.ControlDarkDark : SystemColors.ControlDark))
                    {
                        g.ExcludeClip(new Rectangle(border, border, width - 2 * border, height - 2 * border));
                        g.FillRectangle(fill, 0, 0, width, height);
                        g.DrawRectangle(line, 0, 0, width - 1, height - 1);
                    }
                }
                finally { ReleaseDC(Handle, dc); }
            }

            protected override void WndProc(ref Message m)
            {
                if (DrawsMinimized && OnMinimizedBar(ref m)) return;
                switch (m.Msg)
                {
                    case WM_NCUAHDRAWCAPTION:   // the visual styles paint a caption of their own accord
                    case WM_NCUAHDRAWFRAME:
                        if (Replaces && IsChild) return;
                        break;
                    case WM_ENTERSIZEMOVE:
                        moving = true;
                        break;
                    case WM_EXITSIZEMOVE:
                        moving = false;
                        break;
                    case WM_WINDOWPOSCHANGED:
                        bool normal = !IsIconic(Handle) && !IsZoomed(Handle);
                        if (normal && !wasNormal && Replaces) restored = SizeOf(Handle);
                        wasNormal = normal;
                        try { base.WndProc(ref m); }
                        finally { restored = null; }
                        return;
                    case WM_WINDOWPOSCHANGING:
                        base.WndProc(ref m);
                        if (DrawsMinimized)
                        {
                            // Windows gives it the size of its own small bar, and places it among those
                            int first = 2 * IntPtr.Size, flags = Marshal.ReadInt32(m.LParam, first + 16);
                            if ((flags & NoSize) == 0)
                            {
                                Marshal.WriteInt32(m.LParam, first + 8, MinimizedWidth);
                                Marshal.WriteInt32(m.LParam, first + 12, host.BarHeight);
                            }
                            if ((flags & NoMove) == 0 && !moving)
                            {
                                Point place = MinimizedPlace();
                                Marshal.WriteInt32(m.LParam, first, place.X);
                                Marshal.WriteInt32(m.LParam, first + 4, place.Y);
                            }
                            return;
                        }
                        if (!restored.HasValue) return;
                        // a form restored sizes itself for the client area it had plus a caption: it has none, so not that
                        int at = 2 * IntPtr.Size + 8, width = Marshal.ReadInt32(m.LParam, at), height = Marshal.ReadInt32(m.LParam, at + 4);
                        if ((Marshal.ReadInt32(m.LParam, at + 8) & 1) == 0 && width == restored.Value.Width
                            && height > restored.Value.Height && height <= restored.Value.Height + 2 * SystemInformation.CaptionHeight)
                            Marshal.WriteInt32(m.LParam, at + 4, restored.Value.Height);
                        return;
                    case WM_NCCALCSIZE:
                        // the window's rectangle comes in, its client area goes out (the first of the structure's too)
                        int left = Marshal.ReadInt32(m.LParam, 0), top = Marshal.ReadInt32(m.LParam, 4);
                        base.WndProc(ref m);
                        if (!Replaces || IsChild || IsIconic(Handle)) return;
                        // maximized, the borders are off the screen, the top one too
                        int border = IsZoomed(Handle) ? Marshal.ReadInt32(m.LParam, 0) - left : 0;
                        Marshal.WriteInt32(m.LParam, 4, top + border);
                        return;
                    case WM_STYLECHANGING:
                        base.WndProc(ref m);
                        // Windows Forms sets the styles again when a property changes
                        if ((int)m.WParam.ToInt64() == GWL_STYLE && Replaces && IsChild)
                            Marshal.WriteInt32(m.LParam, 4, Marshal.ReadInt32(m.LParam, 4) & ~WS_DLGFRAME);
                        return;
                    case WM_STYLECHANGED:
                        base.WndProc(ref m);
                        host.SyncWithForm();   // MinimizeBox, MaximizeBox, ControlBox
                        return;
                    case WM_SIZE:
                        base.WndProc(ref m);
                        hover = pressed = -1;
                        if (Handle != IntPtr.Zero && IsChild) Apply();
                        return;
                    case WM_NCACTIVATE:
                        host.ShowActive(m.WParam != IntPtr.Zero);
                        if (DrawsBorder || DrawsMinimized) m.LParam = new IntPtr(-1);   // Windows paints nothing
                        base.WndProc(ref m);
                        PaintBorder();
                        PaintMinimized();
                        return;
                    case WM_NCPAINT:
                        base.WndProc(ref m);   // the scroll bars, if any
                        PaintBorder();
                        return;
                }
                base.WndProc(ref m);
            }
        }

        private static Size SizeOf(IntPtr window)
        {
            NativeRect r;
            GetWindowRect(window, out r);
            return new Size(r.Right - r.Left, r.Bottom - r.Top);
        }

        private struct TrackMouse { public int Size, Flags; public IntPtr Window; public int HoverTime; }

        private struct NativeRect { public int Left, Top, Right, Bottom; }

        private const int WM_SYSCOMMAND = 0x112, SC_SIZE = 0xF000, SC_MOVE = 0xF010, SC_MINIMIZE = 0xF020, SC_MAXIMIZE = 0xF030, SC_RESTORE = 0xF120;
        private const int TPM_RETURNCMD = 0x100, TPM_RIGHTBUTTON = 2;

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int index, int value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int width, int height, int flags);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr dc);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out NativeRect rect);
        [DllImport("user32.dll")] private static extern bool AdjustWindowRectEx(ref NativeRect rect, int style, bool menu, int exStyle);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool TrackMouseEvent(ref TrackMouse track);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool revert);
        [DllImport("user32.dll")] private static extern int EnableMenuItem(IntPtr menu, int item, int flags);
        [DllImport("user32.dll")] private static extern int TrackPopupMenuEx(IntPtr menu, int flags, int x, int y, IntPtr hWnd, IntPtr area);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }
}
