using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Controls;
using Control = System.Windows.Forms.Control;
using UA = AtlasPlot.Interactivity.UserActions;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// A ribbon (<see cref="Controls.Ribbon"/>) as a Windows Forms control, above the other controls of a form: docked
    /// at the top, as tall as the ribbon (only its tabs when it is minimized), and its menus, galleries and the groups of
    /// a minimized ribbon open over the controls under it.
    /// <code>
    /// var ribbonHost = new RibbonHost();          // Dock = Top
    /// RibbonTab home = ribbonHost.Ribbon.AddTab("Home");
    /// form.Controls.Add(myGrid);                  // Dock = Fill, under the ribbon
    /// form.Controls.Add(ribbonHost);
    /// </code>
    /// </summary>
    /// <remarks>
    /// The ribbon is drawn in a figure as tall as the room under the control in its form, so what opens has the room it
    /// would have in the window. While something is open, a part of the form under the ribbon shows that figure over a
    /// picture of the controls taken as it opened; a click outside it, the form moving or another window taking the
    /// keyboard closes it. It draws with Skia.
    /// </remarks>
    public class RibbonHost : FigureControl
    {
        private readonly Ribbon ribbon;
        private readonly PopupPart part;
        private Form form;
        private int lastHeight = -1;
        private bool fitting;

        /// <summary>A host with an empty ribbon: add its tabs to <see cref="Ribbon"/>.</summary>
        public RibbonHost() : this(new Ribbon()) { }

        /// <summary>A host showing <paramref name="ribbon"/>.</summary>
        public RibbonHost(Ribbon ribbon) : base(FigureRendering.Skia)
        {
            this.ribbon = ribbon ?? throw new ArgumentNullException(nameof(ribbon));
            Figure.Background = new ScottPlot.Color(0, 0, 0, 0);   // nothing under the ribbon: what is under the control shows
            Figure.Add(ribbon, DockPlacement.Top);
            ribbon.MinimizedChanged += (s, e) =>
            {
                FitHeight();
                MinimizedChanged?.Invoke(this, EventArgs.Empty);
            };
            part = new PopupPart(this);
            HookPart(part, () => new Point(0, Height));
            base.Dock = DockStyle.Top;
            Height = RibbonHeight;
        }

        /// <summary>The ribbon: its tabs, groups, commands, style.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Ribbon Ribbon { get { return ribbon; } }

        /// <summary>
        /// True to show only the tabs (the control gets shorter, the controls under it move up); a click on a tab opens its
        /// groups over them. A double click on a tab, or Ctrl+F1, toggles it too.
        /// </summary>
        [DefaultValue(false)]
        public bool IsMinimized
        {
            get { return ribbon.IsMinimized; }
            set { ribbon.IsMinimized = value; }
        }

        /// <summary>Raised when the ribbon is minimized or restored (and the control's height changed).</summary>
        public event EventHandler MinimizedChanged;

        /// <summary>Minimizes the ribbon, or restores it.</summary>
        public void ToggleMinimized() { IsMinimized = !IsMinimized; }

        /// <summary>The height the ribbon wants: its tabs, and its groups unless it is minimized.</summary>
        [Browsable(false)]
        public int RibbonHeight { get { return Math.Max(1, (int)Math.Ceiling(ribbon.DesiredSize.Height)); } }

        /// <summary>Whether a menu, a gallery or the groups of a minimized ribbon are open over the controls under it.</summary>
        [Browsable(false)]
        public bool IsPopupOpen { get { return part.Visible; } }

        /// <summary>Closes what is open over the controls under the ribbon (Esc does it too).</summary>
        public void ClosePopup()
        {
            if (!part.Visible) return;
            ribbon.ClosePopup();
            // the drop-downs of the controls in the ribbon close on Esc
            Host.Send(new UA.KeyDown(Interactivity.Key.Escape));
            Host.Send(new UA.KeyUp(Interactivity.Key.Escape));
        }

        // ---- the figure: as tall as the room under the control in its form ----

        internal override Size FigureSize(Size surface)
        {
            if (ribbon == null) return surface;   // the base constructor, before this one
            Control area = Area;
            int room = surface.Height;
            if (area != null && IsHandleCreated && area.IsHandleCreated)
            {
                int top = area.PointToClient(PointToScreen(Point.Empty)).Y;
                room = Math.Max(room, area.ClientSize.Height - top);
            }
            return new Size(surface.Width, Math.Max(room, RibbonHeight));
        }

        // where what opens can go: the form (over any of its controls), or the parent outside a form
        private Control Area { get { return (Control)form ?? Parent; } }

        /// <inheritdoc/>
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (part == null) return;
            Form f = FindForm();
            if (f != form)
            {
                if (form != null)
                {
                    form.Resize -= OnFormMoved;
                    form.Move -= OnFormMoved;
                    form.Deactivate -= OnFormDeactivate;
                }
                form = f;
                if (form != null)
                {
                    form.Resize += OnFormMoved;
                    form.Move += OnFormMoved;
                    form.Deactivate += OnFormDeactivate;
                }
            }
            if (part.Parent != Area)
            {
                if (part.Parent != null) part.Parent.Controls.Remove(part);
                if (Area != null) Area.Controls.Add(part);
                part.Visible = false;
            }
            UpdateFigureSize();
        }

        /// <inheritdoc/>
        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            UpdateFigureSize();
        }

        /// <inheritdoc/>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateFigureSize();
        }

        private void OnFormMoved(object sender, EventArgs e)
        {
            if (part.Visible) ClosePopup();
            UpdateFigureSize();
        }

        private void OnFormDeactivate(object sender, EventArgs e) { ClosePopup(); }

        /// <inheritdoc/>
        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            ClosePopup();
        }

        /// <inheritdoc/>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F1)) { ToggleMinimized(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---- after each frame: the height, and what is open ----

        internal override void OnSkiaFrame()
        {
            if (part == null || !IsHandleCreated) return;
            // the control's height and what is shown under it change outside the painting
            if (fitting) return;
            fitting = true;
            BeginInvoke((Action)(() =>
            {
                fitting = false;
                FitHeight();
                int bottom = PopupBottom();
                if (bottom > Height + 1) ShowPart(bottom);
                else HidePart();
            }));
            if (part.Visible) part.Invalidate();
        }

        private void FitHeight()
        {
            int h = RibbonHeight;
            if (h == lastHeight && Height == h) return;
            lastHeight = h;
            if (Height != h) Height = h;
            UpdateFigureSize();
        }

        // how far down what the last frame showed reaches: the ribbon, and what it opened (its popups' ink)
        private int PopupBottom()
        {
            float bottom = 0;
            Size figure = FigureSize(ClientSize);
            foreach (ElementLayout layout in Figure.LastLayout)
            {
                ScottPlot.PixelRect r = layout.Rect;
                if (r.Width <= 0 || r.Height <= 0) continue;
                // a tooltip under the ribbon shows over the controls too; the layer of tooltips itself covers the figure
                var tooltips = layout.Element as Tooltips;
                if (tooltips != null)
                {
                    SkiaSharp.SKRect? bubble = tooltips.ShownBubble;
                    if (bubble.HasValue && bubble.Value.Bottom + 8 > bottom) bottom = bubble.Value.Bottom + 8;
                    continue;
                }
                if (r.Height >= figure.Height - 1) continue;   // a layer over the whole figure (nothing of the ribbon)
                // an element seen only in a container's viewport reaches no further than it
                float b = Math.Min(r.Bottom, layout.Clip.Bottom) + layout.Element.InkOverflow;
                if (b > bottom) bottom = b;
            }
            return (int)Math.Ceiling(Math.Min(bottom, figure.Height));
        }

        private void ShowPart(int bottom)
        {
            Control area = Area;
            if (area == null) return;
            Point corner = area.PointToClient(PointToScreen(new Point(0, Height)));
            var bounds = new Rectangle(corner.X, corner.Y, Width, Math.Min(bottom - Height, area.ClientSize.Height - corner.Y));
            if (bounds.Height <= 0) return;
            if (!part.Visible)
            {
                // what the controls under the ribbon look like now, as far down as anything can open
                Size figure = FigureSize(ClientSize);
                part.Capture(PointToScreen(new Point(0, Height)), new Size(Width, Math.Max(1, figure.Height - Height)));
                part.Bounds = bounds;
                part.Visible = true;
                part.BringToFront();
                OutsideClicks.Watch(this);
            }
            else if (part.Bounds != bounds) part.Bounds = bounds;
            part.Invalidate();
        }

        private void HidePart()
        {
            if (!part.Visible) return;
            part.Visible = false;
            part.Release();
            OutsideClicks.Stop(this);
        }

        // a click anywhere but on the ribbon or what it opened closes it, as a menu does
        internal void ClickedAt(IntPtr window)
        {
            if (!part.Visible || window == part.Handle || IsMine(window)) return;
            ClosePopup();
        }

        private bool IsMine(IntPtr window)
        {
            for (Control c = Control.FromHandle(window); c != null; c = c.Parent)
                if (c == this) return true;
            return false;
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                OutsideClicks.Stop(this);
                if (form != null)
                {
                    form.Resize -= OnFormMoved;
                    form.Move -= OnFormMoved;
                    form.Deactivate -= OnFormDeactivate;
                }
                part.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>The part of the figure under the ribbon, shown over a picture of the controls it covers.</summary>
        private sealed class PopupPart : Control
        {
            private readonly RibbonHost owner;
            private Bitmap under;

            public PopupPart(RibbonHost owner)
            {
                this.owner = owner;
                Visible = false;
                TabStop = false;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
                SetStyle(ControlStyles.Selectable, false);
            }

            public void Capture(Point screen, Size size)
            {
                Release();
                under = new Bitmap(size.Width, size.Height);
                using (Graphics g = Graphics.FromImage(under))
                {
                    try { g.CopyFromScreen(screen, Point.Empty, size); }
                    catch (Win32Exception) { g.Clear(owner.BackColor); }   // a locked screen
                }
            }

            public void Release()
            {
                if (under != null) under.Dispose();
                under = null;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (under != null) e.Graphics.DrawImageUnscaled(under, 0, 0);
                else e.Graphics.Clear(owner.BackColor);
                Bitmap frame = owner.SkiaFrame;
                if (frame == null) return;
                int h = Math.Min(Height, frame.Height - owner.Height);
                if (h > 0)
                    e.Graphics.DrawImage(frame, new Rectangle(0, 0, Math.Min(Width, frame.Width), h),
                        new Rectangle(0, owner.Height, Math.Min(Width, frame.Width), h), GraphicsUnit.Pixel);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Release();
                base.Dispose(disposing);
            }
        }

        /// <summary>Hears the mouse presses of the application while a ribbon has something open.</summary>
        private sealed class OutsideClicks : IMessageFilter
        {
            private static readonly OutsideClicks Instance = new OutsideClicks();
            private static readonly System.Collections.Generic.List<RibbonHost> Hosts = new System.Collections.Generic.List<RibbonHost>();

            public static void Watch(RibbonHost host)
            {
                if (Hosts.Contains(host)) return;
                if (Hosts.Count == 0) Application.AddMessageFilter(Instance);
                Hosts.Add(host);
            }

            public static void Stop(RibbonHost host)
            {
                if (!Hosts.Remove(host)) return;
                if (Hosts.Count == 0) Application.RemoveMessageFilter(Instance);
            }

            public bool PreFilterMessage(ref Message m)
            {
                const int WM_LBUTTONDOWN = 0x0201, WM_RBUTTONDOWN = 0x0204, WM_MBUTTONDOWN = 0x0207, WM_NCLBUTTONDOWN = 0x00A1, WM_NCRBUTTONDOWN = 0x00A4;
                if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_RBUTTONDOWN || m.Msg == WM_MBUTTONDOWN || m.Msg == WM_NCLBUTTONDOWN || m.Msg == WM_NCRBUTTONDOWN)
                    foreach (RibbonHost host in Hosts.ToList()) host.ClickedAt(m.HWnd);
                return false;   // the click goes on
            }
        }
    }
}
