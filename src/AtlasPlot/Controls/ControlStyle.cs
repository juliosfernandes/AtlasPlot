using System;
using AtlasPlot.Icons;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// The look of a control drawn in a figure (a <see cref="Button"/> element, a <see cref="Plottables.Button2D"/> on
    /// the data): rounded corners, colors for each state (normal, under the mouse, pressed, disabled), a border, a soft
    /// shadow and the text. Start from a preset (<see cref="Light"/>, <see cref="Dark"/>, <see cref="Accent"/>,
    /// <see cref="Outline"/>) and change what you like; one style can be shared by several controls.
    /// </summary>
    public class ControlStyle
    {
        /// <summary>Radius of the corners, in pixels (half the height gives a pill).</summary>
        public float CornerRadius { get; set; } = 8;

        /// <summary>Space between the text and the left and right edges, in pixels (for controls sized by their text).</summary>
        public float PaddingX { get; set; } = 14;

        /// <summary>Space between the text and the top and bottom edges, in pixels.</summary>
        public float PaddingY { get; set; } = 7;

        /// <summary>Font family (null: the figure's default font).</summary>
        public string FontName { get; set; }

        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 13;

        /// <summary>Bold text.</summary>
        public bool Bold { get; set; }

        /// <summary>Background.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255);

        /// <summary>Background under the mouse.</summary>
        public Color HoverFillColor { get; set; } = new Color(243, 244, 246);

        /// <summary>Background while pressed.</summary>
        public Color PressedFillColor { get; set; } = new Color(229, 231, 235);

        /// <summary>Background when disabled.</summary>
        public Color DisabledFillColor { get; set; } = new Color(249, 250, 251);

        /// <summary>Text color.</summary>
        public Color TextColor { get; set; } = new Color(17, 24, 39);

        /// <summary>Text color when disabled.</summary>
        public Color DisabledTextColor { get; set; } = new Color(156, 163, 175);

        /// <summary>Border color (transparent: no border).</summary>
        public Color BorderColor { get; set; } = new Color(209, 213, 219);

        /// <summary>Border color under the mouse.</summary>
        public Color HoverBorderColor { get; set; } = new Color(156, 163, 175);

        /// <summary>Border width, in pixels (0: no border).</summary>
        public float BorderWidth { get; set; } = 1;

        /// <summary>Shadow color (transparent: no shadow).</summary>
        public Color ShadowColor { get; set; } = new Color(0, 0, 0, 38);

        /// <summary>Blur of the shadow, in pixels.</summary>
        public float ShadowBlur { get; set; } = 4;

        /// <summary>How far down the shadow falls, in pixels.</summary>
        public float ShadowOffsetY { get; set; } = 1.5f;

        /// <summary>A copy, to change without changing the controls that share this one.</summary>
        public ControlStyle Clone() { return (ControlStyle)MemberwiseClone(); }

        /// <summary>White with a light gray border and a soft shadow (the default).</summary>
        public static ControlStyle Light() { return new ControlStyle(); }

        /// <summary>Dark gray with white text, for dark figures.</summary>
        public static ControlStyle Dark()
        {
            return new ControlStyle
            {
                FillColor = new Color(31, 41, 55), HoverFillColor = new Color(55, 65, 81), PressedFillColor = new Color(17, 24, 39),
                DisabledFillColor = new Color(31, 41, 55, 140), TextColor = new Color(249, 250, 251), DisabledTextColor = new Color(107, 114, 128),
                BorderColor = new Color(75, 85, 99), HoverBorderColor = new Color(107, 114, 128), ShadowColor = new Color(0, 0, 0, 80),
            };
        }

        /// <summary>Filled with <paramref name="color"/> (default a vivid blue), white bold text, no border: the main action.</summary>
        public static ControlStyle Accent(Color? color = null)
        {
            Color c = color ?? new Color(37, 99, 235);
            return new ControlStyle
            {
                FillColor = c, HoverFillColor = Shade(c, 0.88f), PressedFillColor = Shade(c, 0.76f), DisabledFillColor = Mix(c, new Color(255, 255, 255), 0.55f),
                TextColor = new Color(255, 255, 255), DisabledTextColor = new Color(255, 255, 255, 200), Bold = true,
                BorderColor = new Color(0, 0, 0, 0), HoverBorderColor = new Color(0, 0, 0, 0), BorderWidth = 0,
                ShadowColor = new Color(c.R, c.G, c.B, 90), ShadowBlur = 6, ShadowOffsetY = 2,
            };
        }

        /// <summary>Transparent with a border and text in <paramref name="color"/>; tinted under the mouse.</summary>
        public static ControlStyle Outline(Color? color = null)
        {
            Color c = color ?? new Color(37, 99, 235);
            return new ControlStyle
            {
                FillColor = new Color(255, 255, 255, 0), HoverFillColor = new Color(c.R, c.G, c.B, 20), PressedFillColor = new Color(c.R, c.G, c.B, 45),
                DisabledFillColor = new Color(255, 255, 255, 0), TextColor = c, DisabledTextColor = Mix(c, new Color(255, 255, 255), 0.55f),
                BorderColor = c, HoverBorderColor = Shade(c, 0.85f), BorderWidth = 1.5f, ShadowColor = new Color(0, 0, 0, 0),
            };
        }

        private static Color Shade(Color c, float f)
        {
            return new Color((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f), c.A);
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return new Color((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t), a.A);
        }
    }

    /// <summary>The state a control is drawn in.</summary>
    public enum ControlState
    {
        /// <summary>At rest.</summary>
        Normal,

        /// <summary>Under the mouse.</summary>
        Hover,

        /// <summary>Pressed.</summary>
        Pressed,

        /// <summary>Disabled: grayed out, ignores the pointer.</summary>
        Disabled,
    }

    /// <summary>Draws controls with a <see cref="ControlStyle"/> on a Skia canvas.</summary>
    public static class ControlPainter
    {
        /// <summary>The state from the flags of a control.</summary>
        public static ControlState StateOf(bool enabled, bool pressed, bool hover)
        {
            return !enabled ? ControlState.Disabled : pressed ? ControlState.Pressed : hover ? ControlState.Hover : ControlState.Normal;
        }

        /// <summary>Width and height a control needs for <paramref name="text"/> with <paramref name="style"/>'s font and padding.</summary>
        public static SKSize Measure(string text, ControlStyle style)
        {
            return Measure(text, style, null, 0, IconPlacement.Left);
        }

        /// <summary>
        /// Width and height a control needs for <paramref name="text"/> and an <paramref name="icon"/> of
        /// <paramref name="iconSize"/> pixels high placed as <paramref name="placement"/> says (no icon: null).
        /// </summary>
        public static SKSize Measure(string text, ControlStyle style, IconSource icon, float iconSize, IconPlacement placement)
        {
            if (style == null) style = ControlStyle.Light();
            using (SKPaint paint = TextPaint(style, style.TextColor))
            {
                bool hasText = !string.IsNullOrEmpty(text);
                float tw = hasText ? paint.MeasureText(text) : 0;
                SKFontMetrics m = paint.FontMetrics;
                float th = m.Descent - m.Ascent;
                if (icon == null || iconSize <= 0) return new SKSize(tw + 2 * style.PaddingX, th + 2 * style.PaddingY);
                float iw = IconWidth(icon, iconSize), gap = hasText ? IconGap(style) : 0;
                bool across = placement == IconPlacement.Left || placement == IconPlacement.Right;
                float w = across ? iw + gap + tw : Math.Max(iw, tw);
                float h = across ? Math.Max(iconSize, hasText ? th : 0) : iconSize + (hasText ? gap + th : 0);
                // an icon alone keeps a square-ish button
                float padX = hasText ? style.PaddingX : style.PaddingY;
                return new SKSize(w + 2 * padX, h + 2 * style.PaddingY);
            }
        }

        private static float IconWidth(IconSource icon, float size) { return size * (icon.AspectRatio > 0 ? icon.AspectRatio : 1); }

        private static float IconGap(ControlStyle style) { return Math.Max(4, style.FontSize * 0.4f); }

        /// <summary>Draws the background, border, shadow and centered <paramref name="text"/> of a control in <paramref name="rect"/>.</summary>
        public static void Draw(SKCanvas canvas, PixelRect rect, ControlStyle style, ControlState state, string text)
        {
            Draw(canvas, rect, style, state, text, null, 0, IconPlacement.Left);
        }

        /// <summary>
        /// Draws the background, border and shadow of a control in <paramref name="rect"/>, then its
        /// <paramref name="icon"/> (<paramref name="iconSize"/> pixels high, in the text color) and <paramref name="text"/>,
        /// centered together, the icon on the side <paramref name="placement"/> says.
        /// </summary>
        public static void Draw(SKCanvas canvas, PixelRect rect, ControlStyle style, ControlState state, string text,
            IconSource icon, float iconSize, IconPlacement placement)
        {
            if (style == null) style = ControlStyle.Light();
            bool pressed = state == ControlState.Pressed;
            // pressed: half a pixel down, without its shadow, as if pushed in
            float dy = pressed ? 0.5f : 0;
            var r = new SKRect(rect.Left + 0.5f, rect.Top + 0.5f + dy, rect.Right - 0.5f, rect.Bottom - 0.5f + dy);
            float radius = Math.Max(0, Math.Min(style.CornerRadius, Math.Min(r.Width, r.Height) / 2));

            Color fill = state == ControlState.Disabled ? style.DisabledFillColor
                : pressed ? style.PressedFillColor : state == ControlState.Hover ? style.HoverFillColor : style.FillColor;
            using (var paint = new SKPaint { Color = Sk(fill), Style = SKPaintStyle.Fill, IsAntialias = true })
            {
                if (!pressed && state != ControlState.Disabled && style.ShadowColor.A > 0)
                    paint.ImageFilter = SKImageFilter.CreateDropShadow(0, style.ShadowOffsetY, style.ShadowBlur / 2, style.ShadowBlur / 2, Sk(style.ShadowColor));
                canvas.DrawRoundRect(r, radius, radius, paint);
            }

            Color border = state == ControlState.Hover || pressed ? style.HoverBorderColor : style.BorderColor;
            if (style.BorderWidth > 0 && border.A > 0)
            {
                float inset = style.BorderWidth / 2 - 0.5f;
                SKRect b = inset > 0 ? new SKRect(r.Left + inset, r.Top + inset, r.Right - inset, r.Bottom - inset) : r;
                using (var paint = new SKPaint { Color = Sk(border), Style = SKPaintStyle.Stroke, StrokeWidth = style.BorderWidth, IsAntialias = true })
                    canvas.DrawRoundRect(b, radius, radius, paint);
            }

            bool hasText = !string.IsNullOrEmpty(text);
            bool hasIcon = icon != null && iconSize > 0;
            if (!hasText && !hasIcon) return;
            Color color = state == ControlState.Disabled ? style.DisabledTextColor : style.TextColor;
            using (SKPaint paint = TextPaint(style, color))
            {
                SKFontMetrics m = paint.FontMetrics;
                canvas.Save();
                canvas.ClipRect(r);
                float tw = hasText ? paint.MeasureText(text) : 0, th = m.Descent - m.Ascent;
                float tx = r.MidX, tcy = r.MidY;   // text center
                if (hasIcon)
                {
                    float iw = IconWidth(icon, iconSize), gap = hasText ? IconGap(style) : 0;
                    // an icon too big for the control shrinks to fit
                    float room = Math.Max(1, Math.Min(r.Height - 2, placement == IconPlacement.Top || placement == IconPlacement.Bottom
                        ? r.Height - 2 - (hasText ? gap + th : 0) : r.Height - 2));
                    if (iconSize > room) { iw *= room / iconSize; iconSize = room; }
                    float ix, iy;
                    switch (placement)
                    {
                        case IconPlacement.Right:
                            { float total = tw + gap + iw, left = r.MidX - total / 2; tx = left + tw / 2; ix = left + tw + gap; iy = r.MidY - iconSize / 2; break; }
                        case IconPlacement.Top:
                            { float total = iconSize + gap + (hasText ? th : 0), top = r.MidY - total / 2; ix = r.MidX - iw / 2; iy = top; tcy = top + iconSize + gap + th / 2; break; }
                        case IconPlacement.Bottom:
                            { float total = iconSize + gap + (hasText ? th : 0), top = r.MidY - total / 2; tcy = top + th / 2; ix = r.MidX - iw / 2; iy = top + (hasText ? th + gap : 0); break; }
                        default:
                            { float total = iw + gap + tw, left = r.MidX - total / 2; ix = left; tx = left + iw + gap + tw / 2; iy = r.MidY - iconSize / 2; break; }
                    }
                    icon.Draw(canvas, SKRect.Create(ix, iy, iw, iconSize), color, state != ControlState.Disabled);
                }
                if (hasText) canvas.DrawText(text, tx, tcy - (m.Ascent + m.Descent) / 2, paint);
                canvas.Restore();
            }
        }

        private static SKPaint TextPaint(ControlStyle style, Color color)
        {
            string family = string.IsNullOrEmpty(style.FontName) ? ScottPlot.Fonts.Default : style.FontName;
            return new SKPaint
            {
                Color = Sk(color), TextSize = style.FontSize, IsAntialias = true, SubpixelText = true, TextAlign = SKTextAlign.Center,
                Typeface = ScottPlot.Fonts.GetTypeface(family, style.Bold, false),
            };
        }

        internal static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        /// <summary>Pixels a shadow reaches past its shape (for <see cref="FigureElement.InkOverflow"/>).</summary>
        internal static float ShadowRoom(Color shadow, float blur, float dy)
        {
            return shadow.A == 0 || blur <= 0 ? 0 : (float)Math.Ceiling(blur * 1.5f + Math.Abs(dy)) + 1;
        }

        /// <summary>Pixels the shadow of a control drawn with <paramref name="style"/> reaches past it.</summary>
        internal static float ShadowRoom(ControlStyle style)
        {
            return style == null ? 0 : ShadowRoom(style.ShadowColor, style.ShadowBlur, style.ShadowOffsetY);
        }

        /// <summary>An antialiased text paint (font null: the default font).</summary>
        internal static SKPaint Text(string font, float size, bool bold, Color color, SKTextAlign align = SKTextAlign.Left)
        {
            string family = string.IsNullOrEmpty(font) ? ScottPlot.Fonts.Default : font;
            return new SKPaint
            {
                Color = Sk(color), TextSize = size, IsAntialias = true, SubpixelText = true, TextAlign = align,
                Typeface = ScottPlot.Fonts.GetTypeface(family, bold, false),
            };
        }

        /// <summary>A filled antialiased paint, with a soft drop shadow when <paramref name="shadow"/> is visible.</summary>
        internal static SKPaint Fill(Color color, Color shadow = default(Color), float blur = 0, float dy = 0)
        {
            var paint = new SKPaint { Color = Sk(color), Style = SKPaintStyle.Fill, IsAntialias = true };
            if (shadow.A > 0 && blur > 0) paint.ImageFilter = SKImageFilter.CreateDropShadow(0, dy, blur / 2, blur / 2, Sk(shadow));
            return paint;
        }

        /// <summary>A soft shadow around <paramref name="shape"/>, only outside it (a translucent shape is not darkened).</summary>
        internal static void DrawShadow(SKCanvas canvas, SKRoundRect shape, Color color, float blur, float dy)
        {
            if (color.A == 0 || blur <= 0) return;
            canvas.Save();
            canvas.ClipRoundRect(shape, SKClipOperation.Difference, true);
            using (var paint = new SKPaint { Color = Sk(color), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur / 2) })
            using (var moved = new SKRoundRect(shape))
            {
                moved.Offset(0, dy);
                canvas.DrawRoundRect(moved, paint);
            }
            canvas.Restore();
        }

        /// <summary>An antialiased stroke paint.</summary>
        internal static SKPaint Stroke(Color color, float width)
        {
            return new SKPaint { Color = Sk(color), Style = SKPaintStyle.Stroke, StrokeWidth = width, IsAntialias = true, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        }

        /// <summary>Text drawn with its middle on <paramref name="midY"/>.</summary>
        internal static void DrawTextMiddle(SKCanvas canvas, string text, float x, float midY, SKPaint paint)
        {
            SKFontMetrics m = paint.FontMetrics;
            canvas.DrawText(text, x, midY - (m.Ascent + m.Descent) / 2, paint);
        }

        /// <summary>A check mark in the square <paramref name="box"/>.</summary>
        internal static void DrawCheck(SKCanvas canvas, SKRect box, Color color, float width)
        {
            using (var path = new SKPath())
            using (SKPaint paint = Stroke(color, width))
            {
                path.MoveTo(box.Left + box.Width * 0.2f, box.Top + box.Height * 0.52f);
                path.LineTo(box.Left + box.Width * 0.42f, box.Top + box.Height * 0.74f);
                path.LineTo(box.Left + box.Width * 0.8f, box.Top + box.Height * 0.3f);
                canvas.DrawPath(path, paint);
            }
        }
    }
}
