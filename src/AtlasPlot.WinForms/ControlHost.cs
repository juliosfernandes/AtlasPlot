using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Controls;
using Control = System.Windows.Forms.Control;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// One control of AtlasPlot (a combo box, a date picker, a panel with a whole toolbar) as a Windows Forms control,
    /// among the others of a form: as large as it wants to be, over the color of what it is in, and what it opens (lists,
    /// menus, calendars, color panels, tooltips) reaches past it and past the form.
    /// <code>
    /// var units = new AtlasPlot.Controls.ComboBox("mm", "cm", "m");
    /// form.Controls.Add(new ControlHost(units) { Location = new Point(12, 12) });
    /// </code>
    /// </summary>
    /// <remarks>
    /// With <see cref="AutoSize"/> (the default) it follows the size of its <see cref="Content"/>, also in the layout panels
    /// of Windows Forms; docked, it stretches along its edge and the content with it. Tab goes through the controls in it,
    /// then to the next control of the form. It draws with Skia.
    /// </remarks>
    public class ControlHost : FigureControl
    {
        private readonly AnchorPlacement placement = AnchorPlacement.Fill();
        private FigureElement content;
        private Size fitted;
        private bool fitting;

        /// <summary>A host without content yet: set <see cref="Content"/>.</summary>
        public ControlHost() : this(null) { }

        /// <summary>A host showing <paramref name="content"/>.</summary>
        public ControlHost(FigureElement content) : base(FigureRendering.Skia)
        {
            Figure.Padding = 0;
            Host.Input.WrapsFocus = false;   // after its last control, Tab goes on in the form
            ShowContextMenu = false;         // the figure's (save image, autoscale); the content's own menus open
            AllowPopupsOutside = true;
            ResetBackColor();                // the color of what it is in
            UpdateBackground();
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            base.AutoSize = true;
            Content = content;
            Host.RedrawRequested += (s, e) => ScheduleFit();
        }

        /// <summary>The control shown: any element of a figure, a panel to show several. Null: none.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public FigureElement Content
        {
            get { return content; }
            set
            {
                if (value == content) return;
                if (content != null) Figure.Remove(content);
                content = value;
                if (content != null)
                {
                    Figure.Add(content, placement);
                    UpdateContentEnabled();
                }
                Fit();
                Redraw();
            }
        }

        /// <summary>True (the default) to be as large as the <see cref="Content"/> wants, whenever that changes; false to keep the size given, which the content fills.</summary>
        [Browsable(true)]
        [EditorBrowsable(EditorBrowsableState.Always)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(true)]
        public override bool AutoSize
        {
            get { return base.AutoSize; }
            set
            {
                base.AutoSize = value;
                fitted = Size.Empty;
                Fit();
            }
        }

        // ---- the size ----

        /// <summary>The size the content wants, with the room of its shadow and of the focus ring.</summary>
        public override Size GetPreferredSize(Size proposedSize)
        {
            if (content == null || !content.HasWantedSize) return Size;
            float room = 2 * UpdateRoom();
            ScottPlot.PixelSize wanted = content.WantedSize();
            return new Size(ToScreen(wanted.Width + room) + Padding.Horizontal, ToScreen(wanted.Height + room) + Padding.Vertical);
        }

        // the margin around the content: what it draws past its rectangle
        private float UpdateRoom()
        {
            float room = Math.Max(4, (float)Math.Ceiling(content.InkOverflow));
            if (placement.MarginLeft != room) placement.WithMargin(room);
            return room;
        }

        private void Fit()
        {
            if (content == null || !AutoSize) return;
            Size size = GetPreferredSize(Size.Empty);
            if (size == fitted) return;
            fitted = size;
            if (Dock == DockStyle.None) Size = size;
            if (Parent != null) Parent.PerformLayout(this, "PreferredSize");   // a layout panel, or what it is docked in, places it
        }

        internal override void OnDpiScaleChanged() { Fit(); }

        // something changed in the figure: the size its content wants may have. Not after a frame: a host out of sight draws none
        private void ScheduleFit()
        {
            if (fitting || content == null || !IsHandleCreated) return;
            fitting = true;
            BeginInvoke((Action)(() =>
            {
                fitting = false;
                if (IsDisposed || content == null) return;
                float room = placement.MarginLeft;
                Fit();
                if (UpdateRoom() != room) Redraw();
            }));
        }

        /// <inheritdoc/>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ScheduleFit();   // what changed before had no window to be fitted
        }

        // ---- the look: over the color of what it is in ----

        /// <inheritdoc/>
        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            UpdateBackground();
        }

        /// <inheritdoc/>
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            UpdateBackground();
        }

        private void UpdateBackground()
        {
            Color color = BackColor;
            for (Control c = Parent; color.A < 255 && c != null; c = c.Parent) color = c.BackColor;
            if (color.A < 255) color = SystemColors.Control;
            Figure.Background = color.ToScottPlotColor();
            Redraw();
        }

        // ---- the control as others see it ----

        /// <inheritdoc/>
        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            UpdateContentEnabled();
        }

        private readonly List<AtlasPlot.Controls.Control> disabled = new List<AtlasPlot.Controls.Control>();

        // a disabled host shows its controls disabled; those the application disabled itself stay so
        private void UpdateContentEnabled()
        {
            if (Enabled)
            {
                foreach (AtlasPlot.Controls.Control c in disabled) c.IsEnabled = true;
                disabled.Clear();
            }
            else
                foreach (AtlasPlot.Controls.Control c in Figure.Elements.OfType<AtlasPlot.Controls.Control>().Where(c => c.IsEnabled).ToArray())
                {
                    c.IsEnabled = false;
                    disabled.Add(c);
                }
            Redraw();
        }

        // ---- the keyboard: Tab comes in from the form, and goes back to it ----

        /// <inheritdoc/>
        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            // from code or an access key; a click gives the keyboard to what it is on
            if (Host.Input.KeyboardFocus == null && MouseButtons == MouseButtons.None) Host.Input.MoveFocus(true);
        }

        /// <inheritdoc/>
        protected override void Select(bool directed, bool forward)
        {
            base.Select(directed, forward);
            if (!directed) return;
            Host.Input.KeyboardFocus = null;
            Host.Input.MoveFocus(forward);
            Redraw();
        }

        internal override bool LeaveOnTab(bool forward)
        {
            var focused = Host.Input.KeyboardFocus as FigureElement;
            if ((focused != null && focused.TakesTab) || Host.Input.HasNextFocus(forward)) return false;
            Control form = (Control)FindForm() ?? TopLevelControl;
            return form != null && form != this && form.SelectNextControl(this, forward, true, true, true);
        }

        /// <inheritdoc/>
        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            Host.Input.KeyboardFocus = null;
            Redraw();
        }
    }
}
