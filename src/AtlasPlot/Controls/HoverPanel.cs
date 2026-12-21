using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Animations;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>The picture on a <see cref="HoverPanel"/>'s button.</summary>
    public enum PanelIcon
    {
        /// <summary>A gear (settings).</summary>
        Gear,
        /// <summary>Three sliders (adjustments).</summary>
        Tune,
        /// <summary>Three lines (a menu).</summary>
        Menu,
        /// <summary>Three dots (more).</summary>
        Dots,
        /// <summary>An "i" in a circle (information).</summary>
        Info,
        /// <summary>A brush-tip palette of three dots (colors and styles).</summary>
        Palette,
    }

    /// <summary>Where a <see cref="HoverPanel"/> opens, from its button.</summary>
    public enum PanelSide
    {
        /// <summary>Toward the middle of the figure: below a button at the top, to the left of one at the right...</summary>
        Auto,
        /// <summary>Below the button.</summary>
        Below,
        /// <summary>Above the button.</summary>
        Above,
        /// <summary>To the left of the button.</summary>
        Left,
        /// <summary>To the right of the button.</summary>
        Right,
    }

    /// <summary>
    /// The look of a <see cref="HoverPanel"/>'s panel. Presets: <see cref="Light"/>, <see cref="Dark"/> and
    /// <see cref="Glass"/> (translucent: the plot shows through). Colors may have alpha.
    /// </summary>
    public class PanelStyle
    {
        /// <summary>Background of the panel.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Border of the panel (transparent: none).</summary>
        public Color BorderColor { get; set; } = new Color(229, 231, 235);
        /// <summary>Border width.</summary>
        public float BorderWidth { get; set; } = 1;
        /// <summary>Corner radius, in pixels.</summary>
        public float CornerRadius { get; set; } = 12;
        /// <summary>Space between the panel's edge and its controls.</summary>
        public float Padding { get; set; } = 12;
        /// <summary>Space between two controls.</summary>
        public float Spacing { get; set; } = 4;
        /// <summary>Space between the button and the panel.</summary>
        public float Offset { get; set; } = 6;
        /// <summary>Width of the panel.</summary>
        public float Width { get; set; } = 260;
        /// <summary>Color of the title.</summary>
        public Color TitleColor { get; set; } = new Color(17, 24, 39);
        /// <summary>Size of the title.</summary>
        public float TitleFontSize { get; set; } = 14;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text of the tabs.</summary>
        public Color TabTextColor { get; set; } = new Color(107, 114, 128);
        /// <summary>Text and underline of the chosen tab.</summary>
        public Color TabAccentColor { get; set; } = new Color(37, 99, 235);
        /// <summary>Line under the tabs.</summary>
        public Color TabLineColor { get; set; } = new Color(229, 231, 235);
        /// <summary>Height of the row of tabs.</summary>
        public float TabHeight { get; set; } = 30;
        /// <summary>Shadow under the panel (transparent: none).</summary>
        public Color ShadowColor { get; set; } = new Color(0, 0, 0, 45);
        /// <summary>Blur of the shadow.</summary>
        public float ShadowBlur { get; set; } = 20;
        /// <summary>How far down the shadow falls.</summary>
        public float ShadowOffsetY { get; set; } = 6;

        /// <summary>
        /// Frosted glass: blur of what lies below the panel, in pixels (0: none). Use it with a translucent
        /// <see cref="FillColor"/>. The plot below is drawn again for it (not in SVG and PDF).
        /// </summary>
        public float BackdropBlur { get; set; }

        /// <summary>A copy to change without touching this one.</summary>
        public PanelStyle Clone() { return (PanelStyle)MemberwiseClone(); }

        /// <summary>A white panel with a soft shadow.</summary>
        public static PanelStyle Light() { return new PanelStyle(); }

        /// <summary>A dark gray panel (give its controls dark styles too).</summary>
        public static PanelStyle Dark()
        {
            return new PanelStyle
            {
                FillColor = new Color(31, 41, 55), BorderColor = new Color(55, 65, 81), TitleColor = new Color(243, 244, 246),
                ShadowColor = new Color(0, 0, 0, 90), TabTextColor = new Color(156, 163, 175), TabAccentColor = new Color(96, 165, 250),
                TabLineColor = new Color(55, 65, 81),
            };
        }

        /// <summary>Frosted glass: a translucent white panel over the plot, blurred.</summary>
        public static PanelStyle Frosted()
        {
            return new PanelStyle { FillColor = new Color(255, 255, 255, 140), BorderColor = new Color(255, 255, 255, 200), BackdropBlur = 16, ShadowColor = new Color(0, 0, 0, 40) };
        }

        /// <summary>Dark frosted glass: a translucent dark panel over the plot, blurred (give its controls dark styles too).</summary>
        public static PanelStyle FrostedDark()
        {
            PanelStyle s = Dark();
            s.FillColor = new Color(17, 24, 39, 150);
            s.BorderColor = new Color(255, 255, 255, 40);
            s.TabLineColor = new Color(255, 255, 255, 40);
            s.BackdropBlur = 16;
            return s;
        }

        /// <summary>A translucent white panel: the plot shows through it.</summary>
        public static PanelStyle Glass(byte alpha = 200)
        {
            return new PanelStyle { FillColor = new Color(255, 255, 255, alpha), BorderColor = new Color(255, 255, 255, 230), ShadowColor = new Color(0, 0, 0, 35) };
        }
    }

    /// <summary>
    /// A button drawn in the figure (a gear by default) that opens a panel of controls: toggles, sliders, buttons,
    /// menus, any element. The panel opens when the mouse comes over the button (or on a click or a tap), stays open
    /// while the mouse is over the button or the panel, and closes shortly after it leaves (a tap outside closes it on
    /// a touch screen). Add the controls with <see cref="Add"/>: they are stacked from the top, one per row.
    /// </summary>
    public class HoverPanel : Control, ISkiaRenderable, IInputElement, IHoverable, IPointerWatcher, IDesiredSize
    {
        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                return new ScottPlot.PixelSize(36, 36);
            }
        }

        private sealed class Row
        {
            public FigureElement Element;
            public float Height;
            public int Tab;
        }

        /// <summary>The panel's background: it takes the clicks between the controls so they do not reach the plot.</summary>
        private sealed class Surface : FigureElement, ISkiaRenderable, IInputElement, IHoverable, IBackdropBlur
        {
            public float BackdropBlur { get { return owner.Style.BackdropBlur; } }
            public IEnumerable<SKRoundRect> BackdropShapes
            {
                get
                {
                    PixelRect r = owner.panelRect;
                    yield return new SKRoundRect(new SKRect(r.Left, r.Top, r.Right, r.Bottom), owner.Style.CornerRadius);
                }
            }
            private readonly HoverPanel owner;
            public Surface(HoverPanel owner) { this.owner = owner; IsVisible = false; ZIndex = 900; }
            public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options) { owner.DrawPanel(canvas, owner.panelRect); }
            InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
            {
                // the margin around the panel is only room for its shadow
                var mouse = action as IMouseAction;
                if (mouse == null || action is MouseMove || !owner.panelRect.Contains(mouse.Pixel)) return InputResult.None;
                var button = action as IMouseButtonAction;
                int tab = owner.TabAt(mouse.Pixel);
                if (button != null && button.IsPressed && button.Button == MouseButton.Left && tab >= 0)
                {
                    owner.SelectedTab = tab;
                    return InputResult.Done;
                }
                return InputResult.Consumed;
            }
            void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }
            void IHoverable.OnPointerExited(ItemPointerEventArgs e) { }
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly Surface surface;
        private IFrameUpdate closing;
        private double closeStart = double.NaN;
        private bool pressed;
        private PixelRect panelRect;

        /// <summary>A panel titled <paramref name="title"/> (null: no title) behind a <paramref name="icon"/> button.</summary>
        public HoverPanel(string title = null, PanelIcon icon = PanelIcon.Gear)
        {
            Title = title;
            Icon = icon;
            surface = new Surface(this);
        }

        /// <summary>The title at the top of the panel (null: none).</summary>
        public string Title { get { return titleValue; } set { SetProperty(ref titleValue, value); } }
        private string titleValue;

        /// <summary>The picture on the button.</summary>
        public PanelIcon Icon { get { return iconValue; } set { SetProperty(ref iconValue, value); } }
        private PanelIcon iconValue;

        /// <summary>Draws the button's picture instead of <see cref="Icon"/>: the canvas, the square to fill, the color.</summary>
        public Action<SKCanvas, SKRect, Color> DrawIcon { get { return drawIcon; } set { SetProperty(ref drawIcon, value); } }
        private Action<SKCanvas, SKRect, Color> drawIcon;

        /// <summary>The look of the button (a rounded square, <see cref="ControlStyle.Light"/> by default).</summary>
        public ControlStyle ButtonStyle { get { return buttonStyle; } set { SetProperty(ref buttonStyle, value); SetByHand("ButtonStyle"); } }
        private ControlStyle buttonStyle = ControlStyle.Light();

        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return ControlPainter.ShadowRoom(ButtonStyle); } }

        /// <summary>The look of the panel.</summary>
        public PanelStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private PanelStyle style = PanelStyle.Light();

        /// <summary>Where the panel opens.</summary>
        public PanelSide Side { get { return sideValue; } set { SetProperty(ref sideValue, value); } }
        private PanelSide sideValue = PanelSide.Auto;

        /// <summary>True: the panel opens when the mouse comes over the button. False: only on a click.</summary>
        public bool OpensOnHover { get { return opensOnHover; } set { SetProperty(ref opensOnHover, value); } }
        private bool opensOnHover = true;

        /// <summary>True: the panel closes when the mouse leaves it. False: it stays until a click outside it.</summary>
        public bool ClosesOnLeave { get { return closesOnLeave; } set { SetProperty(ref closesOnLeave, value); } }
        private bool closesOnLeave = true;

        /// <summary>Time the mouse may spend outside before the panel closes, in seconds.</summary>
        public double CloseDelay { get { return closeDelay; } set { SetProperty(ref closeDelay, value); } }
        private double closeDelay = 0.35;

        /// <summary>True while the panel is open.</summary>
        public bool IsOpen { get { return surface.IsVisible; } }

        /// <summary>True while the mouse is over the button.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>Raised when the panel opens.</summary>
        public event EventHandler Opened;

        /// <summary>Raised when the panel closes.</summary>
        public event EventHandler Closed;

        private int selectedTab;

        /// <summary>The tabs (none: one page of controls). <see cref="AddTab"/> adds one.</summary>
        public List<string> Tabs { get; } = new List<string>();

        /// <summary>Raised when another tab is chosen.</summary>
        public event EventHandler TabChanged;

        /// <summary>
        /// Adds a tab: the controls added after it (<see cref="Add"/>) go in it. The row of tabs shows under the title;
        /// a click on a tab shows its controls, and the panel takes their height.
        /// </summary>
        public void AddTab(string name)
        {
            Tabs.Add(name);
        }

        /// <summary>The index of the tab shown.</summary>
        public int SelectedTab
        {
            get { return selectedTab; }
            set
            {
                int v = Math.Max(0, Math.Min(Tabs.Count - 1, value));
                if (v == selectedTab) return;
                selectedTab = v;
                ShowRows();
                if (Figure != null) { Place(Figure.Input.Width, Figure.Input.Height); Figure.Layout(Figure.Input.Width, Figure.Input.Height); }
                RaiseChanged(TabChanged);
            }
        }

        private int CurrentTab { get { return Math.Max(0, Tabs.Count - 1); } }

        private bool Shown(Row row) { return Tabs.Count == 0 || row.Tab == selectedTab; }

        private void ShowRows()
        {
            foreach (Row row in rows) row.Element.IsVisible = IsOpen && Shown(row);
        }

        private SKRect TabStrip
        {
            get
            {
                PixelRect p = panelRect;
                float top = p.Top + Style.Padding + TitleHeight - (string.IsNullOrEmpty(Title) ? 4 : 2);
                return new SKRect(p.Left + Style.Padding, top, p.Right - Style.Padding, top + Style.TabHeight);
            }
        }

        private int TabAt(Pixel pixel)
        {
            if (Tabs.Count == 0) return -1;
            SKRect strip = TabStrip;
            if (!strip.Contains(pixel.X, pixel.Y)) return -1;
            return Math.Max(0, Math.Min(Tabs.Count - 1, (int)((pixel.X - strip.Left) / (strip.Width / Tabs.Count))));
        }

        /// <summary>The controls of the panel, top to bottom.</summary>
        public IEnumerable<FigureElement> Controls { get { return rows.Select(r => r.Element); } }

        /// <summary>The rectangle of the open panel, in figure pixels (from the last layout).</summary>
        public PixelRect PanelRect { get { return panelRect; } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>
        /// Adds <paramref name="control"/> as the next row of the panel, <paramref name="height"/> pixels high (0: a
        /// height that suits it). Returns it.
        /// </summary>
        public T Add<T>(T control, float height = 0) where T : FigureElement
        {
            if (control == null) throw new ArgumentNullException(nameof(control));
            var slider = control as Slider;
            if (height <= 0) height = slider != null ? (slider.Orientation == Orientation.Vertical ? 140 : 34) : control is ToggleSwitch ? 32 : 34;
            var row = new Row { Element = control, Height = height, Tab = CurrentTab };
            rows.Add(row);
            control.ZIndex = 950;
            control.IsVisible = IsOpen && Shown(row);
            if (Figure != null) Attach(Figure);
            return control;
        }

        private void Attach(Figure figure)
        {
            if (!figure.Elements.Contains(surface)) figure.Add(surface, surface.Placement ?? FigureRect.Full);
            foreach (Row row in rows)
                if (!figure.Elements.Contains(row.Element)) figure.Add(row.Element, row.Element.Placement ?? FigureRect.Full);
        }

        /// <summary>Opens the panel.</summary>
        public void Open()
        {
            StopClosing();
            if (Figure == null || IsOpen) return;
            Attach(Figure);
            Place(Figure.Input.Width, Figure.Input.Height);
            surface.IsVisible = true;
            ShowRows();
            Figure.Layout(Figure.Input.Width, Figure.Input.Height);
            RaiseChanged(Opened);
        }

        /// <summary>Closes the panel.</summary>
        public void Close()
        {
            StopClosing();
            if (!IsOpen) return;
            surface.IsVisible = false;
            foreach (Row row in rows) row.Element.IsVisible = false;
            RaiseChanged(Closed);
        }

        private float TitleHeight { get { return string.IsNullOrEmpty(Title) ? 0 : Style.TitleFontSize + 14; } }

        /// <summary>Places the panel beside the button and its controls in it, for a figure of the given size.</summary>
        private void Place(float width, float height)
        {
            PanelStyle s = Style;
            PixelRect b = LastRect;
            float w = s.Width;
            List<Row> shown = rows.Where(Shown).ToList();
            float tabs = Tabs.Count > 0 ? s.TabHeight + s.Spacing + (string.IsNullOrEmpty(Title) ? -4 : -2) : 0;
            float h = 2 * s.Padding + TitleHeight + tabs + shown.Sum(r => r.Height) + s.Spacing * Math.Max(0, shown.Count - 1);
            PanelSide side = Side;
            if (side == PanelSide.Auto)
            {
                // toward the middle: a button near the top or bottom opens down or up, one in the middle sideways
                float cx = (b.Left + b.Right) / 2, cy = (b.Top + b.Bottom) / 2;
                if (cy < height / 3) side = PanelSide.Below;
                else if (cy > height * 2 / 3) side = PanelSide.Above;
                else side = cx > width / 2 ? PanelSide.Left : PanelSide.Right;
            }
            float x, y;
            switch (side)
            {
                case PanelSide.Above: x = b.Right - w; y = b.Top - s.Offset - h; break;
                case PanelSide.Left: x = b.Left - s.Offset - w; y = b.Top; break;
                case PanelSide.Right: x = b.Right + s.Offset; y = b.Top; break;
                default: x = b.Right - w; y = b.Bottom + s.Offset; break;
            }
            if ((side == PanelSide.Below || side == PanelSide.Above) && (b.Left + b.Right) / 2 < width / 2) x = b.Left;
            x = Math.Max(2, Math.Min(width - w - 2, x));
            y = Math.Max(2, Math.Min(height - h - 2, y));
            x = (float)Math.Round(x);
            y = (float)Math.Round(y);
            panelRect = new PixelRect(x, x + w, y + h, y);
            float m = (float)Math.Ceiling(s.ShadowBlur * 1.5f + Math.Abs(s.ShadowOffsetY));   // room for the shadow
            surface.Placement = new PixelPlacement(new PixelRect(x - m, x + w + m, y + h + m, y - m));

            float top = y + s.Padding + TitleHeight + tabs;
            foreach (Row row in shown)
            {
                row.Element.Placement = new PixelPlacement(new PixelRect(x + s.Padding, x + w - s.Padding, top + row.Height, top));
                top += row.Height + s.Spacing;
            }
        }

        private bool Inside(Pixel p)
        {
            const float slack = 8;   // crossing the gap between the button and the panel does not close it
            PixelRect b = LastRect, panel = panelRect;
            bool inButton = p.X >= b.Left - slack && p.X <= b.Right + slack && p.Y >= b.Top - slack && p.Y <= b.Bottom + slack;
            bool inPanel = IsOpen && p.X >= panel.Left - slack && p.X <= panel.Right + slack && p.Y >= panel.Top - slack && p.Y <= panel.Bottom + slack;
            return inButton || inPanel;
        }

        private bool Busy(UserInputProcessor input)
        {
            // a control of the panel is being dragged, or one of its menus is open
            return input.IsHeld || (Figure != null && Figure.Elements.OfType<ContextMenu>().Any());
        }

        bool IPointerWatcher.Watch(UserInputProcessor input, IUserAction action)
        {
            if (!IsOpen) return false;
            Place(input.Width, input.Height);   // the figure may have been resized
            var mouse = action as IMouseAction;
            var button = mouse as IMouseButtonAction;
            if (button != null && button.IsPressed && !Inside(mouse.Pixel) && !Busy(input))
            {
                Close();   // a click (or a tap) elsewhere closes it, and goes on to what it was for
                return true;
            }
            if (!ClosesOnLeave) return false;
            bool outside = action is MouseLeave || (mouse != null && !Inside(mouse.Pixel));
            // starting the countdown asks for a frame: the control then keeps drawing frames until it is over
            if (outside && !Busy(input)) return StartClosing();
            if (mouse != null) StopClosing();
            return false;
        }

        private bool StartClosing()
        {
            if (closing != null || Figure == null) return false;
            closeStart = double.NaN;
            closing = new FrameUpdate(time =>
            {
                if (double.IsNaN(closeStart)) closeStart = time;
                if (time - closeStart < CloseDelay) return true;
                Close();
                return false;
            });
            Figure.FrameUpdates.Add(closing);
            return true;
        }

        private void StopClosing()
        {
            if (closing == null) return;
            if (Figure != null) Figure.FrameUpdates.Remove(closing);
            closing = null;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != MouseButton.Left) return pressed ? InputResult.Primary : InputResult.None;
            if (button.IsPressed) { pressed = true; return InputResult.Primary; }
            if (!pressed) return InputResult.None;
            pressed = false;
            if (!LastRect.Contains(button.Pixel)) return InputResult.Done;
            // a click: opens it (a touch screen has no hover), or closes it when it was opened by a click
            if (IsOpen && !OpensOnHover) Close();
            else if (IsOpen && !hoverOpened) Close();
            else { Open(); hoverOpened = false; }
            return InputResult.Done;
        }

        private bool hoverOpened;

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e)
        {
            IsPointerOver = true;
            if (OpensOnHover && !IsOpen) { Open(); hoverOpened = true; }
        }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlState state = IsOpen ? ControlState.Pressed : ControlPainter.StateOf(true, pressed, IsPointerOver && !options.Vector);
            ControlPainter.Draw(canvas, rect, ButtonStyle, state, null);
            float size = Math.Min(rect.Width, rect.Height) * 0.56f;
            var box = SKRect.Create((rect.Left + rect.Right - size) / 2, (rect.Top + rect.Bottom - size) / 2 + (state == ControlState.Pressed ? 0.5f : 0), size, size);
            if (DrawIcon != null) DrawIcon(canvas, box, ButtonStyle.TextColor);
            else PaintIcon(canvas, box, Icon, ButtonStyle.TextColor);
        }

        private void DrawPanel(SKCanvas canvas, PixelRect rect)
        {
            PanelStyle s = Style;
            var r = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            using (var shape = new SKRoundRect(r, s.CornerRadius))
                ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, s.ShadowBlur, s.ShadowOffsetY);
            using (SKPaint fill = ControlPainter.Fill(s.FillColor))
                canvas.DrawRoundRect(r, s.CornerRadius, s.CornerRadius, fill);
            if (s.BorderColor.A > 0 && s.BorderWidth > 0)
            {
                float i = s.BorderWidth / 2;
                using (SKPaint border = ControlPainter.Stroke(s.BorderColor, s.BorderWidth))
                    canvas.DrawRoundRect(new SKRect(r.Left + i, r.Top + i, r.Right - i, r.Bottom - i), s.CornerRadius - i, s.CornerRadius - i, border);
            }
            if (!string.IsNullOrEmpty(Title))
                using (SKPaint text = ControlPainter.Text(s.FontName, s.TitleFontSize, true, s.TitleColor))
                    ControlPainter.DrawTextMiddle(canvas, Title, r.Left + s.Padding, r.Top + s.Padding + (TitleHeight - 6) / 2, text);
            if (Tabs.Count > 0)
            {
                SKRect strip = TabStrip;
                float w = strip.Width / Tabs.Count;
                using (var line = new SKPaint { Color = ControlPainter.Sk(s.TabLineColor), StrokeWidth = 1 })
                    canvas.DrawLine(strip.Left, (float)Math.Round(strip.Bottom) - 0.5f, strip.Right, (float)Math.Round(strip.Bottom) - 0.5f, line);
                for (int i = 0; i < Tabs.Count; i++)
                {
                    bool chosen = i == selectedTab;
                    var cell = SKRect.Create(strip.Left + i * w, strip.Top, w, strip.Height);
                    using (SKPaint text = ControlPainter.Text(s.FontName, s.TitleFontSize - 1, chosen, chosen ? s.TabAccentColor : s.TabTextColor, SKTextAlign.Center))
                        ControlPainter.DrawTextMiddle(canvas, Tabs[i], cell.MidX, cell.MidY - 1, text);
                    if (chosen)
                        using (SKPaint bar = ControlPainter.Fill(s.TabAccentColor))
                            canvas.DrawRoundRect(new SKRect(cell.Left + 6, strip.Bottom - 2.5f, cell.Right - 6, strip.Bottom + 0.5f), 1.5f, 1.5f, bar);
                }
            }
        }

        /// <summary>Draws one of the built-in icons in <paramref name="box"/>.</summary>
        public static void PaintIcon(SKCanvas canvas, SKRect box, PanelIcon icon, Color color)
        {
            float u = box.Width;
            float cx = box.MidX, cy = box.MidY;
            using (SKPaint stroke = ControlPainter.Stroke(color, Math.Max(1.5f, u / 11)))
            using (SKPaint fill = ControlPainter.Fill(color))
            {
                switch (icon)
                {
                    case PanelIcon.Gear:
                        using (var path = new SKPath())
                        {
                            // eight teeth around a ring
                            int teeth = 8;
                            float outer = u * 0.5f, inner = u * 0.36f;
                            for (int i = 0; i < teeth * 4; i++)
                            {
                                double a = (i - 0.5) * Math.PI * 2 / (teeth * 4);
                                float rad = (i % 4 == 0 || i % 4 == 1) ? outer : inner;
                                float px = cx + rad * (float)Math.Cos(a), py = cy + rad * (float)Math.Sin(a);
                                if (i == 0) path.MoveTo(px, py); else path.LineTo(px, py);
                            }
                            path.Close();
                            path.AddCircle(cx, cy, u * 0.15f, SKPathDirection.CounterClockwise);
                            path.FillType = SKPathFillType.EvenOdd;
                            canvas.DrawPath(path, fill);
                        }
                        break;
                    case PanelIcon.Tune:
                        for (int i = 0; i < 3; i++)
                        {
                            float y = box.Top + u * (0.2f + 0.3f * i);
                            canvas.DrawLine(box.Left + u * 0.08f, y, box.Right - u * 0.08f, y, stroke);
                            float kx = box.Left + u * new[] { 0.3f, 0.68f, 0.45f }[i];
                            canvas.DrawCircle(kx, y, u * 0.12f, fill);
                        }
                        break;
                    case PanelIcon.Menu:
                        for (int i = 0; i < 3; i++)
                        {
                            float y = box.Top + u * (0.22f + 0.28f * i);
                            canvas.DrawLine(box.Left + u * 0.1f, y, box.Right - u * 0.1f, y, stroke);
                        }
                        break;
                    case PanelIcon.Dots:
                        for (int i = -1; i <= 1; i++) canvas.DrawCircle(cx + i * u * 0.32f, cy, u * 0.1f, fill);
                        break;
                    case PanelIcon.Info:
                        canvas.DrawCircle(cx, cy, u * 0.45f, stroke);
                        canvas.DrawCircle(cx, cy - u * 0.2f, u * 0.06f, fill);
                        canvas.DrawLine(cx, cy - u * 0.04f, cx, cy + u * 0.24f, stroke);
                        break;
                    case PanelIcon.Palette:
                        canvas.DrawCircle(cx, cy, u * 0.45f, stroke);
                        canvas.DrawCircle(cx - u * 0.17f, cy - u * 0.12f, u * 0.08f, fill);
                        canvas.DrawCircle(cx + u * 0.12f, cy - u * 0.2f, u * 0.08f, fill);
                        canvas.DrawCircle(cx + u * 0.2f, cy + u * 0.08f, u * 0.08f, fill);
                        break;
                }
            }
        }
    }
}
