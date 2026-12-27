using System;
using System.Collections.Generic;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;
using PixelSize = ScottPlot.PixelSize;

namespace AtlasPlot.Controls
{
    /// <summary>The buttons of an <see cref="AxesToolbar"/>.</summary>
    [Flags]
    public enum AxesToolbarButtons
    {
        /// <summary>None.</summary>
        None = 0,
        /// <summary>Select mode: a drag selects what is in its rectangle (right to left: deselects).</summary>
        Select = 1,
        /// <summary>Pan mode: a drag moves the view.</summary>
        Pan = 2,
        /// <summary>Zoom mode: a drag zooms to its rectangle.</summary>
        Zoom = 4,
        /// <summary>Zooms in, around the middle.</summary>
        ZoomIn = 8,
        /// <summary>Zooms out, around the middle.</summary>
        ZoomOut = 16,
        /// <summary>Fits the view to the data again.</summary>
        Restore = 32,
        /// <summary>Select, pan, zoom and restore.</summary>
        Default = Select | Pan | Zoom | Restore,
    }

    /// <summary>
    /// The buttons in the corner of an axes, as MATLAB's axes toolbar: select, pan and zoom are modes (what a drag does,
    /// with the mouse or a finger: <see cref="UserInputProcessor.DragMode"/>), shown pressed while on and turned off by a
    /// second press; restore fits the view to the data. <see cref="AddTo"/> puts one in the top right corner of the
    /// data area; make <see cref="ButtonSize"/> 40 or more for a finger.
    /// </summary>
    public class AxesToolbar : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        internal override bool FollowsViews { get { return true; } }

        private struct Item
        {
            public AxesToolbarButtons Button;
            public FigureIntent Mode;
            public IconSource Icon;
            public string Tip;
        }

        private readonly List<Item> items = new List<Item>();
        private int hover = -1, pressed = -1;
        private UserInputProcessor listening;

        /// <summary>A toolbar of <paramref name="buttons"/> for <paramref name="axes"/> (place it yourself, or use <see cref="AddTo"/>).</summary>
        public AxesToolbar(Axes2D axes, AxesToolbarButtons buttons = AxesToolbarButtons.Default)
        {
            Axes = axes ?? throw new ArgumentNullException(nameof(axes));
            this.buttons = buttons;
            Build();
        }

        /// <summary>Puts a toolbar of <paramref name="buttons"/> in the top right corner of the data area of <paramref name="axes"/>.</summary>
        public static AxesToolbar AddTo(Axes2D axes, AxesToolbarButtons buttons = AxesToolbarButtons.Default)
        {
            var toolbar = new AxesToolbar(axes, buttons);
            axes.AddHosted(toolbar, new DataAreaCorner(axes, 6, right: true));
            return toolbar;
        }

        /// <summary>The axes it acts on.</summary>
        public Axes2D Axes { get; private set; }

        /// <summary>The buttons, in the order of <see cref="AxesToolbarButtons"/>.</summary>
        public AxesToolbarButtons Buttons
        {
            get { return buttons; }
            set { if (SetProperty(ref buttons, value)) Build(); }
        }
        private AxesToolbarButtons buttons;

        /// <summary>The side of a button, in pixels (30; 40 or more for a finger).</summary>
        public float ButtonSize { get { return buttonSize; } set { SetProperty(ref buttonSize, Math.Max(12, value)); } }
        private float buttonSize = 30;

        /// <summary>A row (the default) or a column of buttons.</summary>
        public Orientation Orientation { get { return orientation; } set { SetProperty(ref orientation, value); } }
        private Orientation orientation = Orientation.Horizontal;

        /// <summary>Behind the buttons.</summary>
        public Color Background { get { return background; } set { SetProperty(ref background, value); } }
        private Color background = new Color(255, 255, 255, 225);

        /// <summary>The icons.</summary>
        public Color IconColor { get { return iconColor; } set { SetProperty(ref iconColor, value); } }
        private Color iconColor = new Color(66, 66, 66);

        /// <summary>A mode that is on: its button's fill (its icon is <see cref="ActiveIconColor"/>).</summary>
        public Color ActiveColor { get { return activeColor; } set { SetProperty(ref activeColor, value); } }
        private Color activeColor = new Color(15, 108, 189);

        /// <summary>The icon of a mode that is on.</summary>
        public Color ActiveIconColor { get { return activeIconColor; } set { SetProperty(ref activeIconColor, value); } }
        private Color activeIconColor = new Color(255, 255, 255);

        /// <summary>A button under the pointer.</summary>
        public Color HoverColor { get { return hoverColor; } set { SetProperty(ref hoverColor, value); } }
        private Color hoverColor = new Color(0, 0, 0, 22);

        /// <summary>Raised after a button was pressed: its <see cref="AxesToolbarButtons"/> value, in the arguments' <c>Button</c>.</summary>
        public event EventHandler<AxesToolbarEventArgs> ButtonClicked;

        /// <summary>The mode that is on (<see cref="UserInputProcessor.DragMode"/> of the figure), or null.</summary>
        public FigureIntent Mode
        {
            get { return Figure != null ? Figure.Input.DragMode : null; }
            set { if (Figure != null) Figure.Input.DragMode = value; Invalidate(); }
        }

        /// <inheritdoc/>
        public PixelSize DesiredSize
        {
            get
            {
                float pad = 3, length = items.Count * ButtonSize + pad * 2, thickness = ButtonSize + pad * 2;
                return Orientation == Orientation.Horizontal ? new PixelSize(length, thickness) : new PixelSize(thickness, length);
            }
        }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 300; } }

        private void Build()
        {
            items.Clear();
            Add(AxesToolbarButtons.Select, FigureIntent.SelectRegion, SelectSvg, "Select");
            Add(AxesToolbarButtons.Pan, FigureIntent.Pan, PanSvg, "Pan");
            Add(AxesToolbarButtons.Zoom, FigureIntent.ZoomToRectangle, ZoomSvg, "Zoom to a rectangle");
            Add(AxesToolbarButtons.ZoomIn, null, ZoomInSvg, "Zoom in");
            Add(AxesToolbarButtons.ZoomOut, null, ZoomOutSvg, "Zoom out");
            Add(AxesToolbarButtons.Restore, null, RestoreSvg, "Restore the view");
            Invalidate();
        }

        private void Add(AxesToolbarButtons button, FigureIntent mode, string svg, string tip)
        {
            if ((buttons & button) != 0) items.Add(new Item { Button = button, Mode = mode, Icon = IconSource.FromSvg(svg), Tip = Localization.Get(tip) });
        }

        /// <inheritdoc/>
        protected internal override void OnAdded()
        {
            base.OnAdded();
            // another toolbar, or code, changing the mode: this one shows it
            if (Figure != null && listening != Figure.Input)
            {
                listening = Figure.Input;
                listening.DragModeChanged += (s, e) => Invalidate();
            }
        }

        private SKRect ButtonRect(int i)
        {
            PixelRect r = LastRect;
            float pad = 3;
            return Orientation == Orientation.Horizontal
                ? SKRect.Create(r.Left + pad + i * ButtonSize, r.Top + pad, ButtonSize, ButtonSize)
                : SKRect.Create(r.Left + pad, r.Top + pad + i * ButtonSize, ButtonSize, ButtonSize);
        }

        private int ButtonAt(ScottPlot.Pixel p)
        {
            for (int i = 0; i < items.Count; i++) if (ButtonRect(i).Contains(p.X, p.Y)) return i;
            return -1;
        }

        /// <summary>Does what button <paramref name="button"/> does, as a press on it.</summary>
        public void Press(AxesToolbarButtons button)
        {
            int i = items.FindIndex(it => it.Button == button);
            if (i >= 0) Act(items[i]);
        }

        /// <summary>The buttons shown and their names, for a screen reader.</summary>
        internal IEnumerable<KeyValuePair<AxesToolbarButtons, string>> AutomationButtons()
        {
            foreach (Item item in items) yield return new KeyValuePair<AxesToolbarButtons, string>(item.Button, item.Tip);
        }

        private void Act(Item item)
        {
            if (item.Mode != null) Mode = Mode == item.Mode ? null : item.Mode;
            else if (item.Button == AxesToolbarButtons.Restore) Axes.AutoScale();
            else if (item.Button == AxesToolbarButtons.ZoomIn) Axes.Plot.Axes.Zoom(1.5, 1.5);
            else if (item.Button == AxesToolbarButtons.ZoomOut) Axes.Plot.Axes.Zoom(1 / 1.5, 1 / 1.5);
            Axes.Invalidate();
            Invalidate();
            EventHandler<AxesToolbarEventArgs> handler = ButtonClicked;
            if (handler != null) handler(this, new AxesToolbarEventArgs(item.Button));
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            int at = ButtonAt(mouse.Pixel);
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed) { pressed = at; Invalidate(); return at >= 0 ? InputResult.Primary : InputResult.Consumed; }
                int was = pressed;
                pressed = -1;
                if (was >= 0 && was == at) { Act(items[at]); return InputResult.Done; }
                Invalidate();
                return InputResult.Consumed;
            }
            if (action is MouseMove)
            {
                if (at != hover)
                {
                    hover = at;
                    ToolTip = at >= 0 ? items[at].Tip : null;
                    Invalidate();
                }
                return pressed >= 0 ? InputResult.Held : InputResult.Consumed;
            }
            return button != null ? InputResult.Consumed : InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e)
        {
            hover = -1;
            Invalidate();
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            var box = SKRect.Create(rect.Left, rect.Top, rect.Width, rect.Height);
            using (SKPaint fill = ControlPainter.Fill(Background)) canvas.DrawRoundRect(box, 7, 7, fill);
            using (SKPaint border = ControlPainter.Stroke(new Color(0, 0, 0, 30), 1)) canvas.DrawRoundRect(box, 7, 7, border);
            FigureIntent mode = Mode;
            for (int i = 0; i < items.Count; i++)
            {
                SKRect b = ButtonRect(i);
                bool on = items[i].Mode != null && items[i].Mode == mode;
                SKRect inner = SKRect.Create(b.Left + 2, b.Top + 2, b.Width - 4, b.Height - 4);
                if (on) using (SKPaint p = ControlPainter.Fill(ActiveColor)) canvas.DrawRoundRect(inner, 5, 5, p);
                else if (i == hover || i == pressed) using (SKPaint p = ControlPainter.Fill(HoverColor)) canvas.DrawRoundRect(inner, 5, 5, p);
                float icon = ButtonSize * 0.58f;
                var spot = SKRect.Create(b.MidX - icon / 2, b.MidY - icon / 2, icon, icon);
                items[i].Icon.Draw(canvas, spot, on ? ActiveIconColor : IsEnabled ? IconColor : IconColor.WithAlpha(110), IsEnabled);
            }
        }

        // the icons (24 × 24, drawn in the button's color)
        private const string SelectSvg = "<svg viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round'>"
            + "<path d='M3 3h3M9 3h3M15 3h2M3 3v3M3 9v3M3 15v2M17 3v3M3 17h3M9 17h2'/>"
            + "<path d='M13 12l8 3-3.5 1.5L16 20z' fill='currentColor'/></svg>";
        private const string PanSvg = "<svg viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>"
            + "<path d='M12 3v18M3 12h18M12 3l-3 3M12 3l3 3M12 21l-3-3M12 21l3-3M3 12l3-3M3 12l3 3M21 12l-3-3M21 12l-3 3'/></svg>";
        private const string ZoomSvg = "<svg viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round'>"
            + "<circle cx='10' cy='10' r='6.5'/><path d='M15 15l6 6'/><rect x='7.5' y='7.5' width='5' height='5' stroke-width='1.6'/></svg>";
        private const string ZoomInSvg = "<svg viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round'>"
            + "<circle cx='10' cy='10' r='6.5'/><path d='M15 15l6 6M10 7v6M7 10h6'/></svg>";
        private const string ZoomOutSvg = "<svg viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round'>"
            + "<circle cx='10' cy='10' r='6.5'/><path d='M15 15l6 6M7 10h6'/></svg>";
        private const string RestoreSvg = "<svg viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>"
            + "<path d='M3 11l9-8 9 8M5.5 9v12h4.5v-6h4v6h4.5V9'/></svg>";
    }

    /// <summary>A button of an <see cref="AxesToolbar"/> was pressed.</summary>
    public class AxesToolbarEventArgs : EventArgs
    {
        internal AxesToolbarEventArgs(AxesToolbarButtons button) { Button = button; }

        /// <summary>Which button.</summary>
        public AxesToolbarButtons Button { get; private set; }
    }
}
