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
    /// would have in the window. What opens under the ribbon is shown in a layered window of its own over the form: Windows
    /// blends it, alpha and all, over the controls under it, which go on drawing (an OpenGL figure too), and a click
    /// where it is transparent reaches them. A click outside it, the form moving or another window taking the keyboard
    /// closes it; the keyboard stays with the ribbon. It draws with Skia.
    /// </remarks>
    public class RibbonHost : FigureControl, IOutsideClicks
    {
        private readonly Ribbon ribbon;
        private readonly LayeredPopup part;
        private Rectangle partSource;   // the part of the figure it shows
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
            part = new LayeredPopup();
            // its pixels are the figure's, from the corner of the window on the screen
            HookPart(part, () =>
            {
                Point corner = PointToScreen(Point.Empty);
                return new Point(part.Left - corner.X, part.Top - corner.Y);
            });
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
        public int RibbonHeight { get { return Math.Max(1, ToScreen(ribbon.DesiredSize.Height)); } }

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
            return ToFigure(new Size(surface.Width, Math.Max(room, RibbonHeight)));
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
            HidePart();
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
            if (part.Visible) PresentPart();
        }

        // where the ribbon leaves a pixel transparent, the form's color shows, not a black line
        internal override void PaintUnderFrame(Graphics graphics, Size size)
        {
            Control under = Parent;
            graphics.Clear(under != null ? under.BackColor : SystemColors.Control);
        }

        internal override void OnDpiScaleChanged()
        {
            if (part == null) return;
            ClosePopup();
            HidePart();   // the frame it showed has another size
            FitHeight();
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
                if (r.Width <= 0 || r.Height <= 0 || Figure.ShowsOutside(layout.Element)) continue;
                // the menus, tooltips, drop-downs and panels drawn in a layer over the whole figure: the shapes they draw,
                // and room for their shadow
                var shaped = layout.Element as Skia.IBackdropBlur;
                if (shaped != null && r.Height >= figure.Height - 1)
                {
                    foreach (SkiaSharp.SKRoundRect shape in shaped.BackdropShapes)
                        if (!shape.Rect.IsEmpty && shape.Rect.Bottom + 20 > bottom) bottom = shape.Rect.Bottom + 20;
                    continue;
                }
                if (r.Height >= figure.Height - 1) continue;   // another layer over the whole figure
                // an element seen only in a container's viewport reaches no further than it
                float b = Math.Min(r.Bottom, layout.Clip.Bottom) + layout.Element.InkOverflow;
                if (b > bottom) bottom = b;
            }
            return ToScreen(Math.Min(bottom, figure.Height));
        }

        private void ShowPart(int bottom)
        {
            Control area = Area;
            if (area == null || form == null) return;
            // no further down than the form's client area, as the room of the figure
            int areaBottom = area.PointToScreen(new Point(0, area.ClientSize.Height)).Y;
            Point corner = PointToScreen(new Point(0, Height));
            int h = Math.Min(bottom - Height, areaBottom - corner.Y);
            if (h <= 0) { HidePart(); return; }
            partSource = new Rectangle(0, Height, Width, h);
            PresentPart();
            if (!part.Visible)
            {
                // owned by the top-level form (an MDI child cannot own a window): above it, hidden with it; not activated
                Form owner = form;
                while (owner.MdiParent != null) owner = owner.MdiParent;
                if (owner.TopLevelControl is Form) owner = (Form)owner.TopLevelControl;
                part.Show(owner);
                OutsideClicks.Watch(this);
            }
        }

        private void PresentPart()
        {
            Bitmap frame = SkiaFrame;
            if (frame == null || partSource.Height <= 0) return;
            Rectangle source = Rectangle.Intersect(partSource, new Rectangle(0, 0, frame.Width, frame.Height));
            if (source.Width <= 0 || source.Height <= 0) return;
            var bounds = new Rectangle(PointToScreen(new Point(0, source.Top)), source.Size);
            if (part.Bounds != bounds) part.Bounds = bounds;   // as the window will be: showing it keeps it so
            part.Present(frame, source, bounds.Location);
        }

        private void HidePart()
        {
            if (!part.Visible) return;
            part.Hide();
            OutsideClicks.Stop(this);
        }

        // a click anywhere but on the ribbon or what it opened closes it, as a menu does
        void IOutsideClicks.ClickedAt(IntPtr window)
        {
            if (!part.Visible || window == part.Handle || IsMine(window) || IsPopupWindow(window)) return;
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
    }
}
