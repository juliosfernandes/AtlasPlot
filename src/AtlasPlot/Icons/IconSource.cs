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

    /// <summary>
    /// A picture for a button, a menu item, a toolbar or a shape: an SVG drawing (<see cref="FromSvg"/>, a file, or a
    /// resource embedded in an assembly), an image, or code that draws. It is drawn fitted into a rectangle, keeping its
    /// proportions; the color the control gives replaces <c>currentColor</c> in an SVG, or every color of a monochrome
    /// icon.
    /// </summary>
    public abstract class IconSource
    {
        /// <summary>Width over height of the picture (1 for a square icon).</summary>
        public abstract float AspectRatio { get; }

        /// <summary>
        /// True: the whole icon takes the color it is drawn with (a single-color icon set). False (default for SVG):
        /// its own colors are kept and only <c>currentColor</c> takes it.
        /// </summary>
        public bool Monochrome { get; set; }

        /// <summary>Draws the icon fitted and centered into <paramref name="rect"/>, with <paramref name="color"/> as its color (see <see cref="Monochrome"/>).</summary>
        public void Draw(SKCanvas canvas, SKRect rect, Color color)
        {
            if (canvas == null || rect.Width <= 0 || rect.Height <= 0) return;
            float aspect = AspectRatio > 0 ? AspectRatio : 1;
            float w = rect.Width, h = rect.Height;
            if (w / h > aspect) w = h * aspect; else h = w / aspect;
            DrawFitted(canvas, SKRect.Create(rect.MidX - w / 2, rect.MidY - h / 2, w, h), color);
        }

        /// <summary>Draws the icon into <paramref name="rect"/>, which has the icon's proportions.</summary>
        protected abstract void DrawFitted(SKCanvas canvas, SKRect rect, Color color);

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

        /// <summary>An icon drawn by code: <paramref name="draw"/> gets the canvas, the rectangle and the color.</summary>
        public static IconSource FromDrawing(Action<SKCanvas, SKRect, Color> draw, float aspectRatio = 1)
        {
            return new DrawingIcon(draw, aspectRatio);
        }

        internal static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }
    }

    /// <summary>An image as an icon.</summary>
    public sealed class ImageIcon : IconSource
    {
        internal ImageIcon(SKImage image) { Image = image; }

        /// <summary>The image.</summary>
        public SKImage Image { get; private set; }

        /// <inheritdoc/>
        public override float AspectRatio { get { return Image == null || Image.Height == 0 ? 1 : (float)Image.Width / Image.Height; } }

        /// <inheritdoc/>
        protected override void DrawFitted(SKCanvas canvas, SKRect rect, Color color)
        {
            if (Image == null) return;
            using (var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true })
            {
                if (Monochrome) paint.ColorFilter = SKColorFilter.CreateBlendMode(Sk(color), SKBlendMode.SrcIn);
                canvas.DrawImage(Image, rect, paint);
            }
        }
    }

    /// <summary>Code that draws, as an icon.</summary>
    public sealed class DrawingIcon : IconSource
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
}
