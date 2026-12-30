using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A color chooser drawn in the figure: a box showing the color and its hex code that opens a panel with a
    /// saturation and brightness square, a hue bar, an opacity bar (<see cref="IsAlphaEnabled"/>) and a row of
    /// <see cref="PaletteColors"/>. Dragging in the panel changes the color live (<see cref="ColorChanged"/>); a click outside
    /// or Escape closes it. The box looks the way <see cref="Style"/> says, the panel the way <see cref="PanelStyle"/> says.
    /// </summary>
    public class ColorPicker : Control, ISkiaRenderable, IInputElement, IHoverable, IPointerWatcher, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                float w = 130;
                if (!string.IsNullOrEmpty(Label))
                    using (SKPaint p = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor)) w += p.MeasureText(Label) + 12;
                return new ScottPlot.PixelSize((float)Math.Ceiling(w), (float)Math.Ceiling(Style.FontSize + 2 * Style.PaddingY + 6));
            }
        }

        private Color color;
        private bool pressed;
        private ColorView open;

        /// <summary>A picker labeled <paramref name="label"/> showing <paramref name="color"/>.</summary>
        public ColorPicker(string label = null, Color? color = null)
        {
            Label = label;
            SetColor(color ?? new Color(15, 108, 189), true);
        }

        /// <summary>The text before the box (null: none).</summary>
        public string Label { get { return labelValue; } set { SetProperty(ref labelValue, value); } }
        private string labelValue;

        /// <summary>Shows the opacity bar (and the alpha in the hex code).</summary>
        public bool IsAlphaEnabled { get { return showAlphaValue; } set { SetProperty(ref showAlphaValue, value); } }
        private bool showAlphaValue = true;

        /// <summary>Ready-made colors in the panel (default: ten bright colors and gray).</summary>
        public List<Color> PaletteColors { get; } = new List<Color>
        {
            new Color(239, 68, 68), new Color(249, 115, 22), new Color(234, 179, 8), new Color(34, 197, 94), new Color(20, 184, 166),
            new Color(59, 130, 246), new Color(99, 102, 241), new Color(168, 85, 247), new Color(236, 72, 153), new Color(107, 114, 128),
        };

        /// <summary>The look of the box.</summary>
        public ControlStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private ControlStyle style = ControlStyle.Light();
        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return ControlPainter.ShadowRoom(Style); } }

        /// <summary>The look of the panel.</summary>
        public PanelStyle PanelStyle { get { return panelStyle; } set { SetProperty(ref panelStyle, value); SetByHand("PanelStyle"); } }
        private PanelStyle panelStyle = PanelStyle.Light();

        /// <summary>Color of the label.</summary>
        public Color LabelColor { get { return labelColor; } set { SetProperty(ref labelColor, value); SetByHand("LabelColor"); } }
        private Color labelColor = new Color(36, 36, 36);


        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>True while its panel is open.</summary>
        public bool IsDropDownOpen { get { return open != null && open.Figure != null; } }

        /// <summary>Raised when the color changes (live while dragging in the panel, and from code).</summary>
        public event EventHandler ColorChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>The color.</summary>
        public Color Color
        {
            get { return color; }
            set { SetColor(value, true); }
        }

        /// <summary>The color as #RRGGBB, or #RRGGBBAA when it is not opaque and <see cref="IsAlphaEnabled"/> is set.</summary>
        public string Hex
        {
            get
            {
                string hex = string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
                return IsAlphaEnabled && color.A < 255 ? hex + color.A.ToString("X2") : hex;
            }
        }

        private void SetColor(Color c, bool fromRgb)
        {
            if (open != null && fromRgb) open.Color = c;   // the open panel follows a color set from code
            if (c.R == color.R && c.G == color.G && c.B == color.B && c.A == color.A) return;
            color = c;
            RaiseChanged(ColorChanged);
        }

        internal static void ToHsv(Color c, out double h, out double s, out double v)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            v = max;
            s = max == 0 ? 0 : d / max;
            if (d == 0) h = 0;
            else if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }

        internal static Color FromHsv(double h, double s, double v, byte alpha = 255)
        {
            double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
            double r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }
            Func<double, byte> to = t => (byte)Math.Round(Math.Max(0, Math.Min(255, (t + m) * 255)));
            return new Color(to(r), to(g), to(b), alpha);
        }

        /// <summary>Opens the panel (also what a click does).</summary>
        public void Open()
        {
            if (Figure == null) return;
            Close();
            var panel = new ColorView(color) { IsAlphaEnabled = IsAlphaEnabled, Style = PanelStyle, Opener = this };
            panel.PaletteColors.Clear();
            panel.PaletteColors.AddRange(PaletteColors);
            panel.Dismiss = Close;
            panel.ColorChanged += (sender, e) => SetColor(panel.Color, false);
            panel.CloseRequested += (sender, e) => Close();
            open = panel;
            Figure.Add(panel, new PixelPlacement(PopupPlacement.Beside(Figure, LastRect, panel.Size, true)));
            Figure.Input.KeyboardFocus = panel;
            panel.LostFocus += (sender, e) => Close();
            Figure.Layout(Figure.Input.Width, Figure.Input.Height);
            Figure.InvalidateFrame();
        }

        /// <summary>Closes the panel.</summary>
        public void Close()
        {
            ColorView panel = open;
            open = null;
            if (panel == null || panel.Figure == null) return;
            if (panel.IsFocused) panel.Figure.Input.KeyboardFocus = Figure == panel.Figure && Focusable ? this : null;
            Figure figure = panel.Figure;
            figure.Remove(panel);
            figure.InvalidateFrame();
        }

        bool IPointerWatcher.Watch(UserInputProcessor input, IUserAction action)
        {
            // a press outside the panel and the box closes the panel (and goes on to what it was for)
            var button = action as IMouseButtonAction;
            if (!IsDropDownOpen || button == null || !button.IsPressed) return false;
            if (open.LastRect.Contains(button.Pixel) || LastRect.Contains(button.Pixel)) return false;
            Close();
            return true;
        }

        internal override float ErrorLabelRoom { get { return LabelRoom(Label, Style.FontName, Style.FontSize); } }

        private SKRect Box(PixelRect rect)
        {
            float left = rect.Left;
            if (!string.IsNullOrEmpty(Label))
                using (SKPaint paint = ControlPainter.Text(Style.FontName, Style.FontSize, false, LabelColor))
                    left += paint.MeasureText(Label) + 12;
            return new SKRect(left, rect.Top, rect.Right, rect.Bottom);
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var key = action as KeyDown;
            if (key != null && IsFocused && IsEnabled && (key.Key.Equals(Key.Enter) || key.Key.Equals(Key.Space)))
            {
                Open();
                return InputResult.Done;
            }
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != MouseButton.Left || !IsEnabled) return pressed ? InputResult.Primary : InputResult.None;
            if (button.IsPressed) { pressed = true; return InputResult.Primary; }
            if (!pressed) return InputResult.None;
            pressed = false;
            if (LastRect.Contains(button.Pixel)) { if (IsDropDownOpen) Close(); else Open(); }
            return InputResult.Done;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlStyle s = Style;
            SKRect box = Box(rect);
            if (!string.IsNullOrEmpty(Label))
                using (SKPaint paint = ControlPainter.Text(s.FontName, s.FontSize, false, IsEnabled ? LabelColor : s.DisabledTextColor))
                    ControlPainter.DrawTextMiddle(canvas, Label, rect.Left, box.MidY, paint);
            ControlState state = ControlPainter.StateOf(IsEnabled, pressed || IsDropDownOpen, IsPointerOver && !options.Vector);
            ControlPainter.Draw(canvas, new PixelRect(box.Left, box.Right, box.Bottom, box.Top), s, state, null);
            float size = Math.Min(box.Height - 12, 20);
            var swatch = SKRect.Create(box.Left + 7, box.MidY - size / 2, size, size);
            DrawSwatch(canvas, swatch, color, 4);
            using (SKPaint paint = ControlPainter.Text(s.FontName, s.FontSize, false, IsEnabled ? s.TextColor : s.DisabledTextColor))
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(swatch.Right, box.Top, box.Right - 4, box.Bottom));
                ControlPainter.DrawTextMiddle(canvas, Hex, swatch.Right + 8, box.MidY, paint);
                canvas.Restore();
            }
        }

        /// <summary>A rounded square of <paramref name="c"/>, over a checkerboard where it is translucent.</summary>
        internal static void DrawSwatch(SKCanvas canvas, SKRect r, Color c, float radius)
        {
            canvas.Save();
            using (var shape = new SKRoundRect(r, radius))
            {
                canvas.ClipRoundRect(shape, SKClipOperation.Intersect, true);
                if (c.A < 255) DrawChecker(canvas, r);
                using (SKPaint fill = ControlPainter.Fill(c)) canvas.DrawRect(r, fill);
            }
            canvas.Restore();
            using (SKPaint border = ControlPainter.Stroke(new Color(0, 0, 0, 40), 1))
            {
                SKRect b = r;
                b.Inflate(-0.5f, -0.5f);
                canvas.DrawRoundRect(b, radius, radius, border);
            }
        }

        internal static void DrawChecker(SKCanvas canvas, SKRect r)
        {
            using (var light = new SKPaint { Color = new SKColor(255, 255, 255) })
            using (var dark = new SKPaint { Color = new SKColor(204, 204, 204) })
            {
                canvas.DrawRect(r, light);
                const float cell = 5;
                for (float y = r.Top; y < r.Bottom; y += cell)
                    for (float x = r.Left + (((int)((y - r.Top) / cell)) % 2) * cell; x < r.Right; x += 2 * cell)
                        canvas.DrawRect(new SKRect(x, y, Math.Min(r.Right, x + cell), Math.Min(r.Bottom, y + cell)), dark);
            }
        }
    }

    /// <summary>
    /// The color chooser itself, as an element: a saturation and brightness square, a hue bar, an opacity bar
    /// (<see cref="IsAlphaEnabled"/>) and a row of <see cref="PaletteColors"/>, filling its rectangle (see
    /// <see cref="PreferredSize"/>). Dragging changes <see cref="Color"/> live (<see cref="ColorChanged"/>); Escape
    /// raises <see cref="CloseRequested"/>. A <see cref="ColorPicker"/> opens one; a figure of its own holding only a
    /// panel makes a color chooser for any application (the WinForms and Blazor property inspectors use one).
    /// </summary>
    public class ColorView : Control, ISkiaRenderable, IInputElement, IHoverable, IBackdropBlur, IDesiredSize, IPopup
    {
        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                return Size;
            }
        }

        private const float Pad = 12, SquareHeight = 140, BarHeight = 12, SwatchSize = 18;
        private Color color;
        private double hue, saturation, brightness;   // kept apart, so a gray keeps its hue while it is dragged
        private int dragging = -1;                     // 0 square, 1 hue, 2 alpha

        /// <summary>A panel showing <paramref name="color"/>.</summary>
        public ColorView(Color? color = null)
        {
            SetColor(color ?? new Color(15, 108, 189), true);
        }

        /// <summary>Shows the opacity bar.</summary>
        public bool IsAlphaEnabled { get { return showAlphaValue; } set { SetProperty(ref showAlphaValue, value); } }
        private bool showAlphaValue = true;

        /// <summary>Ready-made colors (default: ten bright colors and gray).</summary>
        public List<Color> PaletteColors { get; } = new List<Color>
        {
            new Color(239, 68, 68), new Color(249, 115, 22), new Color(234, 179, 8), new Color(34, 197, 94), new Color(20, 184, 166),
            new Color(59, 130, 246), new Color(99, 102, 241), new Color(168, 85, 247), new Color(236, 72, 153), new Color(107, 114, 128),
        };

        /// <summary>The look (background, border, corners, shadow, frosted glass).</summary>
        public PanelStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private PanelStyle style = PanelStyle.Light();
        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return ControlPainter.ShadowRoom(Style.ShadowColor, Style.ShadowBlur, Style.ShadowOffsetY); } }

        /// <summary>Raised when the color changes (live while dragging, and from code).</summary>
        public event EventHandler ColorChanged;

        /// <summary>Closes the panel, set by the picker that opened it; null for one placed in a figure.</summary>
        internal Action Dismiss { get; set; }

        bool IPopup.IsPopup { get { return Dismiss != null; } }

        Pixel IPopup.PopupAnchor { get { PixelRect r = (Opener ?? this).LastRect; return new Pixel(r.Left, r.Top); } }

        SKRect IPopup.PopupBounds { get { return PopupPlacement.Bounds(LastRect, InkOverflow); } }

        void IPopup.Close() { if (Dismiss != null) Dismiss(); }

        /// <summary>Raised when Escape is pressed over it: whoever opened it may close it.</summary>
        public event EventHandler CloseRequested;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return PopupZIndex; } }

        /// <summary>The color.</summary>
        public Color Color
        {
            get { return color; }
            set { SetColor(value, true); }
        }

        /// <summary>The size the panel wants, in pixels.</summary>
        public static ScottPlot.PixelSize PreferredSize(bool showAlpha = true, int swatches = 10)
        {
            int rows = (swatches + 9) / 10;
            float h = Pad + SquareHeight + 10 + BarHeight + (showAlpha ? 10 + BarHeight : 0) + (swatches > 0 ? 12 + rows * (SwatchSize + 4) - 4 : 0) + Pad;
            return new ScottPlot.PixelSize(232, h);
        }

        /// <summary>The size this panel wants, in pixels.</summary>
        public ScottPlot.PixelSize Size { get { return PreferredSize(IsAlphaEnabled, PaletteColors.Count); } }

        private void SetColor(Color c, bool fromRgb)
        {
            if (fromRgb)
            {
                double h, sat, v;
                ColorPicker.ToHsv(c, out h, out sat, out v);
                if (sat > 0 && v > 0) hue = h;
                saturation = sat;
                brightness = v;
            }
            if (c.R == color.R && c.G == color.G && c.B == color.B && c.A == color.A) return;
            color = c;
            RaiseChanged(ColorChanged);
        }

        private void SetHsv(double h, double sat, double v, byte alpha)
        {
            hue = h;
            saturation = Math.Max(0, Math.Min(1, sat));
            brightness = Math.Max(0, Math.Min(1, v));
            SetColor(ColorPicker.FromHsv(hue, saturation, brightness, alpha), false);
        }

        private SKRect Panel { get { PixelRect r = LastRect; return new SKRect(r.Left, r.Top, r.Right, r.Bottom); } }
        private int SwatchRows { get { return (PaletteColors.Count + 9) / 10; } }
        private SKRect Square(SKRect p) { return SKRect.Create(p.Left + Pad, p.Top + Pad, p.Width - 2 * Pad, SquareHeight); }
        private SKRect HueBar(SKRect p) { SKRect q = Square(p); return SKRect.Create(q.Left, q.Bottom + 10, q.Width, BarHeight); }
        private SKRect AlphaBar(SKRect p) { SKRect h = HueBar(p); return SKRect.Create(h.Left, h.Bottom + 10, h.Width, BarHeight); }
        private SKRect SwatchRect(SKRect p, int i)
        {
            float top = (IsAlphaEnabled ? AlphaBar(p) : HueBar(p)).Bottom + 12;
            float step = (p.Width - 2 * Pad - SwatchSize) / 9;
            return SKRect.Create(p.Left + Pad + (i % 10) * step, top + (i / 10) * (SwatchSize + 4), SwatchSize, SwatchSize);
        }

        // the arrows move in the square (saturation, brightness); with Shift, along the hue and the opacity bars
        private bool OnArrow(string key, bool shift)
        {
            int dx = key == "Right" ? 1 : key == "Left" ? -1 : 0, dy = key == "Up" ? 1 : key == "Down" ? -1 : 0;
            if (dx == 0 && dy == 0) return false;
            if (!shift) SetHsv(hue, saturation + dx * 0.02, brightness + dy * 0.02, color.A);
            else SetHsv((hue + dx * 5 + 360) % 360, saturation, brightness, IsAlphaEnabled ? (byte)Math.Max(0, Math.Min(255, color.A + dy * 8)) : color.A);
            return true;
        }

        private void DragTo(Pixel p)
        {
            SKRect panel = Panel;
            byte alpha = color.A;
            if (dragging == 0)
            {
                SKRect q = Square(panel);
                SetHsv(hue, (p.X - q.Left) / q.Width, 1 - (p.Y - q.Top) / q.Height, alpha);
            }
            else if (dragging == 1)
            {
                SKRect h = HueBar(panel);
                SetHsv(Math.Max(0, Math.Min(359.9, (p.X - h.Left) / h.Width * 360)), saturation, brightness, alpha);
            }
            else if (dragging == 2)
            {
                SKRect a = AlphaBar(panel);
                double f = Math.Max(0, Math.Min(1, (p.X - a.Left) / a.Width));
                SetHsv(hue, saturation, brightness, (byte)Math.Round(f * 255));
            }
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var key = action as KeyDown;
            if (key != null && OnArrow(key.Key.Name, (input.Keys.Modifiers & Modifiers.Shift) != 0)) return InputResult.Done;
            if (key != null && (key.Key.Equals(Key.Escape) || key.Key.Equals(Key.Enter)))
            {
                RaiseChanged(CloseRequested);
                return InputResult.Done;
            }
            var mouse = action as IMouseAction;
            if (mouse == null) return action is IKeyboardAction ? InputResult.Consumed : InputResult.None;
            var button = mouse as IMouseButtonAction;
            SKRect panel = Panel;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (!button.IsPressed)
                {
                    if (dragging < 0) return InputResult.Consumed;
                    dragging = -1;
                    return InputResult.Done;
                }
                Pixel p = button.Pixel;
                SKRect q = Square(panel), h = HueBar(panel), a = AlphaBar(panel);
                q.Inflate(4, 4); h.Inflate(0, 4); a.Inflate(0, 4);
                if (q.Contains(p.X, p.Y)) dragging = 0;
                else if (h.Contains(p.X, p.Y)) dragging = 1;
                else if (IsAlphaEnabled && a.Contains(p.X, p.Y)) dragging = 2;
                else
                {
                    for (int i = 0; i < PaletteColors.Count; i++)
                        if (SwatchRect(panel, i).Contains(p.X, p.Y)) { SetColor(PaletteColors[i], true); return InputResult.Done; }
                    return InputResult.Consumed;
                }
                DragTo(p);
                return InputResult.Primary;
            }
            if (dragging >= 0)
            {
                if (mouse is MouseMove) DragTo(mouse.Pixel);
                return InputResult.Primary;
            }
            return InputResult.Consumed;   // the wheel and the moves over the panel go nowhere else
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }
        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { }

        float IBackdropBlur.BackdropBlur { get { return Style.BackdropBlur; } }

        IEnumerable<SKRoundRect> IBackdropBlur.BackdropShapes { get { yield return new SKRoundRect(Panel, Style.CornerRadius); } }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            PanelStyle s = Style;
            SKRect panel = Panel;
            using (var shape = new SKRoundRect(panel, s.CornerRadius))
            {
                ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, s.ShadowBlur, s.ShadowOffsetY);
                using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(shape, fill);
                if (s.BorderColor.A > 0 && s.BorderWidth > 0)
                    using (SKPaint border = ControlPainter.Stroke(s.BorderColor, s.BorderWidth)) canvas.DrawRoundRect(shape, border);
            }

            // saturation (across) and brightness (down) at this hue
            SKRect q = Square(panel);
            using (var clip = new SKRoundRect(q, 6))
            {
                canvas.Save();
                canvas.ClipRoundRect(clip, SKClipOperation.Intersect, true);
                Color pure = ColorPicker.FromHsv(hue, 1, 1);
                using (var across = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(q.Left, 0), new SKPoint(q.Right, 0), new[] { SKColors.White, ControlPainter.Sk(pure) }, SKShaderTileMode.Clamp) })
                    canvas.DrawRect(q, across);
                using (var down = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(0, q.Top), new SKPoint(0, q.Bottom), new[] { SKColors.Transparent, SKColors.Black }, SKShaderTileMode.Clamp) })
                    canvas.DrawRect(q, down);
                canvas.Restore();
            }
            DrawHandle(canvas, q.Left + (float)saturation * q.Width, q.Top + (float)(1 - brightness) * q.Height, color.WithAlpha(255));

            SKRect h = HueBar(panel);
            var hues = new SKColor[7];
            for (int i = 0; i < 7; i++) hues[i] = ControlPainter.Sk(ColorPicker.FromHsv(Math.Min(359.9, i * 60), 1, 1));
            using (var paint = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new SKPoint(h.Left, 0), new SKPoint(h.Right, 0), hues, SKShaderTileMode.Clamp) })
                canvas.DrawRoundRect(h, h.Height / 2, h.Height / 2, paint);
            DrawHandle(canvas, h.Left + (float)(hue / 360) * h.Width, h.MidY, ColorPicker.FromHsv(hue, 1, 1));

            if (IsAlphaEnabled)
            {
                SKRect a = AlphaBar(panel);
                using (var clip = new SKRoundRect(a, a.Height / 2))
                {
                    canvas.Save();
                    canvas.ClipRoundRect(clip, SKClipOperation.Intersect, true);
                    ColorPicker.DrawChecker(canvas, a);
                    SKColor solid = ControlPainter.Sk(color.WithAlpha(255));
                    using (var paint = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(a.Left, 0), new SKPoint(a.Right, 0), new[] { solid.WithAlpha(0), solid }, SKShaderTileMode.Clamp) })
                        canvas.DrawRect(a, paint);
                    canvas.Restore();
                }
                DrawHandle(canvas, a.Left + color.A / 255f * a.Width, a.MidY, color);
            }

            for (int i = 0; i < PaletteColors.Count; i++)
            {
                SKRect r = SwatchRect(panel, i);
                ColorPicker.DrawSwatch(canvas, r, PaletteColors[i], 5);
                Color c = PaletteColors[i];
                if (c.R == color.R && c.G == color.G && c.B == color.B)
                    using (SKPaint ring = ControlPainter.Stroke(s.TitleColor, 1.5f))
                    {
                        SKRect o = r;
                        o.Inflate(2.5f, 2.5f);
                        canvas.DrawRoundRect(o, 7, 7, ring);
                    }
            }
        }

        private static void DrawHandle(SKCanvas canvas, float x, float y, Color fill)
        {
            using (var shadow = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, 70), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 1.5f) })
                canvas.DrawCircle(x, y + 1, 8, shadow);
            using (SKPaint white = ControlPainter.Fill(new Color(255, 255, 255))) canvas.DrawCircle(x, y, 8, white);
            using (SKPaint inner = ControlPainter.Fill(fill)) canvas.DrawCircle(x, y, 5.5f, inner);
        }
    }
}
