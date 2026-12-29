using System;
using AtlasPlot.Controls;
using System.IO;
using System.Linq;
using System.Reflection;
using SkiaSharp;
using Color = ScottPlot.Color;

namespace AtlasPlot.Icons
{
    /// <summary>Where a control puts its icon, next to its text.</summary>
    public enum IconPlacement
    {
        /// <summary>Before the text.</summary>
        Left,
        /// <summary>After the text.</summary>
        Right,
        /// <summary>Above the text.</summary>
        Top,
        /// <summary>Below the text.</summary>
        Bottom,
    }

    /// <summary>How an icon fills the rectangle a control gives it, as Avalonia's Stretch.</summary>
    public enum Stretch
    {
        /// <summary>At its own size, centered, not scaled (a PNG pixel for a screen pixel), cut at the rectangle.</summary>
        None,
        /// <summary>Stretched to the whole rectangle, its proportions lost.</summary>
        Fill,
        /// <summary>As large as fits, keeping its proportions, centered (the default).</summary>
        Uniform,
        /// <summary>As small as covers the whole rectangle, keeping its proportions, cut at the rectangle.</summary>
        UniformToFill,
    }

    /// <summary>Which way an <see cref="Controls.Image"/> may be scaled to fill its room, as Avalonia's StretchDirection.</summary>
    public enum StretchDirection
    {
        /// <summary>Only made larger than its own size.</summary>
        UpOnly,
        /// <summary>Only made smaller than its own size.</summary>
        DownOnly,
        /// <summary>Larger or smaller (the default).</summary>
        Both,
    }

    /// <summary>
    /// A picture for a button, a menu item, a toolbar or a shape: an SVG drawing (<see cref="FromSvg"/>, a file, or a
    /// resource embedded in an assembly), an image, or code that draws. It is drawn fitted into a rectangle, keeping its
    /// proportions; the color the control gives replaces <c>currentColor</c> in an SVG, or every color of a monochrome
    /// icon. On a disabled control its own colors turn into soft grays, as Windows Forms does.
    /// </summary>
    public abstract class IconSource
    {
        // an icon may be made (an SVG parsed, an image decoded) before anything is drawn: the native Skia of .NET Framework first
        static IconSource() { Skia.NativeSkia.EnsureLoaded(); }

        /// <summary>Width over height of the picture (1 for a square icon).</summary>
        public abstract float AspectRatio { get; }

        /// <summary>
        /// True: the whole icon takes the color it is drawn with (a single-color icon set). False (default for SVG):
        /// its own colors are kept and only <c>currentColor</c> takes it.
        /// </summary>
        public bool Monochrome { get; set; }

        /// <summary>
        /// How it fills the rectangle a control gives it: <see cref="Stretch.Uniform"/> (default) scales it to fit;
        /// <see cref="Stretch.None"/> draws a PNG at its own size, as Avalonia: its pixels in the figure's units, so on a
        /// screen at 100 % a pixel of the image on a pixel of the screen, sharp (set the control's IconSize to the image's
        /// size for the control to make room for exactly that).
        /// </summary>
        public Stretch Stretch { get; set; } = Stretch.Uniform;

        /// <summary>
        /// The icon's own size, for <see cref="Stretch.None"/>: an image's pixels, an SVG drawing's width and height;
        /// empty for an icon drawn by code, which is then fitted as with <see cref="Stretch.Uniform"/>.
        /// </summary>
        public virtual SKSize NaturalSize { get { return SKSize.Empty; } }

        /// <summary>True when there is nothing to draw: a picture that could not be read.</summary>
        internal virtual bool IsEmpty { get { return false; } }

        /// <summary>Draws the icon into <paramref name="rect"/> as <see cref="Stretch"/> says, with <paramref name="color"/> as its color (see <see cref="Monochrome"/>).</summary>
        public void Draw(SKCanvas canvas, SKRect rect, Color color) { Draw(canvas, rect, color, true); }

        /// <summary>
        /// Draws the icon as the other overload does, or, with <paramref name="enabled"/> false, as the icon of a disabled
        /// control: <paramref name="color"/> is then the control's disabled text color, and the icon's own colors become
        /// grays around it, with little contrast.
        /// </summary>
        public void Draw(SKCanvas canvas, SKRect rect, Color color, bool enabled) { Draw(canvas, rect, color, enabled, Stretch); }

        // drawn as stretch says, whatever the icon's own Stretch (a control that decides it, as Image, leaves the icon as it is)
        internal void Draw(SKCanvas canvas, SKRect rect, Color color, bool enabled, Stretch stretch)
        {
            if (canvas == null || rect.Width <= 0 || rect.Height <= 0) return;
            bool cut;
            SKRect fitted = Place(canvas, rect, stretch, out cut);
            if (fitted.Width <= 0 || fitted.Height <= 0) return;
            if (cut)
            {
                canvas.Save();
                canvas.ClipRect(rect);
            }
            // a monochrome icon has no colors of its own: the disabled text color is enough
            if (enabled || Monochrome) DrawFitted(canvas, fitted, color);
            else DrawDisabled(canvas, fitted, color);
            if (cut) canvas.Restore();
        }

        // where the icon goes in rect, as Stretch says; cut: it goes past rect
        private SKRect Place(SKCanvas canvas, SKRect rect, Stretch stretch, out bool cut)
        {
            cut = false;
            float aspect = AspectRatio > 0 ? AspectRatio : 1;
            float w = rect.Width, h = rect.Height;
            SKSize natural = NaturalSize;
            switch (stretch)
            {
                case Stretch.Fill:
                    return rect;
                case Stretch.UniformToFill:
                    if (w / h > aspect) h = w / aspect; else w = h * aspect;
                    cut = true;
                    break;
                case Stretch.None:
                    if (natural.Width > 0 && natural.Height > 0)
                    {
                        // its own size in the figure's units, as Avalonia (on a screen at 100 %, a pixel of the PNG on a
                        // pixel of the screen), its corner on a whole pixel of the screen, so it stays sharp
                        SKMatrix m = Skia.ElementPictureCache.ToDevice(canvas);
                        float sx = (float)Math.Sqrt(m.ScaleX * m.ScaleX + m.SkewY * m.SkewY), sy = (float)Math.Sqrt(m.ScaleY * m.ScaleY + m.SkewX * m.SkewX);
                        if (sx <= 0) sx = 1;
                        if (sy <= 0) sy = 1;
                        w = natural.Width;
                        h = natural.Height;
                        SKPoint corner = new SKPoint(rect.MidX - w / 2, rect.MidY - h / 2);
                        if (m.SkewX == 0 && m.SkewY == 0)
                        {
                            SKPoint device = m.MapPoint(corner);
                            corner = new SKPoint(corner.X + ((float)Math.Round(device.X) - device.X) / sx, corner.Y + ((float)Math.Round(device.Y) - device.Y) / sy);
                        }
                        cut = w > rect.Width + 0.01f || h > rect.Height + 0.01f;
                        return SKRect.Create(corner.X, corner.Y, w, h);
                    }
                    goto default;
                default:
                    if (w / h > aspect) w = h * aspect; else h = w / aspect;
                    break;
            }
            return SKRect.Create(rect.MidX - w / 2, rect.MidY - h / 2, w, h);
        }

        /// <summary>Draws the icon into <paramref name="rect"/>, which has the icon's proportions.</summary>
        protected abstract void DrawFitted(SKCanvas canvas, SKRect rect, Color color);

        /// <summary>
        /// Draws the icon of a disabled control into <paramref name="rect"/>, which has the icon's proportions;
        /// <paramref name="color"/> is the disabled text color. By default only that color tells it from the enabled icon
        /// (icons drawn by code); SVG drawings and images turn gray.
        /// </summary>
        protected virtual void DrawDisabled(SKCanvas canvas, SKRect rect, Color color) { DrawFitted(canvas, rect, color); }

        // The grays of a disabled icon: from black to white they span DisabledRange, placed around the disabled text color,
        // so they suit light and dark styles. They are opaque and computed color by color, not with a layer and a color
        // filter: Skia's SVG canvas drops what is drawn in a layer, and shapes over each other would show through.
        internal const float DisabledRange = 0.35f;

        /// <summary>The gray (0 to 1) that black becomes next to text in <paramref name="disabled"/>.</summary>
        internal static float DisabledBlack(Color disabled)
        {
            float gray = (0.299f * disabled.R + 0.587f * disabled.G + 0.114f * disabled.B) / 255;
            return Math.Max(0, Math.Min(1 - DisabledRange, gray - DisabledRange / 4));
        }

        /// <summary>The gray that <paramref name="c"/> becomes, keeping its alpha.</summary>
        internal static SKColor Disabled(SKColor c, float black)
        {
            float gray = (0.299f * c.Red + 0.587f * c.Green + 0.114f * c.Blue) / 255;
            var v = (byte)Math.Round(255 * (black + DisabledRange * gray));
            return new SKColor(v, v, v, c.Alpha);
        }

        /// <summary>A copy of <paramref name="image"/> in the grays of a disabled icon.</summary>
        internal static SKImage Disabled(SKImage image, float black)
        {
            const float k = DisabledRange;
            float[] matrix =
            {
                0.299f * k, 0.587f * k, 0.114f * k, 0, black,
                0.299f * k, 0.587f * k, 0.114f * k, 0, black,
                0.299f * k, 0.587f * k, 0.114f * k, 0, black,
                0, 0, 0, 1, 0,
            };
            using (SKSurface surface = SKSurface.Create(new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Premul)))
            using (var paint = new SKPaint { ColorFilter = SKColorFilter.CreateColorMatrix(matrix) })
            {
                surface.Canvas.Clear(SKColors.Transparent);
                surface.Canvas.DrawImage(image, 0, 0, paint);
                return surface.Snapshot();
            }
        }

        /// <summary>
        /// This icon with <paramref name="overlay"/> drawn over it, as a badge: a plus, a check, a warning. Any icons go
        /// together (SVG, images, code), and the result is an icon as any other, which can take a second overlay. Both take the
        /// color the control gives, and turn gray when it is disabled.
        /// </summary>
        /// <param name="overlay">The icon on top.</param>
        /// <param name="alignment">The corner or side it is at.</param>
        /// <param name="size">Its larger side, as a fraction of this icon's smaller one.</param>
        public OverlayIcon WithOverlay(IconSource overlay, ScottPlot.Alignment alignment = ScottPlot.Alignment.LowerRight, float size = 0.5f)
        {
            return new OverlayIcon(this, overlay, alignment, size);
        }

        /// <summary>The icon as a drawing for a <see cref="Controls.MenuItem.Icon"/>, in <paramref name="color"/>.</summary>
        public Action<SKCanvas, SKRect> ToDrawing(Color color)
        {
            return (canvas, rect) => Draw(canvas, rect, color);
        }

        /// <summary>An icon from SVG text (a whole &lt;svg&gt; document).</summary>
        public static SvgIcon FromSvg(string svg) { return new SvgIcon(svg); }

        /// <summary>An icon from an SVG file.</summary>
        public static SvgIcon FromSvgFile(string path) { return new SvgIcon(File.ReadAllText(path)); }

        /// <summary>
        /// An icon from a resource embedded in <paramref name="assembly"/> (an SVG, or a PNG or JPEG image): its full name,
        /// or the end of it ("Icons.save.svg"). Embed the file with Build Action = Embedded Resource.
        /// </summary>
        public static IconSource FromResource(Assembly assembly, string name)
        {
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));
            string full = assembly.GetManifestResourceNames().FirstOrDefault(n => n == name)
                ?? assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("." + name, StringComparison.OrdinalIgnoreCase) || n.EndsWith(name, StringComparison.OrdinalIgnoreCase));
            if (full == null) throw new ArgumentException("no resource named " + name + " in " + assembly.GetName().Name, nameof(name));
            using (Stream stream = assembly.GetManifestResourceStream(full))
                return FromStream(stream, full);
        }

        /// <summary>An icon read from <paramref name="stream"/>: SVG when <paramref name="name"/> ends with .svg (or the content is SVG), else an image.</summary>
        public static IconSource FromStream(Stream stream, string name = null)
        {
            using (var memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                byte[] bytes = memory.ToArray();
                string head = System.Text.Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 512));
                bool svg = (name != null && name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) || head.Contains("<svg");
                if (svg) return new SvgIcon(System.Text.Encoding.UTF8.GetString(bytes));
                return FromImage(SKImage.FromEncodedData(bytes));
            }
        }

        /// <summary>An icon of an image (drawn as it is: <see cref="Monochrome"/> tints it).</summary>
        public static IconSource FromImage(SKImage image) { return new ImageIcon(image); }

        /// <summary>
        /// An icon drawn by code: <paramref name="draw"/> gets the canvas, the rectangle and the color (the disabled text
        /// color on a disabled control: what it draws in other colors keeps them).
        /// </summary>
        public static IconSource FromDrawing(Action<SKCanvas, SKRect, Color> draw, float aspectRatio = 1)
        {
            return new DrawingIcon(draw, aspectRatio);
        }

        internal static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }
    }

    /// <summary>An image as an icon.</summary>
    internal sealed class ImageIcon : IconSource
    {
        private SKImage disabled;       // the grays of a disabled control, made when first drawn
        private float disabledBlack;

        internal ImageIcon(SKImage image) { Image = image; }

        internal override bool IsEmpty { get { return Image == null; } }

        /// <summary>The image.</summary>
        public SKImage Image { get; private set; }

        /// <inheritdoc/>
        public override float AspectRatio { get { return Image == null || Image.Height == 0 ? 1 : (float)Image.Width / Image.Height; } }

        /// <summary>The image's size in pixels.</summary>
        public override SKSize NaturalSize { get { return Image == null ? SKSize.Empty : new SKSize(Image.Width, Image.Height); } }

        /// <inheritdoc/>
        protected override void DrawFitted(SKCanvas canvas, SKRect rect, Color color) { DrawImage(canvas, Image, rect, color); }

        /// <inheritdoc/>
        protected override void DrawDisabled(SKCanvas canvas, SKRect rect, Color color)
        {
            if (Image == null) return;
            float black = DisabledBlack(color);
            if (disabled == null || disabledBlack != black)
            {
                // the old one is left to the garbage collector: a recorded picture may still use it
                disabled = Disabled(Image, black);
                disabledBlack = black;
            }
            DrawImage(canvas, disabled, rect, color);
        }

        private void DrawImage(SKCanvas canvas, SKImage image, SKRect rect, Color color)
        {
            if (image == null) return;
            // a pixel of the image on a pixel of the screen: copied as it is, no smoothing
            SKMatrix m = Skia.ElementPictureCache.ToDevice(canvas);
            bool exact = Stretch == Stretch.None && m.SkewX == 0 && m.SkewY == 0
                && Math.Abs(m.ScaleX * rect.Width - image.Width) < 0.01f && Math.Abs(m.ScaleY * rect.Height - image.Height) < 0.01f;
            using (var paint = new SKPaint { FilterQuality = exact ? SKFilterQuality.None : SKFilterQuality.High, IsAntialias = !exact })
            {
                if (Monochrome) paint.ColorFilter = SKColorFilter.CreateBlendMode(Sk(color), SKBlendMode.SrcIn);
                canvas.DrawImage(image, rect, paint);
            }
        }
    }

    /// <summary>Code that draws, as an icon.</summary>
    internal sealed class DrawingIcon : IconSource
    {
        private readonly Action<SKCanvas, SKRect, Color> draw;
        private readonly float aspect;

        internal DrawingIcon(Action<SKCanvas, SKRect, Color> draw, float aspectRatio)
        {
            this.draw = draw ?? throw new ArgumentNullException(nameof(draw));
            aspect = aspectRatio > 0 ? aspectRatio : 1;
        }

        /// <inheritdoc/>
        public override float AspectRatio { get { return aspect; } }

        /// <inheritdoc/>
        protected override void DrawFitted(SKCanvas canvas, SKRect rect, Color color) { draw(canvas, rect, color); }
    }

    /// <summary>An icon with another over it, as a badge (<see cref="IconSource.WithOverlay"/>).</summary>
    public sealed class OverlayIcon : IconSource
    {
        internal OverlayIcon(IconSource icon, IconSource overlay, ScottPlot.Alignment alignment, float size)
        {
            if (!(size > 0 && size <= 1)) throw new ArgumentOutOfRangeException(nameof(size), "more than 0, up to 1");
            Icon = icon;
            Overlay = overlay ?? throw new ArgumentNullException(nameof(overlay));
            Alignment = alignment;
            Size = size;
            Stretch = icon.Stretch;
        }

        /// <summary>The icon below.</summary>
        public IconSource Icon { get; private set; }

        /// <summary>The icon on top.</summary>
        public IconSource Overlay { get; private set; }

        /// <summary>The corner or side <see cref="Overlay"/> is at.</summary>
        public ScottPlot.Alignment Alignment { get; private set; }

        /// <summary>The larger side of <see cref="Overlay"/>, as a fraction of the smaller side of <see cref="Icon"/>.</summary>
        public float Size { get; private set; }

        /// <inheritdoc/>
        public override float AspectRatio { get { return Icon.AspectRatio; } }

        /// <summary>The size of <see cref="Icon"/>.</summary>
        public override SKSize NaturalSize { get { return Icon.NaturalSize; } }

        /// <inheritdoc/>
        protected override void DrawFitted(SKCanvas canvas, SKRect rect, Color color)
        {
            // monochrome: both drawn as they are, then every pixel takes the color
            if (Monochrome)
                using (var layer = new SKPaint { ColorFilter = SKColorFilter.CreateBlendMode(Sk(color), SKBlendMode.SrcIn) })
                    canvas.SaveLayer(layer);
            DrawBoth(canvas, rect, color, true);
            if (Monochrome) canvas.Restore();
        }

        /// <inheritdoc/>
        protected override void DrawDisabled(SKCanvas canvas, SKRect rect, Color color) { DrawBoth(canvas, rect, color, false); }

        private void DrawBoth(SKCanvas canvas, SKRect rect, Color color, bool enabled)
        {
            Icon.Draw(canvas, rect, color, enabled);
            float side = Size * Math.Min(rect.Width, rect.Height), aspect = Overlay.AspectRatio > 0 ? Overlay.AspectRatio : 1;
            float w = aspect >= 1 ? side : side * aspect, h = aspect >= 1 ? side / aspect : side;
            float x = rect.MidX - w / 2, y = rect.MidY - h / 2;
            switch (Alignment)
            {
                case ScottPlot.Alignment.UpperLeft: case ScottPlot.Alignment.MiddleLeft: case ScottPlot.Alignment.LowerLeft: x = rect.Left; break;
                case ScottPlot.Alignment.UpperRight: case ScottPlot.Alignment.MiddleRight: case ScottPlot.Alignment.LowerRight: x = rect.Right - w; break;
            }
            switch (Alignment)
            {
                case ScottPlot.Alignment.UpperLeft: case ScottPlot.Alignment.UpperCenter: case ScottPlot.Alignment.UpperRight: y = rect.Top; break;
                case ScottPlot.Alignment.LowerLeft: case ScottPlot.Alignment.LowerCenter: case ScottPlot.Alignment.LowerRight: y = rect.Bottom - h; break;
            }
            Overlay.Draw(canvas, SKRect.Create(x, y, w, h), color, enabled);
        }
    }
}
