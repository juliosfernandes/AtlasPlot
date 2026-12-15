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

namespace AtlasPlot.Widgets
{
    /// <summary>
    /// A color chooser drawn in the figure: a box showing the color and its hex code that opens a panel with a
    /// saturation and brightness square, a hue bar, an opacity bar (<see cref="ShowAlpha"/>) and a row of
    /// <see cref="Swatches"/>. Dragging in the panel changes the color live (<see cref="ColorChanged"/>); a click outside
    /// or Escape closes it. The box looks the way <see cref="Style"/> says, the panel the way <see cref="PanelStyle"/> says.
    /// </summary>
    public class ColorPicker : FigureElement, ISkiaRenderable, IInputElement, IHoverable
    {
        private Color color;
        private double hue, saturation, brightness;   // kept apart, so a gray keeps its hue while it is dragged
        private bool pressed;
        private ColorPopup open;

        /// <summary>A picker labeled <paramref name="label"/> showing <paramref name="color"/>.</summary>
        public ColorPicker(string label = null, Color? color = null)
        {
            Label = label;
            SetColor(color ?? new Color(37, 99, 235), true);
        }

        /// <summary>The text before the box (null: none).</summary>
        public string Label { get; set; }

        /// <summary>Shows the opacity bar (and the alpha in the hex code).</summary>
        public bool ShowAlpha { get; set; } = true;

        /// <summary>Ready-made colors in the panel (default: ten bright colors and gray).</summary>
        public List<Color> Swatches { get; } = new List<Color>
        {
            new Color(239, 68, 68), new Color(249, 115, 22), new Color(234, 179, 8), new Color(34, 197, 94), new Color(20, 184, 166),
            new Color(59, 130, 246), new Color(99, 102, 241), new Color(168, 85, 247), new Color(236, 72, 153), new Color(107, 114, 128),
        };

        /// <summary>The look of the box.</summary>
        public ControlStyle Style { get; set; } = ControlStyle.Light();

        /// <summary>The look of the panel.</summary>
        public PanelStyle PanelStyle { get; set; } = PanelStyle.Light();

        /// <summary>Color of the label.</summary>
        public Color LabelColor { get; set; } = new Color(17, 24, 39);

        /// <summary>False to show it faded and ignore clicks.</summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>True while its panel is open.</summary>
        public bool IsOpen { get { return open != null && open.Figure != null; } }

        /// <summary>Raised when the color changes (live while dragging in the panel, and from code).</summary>
        public event EventHandler ColorChanged;

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return 100; } }

        /// <summary>The color.</summary>
        public Color Color
        {
            get { return color; }
            set { SetColor(value, true); }
        }

        /// <summary>The color as #RRGGBB, or #RRGGBBAA when it is not opaque and <see cref="ShowAlpha"/> is set.</summary>
        public string Hex
        {
            get
            {
                string hex = string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
                return ShowAlpha && color.A < 255 ? hex + color.A.ToString("X2") : hex;
            }
        }

        private void SetColor(Color c, bool fromRgb)
        {
            if (fromRgb)
            {
                double h, sat, v;
                ToHsv(c, out h, out sat, out v);
                if (sat > 0) hue = h;
                saturation = sat;
                brightness = v;
            }
            if (c.R == color.R && c.G == color.G && c.B == color.B && c.A == color.A) return;
            color = c;
            EventHandler handler = ColorChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void SetHsv(double h, double sat, double v, byte alpha)
        {
            hue = h;
            saturation = Math.Max(0, Math.Min(1, sat));
            brightness = Math.Max(0, Math.Min(1, v));
            SetColor(FromHsv(hue, saturation, brightness, alpha), false);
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
            foreach (ColorPopup other in Figure.Elements.OfType<ColorPopup>().ToArray()) other.Close();
            open = new ColorPopup(this);
            Figure.Add(open, FigureRect.Full);
            Figure.Layout(Figure.Input.Width, Figure.Input.Height);
        }

        /// <summary>Closes the panel.</summary>
        public void Close() { if (open != null) open.Close(); }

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
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != MouseButton.Left || !IsEnabled) return pressed ? InputResult.Primary : InputResult.None;
            if (button.IsPressed) { pressed = true; return InputResult.Primary; }
            if (!pressed) return InputResult.None;
            pressed = false;
            if (LastRect.Contains(button.Pixel)) { if (IsOpen) Close(); else Open(); }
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
            ControlState state = ControlPainter.StateOf(IsEnabled, pressed || IsOpen, IsPointerOver && !options.Vector);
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

        /// <summary>The panel of a <see cref="ColorPicker"/>.</summary>
        private sealed class ColorPopup : FigureElement, ISkiaRenderable, IInputElement, IHoverable, IBackdropBlur
        {
            private const float Width = 232, Pad = 12, BarHeight = 12, SwatchSize = 18;
            private readonly ColorPicker owner;
            private int dragging = -1;   // 0 square, 1 hue, 2 alpha

            public ColorPopup(ColorPicker owner)
            {
                this.owner = owner;
                Placement = FigureRect.Full;
            }

            protected override int DefaultZOrder { get { return 1000; } }

            public void Close()
            {
                if (Figure != null) Figure.Remove(this);
            }

            private int SwatchRows { get { return (owner.Swatches.Count + 9) / 10; } }

            private SKRect Panel
            {
                get
                {
                    float h = Pad + 140 + 10 + BarHeight + (owner.ShowAlpha ? 10 + BarHeight : 0) + (owner.Swatches.Count > 0 ? 12 + SwatchRows * (SwatchSize + 4) - 4 : 0) + Pad;
                    PixelRect b = owner.LastRect, area = LastRect;
                    float x = Math.Max(area.Left + 2, Math.Min(area.Right - Width - 2, b.Right - Width));
                    float y = b.Bottom + 6;
                    if (y + h > area.Bottom - 2) y = Math.Max(area.Top + 2, b.Top - 6 - h);
                    return SKRect.Create((float)Math.Round(x), (float)Math.Round(y), Width, h);
                }
            }

            private SKRect Square(SKRect p) { return SKRect.Create(p.Left + Pad, p.Top + Pad, p.Width - 2 * Pad, 140); }
            private SKRect HueBar(SKRect p) { SKRect q = Square(p); return SKRect.Create(q.Left, q.Bottom + 10, q.Width, BarHeight); }
            private SKRect AlphaBar(SKRect p) { SKRect h = HueBar(p); return SKRect.Create(h.Left, h.Bottom + 10, h.Width, BarHeight); }
            private SKRect SwatchRect(SKRect p, int i)
            {
                float top = (owner.ShowAlpha ? AlphaBar(p) : HueBar(p)).Bottom + 12;
                float step = (p.Width - 2 * Pad - SwatchSize) / 9;
                return SKRect.Create(p.Left + Pad + (i % 10) * step, top + (i / 10) * (SwatchSize + 4), SwatchSize, SwatchSize);
            }

            private void DragTo(Pixel p)
            {
                SKRect panel = Panel;
                byte alpha = owner.color.A;
                if (dragging == 0)
                {
                    SKRect q = Square(panel);
                    owner.SetHsv(owner.hue, (p.X - q.Left) / q.Width, 1 - (p.Y - q.Top) / q.Height, alpha);
                }
                else if (dragging == 1)
                {
                    SKRect h = HueBar(panel);
                    owner.SetHsv(Math.Max(0, Math.Min(359.9, (p.X - h.Left) / h.Width * 360)), owner.saturation, owner.brightness, alpha);
                }
                else if (dragging == 2)
                {
                    SKRect a = AlphaBar(panel);
                    double f = Math.Max(0, Math.Min(1, (p.X - a.Left) / a.Width));
                    owner.SetHsv(owner.hue, owner.saturation, owner.brightness, (byte)Math.Round(f * 255));
                }
            }

            InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
            {
                var key = action as KeyDown;
                if (key != null && key.Key.Equals(Key.Escape)) { Close(); return InputResult.Done; }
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
                    if (!panel.Contains(p.X, p.Y))
                    {
                        Close();
                        // a press on the picker's own box only closes; elsewhere it goes on to what is there
                        return owner.LastRect.Contains(p) ? InputResult.Done : InputResult.Redraw;
                    }
                    SKRect q = Square(panel), h = HueBar(panel), a = AlphaBar(panel);
                    q.Inflate(4, 4); h.Inflate(0, 4); a.Inflate(0, 4);
                    if (q.Contains(p.X, p.Y)) dragging = 0;
                    else if (h.Contains(p.X, p.Y)) dragging = 1;
                    else if (owner.ShowAlpha && a.Contains(p.X, p.Y)) dragging = 2;
                    else
                    {
                        for (int i = 0; i < owner.Swatches.Count; i++)
                            if (SwatchRect(panel, i).Contains(p.X, p.Y)) { owner.SetColor(owner.Swatches[i], true); return InputResult.Done; }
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
                return panel.Contains(mouse.Pixel.X, mouse.Pixel.Y) ? InputResult.Consumed : InputResult.None;
            }

            void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }
            void IHoverable.OnPointerExited(ItemPointerEventArgs e) { }

            float IBackdropBlur.BackdropBlur { get { return owner.PanelStyle.BackdropBlur; } }

            IEnumerable<SKRoundRect> IBackdropBlur.BackdropShapes { get { yield return new SKRoundRect(Panel, owner.PanelStyle.CornerRadius); } }

            public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
            {
                PanelStyle s = owner.PanelStyle;
                SKRect panel = Panel;
                using (var shape = new SKRoundRect(panel, s.CornerRadius))
                {
                    ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, s.ShadowBlur, s.ShadowOffsetY);
                    using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(shape, fill);
                    if (s.BorderColor.A > 0)
                        using (SKPaint border = ControlPainter.Stroke(s.BorderColor, s.BorderWidth)) canvas.DrawRoundRect(shape, border);
                }

                // saturation (across) and brightness (down) at this hue
                SKRect q = Square(panel);
                using (var clip = new SKRoundRect(q, 6))
                {
                    canvas.Save();
                    canvas.ClipRoundRect(clip, SKClipOperation.Intersect, true);
                    Color pure = FromHsv(owner.hue, 1, 1);
                    using (var across = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(q.Left, 0), new SKPoint(q.Right, 0), new[] { SKColors.White, ControlPainter.Sk(pure) }, SKShaderTileMode.Clamp) })
                        canvas.DrawRect(q, across);
                    using (var down = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(0, q.Top), new SKPoint(0, q.Bottom), new[] { SKColors.Transparent, SKColors.Black }, SKShaderTileMode.Clamp) })
                        canvas.DrawRect(q, down);
                    canvas.Restore();
                }
                DrawHandle(canvas, q.Left + (float)owner.saturation * q.Width, q.Top + (float)(1 - owner.brightness) * q.Height, owner.color.WithAlpha(255));

                SKRect h = HueBar(panel);
                var hues = new SKColor[7];
                for (int i = 0; i < 7; i++) hues[i] = ControlPainter.Sk(FromHsv(Math.Min(359.9, i * 60), 1, 1));
                using (var paint = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new SKPoint(h.Left, 0), new SKPoint(h.Right, 0), hues, SKShaderTileMode.Clamp) })
                    canvas.DrawRoundRect(h, h.Height / 2, h.Height / 2, paint);
                DrawHandle(canvas, h.Left + (float)(owner.hue / 360) * h.Width, h.MidY, FromHsv(owner.hue, 1, 1));

                if (owner.ShowAlpha)
                {
                    SKRect a = AlphaBar(panel);
                    using (var clip = new SKRoundRect(a, a.Height / 2))
                    {
                        canvas.Save();
                        canvas.ClipRoundRect(clip, SKClipOperation.Intersect, true);
                        DrawChecker(canvas, a);
                        SKColor solid = ControlPainter.Sk(owner.color.WithAlpha(255));
                        using (var paint = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(a.Left, 0), new SKPoint(a.Right, 0), new[] { solid.WithAlpha(0), solid }, SKShaderTileMode.Clamp) })
                            canvas.DrawRect(a, paint);
                        canvas.Restore();
                    }
                    DrawHandle(canvas, a.Left + owner.color.A / 255f * a.Width, a.MidY, owner.color);
                }

                for (int i = 0; i < owner.Swatches.Count; i++)
                {
                    SKRect r = SwatchRect(panel, i);
                    DrawSwatch(canvas, r, owner.Swatches[i], 5);
                    Color c = owner.Swatches[i];
                    if (c.R == owner.color.R && c.G == owner.color.G && c.B == owner.color.B)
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
}
